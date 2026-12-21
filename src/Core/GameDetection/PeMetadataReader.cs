using System.Diagnostics;
using System.Text;

namespace ForagerCraftingAccelerator.Core.GameDetection;

public sealed record PeSectionInfo(
    string Name,
    uint VirtualAddress,
    uint VirtualSize,
    uint RawPointer,
    uint RawSize,
    uint Characteristics)
{
    public uint DeterministicHashLength =>
        VirtualSize > 0 ? Math.Min(VirtualSize, RawSize) : RawSize;
}

public sealed record PeMetadata(
    string ExecutablePath,
    long FileSize,
    TargetArchitecture Architecture,
    ushort Machine,
    ushort OptionalHeaderMagic,
    uint TimeDateStamp,
    DateTimeOffset TimeDateStampUtc,
    uint SizeOfImage,
    uint ImageBase,
    ushort Subsystem,
    string? FileVersion,
    string? ProductVersion,
    string? ProductName,
    string? CompanyName,
    IReadOnlyList<PeSectionInfo> Sections)
{
    public PeSectionInfo? TextSection =>
        Sections.FirstOrDefault(s => string.Equals(s.Name, ".text", StringComparison.Ordinal));
}

/// <summary>
/// Read-only PE32 / PE32+ header parser following INSTRUCTIONS.md §1.1.
/// Never executes or loads the target binary.
/// </summary>
public static class PeMetadataReader
{
    private const ushort DosMagic = 0x5A4D;      // "MZ"
    private const uint PeSignature = 0x00004550; // "PE\0\0"
    private const ushort Pe32Magic = 0x010B;
    private const ushort Pe32PlusMagic = 0x020B;

    public static PeMetadata ReadFromFile(string executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            throw new ArgumentException("Executable path must not be empty.", nameof(executablePath));
        }

        byte[] bytes = File.ReadAllBytes(executablePath);
        FileVersionInfo vi = FileVersionInfo.GetVersionInfo(executablePath);
        return ReadFromBytes(executablePath, bytes, vi.FileVersion, vi.ProductVersion, vi.ProductName, vi.CompanyName);
    }

    public static PeMetadata ReadFromBytes(
        string executablePath,
        ReadOnlySpan<byte> bytes,
        string? fileVersion = null,
        string? productVersion = null,
        string? productName = null,
        string? companyName = null)
    {
        if (bytes.Length < 64)
        {
            throw new InvalidDataException("File is too small to be a valid PE executable.");
        }

        ushort dosMagic = BitConverter.ToUInt16(bytes[..2]);
        if (dosMagic != DosMagic)
        {
            throw new InvalidDataException($"Invalid DOS magic: 0x{dosMagic:X4}.");
        }

        uint peOffsetU32 = BitConverter.ToUInt32(bytes.Slice(0x3C, 4));
        if (peOffsetU32 > int.MaxValue || (int)peOffsetU32 + 24 > bytes.Length)
        {
            throw new InvalidDataException("Invalid PE header offset (e_lfanew out of bounds).");
        }

        int peOffset = (int)peOffsetU32;
        uint peSig = BitConverter.ToUInt32(bytes.Slice(peOffset, 4));
        if (peSig != PeSignature)
        {
            throw new InvalidDataException($"Invalid PE signature: 0x{peSig:X8}.");
        }

        int fileHeaderOff = peOffset + 4;
        ushort machine = BitConverter.ToUInt16(bytes.Slice(fileHeaderOff, 2));
        ushort numberOfSections = BitConverter.ToUInt16(bytes.Slice(fileHeaderOff + 2, 2));
        uint timeDateStamp = BitConverter.ToUInt32(bytes.Slice(fileHeaderOff + 4, 4));
        ushort sizeOfOptionalHeader = BitConverter.ToUInt16(bytes.Slice(fileHeaderOff + 16, 2));

        TargetArchitecture arch = ArchitectureDetector.FromMachineType(machine);
        int optOff = fileHeaderOff + 20;
        if (optOff + sizeOfOptionalHeader > bytes.Length || sizeOfOptionalHeader < 72)
        {
            throw new InvalidDataException("PE Optional Header is truncated or invalid.");
        }

        ushort optMagic = BitConverter.ToUInt16(bytes.Slice(optOff, 2));
        if (arch == TargetArchitecture.X86 && optMagic != Pe32Magic)
        {
            throw new InvalidDataException($"PE machine/optional header mismatch: x86 with magic 0x{optMagic:X4}.");
        }
        if (arch == TargetArchitecture.X64 && optMagic != Pe32PlusMagic)
        {
            throw new InvalidDataException($"PE machine/optional header mismatch: x64 with magic 0x{optMagic:X4}.");
        }

        uint imageBase = optMagic == Pe32Magic ? BitConverter.ToUInt32(bytes.Slice(optOff + 28, 4)) : 0u;
        uint sizeOfImage = BitConverter.ToUInt32(bytes.Slice(optOff + 56, 4));
        ushort subsystem = BitConverter.ToUInt16(bytes.Slice(optOff + 68, 2));

        int sectionTableOff = optOff + sizeOfOptionalHeader;
        if (sectionTableOff + (numberOfSections * 40) > bytes.Length)
        {
            throw new InvalidDataException("PE section table extends past end of file.");
        }

        var sections = new List<PeSectionInfo>(numberOfSections);
        for (int i = 0; i < numberOfSections; i++)
        {
            int off = sectionTableOff + (i * 40);
            string name = Encoding.ASCII.GetString(bytes.Slice(off, 8)).TrimEnd('\0');
            uint virtualSize = BitConverter.ToUInt32(bytes.Slice(off + 8, 4));
            uint virtualAddress = BitConverter.ToUInt32(bytes.Slice(off + 12, 4));
            uint rawSize = BitConverter.ToUInt32(bytes.Slice(off + 16, 4));
            uint rawPointer = BitConverter.ToUInt32(bytes.Slice(off + 20, 4));
            uint characteristics = BitConverter.ToUInt32(bytes.Slice(off + 36, 4));
            sections.Add(new PeSectionInfo(name, virtualAddress, virtualSize, rawPointer, rawSize, characteristics));
        }

        return new PeMetadata(
            executablePath,
            bytes.Length,
            arch,
            machine,
            optMagic,
            timeDateStamp,
            DateTimeOffset.FromUnixTimeSeconds(timeDateStamp),
            sizeOfImage,
            imageBase,
            subsystem,
            fileVersion,
            productVersion,
            productName,
            companyName,
            sections);
    }
}
