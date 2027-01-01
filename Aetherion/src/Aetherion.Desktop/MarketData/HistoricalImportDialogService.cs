using System.Windows;
using Aetherion.Desktop.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Aetherion.Desktop.MarketData;

public sealed class HistoricalImportDialogService(IServiceProvider serviceProvider) : IHistoricalImportDialogService
{
    public HistoricalImportDialogResult? ShowDialog()
    {
        var viewModel = serviceProvider.GetRequiredService<HistoricalImportViewModel>();
        var window = new HistoricalImportWindow(viewModel);
        if (System.Windows.Application.Current?.MainWindow is { } owner && !ReferenceEquals(owner, window))
        {
            window.Owner = owner;
        }

        window.ShowDialog();
        return viewModel.DialogResult;
    }
}
