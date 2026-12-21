using System.Text.Json;
using ForagerCraftingAccelerator.Core.IPC;

namespace ForagerCraftingAccelerator.Core.Configuration;

public sealed class CategoryConfig
{
    public bool Enabled { get; set; }
    public double? MultiplierOverride { get; set; }
}

public sealed class AcceleratorConfig
{
    public const double MinMultiplier = 1.0;
    public const double MaxMultiplier = 1000.0;

    public static readonly double[] SpeedPresets = [1.0, 2.0, 5.0, 10.0, 25.0, 50.0, 100.0];

    public double GlobalMultiplier { get; set; } = 1.0;
    public bool InstantMode { get; set; }
    public string? LastGameExecutablePath { get; set; }
    public bool EnableFileLogging { get; set; }

    public Dictionary<CraftCategory, CategoryConfig> Categories { get; set; } = CreateDefaultCategories();

    public static Dictionary<CraftCategory, CategoryConfig> CreateDefaultCategories() => new()
    {
        [CraftCategory.Workbench] = new() { Enabled = true },
        [CraftCategory.ForgeFurnace] = new() { Enabled = true },
        [CraftCategory.Industrial] = new() { Enabled = true },
        [CraftCategory.Automated] = new() { Enabled = false },
        [CraftCategory.Queue] = new() { Enabled = true }
    };
}

public sealed record ConfigValidationResult(bool IsValid, IReadOnlyList<string> Errors);

/// <summary>
/// Validates and atomically persists AcceleratorConfig (write temp -> flush -> atomic move).
/// </summary>
public static class ConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static ConfigValidationResult ValidateMultiplier(double value, string fieldName = "Multiplier")
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return new ConfigValidationResult(false, [$"{fieldName} must be a finite number."]);
        }
        if (value < AcceleratorConfig.MinMultiplier || value > AcceleratorConfig.MaxMultiplier)
        {
            return new ConfigValidationResult(false,
                [$"{fieldName} must be between {AcceleratorConfig.MinMultiplier:0.#} and {AcceleratorConfig.MaxMultiplier:0.#}."]);
        }
        return new ConfigValidationResult(true, []);
    }

    public static ConfigValidationResult Validate(AcceleratorConfig config)
    {
        var errors = new List<string>();
        errors.AddRange(ValidateMultiplier(config.GlobalMultiplier, "GlobalMultiplier").Errors);

        foreach (var (category, catConfig) in config.Categories)
        {
            if (catConfig.MultiplierOverride.HasValue)
            {
                errors.AddRange(ValidateMultiplier(catConfig.MultiplierOverride.Value, $"{category}.MultiplierOverride").Errors);
            }
        }

        return new ConfigValidationResult(errors.Count == 0, errors);
    }

    public static AcceleratorConfig Load(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return new AcceleratorConfig();
        }

        try
        {
            string json = File.ReadAllText(filePath);
            AcceleratorConfig? loaded = JsonSerializer.Deserialize<AcceleratorConfig>(json, JsonOptions);
            if (loaded is null)
            {
                return new AcceleratorConfig();
            }

            loaded.Categories ??= AcceleratorConfig.CreateDefaultCategories();
            foreach (CraftCategory cat in Enum.GetValues<CraftCategory>())
            {
                loaded.Categories.TryAdd(cat, new CategoryConfig());
            }

            ConfigValidationResult validation = Validate(loaded);
            return validation.IsValid ? loaded : new AcceleratorConfig();
        }
        catch (JsonException)
        {
            return new AcceleratorConfig();
        }
        catch (IOException)
        {
            return new AcceleratorConfig();
        }
    }

    public static void Save(string filePath, AcceleratorConfig config)
    {
        ConfigValidationResult validation = Validate(config);
        if (!validation.IsValid)
        {
            throw new ArgumentException($"Invalid configuration: {string.Join(" ", validation.Errors)}", nameof(config));
        }

        string? dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string tempPath = $"{filePath}.tmp";
        string json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, filePath, overwrite: true);
    }
}
