using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Aetherion.Desktop.Navigation;
using Microsoft.Extensions.Logging;

namespace Aetherion.Desktop.Shell;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly INavigationService _navigationService;
    private readonly ILogger<MainWindowViewModel> _logger;

    public MainWindowViewModel(
        INavigationService navigationService,
        ILogger<MainWindowViewModel> logger)
    {
        _navigationService = navigationService;
        _logger = logger;
    }

    public INavigationService Navigation => _navigationService;

    [ObservableProperty]
    private string _statusMessage = "Ready - local desktop foundation";

    [RelayCommand]
    private void Navigate(DesktopDestination destination)
    {
        try
        {
            _navigationService.NavigateTo(destination);
            StatusMessage = "Ready - local desktop foundation";
        }
        catch (ArgumentOutOfRangeException exception)
        {
            _logger.LogError(exception, "Navigation to desktop destination {Destination} failed.", destination);
            StatusMessage = "Error - the selected destination is unavailable.";
        }
    }
}
