namespace ForagerCraftingAccelerator.Core.MemoryScanner;

public sealed class WatchEntry
{
    public ulong Address { get; init; }
    public int ProcessId { get; init; }
    public ScanValueType ValueType { get; set; }
    public int TargetPointerSize { get; init; } = 4;
    public string Label { get; set; } = string.Empty;
    public string CurrentValue { get; set; } = "—";
    public bool IsStale { get; set; }

    /// <summary>Raw addresses are always session-temporary and invalid across game restarts.</summary>
    public bool IsSessionTemporary { get; } = true;
}

public sealed class MemoryWatchList
{
    private readonly List<WatchEntry> _entries = [];

    public IReadOnlyList<WatchEntry> Entries => _entries;

    public WatchEntry AddBookmark(ulong address, int processId, ScanValueType type, int targetPointerSize, string label)
    {
        var entry = new WatchEntry
        {
            Address = address,
            ProcessId = processId,
            ValueType = type,
            TargetPointerSize = targetPointerSize,
            Label = label
        };
        _entries.Add(entry);
        return entry;
    }

    public bool Remove(WatchEntry entry) => _entries.Remove(entry);
    public void Clear() => _entries.Clear();

    public void RefreshAll(ProcessMemoryReader reader)
    {
        Span<byte> buf = stackalloc byte[8];
        foreach (WatchEntry entry in _entries)
        {
            if (entry.ProcessId != reader.ProcessId)
            {
                entry.IsStale = true;
                entry.CurrentValue = "STALE PID";
                continue;
            }

            int size = ScanValueCodec.GetSize(entry.ValueType, entry.TargetPointerSize);
            if (reader.TryRead(entry.Address, buf[..size], out int read) && read == size)
            {
                entry.IsStale = false;
                entry.CurrentValue = ScanValueCodec.FormatValue(buf[..size], entry.ValueType, entry.TargetPointerSize);
            }
            else
            {
                entry.IsStale = true;
                entry.CurrentValue = "UNREADABLE";
            }
        }
    }
}
