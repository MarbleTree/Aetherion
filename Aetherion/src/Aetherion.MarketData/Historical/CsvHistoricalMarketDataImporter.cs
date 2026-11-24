using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Contracts;
using Aetherion.MarketData.Fixtures;
using Aetherion.MarketData.Validation;

namespace Aetherion.MarketData.Historical;

public sealed class CsvHistoricalMarketDataImporter : IHistoricalMarketDataImporter
{
    public const string NormalizationAlgorithmIdentifier = "aetherion.a1.csv-importer.v1";
    public const int MaximumSourceBytes = 16 * 1024 * 1024;
    private static readonly UTF8Encoding StrictUtf8Encoding = new(false, true);
    private static readonly string[] RequiredColumns = ["Date", "Open", "High", "Low", "Close", "Volume"];
    private static readonly string[] OptionalColumns = ["AdjustedClose", "DataAvailableAtUtc", "ProviderRevisionId"];
    private static readonly string[] UtcTimestampFormats =
    [
        "yyyy-MM-dd'T'HH:mm:ss'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"
    ];

    public HistoricalDatasetImportResult Import(
        HistoricalDatasetImportSpecification specification,
        ITradingCalendar calendar,
        ReadOnlyMemory<byte> sourceContent,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(calendar);
        cancellationToken.ThrowIfCancellationRequested();
        string sourceSha256 = Convert.ToHexString(SHA256.HashData(sourceContent.Span)).ToLowerInvariant();
        List<MarketDataDiagnostic> diagnostics = [];
        List<ParsedRow> parsedRows = [];
        List<HistoricalDatasetObservation> observations = [];
        List<CsvTextParser.CsvRecord> records = [];
        bool globalFailure = false;

        if (sourceContent.Length > MaximumSourceBytes)
        {
            diagnostics.Add(Error("csv.input_too_large", $"Source exceeds the {MaximumSourceBytes}-byte limit."));
            globalFailure = true;
        }
        else
        {
            string text;
            try
            {
                text = StrictUtf8Encoding.GetString(sourceContent.Span);
            }
            catch (DecoderFallbackException)
            {
                diagnostics.Add(Error("csv.invalid_utf8", "Input is not valid UTF-8."));
                text = string.Empty;
                globalFailure = true;
            }

            if (!globalFailure)
            {
                if (text.Length > 0 && text[0] == '\uFEFF')
                {
                    text = text[1..];
                }

                CsvTextParser.CsvParseResult result = CsvTextParser.ParseRecords(text, cancellationToken);
                records = result.Records;
                foreach (MarketDataDiagnostic diagnostic in result.Diagnostics)
                {
                    MarketDataDiagnosticSeverity severity = specification.InvalidRowPolicy == HistoricalInvalidRowPolicy.ExcludeInvalidRows
                        && records.Count > 0
                        && diagnostic.RowNumber > records[0].StartLine
                        ? MarketDataDiagnosticSeverity.Warning
                        : diagnostic.Severity;
                    diagnostics.Add(new MarketDataDiagnostic(
                        diagnostic.Code,
                        severity,
                        diagnostic.Message,
                        diagnostic.SessionDate,
                        diagnostic.RowNumber));
                }

                globalFailure = diagnostics.Any(item => item.Severity == MarketDataDiagnosticSeverity.Error);
                if (records.Count == 0)
                {
                    diagnostics.Add(Error("csv.empty", "CSV source must contain a header and at least one data row."));
                    globalFailure = true;
                }
                else
                {
                    Dictionary<string, int>? columns = ValidateHeader(records[0], specification, diagnostics);
                    if (columns is null)
                    {
                        globalFailure = true;
                    }
                    else if (records.Count == 1)
                    {
                        diagnostics.Add(Error("csv.no_data_rows", "CSV source contains no data rows."));
                        globalFailure = true;
                    }
                    else
                    {
                        DateOnly? previousSourceDate = null;
                        foreach (CsvTextParser.CsvRecord record in records.Skip(1))
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            ParsedRow? row = ParseRow(record, columns, specification, diagnostics);
                            if (row is not null)
                            {
                                if (previousSourceDate.HasValue && row.SessionDate < previousSourceDate.Value)
                                {
                                    diagnostics.Add(new MarketDataDiagnostic(
                                        "csv.source_order_normalized",
                                        MarketDataDiagnosticSeverity.Warning,
                                        "Source rows were out of session order; normalized output is sorted by session date.",
                                        row.SessionDate,
                                        row.SourceRowNumber));
                                }

                                previousSourceDate = row.SessionDate;
                                parsedRows.Add(row);
                            }
                        }
                    }
                }
            }
        }

