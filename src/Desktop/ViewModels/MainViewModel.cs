using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForagerCraftingAccelerator.Core.Configuration;
using ForagerCraftingAccelerator.Core.GameDetection;
using ForagerCraftingAccelerator.Core.IPC;
using ForagerCraftingAccelerator.Core.Logging;
using ForagerCraftingAccelerator.Core.ProcessDiscovery;
using ForagerCraftingAccelerator.Desktop.Models;

namespace ForagerCraftingAccelerator.Desktop.ViewModels;

/// <summary>
/// Main desktop ViewModel. Contains ZERO game memory offsets or byte patterns.
/// Every active indicator updates strictly from verified detection / native IPC ACKs.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly IProcessDiscoveryService _discovery;
    private readonly GameLauncher _launcher;
    private readonly ForagerSessionManager _session;
    private readonly DiagnosticLogger _logger;
    private readonly DispatcherTimer _processPollTimer;

    public ObservableCollection<ForagerProcessInfo> DetectedProcesses { get; } = [];
    public ObservableCollection<double> SpeedPresets { get; } = new(AcceleratorConfig.SpeedPresets);
    public ObservableCollection<CategoryControlItem> Categories { get; } =
    [
        new(CraftCategory.Workbench, "Workbench crafting"),
        new(CraftCategory.ForgeFurnace, "Forge and furnace"),
        new(CraftCategory.Industrial, "Industrial production"),
        new(CraftCategory.Automated, "Automated production"),
        new(CraftCategory.Queue, "Crafting queues")
    ];

    [ObservableProperty] private ForagerProcessInfo? _selectedProcess;
    [ObservableProperty] private string _statusText = "Not detected";
    [ObservableProperty] private string _detectedVersion = "—";
    [ObservableProperty] private string _compatibilitySummary = "Waiting for Forager.exe...";
    [ObservableProperty] private string _selectedArchitecture = "—";
    [ObservableProperty] private string _customMultiplierText = "1";
    [ObservableProperty] private double _activeMultiplier = 1.0;
    [ObservableProperty] private bool _instantCrafting;
    [ObservableProperty] private string _validationMessage = string.Empty;
    [ObservableProperty] private string _lastActionMessage = string.Empty;
    [ObservableProperty] private bool _isAttached;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isCompatible;

    public AdvancedViewModel Advanced { get; }

    public MainViewModel(
        IProcessDiscoveryService discovery,
        GameLauncher launcher,
        ForagerSessionManager session,
        DiagnosticLogger logger)
    {
        _discovery = discovery;
        _launcher = launcher;
        _session = session;
        _logger = logger;
        Advanced = new AdvancedViewModel(session, logger);

        _session.StateChanged += OnSessionStateChanged;

        _processPollTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _processPollTimer.Tick += async (_, _) => await PollProcessesAsync();
        _processPollTimer.Start();

        RefreshProcesses();
    }

    [RelayCommand]
    private void RefreshProcesses()
    {
        var found = _discovery.FindForagerProcesses();
        int? previousPid = SelectedProcess?.ProcessId;

        DetectedProcesses.Clear();
        foreach (var proc in found)
        {
            DetectedProcesses.Add(proc);
        }

        if (previousPid.HasValue)
        {
            SelectedProcess = DetectedProcesses.FirstOrDefault(p => p.ProcessId == previousPid.Value)
                ?? DetectedProcesses.FirstOrDefault();
        }
        else
        {
            SelectedProcess = DetectedProcesses.FirstOrDefault();
        }

        EvaluateSelectedProcess();
    }

    partial void OnSelectedProcessChanged(ForagerProcessInfo? value)
    {
        if (!IsAttached)
        {
            EvaluateSelectedProcess();
        }
    }

    private void EvaluateSelectedProcess()
    {
        if (SelectedProcess is null)
        {
            StatusText = "Not detected";
            DetectedVersion = "—";
            SelectedArchitecture = "—";
            CompatibilitySummary = "Launch Forager.exe or click Refresh.";
            IsCompatible = false;
            Advanced.UpdateTarget(null, ResolveProfilesDirectory());
            return;
        }

        if (string.IsNullOrWhiteSpace(SelectedProcess.ExecutablePath) || !File.Exists(SelectedProcess.ExecutablePath))
        {
            StatusText = "Detected";
            CompatibilitySummary = $"PID {SelectedProcess.ProcessId} detected (executable path inaccessible).";
            IsCompatible = false;
            return;
        }

        try
        {
            string profilesDir = ResolveProfilesDirectory();
            Advanced.UpdateTarget(SelectedProcess, profilesDir);
            CompatibilityReport report = CompatibilityReportGenerator.EvaluateExecutable(SelectedProcess.ExecutablePath, profilesDir);

            DetectedVersion = report.BuildInfo?.Metadata.ProductVersion ?? "Unknown";
            SelectedArchitecture = report.BuildInfo is not null
                ? ArchitectureDetector.ToProfileString(report.BuildInfo.Metadata.Architecture)
                : "—";
            IsCompatible = report.Status == GameCompatibilityStatus.Compatible;
            CompatibilitySummary = report.Summary;
            StatusText = report.Status switch
            {
                GameCompatibilityStatus.Compatible => "Compatible",
                GameCompatibilityStatus.UnsupportedBuild => "Unsupported build",
                GameCompatibilityStatus.Detected => "Detected",
                _ => "Not detected"
            };
        }
        catch (Exception ex)
        {
            StatusText = "Detected";
            CompatibilitySummary = $"Inspection failed: {ex.Message}";
            IsCompatible = false;
        }
    }

    [RelayCommand]
    private async Task AttachAsync()
    {
        if (SelectedProcess is null || IsBusy)
        {
            return;
        }

        IsBusy = true;
        ValidationMessage = string.Empty;
        try
        {
            string nativeDir = ResolveNativeBinDirectory(SelectedArchitecture);
            AttachResult result = await _session.AttachAsync(SelectedProcess, nativeDir);
            LastActionMessage = result.Message;
            IsAttached = result.Success;
            if (result.Success)
            {
                StatusText = result.State == SessionState.AttachedCompatible ? "Attached (Compatible)" : "Attached (IPC Only)";
            }
        }
        catch (Exception ex)
        {
            LastActionMessage = $"Attach failed: {ex.Message}";
            _logger.Error("UI", LastActionMessage);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DetachAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            LastActionMessage = await _session.DetachAsync(sendRestoreFirst: true);
            IsAttached = false;
            ResetConfirmedUiState();
            RefreshProcesses();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void SelectPreset(double preset)
    {
        CustomMultiplierText = preset.ToString("0.##", CultureInfo.InvariantCulture);
        ValidationMessage = string.Empty;
    }

    [RelayCommand]
    private async Task ApplySettingsAsync()
    {
        ValidationMessage = string.Empty;
        if (!double.TryParse(CustomMultiplierText, NumberStyles.Float, CultureInfo.InvariantCulture, out double multiplier))
        {
            ValidationMessage = "Enter a valid number using '.' for decimals.";
            return;
        }

        ConfigValidationResult validation = ConfigStore.ValidateMultiplier(multiplier, "Multiplier");
        if (!validation.IsValid)
        {
            ValidationMessage = string.Join(" ", validation.Errors);
            return;
        }

        if (!IsAttached || !_session.IpcClient.IsConnected)
        {
            LastActionMessage = "Attach to Forager before applying settings.";
            return;
        }

        IsBusy = true;
        try
        {
            IpcResponse multResp = await _session.IpcClient.SendCommandAsync(
                IpcCommands.SetMultiplier,
                new SetMultiplierRequest(multiplier));

            if (!multResp.Success)
            {
                LastActionMessage = $"Multiplier rejected: {multResp.ErrorMessage}";
                return;
            }

            SetMultiplierResponse? applied = multResp.Payload.Deserialize<SetMultiplierResponse>(IpcFrameCodec.JsonOptions);
            ActiveMultiplier = applied?.AppliedMultiplier ?? multiplier;

            IpcResponse instResp = await _session.IpcClient.SendCommandAsync(
                IpcCommands.SetInstantMode,
                new SetInstantModeRequest(InstantCrafting));
            if (!instResp.Success)
            {
                InstantCrafting = false;
                LastActionMessage = $"Instant mode rejected: {instResp.ErrorMessage}";
                return;
            }

            foreach (var cat in Categories)
            {
                IpcResponse catResp = await _session.IpcClient.SendCommandAsync(
                    IpcCommands.SetCategoryMultiplier,
                    new SetCategoryMultiplierRequest(cat.Category.ToString(), cat.IsEnabled, null));

                if (catResp.Success)
                {
                    var ack = catResp.Payload.Deserialize<SetCategoryMultiplierResponse>(IpcFrameCodec.JsonOptions);
                    cat.IsEnabled = ack?.Enabled ?? cat.IsEnabled;
                    cat.EffectiveMultiplier = ack?.EffectiveMultiplier ?? 1.0;
                    cat.IsConfirmedByNative = true;
                }
                else
                {
                    cat.IsConfirmedByNative = false;
                }
            }

            LastActionMessage = $"Confirmed by native DLL: {ActiveMultiplier:0.##}× (Instant: {(InstantCrafting ? "ON" : "OFF")}).";
        }
        catch (Exception ex)
        {
            LastActionMessage = $"Apply failed: {ex.Message}";
            _logger.Error("UI", LastActionMessage);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RestoreOriginalAsync()
    {
        if (!IsAttached || !_session.IpcClient.IsConnected)
        {
            ResetConfirmedUiState();
            LastActionMessage = "Reset local UI state (not attached).";
            return;
        }

        IsBusy = true;
        try
        {
            IpcResponse resp = await _session.IpcClient.SendEmptyAsync(IpcCommands.Restore);
            if (resp.Success)
            {
                ResetConfirmedUiState();
                LastActionMessage = "Original game behavior restored (confirmed by native DLL).";
            }
            else
            {
                LastActionMessage = $"Restore failed: {resp.ErrorMessage}";
            }
        }
        catch (Exception ex)
        {
            LastActionMessage = $"Restore error: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task LaunchForagerAsync()
    {
        string? exePath = SelectedProcess?.ExecutablePath;
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
        {
            LastActionMessage = "Select a known Forager.exe path before launching.";
            return;
        }

        IsBusy = true;
        try
        {
            LastActionMessage = "Launching Forager.exe...";
            ForagerProcessInfo? launched = await _launcher.LaunchAndWaitReadyAsync(exePath);
            RefreshProcesses();
            LastActionMessage = launched is not null
                ? $"Forager started (PID {launched.ProcessId})."
                : "Forager launch timed out or exited early.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task PollProcessesAsync()
    {
        if (IsAttached)
        {
            bool alive = await _session.CheckProcessAliveAsync();
            if (!alive)
            {
                IsAttached = false;
                ResetConfirmedUiState();
                LastActionMessage = "Forager exited; session safely reset.";
                RefreshProcesses();
            }
        }
    }

    private void OnSessionStateChanged(SessionState state)
    {
        _logger.Debug("Session", $"State -> {state}");
    }

    private void ResetConfirmedUiState()
    {
        ActiveMultiplier = 1.0;
        CustomMultiplierText = "1";
        InstantCrafting = false;
        foreach (var cat in Categories)
        {
            cat.IsEnabled = false;
            cat.EffectiveMultiplier = 1.0;
            cat.IsConfirmedByNative = false;
        }
    }

    private static string ResolveProfilesDirectory()
    {
        string baseDir = AppContext.BaseDirectory;
        string local = Path.Combine(baseDir, "profiles", "forager");
        if (Directory.Exists(local)) return local;
        return Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "profiles", "forager"));
    }

    private static string ResolveNativeBinDirectory(string arch)
    {
        string tag = string.IsNullOrWhiteSpace(arch) || arch == "—" ? "x86" : arch;
        string baseDir = AppContext.BaseDirectory;
        string packaged = Path.Combine(baseDir, "native", tag);
        if (Directory.Exists(packaged)) return packaged;
        return Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "build", $"native-{tag}", "bin", tag, "Release"));
    }
}
