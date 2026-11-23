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
        decimal adjustedClose,
        long volume)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        ValidatePositive(open, nameof(open));
        ValidatePositive(high, nameof(high));
        ValidatePositive(low, nameof(low));
        ValidatePositive(close, nameof(close));
        ValidatePositive(adjustedClose, nameof(adjustedClose));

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

        Instrument = instrument;
        SessionDate = sessionDate;
        Open = open;
        High = high;
        Low = low;
        Close = close;
        AdjustedClose = adjustedClose;
        Volume = volume;
    }

    public Instrument Instrument { get; }

    public DateOnly SessionDate { get; }

    public decimal Open { get; }

    public decimal High { get; }

    public decimal Low { get; }

    public decimal Close { get; }

    public decimal AdjustedClose { get; }

    public long Volume { get; }

    private static void ValidatePositive(decimal value, string parameterName)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Value must be greater than zero.");
        }
    }
}