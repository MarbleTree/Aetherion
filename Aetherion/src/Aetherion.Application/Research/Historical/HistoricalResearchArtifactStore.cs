using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Aetherion.Application.HistoricalData;
using Aetherion.MarketData.Calendars;
using Aetherion.Research.Contracts;

namespace Aetherion.Application.Research.Historical;

public sealed record HistoricalResearchArtifactChecksum(string Name, string Sha256);

public sealed record HistoricalResearchArtifactManifest(
    string SchemaId,
    int SchemaVersion,
    string RunId,
    string ResearchFingerprint,
    string HistoricalImportId,
    DateTimeOffset ExecutedAtUtc,
    ImmutableArray<HistoricalResearchArtifactChecksum> Checksums);

public sealed record HistoricalResearchRunSummary(
    string RunId,
    string ResearchFingerprint,
    string HistoricalImportId,
    string InstrumentIdentifier,
    string Symbol,
    HistoricalResearchMode ResearchMode,
    DateOnly EvaluationStartSession,
    DateOnly EvaluationEndSession,
    DateTimeOffset ExecutedAtUtc);

public sealed record HistoricalResearchStoredRun(
    HistoricalResearchArtifactManifest Manifest,
    HistoricalResearchExperimentSpecification Specification,
    ImmutableArray<HistoricalResearchForecastLedgerRow> ForecastLedger,
    ImmutableArray<HistoricalResearchEvaluationLedgerRow> EvaluationLedger,
    HistoricalResearchReport Report);

public sealed class HistoricalResearchArtifactStore
{
    public const string ManifestSchemaId = "aetherion.a1.historical-research-manifest.v1";
    public const string ForecastLedgerSchemaId = "aetherion.a1.historical-research-forecast-ledger.v1";
    public const string EvaluationLedgerSchemaId = "aetherion.a1.historical-research-evaluation-ledger.v1";
    private const int ArtifactSchemaVersion = 1;
    private const long MaximumArtifactBytes = 64L * 1024 * 1024;
    private static readonly string[] ArtifactNames = ["specification.json", "forecast-ledger.json", "evaluation-ledger.json", "report.json"];
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new(OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal);
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private readonly string storeDirectory;
    private readonly HistoricalDatasetArtifactStore historicalDatasetArtifactStore;
    private readonly string runsDirectory;
    private readonly SemaphoreSlim gate;

