using System.Diagnostics;

namespace ForagerCraftingAccelerator.Core.MemoryScanner;

public enum ScanMode
{
    UnknownInitialValue = 0,
    ExactValue = 1,
    IncreasedValue = 2,
    DecreasedValue = 3,
    ChangedValue = 4,
    UnchangedValue = 5,
    Between = 6,
    EqualPrevious = 7,
    GreaterPrevious = 8,
    LessPrevious = 9
}

public readonly record struct ScanCandidate(ulong Address, ulong RawBits);

public sealed record ScanProgress(long BytesScanned, long TotalBytes, int CandidateCount, string Stage);

public sealed record ScanResult(
    IReadOnlyList<ScanCandidate> Preview,
    int TotalCandidateCount,
    TimeSpan Duration,
    bool Cancelled,
    ScanValueType ValueType,
    int TargetPointerSize);

/// <summary>
/// Supports all 10 scan and refinement modes across all 7 value types.
/// Uses compact value-type candidate storage and rejects NaN in ordered comparisons.
/// </summary>
public sealed class MemoryScannerEngine
{
    public const int DefaultPreviewCap = 500;
    private readonly List<ScanCandidate> _candidates = [];

    public int CandidateCount => _candidates.Count;
    public ScanValueType ActiveValueType { get; private set; } = ScanValueType.Double;
    public int ActivePointerSize { get; private set; } = 4;

    public static bool MatchesPredicate(
        ScanMode mode,
        ReadOnlySpan<byte> currentBytes,
        ReadOnlySpan<byte> previousBytes,
        ReadOnlySpan<byte> targetBytes,
        ReadOnlySpan<byte> maxBytes,
        ScanValueType type,
        int targetPointerSize,
        double floatEpsilon = 1e-4)
    {
        if (mode == ScanMode.UnknownInitialValue)
        {
            return true;
        }

        double cur = ScanValueCodec.ToComparableDouble(currentBytes, type, targetPointerSize);
        if (type is ScanValueType.Float or ScanValueType.Double)
        {
            if (double.IsNaN(cur) || double.IsInfinity(cur))
            {
                return false;
            }
        }

        double eps = type == ScanValueType.Float ? floatEpsilon : (type == ScanValueType.Double ? 1e-7 : 0.0);

        switch (mode)
        {
            case ScanMode.ExactValue:
            {
                double target = ScanValueCodec.ToComparableDouble(targetBytes, type, targetPointerSize);
                return !double.IsNaN(target) && (eps > 0.0 ? Math.Abs(cur - target) <= eps : currentBytes.SequenceEqual(targetBytes));
            }
            case ScanMode.Between:
            {
                double lo = ScanValueCodec.ToComparableDouble(targetBytes, type, targetPointerSize);
                double hi = ScanValueCodec.ToComparableDouble(maxBytes, type, targetPointerSize);
                if (double.IsNaN(lo) || double.IsNaN(hi)) return false;
                if (lo > hi) (lo, hi) = (hi, lo);
                return cur >= lo - eps && cur <= hi + eps;
            }
            case ScanMode.IncreasedValue:
            case ScanMode.GreaterPrevious:
            {
                double prev = ScanValueCodec.ToComparableDouble(previousBytes, type, targetPointerSize);
                return !double.IsNaN(prev) && cur > prev + eps;
            }
            case ScanMode.DecreasedValue:
            case ScanMode.LessPrevious:
            {
                double prev = ScanValueCodec.ToComparableDouble(previousBytes, type, targetPointerSize);
                return !double.IsNaN(prev) && cur < prev - eps;
            }
            case ScanMode.ChangedValue:
            {
                double prev = ScanValueCodec.ToComparableDouble(previousBytes, type, targetPointerSize);
                if (double.IsNaN(prev)) return false;
                return eps > 0.0 ? Math.Abs(cur - prev) > eps : !currentBytes.SequenceEqual(previousBytes);
            }
            case ScanMode.UnchangedValue:
            case ScanMode.EqualPrevious:
            {
                double prev = ScanValueCodec.ToComparableDouble(previousBytes, type, targetPointerSize);
                if (double.IsNaN(prev)) return false;
                return eps > 0.0 ? Math.Abs(cur - prev) <= eps : currentBytes.SequenceEqual(previousBytes);
            }
            default:
                return false;
        }
    }

