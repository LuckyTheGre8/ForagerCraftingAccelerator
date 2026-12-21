namespace ForagerCraftingAccelerator.Core.ProcessDiscovery;

/// <summary>
/// Snapshot of a discovered Forager process candidate.
/// </summary>
public sealed record ForagerProcessInfo(
    int ProcessId,
    string ProcessName,
    string? ExecutablePath,
    string WindowTitle,
    bool IsAccessible);
