using System.Collections.Immutable;
using System.Text;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Historical;
using Aetherion.MarketData.Validation;

namespace Aetherion.MarketData.Conversion;

public sealed record MarketDataFormatDescriptor(
    string FormatId,
    string FormatVersion,
    ImmutableArray<string> SupportedIntervals);

public sealed record MarketDataProviderDescriptor(
    string ProviderId,
    string DisplayName,
    ImmutableArray<MarketDataFormatDescriptor> Formats);

public interface IMarketDataConverter
{
    MarketDataProviderDescriptor Descriptor { get; }

    MarketDataConversionResult Convert(MarketDataConversionRequest request, CancellationToken cancellationToken = default);
}

public sealed class MarketDataConversionRequest
{
    private readonly ReadOnlyMemory<byte> sourceContent;

    public MarketDataConversionRequest(
        string providerId,
        string formatId,
        string sourceFilename,
        ReadOnlyMemory<byte> sourceContent,
        MarketDataInstrumentMapping instrumentMapping,
        string calendarIdentifier,
        string calendarVersion,
        MarketDataCompletionPolicy completionPolicy,
        DateTimeOffset? sourceRetrievedAtUtc = null,
        string? sourceRetrievalEvidenceDescription = null)
    {
        ProviderId = NormalizeIdentifier(providerId, nameof(providerId));
        FormatId = NormalizeIdentifier(formatId, nameof(formatId));
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilename);
        string normalizedFilename = sourceFilename.Trim();
        if (normalizedFilename.Length > 255
            || normalizedFilename is "." or ".."
            || normalizedFilename.Contains('/')
            || normalizedFilename.Contains('\\')
            || normalizedFilename.Any(char.IsControl))
        {
            throw new ArgumentException("Source filename must be a basename of at most 255 characters without directory components.", nameof(sourceFilename));
        }

        SourceFilename = normalizedFilename;
        SourceContentLength = sourceContent.Length;
        this.sourceContent = sourceContent.Length <= CsvHistoricalMarketDataImporter.MaximumSourceBytes
            ? sourceContent.ToArray()
            : ReadOnlyMemory<byte>.Empty;
        ArgumentNullException.ThrowIfNull(instrumentMapping);
        InstrumentMapping = instrumentMapping;
        ArgumentException.ThrowIfNullOrWhiteSpace(calendarIdentifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(calendarVersion);
        CalendarIdentifier = calendarIdentifier.Trim();
        CalendarVersion = calendarVersion.Trim();
        if (CalendarIdentifier.Length > 128 || CalendarVersion.Length > 128
            || CalendarIdentifier.Any(char.IsControl) || CalendarVersion.Any(char.IsControl))
        {
            throw new ArgumentException("Calendar identity values must be at most 128 characters and contain no control characters.");
        }

        ArgumentNullException.ThrowIfNull(completionPolicy);
        CompletionPolicy = completionPolicy;
        if (sourceRetrievedAtUtc.HasValue
            && (sourceRetrievedAtUtc.Value == default || sourceRetrievedAtUtc.Value.Offset != TimeSpan.Zero))
        {
            throw new ArgumentException("Source retrieval time must be a non-default UTC timestamp with offset zero.", nameof(sourceRetrievedAtUtc));
        }

        if (sourceRetrievedAtUtc.HasValue != !string.IsNullOrWhiteSpace(sourceRetrievalEvidenceDescription))
        {
            throw new ArgumentException("A supplied source retrieval timestamp and its independent evidence description must be provided together.", nameof(sourceRetrievalEvidenceDescription));
        }

        if (sourceRetrievalEvidenceDescription is { Length: > 512 } || sourceRetrievalEvidenceDescription?.Any(char.IsControl) == true)
        {
            throw new ArgumentException("Source retrieval evidence description must be at most 512 characters and contain no control characters.", nameof(sourceRetrievalEvidenceDescription));
        }

        SourceRetrievedAtUtc = sourceRetrievedAtUtc;
        SourceRetrievalEvidenceDescription = sourceRetrievalEvidenceDescription?.Trim();
    }

    public string ProviderId { get; }

    public string FormatId { get; }

    public string SourceFilename { get; }

    public ReadOnlyMemory<byte> SourceContent => sourceContent;

    public int SourceContentLength { get; }

    public MarketDataInstrumentMapping InstrumentMapping { get; }

    public string CalendarIdentifier { get; }

    public string CalendarVersion { get; }

    public MarketDataCompletionPolicy CompletionPolicy { get; }

    public DateTimeOffset? SourceRetrievedAtUtc { get; }

    public string? SourceRetrievalEvidenceDescription { get; }

    private static string NormalizeIdentifier(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        string normalized = value.Trim().ToLowerInvariant();
        if (normalized.Any(char.IsControl))
        {
            throw new ArgumentException("Identifier cannot contain control characters.", parameterName);
        }

        return normalized;
    }
}

