using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ForagerCraftingAccelerator.Core.GameDetection;

/// <summary>
/// Detects target executable and live process architecture (x86 vs x64) safely.
/// Prevents loading mismatched native hook DLLs or injectors.
/// </summary>
public static partial class ArchitectureDetector
{
    private const ushort ImageFileMachineUnknown = 0x0000;
    private const ushort ImageFileMachineI386 = 0x014C;
    private const ushort ImageFileMachineAmd64 = 0x8664;
    private const uint ProcessQueryLimitedInformation = 0x1000;

    public static TargetArchitecture FromMachineType(ushort machine) => machine switch
    {
        ImageFileMachineI386 => TargetArchitecture.X86,
        ImageFileMachineAmd64 => TargetArchitecture.X64,
        _ => TargetArchitecture.Unsupported
    };

    public static TargetArchitecture DetectFromFile(string executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
        {
            return TargetArchitecture.Unknown;
        }

        PeMetadata metadata = PeMetadataReader.ReadFromFile(executablePath);
        return metadata.Architecture;
    }

    public static TargetArchitecture DetectFromProcessId(int processId)
    {
        if (processId <= 0)
        {
            return TargetArchitecture.Unknown;
        }

        IntPtr hProcess = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (hProcess == IntPtr.Zero)
        {
            return TargetArchitecture.Unknown;
        }

        try
        {
            return DetectFromProcessHandle(hProcess);
        }
        finally
        {
            CloseHandle(hProcess);
        }
    }

    public static TargetArchitecture DetectFromProcessHandle(IntPtr processHandle)
    {
        if (processHandle == IntPtr.Zero)
        {
            return TargetArchitecture.Unknown;
        }

        try
        {
            if (IsWow64Process2(processHandle, out ushort processMachine, out ushort nativeMachine))
            {
                // processMachine == IMAGE_FILE_MACHINE_UNKNOWN (0) means the process is NOT
                // running under WOW64, so it uses nativeMachine.
                ushort effectiveMachine = processMachine == ImageFileMachineUnknown
                    ? nativeMachine
                    : processMachine;
                return FromMachineType(effectiveMachine);
            }
        }
        catch (EntryPointNotFoundException)
        {
            // Fallback for older Windows versions without IsWow64Process2.
        }
        catch (Win32Exception)
        {
        }

        if (IsWow64Process(processHandle, out bool isWow64))
        {
            if (isWow64)
            {
                return TargetArchitecture.X86;
            }

            return Environment.Is64BitOperatingSystem
                ? TargetArchitecture.X64
                : TargetArchitecture.X86;
        }

        return TargetArchitecture.Unknown;
    }

    public static int GetPointerSize(TargetArchitecture architecture) => architecture switch
    {
        TargetArchitecture.X86 => 4,
        TargetArchitecture.X64 => 8,
        _ => throw new ArgumentOutOfRangeException(nameof(architecture), architecture, "Unsupported target architecture.")
    };

    public static string ToProfileString(TargetArchitecture architecture) => architecture switch
    {
        TargetArchitecture.X86 => "x86",
        TargetArchitecture.X64 => "x64",
        _ => "unknown"
    };

    public static TargetArchitecture ParseProfileString(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "x86" or "win32" or "i386" => TargetArchitecture.X86,
        "x64" or "amd64" => TargetArchitecture.X64,
        null or "" => TargetArchitecture.Unknown,
        _ => TargetArchitecture.Unsupported
    };

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, int processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr hObject);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWow64Process2(IntPtr hProcess, out ushort processMachine, out ushort nativeMachine);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWow64Process(IntPtr hProcess, [MarshalAs(UnmanagedType.Bool)] out bool wow64Process);
}
