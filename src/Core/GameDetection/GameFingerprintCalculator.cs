using System.Security.Cryptography;
using System.Text;

namespace ForagerCraftingAccelerator.Core.GameDetection;

public sealed record GameFingerprints(
    string ExeSha256,
    string TextSectionSha256,
    int TextSectionHashLength,
    bool DataWinPresent,
    long DataWinSize,
    string? DataWinSha256,
    bool DataWinLooksGameMaker,
    bool DataWinHasBytecodeCodeChunk);

/// <summary>
/// Computes deterministic lowercase SHA-256 fingerprints for Forager.exe, its .text section
/// (using min(VirtualSize, RawSize) on disk per INSTRUCTIONS.md §1.2), and optional data.win.
/// </summary>
public static class GameFingerprintCalculator
{
    public static GameFingerprints ComputeForExecutable(string executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
        {
            throw new FileNotFoundException("Target executable not found.", executablePath);
        }

        byte[] exeBytes = File.ReadAllBytes(executablePath);
        PeMetadata metadata = PeMetadataReader.ReadFromBytes(executablePath, exeBytes);
        string exeHash = ComputeSha256Hex(exeBytes);

        PeSectionInfo? text = metadata.TextSection
            ?? throw new InvalidDataException("Executable does not contain a .text section.");

        uint hashLenU32 = text.DeterministicHashLength;
        if ((ulong)text.RawPointer + hashLenU32 > (ulong)exeBytes.Length || hashLenU32 > int.MaxValue)
        {
            throw new InvalidDataException("Executable .text section bounds exceed file length.");
        }

        int hashLen = (int)hashLenU32;
        string textHash = ComputeSha256Hex(exeBytes.AsSpan((int)text.RawPointer, hashLen));

        string? gameDir = Path.GetDirectoryName(executablePath);
        string? dataWinPath = string.IsNullOrEmpty(gameDir) ? null : Path.Combine(gameDir, "data.win");
        bool dataWinPresent = dataWinPath is not null && File.Exists(dataWinPath);

        long dataWinSize = 0;
        string? dataWinHash = null;
        bool looksGm = false;
        bool hasCodeChunk = false;

        if (dataWinPresent && dataWinPath is not null)
        {
            using FileStream fs = File.OpenRead(dataWinPath);
            dataWinSize = fs.Length;
            dataWinHash = Convert.ToHexStringLower(SHA256.HashData(fs));
            fs.Position = 0;
            (looksGm, hasCodeChunk) = InspectDataWinChunks(fs);
        }

        return new GameFingerprints(
            exeHash,
            textHash,
            hashLen,
            dataWinPresent,
            dataWinSize,
            dataWinHash,
            looksGm,
            hasCodeChunk);
    }

    public static string ComputeSha256Hex(ReadOnlySpan<byte> data) =>
        Convert.ToHexStringLower(SHA256.HashData(data));

    public static string ComputeFileSha256Hex(string filePath)
    {
        using FileStream fs = File.OpenRead(filePath);
        return Convert.ToHexStringLower(SHA256.HashData(fs));
    }

    private static (bool LooksGameMaker, bool HasCodeChunk) InspectDataWinChunks(Stream stream)
    {
        if (stream.Length < 16)
        {
            return (false, false);
        }

        Span<byte> hdr = stackalloc byte[8];
        if (stream.Read(hdr) != 8)
        {
            return (false, false);
        }

        string form = Encoding.ASCII.GetString(hdr[..4]);
        if (form != "FORM")
        {
            return (false, false);
        }

        bool hasGen8 = false;
        bool hasCode = false;
        stream.Position = 8;

        while (stream.Position + 8 <= stream.Length)
        {
            if (stream.Read(hdr) != 8)
            {
                break;
            }

            string chunkName = Encoding.ASCII.GetString(hdr[..4]);
            uint chunkSize = BitConverter.ToUInt32(hdr[4..]);
            if (chunkName == "GEN8")
            {
                hasGen8 = true;
            }
            else if (chunkName == "CODE")
            {
                hasCode = chunkSize > 8;
            }

            long nextPos = stream.Position + chunkSize;
            if (nextPos > stream.Length || nextPos <= stream.Position)
            {
                break;
            }

            stream.Position = nextPos;
        }

        return (hasGen8, hasCode);
    }
}
