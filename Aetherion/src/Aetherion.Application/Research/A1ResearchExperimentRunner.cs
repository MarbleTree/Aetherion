using System.Globalization;
using System.Runtime.InteropServices;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Contracts;
using Aetherion.Research.Configuration;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;

namespace Aetherion.Application.Research;

public sealed class A1ResearchExperimentRunner
{
    public const string WalkForwardAlgorithmIdentifier = "aetherion.walkforward.point-in-time";
    public const string WalkForwardAlgorithmVersion = "1.2";
    public const string EvaluationAlgorithmIdentifier = "aetherion.forecast-evaluation";
    public const string EvaluationAlgorithmVersion = "1.4-r1";

    private readonly WalkForwardCoordinator walkForwardCoordinator;
    private readonly ForecastEvaluationCoordinator evaluationCoordinator;

    public A1ResearchExperimentRunner(
        WalkForwardCoordinator? walkForwardCoordinator = null,
        ForecastEvaluationCoordinator? evaluationCoordinator = null)
    {
        this.walkForwardCoordinator = walkForwardCoordinator ?? new WalkForwardCoordinator();
        this.evaluationCoordinator = evaluationCoordinator ?? new ForecastEvaluationCoordinator();
    }

    public async Task<A1ResearchRunOutcome> RunAsync(
        WalkForwardRequest walkForwardRequest,
        MarketDataSnapshot outcomeSnapshot,
        DateTimeOffset evaluationAsOfUtc,
        CanonicalJsonConfiguration calendarConfiguration,
        string sessionPolicyVersion,
        A1ResearchExecutionStore executionStore,
        string runtimeDescription,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(walkForwardRequest);
        ArgumentNullException.ThrowIfNull(outcomeSnapshot);
        ArgumentNullException.ThrowIfNull(calendarConfiguration);
        ArgumentNullException.ThrowIfNull(executionStore);
        ArgumentException.ThrowIfNullOrWhiteSpace(runtimeDescription);
        cancellationToken.ThrowIfCancellationRequested();

        SnapshotContentFingerprint marketFingerprint = MarketDataSnapshotFingerprinter.Compute(walkForwardRequest.Snapshot);
        SnapshotContentFingerprint outcomeFingerprint = MarketDataSnapshotFingerprinter.Compute(outcomeSnapshot);
        A1ResearchExperimentSpecification specification = CreateSpecification(
            walkForwardRequest,
            outcomeSnapshot,
            marketFingerprint,
            outcomeFingerprint,
            evaluationAsOfUtc,
            calendarConfiguration,
            sessionPolicyVersion);
        EnsureSpecificationMatchesInputs(specification, walkForwardRequest, outcomeSnapshot, marketFingerprint, outcomeFingerprint);

        DateTimeOffset createdAtUtc = DateTimeOffset.UtcNow;
        string[] modelIdentities = specification.Models.Select(model => FormatIdentity(model.Identity, model.Configuration, model.Seed)).ToArray();
        A1ResearchExecutionRecord record = A1ResearchExecutionRecord.Create(
            specification.Fingerprint,
            specification.InstrumentId,
            modelIdentities,
            specification.WalkForward.OriginStartSession,
            specification.WalkForward.OriginEndSession,
            evaluationAsOfUtc,
            createdAtUtc,
            warnings: outcomeFingerprint.Equals(marketFingerprint)
                ? null
                : ["Outcome snapshot content differs from forecast snapshot; supplied outcomes are used without reconstructing revisions."]);
        await executionStore.SaveAsync(record, cancellationToken).ConfigureAwait(false);
        try
        {
            A1ResearchExecutionRecord running = record.Start(GetTimestampAtOrAfter(record.CreatedAtUtc));
            await executionStore.UpdateAsync(running, record.Revision, cancellationToken).ConfigureAwait(false);
            record = running;

            WalkForwardResult forecasts = await walkForwardCoordinator.ExecuteAsync(walkForwardRequest, cancellationToken).ConfigureAwait(false);
            ForecastEvaluationResult evaluation = await evaluationCoordinator.EvaluateAsync(
                new ForecastEvaluationRequest(forecasts, outcomeSnapshot, evaluationAsOfUtc),
                cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            DateTimeOffset completedAtUtc = GetTimestampAtOrAfter(record.StartedAtUtc!.Value);
            string artifactReference = await executionStore.PublishArtifactsAsync(
                record,
                specification,
                forecasts,
                evaluation,
                completedAtUtc,
                runtimeDescription,
                typeof(A1ResearchExperimentRunner).Assembly.GetName().Version?.ToString() ?? "unknown",
                walkForwardRequest.Snapshot.Provenance.RequireRetrievedAtUtc(),
                outcomeSnapshot.Provenance.RequireRetrievedAtUtc(),
                cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            A1ResearchExecutionRecord completed = record.Complete(completedAtUtc, artifactReference);
            await executionStore.UpdateAsync(completed, record.Revision, CancellationToken.None).ConfigureAwait(false);
            return new A1ResearchRunOutcome(completed, specification, forecasts, evaluation);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await PersistCanceledAsync(executionStore, record, createdAtUtc).ConfigureAwait(false);
            throw;
        }
        catch (Exception exception) when (!IsFatal(exception))
        {
            await PersistFailedAsync(executionStore, record, exception).ConfigureAwait(false);
            throw new A1ResearchExecutionFailedException(record.ExecutionId, exception);
        }
    }

    private static A1ResearchExperimentSpecification CreateSpecification(
        WalkForwardRequest request,
        MarketDataSnapshot outcome,
        SnapshotContentFingerprint marketFingerprint,
        SnapshotContentFingerprint outcomeFingerprint,
        DateTimeOffset evaluationAsOfUtc,
        CanonicalJsonConfiguration calendarConfiguration,
        string sessionPolicyVersion)
    {
        string algorithmJson = "{"
            + $"\"{EvaluationAlgorithmIdentifier}\":\"{EvaluationAlgorithmVersion}\","
            + "\"aetherion.mae.precision\":\"compensated-binary64-v1\","
            + "\"aetherion.rmse.precision\":\"scaled-binary64-v1\","
            + "\"aetherion.us-equity-calendar\":\"1.0\","
            + $"\"{WalkForwardAlgorithmIdentifier}\":\"{WalkForwardAlgorithmVersion}\"}}";
        return new A1ResearchExperimentSpecification(
            request.Snapshot.Instrument,
            marketFingerprint,
            request.Snapshot.AdjustmentPolicy,
            request.Snapshot.Provenance.SourceId,
            request.Snapshot.Provenance.DatasetId,
            request.Snapshot.DatasetVersion,
            request.Snapshot.Provenance.ProviderAdjustmentDescription,
            request.CalendarIdentifier,
            request.CalendarVersion,
            calendarConfiguration,
            sessionPolicyVersion,
            request.Specification,
            request.Models.Select(model => new A1ResearchModelSpecification(
                model.Identity,
                model.Configuration,
                request.RandomSeed)),
            evaluationAsOfUtc,
            outcomeFingerprint,
            outcome.Provenance.SourceId,
            outcome.Provenance.DatasetId,
            outcome.DatasetVersion,
            outcome.Provenance.ProviderAdjustmentDescription,
            new CanonicalJsonConfiguration(algorithmJson));
    }

    private static void EnsureSpecificationMatchesInputs(
        A1ResearchExperimentSpecification specification,
        WalkForwardRequest request,
        MarketDataSnapshot outcome,
        SnapshotContentFingerprint marketFingerprint,
        SnapshotContentFingerprint outcomeFingerprint)
    {
        bool outcomeMetadataMatches =
            request.Snapshot.Instrument.Equals(outcome.Instrument)
            && string.Equals(request.Snapshot.SnapshotId, outcome.SnapshotId, StringComparison.Ordinal)
            && request.Snapshot.AdjustmentPolicy == outcome.AdjustmentPolicy
            && string.Equals(request.Snapshot.Provenance.SourceId, outcome.Provenance.SourceId, StringComparison.Ordinal)
            && string.Equals(request.Snapshot.Provenance.DatasetId, outcome.Provenance.DatasetId, StringComparison.Ordinal)
            && string.Equals(request.Snapshot.DatasetVersion, outcome.DatasetVersion, StringComparison.Ordinal)
            && string.Equals(
                request.Snapshot.Provenance.ProviderAdjustmentDescription,
                outcome.Provenance.ProviderAdjustmentDescription,
                StringComparison.Ordinal);
        if (specification.MarketDataFingerprint != marketFingerprint
            || specification.OutcomeSnapshotFingerprint != outcomeFingerprint
            || !string.Equals(specification.InstrumentId, request.Snapshot.Instrument.InstrumentId, StringComparison.Ordinal)
            || specification.AdjustmentPolicy != request.Snapshot.AdjustmentPolicy
            || !string.Equals(specification.SourceId, request.Snapshot.Provenance.SourceId, StringComparison.Ordinal)
            || !string.Equals(specification.DatasetVersion, request.Snapshot.DatasetVersion, StringComparison.Ordinal)
            || !string.Equals(specification.OutcomeSourceId, outcome.Provenance.SourceId, StringComparison.Ordinal)
            || !string.Equals(specification.OutcomeDatasetId, outcome.Provenance.DatasetId, StringComparison.Ordinal)
            || !string.Equals(specification.OutcomeDatasetVersion, outcome.DatasetVersion, StringComparison.Ordinal)
            || !string.Equals(specification.OutcomeAdjustmentMetadata, outcome.Provenance.ProviderAdjustmentDescription, StringComparison.Ordinal)
            || !outcomeMetadataMatches
            || !string.Equals(specification.CalendarIdentifier, request.CalendarIdentifier, StringComparison.Ordinal)
            || !string.Equals(specification.CalendarVersion, request.CalendarVersion, StringComparison.Ordinal)
            || !specification.WalkForward.Equals(request.Specification)
            || specification.Models.Length != request.Models.Length)
        {
            throw new InvalidOperationException("A1 specification does not exactly describe the forecast and evaluation inputs that would be executed.");
        }

        for (int index = 0; index < request.Models.Length; index++)
        {
            A1ResearchModelSpecification declared = specification.Models[index];
            WalkForwardModelDefinition executed = request.Models[index];
            if (!declared.Identity.Equals(executed.Identity)
                || !string.Equals(declared.Configuration.CanonicalJson, executed.Configuration.CanonicalJson, StringComparison.Ordinal)
                || declared.Seed != request.RandomSeed)
            {
                throw new InvalidOperationException("A1 specification model identity/configuration differs from the model being executed.");
            }
        }
    }

    private static string FormatIdentity(
        Aetherion.Research.Contracts.ForecastModelIdentity identity,
        CanonicalJsonConfiguration configuration,
        long? seed) =>
        $"{identity.ModelIdentifier}/{identity.ModelVersion}|{identity.ImplementationMetadata?.CanonicalJson ?? "null"}|{configuration.CanonicalJson}|{seed?.ToString(CultureInfo.InvariantCulture) ?? "null"}";

    private static async Task PersistCanceledAsync(
        A1ResearchExecutionStore store,
        A1ResearchExecutionRecord record,
        DateTimeOffset createdAtUtc)
    {
        try
        {
            A1ResearchExecutionRecord current = await store.GetAsync(record.ExecutionId, CancellationToken.None).ConfigureAwait(false);
            if (current.Status is A1ResearchExecutionStatus.Created or A1ResearchExecutionStatus.Running)
            {
                DateTimeOffset lowerBound = current.StartedAtUtc ?? createdAtUtc;
                A1ResearchExecutionRecord canceled = current.Cancel(GetTimestampAtOrAfter(lowerBound));
                await store.UpdateAsync(canceled, current.Revision, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (!IsFatal(exception))
        {
            throw new A1ResearchPersistenceException(record.ExecutionId, "Cancellation occurred but its status could not be persisted.", exception);
        }
    }

    private static async Task PersistFailedAsync(
        A1ResearchExecutionStore store,
        A1ResearchExecutionRecord record,
        Exception failure)
    {
        try
        {
            A1ResearchExecutionRecord current = await store.GetAsync(record.ExecutionId, CancellationToken.None).ConfigureAwait(false);
            if (current.Status == A1ResearchExecutionStatus.Running)
            {
                string reason = $"{failure.GetType().Name}: {failure.Message}";
                A1ResearchExecutionRecord failed = current.Fail(GetTimestampAtOrAfter(current.StartedAtUtc!.Value), reason);
                await store.UpdateAsync(failed, current.Revision, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception persistenceException) when (!IsFatal(persistenceException))
        {
            throw new A1ResearchPersistenceException(record.ExecutionId, "The A1 execution failed but its Failed status could not be persisted.", persistenceException);
        }
    }

    private static DateTimeOffset GetTimestampAtOrAfter(DateTimeOffset minimum) => DateTimeOffset.UtcNow >= minimum ? DateTimeOffset.UtcNow : minimum;

    private static bool IsFatal(Exception exception) => exception is OutOfMemoryException or StackOverflowException or AccessViolationException;
}

public sealed record A1ResearchRunOutcome(
    A1ResearchExecutionRecord Execution,
    A1ResearchExperimentSpecification Specification,
    WalkForwardResult Forecasts,
    ForecastEvaluationResult Evaluation);

public sealed class A1ResearchExecutionFailedException(string executionId, Exception innerException)
    : Exception($"A1 execution {executionId} failed; its failure status was persisted when possible.", innerException)
{
    public string ExecutionId { get; } = executionId;
}

public sealed class A1ResearchPersistenceException(string executionId, string message, Exception innerException)
    : Exception(message, innerException)
{
    public string ExecutionId { get; } = executionId;
}
