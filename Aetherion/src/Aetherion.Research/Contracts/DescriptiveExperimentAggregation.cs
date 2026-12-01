using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using Aetherion.Analysis.TensorSpace;
using Aetherion.Research.Specifications;
using TensorSpace.Core.Execution;

namespace Aetherion.Research.Contracts;

internal static class DescriptiveExperimentAggregation
{
    private static readonly ImmutableArray<string> ScalarMetricIdentifiers =
    [
        "aetherion.descriptive.signal.observation-count.v1",
        "aetherion.descriptive.signal.minimum.v1",
        "aetherion.descriptive.signal.maximum.v1",
        "aetherion.descriptive.signal.mean.v1",
        "aetherion.descriptive.signal.standard-deviation.population.v1",
        "aetherion.descriptive.signal.net-change.v1",
        "aetherion.descriptive.signal.mean-absolute-first-difference.v1",
        "aetherion.descriptive.signal.mean-absolute-second-difference.v1",
        "aetherion.descriptive.signal.rms-first-difference.v1",
        "aetherion.descriptive.signal.rms-second-difference.v1",
        "aetherion.descriptive.residual.mean.v1",
        "aetherion.descriptive.residual.mean-absolute.v1",
        "aetherion.descriptive.residual.rms.v1",
        "aetherion.descriptive.residual.maximum-absolute.v1",
    ];

    public static DescriptiveExperimentAggregationBuildResult Build(
        DescriptiveExperimentCohort cohort,
        IReadOnlyList<DescriptiveExperimentCandidateExecution> candidates,
        IReadOnlyList<PairedComparisonResult> comparisons,
        NumericContext numericContext,
        DescriptiveExperimentExecutionResourcePolicy limits,
        CancellationToken cancellationToken,
        Action<string, CancellationToken>? cancellationCheckpoint = null,
        Func<IReadOnlyList<double>, string, NumericContext, CancellationToken, DescriptiveScalarStatisticsResult>? statisticsAnalyzer = null)
    {
        ArgumentNullException.ThrowIfNull(cohort);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(comparisons);
        ArgumentNullException.ThrowIfNull(numericContext);
        ArgumentNullException.ThrowIfNull(limits);
        ImmutableArray<DescriptiveMetricAggregate>.Builder aggregates = ImmutableArray.CreateBuilder<DescriptiveMetricAggregate>(80);
        AggregationAccounting accounting = new();
        ImmutableArray<string>.Builder failureCodes = ImmutableArray.CreateBuilder<string>();
        foreach (DescriptiveExperimentConfiguration configuration in DescriptiveExperimentConfiguration.FixedMatrix)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int configurationIndex = Array.IndexOf(DescriptiveExperimentConfiguration.FixedMatrix.ToArray(), configuration);
            foreach (string metricIdentifier in ScalarMetricIdentifiers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int expected = cohort.CandidateCount;
                int eligible = cohort.CandidateOrigins.Count(candidate => candidate.Configurations[configurationIndex].EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible);
                int attempted = 0;
                int successful = 0;
                int undefined = 0;
                int successfulUnavailable = 0;
                List<double> values = [];
                string unit = GetDefaultUnit(cohort, metricIdentifier);
                foreach (DescriptiveExperimentCandidateExecution candidate in candidates)
                {
                    CheckCancellation(cancellationToken, "during-configuration-aggregation", cancellationCheckpoint);
                    DescriptiveExperimentConfigurationExecution execution = candidate.Configurations[configurationIndex];
                    if (execution.Status is ConfigurationExecutionStatus.Succeeded or ConfigurationExecutionStatus.Failed)
                    {
                        attempted = checked(attempted + 1);
                    }

                    if (execution.Status != ConfigurationExecutionStatus.Succeeded)
                    {
                        continue;
                    }

                    successful = checked(successful + 1);
                    DescriptiveMetricValue? metric = execution.Metrics.SingleOrDefault(item => item.Identifier == metricIdentifier);
                    if (metric?.Status == DescriptiveMetricStatus.Available && metric.Value.HasValue)
                    {
                        values.Add(metric.Value.Value);
                        unit = metric.NumericalUnit;
                    }
                    else if (metric?.Status == DescriptiveMetricStatus.MathematicallyUndefined)
                    {
                        undefined = checked(undefined + 1);
                        unit = metric.NumericalUnit;
                    }
                    else
                    {
                        successfulUnavailable = checked(successfulUnavailable + 1);
                        if (metric is not null) unit = metric.NumericalUnit;
                    }
                }

                DescriptiveMetricAggregate aggregate = CreateAggregate(
                    "configuration." + configuration.ExperimentIdentifier,
                    metricIdentifier,
                    unit,
                    expected,
                    eligible,
                    attempted,
                    successful,
                    expected - eligible,
                    eligible - attempted,
                    attempted - successful,
                    values,
                    undefined,
                    successfulUnavailable,
                    numericContext,
                    limits,
                    cancellationToken,
                    cancellationCheckpoint,
                    accounting,
                    statisticsAnalyzer);
                aggregates.Add(aggregate);
                if (aggregate.SummaryStatus == AggregateSummaryStatus.CalculationFailure)
                {
                    failureCodes.Add("aggregation." + configuration.ExperimentIdentifier + "." + metricIdentifier + "." + aggregate.SummaryFailureCode);
                }
            }
        }

