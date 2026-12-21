using ForagerCraftingAccelerator.Core.GameDetection;

namespace ForagerCraftingAccelerator.Core.ProcessDiscovery;

public sealed record ProxyConflictResult(bool HasConflict, string Message, string? ExistingSha256);

/// <summary>
/// Detects existing third-party proxy DLLs (such as version.dll) in the game directory
/// and refuses to overwrite them (AGENTS.md §9 & INSTRUCTIONS.md §8.3).
/// </summary>
public static class ProxyConflictGuard
{
    public static ProxyConflictResult CheckVersionDll(string gameExecutablePath, string? knownOwnProxySha256 = null)
    {
        string? gameDir = Path.GetDirectoryName(gameExecutablePath);
        if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir))
        {
            return new ProxyConflictResult(false, "Game directory unavailable.", null);
        }

        string versionDllPath = Path.Combine(gameDir, "version.dll");
        if (!File.Exists(versionDllPath))
        {
            return new ProxyConflictResult(false, "No version.dll conflict detected.", null);
        }

        string actualHash = GameFingerprintCalculator.ComputeFileSha256Hex(versionDllPath);
        if (!string.IsNullOrEmpty(knownOwnProxySha256) &&
            string.Equals(actualHash, knownOwnProxySha256, StringComparison.OrdinalIgnoreCase))
        {
            return new ProxyConflictResult(false, "Existing version.dll matches our verified proxy hash.", actualHash);
        }

        return new ProxyConflictResult(
            true,
            $"Existing third-party version.dll detected (SHA-256: {actualHash}). Refusing to overwrite.",
            actualHash);
    }
}