public sealed class MarketDataInstrumentMapping
{
    public MarketDataInstrumentMapping(
        string sourceInstrumentIdentifier,
        Instrument instrument,
        IEnumerable<KeyValuePair<string, string>> exchangeNameMappings,
        IEnumerable<KeyValuePair<string, string>>? timeZoneMappings = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceInstrumentIdentifier);
        if (sourceInstrumentIdentifier.Trim().Length > 64 || sourceInstrumentIdentifier.Any(char.IsControl))
        {
            throw new ArgumentException("Source instrument identifier must be at most 64 characters and contain no control characters.", nameof(sourceInstrumentIdentifier));
        }

        SourceInstrumentIdentifier = sourceInstrumentIdentifier.Trim();
        ArgumentNullException.ThrowIfNull(instrument);
        Instrument = instrument;
        ExchangeNameMappings = NormalizeMappings(exchangeNameMappings, nameof(exchangeNameMappings), requireAtLeastOne: true);
        TimeZoneMappings = NormalizeMappings(timeZoneMappings ?? [], nameof(timeZoneMappings), requireAtLeastOne: false);
    }

    public string SourceInstrumentIdentifier { get; }

    public Instrument Instrument { get; }

    public ImmutableDictionary<string, string> ExchangeNameMappings { get; }

    public ImmutableDictionary<string, string> TimeZoneMappings { get; }

    internal MarketDataInstrumentMappingSummary ToSummary(string? effectiveTimeZoneId) => new(
        SourceInstrumentIdentifier,
        Instrument.InstrumentId,
        Instrument.Symbol,
        Instrument.Exchange,
        Instrument.Currency,
        Instrument.AssetType,
        ExchangeNameMappings
            .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Key, StringComparer.Ordinal)
            .Select(item => new MarketDataMappingEntry(item.Key, item.Value))
            .ToImmutableArray(),
        TimeZoneMappings
            .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Key, StringComparer.Ordinal)
            .Select(item => new MarketDataMappingEntry(item.Key, item.Value))
            .ToImmutableArray(),
        effectiveTimeZoneId);

    private static ImmutableDictionary<string, string> NormalizeMappings(
        IEnumerable<KeyValuePair<string, string>> mappings,
        string parameterName,
        bool requireAtLeastOne)
    {
        ArgumentNullException.ThrowIfNull(mappings);
        ImmutableDictionary<string, string>.Builder result = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach ((string key, string value) in mappings)
        {
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value)
                || key.Trim().Length > 128 || value.Trim().Length > 128
                || key.Any(char.IsControl) || value.Any(char.IsControl))
            {
                throw new ArgumentException("Mapping keys and values must be nonempty, at most 128 characters, and contain no control characters.", parameterName);
            }

            if (!result.TryAdd(key.Trim(), value.Trim()))
            {
                throw new ArgumentException($"Mapping contains duplicate key '{key}'.", parameterName);
            }
        }

        if (result.Count == 0 && requireAtLeastOne)
        {
            throw new ArgumentException("At least one explicit exchange-name mapping is required.", parameterName);
        }

        return result.ToImmutable();
    }
}

public enum MarketDataCompletionPolicyKind
{
    LastCompletedSessionDate,
    ExcludeLastObservation
}

public sealed class MarketDataCompletionPolicy
{
    public MarketDataCompletionPolicy(DateOnly? lastCompletedSessionDate, bool excludeLastObservation)
    {
        if (lastCompletedSessionDate.HasValue == excludeLastObservation)
        {
            throw new ArgumentException("Specify exactly one completion policy: a last-completed-session date or terminal-row exclusion.");
        }

        if (lastCompletedSessionDate.HasValue && lastCompletedSessionDate.Value == default)
        {
            throw new ArgumentException("Last completed session date must be a valid non-default date.", nameof(lastCompletedSessionDate));
        }

        LastCompletedSessionDate = lastCompletedSessionDate;
        Kind = lastCompletedSessionDate.HasValue
            ? MarketDataCompletionPolicyKind.LastCompletedSessionDate
            : MarketDataCompletionPolicyKind.ExcludeLastObservation;
    }

    public MarketDataCompletionPolicyKind Kind { get; }

    public DateOnly? LastCompletedSessionDate { get; }

    public static MarketDataCompletionPolicy ThroughLastCompletedSession(DateOnly date) => new(date, false);

    public static MarketDataCompletionPolicy ExcludeLastObservation() => new(null, true);
}

