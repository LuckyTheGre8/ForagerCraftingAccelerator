using System.Runtime.InteropServices;

namespace ForagerCraftingAccelerator.Core.MemoryScanner;

public readonly record struct MemoryRegion(ulong BaseAddress, ulong Size, uint Protect);

/// <summary>
/// Enumerates committed, readable memory regions via VirtualQueryEx while skipping
/// inaccessible and PAGE_GUARD regions (INSTRUCTIONS.md §7.1).
/// </summary>
public static partial class MemoryRegionEnumerator
{
    private const uint MemCommit = 0x1000;
    private const uint PageNoAccess = 0x01;
    private const uint PageGuard = 0x100;
    private const uint ReadableProtectMask =
        0x02 | // PAGE_READONLY
        0x04 | // PAGE_READWRITE
        0x08 | // PAGE_WRITECOPY
        0x20 | // PAGE_EXECUTE_READ
        0x40 | // PAGE_EXECUTE_READWRITE
        0x80;  // PAGE_EXECUTE_WRITECOPY

    public static bool IsReadableRegion(uint state, uint protect)
    {
        if (state != MemCommit)
        {
            return false;
        }
        if ((protect & (PageGuard | PageNoAccess)) != 0)
        {
            return false;
        }
        return (protect & ReadableProtectMask) != 0;
    }

    public static IReadOnlyList<MemoryRegion> EnumerateReadableRegions(IntPtr processHandle, bool isTarget64Bit)
    {
        var regions = new List<MemoryRegion>();
        if (processHandle == IntPtr.Zero)
        {
            return regions;
        }

        ulong address = 0;
        ulong maxAddress = isTarget64Bit ? 0x00007FFFFFFF0000UL : 0xFFFF0000UL;
        int mbiSize = Marshal.SizeOf<MemoryBasicInformation>();

        while (address < maxAddress)
        {
            UIntPtr result = VirtualQueryEx(
                processHandle,
                new UIntPtr(address),
                out MemoryBasicInformation mbi,
                (UIntPtr)mbiSize);

            if (result == UIntPtr.Zero)
            {
                break;
            }

            ulong regionBase = mbi.BaseAddress.ToUInt64();
            ulong regionSize = mbi.RegionSize.ToUInt64();
            if (regionSize == 0)
            {
                break;
            }

            if (IsReadableRegion(mbi.State, mbi.Protect))
            {
                regions.Add(new MemoryRegion(regionBase, regionSize, mbi.Protect));
            }

            if (ulong.MaxValue - regionBase < regionSize)
            {
                break;
            }
            address = regionBase + regionSize;
        }

        return regions;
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
    private static partial UIntPtr VirtualQueryEx(
        IntPtr hProcess,
        UIntPtr lpAddress,
        out MemoryBasicInformation lpBuffer,
        UIntPtr dwLength);
}
