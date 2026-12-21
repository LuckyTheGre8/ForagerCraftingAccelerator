using System.IO.Pipes;
using System.Text.Json;
using ForagerCraftingAccelerator.Core.IPC;
using Xunit;

namespace ForagerCraftingAccelerator.Integration.Tests;

/// <summary>
/// SIMULATED INTEGRATION TESTS (not live Forager.exe tests).
/// Verifies real Named Pipe FCA1 framing between IpcPipeClient and a simulated server.
/// </summary>
[Trait("Category", "SimulatedIntegration")]
public sealed class IpcIntegrationTests
{
    [Fact]
    public async Task PipeClient_HelloSetMultiplierAndShutdown_RoundTripsCleanly()
    {
        int fakePid = Random.Shared.Next(900_000, 999_000);
        string pipeName = IpcProtocolConstants.GetPipeNameForProcess(fakePid);
        string fakeHash = new('e', 64);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        Task serverTask = Task.Run(async () =>
        {
            await using var server = new NamedPipeServerStream(
                pipeName,
                PipeDirection.InOut,
                1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous);

            await server.WaitForConnectionAsync(cts.Token);

            for (int i = 0; i < 3; i++)
            {
                IpcRequest req = await IpcFrameCodec.ReadMessageAsync<IpcRequest>(server, cts.Token);
                object respPayload = req.Command switch
                {
                    IpcCommands.Hello => new HelloResponse(1, "x86", fakePid, fakeHash, fakeHash, "sim-profile", true),
                    IpcCommands.SetMultiplier => new SetMultiplierResponse(10.0),
                    IpcCommands.Shutdown => new ShutdownResponse(true),
                    _ => new { }
                };

                var resp = new IpcResponse(
                    req.RequestId,
                    req.Command,
                    fakePid,
                    fakeHash,
                    true,
                    "",
                    "",
                    IpcFrameCodec.ToJsonElement(respPayload));
                await IpcFrameCodec.WriteMessageAsync(server, resp, cts.Token);
            }
        }, cts.Token);

        await using var client = new IpcPipeClient();
        await client.ConnectAsync(fakePid, 5000, cts.Token);

        IpcResponse helloResp = await client.SendCommandAsync(IpcCommands.Hello, new HelloRequest("1.0.0"), 5000, cts.Token);
        Assert.True(helloResp.Success);
        var hello = helloResp.Payload.Deserialize<HelloResponse>(IpcFrameCodec.JsonOptions);
        Assert.Equal(fakePid, hello?.TargetPid);
        Assert.True(hello?.Compatible);

        IpcResponse multResp = await client.SendCommandAsync(IpcCommands.SetMultiplier, new SetMultiplierRequest(10.0), 5000, cts.Token);
        Assert.True(multResp.Success);

        IpcResponse shutResp = await client.SendEmptyAsync(IpcCommands.Shutdown, 5000, cts.Token);
        Assert.True(shutResp.Success);

        await serverTask;
    }
}
