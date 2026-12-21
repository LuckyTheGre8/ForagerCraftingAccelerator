using System.Text.Json;
using System.Text.Json.Serialization;

namespace ForagerCraftingAccelerator.Core.IPC;

public static class IpcProtocolConstants
{
    /// <summary>ASCII "FCA1" stored little-endian (0x46434131).</summary>
    public const uint Magic = 0x46434131;

    public const ushort ProtocolVersion = 1;
    public const int HeaderSizeBytes = 12;
    public const uint MaxPayloadBytes = 65536;
    public const string PipePrefix = "ForagerCraftingAccelerator.";

    public static string GetPipeNameForProcess(int processId) => $"{PipePrefix}{processId}";
}

[JsonConverter(typeof(JsonStringEnumConverter<CraftCategory>))]
public enum CraftCategory : uint
{
    Workbench = 0,
    ForgeFurnace = 1,
    Industrial = 2,
    Automated = 3,
    Queue = 4
}

public sealed record IpcRequest(
    [property: JsonPropertyName("requestId")] long RequestId,
    [property: JsonPropertyName("command")] string Command,
    [property: JsonPropertyName("pid")] int Pid,
    [property: JsonPropertyName("fingerprint")] string Fingerprint,
    [property: JsonPropertyName("payload")] JsonElement Payload);

public sealed record IpcResponse(
    [property: JsonPropertyName("requestId")] long RequestId,
    [property: JsonPropertyName("command")] string Command,
    [property: JsonPropertyName("pid")] int Pid,
    [property: JsonPropertyName("fingerprint")] string Fingerprint,
    [property: JsonPropertyName("success")] bool Success,
    [property: JsonPropertyName("errorCode")] string ErrorCode,
    [property: JsonPropertyName("errorMessage")] string ErrorMessage,
    [property: JsonPropertyName("payload")] JsonElement Payload);
