using System.IO.Pipes;
using System.Security.Principal;

namespace ForagerCraftingAccelerator.Core.IPC;

/// <summary>
/// Local-only Named Pipe client implementing the FCA1 protocol.
/// Serializes all requests through a single SemaphoreSlim so concurrent UI actions
/// can never interleave frames on the wire.
/// </summary>
public sealed class IpcPipeClient : IAsyncDisposable
{
    private readonly SemaphoreSlim _ioLock = new(1, 1);
    private NamedPipeClientStream? _pipe;
    private long _nextRequestId;
    private int _targetPid;
    private string _expectedFingerprint = string.Empty;

    public bool IsConnected => _pipe is { IsConnected: true };
    public int TargetPid => _targetPid;

    public async Task ConnectAsync(int processId, int timeoutMs = 5000, CancellationToken cancellationToken = default)
    {
        if (processId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(processId), "Process ID must be positive.");
        }

        await _ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            DisposePipeInternal();

            string pipeName = IpcProtocolConstants.GetPipeNameForProcess(processId);
            var client = new NamedPipeClientStream(
                ".",
                pipeName,
                PipeDirection.InOut,
                PipeOptions.Asynchronous,
                TokenImpersonationLevel.Identification);

            await client.ConnectAsync(timeoutMs, cancellationToken).ConfigureAwait(false);
            _pipe = client;
            _targetPid = processId;
            _expectedFingerprint = string.Empty;
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task<IpcResponse> SendCommandAsync<TPayload>(
        string command,
        TPayload payload,
        int timeoutMs = 5000,
        CancellationToken cancellationToken = default)
    {
        await _ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_pipe is not { IsConnected: true })
            {
                throw new InvalidOperationException("IPC pipe is not connected.");
            }

            long requestId = Interlocked.Increment(ref _nextRequestId);
            var request = new IpcRequest(
                requestId,
                command,
                _targetPid,
                _expectedFingerprint,
                IpcFrameCodec.ToJsonElement(payload));

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeoutMs);

            await IpcFrameCodec.WriteMessageAsync(_pipe, request, timeoutCts.Token).ConfigureAwait(false);
            IpcResponse response = await IpcFrameCodec.ReadMessageAsync<IpcResponse>(_pipe, timeoutCts.Token).ConfigureAwait(false);

            if (response.RequestId != requestId)
            {
                throw new InvalidDataException($"IPC response ID mismatch (expected {requestId}, got {response.RequestId}).");
            }

            if (command == IpcCommands.Hello && response.Success && !string.IsNullOrEmpty(response.Fingerprint))
            {
                _expectedFingerprint = response.Fingerprint;
            }

            return response;
        }
        catch (IOException)
        {
            DisposePipeInternal();
            throw;
        }
        catch (EndOfStreamException)
        {
            DisposePipeInternal();
            throw;
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public Task<IpcResponse> SendEmptyAsync(string command, int timeoutMs = 5000, CancellationToken cancellationToken = default) =>
        SendCommandAsync(command, new { }, timeoutMs, cancellationToken);

    public void Disconnect()
    {
        _ioLock.Wait();
        try
        {
            DisposePipeInternal();
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public ValueTask DisposeAsync()
    {
        Disconnect();
        _ioLock.Dispose();
        return ValueTask.CompletedTask;
    }

    private void DisposePipeInternal()
    {
        if (_pipe is not null)
        {
            try { _pipe.Dispose(); } catch { }
            _pipe = null;
        }
        _targetPid = 0;
        _expectedFingerprint = string.Empty;
    }
}
