namespace Aetherion.MarketData.Validation;

public sealed record MarketDataValidationOptions
{
    public DateOnly? ExpectedStartDate { get; init; }

    public DateOnly? ExpectedEndDate { get; init; }

    public bool RequireAdjustedClose { get; init; }

    public bool RequireCompleteSessions { get; init; }

    public decimal? SuspiciousPriceChangeFraction { get; init; }

    public decimal? SuspiciousVolumeChangeFraction { get; init; }

    internal void Validate()
    {
        if (ExpectedStartDate.HasValue && ExpectedEndDate.HasValue && ExpectedStartDate > ExpectedEndDate)
        {
            throw new ArgumentException("Expected start date must be on or before expected end date.");
        }

        if (SuspiciousPriceChangeFraction is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(SuspiciousPriceChangeFraction), "Threshold must be greater than zero.");
        }

        if (SuspiciousVolumeChangeFraction is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(SuspiciousVolumeChangeFraction), "Threshold must be greater than zero.");
        }
    }
}