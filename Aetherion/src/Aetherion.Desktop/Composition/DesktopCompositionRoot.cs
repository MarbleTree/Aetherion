using Aetherion.Application.HistoricalData;
using Aetherion.Desktop.MarketData;
using Aetherion.Desktop.Navigation;
using Aetherion.Desktop.Shell;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Aetherion.Desktop.Composition;

public static class DesktopCompositionRoot
{
    public static ServiceProvider CreateServiceProvider(string? historicalDataStorageRoot = null)
    {
        var services = new ServiceCollection();

        services.AddLogging(logging =>
        {
            logging.SetMinimumLevel(LogLevel.Information);
            logging.AddDebug();
        });

        var storageRoot = historicalDataStorageRoot ?? HistoricalDatasetWorkspaceReader.GetDefaultStorageRoot();
        services.AddSingleton<SelectedDatasetContext>();
        services.AddSingleton<IHistoricalDatasetWorkspaceReader>(_ => new HistoricalDatasetWorkspaceReader(storageRoot));
        services.AddSingleton<IHistoricalCsvFileSelectionService, WindowsHistoricalCsvFileSelectionService>();
        services.AddSingleton<HistoricalDatasetImportWorkflow>(_ => new HistoricalDatasetImportWorkflow());
        services.AddTransient<HistoricalImportViewModel>(provider => new HistoricalImportViewModel(
            provider.GetRequiredService<HistoricalDatasetImportWorkflow>(),
            provider.GetRequiredService<IHistoricalCsvFileSelectionService>(),
            provider.GetRequiredService<ILogger<HistoricalImportViewModel>>(),
            storageRoot));
        services.AddSingleton<IHistoricalImportDialogService, HistoricalImportDialogService>();
        services.AddSingleton<MarketDataViewModel>(provider => new MarketDataViewModel(
            provider.GetRequiredService<IHistoricalDatasetWorkspaceReader>(),
            provider.GetRequiredService<SelectedDatasetContext>(),
            provider.GetRequiredService<ILogger<MarketDataViewModel>>(),
            storageRoot,
            provider.GetRequiredService<IHistoricalImportDialogService>()));
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<MainWindow>();

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
    }
}