    public HistoricalResearchArtifactStore(string storeDirectory, string historicalDataStoreDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storeDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(historicalDataStoreDirectory);
        if (!Path.IsPathFullyQualified(storeDirectory))
        {
            throw new ArgumentException("Historical research store path must be absolute.", nameof(storeDirectory));
        }

        historicalDatasetArtifactStore = new HistoricalDatasetArtifactStore(historicalDataStoreDirectory);
        this.storeDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(storeDirectory));
        runsDirectory = Path.Combine(this.storeDirectory, "historical-research", "runs");
        gate = Gates.GetOrAdd(runsDirectory, static _ => new SemaphoreSlim(1, 1));
    }

    public async Task<string> SaveAsync(HistoricalResearchExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        cancellationToken.ThrowIfCancellationRequested();
        DateTimeOffset executedAtUtc = DateTimeOffset.UtcNow;
        string runId = $"run-{Guid.NewGuid():N}";
        Dictionary<string, byte[]> files = new(StringComparer.Ordinal)
        {
            ["specification.json"] = Serialize(execution.Specification.ToArtifact()),
            ["forecast-ledger.json"] = Serialize(new LedgerArtifact<HistoricalResearchForecastLedgerRow>(ForecastLedgerSchemaId, ArtifactSchemaVersion, execution.ForecastLedger)),
            ["evaluation-ledger.json"] = Serialize(new LedgerArtifact<HistoricalResearchEvaluationLedgerRow>(EvaluationLedgerSchemaId, ArtifactSchemaVersion, execution.EvaluationLedger)),
            ["report.json"] = Serialize(execution.Report)
        };
        ImmutableArray<HistoricalResearchArtifactChecksum> checksums = files
            .OrderBy(item => item.Key, StringComparer.Ordinal)
            .Select(item => new HistoricalResearchArtifactChecksum(item.Key, Hash(item.Value)))
            .ToImmutableArray();
        HistoricalResearchArtifactManifest manifest = new(
            ManifestSchemaId,
            ArtifactSchemaVersion,
            runId,
            execution.Specification.ResearchFingerprint,
            execution.Specification.Data.HistoricalImportId,
            executedAtUtc,
            checksums);
        byte[] manifestContent = Serialize(manifest);

        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        string? stagingDirectory = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            Directory.CreateDirectory(runsDirectory);
            string destination = GetRunDirectory(runId);
            stagingDirectory = Path.Combine(runsDirectory, $".{runId}.{Guid.NewGuid():N}.tmp");
            Directory.CreateDirectory(stagingDirectory);
            foreach ((string name, byte[] bytes) in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await WriteNewFileAsync(Path.Combine(stagingDirectory, name), bytes, cancellationToken).ConfigureAwait(false);
            }

            await WriteNewFileAsync(Path.Combine(stagingDirectory, "manifest.json"), manifestContent, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            Directory.Move(stagingDirectory, destination);
            stagingDirectory = null;
            return runId;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new HistoricalResearchArtifactStoreException("Historical research artifact package could not be published.", exception);
        }
        finally
        {
            if (stagingDirectory is not null && Directory.Exists(stagingDirectory))
            {
                Directory.Delete(stagingDirectory, recursive: true);
            }

            gate.Release();
        }
    }

    public async Task<HistoricalResearchStoredRun> GetAsync(string runId, CancellationToken cancellationToken)
    {
        ValidateRunId(runId);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            string directory = GetRunDirectory(runId);
            byte[] manifestBytes = await ReadBoundedAsync(Path.Combine(directory, "manifest.json"), cancellationToken).ConfigureAwait(false);
            ValidateNoDuplicateProperties(manifestBytes, "manifest");
            HistoricalResearchArtifactManifest manifest = Deserialize<HistoricalResearchArtifactManifest>(manifestBytes, "manifest");
            if (manifest.SchemaId != ManifestSchemaId || manifest.SchemaVersion != ArtifactSchemaVersion)
            {
                throw new HistoricalResearchArtifactSchemaException(manifest.SchemaId, manifest.SchemaVersion);
            }

            if (manifest.RunId != runId || manifest.ExecutedAtUtc == default || manifest.ExecutedAtUtc.Offset != TimeSpan.Zero)
            {
                throw new CorruptHistoricalResearchArtifactException("Historical research manifest identity or execution timestamp is invalid.");
            }

            Dictionary<string, string> expectedChecksums = ValidateChecksums(manifest.Checksums);
            Dictionary<string, byte[]> files = new(StringComparer.Ordinal);
            foreach (string name in ArtifactNames)
            {
                cancellationToken.ThrowIfCancellationRequested();
                byte[] content = await ReadBoundedAsync(Path.Combine(directory, name), cancellationToken).ConfigureAwait(false);
                if (!expectedChecksums.TryGetValue(name, out string? expected)
                    || !string.Equals(Hash(content), expected, StringComparison.Ordinal))
                {
                    throw new CorruptHistoricalResearchArtifactException($"Stored historical research artifact '{name}' failed its checksum.");
                }

                ValidateNoDuplicateProperties(content, name);
                files.Add(name, content);
            }

            if (expectedChecksums.Count != ArtifactNames.Length)
            {
                throw new CorruptHistoricalResearchArtifactException("Historical research manifest contains an unexpected artifact inventory.");
            }

            HistoricalResearchSpecificationArtifact specificationArtifact = Deserialize<HistoricalResearchSpecificationArtifact>(files["specification.json"], "specification");
            HistoricalResearchExperimentSpecification specification = HistoricalResearchExperimentSpecification.FromArtifact(specificationArtifact);
            if (!string.Equals(manifest.ResearchFingerprint, specification.ResearchFingerprint, StringComparison.Ordinal)
                || !string.Equals(manifest.HistoricalImportId, specification.Data.HistoricalImportId, StringComparison.Ordinal))
            {
                throw new CorruptHistoricalResearchArtifactException("Manifest import or research identity does not match the stored specification.");
            }

            HistoricalDatasetStoredImport importedDataset;
            try
            {
                importedDataset = await historicalDatasetArtifactStore
                    .GetAsync(specification.Data.HistoricalImportId, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (HistoricalDatasetArtifactStoreException exception)
            {
                throw new HistoricalResearchArtifactStoreException(
                    $"Historical research run '{runId}' references historical import '{specification.Data.HistoricalImportId}', which could not be located or verified.",
                    exception);
            }

            LedgerArtifact<HistoricalResearchForecastLedgerRow> forecastArtifact = Deserialize<LedgerArtifact<HistoricalResearchForecastLedgerRow>>(files["forecast-ledger.json"], "forecast ledger");
            LedgerArtifact<HistoricalResearchEvaluationLedgerRow> evaluationArtifact = Deserialize<LedgerArtifact<HistoricalResearchEvaluationLedgerRow>>(files["evaluation-ledger.json"], "evaluation ledger");
            ValidateLedgerHeader(forecastArtifact.SchemaId, forecastArtifact.SchemaVersion, ForecastLedgerSchemaId, "forecast ledger");
            ValidateLedgerHeader(evaluationArtifact.SchemaId, evaluationArtifact.SchemaVersion, EvaluationLedgerSchemaId, "evaluation ledger");
            HistoricalResearchReport report = Deserialize<HistoricalResearchReport>(files["report.json"], "report");
            if (report.SchemaId != HistoricalResearchExperimentSpecification.SchemaIdentifier + "-report" || report.SchemaVersion != 1)
            {
                throw new HistoricalResearchArtifactSchemaException(report.SchemaId, report.SchemaVersion);
            }

            ImmutableArray<HistoricalResearchForecastLedgerRow> forecasts = forecastArtifact.Rows;
            ImmutableArray<HistoricalResearchEvaluationLedgerRow> evaluations = evaluationArtifact.Rows;
            ValidateLedgerIdentity(specification, forecasts, evaluations, cancellationToken);
            ForecastEvaluationCalculationResult calculation = HistoricalResearchReportBuilder.CalculateEvaluation(specification, evaluations, cancellationToken);
            HistoricalResearchReportBuilder.ValidateStoredConsistency(
                report,
                specification,
                importedDataset,
                forecasts,
                evaluations,
                calculation,
                cancellationToken);
            return new HistoricalResearchStoredRun(manifest, specification, forecasts, evaluations, report);
        }
        catch (Exception exception) when (exception is HistoricalResearchArtifactSchemaException or CorruptHistoricalResearchArtifactException)
        {
            throw;
        }
        catch (FileNotFoundException exception)
        {
            throw new HistoricalResearchArtifactStoreException($"Historical research run '{runId}' is missing an artifact.", exception);
        }
        catch (DirectoryNotFoundException exception)
        {
            throw new HistoricalResearchArtifactStoreException($"Historical research run '{runId}' was not found.", exception);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException or NotSupportedException or OverflowException)
        {
            throw new HistoricalResearchArtifactStoreException($"Historical research run '{runId}' could not be read or verified.", exception);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<ImmutableArray<HistoricalResearchRunSummary>> ListAsync(CancellationToken cancellationToken)
    {
        string[] directories;
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!Directory.Exists(runsDirectory))
            {
                return [];
            }

            directories = Directory.EnumerateDirectories(runsDirectory, "run-*", SearchOption.TopDirectoryOnly)
                .Select(Path.GetFileName)
                .Where(name => name is not null && IsRunId(name))
                .Select(name => name!)
                .Order(StringComparer.Ordinal)
                .ToArray();
        }
        finally
        {
            gate.Release();
        }

        ImmutableArray<HistoricalResearchRunSummary>.Builder summaries = ImmutableArray.CreateBuilder<HistoricalResearchRunSummary>(directories.Length);
        foreach (string id in directories)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HistoricalResearchStoredRun run = await GetAsync(id, cancellationToken).ConfigureAwait(false);
            HistoricalResearchExperimentSpecificationData data = run.Specification.Data;
            summaries.Add(new HistoricalResearchRunSummary(
                id,
                run.Specification.ResearchFingerprint,
                data.HistoricalImportId,
                data.InstrumentIdentifier,
                data.Symbol,
                data.ResearchMode,
                data.EvaluationStartSession,
                data.EvaluationEndSession,
                run.Manifest.ExecutedAtUtc));
        }

        return summaries.ToImmutable();
    }

    public static byte[] Export(HistoricalResearchStoredRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return Serialize(new HistoricalResearchExport(
            "aetherion.a1.historical-research-export.v1",
            1,
            run.Manifest.RunId,
            run.Specification.ResearchFingerprint,
            run.Specification.ToArtifact(),
            run.ForecastLedger,
            run.EvaluationLedger,
            run.Report));
    }

    private string GetRunDirectory(string runId) => Path.Combine(runsDirectory, runId);

    private static byte[] Serialize<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, JsonOptions);

    private static T Deserialize<T>(byte[] content, string label)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(content, JsonOptions)
                ?? throw new CorruptHistoricalResearchArtifactException($"Stored {label} is empty.");
        }
        catch (JsonException exception)
        {
            throw new CorruptHistoricalResearchArtifactException($"Stored {label} is malformed or has an unsupported structure: {exception.Message}");
        }
    }

    private static void ValidateLedgerHeader(string actualId, int actualVersion, string expectedId, string name)
    {
        if (!string.Equals(actualId, expectedId, StringComparison.Ordinal) || actualVersion != ArtifactSchemaVersion)
        {
            throw new HistoricalResearchArtifactSchemaException(actualId, actualVersion);
        }
    }

    private static void ValidateLedgerIdentity(
        HistoricalResearchExperimentSpecification specification,
        ImmutableArray<HistoricalResearchForecastLedgerRow> forecasts,
        ImmutableArray<HistoricalResearchEvaluationLedgerRow> evaluations,
        CancellationToken cancellationToken)
    {
        if (forecasts.IsDefaultOrEmpty || evaluations.Length != forecasts.Length)
        {
            throw new CorruptHistoricalResearchArtifactException("Stored forecast and evaluation ledgers are empty or have inconsistent row counts.");
        }

        Dictionary<string, HistoricalResearchModelSpecification> models = specification.Data.Models
            .ToDictionary(item => item.ModelIdentifier, StringComparer.Ordinal);
        HashSet<int> horizons = specification.Data.Horizons.ToHashSet();
        UsEquityTradingCalendar calendar;
        if (!string.Equals(specification.Data.CalendarIdentifier, "us-equity", StringComparison.Ordinal)
            || !string.Equals(specification.Data.CalendarVersion, "1.0", StringComparison.Ordinal))
        {
            throw new CorruptHistoricalResearchArtifactException("Stored historical research specification uses an unsupported calendar.");
        }

        calendar = new UsEquityTradingCalendar(specification.Data.Exchange, specification.Data.ExceptionalCalendarClosures);
        if (!calendar.IsTradingSession(specification.Data.OriginStartSession)
            || !calendar.IsTradingSession(specification.Data.OriginEndSession)
            || !calendar.IsTradingSession(specification.Data.EvaluationStartSession)
            || !calendar.IsTradingSession(specification.Data.EvaluationEndSession))
        {
            throw new CorruptHistoricalResearchArtifactException("Stored historical research ranges contain unsupported calendar sessions.");
        }

        HashSet<(string Model, DateOnly Origin, int Horizon)> forecastKeys = [];
        Dictionary<(string Model, DateOnly Origin, int Horizon), DateOnly> expectedRows = [];
        DateOnly plannedOrigin = specification.Data.OriginStartSession;
        while (plannedOrigin <= specification.Data.OriginEndSession)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (int horizon in specification.Data.Horizons)
            {
                DateOnly target = plannedOrigin;
                for (int step = 0; step < horizon; step++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    target = calendar.NextTradingSession(target);
                }

                foreach (string model in models.Keys)
                {
                    expectedRows.Add((model, plannedOrigin, horizon), target);
                }
            }

            DateOnly nextOrigin = plannedOrigin;
            for (int step = 0; step < specification.Data.OriginStrideTradingSessions; step++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                nextOrigin = calendar.NextTradingSession(nextOrigin);
            }

            if (nextOrigin > specification.Data.OriginEndSession)
            {
                break;
            }

            plannedOrigin = nextOrigin;
        }

        foreach (HistoricalResearchForecastLedgerRow row in forecasts)
        {
            if (!models.TryGetValue(row.ModelIdentifier, out HistoricalResearchModelSpecification? model)
                || model.ModelVersion != row.ModelVersion
                || model.CanonicalConfiguration != row.ModelConfiguration
                || model.ImplementationMetadata != row.ModelImplementationMetadata
                || !horizons.Contains(row.HorizonTradingSessions)
                || row.OriginSession < specification.Data.OriginStartSession
                || row.OriginSession > specification.Data.OriginEndSession
                || row.TargetSession <= row.OriginSession
                || !forecastKeys.Add((row.ModelIdentifier, row.OriginSession, row.HorizonTradingSessions)))
            {
                throw new CorruptHistoricalResearchArtifactException("Stored forecast ledger has an invalid model, horizon, session, or duplicate row.");
            }

            if (!expectedRows.TryGetValue((row.ModelIdentifier, row.OriginSession, row.HorizonTradingSessions), out DateOnly expectedTarget)
                || row.TargetSession != expectedTarget)
            {
                throw new CorruptHistoricalResearchArtifactException("Stored forecast ledger target does not match the declared calendar and horizon.");
            }
        }

        HashSet<(string Model, DateOnly Origin, int Horizon)> evaluationKeys = [];
        foreach (HistoricalResearchEvaluationLedgerRow row in evaluations)
        {
            if (!models.TryGetValue(row.ModelIdentifier, out HistoricalResearchModelSpecification? model)
                || model.ModelVersion != row.ModelVersion
                || model.CanonicalConfiguration != row.ModelConfiguration
                || model.ImplementationMetadata != row.ModelImplementationMetadata
                || row.InstrumentIdentifier != specification.Data.InstrumentIdentifier
                || !horizons.Contains(row.HorizonTradingSessions)
                || row.OriginSession < specification.Data.OriginStartSession
                || row.OriginSession > specification.Data.OriginEndSession
                || row.TargetSession <= row.OriginSession
                || !evaluationKeys.Add((row.ModelIdentifier, row.OriginSession, row.HorizonTradingSessions)))
            {
                throw new CorruptHistoricalResearchArtifactException("Stored evaluation ledger has an invalid model, horizon, session, or duplicate row.");
            }

            if (!expectedRows.TryGetValue((row.ModelIdentifier, row.OriginSession, row.HorizonTradingSessions), out DateOnly expectedTarget)
                || row.TargetSession != expectedTarget
                || specification.Data.ResearchMode == HistoricalResearchMode.Retrospective
                    && (row.OriginInformationCutoffUtc.HasValue
                        || row.OutcomeAvailableAtUtc.HasValue
                        || row.OutcomeStatus is not ForecastOutcomeStatus.RetrospectiveValue and not ForecastOutcomeStatus.Missing and not ForecastOutcomeStatus.AvailabilityUnknown))
            {
                throw new CorruptHistoricalResearchArtifactException("Stored evaluation ledger target or evidence mode does not match the declared experiment.");
            }
        }

        if (!forecastKeys.SetEquals(evaluationKeys) || !forecastKeys.SetEquals(expectedRows.Keys))
        {
            throw new CorruptHistoricalResearchArtifactException("Stored ledgers do not preserve every planned model/origin/horizon identity.");
        }
    }

    private static Dictionary<string, string> ValidateChecksums(ImmutableArray<HistoricalResearchArtifactChecksum> checksums)
    {
        if (checksums.IsDefaultOrEmpty)
        {
            throw new CorruptHistoricalResearchArtifactException("Historical research manifest has no artifact checksums.");
        }

        Dictionary<string, string> expected = new(StringComparer.Ordinal);
        foreach (HistoricalResearchArtifactChecksum checksum in checksums)
        {
            if (checksum is null
                || string.IsNullOrEmpty(checksum.Name)
                || !ArtifactNames.Contains(checksum.Name, StringComparer.Ordinal)
                || string.IsNullOrEmpty(checksum.Sha256)
                || checksum.Sha256.Length != 64
                || checksum.Sha256.Any(character => !Uri.IsHexDigit(character))
                || !expected.TryAdd(checksum.Name, checksum.Sha256))
            {
                throw new CorruptHistoricalResearchArtifactException("Historical research manifest contains an invalid artifact checksum.");
            }
        }

        return expected;
    }

    private static async Task<byte[]> ReadBoundedAsync(string path, CancellationToken cancellationToken)
    {
        FileInfo info = new(path);
        if (!info.Exists)
        {
            throw new FileNotFoundException("Historical research artifact does not exist.", path);
        }

        if (info.Length < 0 || info.Length > MaximumArtifactBytes)
        {
            throw new CorruptHistoricalResearchArtifactException($"Historical research artifact exceeds the {MaximumArtifactBytes}-byte limit.");
        }

        return await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
    }

    private static async Task WriteNewFileAsync(string path, byte[] content, CancellationToken cancellationToken)
    {
        await using FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.WriteThrough);
        await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        stream.Flush(flushToDisk: true);
    }

    private static string Hash(ReadOnlySpan<byte> content) => Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();

    private static void ValidateNoDuplicateProperties(ReadOnlyMemory<byte> content, string name)
    {
        using JsonDocument document = JsonDocument.Parse(content);
        Visit(document.RootElement, name);

        static void Visit(JsonElement element, string path)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                HashSet<string> properties = new(StringComparer.Ordinal);
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    if (!properties.Add(property.Name))
                    {
                        throw new CorruptHistoricalResearchArtifactException($"Stored artifact '{path}' contains duplicate property '{property.Name}'.");
                    }

                    Visit(property.Value, path);
                }
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in element.EnumerateArray())
                {
                    Visit(item, path);
                }
            }
        }
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        JsonSerializerOptions options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            WriteIndented = true
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }

    private static void ValidateRunId(string runId)
    {
        if (!IsRunId(runId))
        {
            throw new ArgumentException("Historical research run ID must use the run-<32 lowercase hexadecimal characters> format.", nameof(runId));
        }
    }

    private static bool IsRunId(string? runId) =>
        runId is { Length: 36 }
        && runId.StartsWith("run-", StringComparison.Ordinal)
        && runId.AsSpan(4).ToString().All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');

    private sealed record LedgerArtifact<T>(string SchemaId, int SchemaVersion, ImmutableArray<T> Rows);

    private sealed record HistoricalResearchExport(
        string SchemaId,
        int SchemaVersion,
        string RunId,
        string ResearchFingerprint,
        HistoricalResearchSpecificationArtifact Specification,
        ImmutableArray<HistoricalResearchForecastLedgerRow> ForecastLedger,
        ImmutableArray<HistoricalResearchEvaluationLedgerRow> EvaluationLedger,
        HistoricalResearchReport Report);
}

public sealed class HistoricalResearchArtifactStoreException(string message, Exception? innerException = null)
    : Exception(message, innerException);
