using System.Collections.ObjectModel;
using Aetherion.Desktop.MarketData;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace Aetherion.Desktop.Navigation;

public sealed class NavigationService : ObservableObject, INavigationService
{
    private static readonly PageDefinition[] PageDefinitions =
    [
        new(
            DesktopDestination.Dashboard,
            "Dashboard",
            "WORKSTATION FOUNDATION",
            "Aetherion is a scientific market analysis workstation for exploring historical market behavior through configurable numerical and scientific methods. No market observations, analysis results, or forecasts are loaded in this UI1 foundation."),
        new(
            DesktopDestination.MarketData,
            "Market Data",
            "AVAILABLE - LOCAL DATA",
            "Browse locally stored, verified historical datasets."),
        new(
            DesktopDestination.ScientificAnalysis,
            "Scientific Analysis",
            "PLANNED - NOT AVAILABLE IN UI1",
            "Scientific analysis configuration and execution are not implemented yet."),
        new(
            DesktopDestination.Comparison,
            "Comparison",
            "PLANNED - NOT AVAILABLE IN UI1",
            "Scientific comparison and matched-overlap inspection are not implemented yet."),
        new(
            DesktopDestination.Forecasting,
            "Forecasting",
            "UNAVAILABLE - FUTURE CAPABILITY",
            "Forecasting is not available yet. No forecast values or controls are provided."),
        new(
            DesktopDestination.Workspace,
            "Workspace",
            "PLANNED - NOT AVAILABLE IN UI1",
            "Saved workspaces and analysis configurations are not implemented yet."),
        new(
            DesktopDestination.Settings,
            "Settings",
            "PLANNED - NOT AVAILABLE IN UI1",
            "Desktop preferences and settings are not implemented yet."),
    ];

    private readonly ILogger<NavigationService> _logger;
    private readonly MarketDataViewModel _marketDataViewModel;
    private IDesktopPageViewModel _currentPage = CreatePage(DesktopDestination.Dashboard);
    private DesktopDestination _selectedDestination = DesktopDestination.Dashboard;

    public NavigationService(ILogger<NavigationService> logger, MarketDataViewModel marketDataViewModel)
    {
        _logger = logger;
        _marketDataViewModel = marketDataViewModel;
        var items = PageDefinitions
            .Select(page => new NavigationItemViewModel(
                page.Destination,
                page.Title,
                page.Destination == DesktopDestination.Dashboard));
        Items = new ReadOnlyObservableCollection<NavigationItemViewModel>(new ObservableCollection<NavigationItemViewModel>(items));
    }

    public ReadOnlyObservableCollection<NavigationItemViewModel> Items { get; }

    public IDesktopPageViewModel CurrentPage
    {
        get => _currentPage;
        private set => SetProperty(ref _currentPage, value);
    }

    public DesktopDestination SelectedDestination
    {
        get => _selectedDestination;
        private set => SetProperty(ref _selectedDestination, value);
    }

    public void NavigateTo(DesktopDestination destination)
    {
        var pageDefinition = PageDefinitions.FirstOrDefault(page => page.Destination == destination);
        if (pageDefinition is null)
        {
            throw new ArgumentOutOfRangeException(nameof(destination), destination, "The requested desktop destination is not defined.");
        }

        foreach (var item in Items)
        {
            item.IsSelected = item.Destination == destination;
        }

        SelectedDestination = destination;
        CurrentPage = destination == DesktopDestination.MarketData
            ? _marketDataViewModel
            : new DesktopPageViewModel(
                pageDefinition.Title,
                pageDefinition.AvailabilityLabel,
                pageDefinition.Description);
        _logger.LogInformation("Navigated to desktop destination {Destination}.", destination);
    }

    private static DesktopPageViewModel CreatePage(DesktopDestination destination)
    {
        var pageDefinition = PageDefinitions.First(page => page.Destination == destination);
        return new DesktopPageViewModel(
            pageDefinition.Title,
            pageDefinition.AvailabilityLabel,
            pageDefinition.Description);
    }

    private sealed record PageDefinition(
        DesktopDestination Destination,
        string Title,
        string AvailabilityLabel,
        string Description);
}
