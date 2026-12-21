using System.Text.Json.Serialization;

namespace ForagerCraftingAccelerator.Core.VersionProfiles;

public sealed record VersionProfile
{
    public const int CurrentSchemaVersion = 1;

    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; init; }

    [JsonPropertyName("profileId")]
    public string ProfileId { get; init; } = string.Empty;

    [JsonPropertyName("gameVersion")]
    public string GameVersion { get; init; } = string.Empty;

    [JsonPropertyName("architecture")]
    public string Architecture { get; init; } = string.Empty;

    [JsonPropertyName("hashes")]
    public ProfileHashes Hashes { get; init; } = new();

    [JsonPropertyName("runtime")]
    public ProfileRuntime Runtime { get; init; } = new();

    [JsonPropertyName("modules")]
    public List<string> Modules { get; init; } = [];

    [JsonPropertyName("structures")]
    public Dictionary<string, ProfileStructureInfo> Structures { get; init; } = [];

    [JsonPropertyName("hooks")]
    public List<ProfileHookEntry> Hooks { get; init; } = [];

    [JsonPropertyName("notes")]
    public string Notes { get; init; } = string.Empty;
}

public sealed record ProfileHashes
{
    [JsonPropertyName("exeSha256")]
    public string ExeSha256 { get; init; } = string.Empty;

    [JsonPropertyName("textSha256")]
    public string TextSha256 { get; init; } = string.Empty;

    [JsonPropertyName("dataWinSha256")]
    public string? DataWinSha256 { get; init; }
}

public sealed record ProfileRuntime
{
    [JsonPropertyName("engine")]
    public string Engine { get; init; } = string.Empty;

    [JsonPropertyName("version")]
    public string Version { get; init; } = string.Empty;
}

public sealed record ProfileStructureInfo
{
    [JsonPropertyName("verified")]
    public bool Verified { get; init; }

    [JsonPropertyName("sizeBytes")]
    public int SizeBytes { get; init; }

    [JsonPropertyName("fields")]
    public Dictionary<string, object> Fields { get; init; } = [];
}

public sealed record ProfileHookEntry
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    [JsonPropertyName("category")]
    public string Category { get; init; } = string.Empty;

    [JsonPropertyName("rva")]
    public string Rva { get; init; } = string.Empty;

    [JsonPropertyName("signature")]
    public string Signature { get; init; } = string.Empty;

    [JsonPropertyName("expectedPrologueBytes")]
    public string ExpectedPrologueBytes { get; init; } = string.Empty;

    [JsonPropertyName("requireExactRvaMatch")]
    public bool RequireExactRvaMatch { get; init; } = true;

    [JsonPropertyName("callingConvention")]
    public string CallingConvention { get; init; } = string.Empty;

    [JsonPropertyName("timerModel")]
    public string TimerModel { get; init; } = string.Empty;

    [JsonPropertyName("verified")]
    public bool Verified { get; init; }

    [JsonPropertyName("notes")]
    public string Notes { get; init; } = string.Empty;
}
