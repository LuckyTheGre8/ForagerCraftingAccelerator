using System.ComponentModel;
using System.Diagnostics;

namespace ForagerCraftingAccelerator.Core.ProcessDiscovery;

public interface IProcessDiscoveryService
{
    IReadOnlyList<ForagerProcessInfo> FindForagerProcesses();
    ForagerProcessInfo? TryGetProcessById(int processId);
}

/// <summary>
/// Discovers running Forager.exe processes without modifying or injecting into them.
/// </summary>
public sealed class ProcessDiscoveryService : IProcessDiscoveryService
{
    public const string DefaultProcessName = "Forager";

    public IReadOnlyList<ForagerProcessInfo> FindForagerProcesses()
    {
        var results = new List<ForagerProcessInfo>();
        Process[] processes = Process.GetProcessesByName(DefaultProcessName);
        foreach (Process process in processes)
        {
            using (process)
            {
                results.Add(CreateSnapshot(process));
            }
        }

        return results.OrderBy(p => p.ProcessId).ToList();
    }

    public ForagerProcessInfo? TryGetProcessById(int processId)
    {
        if (processId <= 0)
        {
            return null;
        }

        try
        {
            using Process process = Process.GetProcessById(processId);
            if (process.HasExited)
            {
                return null;
            }

            return CreateSnapshot(process);
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
        catch (Win32Exception)
        {
            return null;
        }
    }

    private static ForagerProcessInfo CreateSnapshot(Process process)
    {
        string? exePath = null;
        bool accessible = true;

        try
        {
            exePath = process.MainModule?.FileName;
        }
        catch (Win32Exception)
        {
            accessible = false;
        }
        catch (InvalidOperationException)
        {
            accessible = false;
        }

        string title = string.Empty;
        try
        {
            title = process.MainWindowTitle ?? string.Empty;
        }
        catch (InvalidOperationException)
        {
        }

        return new ForagerProcessInfo(
            process.Id,
            process.ProcessName,
            exePath,
            title,
            accessible);
    }
}
