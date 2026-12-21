using System.Text.Json.Serialization;

namespace ForagerCraftingAccelerator.Core.IPC;

public static class IpcCommands
{
    public const string Hello = "HELLO";
    public const string GetStatus = "GET_STATUS";
    public const string GetGameInfo = "GET_GAME_INFO";
    public const string SetMultiplier = "SET_MULTIPLIER";
    public const string SetCategoryMultiplier = "SET_CATEGORY_MULTIPLIER";
    public const string SetInstantMode = "SET_INSTANT_MODE";
    public const string EnableHook = "ENABLE_HOOK";
    public const string DisableHook = "DISABLE_HOOK";
    public const string GetHookStatus = "GET_HOOK_STATUS";
    public const string Restore = "RESTORE";
    public const string Shutdown = "SHUTDOWN";
}

public sealed record HelloRequest([property: JsonPropertyName("clientVersion")] string ClientVersion);

public sealed record HelloResponse(
    [property: JsonPropertyName("protocolVersion")] int ProtocolVersion,
    [property: JsonPropertyName("dllArch")] string DllArch,
    [property: JsonPropertyName("targetPid")] int TargetPid,
    [property: JsonPropertyName("exeSha256")] string ExeSha256,
    [property: JsonPropertyName("textSha256")] string TextSha256,
    [property: JsonPropertyName("profileId")] string ProfileId,
    [property: JsonPropertyName("compatible")] bool Compatible);

public sealed record CategoryStatusPayload(
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("enabled")] bool Enabled,
    [property: JsonPropertyName("multiplier")] double? Multiplier,
    [property: JsonPropertyName("effectiveMultiplier")] double EffectiveMultiplier,
    [property: JsonPropertyName("callCount")] ulong CallCount);

public sealed record StatusResponse(
    [property: JsonPropertyName("masterEnabled")] bool MasterEnabled,
    [property: JsonPropertyName("globalMultiplier")] double GlobalMultiplier,
    [property: JsonPropertyName("instantMode")] bool InstantMode,
    [property: JsonPropertyName("hooksInstalled")] int HooksInstalled,
    [property: JsonPropertyName("categories")] IReadOnlyList<CategoryStatusPayload> Categories);

public sealed record GameInfoResponse(
    [property: JsonPropertyName("exePath")] string ExePath,
    [property: JsonPropertyName("arch")] string Arch,
    [property: JsonPropertyName("peTimestamp")] uint PeTimestamp,
    [property: JsonPropertyName("imageSize")] uint ImageSize,
    [property: JsonPropertyName("exeSha256")] string ExeSha256,
    [property: JsonPropertyName("textSha256")] string TextSha256,
    [property: JsonPropertyName("dataWinSha256")] string? DataWinSha256,
    [property: JsonPropertyName("runtimeVersion")] string RuntimeVersion,
    [property: JsonPropertyName("loadedModules")] IReadOnlyList<string> LoadedModules);

public sealed record SetMultiplierRequest([property: JsonPropertyName("multiplier")] double Multiplier);
public sealed record SetMultiplierResponse([property: JsonPropertyName("appliedMultiplier")] double AppliedMultiplier);

public sealed record SetCategoryMultiplierRequest(
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("enabled")] bool Enabled,
    [property: JsonPropertyName("multiplier")] double? Multiplier);

public sealed record SetCategoryMultiplierResponse(
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("enabled")] bool Enabled,
    [property: JsonPropertyName("effectiveMultiplier")] double EffectiveMultiplier);

public sealed record SetInstantModeRequest([property: JsonPropertyName("enabled")] bool Enabled);
public sealed record SetInstantModeResponse([property: JsonPropertyName("instantMode")] bool InstantMode);

public sealed record HookControlRequest([property: JsonPropertyName("hookId")] string HookId);
public sealed record EnableHookResponse(
    [property: JsonPropertyName("enabledHooks")] IReadOnlyList<string> EnabledHooks,
    [property: JsonPropertyName("failedHooks")] IReadOnlyList<string> FailedHooks);
public sealed record DisableHookResponse(
    [property: JsonPropertyName("disabledHooks")] IReadOnlyList<string> DisabledHooks);

public sealed record HookStatusEntry(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("rva")] string Rva,
    [property: JsonPropertyName("signatureStatus")] string SignatureStatus,
    [property: JsonPropertyName("active")] bool Active,
    [property: JsonPropertyName("callCount")] ulong CallCount,
    [property: JsonPropertyName("timerModel")] string TimerModel);

public sealed record HookStatusResponse(
    [property: JsonPropertyName("hooks")] IReadOnlyList<HookStatusEntry> Hooks);

public sealed record RestoreResponse([property: JsonPropertyName("restored")] bool Restored);
public sealed record ShutdownResponse([property: JsonPropertyName("unloading")] bool Unloading);
