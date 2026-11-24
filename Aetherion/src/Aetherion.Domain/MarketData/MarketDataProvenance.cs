namespace Aetherion.Domain.MarketData;

public sealed record MarketDataProvenance
{
    public MarketDataProvenance(
        string sourceId,
        DateTimeOffset? retrievedAtUtc,
        PriceAdjustmentPolicy adjustmentPolicy,
        DateTimeOffset? dataAvailableAtUtc = null,
        string? datasetId = null,
        string? providerRevisionId = null,
        string? providerAdjustmentDescription = null,
        bool allowUnknownRetrievedAtForRetrospectiveResearch = false)
    {
        SourceId = NormalizeRequiredText(sourceId, nameof(sourceId));
        if (retrievedAtUtc.HasValue)
        {
            ValidateUtc(retrievedAtUtc.Value, nameof(retrievedAtUtc));
        }
        else if (!allowUnknownRetrievedAtForRetrospectiveResearch)
        {
            throw new ArgumentNullException(nameof(retrievedAtUtc), "Source retrieval time is required unless explicitly unknown for retrospective research.");
        }

        if (dataAvailableAtUtc.HasValue)
        {
            ValidateUtc(dataAvailableAtUtc.Value, nameof(dataAvailableAtUtc));
        }

        if (!Enum.IsDefined(adjustmentPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(adjustmentPolicy), adjustmentPolicy, "Unsupported price adjustment policy.");
        }

        string? adjustmentDescription = NormalizeOptionalText(providerAdjustmentDescription, nameof(providerAdjustmentDescription));
        if (adjustmentPolicy == PriceAdjustmentPolicy.ProviderDefined && adjustmentDescription is null)
        {
            throw new ArgumentException("Provider-defined adjustments require an adjustment description.", nameof(providerAdjustmentDescription));
        }

        if (adjustmentPolicy != PriceAdjustmentPolicy.ProviderDefined && adjustmentDescription is not null)
        {
            throw new ArgumentException("An adjustment description is valid only for a provider-defined policy.", nameof(providerAdjustmentDescription));
        }

        RetrievedAtUtc = retrievedAtUtc;
        AdjustmentPolicy = adjustmentPolicy;
        DataAvailableAtUtc = dataAvailableAtUtc;
        DatasetId = NormalizeOptionalText(datasetId, nameof(datasetId));
        ProviderRevisionId = NormalizeOptionalText(providerRevisionId, nameof(providerRevisionId));
        ProviderAdjustmentDescription = adjustmentDescription;
    }

    public string SourceId { get; }

    public string? DatasetId { get; }

    public DateTimeOffset? RetrievedAtUtc { get; }

    public DateTimeOffset? DataAvailableAtUtc { get; }

    public PriceAdjustmentPolicy AdjustmentPolicy { get; }

    public string? ProviderRevisionId { get; }

    public string? ProviderAdjustmentDescription { get; }

    public DateTimeOffset RequireRetrievedAtUtc() => RetrievedAtUtc
        ?? throw new InvalidOperationException("Source retrieval time is unknown.");

    internal static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value == default || value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be non-default and have UTC offset zero.", parameterName);
        }
    }

    private static string NormalizeRequiredText(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value is required.", parameterName);
        }

        return NormalizeOptionalText(value, parameterName)!;
    }

    private static string? NormalizeOptionalText(string? value, string parameterName)
    {
        if (value is null)
        {
            return null;
        }

        string normalized = value.Trim();
        if (normalized.Length == 0 || normalized.Any(char.IsControl))
        {
            throw new ArgumentException("Value must be nonempty and contain no control characters.", parameterName);
        }

        return normalized;
    }
}