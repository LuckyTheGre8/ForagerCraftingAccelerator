using ForagerCraftingAccelerator.Core.GameDetection;
using Xunit;

namespace ForagerCraftingAccelerator.Core.Tests;

[Trait("Category", "Unit")]
public sealed class FileBackupServiceTests
{
    [Fact]
    public void CreateVerifyAndRestoreBackup_RoundTripsOriginalContent()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"fca-backup-test-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempRoot);
            string originalFile = Path.Combine(tempRoot, "sample.bin");
            string backupDir = Path.Combine(tempRoot, "backups");
            byte[] originalBytes = [1, 2, 3, 4, 5, 6, 7, 8];
            File.WriteAllBytes(originalFile, originalBytes);

            BackupManifest manifest = FileBackupService.CreateBackup(originalFile, backupDir);
            Assert.True(FileBackupService.VerifyBackup(manifest));

            // Mutate original and restore.
            File.WriteAllBytes(originalFile, [99, 98, 97]);
            FileBackupService.RestoreBackup(manifest);
            Assert.Equal(originalBytes, File.ReadAllBytes(originalFile));

            // Corrupt backup and ensure restore refuses.
            File.WriteAllBytes(manifest.BackupPath, [0, 0, 0]);
            Assert.False(FileBackupService.VerifyBackup(manifest));
            Assert.Throws<InvalidDataException>(() => FileBackupService.RestoreBackup(manifest));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }
}
