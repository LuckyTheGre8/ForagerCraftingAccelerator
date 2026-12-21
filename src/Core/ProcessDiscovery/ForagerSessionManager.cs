using System.Diagnostics;
using System.Text.Json;
using ForagerCraftingAccelerator.Core.GameDetection;
using ForagerCraftingAccelerator.Core.IPC;
using ForagerCraftingAccelerator.Core.Logging;

namespace ForagerCraftingAccelerator.Core.ProcessDiscovery;

public enum SessionState
{
    NotDetected = 0,
    Detected = 1,
    Injecting = 2,
    Handshaking = 3,
    AttachedCompatible = 4,
    AttachedUnsupportedBuild = 5,
    Detaching = 6,
    Error = 7
}

public sealed record AttachResult(bool Success, SessionState State, string Message, HelloResponse? Hello);

/// <summary>
/// Manages the complete attach -> HELLO handshake verify -> live IPC -> restore/detach ->
/// unexpected-exit recovery lifecycle for a selected Forager.exe process.
/// </summary>
public sealed class ForagerSessionManager : IAsyncDisposable
{
    private readonly DiagnosticLogger _logger;
    private readonly IpcPipeClient _ipcClient = new();

    public SessionState State { get; private set; } = SessionState.NotDetected;
    public int? AttachedProcessId { get; private set; }
    public string? AttachedExeSha256 { get; private set; }
    public HelloResponse? LastHello { get; private set; }
    public IpcPipeClient IpcClient => _ipcClient;

    public event Action<SessionState>? StateChanged;

    public ForagerSessionManager(DiagnosticLogger logger)
    {
        _logger = logger;
    }

    public void SetState(SessionState state)
    {
        if (State != state)
        {
            State = state;
            StateChanged?.Invoke(state);
        }
    }

    public async Task<AttachResult> AttachAsync(
        ForagerProcessInfo targetProcess,
        string nativeBinDirectory,
        string? expectedExeSha256 = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(targetProcess.ExecutablePath) || !File.Exists(targetProcess.ExecutablePath))
        {
            SetState(SessionState.Error);
            return new AttachResult(false, State, "Target executable path is unavailable.", null);
        }

        TargetArchitecture arch = ArchitectureDetector.DetectFromProcessId(targetProcess.ProcessId);
        if (arch is not (TargetArchitecture.X86 or TargetArchitecture.X64))
        {
            SetState(SessionState.Error);
            return new AttachResult(false, State, $"Unsupported target architecture: {arch}.", null);
        }

        string archTag = ArchitectureDetector.ToProfileString(arch);
        string injectorPath = Path.Combine(nativeBinDirectory, $"Injector.{archTag}.exe");
        string hookDllPath = Path.Combine(nativeBinDirectory, $"ForagerHook.{archTag}.dll");

        if (!File.Exists(injectorPath) || !File.Exists(hookDllPath))
        {
            SetState(SessionState.Error);
            return new AttachResult(false, State, $"Missing matching native binaries for {archTag} in '{nativeBinDirectory}'.", null);
        }

        SetState(SessionState.Injecting);
        _logger.Info("Session", $"Launching {Path.GetFileName(injectorPath)} for PID {targetProcess.ProcessId}.");

