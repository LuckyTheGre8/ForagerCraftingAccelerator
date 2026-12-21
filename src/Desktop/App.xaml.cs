using System.Windows;
using ForagerCraftingAccelerator.Core.Logging;
using ForagerCraftingAccelerator.Core.ProcessDiscovery;
using ForagerCraftingAccelerator.Desktop.ViewModels;
using ForagerCraftingAccelerator.Desktop.Views;

namespace ForagerCraftingAccelerator.Desktop;

public partial class App : Application
{
    private DiagnosticLogger? _logger;
    private ForagerSessionManager? _sessionManager;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _logger = new DiagnosticLogger();
        var discovery = new ProcessDiscoveryService();
        var launcher = new GameLauncher(discovery);
        _sessionManager = new ForagerSessionManager(_logger);

        var mainVm = new MainViewModel(discovery, launcher, _sessionManager, _logger);
        var window = new MainWindow { DataContext = mainVm };
        MainWindow = window;
        window.Show();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_sessionManager is not null)
        {
            await _sessionManager.DisposeAsync();
        }
        _logger?.Dispose();
        base.OnExit(e);
    }
}
