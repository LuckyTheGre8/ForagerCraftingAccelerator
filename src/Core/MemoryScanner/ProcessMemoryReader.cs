using System.Runtime.InteropServices;

namespace ForagerCraftingAccelerator.Core.MemoryScanner;

/// <summary>
/// Read-only process memory reader supporting chunked aligned reads and cancellation.
/// </summary>
public sealed partial class ProcessMemoryReader : IDisposable
{
    public const int DefaultChunkSize = 1024 * 1024; // 1 MiB
    private const uint ProcessQueryInformation = 0x0400;
    private const uint ProcessVmRead = 0x0010;

    private IntPtr _handle;

    public IntPtr Handle => _handle;
    public int ProcessId { get; }
    public bool IsOpen => _handle != IntPtr.Zero;

    public ProcessMemoryReader(int processId)
    {
        ProcessId = processId;
        _handle = OpenProcess(ProcessQueryInformation | ProcessVmRead, false, processId);
    }

    public bool TryRead(ulong address, Span<byte> destination, out int bytesRead)
    {
        bytesRead = 0;
        if (_handle == IntPtr.Zero || destination.IsEmpty)
        {
            return false;
        }

        bool ok = ReadProcessMemory(
            _handle,
            new UIntPtr(address),
            ref MemoryMarshal.GetReference(destination),
            (UIntPtr)destination.Length,
            out UIntPtr readCount);

        bytesRead = (int)readCount.ToUInt64();
        return ok && bytesRead > 0;
    }

    /// <summary>
    /// Computes chunk read and step lengths guaranteeing values straddling a chunk boundary
    /// are tested exactly once (INSTRUCTIONS.md §7.2).
    /// </summary>
    public static (int ReadLength, int StepLength) ComputeChunkWindow(ulong remaining, int maxChunkSize, int valueSize)
    {
        int step = (int)Math.Min(remaining, (ulong)Math.Max(1, maxChunkSize));
        int overlap = Math.Max(0, valueSize - 1);
        int readLen = (int)Math.Min(remaining, (ulong)step + (ulong)overlap);
        return (readLen, step);
    }

    public void Dispose()
    {
        if (_handle != IntPtr.Zero)
        {
            CloseHandle(_handle);
            _handle = IntPtr.Zero;
        }
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, int processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr hObject);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReadProcessMemory(
        IntPtr hProcess,
        UIntPtr lpBaseAddress,
        ref byte lpBuffer,
        UIntPtr nSize,
        out UIntPtr lpNumberOfBytesRead);
}
