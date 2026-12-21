using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForagerCraftingAccelerator.Core.GameDetection;
using ForagerCraftingAccelerator.Core.IPC;
using ForagerCraftingAccelerator.Core.Logging;
using ForagerCraftingAccelerator.Core.MemoryScanner;
using ForagerCraftingAccelerator.Core.ProcessDiscovery;

namespace ForagerCraftingAccelerator.Desktop.ViewModels;

public sealed record ScannerPreviewRow(string AddressHex, string ValueText);

/// <summary>
/// Backing ViewModel for the Advanced diagnostics tabs:
/// Memory Scanner, Watch List, Hook Info, Game Build Info, Compatibility Report, Debug Logging.
/// </summary>
public sealed partial class AdvancedViewModel : ObservableObject
{
    private readonly ForagerSessionManager _session;
    private readonly DiagnosticLogger _logger;
    private readonly MemoryScannerEngine _scanner = new();
    private readonly MemoryWatchList _watchList = new();
    private CancellationTokenSource? _scanCts;
    private ProcessMemoryReader? _reader;

    public ObservableCollection<ScanValueType> ValueTypes { get; } = new(Enum.GetValues<ScanValueType>());
    public ObservableCollection<ScanMode> ScanModes { get; } = new(Enum.GetValues<ScanMode>());
    public ObservableCollection<ScannerPreviewRow> ScanPreview { get; } = [];
    public ObservableCollection<WatchEntry> WatchEntries { get; } = [];
    public ObservableCollection<HookStatusEntry> Hooks { get; } = [];
    public ObservableCollection<LogEntry> Logs { get; } = [];

    [ObservableProperty] private ScanValueType _selectedValueType = ScanValueType.Double;
    [ObservableProperty] private ScanMode _selectedScanMode = ScanMode.UnknownInitialValue;
    [ObservableProperty] private string _scanValueText = "0";
    [ObservableProperty] private string _scanMaxValueText = "100";
    [ObservableProperty] private string _scanStatusText = "Idle (read-only)";
    [ObservableProperty] private bool _isScanning;
    [ObservableProperty] private string _buildInfoText = "Select a running Forager.exe to inspect PE metadata and SHA-256 hashes.";
    [ObservableProperty] private string _compatibilityReportText = "No compatibility report generated yet.";
    [ObservableProperty] private int? _targetProcessId;
    [ObservableProperty] private string? _targetExecutablePath;
    [ObservableProperty] private bool _isTarget64Bit;

    public AdvancedViewModel(ForagerSessionManager session, DiagnosticLogger logger)
    {
        _session = session;
        _logger = logger;
        _logger.EntryAdded += OnLogEntryAdded;
    }

