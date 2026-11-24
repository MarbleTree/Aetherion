using System.Collections.Immutable;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;

namespace Aetherion.MarketData.Historical;

public sealed class HistoricalDatasetImportSpecification
{
    public const string SchemaIdentifier = "aetherion.a1.historical-import.v1";
    public const int CurrentSchemaVersion = 1;

    public HistoricalDatasetImportSpecification(
        string datasetIdentifier,
        Instrument instrument,
        string? sourceIdentifier,
        string sourceFormat,
        string sourceFormatVersion,
        string sourceFilename,
        string? declaredMarket,
        string? declaredTimeZoneId,
        PriceAdjustmentPolicy priceAdjustmentPolicy,
        HistoricalVolumeAdjustmentPolicy volumeAdjustmentPolicy,
        string? providerRevisionIdentifier,
        string? providerAdjustmentMethodology,
        string? providerVolumeAdjustmentMethodology,
        DateTimeOffset? sourceRetrievedAtUtc,
        HistoricalAvailabilityPolicy availabilityPolicy,
        string calendarIdentifier,
        string calendarVersion,
        HistoricalMissingSessionPolicy missingSessionPolicy,
        HistoricalDuplicateSessionPolicy duplicateSessionPolicy,
        HistoricalInvalidRowPolicy invalidRowPolicy,
        bool importAdjustedCloseColumn,
        bool importAvailabilityColumn,
        bool importProviderRevisionColumn,
        bool closeEqualsAdjustedCloseDeclared,
        IEnumerable<DateOnly>? exceptionalCalendarClosures = null,
        int importSchemaVersion = CurrentSchemaVersion)
    {
        DatasetIdentifier = NormalizeRequired(datasetIdentifier, nameof(datasetIdentifier));
        ArgumentNullException.ThrowIfNull(instrument);
        Instrument = instrument;
        SourceIdentifier = NormalizeOptional(sourceIdentifier, nameof(sourceIdentifier));
        SourceFormat = NormalizeRequired(sourceFormat, nameof(sourceFormat)).ToLowerInvariant();
        SourceFormatVersion = NormalizeRequired(sourceFormatVersion, nameof(sourceFormatVersion));
        SourceFilename = NormalizeFilename(sourceFilename);
        DeclaredMarket = NormalizeOptional(declaredMarket, nameof(declaredMarket));
        DeclaredTimeZoneId = NormalizeOptional(declaredTimeZoneId, nameof(declaredTimeZoneId));
        if (!Enum.IsDefined(priceAdjustmentPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(priceAdjustmentPolicy));
        }

        if (!Enum.IsDefined(volumeAdjustmentPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(volumeAdjustmentPolicy));
        }

        if (!Enum.IsDefined(availabilityPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(availabilityPolicy));
        }

        if (!Enum.IsDefined(missingSessionPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(missingSessionPolicy));
        }

        if (!Enum.IsDefined(duplicateSessionPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(duplicateSessionPolicy));
        }

        if (!Enum.IsDefined(invalidRowPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(invalidRowPolicy));
        }

        if (sourceRetrievedAtUtc.HasValue)
        {
            ValidateUtc(sourceRetrievedAtUtc.Value, nameof(sourceRetrievedAtUtc));
        }

        ProviderRevisionIdentifier = NormalizeOptional(providerRevisionIdentifier, nameof(providerRevisionIdentifier));
        ProviderAdjustmentMethodology = NormalizeOptional(providerAdjustmentMethodology, nameof(providerAdjustmentMethodology));
        ProviderVolumeAdjustmentMethodology = NormalizeOptional(providerVolumeAdjustmentMethodology, nameof(providerVolumeAdjustmentMethodology));
        if (priceAdjustmentPolicy == PriceAdjustmentPolicy.ProviderDefined && ProviderAdjustmentMethodology is null)
        {
            throw new ArgumentException("Provider-defined price adjustment requires its methodology.", nameof(providerAdjustmentMethodology));
        }

        if (priceAdjustmentPolicy != PriceAdjustmentPolicy.ProviderDefined && ProviderAdjustmentMethodology is not null)
        {
            throw new ArgumentException("An adjustment methodology is valid only for a provider-defined price policy.", nameof(providerAdjustmentMethodology));
        }

        if (volumeAdjustmentPolicy == HistoricalVolumeAdjustmentPolicy.ProviderDefined && ProviderVolumeAdjustmentMethodology is null)
        {
            throw new ArgumentException("Provider-defined volume adjustment requires documented methodology.", nameof(providerVolumeAdjustmentMethodology));
        }

        if (volumeAdjustmentPolicy != HistoricalVolumeAdjustmentPolicy.ProviderDefined && ProviderVolumeAdjustmentMethodology is not null)
        {
            throw new ArgumentException("A volume adjustment methodology is valid only for provider-defined volume policy.", nameof(providerVolumeAdjustmentMethodology));
        }

        if (availabilityPolicy == HistoricalAvailabilityPolicy.DocumentedProviderPolicy)
        {
            throw new NotSupportedException("DocumentedProviderPolicy is reserved for a future versioned provider-rule implementation.");
        }

        if (availabilityPolicy == HistoricalAvailabilityPolicy.ExplicitPerObservation && !importAvailabilityColumn)
        {
            throw new ArgumentException("ExplicitPerObservation requires the configured DataAvailableAtUtc column.", nameof(importAvailabilityColumn));
        }

        if (availabilityPolicy == HistoricalAvailabilityPolicy.UnknownHistoricalAvailability && importAvailabilityColumn)
        {
            throw new ArgumentException("UnknownHistoricalAvailability cannot import observation availability timestamps.", nameof(importAvailabilityColumn));
        }

        if (closeEqualsAdjustedCloseDeclared
            && (priceAdjustmentPolicy != PriceAdjustmentPolicy.Raw || importAdjustedCloseColumn))
        {
            throw new ArgumentException(
                "Close-to-adjusted-close equivalence may be declared only for raw policy when the adjusted-close column is absent.",
                nameof(closeEqualsAdjustedCloseDeclared));
        }

        if (importSchemaVersion != CurrentSchemaVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(importSchemaVersion), importSchemaVersion, "Unsupported historical import schema version.");
        }

