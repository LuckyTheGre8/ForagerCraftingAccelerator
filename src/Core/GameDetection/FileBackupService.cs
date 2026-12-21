using System.Text.Json;
using ForagerCraftingAccelerator.Core.GameDetection;

namespace ForagerCraftingAccelerator.Core.GameDetection;

public sealed record BackupManifest(
    string OriginalPath,
    string BackupPath,
    string ManifestPath,
    DateTimeOffset CreatedUtc,
    string OriginalSha256,
    long SizeBytes);

/// <summary>
/// Creates SHA-256-verified backups and performs atomic restores before any persistent
/// file modification. Runtime-only hooking is preferred; this utility guards edge cases.
/// </summary>
public static class FileBackupService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static BackupManifest CreateBackup(string originalPath, string backupDirectory)
    {
        if (string.IsNullOrWhiteSpace(originalPath) || !File.Exists(originalPath))
        {
            throw new FileNotFoundException("Original file does not exist.", originalPath);
        }

        Directory.CreateDirectory(backupDirectory);

        string fullOriginal = Path.GetFullPath(originalPath);
        string originalHash = GameFingerprintCalculator.ComputeFileSha256Hex(fullOriginal);
        long sizeBytes = new FileInfo(fullOriginal).Length;

        string stamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff");
        string fileName = Path.GetFileName(fullOriginal);
        string backupPath = Path.Combine(backupDirectory, $"{fileName}.{stamp}.bak");
        string manifestPath = $"{backupPath}.manifest.json";

        string tempBackup = $"{backupPath}.tmp";
        File.Copy(fullOriginal, tempBackup, overwrite: true);
        string copiedHash = GameFingerprintCalculator.ComputeFileSha256Hex(tempBackup);
        if (!string.Equals(copiedHash, originalHash, StringComparison.Ordinal))
        {
            File.Delete(tempBackup);
            throw new IOException("Backup verification failed: SHA-256 mismatch after copy.");
        }

        File.Move(tempBackup, backupPath, overwrite: true);

        var manifest = new BackupManifest(
            fullOriginal,
            backupPath,
            manifestPath,
            DateTimeOffset.UtcNow,
            originalHash,
            sizeBytes);

        string tempManifest = $"{manifestPath}.tmp";
        File.WriteAllText(tempManifest, JsonSerializer.Serialize(manifest, JsonOptions));
        File.Move(tempManifest, manifestPath, overwrite: true);

        return manifest;
    }

    public static bool VerifyBackup(BackupManifest manifest)
    {
        if (!File.Exists(manifest.BackupPath))
        {
            return false;
        }

        string actualHash = GameFingerprintCalculator.ComputeFileSha256Hex(manifest.BackupPath);
        return string.Equals(actualHash, manifest.OriginalSha256, StringComparison.Ordinal);
    }

    public static void RestoreBackup(BackupManifest manifest)
    {
        if (!VerifyBackup(manifest))
        {
            throw new InvalidDataException("Refusing to restore: backup file is missing or SHA-256 does not match manifest.");
        }

        string? targetDir = Path.GetDirectoryName(manifest.OriginalPath);
        if (string.IsNullOrEmpty(targetDir))
        {
            throw new InvalidOperationException("Target directory is invalid.");
        }

        Directory.CreateDirectory(targetDir);
        string tempRestore = $"{manifest.OriginalPath}.restore.tmp";
        File.Copy(manifest.BackupPath, tempRestore, overwrite: true);

        string tempHash = GameFingerprintCalculator.ComputeFileSha256Hex(tempRestore);
        if (!string.Equals(tempHash, manifest.OriginalSha256, StringComparison.Ordinal))
        {
            File.Delete(tempRestore);
            throw new IOException("Restore verification failed: staged file SHA-256 mismatch.");
        }

        File.Move(tempRestore, manifest.OriginalPath, overwrite: true);
    }

    public static BackupManifest LoadManifest(string manifestPath)
    {
        string json = File.ReadAllText(manifestPath);
        return JsonSerializer.Deserialize<BackupManifest>(json)
            ?? throw new InvalidDataException("Backup manifest could not be parsed.");
    }
}