    public Task<ScanResult> FirstScanAsync(
        ProcessMemoryReader reader,
        bool isTarget64Bit,
        ScanValueType valueType,
        ScanMode mode,
        byte[]? targetBytes,
        byte[]? maxBytes = null,
        int alignment = 4,
        int maxCandidates = 2_000_000,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var sw = Stopwatch.StartNew();
            _candidates.Clear();
            ActiveValueType = valueType;
            ActivePointerSize = isTarget64Bit ? 8 : 4;

            int valSize = ScanValueCodec.GetSize(valueType, ActivePointerSize);
            int stepAlign = Math.Max(1, Math.Min(alignment, valSize));
            IReadOnlyList<MemoryRegion> regions = MemoryRegionEnumerator.EnumerateReadableRegions(reader.Handle, isTarget64Bit);
            long totalBytes = regions.Sum(r => (long)r.Size);
            long scannedBytes = 0;

            byte[] buffer = new byte[ProcessMemoryReader.DefaultChunkSize + valSize];
            bool cancelled = false;

            foreach (MemoryRegion region in regions)
            {
                if (cancellationToken.IsCancellationRequested || _candidates.Count >= maxCandidates)
                {
                    cancelled = cancellationToken.IsCancellationRequested;
                    break;
                }

                ulong offset = 0;
                while (offset < region.Size)
                {
                    if (cancellationToken.IsCancellationRequested || _candidates.Count >= maxCandidates)
                    {
                        cancelled = cancellationToken.IsCancellationRequested;
                        break;
                    }

                    (int readLen, int stepLen) = ProcessMemoryReader.ComputeChunkWindow(
                        region.Size - offset,
                        ProcessMemoryReader.DefaultChunkSize,
                        valSize);

                    if (reader.TryRead(region.BaseAddress + offset, buffer.AsSpan(0, readLen), out int bytesRead) &&
                        bytesRead >= valSize)
                    {
                        int maxStart = Math.Min(stepLen, bytesRead - valSize + 1);
                        for (int i = 0; i < maxStart; i += stepAlign)
                        {
                            ReadOnlySpan<byte> slice = buffer.AsSpan(i, valSize);
                            if (MatchesPredicate(
                                    mode,
                                    slice,
                                    slice,
                                    targetBytes ?? ReadOnlySpan<byte>.Empty,
                                    maxBytes ?? ReadOnlySpan<byte>.Empty,
                                    valueType,
                                    ActivePointerSize))
                            {
                                _candidates.Add(new ScanCandidate(region.BaseAddress + offset + (ulong)i, PackRawBits(slice)));
                                if (_candidates.Count >= maxCandidates)
                                {
                                    break;
                                }
                            }
                        }
                    }

                    offset += (ulong)stepLen;
                    scannedBytes += stepLen;
                    progress?.Report(new ScanProgress(scannedBytes, totalBytes, _candidates.Count, "First Scan"));
                }
            }

            sw.Stop();
            return BuildResult(sw.Elapsed, cancelled);
        }, cancellationToken);
    }

    public Task<ScanResult> NextScanAsync(
        ProcessMemoryReader reader,
        ScanMode mode,
        byte[]? targetBytes = null,
        byte[]? maxBytes = null,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var sw = Stopwatch.StartNew();
            int valSize = ScanValueCodec.GetSize(ActiveValueType, ActivePointerSize);
            var survivors = new List<ScanCandidate>(Math.Min(_candidates.Count, 4096));
            Span<byte> curBuf = stackalloc byte[8];
            Span<byte> prevBuf = stackalloc byte[8];
            bool cancelled = false;

            for (int i = 0; i < _candidates.Count; i++)
            {
                if ((i & 4095) == 0 && cancellationToken.IsCancellationRequested)
                {
                    cancelled = true;
                    break;
                }

                ScanCandidate cand = _candidates[i];
                if (!reader.TryRead(cand.Address, curBuf[..valSize], out int bytesRead) || bytesRead < valSize)
                {
                    continue;
                }

                UnpackRawBits(cand.RawBits, prevBuf[..valSize]);
                if (MatchesPredicate(
                        mode,
                        curBuf[..valSize],
                        prevBuf[..valSize],
                        targetBytes ?? ReadOnlySpan<byte>.Empty,
                        maxBytes ?? ReadOnlySpan<byte>.Empty,
                        ActiveValueType,
                        ActivePointerSize))
                {
                    survivors.Add(new ScanCandidate(cand.Address, PackRawBits(curBuf[..valSize])));
                }

                if ((i & 16383) == 0)
                {
                    progress?.Report(new ScanProgress(i, _candidates.Count, survivors.Count, "Next Scan"));
                }
            }

            if (!cancelled)
            {
                _candidates.Clear();
                _candidates.AddRange(survivors);
            }

            sw.Stop();
            return BuildResult(sw.Elapsed, cancelled);
        }, cancellationToken);
    }

    public void Reset() => _candidates.Clear();

    public IReadOnlyList<ScanCandidate> GetPage(int skip, int take) =>
        _candidates.Skip(Math.Max(0, skip)).Take(Math.Max(0, take)).ToList();

    private ScanResult BuildResult(TimeSpan duration, bool cancelled) =>
        new(
            _candidates.Take(DefaultPreviewCap).ToList(),
            _candidates.Count,
            duration,
            cancelled,
            ActiveValueType,
            ActivePointerSize);

    private static ulong PackRawBits(ReadOnlySpan<byte> bytes)
    {
        ulong result = 0;
        for (int i = 0; i < bytes.Length && i < 8; i++)
        {
            result |= ((ulong)bytes[i]) << (i * 8);
        }
        return result;
    }

    private static void UnpackRawBits(ulong rawBits, Span<byte> destination)
    {
        for (int i = 0; i < destination.Length && i < 8; i++)
        {
            destination[i] = (byte)((rawBits >> (i * 8)) & 0xFF);
        }
    }
}
