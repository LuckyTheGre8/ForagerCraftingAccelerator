using System.Text.Json;

namespace ForagerCraftingAccelerator.Core.MemoryScanner;

public enum DiscoveryStep
{
    IdleBaseline = 0,
    StartSingleCraft = 1,
    WaitAndRefine = 2,
    PauseAndCheckUnchanged = 3,
    ResumeAndCheckChanged = 4,
    TestDifferentRecipe = 5,
    CheckPerStationVsGlobal = 6,
    ReadyForWriteTrace = 7
}

public sealed record DiscoveryCandidateEvidence(
    ulong SessionAddress,
    string ValueType,
    string Category,
    bool ChangedWhileCrafting,
    bool StoppedWhenPaused,
    bool ResumedWhenActive,
    bool ScalesWithRecipe,
    bool IsPerStation,
    string Notes);

public sealed record DiscoveryEvidenceReport(
    DateTimeOffset CreatedUtc,
    string ExeSha256,
    string Category,
    IReadOnlyList<DiscoveryCandidateEvidence> Candidates);

/// <summary>
/// Guides the user through AGENTS.md §5 dynamic timer verification and exports JSON evidence
/// so candidates are properly vetted before promotion into a version profile.
/// </summary>
public sealed class GuidedTimerDiscovery
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public DiscoveryStep CurrentStep { get; private set; } = DiscoveryStep.IdleBaseline;

    public string GetStepInstruction() => CurrentStep switch
    {
        DiscoveryStep.IdleBaseline => "1. Ensure no crafting is active on the target station, then run First Scan (Unknown initial value).",
        DiscoveryStep.StartSingleCraft => "2. Start crafting exactly 1 known item on the target station.",
        DiscoveryStep.WaitAndRefine => "3. Wait 1–2 seconds, then run Next Scan (Increased / Decreased / Changed).",
        DiscoveryStep.PauseAndCheckUnchanged => "4. Pause the game (or let crafting finish) and run Next Scan (Unchanged).",
        DiscoveryStep.ResumeAndCheckChanged => "5. Resume / start a second craft and run Next Scan (Changed).",
        DiscoveryStep.TestDifferentRecipe => "6. Start a slower recipe and verify rate/range differs proportionally.",
        DiscoveryStep.CheckPerStationVsGlobal => "7. Start a second identical station to verify whether the address is per-station or global.",
        DiscoveryStep.ReadyForWriteTrace => "8. Export evidence JSON and trace writes (x32dbg / Cheat Engine) to find the exact .text RVA.",
        _ => string.Empty
    };

    public DiscoveryStep Advance()
    {
        if (CurrentStep < DiscoveryStep.ReadyForWriteTrace)
        {
            CurrentStep++;
        }
        return CurrentStep;
    }

    public void Reset() => CurrentStep = DiscoveryStep.IdleBaseline;

    public static void ExportEvidence(string outputPath, DiscoveryEvidenceReport report)
    {
        string? dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string tempPath = $"{outputPath}.tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(report, JsonOptions));
        File.Move(tempPath, outputPath, overwrite: true);
    }
}
