using System.Collections.ObjectModel;

namespace Aetherion.Desktop.Navigation;

public interface INavigationService
{
    ReadOnlyObservableCollection<NavigationItemViewModel> Items { get; }

    DesktopPageViewModel CurrentPage { get; }

    DesktopDestination SelectedDestination { get; }

    void NavigateTo(DesktopDestination destination);
}