public sealed record MarketDataConversionDiagnostic(
    string Code,
    MarketDataDiagnosticSeverity Severity,
    string Message,
    int? SourceArrayIndex = null,
    DateOnly? SessionDate = null)
{
    public const int MaximumMessageCharacters = 512;

    public string Code { get; init; } = NormalizeRequired(Code, nameof(Code));

    public MarketDataDiagnosticSeverity Severity { get; init; } = Enum.IsDefined(Severity)
        ? Severity
        : throw new ArgumentOutOfRangeException(nameof(Severity));

    public string Message { get; init; } = NormalizeMessage(Message);

    public int? SourceArrayIndex { get; init; } = SourceArrayIndex is null or >= 0
        ? SourceArrayIndex
        : throw new ArgumentOutOfRangeException(nameof(SourceArrayIndex));

    public DateOnly? SessionDate { get; init; } = SessionDate is { } date && date == default
        ? throw new ArgumentOutOfRangeException(nameof(SessionDate))
        : SessionDate;

    private static string NormalizeRequired(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        string normalized = value.Trim();
        if (normalized.Any(char.IsControl))
        {
            throw new ArgumentException("Value cannot contain control characters.", parameterName);
        }

        return normalized;
    }

    internal static string NormalizeMessage(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        StringBuilder normalized = new(Math.Min(value.Length, MaximumMessageCharacters));
        bool previousWasSpace = true;
        bool truncated = false;
        foreach (char character in value)
        {
            char safeCharacter = char.IsControl(character) || char.IsWhiteSpace(character) ? ' ' : character;
            if (safeCharacter == ' ')
            {
                if (previousWasSpace)
                {
                    continue;
                }

                previousWasSpace = true;
            }
            else
            {
                previousWasSpace = false;
            }

            if (normalized.Length == MaximumMessageCharacters - 3)
            {
                truncated = true;
                break;
            }

            normalized.Append(safeCharacter);
        }

        string result = normalized.ToString().TrimEnd();
        if (result.Length == 0)
        {
            return "Diagnostic message contains no printable text.";
        }

        return truncated ? result + "..." : result;
    }
}

public sealed record MarketDataMetadataEntry(string Key, string? Value);

public sealed record MarketDataMappingEntry(string SourceValue, string MappedValue);

public sealed record MarketDataInstrumentMappingSummary(
    string SourceInstrumentIdentifier,
    string InstrumentId,
    string Symbol,
    string Exchange,
    string Currency,
    AssetType AssetType,
    ImmutableArray<MarketDataMappingEntry> ExchangeNameMappings,
    ImmutableArray<MarketDataMappingEntry> TimeZoneMappings,
    string? EffectiveTimeZoneId);

public sealed record MarketDataCompletionPolicySummary(
    MarketDataCompletionPolicyKind Kind,
    DateOnly? LastCompletedSessionDate,
    string EvidenceLimitation);

public sealed record MarketDataConversionReport(
    string SchemaIdentifier,
    int SchemaVersion,
    string ProviderId,
    string SourceFormatId,
    string SourceFormatVersion,
    string ConverterIdentifier,
    string ConverterVersion,
    string CsvSchemaIdentifier,
    string SourceFilename,
    string? SourceSha256,
    string? ConvertedCsvSha256,
    string CalendarIdentifier,
    string CalendarVersion,
    ImmutableArray<MarketDataMetadataEntry> SourceMetadata,
    MarketDataInstrumentMappingSummary InstrumentMapping,
    MarketDataCompletionPolicySummary CompletionPolicy,
    int SourceTimestampCount,
    int IncludedObservationCount,
    int ExcludedObservationCount,
    int BlankValueCount,
    int DiagnosticCount,
    bool DiagnosticsTruncated,
    ImmutableArray<MarketDataConversionDiagnostic> Diagnostics,
    PriceAdjustmentPolicy PriceAdjustmentPolicy,
    string? ProviderAdjustmentMethodology,
    HistoricalVolumeAdjustmentPolicy VolumeAdjustmentPolicy,
    HistoricalAvailabilityPolicy AvailabilityPolicy,
    bool ProviderRevisionInformationAvailable,
    DateTimeOffset? SourceRetrievedAtUtc,
    string? SourceRetrievalEvidenceDescription,
    bool SourceRetrievalEvidenceIndependentlyVerified,
    DateTimeOffset ConversionExecutedAtUtc);

public sealed class MarketDataConversionResult
{
    private MarketDataConversionResult(
        bool succeeded,
        ImmutableArray<byte> csvContent,
        MarketDataConversionReport report,
        string? failureCode,
        string? failureMessage)
    {
        if (succeeded && (csvContent.IsDefaultOrEmpty || report.ConvertedCsvSha256 is null || failureCode is not null))
        {
            throw new ArgumentException("Successful conversion requires CSV content and its checksum, and cannot have a failure.");
        }

        if (!succeeded && (!csvContent.IsEmpty || report.ConvertedCsvSha256 is not null || string.IsNullOrWhiteSpace(failureCode)))
        {
            throw new ArgumentException("Failed conversion cannot publish CSV content and must have a failure code.");
        }

        Succeeded = succeeded;
        CsvContent = csvContent;
        Report = report;
        FailureCode = failureCode;
        FailureMessage = failureMessage;
    }

    public bool Succeeded { get; }

    public ImmutableArray<byte> CsvContent { get; }

    public MarketDataConversionReport Report { get; }

    public string? FailureCode { get; }

    public string? FailureMessage { get; }

    public static MarketDataConversionResult CreateSuccess(ImmutableArray<byte> csvContent, MarketDataConversionReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return new(true, csvContent, report, null, null);
    }

    public static MarketDataConversionResult CreateFailure(MarketDataConversionReport report, string code, string message)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return new(false, ImmutableArray<byte>.Empty, report, code, message);
    }
}
