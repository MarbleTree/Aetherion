using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using Aetherion.Research.Specifications;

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

    public static ImmutableArray<DescriptiveMetricAggregate> Build(
        DescriptiveExperimentCohort cohort,
        IReadOnlyList<DescriptiveExperimentCandidateExecution> candidates,
        IReadOnlyList<PairedComparisonResult> comparisons,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cohort);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(comparisons);
        ImmutableArray<DescriptiveMetricAggregate>.Builder aggregates = ImmutableArray.CreateBuilder<DescriptiveMetricAggregate>(80);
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
                int failed = 0;
                List<double> values = [];
                string unit = GetDefaultUnit(cohort, metricIdentifier);
                foreach (DescriptiveExperimentCandidateExecution candidate in candidates)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    DescriptiveExperimentConfigurationExecution execution = candidate.Configurations[configurationIndex];
                    if (execution.Status is ConfigurationExecutionStatus.Succeeded or ConfigurationExecutionStatus.Failed)
                    {
                        attempted = checked(attempted + 1);
                    }

                    if (execution.Succeeded) successful = checked(successful + 1);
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
                        failed = checked(failed + 1);
                        if (metric is not null) unit = metric.NumericalUnit;
                    }
                }

                aggregates.Add(CreateAggregate(
                    "configuration." + configuration.ExperimentIdentifier,
                    metricIdentifier,
                    unit,
                    expected,
                    eligible,
                    attempted,
                    successful,
                    values,
                    undefined,
                    failed));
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
                int successful = group.Count(comparison => comparison.Metrics.All(metric => metric.Status != ComparisonMetricStatus.CalculationFailure));
                foreach (string metricIdentifier in comparisonMetrics)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    int defined = 0;
                    int undefined = 0;
                    int failed = 0;
                    List<double> values = [];
                    string unit = GetComparisonUnit(cohort, metricIdentifier);
                    foreach (PairedComparisonResult comparison in group)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        DescriptiveComparisonMetricResult metric = comparison.Metrics.Single(item => item.Identifier == metricIdentifier);
                        if (metric.Status == ComparisonMetricStatus.Defined && metric.Value.HasValue)
                        {
                            defined = checked(defined + 1);
                            values.Add(metric.Value.Value);
                            unit = metric.NumericalUnit;
                        }
                        else if (metric.Status == ComparisonMetricStatus.MathematicallyUndefined)
                        {
                            undefined = checked(undefined + 1);
                            unit = metric.NumericalUnit;
                        }
                        else
                        {
                            failed = checked(failed + 1);
                        }
                    }

                    failed = checked(failed + expected - group.Length);
                    aggregates.Add(CreateAggregate(
                        population.ToString() + ".E01-" + transformedIdentifier,
                        metricIdentifier,
                        unit,
                        expected,
                        eligible,
                        attempted,
                        successful,
                        values,
                        undefined,
                        failed));
                }
            }
        }

        return aggregates.ToImmutable();
    }

    private static DescriptiveMetricAggregate CreateAggregate(
        string populationIdentifier,
        string metricIdentifier,
        string numericalUnit,
        int expected,
        int eligible,
        int attempted,
        int successful,
        IReadOnlyList<double> values,
        int undefined,
        int failed)
    {
        double? mean = null;
        double? minimum = null;
        double? maximum = null;
        if (values.Count > 0)
        {
            double sum = 0d;
            double compensation = 0d;
            double low = values[0];
            double high = values[0];
            foreach (double value in values)
            {
                if (!double.IsFinite(value)) throw new InvalidOperationException("Cross-origin aggregation received a nonfinite metric value.");
                double adjusted = value - compensation;
                double next = sum + adjusted;
                compensation = (next - sum) - adjusted;
                sum = next;
                low = Math.Min(low, value);
                high = Math.Max(high, value);
            }

            double average = sum / values.Count;
            if (!double.IsFinite(average)) throw new InvalidOperationException("Cross-origin mean is nonfinite.");
            mean = average;
            minimum = low;
            maximum = high;
        }

        return new DescriptiveMetricAggregate(
            populationIdentifier,
            metricIdentifier,
            numericalUnit,
            expected,
            eligible,
            attempted,
            successful,
            values.Count,
            undefined,
            failed,
            mean,
            minimum,
            maximum);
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
}
