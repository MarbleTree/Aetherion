using System.Collections.Immutable;
using Aetherion.Domain.MarketData;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;
using EvaluationSpecification = Aetherion.Research.Contracts.ForecastEvaluationSpecification;

namespace Aetherion.Application.Research;

public sealed record ForecastEvaluationRequest
{
    public ForecastEvaluationRequest(
        WalkForwardResult walkForwardResult,
        MarketDataSnapshot outcomeSnapshot,
        DateTimeOffset evaluationAsOfUtc)
    {
        ArgumentNullException.ThrowIfNull(walkForwardResult);
        ArgumentNullException.ThrowIfNull(outcomeSnapshot);
        if (evaluationAsOfUtc == default || evaluationAsOfUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Evaluation-as-of timestamp must be non-default UTC.", nameof(evaluationAsOfUtc));
        }

        if (!walkForwardResult.Instrument.Equals(outcomeSnapshot.Instrument))
        {
            throw new ArgumentException("Outcome snapshot instrument must match the completed walk-forward result.", nameof(outcomeSnapshot));
        }

        if (!string.Equals(walkForwardResult.SnapshotId, outcomeSnapshot.SnapshotId, StringComparison.Ordinal))
        {
            throw new ArgumentException("Outcome snapshot identifier must match the snapshot used for forecasting.", nameof(outcomeSnapshot));
        }

        if (walkForwardResult.AdjustmentPolicy != outcomeSnapshot.AdjustmentPolicy)
        {
            throw new ArgumentException("Outcome snapshot adjustment policy must match the forecasting snapshot.", nameof(outcomeSnapshot));
        }

        if (!string.Equals(walkForwardResult.SnapshotSourceId, outcomeSnapshot.Provenance.SourceId, StringComparison.Ordinal)
            || !string.Equals(walkForwardResult.SnapshotDatasetId, outcomeSnapshot.Provenance.DatasetId, StringComparison.Ordinal)
            || !string.Equals(walkForwardResult.SnapshotDatasetVersion, outcomeSnapshot.DatasetVersion, StringComparison.Ordinal)
            || !string.Equals(
                walkForwardResult.ProviderAdjustmentDescription,
                outcomeSnapshot.Provenance.ProviderAdjustmentDescription,
                StringComparison.Ordinal))
        {
            throw new ArgumentException("Outcome snapshot source, dataset, version, and adjustment metadata must match the forecasting snapshot.", nameof(outcomeSnapshot));
        }

        SnapshotContentFingerprint outcomeFingerprint = MarketDataSnapshotFingerprinter.Compute(outcomeSnapshot);

        ForecastEvaluationSpecification = walkForwardResult.Specification.Evaluation;
        if (ForecastEvaluationSpecification.SchemaVersion != EvaluationSpecification.CurrentSchemaVersion)
        {
            throw new NotSupportedException($"Evaluation specification version {ForecastEvaluationSpecification.SchemaVersion} is not supported.");
        }

        WalkForwardResult = walkForwardResult;
        OutcomeSnapshot = outcomeSnapshot;
        EvaluationAsOfUtc = evaluationAsOfUtc;
        OutcomeSnapshotContentFingerprint = outcomeFingerprint;
        IsOutcomeSnapshotContentIdentical = walkForwardResult.SnapshotContentFingerprint.Equals(outcomeFingerprint);
    }

    public WalkForwardResult WalkForwardResult { get; }

    public MarketDataSnapshot OutcomeSnapshot { get; }

    public DateTimeOffset EvaluationAsOfUtc { get; }

    public ForecastEvaluationSpecification ForecastEvaluationSpecification { get; }

    public SnapshotContentFingerprint OutcomeSnapshotContentFingerprint { get; }

    public bool IsOutcomeSnapshotContentIdentical { get; }
}

public sealed record ForecastEvaluationResult
{
    internal ForecastEvaluationResult(
        ForecastEvaluationRequest request,
        ForecastEvaluationCalculationResult calculation)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(calculation);
        if (!calculation.EvaluationWindowIdentity.Equals(new ForecastEvaluationWindowIdentity(request.ForecastEvaluationSpecification)))
        {
            throw new ArgumentException("Calculated evaluation policy does not match the request.", nameof(calculation));
        }

        WalkForwardSnapshotId = request.WalkForwardResult.SnapshotId;
        OutcomeSnapshotId = request.OutcomeSnapshot.SnapshotId;
        SnapshotContentFingerprint = request.OutcomeSnapshotContentFingerprint;
        IsOutcomeSnapshotContentIdentical = request.IsOutcomeSnapshotContentIdentical;
        EvaluationAsOfUtc = request.EvaluationAsOfUtc;
        EvaluationSpecification = request.ForecastEvaluationSpecification;
        Status = calculation.Status;
        EvaluationWindowIdentity = calculation.EvaluationWindowIdentity;
        Records = calculation.Records;
        Aggregates = calculation.Aggregates;
        ImmutableArray<ForecastEvaluationDiagnostic>.Builder diagnostics = ImmutableArray.CreateBuilder<ForecastEvaluationDiagnostic>();
        diagnostics.AddRange(calculation.Diagnostics);
        if (!request.IsOutcomeSnapshotContentIdentical)
        {
            diagnostics.Add(new ForecastEvaluationDiagnostic(
                "evaluation.snapshot.content_differs",
                "Outcome snapshot content differs from the forecasting snapshot; supplied outcome values are used, and this result does not reconstruct historical data revisions."));
        }

        Diagnostics = diagnostics.ToImmutable();
    }

    public string WalkForwardSnapshotId { get; }

    public string OutcomeSnapshotId { get; }

    public SnapshotContentFingerprint SnapshotContentFingerprint { get; }

    public bool IsOutcomeSnapshotContentIdentical { get; }

    public DateTimeOffset EvaluationAsOfUtc { get; }

    public ForecastEvaluationSpecification EvaluationSpecification { get; }

    public ForecastEvaluationStatus Status { get; }

    public ForecastEvaluationWindowIdentity EvaluationWindowIdentity { get; }

    public ImmutableArray<ForecastEvaluationRecord> Records { get; }

    public ImmutableArray<ForecastEvaluationAggregate> Aggregates { get; }

    public ImmutableArray<ForecastEvaluationDiagnostic> Diagnostics { get; }

    public bool IsPersisted => false;
}