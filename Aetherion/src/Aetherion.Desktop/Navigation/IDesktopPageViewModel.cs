namespace Aetherion.Desktop.Navigation;

public interface IDesktopPageViewModel
{
    string Title { get; }

    string AvailabilityLabel { get; }

    string Description { get; }
}
