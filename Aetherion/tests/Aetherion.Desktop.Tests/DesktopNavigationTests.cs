using Aetherion.Desktop.Composition;
using Aetherion.Desktop.Navigation;
using Aetherion.Desktop.Shell;
using Microsoft.Extensions.DependencyInjection;

namespace Aetherion.Desktop.Tests;

public sealed class DesktopNavigationTests
{
    [Fact]
    public void CompositionRootResolvesShellAndInitialDashboard()
    {
        using var services = DesktopCompositionRoot.CreateServiceProvider();
        var viewModel = services.GetRequiredService<MainWindowViewModel>();

        Assert.Equal(DesktopDestination.Dashboard, viewModel.Navigation.SelectedDestination);
        Assert.Equal("Dashboard", viewModel.Navigation.CurrentPage.Title);
        Assert.Equal("Ready - local desktop foundation", viewModel.StatusMessage);
        Assert.Equal(7, viewModel.Navigation.Items.Count);
    }

    [Theory]
    [InlineData(DesktopDestination.MarketData, "Market Data", "PLANNED - NOT AVAILABLE IN UI1")]
    [InlineData(DesktopDestination.ScientificAnalysis, "Scientific Analysis", "PLANNED - NOT AVAILABLE IN UI1")]
    [InlineData(DesktopDestination.Comparison, "Comparison", "PLANNED - NOT AVAILABLE IN UI1")]
    [InlineData(DesktopDestination.Forecasting, "Forecasting", "UNAVAILABLE - FUTURE CAPABILITY")]
    [InlineData(DesktopDestination.Workspace, "Workspace", "PLANNED - NOT AVAILABLE IN UI1")]
    [InlineData(DesktopDestination.Settings, "Settings", "PLANNED - NOT AVAILABLE IN UI1")]
    public void NavigationUpdatesCurrentPageAndSelection(
        DesktopDestination destination,
        string expectedTitle,
        string expectedAvailability)
    {
        using var services = DesktopCompositionRoot.CreateServiceProvider();
        var viewModel = services.GetRequiredService<MainWindowViewModel>();

        viewModel.NavigateCommand.Execute(destination);

        Assert.Equal(destination, viewModel.Navigation.SelectedDestination);
        Assert.Equal(expectedTitle, viewModel.Navigation.CurrentPage.Title);
        Assert.Equal(expectedAvailability, viewModel.Navigation.CurrentPage.AvailabilityLabel);
        Assert.All(
            viewModel.Navigation.Items,
            item => Assert.Equal(item.Destination == destination, item.IsSelected));
        Assert.Equal("Ready - local desktop foundation", viewModel.StatusMessage);
    }

    [Fact]
    public void UnknownNavigationDestinationIsReportedAsAnError()
    {
        using var services = DesktopCompositionRoot.CreateServiceProvider();
        var viewModel = services.GetRequiredService<MainWindowViewModel>();

        viewModel.NavigateCommand.Execute((DesktopDestination)999);

        Assert.Equal("Error - the selected destination is unavailable.", viewModel.StatusMessage);
        Assert.Equal(DesktopDestination.Dashboard, viewModel.Navigation.SelectedDestination);
    }

    [Fact]
    public void ForecastingPlaceholderContainsNoForecastValues()
    {
        using var services = DesktopCompositionRoot.CreateServiceProvider();
        var navigation = services.GetRequiredService<INavigationService>();

        navigation.NavigateTo(DesktopDestination.Forecasting);

        Assert.Equal("UNAVAILABLE - FUTURE CAPABILITY", navigation.CurrentPage.AvailabilityLabel);
        Assert.Contains("not available", navigation.CurrentPage.Description, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("%", navigation.CurrentPage.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("$", navigation.CurrentPage.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void DisposedCompositionProviderCannotResolveFurtherServices()
    {
        var services = DesktopCompositionRoot.CreateServiceProvider();
        services.Dispose();

        Assert.Throws<ObjectDisposedException>(() => services.GetRequiredService<INavigationService>());
    }
}
