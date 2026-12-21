using System.Buffers.Binary;
using System.IO;
using System.Text;
using ForagerCraftingAccelerator.Core.IPC;
using Xunit;

namespace ForagerCraftingAccelerator.Core.Tests;

[Trait("Category", "Unit")]
public sealed class IpcFrameCodecTests
{
    [Fact]
    public async Task RoundTrip_ValidRequest_Succeeds()
    {
        var req = new IpcRequest(
            42,
            IpcCommands.SetMultiplier,
            1234,
            new string('a', 64),
            IpcFrameCodec.ToJsonElement(new SetMultiplierRequest(10.0)));

        using var ms = new MemoryStream();
        await IpcFrameCodec.WriteMessageAsync(ms, req);
        ms.Position = 0;

        IpcRequest decoded = await IpcFrameCodec.ReadMessageAsync<IpcRequest>(ms);
        Assert.Equal(42, decoded.RequestId);
        Assert.Equal(IpcCommands.SetMultiplier, decoded.Command);
        Assert.Equal(1234, decoded.Pid);
    }

    [Fact]
    public void ParseAndValidateHeader_RejectsBadMagicVersionAndSize()
    {
        byte[] hdr = new byte[IpcProtocolConstants.HeaderSizeBytes];
        IpcFrameCodec.WriteHeader(hdr, 128);
        var valid = IpcFrameCodec.ParseAndValidateHeader(hdr);
        Assert.Equal(128u, valid.PayloadLength);

        // Bad magic
        hdr[0] = 0x00;
        Assert.Throws<InvalidDataException>(() => IpcFrameCodec.ParseAndValidateHeader(hdr));

        // Bad version
        IpcFrameCodec.WriteHeader(hdr, 128);
        BinaryPrimitives.WriteUInt16LittleEndian(hdr.AsSpan(4, 2), 99);
        Assert.Throws<InvalidDataException>(() => IpcFrameCodec.ParseAndValidateHeader(hdr));

        // Zero payload
        IpcFrameCodec.WriteHeader(hdr, 0);
        Assert.Throws<InvalidDataException>(() => IpcFrameCodec.ParseAndValidateHeader(hdr));

        // Oversized payload
        IpcFrameCodec.WriteHeader(hdr, IpcProtocolConstants.MaxPayloadBytes + 1);
        Assert.Throws<InvalidDataException>(() => IpcFrameCodec.ParseAndValidateHeader(hdr));
    }

    [Fact]
    public async Task ReadMessageAsync_RejectsTruncatedAndMalformedJson()
    {
        using var truncated = new MemoryStream([1, 2, 3]);
        await Assert.ThrowsAsync<EndOfStreamException>(() => IpcFrameCodec.ReadMessageAsync<IpcRequest>(truncated));

        byte[] badJson = Encoding.UTF8.GetBytes("{not-valid-json");
        byte[] frame = new byte[IpcProtocolConstants.HeaderSizeBytes + badJson.Length];
        IpcFrameCodec.WriteHeader(frame, (uint)badJson.Length);
        badJson.CopyTo(frame, IpcProtocolConstants.HeaderSizeBytes);

        using var ms = new MemoryStream(frame);
        await Assert.ThrowsAsync<InvalidDataException>(() => IpcFrameCodec.ReadMessageAsync<IpcRequest>(ms));
    }
}