        if (!string.Equals(SourceFormat, "csv", StringComparison.Ordinal))
        {
            throw new ArgumentException("This importer supports the csv source format only.", nameof(sourceFormat));
        }

        PriceAdjustmentPolicy = priceAdjustmentPolicy;
        VolumeAdjustmentPolicy = volumeAdjustmentPolicy;
        SourceRetrievedAtUtc = sourceRetrievedAtUtc;
        AvailabilityPolicy = availabilityPolicy;
        CalendarIdentifier = NormalizeRequired(calendarIdentifier, nameof(calendarIdentifier));
        CalendarVersion = NormalizeRequired(calendarVersion, nameof(calendarVersion));
        MissingSessionPolicy = missingSessionPolicy;
        DuplicateSessionPolicy = duplicateSessionPolicy;
        InvalidRowPolicy = invalidRowPolicy;
        ImportAdjustedCloseColumn = importAdjustedCloseColumn;
        ImportAvailabilityColumn = importAvailabilityColumn;
        ImportProviderRevisionColumn = importProviderRevisionColumn;
        CloseEqualsAdjustedCloseDeclared = closeEqualsAdjustedCloseDeclared;
        ExceptionalCalendarClosures = (exceptionalCalendarClosures ?? []).Order().ToImmutableArray();
        if (ExceptionalCalendarClosures.Any(date => date == default)
            || ExceptionalCalendarClosures.Distinct().Count() != ExceptionalCalendarClosures.Length)
        {
            throw new ArgumentException("Exceptional calendar closures must be valid, unique dates.", nameof(exceptionalCalendarClosures));
        }

        ImportSchemaVersion = importSchemaVersion;
    }

    public string DatasetIdentifier { get; }

    public Instrument Instrument { get; }

    public string? SourceIdentifier { get; }

    public string SourceFormat { get; }

    public string SourceFormatVersion { get; }

    public string SourceFilename { get; }

    public string? DeclaredMarket { get; }

    public string? DeclaredTimeZoneId { get; }

    public PriceAdjustmentPolicy PriceAdjustmentPolicy { get; }

    public HistoricalVolumeAdjustmentPolicy VolumeAdjustmentPolicy { get; }

    public string? ProviderRevisionIdentifier { get; }

    public string? ProviderAdjustmentMethodology { get; }

    public string? ProviderVolumeAdjustmentMethodology { get; }

    public DateTimeOffset? SourceRetrievedAtUtc { get; }

    public HistoricalAvailabilityPolicy AvailabilityPolicy { get; }

    public string CalendarIdentifier { get; }

    public string CalendarVersion { get; }

    public HistoricalMissingSessionPolicy MissingSessionPolicy { get; }

    public HistoricalDuplicateSessionPolicy DuplicateSessionPolicy { get; }

    public HistoricalInvalidRowPolicy InvalidRowPolicy { get; }

    public bool ImportAdjustedCloseColumn { get; }

    public bool ImportAvailabilityColumn { get; }

    public bool ImportProviderRevisionColumn { get; }

    public bool CloseEqualsAdjustedCloseDeclared { get; }

    public ImmutableArray<DateOnly> ExceptionalCalendarClosures { get; }

    public int ImportSchemaVersion { get; }

    private static string NormalizeFilename(string value)
    {
        string normalized = NormalizeRequired(value, nameof(value));
        if (!string.Equals(Path.GetFileName(normalized), normalized, StringComparison.Ordinal)
            || normalized is "." or "..")
        {
            throw new ArgumentException("Source filename must be a basename without directory components.", nameof(value));
        }

        return normalized;
    }

    private static string NormalizeRequired(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value is required.", parameterName);
        }

        return NormalizeOptional(value, parameterName)!;
    }

    private static string? NormalizeOptional(string? value, string parameterName)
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

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value == default || value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be non-default and have UTC offset zero.", parameterName);
        }
    }
}