        List<ParsedRow> candidates = ResolveDuplicates(parsedRows, specification, diagnostics);
        foreach (ParsedRow row in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!ValidateTradingSession(row, calendar, specification, diagnostics))
            {
                row.IsValid = false;
            }

            if (!row.IsValid)
            {
                continue;
            }

            decimal? normalizedAdjustedClose = specification.CloseEqualsAdjustedCloseDeclared
                ? row.Close
                : specification.PriceAdjustmentPolicy is PriceAdjustmentPolicy.Unknown or PriceAdjustmentPolicy.Raw
                    ? null
                    : row.ProviderAdjustedClose;
            observations.Add(new HistoricalDatasetObservation(
                row.SourceRowNumber,
                row.SessionDate!.Value,
                row.Open!.Value,
                row.High!.Value,
                row.Low!.Value,
                row.Close!.Value,
                row.Volume!.Value,
                row.ProviderAdjustedClose,
                normalizedAdjustedClose,
                row.DataAvailableAtUtc,
                row.ProviderRevisionId));
        }

        observations = observations.OrderBy(item => item.SessionDate).ThenBy(item => item.SourceRowNumber).ToList();
        int missingSessions = AddMissingSessionDiagnostics(observations, calendar, specification, diagnostics);
        int totalRows = CountInputRows(records, diagnostics);
        int acceptedRows = observations.Count;
        int rejectedRows = Math.Max(0, totalRows - acceptedRows);
        int duplicateRows = diagnostics.Count(item => item.Code == "data.duplicate_session");
        int nonTradingDates = diagnostics.Count(item => item.Code == "calendar.non_trading_session");
        int invalidPrices = diagnostics.Count(item => item.Code is "csv.invalid_price" or "csv.invalid_adjusted_close" or "csv.raw_adjusted_close_mismatch");
        int invalidOhlc = diagnostics.Count(item => item.Code == "csv.invalid_ohlc");
        int invalidVolume = diagnostics.Count(item => item.Code == "csv.invalid_volume");
        int missingAdjusted = observations.Count(item => !item.NormalizedAdjustedClose.HasValue);
        int unknownAvailability = specification.AvailabilityPolicy == HistoricalAvailabilityPolicy.UnknownHistoricalAvailability
            ? acceptedRows
            : observations.Count(item => !item.DataAvailableAtUtc.HasValue);
        int revisionRows = observations.Count(item => item.ProviderRevisionId is not null);
        foreach (HistoricalDatasetObservation observation in observations)
        {
            if (!observation.NormalizedAdjustedClose.HasValue)
            {
                diagnostics.Add(new MarketDataDiagnostic(
                    "data.adjusted_close_missing",
                    MarketDataDiagnosticSeverity.Warning,
                    "No semantically usable adjusted-close value is available for this observation.",
                    observation.SessionDate,
                    observation.SourceRowNumber));
            }

            if (!observation.DataAvailableAtUtc.HasValue)
            {
                diagnostics.Add(new MarketDataDiagnostic(
                    "data.availability_unknown",
                    MarketDataDiagnosticSeverity.Warning,
                    "Historical observation availability is unknown; source retrieval time is not a substitute.",
                    observation.SessionDate,
                    observation.SourceRowNumber));
            }
        }

        DateOnly? earliest = observations.Count == 0 ? null : observations[0].SessionDate;
        DateOnly? latest = observations.Count == 0 ? null : observations[^1].SessionDate;
        HistoricalDataQualityReport quality = new(
            totalRows,
            acceptedRows,
            rejectedRows,
            duplicateRows,
            missingSessions,
            nonTradingDates,
            invalidPrices,
            invalidOhlc,
            invalidVolume,
            missingAdjusted,
            unknownAvailability,
            revisionRows,
            earliest,
            latest,
            diagnostics);
        HistoricalResearchReadinessAssessment readiness = AssessReadiness(specification, quality, observations, globalFailure);
        HistoricalImportFingerprint fingerprint = HistoricalImportFingerprinter.Compute(specification, sourceSha256);
        return new HistoricalDatasetImportResult(specification, sourceSha256, fingerprint, observations, quality, readiness);
    }

    private static Dictionary<string, int>? ValidateHeader(
        CsvTextParser.CsvRecord record,
        HistoricalDatasetImportSpecification specification,
        List<MarketDataDiagnostic> diagnostics)
    {
        Dictionary<string, int> indexes = new(StringComparer.Ordinal);
        for (int index = 0; index < record.Fields.Count; index++)
        {
            string field = record.Fields[index].Trim();
            if (!indexes.TryAdd(field, index))
            {
                diagnostics.Add(Error("csv.duplicate_column", $"Column '{field}' is repeated.", record.StartLine));
            }
        }

        foreach (string name in RequiredColumns)
        {
            if (!indexes.ContainsKey(name))
            {
                diagnostics.Add(Error("csv.required_column_missing", $"Required column '{name}' is missing.", record.StartLine));
            }
        }

        Dictionary<string, bool> configuredOptionalColumns = new(StringComparer.Ordinal)
        {
            ["AdjustedClose"] = specification.ImportAdjustedCloseColumn,
            ["DataAvailableAtUtc"] = specification.ImportAvailabilityColumn,
            ["ProviderRevisionId"] = specification.ImportProviderRevisionColumn
        };
        foreach (string name in OptionalColumns)
        {
            bool present = indexes.ContainsKey(name);
            bool configured = configuredOptionalColumns[name];
            if (present != configured)
            {
                diagnostics.Add(Error(
                    present ? "csv.optional_column_not_configured" : "csv.configured_column_missing",
                    present
                        ? $"Column '{name}' is present but was not enabled in the import specification."
                        : $"Column '{name}' is enabled in the import specification but missing from the header.",
                    record.StartLine));
            }
        }

        foreach (string name in indexes.Keys)
        {
            if (!RequiredColumns.Contains(name, StringComparer.Ordinal) && !OptionalColumns.Contains(name, StringComparer.Ordinal))
            {
                diagnostics.Add(Error("csv.unknown_column", $"Column '{name}' is not supported by schema v1.", record.StartLine));
            }
        }

        return diagnostics.Any(item => item.Severity == MarketDataDiagnosticSeverity.Error)
            ? null
            : indexes;
    }

    private static ParsedRow? ParseRow(
        CsvTextParser.CsvRecord record,
        IReadOnlyDictionary<string, int> columns,
        HistoricalDatasetImportSpecification specification,
        List<MarketDataDiagnostic> diagnostics)
    {
        int severityStart = diagnostics.Count;
        if (record.Fields.Count != columns.Count)
        {
            AddRowIssue(diagnostics, specification, "csv.column_count_mismatch", $"Expected {columns.Count} fields but found {record.Fields.Count}.", null, record.StartLine);
            return null;
        }

        DateOnly? date = ParseDate("Date", record, columns, specification, diagnostics);
        decimal? open = ParseDecimal("Open", record, columns, specification, diagnostics, required: true);
        decimal? high = ParseDecimal("High", record, columns, specification, diagnostics, required: true);
        decimal? low = ParseDecimal("Low", record, columns, specification, diagnostics, required: true);
        decimal? close = ParseDecimal("Close", record, columns, specification, diagnostics, required: true);
        decimal? volume = ParseDecimal("Volume", record, columns, specification, diagnostics, required: true);
        decimal? adjustedClose = specification.ImportAdjustedCloseColumn
            ? ParseDecimal("AdjustedClose", record, columns, specification, diagnostics, required: false)
            : null;
        DateTimeOffset? availableAt = specification.ImportAvailabilityColumn
            ? ParseTimestamp("DataAvailableAtUtc", record, columns, specification, diagnostics, required: true)
            : null;
        string? revisionId = specification.ImportProviderRevisionColumn
            ? NullIfBlank(GetValue("ProviderRevisionId", record, columns))
            : null;

        bool valuesPresent = date.HasValue && open.HasValue && high.HasValue && low.HasValue && close.HasValue && volume.HasValue
            && (!specification.ImportAvailabilityColumn || availableAt.HasValue);
        if (!valuesPresent)
        {
            return null;
        }

        DateOnly sessionDate = date.GetValueOrDefault();
        decimal openValue = open.GetValueOrDefault();
        decimal highValue = high.GetValueOrDefault();
        decimal lowValue = low.GetValueOrDefault();
        decimal closeValue = close.GetValueOrDefault();
        decimal volumeValue = volume.GetValueOrDefault();

        if (new[] { openValue, highValue, lowValue, closeValue }.Any(value => value <= 0))
        {
            AddRowIssue(diagnostics, specification, "csv.invalid_price", "Open, high, low, and close prices must be positive.", sessionDate, record.StartLine);
        }

        if (adjustedClose.HasValue && adjustedClose.Value <= 0)
        {
            AddRowIssue(diagnostics, specification, "csv.invalid_adjusted_close", "AdjustedClose must be positive when supplied.", sessionDate, record.StartLine);
        }

        if (highValue < lowValue || openValue < lowValue || openValue > highValue || closeValue < lowValue || closeValue > highValue)
        {
            AddRowIssue(diagnostics, specification, "csv.invalid_ohlc", "OHLC values do not satisfy Low <= Open/Close <= High.", sessionDate, record.StartLine);
        }

        if (volumeValue < 0)
        {
            AddRowIssue(diagnostics, specification, "csv.invalid_volume", "Volume cannot be negative.", sessionDate, record.StartLine);
        }

        if (specification.PriceAdjustmentPolicy == PriceAdjustmentPolicy.Raw
            && adjustedClose.HasValue
            && adjustedClose.Value != closeValue)
        {
            AddRowIssue(diagnostics, specification, "csv.raw_adjusted_close_mismatch", "Raw adjustment policy requires AdjustedClose to equal Close.", sessionDate, record.StartLine);
        }

        bool valid = diagnostics.Count == severityStart;
        if (valid)
        {
            try
            {
                _ = new MarketBar(
                    specification.Instrument,
                    sessionDate,
                    openValue,
                    highValue,
                    lowValue,
                    closeValue,
                    adjustedClose: null,
                    volume: volumeValue,
                    adjustmentPolicy: PriceAdjustmentPolicy.Unknown);
            }
            catch (ArgumentException)
            {
                AddRowIssue(diagnostics, specification, "csv.invalid_market_bar", "Row violates the domain OHLCV contract.", sessionDate, record.StartLine);
                valid = false;
            }
        }

        return new ParsedRow(
            record.StartLine,
            sessionDate,
            openValue,
            highValue,
            lowValue,
            closeValue,
            volumeValue,
            adjustedClose,
            availableAt,
            revisionId,
            valid);
    }

    private static List<ParsedRow> ResolveDuplicates(
        IEnumerable<ParsedRow> rows,
        HistoricalDatasetImportSpecification specification,
        List<MarketDataDiagnostic> diagnostics)
    {
        List<ParsedRow> resolved = [];
        HashSet<DateOnly> seen = [];
        foreach (ParsedRow row in rows.OrderBy(item => item.SourceRowNumber))
        {
            if (row.SessionDate is not DateOnly date || seen.Add(date))
            {
                resolved.Add(row);
                continue;
            }

            row.IsValid = false;
            MarketDataDiagnosticSeverity severity = specification.DuplicateSessionPolicy == HistoricalDuplicateSessionPolicy.RejectImport
                ? MarketDataDiagnosticSeverity.Error
                : MarketDataDiagnosticSeverity.Warning;
            diagnostics.Add(new MarketDataDiagnostic(
                "data.duplicate_session",
                severity,
                specification.DuplicateSessionPolicy == HistoricalDuplicateSessionPolicy.RejectImport
                    ? "Duplicate session row blocks the import."
                    : "Duplicate session row was excluded; the first source row is retained.",
                date,
                row.SourceRowNumber));
            resolved.Add(row);
        }

        return resolved;
    }

    private static bool ValidateTradingSession(
        ParsedRow row,
        ITradingCalendar calendar,
        HistoricalDatasetImportSpecification specification,
        List<MarketDataDiagnostic> diagnostics)
    {
        if (row.SessionDate is not DateOnly date)
        {
            return false;
        }

        try
        {
            if (calendar.IsTradingSession(date))
            {
                return row.IsValid;
            }

            AddRowIssue(diagnostics, specification, "calendar.non_trading_session", "Date is not a session in the declared trading calendar.", date, row.SourceRowNumber);
            row.IsValid = false;
            return false;
        }
        catch (NotSupportedException)
        {
            diagnostics.Add(new MarketDataDiagnostic(
                "calendar.unsupported_date",
                MarketDataDiagnosticSeverity.Error,
                "Date is outside the declared calendar's supported range.",
                date,
                row.SourceRowNumber));
            row.IsValid = false;
            return false;
        }
    }

    private static int AddMissingSessionDiagnostics(
        IReadOnlyList<HistoricalDatasetObservation> observations,
        ITradingCalendar calendar,
        HistoricalDatasetImportSpecification specification,
        List<MarketDataDiagnostic> diagnostics)
    {
        if (observations.Count < 2)
        {
            return 0;
        }

        HashSet<DateOnly> present = observations.Select(item => item.SessionDate).ToHashSet();
        int missing = 0;
        for (DateOnly date = observations[0].SessionDate.AddDays(1); date < observations[^1].SessionDate; date = date.AddDays(1))
        {
            if (present.Contains(date))
            {
                continue;
            }

            try
            {
                if (!calendar.IsTradingSession(date))
                {
                    continue;
                }
            }
            catch (NotSupportedException)
            {
                diagnostics.Add(new MarketDataDiagnostic(
                    "calendar.unsupported_date",
                    MarketDataDiagnosticSeverity.Error,
                    "A missing-session range extends outside the declared calendar's supported range.",
                    date));
                break;
            }

            missing++;
            MarketDataDiagnosticSeverity severity = specification.MissingSessionPolicy == HistoricalMissingSessionPolicy.RejectImport
                ? MarketDataDiagnosticSeverity.Error
                : MarketDataDiagnosticSeverity.Warning;
            diagnostics.Add(new MarketDataDiagnostic(
                "data.missing_trading_session",
                severity,
                "Trading session is absent; data was not forward-filled or interpolated.",
                date));
        }

        return missing;
    }

    private static HistoricalResearchReadinessAssessment AssessReadiness(
        HistoricalDatasetImportSpecification specification,
        HistoricalDataQualityReport quality,
        IReadOnlyList<HistoricalDatasetObservation> observations,
        bool globalFailure)
    {
        bool structuralValidity = !globalFailure && observations.Count > 0 && quality.ErrorCount == 0;
        bool calendarCoverageComplete = quality.MissingTradingSessions == 0 && quality.NonTradingDates == 0;
        bool adjustmentKnown = specification.PriceAdjustmentPolicy != PriceAdjustmentPolicy.Unknown;
        bool allAdjusted = observations.Count > 0 && observations.All(item => item.NormalizedAdjustedClose.HasValue);
        bool availabilityMetadataComplete = specification.AvailabilityPolicy == HistoricalAvailabilityPolicy.ExplicitPerObservation
            && observations.Count > 0
            && observations.All(item => item.DataAvailableAtUtc.HasValue);
        bool provenanceComplete = IsKnownValue(specification.SourceIdentifier)
            && specification.SourceRetrievedAtUtc.HasValue
            && IsKnownValue(specification.DeclaredMarket)
            && IsKnownValue(specification.DeclaredTimeZoneId)
            && IsKnownValue(specification.Instrument.Exchange)
            && IsKnownValue(specification.Instrument.Currency);
        bool revisionsComplete = observations.Count > 0
            && (quality.ProviderRevisionRows == observations.Count || IsKnownValue(specification.ProviderRevisionIdentifier));
        bool warningsRequireReview = quality.RejectedRows > 0 || quality.Diagnostics.Any(item =>
            item.Severity == MarketDataDiagnosticSeverity.Warning
            && item.Code is not "data.adjusted_close_missing" and not "data.availability_unknown");
        bool forecastingCompatible = structuralValidity && provenanceComplete && adjustmentKnown && allAdjusted && availabilityMetadataComplete;
        bool retrospectiveCompatible = structuralValidity && provenanceComplete && adjustmentKnown;
        List<string> reasons = [];
        if (quality.ErrorCount > 0 || observations.Count == 0)
        {
            reasons.Add("One or more blocking import errors exist, or no normalized observations remain.");
        }

        if (!provenanceComplete)
        {
            reasons.Add("Source identifier, retrieval time, declared market/time zone, exchange, or currency provenance is incomplete.");
        }

        if (!adjustmentKnown)
        {
            reasons.Add("Price-adjustment semantics are unknown; provider adjusted values are retained but are not exposed as normalized adjusted close.");
        }

        if (!allAdjusted)
        {
            reasons.Add("At least one accepted observation has no semantically usable adjusted-close value.");
        }

        if (!availabilityMetadataComplete)
        {
            reasons.Add("Availability metadata is incomplete for accepted observations; retrieval time is not substituted.");
        }

        if (!revisionsComplete)
        {
            reasons.Add("Per-observation provider revision coverage is incomplete.");
        }

        if (!calendarCoverageComplete)
        {
            reasons.Add("The imported date range contains missing sessions or non-trading observations.");
        }

        if (warningsRequireReview)
        {
            reasons.Add("Quality warnings or explicitly excluded rows require review before research use.");
        }

        HistoricalResearchReadinessStatus status;
        if (quality.ErrorCount > 0 || observations.Count == 0)
        {
            status = HistoricalResearchReadinessStatus.ImportRejected;
        }
        else if (!provenanceComplete || !adjustmentKnown)
        {
            status = HistoricalResearchReadinessStatus.InsufficientProvenance;
        }
        else if (forecastingCompatible && availabilityMetadataComplete && revisionsComplete && calendarCoverageComplete && !warningsRequireReview)
        {
            status = HistoricalResearchReadinessStatus.PointInTimeEvidenceUnverified;
        }
        else if (retrospectiveCompatible && !warningsRequireReview)
        {
            status = HistoricalResearchReadinessStatus.RetrospectiveResearchReady;
        }
        else
        {
            status = HistoricalResearchReadinessStatus.ImportedWithWarnings;
        }

        if (!revisionsComplete)
        {
            reasons.Add("Provider revision metadata is incomplete; a dataset-level revision identifier does not authenticate per-observation history.");
        }

        if (status == HistoricalResearchReadinessStatus.PointInTimeEvidenceUnverified)
        {
            reasons.Add("Availability and revision metadata are complete, but their historical authenticity and adjustment vintages are not independently verified.");
        }
        else if (status == HistoricalResearchReadinessStatus.RetrospectiveResearchReady)
        {
            reasons.Add("Structural, provenance, and adjustment criteria support retrospective analysis; stricter point-in-time readiness was not established.");
        }
        else if (status == HistoricalResearchReadinessStatus.ImportedWithWarnings)
        {
            reasons.Add("Imported observations remain, but quality findings prevent an unqualified readiness status.");
        }

        reasons.Add("The offline CSV importer does not independently authenticate provider publication times, adjustment vintages, or historical revisions.");

        return new HistoricalResearchReadinessAssessment(
            status,
            structuralValidity,
            calendarCoverageComplete,
            adjustmentKnown,
            allAdjusted,
            availabilityMetadataComplete,
            false,
            quality.ProviderRevisionRows,
            revisionsComplete,
            observations.Count,
            forecastingCompatible,
            retrospectiveCompatible,
            reasons);
    }

    private static DateOnly? ParseDate(
        string name,
        CsvTextParser.CsvRecord record,
        IReadOnlyDictionary<string, int> columns,
        HistoricalDatasetImportSpecification specification,
        List<MarketDataDiagnostic> diagnostics)
    {
        string value = GetValue(name, record, columns).Trim();
        if (value.Length == 0)
        {
            AddRowIssue(diagnostics, specification, "csv.required_value_missing", "Date is required.", null, record.StartLine);
            return null;
        }

        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsed))
        {
            return parsed;
        }

        AddRowIssue(diagnostics, specification, "csv.invalid_date", "Date must use the ISO yyyy-MM-dd format.", null, record.StartLine);
        return null;
    }

    private static decimal? ParseDecimal(
        string name,
        CsvTextParser.CsvRecord record,
        IReadOnlyDictionary<string, int> columns,
        HistoricalDatasetImportSpecification specification,
        List<MarketDataDiagnostic> diagnostics,
        bool required)
    {
        string value = GetValue(name, record, columns).Trim();
        if (value.Length == 0 && !required)
        {
            return null;
        }

        if (value.Length == 0)
        {
            AddRowIssue(diagnostics, specification, "csv.required_value_missing", $"Column '{name}' is required.", null, record.StartLine);
            return null;
        }

        if (decimal.TryParse(
            value,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out decimal parsed))
        {
            return parsed;
        }

        AddRowIssue(diagnostics, specification, "csv.invalid_value", $"Column '{name}' must contain an invariant-culture decimal.", null, record.StartLine);
        return null;
    }

    private static DateTimeOffset? ParseTimestamp(
        string name,
        CsvTextParser.CsvRecord record,
        IReadOnlyDictionary<string, int> columns,
        HistoricalDatasetImportSpecification specification,
        List<MarketDataDiagnostic> diagnostics,
        bool required)
    {
        string value = GetValue(name, record, columns).Trim();
        if (value.Length == 0 && !required)
        {
            return null;
        }

        if (value.Length == 0)
        {
            AddRowIssue(diagnostics, specification, "csv.required_value_missing", $"Column '{name}' is required.", null, record.StartLine);
            return null;
        }

        if (DateTimeOffset.TryParseExact(
            value,
            UtcTimestampFormats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out DateTimeOffset parsed)
            && parsed != default)
        {
            return parsed;
        }

        AddRowIssue(diagnostics, specification, "csv.invalid_timestamp", $"Column '{name}' must be an ISO UTC timestamp ending in Z.", null, record.StartLine);
        return null;
    }

    private static string GetValue(string name, CsvTextParser.CsvRecord record, IReadOnlyDictionary<string, int> columns) =>
        record.Fields[columns[name]];

    private static string? NullIfBlank(string value)
    {
        string normalized = value.Trim();
        return normalized.Length == 0 || !IsKnownValue(normalized) ? null : normalized;
    }

    private static bool IsKnownValue(string? value) => value is not null
        && !string.Equals(value, "unknown", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(value, "unspecified", StringComparison.OrdinalIgnoreCase);

    private static int CountInputRows(
        IReadOnlyList<CsvTextParser.CsvRecord> records,
        IReadOnlyCollection<MarketDataDiagnostic> diagnostics)
    {
        int parsedDataRows = Math.Max(0, records.Count - 1);
        int malformedRows = diagnostics
            .Where(item => item.Code == "csv.malformed_quotes" && item.RowNumber.HasValue)
            .Select(item => item.RowNumber!.Value)
            .Distinct()
            .Count();
        return parsedDataRows + malformedRows;
    }

    private static void AddRowIssue(
        List<MarketDataDiagnostic> diagnostics,
        HistoricalDatasetImportSpecification specification,
        string code,
        string message,
        DateOnly? sessionDate,
        int rowNumber)
    {
        MarketDataDiagnosticSeverity severity = specification.InvalidRowPolicy == HistoricalInvalidRowPolicy.RejectImport
            ? MarketDataDiagnosticSeverity.Error
            : MarketDataDiagnosticSeverity.Warning;
        diagnostics.Add(new MarketDataDiagnostic(code, severity, message, sessionDate, rowNumber));
    }

    private static MarketDataDiagnostic Error(string code, string message, int? rowNumber = null) =>
        new(code, MarketDataDiagnosticSeverity.Error, message, rowNumber: rowNumber);

    private sealed class ParsedRow(
        int sourceRowNumber,
        DateOnly? sessionDate,
        decimal? open,
        decimal? high,
        decimal? low,
        decimal? close,
        decimal? volume,
        decimal? providerAdjustedClose,
        DateTimeOffset? dataAvailableAtUtc,
        string? providerRevisionId,
        bool isValid)
    {
        public int SourceRowNumber { get; } = sourceRowNumber;

        public DateOnly? SessionDate { get; } = sessionDate;

        public decimal? Open { get; } = open;

        public decimal? High { get; } = high;

        public decimal? Low { get; } = low;

        public decimal? Close { get; } = close;

        public decimal? Volume { get; } = volume;

        public decimal? ProviderAdjustedClose { get; } = providerAdjustedClose;

        public DateTimeOffset? DataAvailableAtUtc { get; } = dataAvailableAtUtc;

        public string? ProviderRevisionId { get; } = providerRevisionId;

        public bool IsValid { get; set; } = isValid;
    }
}