    public void UpdateTarget(ForagerProcessInfo? proc, string profilesDir)
    {
        TargetProcessId = proc?.ProcessId;
        TargetExecutablePath = proc?.ExecutablePath;

        if (proc is null || string.IsNullOrWhiteSpace(proc.ExecutablePath) || !File.Exists(proc.ExecutablePath))
        {
            BuildInfoText = "No accessible Forager.exe selected.";
            CompatibilityReportText = "Not detected.";
            return;
        }

        try
        {
            CompatibilityReport report = CompatibilityReportGenerator.EvaluateExecutable(proc.ExecutablePath, profilesDir);
            if (report.BuildInfo is { } bi)
            {
                IsTarget64Bit = bi.Metadata.Architecture == TargetArchitecture.X64;
                BuildInfoText =
                    $"Path: {bi.ExecutablePath}\n" +
                    $"Architecture: {bi.Metadata.Architecture} (Machine=0x{bi.Metadata.Machine:X4})\n" +
                    $"Product Version: {bi.Metadata.ProductVersion ?? "—"}\n" +
                    $"PE Timestamp (UTC): {bi.Metadata.TimeDateStampUtc:O}\n" +
                    $"SizeOfImage: 0x{bi.Metadata.SizeOfImage:X8} ({bi.Metadata.SizeOfImage:N0} bytes)\n" +
                    $"Exe SHA-256: {bi.Fingerprints.ExeSha256}\n" +
                    $".text SHA-256: {bi.Fingerprints.TextSectionSha256}\n" +
                    $"data.win SHA-256: {bi.Fingerprints.DataWinSha256 ?? "Not present"}\n" +
                    $"version.dll conflict: {(bi.DirectoryInspection.HasVersionDllProxy ? "YES" : "No")}\n" +
                    $"mods/ present: {(bi.DirectoryInspection.HasModsDirectory ? "Yes" : "No")}";
            }

            CompatibilityReportText =
                $"Status: {report.Status}\n" +
                $"Backend: {report.Backend}\n" +
                $"Summary: {report.Summary}\n" +
                (report.Warnings.Count > 0 ? $"Warnings:\n- {string.Join("\n- ", report.Warnings)}\n" : "") +
                (report.ProfileLoadErrors.Count > 0 ? $"Profile errors:\n- {string.Join("\n- ", report.ProfileLoadErrors)}" : "");
        }
        catch (Exception ex)
        {
            BuildInfoText = $"Inspection error: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task FirstScanAsync()
    {
        if (!TargetProcessId.HasValue || IsScanning)
        {
            ScanStatusText = TargetProcessId.HasValue ? "Scan already running." : "Select a Forager process first.";
            return;
        }

        _reader?.Dispose();
        _reader = new ProcessMemoryReader(TargetProcessId.Value);
        if (!_reader.IsOpen)
        {
            ScanStatusText = "OpenProcess failed (try running with matching privileges).";
            return;
        }

        int ptrSize = IsTarget64Bit ? 8 : 4;
        byte[]? target = null;
        byte[]? max = null;
        if (SelectedScanMode is ScanMode.ExactValue or ScanMode.Between)
        {
            if (!ScanValueCodec.TryParseText(ScanValueText, SelectedValueType, ptrSize, out byte[] t))
            {
                ScanStatusText = "Invalid target value.";
                return;
            }
            target = t;
        }
        if (SelectedScanMode == ScanMode.Between)
        {
            if (!ScanValueCodec.TryParseText(ScanMaxValueText, SelectedValueType, ptrSize, out byte[] m))
            {
                ScanStatusText = "Invalid max value.";
                return;
            }
            max = m;
        }

        IsScanning = true;
        _scanCts = new CancellationTokenSource();
        var lastUiUpdate = DateTimeOffset.MinValue;
        var progress = new Progress<ScanProgress>(p =>
        {
            var now = DateTimeOffset.UtcNow;
            if ((now - lastUiUpdate).TotalMilliseconds >= 100)
            {
                lastUiUpdate = now;
                ScanStatusText = $"{p.Stage}: {p.CandidateCount:N0} candidate(s)...";
            }
        });

        try
        {
            ScanResult res = await _scanner.FirstScanAsync(
                _reader,
                IsTarget64Bit,
                SelectedValueType,
                SelectedScanMode,
                target,
                max,
                alignment: 4,
                progress: progress,
                cancellationToken: _scanCts.Token);

            PopulatePreview(res);
            ScanStatusText = res.Cancelled
                ? $"Cancelled — {res.TotalCandidateCount:N0} candidate(s) in {res.Duration.TotalSeconds:0.2}s."
                : $"Found {res.TotalCandidateCount:N0} candidate(s) in {res.Duration.TotalSeconds:0.2}s (showing {res.Preview.Count}).";
        }
        finally
        {
            IsScanning = false;
            _scanCts?.Dispose();
            _scanCts = null;
        }
    }

    [RelayCommand]
    private async Task NextScanAsync()
    {
        if (_reader is not { IsOpen: true } || IsScanning)
        {
            ScanStatusText = "Run First Scan first.";
            return;
        }

        int ptrSize = IsTarget64Bit ? 8 : 4;
        byte[]? target = null;
        byte[]? max = null;
        if (SelectedScanMode is ScanMode.ExactValue or ScanMode.Between &&
            ScanValueCodec.TryParseText(ScanValueText, SelectedValueType, ptrSize, out byte[] t))
        {
            target = t;
        }
        if (SelectedScanMode == ScanMode.Between &&
            ScanValueCodec.TryParseText(ScanMaxValueText, SelectedValueType, ptrSize, out byte[] m))
        {
            max = m;
        }

        IsScanning = true;
        _scanCts = new CancellationTokenSource();
        try
        {
            ScanResult res = await _scanner.NextScanAsync(_reader, SelectedScanMode, target, max, cancellationToken: _scanCts.Token);
            PopulatePreview(res);
            ScanStatusText = $"Refined to {res.TotalCandidateCount:N0} candidate(s) in {res.Duration.TotalSeconds:0.2}s.";
        }
        finally
        {
            IsScanning = false;
            _scanCts?.Dispose();
            _scanCts = null;
        }
    }

    [RelayCommand]
    private void CancelScan() => _scanCts?.Cancel();

    [RelayCommand]
    private void ResetScan()
    {
        _scanner.Reset();
        ScanPreview.Clear();
        ScanStatusText = "Reset (read-only).";
    }

    [RelayCommand]
    private void RefreshWatchList()
    {
        if (_reader is { IsOpen: true })
        {
            _watchList.RefreshAll(_reader);
        }
        WatchEntries.Clear();
        foreach (var e in _watchList.Entries)
        {
            WatchEntries.Add(e);
        }
    }

    [RelayCommand]
    private async Task RefreshHooksAsync()
    {
        Hooks.Clear();
        if (!_session.IpcClient.IsConnected)
        {
            return;
        }

        try
        {
            IpcResponse resp = await _session.IpcClient.SendEmptyAsync(IpcCommands.GetHookStatus);
            if (!resp.Success) return;
            var payload = resp.Payload.Deserialize<HookStatusResponse>(IpcFrameCodec.JsonOptions);
            if (payload is null) return;
            foreach (var h in payload.Hooks)
            {
                Hooks.Add(h);
            }
        }
        catch (Exception ex)
        {
            _logger.Warning("Hooks", $"Failed to refresh hook status: {ex.Message}");
        }
    }

    [RelayCommand]
    private void ClearLogs()
    {
        _logger.Clear();
        Logs.Clear();
    }

    private void PopulatePreview(ScanResult res)
    {
        ScanPreview.Clear();
        Span<byte> buf = stackalloc byte[8];
        foreach (var c in res.Preview)
        {
            for (int i = 0; i < 8; i++)
            {
                buf[i] = (byte)((c.RawBits >> (i * 8)) & 0xFF);
            }
            int size = ScanValueCodec.GetSize(res.ValueType, res.TargetPointerSize);
            string formatted = ScanValueCodec.FormatValue(buf[..size], res.ValueType, res.TargetPointerSize);
            ScanPreview.Add(new ScannerPreviewRow($"0x{c.Address:X}", formatted));
        }
    }

    private void OnLogEntryAdded(LogEntry entry)
    {
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (Logs.Count >= 500)
            {
                Logs.RemoveAt(0);
            }
            Logs.Add(entry);
        });
    }
}
