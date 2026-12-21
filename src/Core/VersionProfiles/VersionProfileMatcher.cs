using System.Text.Json;
using System.Text.RegularExpressions;
using ForagerCraftingAccelerator.Core.GameDetection;

namespace ForagerCraftingAccelerator.Core.VersionProfiles;

public sealed record ProfileLoadError(string FilePath, string Reason);

public sealed record ProfileLoadResult(
    IReadOnlyList<VersionProfile> Profiles,
    IReadOnlyList<ProfileLoadError> Errors);

public sealed record ProfileMatchResult(
    bool IsMatch,
    VersionProfile? MatchedProfile,
    string Reason,
    IReadOnlyList<string> VerifiedHooks,
    IReadOnlyList<string> SkippedUnverifiedHooks);

/// <summary>
/// Loads and strictly validates JSON version profiles against target build fingerprints.
/// Unknown or mismatched builds are NEVER matched automatically.
/// </summary>
public static partial class VersionProfileMatcher
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false
    };

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex Sha256Regex();

    public static ProfileLoadResult LoadDirectory(string directoryPath)
    {
        var profiles = new List<VersionProfile>();
        var errors = new List<ProfileLoadError>();

        if (string.IsNullOrWhiteSpace(directoryPath) || !Directory.Exists(directoryPath))
        {
            return new ProfileLoadResult(profiles, errors);
        }

        foreach (string file in Directory.EnumerateFiles(directoryPath, "*.json", SearchOption.TopDirectoryOnly)
                     .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            string fileName = Path.GetFileName(file);
            if (string.Equals(fileName, "schema.json", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                string json = File.ReadAllText(file);
                VersionProfile? profile = JsonSerializer.Deserialize<VersionProfile>(json, SerializerOptions);
                string? validationError = ValidateProfileStructure(profile);
                if (validationError is not null)
                {
                    errors.Add(new ProfileLoadError(file, validationError));
                    continue;
                }

                profiles.Add(profile!);
            }
            catch (JsonException ex)
            {
                errors.Add(new ProfileLoadError(file, $"Invalid JSON: {ex.Message}"));
            }
            catch (IOException ex)
            {
                errors.Add(new ProfileLoadError(file, $"I/O error: {ex.Message}"));
            }
        }

        return new ProfileLoadResult(profiles, errors);
    }

    public static string? ValidateProfileStructure(VersionProfile? profile)
    {
        if (profile is null)
        {
            return "Profile deserialized to null.";
        }
        if (profile.SchemaVersion != VersionProfile.CurrentSchemaVersion)
        {
            return $"Unsupported schemaVersion {profile.SchemaVersion} (expected {VersionProfile.CurrentSchemaVersion}).";
        }
        if (string.IsNullOrWhiteSpace(profile.ProfileId))
        {
            return "profileId is required.";
        }

        TargetArchitecture arch = ArchitectureDetector.ParseProfileString(profile.Architecture);
        if (arch is not (TargetArchitecture.X86 or TargetArchitecture.X64))
        {
            return $"Unsupported architecture '{profile.Architecture}'.";
        }

        if (!Sha256Regex().IsMatch(profile.Hashes.ExeSha256))
        {
            return "hashes.exeSha256 must be 64 lowercase hex characters.";
        }
        if (!Sha256Regex().IsMatch(profile.Hashes.TextSha256))
        {
            return "hashes.textSha256 must be 64 lowercase hex characters.";
        }
        if (profile.Hashes.DataWinSha256 is not null && !Sha256Regex().IsMatch(profile.Hashes.DataWinSha256))
        {
            return "hashes.dataWinSha256 must be null or 64 lowercase hex characters.";
        }

        return null;
    }

    public static ProfileMatchResult Match(
        IEnumerable<VersionProfile> profiles,
        TargetArchitecture targetArch,
        GameFingerprints fingerprints)
    {
        foreach (VersionProfile profile in profiles)
        {
            TargetArchitecture profileArch = ArchitectureDetector.ParseProfileString(profile.Architecture);
            if (profileArch != targetArch)
            {
                continue;
            }

            if (!string.Equals(profile.Hashes.ExeSha256, fingerprints.ExeSha256, StringComparison.Ordinal))
            {
                continue;
            }

            if (!string.Equals(profile.Hashes.TextSha256, fingerprints.TextSectionSha256, StringComparison.Ordinal))
            {
                continue;
            }

            if (profile.Hashes.DataWinSha256 is not null &&
                !string.Equals(profile.Hashes.DataWinSha256, fingerprints.DataWinSha256, StringComparison.Ordinal))
            {
                continue;
            }

            var verifiedHooks = profile.Hooks.Where(h => h.Verified).Select(h => h.Id).ToList();
            var skippedHooks = profile.Hooks.Where(h => !h.Verified).Select(h => h.Id).ToList();

            return new ProfileMatchResult(
                true,
                profile,
                $"Matched verified profile '{profile.ProfileId}' ({profile.GameVersion}, {profile.Architecture}).",
                verifiedHooks,
                skippedHooks);
        }

        return new ProfileMatchResult(
            false,
            null,
            $"No verified profile matches architecture '{ArchitectureDetector.ToProfileString(targetArch)}' and exe SHA-256 '{fingerprints.ExeSha256}'.",
            [],
            []);
    }
}
