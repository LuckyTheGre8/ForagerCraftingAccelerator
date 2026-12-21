using System.Diagnostics;

namespace ForagerCraftingAccelerator.Core.ProcessDiscovery;

/// <summary>
/// Launches Forager.exe from an explicit path and waits for initial window readiness
/// without modifying game files.
/// </summary>
public sealed class GameLauncher
{
    private readonly IProcessDiscoveryService _discovery;

    public GameLauncher(IProcessDiscoveryService discovery)
    {
        _discovery = discovery;
    }

    public async Task<ForagerProcessInfo?> LaunchAndWaitReadyAsync(
        string executablePath,
        int timeoutMs = 15000,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
        {
            throw new FileNotFoundException("Forager executable not found.", executablePath);
        }

        string? workingDir = Path.GetDirectoryName(executablePath);
        using Process? started = Process.Start(new ProcessStartInfo
        {
            FileName = executablePath,
            WorkingDirectory = workingDir ?? string.Empty,
            UseShellExecute = true
        });

        if (started is null)
        {
            return null;
        }

        var deadline = DateTimeOffset.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTimeOffset.UtcNow < deadline && !cancellationToken.IsCancellationRequested)
        {
            if (started.HasExited)
            {
                return null;
            }

            ForagerProcessInfo? info = _discovery.TryGetProcessById(started.Id);
            if (info is not null && !string.IsNullOrWhiteSpace(info.ExecutablePath) && info.IsAccessible)
            {
                return info;
            }

            await Task.Delay(250, cancellationToken).ConfigureAwait(false);
        }

        return _discovery.TryGetProcessById(started.Id);
    }
}
