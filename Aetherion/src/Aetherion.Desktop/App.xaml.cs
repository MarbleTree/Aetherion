using System.Windows;
using Aetherion.Desktop.Composition;
using Aetherion.Desktop.Shell;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Aetherion.Desktop;

public partial class App : System.Windows.Application
{
    private ServiceProvider? _serviceProvider;
    private ILogger<App>? _logger;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            _serviceProvider = DesktopCompositionRoot.CreateServiceProvider();
            _logger = _serviceProvider.GetRequiredService<ILogger<App>>();

            var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
            MainWindow = mainWindow;
            mainWindow.Show();
            _logger.LogInformation("Aetherion Desktop started.");
        }
        catch (Exception exception)
        {
            _logger?.LogCritical(exception, "Aetherion Desktop startup failed.");
            MessageBox.Show(
                $"Aetherion Desktop could not start.{Environment.NewLine}{Environment.NewLine}{exception.Message}",
                "Aetherion startup error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            _serviceProvider?.Dispose();
            _serviceProvider = null;
            _logger = null;
            Shutdown(-1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _logger?.LogInformation("Aetherion Desktop is shutting down.");

        try
        {
            _serviceProvider?.Dispose();
        }
        finally
        {
            _serviceProvider = null;
            _logger = null;
            base.OnExit(e);
        }
    }
}
