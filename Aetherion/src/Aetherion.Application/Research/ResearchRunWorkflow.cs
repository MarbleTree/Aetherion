using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Aetherion.Application.Contracts;
using Aetherion.Application.Storage;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Fixtures;
using Aetherion.MarketData.Validation;
using Aetherion.Research;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;

namespace Aetherion.Application.Research;

public sealed class ResearchRunWorkflow
{
    public const string SupportedScaffoldModelIdentifier = "constant-price-scaffold";
    public const string SupportedScaffoldModelVersion = "a0";

    private readonly IResearchExperimentRunner runner;
    private readonly CsvMarketDataFixtureLoader fixtureLoader;

    public ResearchRunWorkflow(
        IResearchExperimentRunner? runner = null,
        CsvMarketDataFixtureLoader? fixtureLoader = null)
    {
        this.runner = runner ?? new ResearchExperimentRunner();
        this.fixtureLoader = fixtureLoader ?? new CsvMarketDataFixtureLoader();
    }

    public async Task<ResearchRunOutcome> RunAsync(string configurationPath, CancellationToken cancellationToken)
    {
        ResearchRunConfiguration configuration = await ResearchRunConfiguration.LoadAsync(configurationPath, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(configuration.ModelIdentifier, SupportedScaffoldModelIdentifier, StringComparison.Ordinal)
            || !string.Equals(configuration.ModelVersion, SupportedScaffoldModelVersion, StringComparison.Ordinal))
        {
            throw new ResearchConfigurationException(
                $"The A0.4 research scaffold supports only model '{SupportedScaffoldModelIdentifier}' version '{SupportedScaffoldModelVersion}'.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        Instrument instrument = new(
            configuration.InstrumentId,
            configuration.Symbol,
            configuration.Exchange,
            configuration.Currency,
            configuration.AssetType);
        MarketDataProvenance provenance = new(
            configuration.SourceId,
            now,
            configuration.AdjustmentPolicy,
            datasetId: configuration.DatasetId,
            providerAdjustmentDescription: configuration.ProviderAdjustmentDescription);
        UsEquityTradingCalendar calendar = new(configuration.Exchange);
        CsvFixtureLoadResult loadResult;
        try
        {
            await using FileStream csvStream = new(configuration.CsvPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            loadResult = await fixtureLoader.LoadAsync(
                csvStream,
                new CsvFixtureLoadOptions(
                    instrument,
                    provenance,
                    calendar,
                    "local-csv-fixture",
                    now,
                    configuration.DatasetVersion),
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new ResearchConfigurationException("The configured CSV fixture could not be opened or loaded.", exception);
        }

        if (!loadResult.Succeeded || loadResult.Snapshot is null)
        {
            throw new ResearchMarketDataException(loadResult.Validation.Diagnostics);
        }

        MarketDataSnapshot snapshot = loadResult.Snapshot;
        if (configuration.DataAvailableByUtc is { } cutoff)
        {
            ImmutableArray<MarketBar> availableBars = snapshot.GetBarsAvailableAt(cutoff);
            if (availableBars.Length != snapshot.Bars.Length)
            {
                string unavailable = string.Join(", ", snapshot.Bars
                    .Where(bar => !availableBars.Contains(bar))
                    .Select(bar => ResearchCanonicalFormat.FormatDate(bar.SessionDate)));
                throw new ResearchMarketDataException(
                [
                    new MarketDataDiagnostic(
                        "research.data_availability_unverified",
                        MarketDataDiagnosticSeverity.Error,
                        $"A configured availability cutoff cannot verify every row as available; affected sessions: {unavailable}.")
                ]);
            }
        }

        SnapshotContentFingerprint snapshotFingerprint = MarketDataSnapshotFingerprinter.Compute(snapshot);
        ExperimentSpecification specification = new(
            configuration.ExperimentName,
            instrument,
            snapshotFingerprint,
            configuration.Horizons,
            configuration.ModelIdentifier,
            configuration.ModelVersion,
            configuration.ModelConfiguration,
            configuration.EvaluationConfiguration,
            configuration.RandomSeed);
        ExperimentReproducibilityManifest manifest = ExperimentReproducibilityManifest.Create(
            specification,
            typeof(AetherionApplicationService).Assembly.GetName().Version?.ToString() ?? "unknown",
            "TensorSpace.SignalProcessing",
            "1.0.0",
            now,
            RuntimeInformation.FrameworkDescription);
        IExperimentExecutionStore executionStore = new JsonFileExperimentExecutionStore(configuration.StorageDirectory);
        IResearchResultArtifactStore resultStore = new JsonResearchResultArtifactStore(configuration.StorageDirectory);
        string[] warnings = loadResult.Validation.Diagnostics
            .Where(diagnostic => diagnostic.Severity == MarketDataDiagnosticSeverity.Warning)
            .Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}")
            .ToArray();
        ExperimentExecutionRecord record = ExperimentExecutionRecord.Create(manifest, warnings: warnings);
        await executionStore.SaveAsync(record, cancellationToken).ConfigureAwait(false);

        ExperimentExecutionRecord running = record.Start(GetTimestampAtOrAfter(record.Manifest.CreatedAtUtc));
        try
        {
            await executionStore.UpdateAsync(running, record.Revision, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await PersistCanceledAsync(executionStore, record.ExecutionId).ConfigureAwait(false);
            throw;
        }

        record = running;
        try
        {
            ResearchExperimentRequest request = new(
                configuration.ExperimentName,
                instrument,
                snapshot.Bars,
                configuration.Horizons);
            ResearchExperimentResult result = await runner.RunAsync(request, cancellationToken).ConfigureAwait(false);
            if (result.OriginDate != snapshot.Bars[^1].SessionDate)
            {
                throw new InvalidOperationException("Research scaffold returned an unexpected origin session.");
            }

            Dictionary<int, decimal> forecastValues = result.Forecasts.ToDictionary(
                forecast => forecast.Horizon.TradingDays,
                forecast => forecast.PredictedAdjustedClose);
            if (forecastValues.Count != configuration.Horizons.Length
                || configuration.Horizons.Any(horizon => !forecastValues.ContainsKey(horizon.TradingDays)))
            {
                throw new InvalidOperationException("Research scaffold returned forecasts that do not match the requested horizons.");
            }

            ResearchResultForecast[] forecasts = configuration.Horizons
                .Select(horizon => new ResearchResultForecast(
                    horizon.TradingDays,
                    result.OriginDate,
                    calendar.AddTradingSessions(result.OriginDate, horizon.TradingDays),
                    forecastValues[horizon.TradingDays]))
                .OrderBy(forecast => forecast.HorizonTradingSessions)
                .ToArray();
            ResearchResultArtifact artifact = new(
                record.ExecutionId,
                specification.Fingerprint,
                snapshotFingerprint,
                instrument.InstrumentId,
                specification.SchemaVersion,
                specification.ConfigurationSchemaVersion,
                specification.ModelIdentifier,
                specification.ModelVersion,
                specification.ModelConfiguration,
                specification.EvaluationConfiguration,
                specification.RandomSeed,
                result.OriginDate,
                forecasts);
            string artifactReference;
            try
            {
                artifactReference = await resultStore.SaveAsync(artifact, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw new ArtifactPersistenceFailureException(exception);
            }

            ExperimentExecutionRecord completed = record.Complete(
                GetTimestampAtOrAfter(record.StartedAtUtc!.Value),
                artifactReferences: [artifactReference]);
            await executionStore.UpdateAsync(completed, record.Revision, CancellationToken.None).ConfigureAwait(false);
            return new ResearchRunOutcome(completed, artifact);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await PersistCanceledAsync(executionStore, record.ExecutionId).ConfigureAwait(false);
            throw;
        }
        catch (Exception exception)
        {
            await PersistFailedAsync(executionStore, record.ExecutionId, exception).ConfigureAwait(false);
            if (exception is ArtifactPersistenceFailureException artifactFailure)
            {
                throw new ResearchExecutionStorageException(
                    record.ExecutionId,
                    artifactFailure.InnerException ?? artifactFailure);
            }

            throw new ResearchExecutionFailedException(record.ExecutionId, exception);
        }
    }

    private static async Task PersistCanceledAsync(IExperimentExecutionStore store, ExperimentExecutionId executionId)
    {
        try
        {
            ExperimentExecutionRecord current = await store.GetAsync(executionId, CancellationToken.None).ConfigureAwait(false);
            if (current.Status is ExperimentExecutionStatus.Created or ExperimentExecutionStatus.Running)
            {
                DateTimeOffset minimumTimestamp = current.StartedAtUtc ?? current.Manifest.CreatedAtUtc;
                ExperimentExecutionRecord canceled = current.Cancel(GetTimestampAtOrAfter(minimumTimestamp));
                await store.UpdateAsync(canceled, current.Revision, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception persistenceException)
        {
            throw new ResearchExecutionPersistenceException(
                executionId,
                "Cancellation occurred, but the Canceled execution status could not be persisted.",
                persistenceException);
        }
    }

    private static async Task PersistFailedAsync(
        IExperimentExecutionStore store,
        ExperimentExecutionId executionId,
        Exception executionException)
    {
        try
        {
            ExperimentExecutionRecord current = await store.GetAsync(executionId, CancellationToken.None).ConfigureAwait(false);
            if (current.Status != ExperimentExecutionStatus.Running)
            {
                throw new InvalidOperationException($"Cannot persist failure while execution is in {current.Status} status.");
            }

            string message = $"{executionException.GetType().Name}: {executionException.Message}";
            string safeMessage = new(message.Select(character => char.IsControl(character) ? ' ' : character).ToArray());
            ExperimentExecutionRecord failed = current.Fail(
                GetTimestampAtOrAfter(current.StartedAtUtc!.Value),
                new ExperimentFailureInformation("research.execution_failed", safeMessage));
            await store.UpdateAsync(failed, current.Revision, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception persistenceException)
        {
            throw new ResearchExecutionPersistenceException(
                executionId,
                "The research run failed and its Failed status could not be persisted.",
                new AggregateException(executionException, persistenceException));
        }
    }

    private static DateTimeOffset GetTimestampAtOrAfter(DateTimeOffset minimumTimestamp)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return now >= minimumTimestamp ? now : minimumTimestamp;
    }

    private sealed class ArtifactPersistenceFailureException(Exception innerException)
        : Exception("The research result artifact could not be persisted.", innerException)
    {
    }
}

public sealed record ResearchRunOutcome(
    ExperimentExecutionRecord ExecutionRecord,
    ResearchResultArtifact ResultArtifact);

public sealed class ResearchMarketDataException : Exception
{
    public ResearchMarketDataException(IEnumerable<MarketDataDiagnostic> diagnostics)
        : base("Market-data validation failed; no execution was created.")
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        Diagnostics = diagnostics.ToImmutableArray();
    }

    public ImmutableArray<MarketDataDiagnostic> Diagnostics { get; }
}

public sealed class ResearchExecutionFailedException : Exception
{
    public ResearchExecutionFailedException(ExperimentExecutionId executionId, Exception innerException)
        : base($"Research execution {executionId} failed. Its failure status was persisted when possible.", innerException)
    {
        ExecutionId = executionId;
    }

    public ExperimentExecutionId ExecutionId { get; }
}

public sealed class ResearchExecutionStorageException : Exception
{
    public ResearchExecutionStorageException(ExperimentExecutionId executionId, Exception innerException)
        : base($"Research execution {executionId} failed while persisting its result artifact.", innerException)
    {
        ExecutionId = executionId;
    }

    public ExperimentExecutionId ExecutionId { get; }
}

public sealed class ResearchExecutionPersistenceException : Exception
{
    public ResearchExecutionPersistenceException(ExperimentExecutionId executionId, string message, Exception innerException)
        : base(message, innerException)
    {
        ExecutionId = executionId;
    }

    public ExperimentExecutionId ExecutionId { get; }
}
