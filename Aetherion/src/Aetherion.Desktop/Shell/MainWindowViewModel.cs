using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Aetherion.Desktop.Navigation;
using Microsoft.Extensions.Logging;
using Aetherion.Desktop.MarketData;

namespace Aetherion.Desktop.Shell;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly INavigationService _navigationService;
    private readonly ILogger<MainWindowViewModel> _logger;
    private readonly MarketDataViewModel _marketData;
    private readonly SelectedDatasetContext _selectedDatasetContext;
    private bool _marketDataActivated;

    public MainWindowViewModel(
        INavigationService navigationService,
        ILogger<MainWindowViewModel> logger,
        MarketDataViewModel marketData,
        SelectedDatasetContext selectedDatasetContext)
    {
        _navigationService = navigationService;
        _logger = logger;
        _marketData = marketData;
        _selectedDatasetContext = selectedDatasetContext;
    }

    public INavigationService Navigation => _navigationService;

    public MarketDataViewModel MarketData => _marketData;

    public SelectedDatasetContext SelectedDatasetContext => _selectedDatasetContext;

    [ObservableProperty]
    private string _statusMessage = "Ready - local desktop foundation";

    [RelayCommand]
    private void Navigate(DesktopDestination destination)
    {
        try
        {
            _navigationService.NavigateTo(destination);
            StatusMessage = "Ready - local desktop foundation";

            if (destination == DesktopDestination.MarketData && !_marketDataActivated)
            {
                _marketDataActivated = true;
                _marketData.RefreshCommand.Execute(null);
            }
        }
        catch (ArgumentOutOfRangeException exception)
        {
            _logger.LogError(exception, "Navigation to desktop destination {Destination} failed.", destination);
            StatusMessage = "Error - the selected destination is unavailable.";
        }
    }
}
