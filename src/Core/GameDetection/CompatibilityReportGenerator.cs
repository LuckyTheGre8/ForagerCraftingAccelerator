using ForagerCraftingAccelerator.Core.VersionProfiles;

namespace ForagerCraftingAccelerator.Core.GameDetection;

public enum GameCompatibilityStatus
{
    NotDetected = 0,
    Detected = 1,
    Compatible = 2,
    UnsupportedBuild = 3
}

public enum SelectedBackend
{
    None = 0,
    NativeYycRuntime = 1,
    GuidedMemoryDiscovery = 2
}

public sealed record GameBuildInfo(
    string ExecutablePath,
    PeMetadata Metadata,
    GameFingerprints Fingerprints,
    DirectoryInspectionResult DirectoryInspection);

public sealed record CompatibilityReport(
    GameCompatibilityStatus Status,
    SelectedBackend Backend,
    string Summary,
    GameBuildInfo? BuildInfo,
    ProfileMatchResult? ProfileMatch,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> ProfileLoadErrors);

/// <summary>
/// Produces an honest, evidence-based compatibility report combining PE metadata,
/// SHA-256 fingerprints, directory conflicts, and strict version profile matching.
/// </summary>
public static class CompatibilityReportGenerator
{
    public static CompatibilityReport EvaluateExecutable(string? executablePath, string profilesDirectory)
    {
        if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
        {
            return new CompatibilityReport(
                GameCompatibilityStatus.NotDetected,
                SelectedBackend.None,
                "Forager.exe was not detected.",
                null,
                null,
                [],
                []);
        }

        PeMetadata metadata = PeMetadataReader.ReadFromFile(executablePath);
        GameFingerprints fingerprints = GameFingerprintCalculator.ComputeForExecutable(executablePath);
        DirectoryInspectionResult dirInfo = GameModuleInspector.InspectGameDirectory(executablePath);
        var buildInfo = new GameBuildInfo(executablePath, metadata, fingerprints, dirInfo);

        var warnings = new List<string>(dirInfo.Warnings);
        if (fingerprints.DataWinHasBytecodeCodeChunk)
        {
            warnings.Add("data.win contains a populated CODE chunk (possible VM bytecode build rather than YYC).");
        }

        ProfileLoadResult loaded = VersionProfileMatcher.LoadDirectory(profilesDirectory);
        var loadErrors = loaded.Errors.Select(e => $"{Path.GetFileName(e.FilePath)}: {e.Reason}").ToList();

        if (metadata.Architecture is not (TargetArchitecture.X86 or TargetArchitecture.X64))
        {
            return new CompatibilityReport(
                GameCompatibilityStatus.UnsupportedBuild,
                SelectedBackend.None,
                $"Unsupported executable architecture: {metadata.Architecture}.",
                buildInfo,
                null,
                warnings,
                loadErrors);
        }

        ProfileMatchResult match = VersionProfileMatcher.Match(loaded.Profiles, metadata.Architecture, fingerprints);
        if (match.IsMatch && match.VerifiedHooks.Count > 0)
        {
            return new CompatibilityReport(
                GameCompatibilityStatus.Compatible,
                SelectedBackend.NativeYycRuntime,
                match.Reason,
                buildInfo,
                match,
                warnings,
                loadErrors);
        }

        string fallbackReason = match.IsMatch
            ? $"Matched profile '{match.MatchedProfile?.ProfileId}', but 0 hooks are verified yet. Native patching disabled; read-only Guided Memory Discovery available."
            : $"{match.Reason} Native patching disabled; read-only Guided Memory Discovery available.";

        return new CompatibilityReport(
            GameCompatibilityStatus.UnsupportedBuild,
            SelectedBackend.GuidedMemoryDiscovery,
            fallbackReason,
            buildInfo,
            match,
            warnings,
            loadErrors);
    }
}
