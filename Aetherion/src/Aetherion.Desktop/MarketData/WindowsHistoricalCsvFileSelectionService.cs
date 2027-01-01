using Microsoft.Win32;

namespace Aetherion.Desktop.MarketData;

public sealed class WindowsHistoricalCsvFileSelectionService : IHistoricalCsvFileSelectionService
{
    public string? SelectCsvFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select historical CSV file",
            Filter = "CSV files (*.csv)|*.csv",
            CheckFileExists = true,
            Multiselect = false,
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
