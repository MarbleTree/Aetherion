using Aetherion.Domain.MarketData;

namespace Aetherion.Domain.Entities;

public sealed record MarketBar
{
    public MarketBar(
        Instrument instrument,
        DateOnly sessionDate,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        decimal volume,
        PriceAdjustmentPolicy adjustmentPolicy = PriceAdjustmentPolicy.Raw,
        MarketDataProvenance? provenance = null)
        : this(instrument, sessionDate, open, high, low, close, null, volume, adjustmentPolicy, provenance)
    {
    }

    public MarketBar(
        Instrument instrument,
        DateOnly sessionDate,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        decimal? adjustedClose,
        decimal volume,
        PriceAdjustmentPolicy adjustmentPolicy = PriceAdjustmentPolicy.Unknown,
        MarketDataProvenance? provenance = null)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        if (sessionDate == default)
        {
            throw new ArgumentOutOfRangeException(nameof(sessionDate), sessionDate, "Session date must be a valid, non-default date.");
        }

        ValidatePositive(open, nameof(open));
        ValidatePositive(high, nameof(high));
        ValidatePositive(low, nameof(low));
        ValidatePositive(close, nameof(close));
        if (adjustedClose.HasValue)
        {
            ValidatePositive(adjustedClose.Value, nameof(adjustedClose));
        }

        if (high < low)
        {
            throw new ArgumentOutOfRangeException(nameof(high), high, "High must be greater than or equal to low.");
        }

        if (open > high || open < low)
        {
            throw new ArgumentOutOfRangeException(nameof(open), open, "Open must be between low and high.");
        }

        if (close > high || close < low)
        {
            throw new ArgumentOutOfRangeException(nameof(close), close, "Close must be between low and high.");
        }

        if (volume < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(volume), volume, "Volume cannot be negative.");
        }

        if (!Enum.IsDefined(adjustmentPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(adjustmentPolicy), adjustmentPolicy, "Unsupported price adjustment policy.");
        }

        if (!adjustedClose.HasValue
            && adjustmentPolicy is not PriceAdjustmentPolicy.Unknown and not PriceAdjustmentPolicy.Raw)
        {
            throw new ArgumentException("An adjusted close is required for the selected adjustment policy.", nameof(adjustedClose));
        }

        if (adjustmentPolicy == PriceAdjustmentPolicy.Raw && adjustedClose.HasValue && adjustedClose.Value != close)
        {
            throw new ArgumentException("A raw adjusted-close value must equal the raw close.", nameof(adjustedClose));
        }

        if (provenance is not null && provenance.AdjustmentPolicy != adjustmentPolicy)
        {
            throw new ArgumentException("Bar adjustment policy must match its provenance.", nameof(provenance));
        }

        if (adjustmentPolicy == PriceAdjustmentPolicy.ProviderDefined
            && (provenance?.ProviderAdjustmentDescription is null))
        {
            throw new ArgumentException("Provider-defined adjustments require provenance with an adjustment description.", nameof(provenance));
        }

        Instrument = instrument;
        SessionDate = sessionDate;
        Open = open;
        High = high;
        Low = low;
        Close = close;
        AdjustedClose = adjustedClose;
        Volume = volume;
        AdjustmentPolicy = adjustmentPolicy;
        Provenance = provenance;
    }

    public Instrument Instrument { get; }

    public DateOnly SessionDate { get; }

    public decimal Open { get; }

    public decimal High { get; }

    public decimal Low { get; }

    public decimal Close { get; }

    public decimal? AdjustedClose { get; }

    public decimal Volume { get; }

    public PriceAdjustmentPolicy AdjustmentPolicy { get; }

    public MarketDataProvenance? Provenance { get; }

    private static void ValidatePositive(decimal value, string parameterName)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Value must be greater than zero.");
        }
    }
}