using System.ComponentModel;
using System.Diagnostics;

namespace ForagerCraftingAccelerator.Core.GameDetection;

public sealed record LoadedModuleInfo(string Name, string FilePath, long BaseAddress, int ModuleMemorySize);

public sealed record DirectoryInspectionResult(
    bool HasVersionDllProxy,
    bool HasModsDirectory,
    IReadOnlyList<string> BundledDlls,
    IReadOnlyList<string> ModEntries,
    IReadOnlyList<string> Warnings);

/// <summary>
/// Read-only inspection of game folder DLLs, existing mods, and loaded process modules.
/// Flags proxy DLL conflicts (e.g., third-party version.dll) before any loading occurs.
/// </summary>
public static class GameModuleInspector
{
    public static DirectoryInspectionResult InspectGameDirectory(string executablePath)
    {
        string? gameDir = Path.GetDirectoryName(executablePath);
        if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir))
        {
            return new DirectoryInspectionResult(false, false, [], [], ["Game directory could not be accessed."]);
        }

        var dlls = Directory.EnumerateFiles(gameDir, "*.dll", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileName)
            .Where(name => !string.IsNullOrEmpty(name))
            .Select(name => name!)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        bool hasVersionDll = dlls.Any(d => string.Equals(d, "version.dll", StringComparison.OrdinalIgnoreCase));
        var warnings = new List<string>();
        if (hasVersionDll)
        {
            warnings.Add("Existing version.dll detected in game directory. Refusing to overwrite a third-party proxy DLL.");
        }

        string modsDir = Path.Combine(gameDir, "mods");
        bool hasModsDir = Directory.Exists(modsDir);
        var modEntries = hasModsDir
            ? Directory.EnumerateFileSystemEntries(modsDir)
                .Select(Path.GetFileName)
                .Where(name => !string.IsNullOrEmpty(name))
                .Select(name => name!)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToList()
            : [];

        if (modEntries.Count > 0)
        {
            warnings.Add($"Detected {modEntries.Count} existing item(s) in mods/ directory.");
        }

        return new DirectoryInspectionResult(hasVersionDll, hasModsDir, dlls, modEntries, warnings);
    }

    public static IReadOnlyList<LoadedModuleInfo> EnumerateLoadedModules(int processId, bool excludeSystemDirectory = false)
    {
        var results = new List<LoadedModuleInfo>();
        string systemDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

        try
        {
            using Process proc = Process.GetProcessById(processId);
            foreach (ProcessModule module in proc.Modules)
            {
                string filePath = module.FileName ?? string.Empty;
                if (excludeSystemDirectory &&
                    filePath.StartsWith(systemDir, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                results.Add(new LoadedModuleInfo(
                    module.ModuleName ?? string.Empty,
                    filePath,
                    module.BaseAddress.ToInt64(),
                    module.ModuleMemorySize));
            }
        }
        catch (ArgumentException)
        {
        }
        catch (InvalidOperationException)
        {
        }
        catch (Win32Exception)
        {
        }

        return results;
    }
}
