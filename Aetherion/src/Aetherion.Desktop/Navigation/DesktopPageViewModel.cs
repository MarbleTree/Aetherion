namespace Aetherion.Desktop.Navigation;

public sealed record DesktopPageViewModel(string Title, string AvailabilityLabel, string Description) : IDesktopPageViewModel;