        using var proc = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = injectorPath,
                ArgumentList = { "--pid", targetProcess.ProcessId.ToString(), "--dll", hookDllPath },
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };

        proc.Start();
        string stdOut = await proc.StandardOutput.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        string stdErr = await proc.StandardError.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        await proc.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

        if (proc.ExitCode != 0)
        {
            string msg = string.IsNullOrWhiteSpace(stdErr) ? $"Injector exited with code {proc.ExitCode}." : stdErr.Trim();
            _logger.Error("Session", msg);
            SetState(SessionState.Error);
            return new AttachResult(false, State, msg, null);
        }

        _logger.Info("Session", string.IsNullOrWhiteSpace(stdOut) ? "Injection step succeeded." : stdOut.Trim());
        SetState(SessionState.Handshaking);

        // Verify IPC HELLO handshake before ever reporting Attached.
        await _ipcClient.ConnectAsync(targetProcess.ProcessId, 5000, cancellationToken).ConfigureAwait(false);
        IpcResponse resp = await _ipcClient.SendCommandAsync(
            IpcCommands.Hello,
            new HelloRequest("1.0.0"),
            5000,
            cancellationToken).ConfigureAwait(false);

        if (!resp.Success)
        {
            _ipcClient.Disconnect();
            SetState(SessionState.Error);
            return new AttachResult(false, State, $"HELLO handshake failed: {resp.ErrorMessage}", null);
        }

        HelloResponse? hello = resp.Payload.Deserialize<HelloResponse>(IpcFrameCodec.JsonOptions);
        if (hello is null ||
            hello.ProtocolVersion != IpcProtocolConstants.ProtocolVersion ||
            hello.TargetPid != targetProcess.ProcessId)
        {
            _ipcClient.Disconnect();
            SetState(SessionState.Error);
            return new AttachResult(false, State, "HELLO handshake payload failed PID/protocol verification.", null);
        }

        if (!string.IsNullOrEmpty(expectedExeSha256) &&
            !string.Equals(hello.ExeSha256, expectedExeSha256, StringComparison.OrdinalIgnoreCase))
        {
            _ipcClient.Disconnect();
            SetState(SessionState.Error);
            return new AttachResult(false, State, "HELLO exe SHA-256 did not match selected executable.", null);
        }

        AttachedProcessId = targetProcess.ProcessId;
        AttachedExeSha256 = hello.ExeSha256;
        LastHello = hello;

        SessionState next = hello.Compatible
            ? SessionState.AttachedCompatible
            : SessionState.AttachedUnsupportedBuild;
        SetState(next);

        string message = hello.Compatible
            ? $"Attached and verified PID {targetProcess.ProcessId} ({hello.ProfileId})."
            : $"Attached to PID {targetProcess.ProcessId} (IPC active; hooks disabled until build profile is verified).";
        _logger.Info("Session", message);
        return new AttachResult(true, next, message, hello);
    }

    public async Task<bool> CheckProcessAliveAsync()
    {
        if (!AttachedProcessId.HasValue)
        {
            return false;
        }

        try
        {
            using Process proc = Process.GetProcessById(AttachedProcessId.Value);
            if (!proc.HasExited)
            {
                return true;
            }
        }
        catch (ArgumentException)
        {
        }
        catch (InvalidOperationException)
        {
        }

        _logger.Warning("Session", $"Target PID {AttachedProcessId.Value} exited unexpectedly. Resetting session state.");
        await ResetAfterExitAsync().ConfigureAwait(false);
        return false;
    }

    public async Task<string> DetachAsync(bool sendRestoreFirst = true, CancellationToken cancellationToken = default)
    {
        if (!_ipcClient.IsConnected)
        {
            ResetLocalState();
            return "Disconnected (no active IPC connection).";
        }

        SetState(SessionState.Detaching);
        try
        {
            if (sendRestoreFirst)
            {
                await _ipcClient.SendEmptyAsync(IpcCommands.Restore, 3000, cancellationToken).ConfigureAwait(false);
            }

            IpcResponse shutdownResp = await _ipcClient.SendEmptyAsync(IpcCommands.Shutdown, 5000, cancellationToken).ConfigureAwait(false);
            _ipcClient.Disconnect();
            ResetLocalState();
            return shutdownResp.Success
                ? "Restored original behavior and detached cleanly."
                : $"Detached with notice: {shutdownResp.ErrorMessage}";
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or InvalidOperationException)
        {
            _ipcClient.Disconnect();
            ResetLocalState();
            return $"Detached after IPC error: {ex.Message}";
        }
    }

    private Task ResetAfterExitAsync()
    {
        _ipcClient.Disconnect();
        ResetLocalState();
        SetState(SessionState.NotDetected);
        return Task.CompletedTask;
    }

    private void ResetLocalState()
    {
        AttachedProcessId = null;
        AttachedExeSha256 = null;
        LastHello = null;
        if (State is SessionState.Detaching or SessionState.AttachedCompatible or SessionState.AttachedUnsupportedBuild)
        {
            SetState(SessionState.Detected);
        }
    }

    public Task ForceResetToNotDetectedAsync() => ResetAfterExitAsync();

    public async ValueTask DisposeAsync()
    {
        if (_ipcClient.IsConnected)
        {
            await DetachAsync(sendRestoreFirst: true).ConfigureAwait(false);
        }
        await _ipcClient.DisposeAsync().ConfigureAwait(false);
    }
}
