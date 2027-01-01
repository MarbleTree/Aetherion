namespace Aetherion.Desktop.MarketData;

public enum HistoricalDatasetLoadState
{
    NoSelection,
    Discovering,
    Loading,
    Loaded,
    Canceled,
    Unavailable,
    Failed,
}