        foreach (DescriptiveComparisonPopulation population in Enum.GetValues<DescriptiveComparisonPopulation>())
        {
            foreach (string transformedIdentifier in new[] { "E02", "E03", "E04" })
            {
                cancellationToken.ThrowIfCancellationRequested();
                int transformedIndex = Array.FindIndex(
                    DescriptiveExperimentConfiguration.FixedMatrix.ToArray(),
                    configuration => configuration.ExperimentIdentifier == transformedIdentifier);
                ImmutableArray<string> comparisonMetrics =
                [
                    DescriptiveExperimentComparisonEngine.RoughnessRatioMetric,
                    DescriptiveExperimentComparisonEngine.RoughnessReductionMetric,
                    DescriptiveExperimentComparisonEngine.NetChangeDifferenceMetric,
                    DescriptiveExperimentComparisonEngine.DirectionAgreementMetric,
                ];
                int expected = population == DescriptiveComparisonPopulation.PrimaryRealizedCohort
                    ? cohort.CommonCohortEligibleCount
                    : cohort.CandidateCount;
                int eligible = population == DescriptiveComparisonPopulation.PrimaryRealizedCohort
                    ? cohort.CommonCohortEligibleCount
                    : cohort.CandidateOrigins.Count(candidate =>
                        candidate.Configurations[0].EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible
                        && candidate.Configurations[transformedIndex].EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible);
                PairedComparisonResult[] group = comparisons
                    .Where(comparison => comparison.Population == population
                        && comparison.TransformedExperimentIdentifier == transformedIdentifier)
                    .ToArray();
                int attempted = group.Length;
                foreach (string metricIdentifier in comparisonMetrics)
                {
                    CheckCancellation(cancellationToken, "during-comparison-aggregation", cancellationCheckpoint);
                    int defined = 0;
                    int undefined = 0;
                    int successful = 0;
                    List<double> values = [];
                    string unit = GetComparisonUnit(cohort, metricIdentifier);
                    foreach (PairedComparisonResult comparison in group)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        DescriptiveComparisonMetricResult metric = comparison.Metrics.Single(item => item.Identifier == metricIdentifier);
                        if (metric.Status == ComparisonMetricStatus.Defined && metric.Value.HasValue)
                        {
                            defined = checked(defined + 1);
                            successful = checked(successful + 1);
                            values.Add(metric.Value.Value);
                            unit = metric.NumericalUnit;
                        }
                        else if (metric.Status == ComparisonMetricStatus.MathematicallyUndefined)
                        {
                            undefined = checked(undefined + 1);
                            successful = checked(successful + 1);
                            unit = metric.NumericalUnit;
                        }
                    }

                    DescriptiveMetricAggregate aggregate = CreateAggregate(
                        population.ToString() + ".E01-" + transformedIdentifier,
                        metricIdentifier,
                        unit,
                        expected,
                        eligible,
                        attempted,
                        successful,
                        expected - eligible,
                        eligible - attempted,
                        attempted - successful,
                        values,
                        undefined,
                        0,
                        numericContext,
                        limits,
                        cancellationToken,
                        cancellationCheckpoint,
                        accounting,
                        statisticsAnalyzer);
                    aggregates.Add(aggregate);
                    if (aggregate.SummaryStatus == AggregateSummaryStatus.CalculationFailure)
                    {
                        failureCodes.Add("aggregation." + population + ".E01-" + transformedIdentifier + "." + metricIdentifier + "." + aggregate.SummaryFailureCode);
                    }
                }
            }
        }

        return new DescriptiveExperimentAggregationBuildResult(
            aggregates.ToImmutable(),
            accounting.StatisticsOperationCount,
            accounting.DiagnosticReferenceCount,
            accounting.DiagnosticWarningReferenceCount,
            failureCodes.ToImmutable());
    }

    private static DescriptiveMetricAggregate CreateAggregate(
        string populationIdentifier,
        string metricIdentifier,
        string numericalUnit,
        int expected,
        int eligible,
        int attempted,
        int successful,
        int preflightExcluded,
        int eligibleNotAttempted,
        int attemptedFailed,
        IReadOnlyList<double> values,
        int undefined,
        int successfulUnavailable,
        NumericContext numericContext,
        DescriptiveExperimentExecutionResourcePolicy limits,
        CancellationToken cancellationToken,
        Action<string, CancellationToken>? cancellationCheckpoint,
        AggregationAccounting accounting,
        Func<IReadOnlyList<double>, string, NumericContext, CancellationToken, DescriptiveScalarStatisticsResult>? statisticsAnalyzer)
    {
        if (values.Count == 0)
        {
            return new DescriptiveMetricAggregate(
                populationIdentifier,
                metricIdentifier,
                numericalUnit,
                expected,
                eligible,
                attempted,
                successful,
                preflightExcluded,
                eligibleNotAttempted,
                attemptedFailed,
                0,
                undefined,
                successfulUnavailable,
                AggregateSummaryStatus.NoDefinedValues,
                null,
                null,
                [],
                null,
                null,
                null);
        }

        CheckCancellation(cancellationToken, "before-aggregate-statistics", cancellationCheckpoint);
        accounting.StatisticsOperationCount = checked(accounting.StatisticsOperationCount + 1);
        DescriptiveScalarStatisticsResult statistics = statisticsAnalyzer is null
            ? TensorSpaceDescriptiveMetricAdapter.AnalyzeScalarPopulation(values, numericalUnit, numericContext, cancellationToken)
            : statisticsAnalyzer(values, numericalUnit, numericContext, cancellationToken);
        CheckCancellation(cancellationToken, "after-aggregate-statistics", cancellationCheckpoint);
        int diagnosticReferences = statistics.Diagnostics.Length;
        int warningReferences = statistics.Diagnostics.Sum(diagnostic => diagnostic.Warnings.Length);
        bool warningLimitExceeded = statistics.Diagnostics.Any(diagnostic =>
            diagnostic.Warnings.Length > limits.MaximumWarningsPerDiagnostic);
        if (diagnosticReferences > DescriptiveExperimentExecutionResourcePolicy.MaximumDiagnosticsPerAdapterInvocation
            || warningLimitExceeded
            || checked(accounting.DiagnosticReferenceCount + diagnosticReferences) > limits.MaximumRetainedDiagnosticRecords
            || checked(accounting.DiagnosticWarningReferenceCount + warningReferences) > limits.MaximumRetainedDiagnosticWarningReferences)
        {
            return new DescriptiveMetricAggregate(
                populationIdentifier,
                metricIdentifier,
                numericalUnit,
                expected,
                eligible,
                attempted,
                successful,
                preflightExcluded,
                eligibleNotAttempted,
                attemptedFailed,
                values.Count,
                undefined,
                successfulUnavailable,
                AggregateSummaryStatus.CalculationFailure,
                "aggregation_diagnostic_resource_limit_exceeded",
                statistics.NumericContext,
                [],
                null,
                null,
                null);
        }

        accounting.DiagnosticReferenceCount = checked(accounting.DiagnosticReferenceCount + diagnosticReferences);
        accounting.DiagnosticWarningReferenceCount = checked(accounting.DiagnosticWarningReferenceCount + warningReferences);

        if (!statistics.Succeeded)
        {
            return new DescriptiveMetricAggregate(
                populationIdentifier,
                metricIdentifier,
                numericalUnit,
                expected,
                eligible,
                attempted,
                successful,
                preflightExcluded,
                eligibleNotAttempted,
                attemptedFailed,
                values.Count,
                undefined,
                successfulUnavailable,
                AggregateSummaryStatus.CalculationFailure,
                statistics.ErrorCode ?? "aggregation_statistics_failed",
                statistics.NumericContext,
                statistics.Diagnostics,
                null,
                null,
                null);
        }

        return new DescriptiveMetricAggregate(
            populationIdentifier,
            metricIdentifier,
            numericalUnit,
            expected,
            eligible,
            attempted,
            successful,
            preflightExcluded,
            eligibleNotAttempted,
            attemptedFailed,
            values.Count,
            undefined,
            successfulUnavailable,
            AggregateSummaryStatus.Available,
            null,
            statistics.NumericContext,
            statistics.Diagnostics,
            statistics.Mean,
            statistics.Minimum,
            statistics.Maximum);
    }

    private static string GetDefaultUnit(DescriptiveExperimentCohort cohort, string metricIdentifier)
    {
        if (metricIdentifier == "aetherion.descriptive.signal.observation-count.v1") return "observation";
        return cohort.CandidateOrigins.FirstOrDefault(candidate => candidate.FittingSupport is not null)
            ?.FittingSupport?.Metadata.NumericalUnit ?? "value";
    }

    private static string GetComparisonUnit(DescriptiveExperimentCohort cohort, string metricIdentifier) => metricIdentifier switch
    {
        DescriptiveExperimentComparisonEngine.RoughnessRatioMetric or DescriptiveExperimentComparisonEngine.RoughnessReductionMetric => "ratio",
        DescriptiveExperimentComparisonEngine.DirectionAgreementMetric => "agreement",
        _ => cohort.CandidateOrigins.FirstOrDefault(candidate => candidate.FittingSupport is not null)
            ?.FittingSupport?.Metadata.NumericalUnit ?? "value",
    };

    private static void CheckCancellation(
        CancellationToken cancellationToken,
        string checkpoint,
        Action<string, CancellationToken>? cancellationCheckpoint)
    {
        cancellationToken.ThrowIfCancellationRequested();
        cancellationCheckpoint?.Invoke(checkpoint, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
    }

    private sealed class AggregationAccounting
    {
        public int StatisticsOperationCount { get; set; }
        public int DiagnosticReferenceCount { get; set; }
        public int DiagnosticWarningReferenceCount { get; set; }
    }
}

internal sealed record DescriptiveExperimentAggregationBuildResult(
    ImmutableArray<DescriptiveMetricAggregate> Aggregates,
    int StatisticsOperationCount,
    int DiagnosticReferenceCount,
    int DiagnosticWarningReferenceCount,
    ImmutableArray<string> FailureCodes);
