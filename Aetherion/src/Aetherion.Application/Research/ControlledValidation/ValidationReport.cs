using System.Collections.Immutable;

namespace Aetherion.Application.Research;

public enum ValidationCheckStatus
{
    Passed = 0,
    Failed = 1,
    NotApplicable = 2,
    Inconclusive = 3
}

public sealed record ValidationCheckResult(string CheckId, ValidationCheckStatus Status, string Detail);

public sealed record ValidationMetricResult(
    string Status,
    double? Value,
    decimal? ExactPriceValue,
    int Denominator);

public sealed record ValidationArtifactChecksum(string Name, string Sha256);

public sealed record ValidationModelHorizonResult(
    string ModelIdentifier,
    string ModelVersion,
    int HorizonTradingSessions,
    int ForecastRowCount,
    int SuccessfulForecasts,
    int FailedForecasts,
    int AvailableOutcomes,
    int MissingOutcomes,
    int NotYetAvailableOutcomes,
    int AvailabilityUnknownOutcomes,
    int InvalidOutcomes,
    int ScoreableForecasts,
    int CommonCohortCount,
    string? CommonCohortUnavailableReason,
    ValidationMetricResult CommonCohortMae,
    ValidationMetricResult CommonCohortRmse,
    ValidationMetricResult CommonCohortDirectionalAccuracy,
    string RelativeMaeStatus,
    double? RelativeMaeValue,
    int RelativeMaeMatchedRows,
    ImmutableArray<string> Diagnostics);

public sealed record ValidationScenarioResult(
    string ScenarioIdentifier,
    string ScenarioVersion,
    string Purpose,
    ImmutableSortedDictionary<string, string> Parameters,
    long? GeneratorSeed,
    string ExperimentFingerprint,
    string ExecutionId,
    ImmutableArray<string> ModelConfigurations,
    string CalendarIdentifier,
    string CalendarVersion,
    string ForecastSnapshotFingerprint,
    string EvaluationSnapshotFingerprint,
    DateOnly OriginStartSession,
    DateOnly OriginEndSession,
    DateOnly TargetStartSession,
    DateOnly TargetEndSession,
    ImmutableArray<int> ForecastHorizons,
    DateTimeOffset EvaluationAsOfUtc,
    string ForecastOriginCutoffPolicy,
    string TrainingWindowMode,
    int MinimumTrainingObservations,
    int? MaximumLookbackTradingSessions,
    string MissingSessionBehavior,
    string MissingOutcomePolicy,
    string DirectionalAccuracyTiePolicy,
    string RelativeMetricDenominatorPolicy,
    string OutcomeAvailabilityPolicy,
    DateOnly? RegimeChangeSession,
    ImmutableArray<ValidationArtifactChecksum> ArtifactChecksums,
    ImmutableArray<ValidationModelHorizonResult> ModelResults,
    ImmutableArray<ValidationCheckResult> Checks,
    ImmutableArray<string> MathematicalCorrectness,
    ImmutableArray<string> MethodologicalCorrectness,
    ImmutableArray<string> ObservedPerformance);

public sealed record ValidationReport(
    string ValidationSpecificationVersion,
    DateTimeOffset GeneratedAtUtc,
    ImmutableArray<ValidationScenarioResult> Scenarios)
{
    public const string CurrentSchemaId = "aetherion.a1.controlled-validation.v1";
    public const int CurrentSchemaVersion = 1;

    public bool Succeeded => Scenarios.All(scenario => scenario.Checks.All(check =>
        check.Status is ValidationCheckStatus.Passed or ValidationCheckStatus.NotApplicable));
}