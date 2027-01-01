using CommunityToolkit.Mvvm.ComponentModel;

namespace Aetherion.Desktop.Navigation;

public partial class NavigationItemViewModel : ObservableObject
{
    public NavigationItemViewModel(DesktopDestination destination, string title, bool isSelected)
    {
        Destination = destination;
        Title = title;
        _isSelected = isSelected;
    }

    public DesktopDestination Destination { get; }

    public string Title { get; }

    [ObservableProperty]
    private bool _isSelected;
}
