using System.Globalization;
using System.Text;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Validation;

namespace Aetherion.MarketData.Fixtures;

public sealed class CsvMarketDataFixtureLoader
{
    public const string SchemaVersion = "# Aetherion Market Data Fixture v1";

    private static readonly string[] RequiredColumns =
    [
        "SessionDate",
        "Open",
        "High",
        "Low",
        "Close",
        "AdjustedClose",
        "Volume",
        "DataAvailableAtUtc",
        "ProviderRevisionId"
    ];

    private const string DateFormat = "yyyy-MM-dd";
    private const string UtcTimestampFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";
    private const string UtcTimestampFractionFormat = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'";
    private const int MaximumFixtureSizeBytes = 16 * 1024 * 1024;
    private static readonly UTF8Encoding StrictUtf8Encoding = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private readonly MarketDataValidator validator;

    public CsvMarketDataFixtureLoader(MarketDataValidator? validator = null)
    {
        this.validator = validator ?? new MarketDataValidator();
    }

    public async Task<CsvFixtureLoadResult> LoadAsync(
        Stream csvStream,
        CsvFixtureLoadOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(csvStream);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.Instrument);
        ArgumentNullException.ThrowIfNull(options.SnapshotProvenance);
        ArgumentNullException.ThrowIfNull(options.Calendar);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.SnapshotId);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.DatasetVersion);
        if (options.SnapshotCreatedAtUtc == default || options.SnapshotCreatedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Snapshot creation timestamp must be non-default UTC.", nameof(options));
        }

        string content;
        try
        {
            using MemoryStream input = new();
            byte[] buffer = new byte[81920];
            while (true)
            {
                int bytesRead = await csvStream.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
                if (bytesRead == 0)
                {
                    break;
                }

                if (input.Length > MaximumFixtureSizeBytes - bytesRead)
                {
                    return Failure(
                        "csv.input_too_large",
                        $"Fixture exceeds the maximum supported size of {MaximumFixtureSizeBytes} bytes.");
                }

                input.Write(buffer, 0, bytesRead);
            }

            content = StrictUtf8Encoding.GetString(input.GetBuffer(), 0, checked((int)input.Length));
        }
        catch (DecoderFallbackException)
        {
            return Failure("csv.invalid_utf8", "Input is not valid UTF-8.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (content.Length > 0 && content[0] == '\uFEFF')
        {
            content = content[1..];
        }

        CsvParseResult parsed = ParseRecords(content, cancellationToken);
        List<MarketDataDiagnostic> diagnostics = [.. parsed.Diagnostics];
        if (parsed.Records.Count < 2)
        {
            diagnostics.Add(new MarketDataDiagnostic(
                "csv.empty_or_incomplete",
                MarketDataDiagnosticSeverity.Error,
                "Fixture must contain the version marker, a header, and at least one data row."));
            return new CsvFixtureLoadResult(null, [], diagnostics);
        }

        CsvRecord versionRecord = parsed.Records[0];
        if (versionRecord.Fields.Count != 1 || !string.Equals(versionRecord.Fields[0], SchemaVersion, StringComparison.Ordinal))
        {
            diagnostics.Add(new MarketDataDiagnostic(
                "csv.unsupported_schema_version",
                MarketDataDiagnosticSeverity.Error,
                $"Expected the exact schema marker '{SchemaVersion}'.",
                rowNumber: versionRecord.StartLine));
            return new CsvFixtureLoadResult(null, [], diagnostics);
        }

        CsvRecord headerRecord = parsed.Records[1];
        Dictionary<string, int>? columnIndexes = ValidateHeader(headerRecord, diagnostics);
        if (columnIndexes is null)
        {
            return new CsvFixtureLoadResult(null, [], diagnostics);
        }

        List<MarketBar> candidateBars = [];
        List<int> candidateRowNumbers = [];
        foreach (CsvRecord record in parsed.Records.Skip(2))
        {
            cancellationToken.ThrowIfCancellationRequested();
            ParseBar(record, columnIndexes, options, candidateBars, candidateRowNumbers, diagnostics);
        }

        if (!diagnostics.Any(diagnostic => diagnostic.Severity == MarketDataDiagnosticSeverity.Error)
            && candidateBars.Count == 0)
        {
            diagnostics.Add(new MarketDataDiagnostic(
                "csv.no_data_rows",
                MarketDataDiagnosticSeverity.Error,
                "Fixture contains no data rows.",
                rowNumber: headerRecord.StartLine + 1));
        }

        MarketDataValidationResult validation = validator.Validate(
            options.Instrument,
            candidateBars,
            options.SnapshotProvenance,
            options.Calendar,
            options.ValidationOptions,
            candidateRowNumbers);
        diagnostics.AddRange(validation.Diagnostics);

        bool hasErrors = diagnostics.Any(diagnostic => diagnostic.Severity == MarketDataDiagnosticSeverity.Error);
        MarketDataSnapshot? snapshot = null;
        if (!hasErrors && candidateBars.Count > 0)
        {
            snapshot = new MarketDataSnapshot(
                options.SnapshotId,
                options.Instrument,
                candidateBars,
                options.SnapshotProvenance,
                options.SnapshotCreatedAtUtc,
                options.DatasetVersion);
        }

        return new CsvFixtureLoadResult(snapshot, candidateBars, diagnostics);
    }

    private static CsvFixtureLoadResult Failure(string code, string message)
    {
        return new CsvFixtureLoadResult(
            null,
            [],
            [new MarketDataDiagnostic(code, MarketDataDiagnosticSeverity.Error, message)]);
    }

    private static Dictionary<string, int>? ValidateHeader(
        CsvRecord headerRecord,
        List<MarketDataDiagnostic> diagnostics)
    {
        Dictionary<string, int> indexes = new(StringComparer.Ordinal);
        for (int index = 0; index < headerRecord.Fields.Count; index++)
        {
            string name = headerRecord.Fields[index];
            if (!indexes.TryAdd(name, index))
            {
                diagnostics.Add(new MarketDataDiagnostic(
                    "csv.duplicate_column",
                    MarketDataDiagnosticSeverity.Error,
                    $"Column '{name}' is repeated.",
                    rowNumber: headerRecord.StartLine));
            }
            else if (!RequiredColumns.Contains(name, StringComparer.Ordinal))
            {
                diagnostics.Add(new MarketDataDiagnostic(
                    "csv.unknown_column",
                    MarketDataDiagnosticSeverity.Error,
                    $"Column '{name}' is not part of schema v1.",
                    rowNumber: headerRecord.StartLine));
            }
        }

        foreach (string requiredColumn in RequiredColumns)
        {
            if (!indexes.ContainsKey(requiredColumn))
            {
                diagnostics.Add(new MarketDataDiagnostic(
                    "csv.required_column_missing",
                    MarketDataDiagnosticSeverity.Error,
                    $"Required column '{requiredColumn}' is missing.",
                    rowNumber: headerRecord.StartLine));
            }
        }

        return diagnostics.Any(diagnostic => diagnostic.Severity == MarketDataDiagnosticSeverity.Error)
            ? null
            : indexes;
    }

    private static void ParseBar(
        CsvRecord record,
        IReadOnlyDictionary<string, int> columnIndexes,
        CsvFixtureLoadOptions options,
        List<MarketBar> candidateBars,
        List<int> candidateRowNumbers,
        List<MarketDataDiagnostic> diagnostics)
    {
        if (record.Fields.Count != columnIndexes.Count)
        {
            diagnostics.Add(new MarketDataDiagnostic(
                "csv.column_count_mismatch",
                MarketDataDiagnosticSeverity.Error,
                $"Expected {columnIndexes.Count} fields but found {record.Fields.Count}.",
                rowNumber: record.StartLine));
            return;
        }

        bool valid = true;
        DateOnly? sessionDate = ParseDate("SessionDate", record, columnIndexes, diagnostics, ref valid);
        decimal? open = ParseDecimal("Open", record, columnIndexes, diagnostics, ref valid, required: true);
        decimal? high = ParseDecimal("High", record, columnIndexes, diagnostics, ref valid, required: true);
        decimal? low = ParseDecimal("Low", record, columnIndexes, diagnostics, ref valid, required: true);
        decimal? close = ParseDecimal("Close", record, columnIndexes, diagnostics, ref valid, required: true);
        decimal? adjustedClose = ParseDecimal("AdjustedClose", record, columnIndexes, diagnostics, ref valid, required: false);
        decimal? volume = ParseDecimal("Volume", record, columnIndexes, diagnostics, ref valid, required: true);
        DateTimeOffset? availableAt = ParseTimestamp("DataAvailableAtUtc", record, columnIndexes, diagnostics, ref valid);
        string? revisionId = NullIfBlank(GetValue("ProviderRevisionId", record, columnIndexes));

        if (!valid)
        {
            return;
        }

        try
        {
            MarketDataProvenance snapshotProvenance = options.SnapshotProvenance;
            MarketDataProvenance barProvenance = new(
                snapshotProvenance.SourceId,
                snapshotProvenance.RetrievedAtUtc,
                snapshotProvenance.AdjustmentPolicy,
                availableAt,
                snapshotProvenance.DatasetId,
                revisionId ?? snapshotProvenance.ProviderRevisionId,
                snapshotProvenance.ProviderAdjustmentDescription);
            MarketBar bar = new(
                options.Instrument,
                sessionDate!.Value,
                open!.Value,
                high!.Value,
                low!.Value,
                close!.Value,
                adjustedClose,
                volume!.Value,
                snapshotProvenance.AdjustmentPolicy,
                barProvenance);
            candidateBars.Add(bar);
            candidateRowNumbers.Add(record.StartLine);
        }
        catch (ArgumentException)
        {
            diagnostics.Add(new MarketDataDiagnostic(
                "csv.invalid_market_bar",
                MarketDataDiagnosticSeverity.Error,
                "Row violates OHLCV or adjustment-policy constraints.",
                sessionDate,
                record.StartLine));
        }
    }

    private static DateOnly? ParseDate(
        string columnName,
        CsvRecord record,
        IReadOnlyDictionary<string, int> columnIndexes,
        List<MarketDataDiagnostic> diagnostics,
        ref bool valid)
    {
        string value = GetValue(columnName, record, columnIndexes).Trim();
        if (DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsed))
        {
            return parsed;
        }

        AddInvalidValueDiagnostic(columnName, "yyyy-MM-dd", record, diagnostics);
        valid = false;
        return null;
    }

    private static decimal? ParseDecimal(
        string columnName,
        CsvRecord record,
        IReadOnlyDictionary<string, int> columnIndexes,
        List<MarketDataDiagnostic> diagnostics,
        ref bool valid,
        bool required)
    {
        string value = GetValue(columnName, record, columnIndexes).Trim();
        if (value.Length == 0 && !required)
        {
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

        AddInvalidValueDiagnostic(columnName, "an invariant-culture decimal", record, diagnostics);
        valid = false;
        return null;
    }

    private static DateTimeOffset? ParseTimestamp(
        string columnName,
        CsvRecord record,
        IReadOnlyDictionary<string, int> columnIndexes,
        List<MarketDataDiagnostic> diagnostics,
        ref bool valid)
    {
        string value = GetValue(columnName, record, columnIndexes).Trim();
        if (value.Length == 0)
        {
            return null;
        }

        string[] formats = [UtcTimestampFormat, UtcTimestampFractionFormat];
        if (DateTimeOffset.TryParseExact(
            value,
            formats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out DateTimeOffset parsed))
        {
            return parsed;
        }

        AddInvalidValueDiagnostic(columnName, "a UTC timestamp ending in Z", record, diagnostics);
        valid = false;
        return null;
    }

    private static void AddInvalidValueDiagnostic(
        string columnName,
        string expectedFormat,
        CsvRecord record,
        List<MarketDataDiagnostic> diagnostics)
    {
        diagnostics.Add(new MarketDataDiagnostic(
            "csv.invalid_value",
            MarketDataDiagnosticSeverity.Error,
            $"Column '{columnName}' must contain {expectedFormat}.",
            rowNumber: record.StartLine));
    }

    private static string GetValue(
        string columnName,
        CsvRecord record,
        IReadOnlyDictionary<string, int> columnIndexes) => record.Fields[columnIndexes[columnName]];

    private static string? NullIfBlank(string value)
    {
        string normalized = value.Trim();
        return normalized.Length == 0 ? null : normalized;
    }

    private static CsvParseResult ParseRecords(string text, CancellationToken cancellationToken)
    {
        List<CsvRecord> records = [];
        List<MarketDataDiagnostic> diagnostics = [];
        int index = 0;
        int physicalLine = 1;

        while (index < text.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int recordStartLine = physicalLine;
            List<string> fields = [];
            StringBuilder field = new();
            CsvFieldState state = CsvFieldState.Start;
            bool invalidRecord = false;
            bool ended = false;

            while (index < text.Length && !ended)
            {
                char character = text[index];
                if (state == CsvFieldState.Quoted)
                {
                    if (character == '"')
                    {
                        if (index + 1 < text.Length && text[index + 1] == '"')
                        {
                            field.Append('"');
                            index += 2;
                        }
                        else
                        {
                            state = CsvFieldState.AfterQuote;
                            index++;
                        }
                    }
                    else if (IsNewline(character))
                    {
                        int newlineLength = NewlineLength(text, index);
                        field.Append('\n');
                        index += newlineLength;
                        physicalLine++;
                    }
                    else
                    {
                        field.Append(character);
                        index++;
                    }

                    continue;
                }

                if (IsNewline(character))
                {
                    fields.Add(field.ToString());
                    index += NewlineLength(text, index);
                    physicalLine++;
                    ended = true;
                    continue;
                }

                if (character == ',')
                {
                    fields.Add(field.ToString());
                    field.Clear();
                    state = CsvFieldState.Start;
                    index++;
                    continue;
                }

                if (state == CsvFieldState.Start && character == '"')
                {
                    state = CsvFieldState.Quoted;
                    index++;
                    continue;
                }

                if (state == CsvFieldState.AfterQuote)
                {
                    invalidRecord = true;
                    state = CsvFieldState.Unquoted;
                    index++;
                    continue;
                }

                if (character == '"')
                {
                    invalidRecord = true;
                }

                field.Append(character);
                state = CsvFieldState.Unquoted;
                index++;
            }

            if (!ended)
            {
                if (state == CsvFieldState.Quoted)
                {
                    diagnostics.Add(new MarketDataDiagnostic(
                        "csv.malformed_quotes",
                        MarketDataDiagnosticSeverity.Error,
                        "Quoted field was not terminated before end of file.",
                        rowNumber: recordStartLine));
                    break;
                }

                fields.Add(field.ToString());
            }

            if (invalidRecord)
            {
                diagnostics.Add(new MarketDataDiagnostic(
                    "csv.malformed_quotes",
                    MarketDataDiagnosticSeverity.Error,
                    "Quote found outside a properly quoted CSV field.",
                    rowNumber: recordStartLine));
            }
            else
            {
                records.Add(new CsvRecord(fields, recordStartLine));
            }
        }

        return new CsvParseResult(records, diagnostics);
    }

    private static bool IsNewline(char character) => character is '\r' or '\n';

    private static int NewlineLength(string text, int index) =>
        text[index] == '\r' && index + 1 < text.Length && text[index + 1] == '\n' ? 2 : 1;

    private enum CsvFieldState
    {
        Start,
        Unquoted,
        Quoted,
        AfterQuote
    }

    private sealed record CsvRecord(List<string> Fields, int StartLine);

    private sealed record CsvParseResult(List<CsvRecord> Records, List<MarketDataDiagnostic> Diagnostics);
}