using System.Runtime.InteropServices;

namespace ForagerCraftingAccelerator.Core.MemoryScanner;

public sealed record MemoryWriteResult(bool Success, string Message);

/// <summary>
/// Explicit, user-gated memory write helper (read-only scanning remains the default).
/// Only requests VM_WRITE/VM_OPERATION during an explicitly confirmed write and closes immediately.
/// </summary>
public static partial class GuardedMemoryWriter
{
    private const uint ProcessQueryInformation = 0x0400;
    private const uint ProcessVmWrite = 0x0020;
    private const uint ProcessVmOperation = 0x0008;
    private const uint PageExecuteReadWrite = 0x40;
    private const uint PageReadWrite = 0x04;
    private const uint WritableMask = 0x04 | 0x08 | 0x40 | 0x80;
    private const uint ExecutableMask = 0x10 | 0x20 | 0x40 | 0x80;

    public static MemoryWriteResult WriteBytes(int processId, ulong address, ReadOnlySpan<byte> data, bool userConfirmed)
    {
        if (!userConfirmed)
        {
            return new MemoryWriteResult(false, "Write refused: explicit user confirmation is required.");
        }
        if (processId <= 0 || address == 0 || data.IsEmpty)
        {
            return new MemoryWriteResult(false, "Invalid process ID, address, or payload.");
        }

        IntPtr hProcess = OpenProcess(ProcessQueryInformation | ProcessVmWrite | ProcessVmOperation, false, processId);
        if (hProcess == IntPtr.Zero)
        {
            return new MemoryWriteResult(false, $"OpenProcess failed (Win32 error {Marshal.GetLastWin32Error()}).");
        }

        try
        {
            int mbiSize = Marshal.SizeOf<MemoryBasicInformation>();
            uint currentProtect = 0;
            bool needProtectChange = false;
            bool isExecutable = false;

            if (VirtualQueryEx(hProcess, new UIntPtr(address), out MemoryBasicInformation mbi, (UIntPtr)mbiSize) != UIntPtr.Zero)
            {
                currentProtect = mbi.Protect;
                isExecutable = (currentProtect & ExecutableMask) != 0;
                needProtectChange = (currentProtect & WritableMask) == 0;
            }

            uint oldProtect = 0;
            bool changedProtect = false;
            try
            {
                if (needProtectChange)
                {
                    uint targetProtect = isExecutable ? PageExecuteReadWrite : PageReadWrite;
                    changedProtect = VirtualProtectEx(hProcess, new UIntPtr(address), (UIntPtr)data.Length, targetProtect, out oldProtect);
                    if (!changedProtect)
                    {
                        return new MemoryWriteResult(false, $"VirtualProtectEx failed (Win32 error {Marshal.GetLastWin32Error()}).");
                    }
                }

                bool wrote = WriteProcessMemory(
                    hProcess,
                    new UIntPtr(address),
                    ref MemoryMarshal.GetReference(data),
                    (UIntPtr)data.Length,
                    out UIntPtr bytesWritten);

                if (!wrote || bytesWritten.ToUInt64() != (ulong)data.Length)
                {
                    return new MemoryWriteResult(false, $"WriteProcessMemory incomplete ({bytesWritten} of {data.Length} bytes).");
                }

                if (isExecutable)
                {
                    FlushInstructionCache(hProcess, new UIntPtr(address), (UIntPtr)data.Length);
                }

                return new MemoryWriteResult(true, $"Wrote {data.Length} byte(s) to 0x{address:X}.");
            }
            finally
            {
                if (changedProtect)
                {
                    VirtualProtectEx(hProcess, new UIntPtr(address), (UIntPtr)data.Length, oldProtect, out _);
                }
            }
        }
        finally
        {
            CloseHandle(hProcess);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryBasicInformation
    {
        public UIntPtr BaseAddress;
        public UIntPtr AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public UIntPtr RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, int processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr hObject);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial UIntPtr VirtualQueryEx(IntPtr hProcess, UIntPtr lpAddress, out MemoryBasicInformation lpBuffer, UIntPtr dwLength);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool VirtualProtectEx(IntPtr hProcess, UIntPtr lpAddress, UIntPtr dwSize, uint flNewProtect, out uint lpflOldProtect);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WriteProcessMemory(IntPtr hProcess, UIntPtr lpBaseAddress, ref byte lpBuffer, UIntPtr nSize, out UIntPtr lpNumberOfBytesWritten);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FlushInstructionCache(IntPtr hProcess, UIntPtr lpBaseAddress, UIntPtr dwSize);
}
