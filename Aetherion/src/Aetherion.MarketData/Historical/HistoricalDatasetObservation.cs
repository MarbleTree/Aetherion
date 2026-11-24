namespace Aetherion.MarketData.Historical;

public sealed record HistoricalDatasetObservation
{
    public HistoricalDatasetObservation(
        int sourceRowNumber,
        DateOnly sessionDate,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        decimal volume,
        decimal? providerAdjustedClose,
        decimal? normalizedAdjustedClose,
        DateTimeOffset? dataAvailableAtUtc,
        string? providerRevisionId)
    {
        if (sourceRowNumber <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceRowNumber));
        }

        SourceRowNumber = sourceRowNumber;
        SessionDate = sessionDate;
        Open = open;
        High = high;
        Low = low;
        Close = close;
        Volume = volume;
        ProviderAdjustedClose = providerAdjustedClose;
        NormalizedAdjustedClose = normalizedAdjustedClose;
        DataAvailableAtUtc = dataAvailableAtUtc;
        ProviderRevisionId = providerRevisionId;
    }

    public int SourceRowNumber { get; }

    public DateOnly SessionDate { get; }

    public decimal Open { get; }

    public decimal High { get; }

    public decimal Low { get; }

    public decimal Close { get; }

    public decimal Volume { get; }

    public decimal? ProviderAdjustedClose { get; }

    public decimal? NormalizedAdjustedClose { get; }

    public DateTimeOffset? DataAvailableAtUtc { get; }

    public string? ProviderRevisionId { get; }
}
