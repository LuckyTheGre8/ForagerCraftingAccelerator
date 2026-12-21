using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace ForagerCraftingAccelerator.Core.IPC;

public readonly record struct IpcFrameHeader(uint Magic, ushort ProtocolVersion, ushort Flags, uint PayloadLength);

/// <summary>
/// Binary length-prefixed framing codec matching INSTRUCTIONS.md §6.2 ("FCA1" little-endian).
/// Validates header strictly before allocating payload buffers.
/// </summary>
public static class IpcFrameCodec
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false
    };

    public static byte[] EncodeFrame<T>(T message)
    {
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions);
        if (payload.Length == 0 || payload.Length > IpcProtocolConstants.MaxPayloadBytes)
        {
            throw new InvalidDataException(
                $"IPC payload size {payload.Length} is out of valid range [1..{IpcProtocolConstants.MaxPayloadBytes}].");
        }

        byte[] frame = new byte[IpcProtocolConstants.HeaderSizeBytes + payload.Length];
        WriteHeader(frame.AsSpan(0, IpcProtocolConstants.HeaderSizeBytes), (uint)payload.Length);
        payload.CopyTo(frame, IpcProtocolConstants.HeaderSizeBytes);
        return frame;
    }

    public static void WriteHeader(Span<byte> header, uint payloadLength, ushort flags = 0)
    {
        if (header.Length < IpcProtocolConstants.HeaderSizeBytes)
        {
            throw new ArgumentException("Header span must be at least 12 bytes.", nameof(header));
        }

        BinaryPrimitives.WriteUInt32LittleEndian(header[..4], IpcProtocolConstants.Magic);
        BinaryPrimitives.WriteUInt16LittleEndian(header.Slice(4, 2), IpcProtocolConstants.ProtocolVersion);
        BinaryPrimitives.WriteUInt16LittleEndian(header.Slice(6, 2), flags);
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(8, 4), payloadLength);
    }

    public static IpcFrameHeader ParseAndValidateHeader(ReadOnlySpan<byte> header)
    {
        if (header.Length < IpcProtocolConstants.HeaderSizeBytes)
        {
            throw new InvalidDataException("IPC frame header is truncated.");
        }

        uint magic = BinaryPrimitives.ReadUInt32LittleEndian(header[..4]);
        ushort version = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(4, 2));
        ushort flags = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(6, 2));
        uint payloadLength = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(8, 4));

        if (magic != IpcProtocolConstants.Magic)
        {
            throw new InvalidDataException($"Invalid IPC frame magic: 0x{magic:X8}.");
        }
        if (version != IpcProtocolConstants.ProtocolVersion)
        {
            throw new InvalidDataException($"Unsupported IPC protocol version: {version}.");
        }
        if (payloadLength == 0 || payloadLength > IpcProtocolConstants.MaxPayloadBytes)
        {
            throw new InvalidDataException($"Invalid IPC payload length: {payloadLength}.");
        }

        return new IpcFrameHeader(magic, version, flags, payloadLength);
    }

    public static async Task WriteMessageAsync<T>(Stream stream, T message, CancellationToken cancellationToken = default)
    {
        byte[] frame = EncodeFrame(message);
        await stream.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public static async Task<T> ReadMessageAsync<T>(Stream stream, CancellationToken cancellationToken = default)
    {
        byte[] headerBuf = new byte[IpcProtocolConstants.HeaderSizeBytes];
        await ReadExactAsync(stream, headerBuf, cancellationToken).ConfigureAwait(false);

        IpcFrameHeader header = ParseAndValidateHeader(headerBuf);
        byte[] payloadBuf = new byte[header.PayloadLength];
        await ReadExactAsync(stream, payloadBuf, cancellationToken).ConfigureAwait(false);

        try
        {
            // Ensure valid UTF-8 before deserializing.
            _ = Encoding.UTF8.GetCharCount(payloadBuf);
            T? result = JsonSerializer.Deserialize<T>(payloadBuf, JsonOptions);
            return result ?? throw new InvalidDataException("IPC JSON payload deserialized to null.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Malformed IPC JSON payload: {ex.Message}", ex);
        }
    }

    public static async Task ReadExactAsync(Stream stream, Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer[offset..], cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                throw new EndOfStreamException($"IPC stream ended unexpectedly after {offset} of {buffer.Length} bytes.");
            }
            offset += read;
        }
    }

    public static JsonElement ToJsonElement<T>(T value) =>
        JsonSerializer.SerializeToElement(value, JsonOptions);

    public static JsonElement EmptyObject() =>
        JsonSerializer.SerializeToElement(new { }, JsonOptions);
}
