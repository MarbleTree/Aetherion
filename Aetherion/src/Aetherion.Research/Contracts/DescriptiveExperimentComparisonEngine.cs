using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using Aetherion.Research.Specifications;

namespace Aetherion.Research.Contracts;

internal static class DescriptiveExperimentComparisonEngine
{
    public const string RoughnessRatioMetric = "aetherion.descriptive.comparison.roughness-ratio.v1";
    public const string RoughnessReductionMetric = "aetherion.descriptive.comparison.roughness-reduction.v1";
    public const string NetChangeDifferenceMetric = "aetherion.descriptive.comparison.net-change-difference.v1";
    public const string DirectionAgreementMetric = "aetherion.descriptive.comparison.first-difference-direction-agreement.v1";

    public static PairedComparisonResult Compare(
        DescriptiveComparisonPopulation population,
        DescriptiveExperimentCandidateOrigin candidate,
        DescriptiveExperimentConfigurationExecution reference,
        DescriptiveExperimentConfigurationExecution transformed,
        DirectionClassificationPolicy directionPolicy,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(transformed);
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(directionPolicy);
        cancellationToken.ThrowIfCancellationRequested();
        if (!reference.Succeeded || !transformed.Succeeded
            || reference.Transformation is null || transformed.Transformation is null)
        {
            throw new ComparisonSupportIntegrityException("comparison_requires_successful_configurations");
        }

        SignalTransformationResult referenceTransformation = reference.Transformation;
        SignalTransformationResult transformedTransformation = transformed.Transformation;
        MatchedComparisonSupport levels = MatchLevels(referenceTransformation, transformedTransformation, cancellationToken);
        MatchedComparisonSupport firstDifferences = MatchDifferences(
            reference,
            transformed,
            DescriptiveExperimentOperationKind.AnalyzeFirstDifferences,
            MatchedSupportDomain.FirstDifferences,
            cancellationToken);
        MatchedComparisonSupport secondDifferences = MatchDifferences(
            reference,
            transformed,
            DescriptiveExperimentOperationKind.AnalyzeSecondDifferences,
            MatchedSupportDomain.SecondDifferences,
            cancellationToken);
        if (levels.RealizedCount != 126 || firstDifferences.RealizedCount != 125 || secondDifferences.RealizedCount != 124)
        {
            throw new ComparisonSupportIntegrityException("fixed_rolling_matched_support_mismatch");
        }

        ImmutableArray<DescriptiveComparisonMetricResult>.Builder metrics = ImmutableArray.CreateBuilder<DescriptiveComparisonMetricResult>(4);
        DescriptiveMetricValue? referenceRms = FindMetric(reference, "aetherion.descriptive.signal.rms-first-difference.v1");
        DescriptiveMetricValue? transformedRms = FindMetric(transformed, "aetherion.descriptive.signal.rms-first-difference.v1");
        if (referenceRms?.Status != DescriptiveMetricStatus.Available || transformedRms?.Status != DescriptiveMetricStatus.Available
            || !referenceRms.Value.HasValue || !transformedRms.Value.HasValue)
        {
            metrics.Add(Failure(RoughnessRatioMetric, 1, 125, firstDifferences.RealizedCount, "roughness_metric_unavailable", "ratio"));
            metrics.Add(Failure(RoughnessReductionMetric, 1, 125, firstDifferences.RealizedCount, "roughness_metric_unavailable", "ratio"));
        }
        else if (referenceRms.Value.Value == 0d)
        {
            metrics.Add(Undefined(RoughnessRatioMetric, 125, firstDifferences.RealizedCount, "undefined.zero-denominator", "ratio"));
            metrics.Add(Undefined(RoughnessReductionMetric, 125, firstDifferences.RealizedCount, "undefined.zero-denominator", "ratio"));
        }
        else
        {
            double ratio = transformedRms.Value.Value / referenceRms.Value.Value;
            if (!double.IsFinite(ratio))
            {
                metrics.Add(Failure(RoughnessRatioMetric, 1, 125, firstDifferences.RealizedCount, "roughness_ratio_nonfinite", "ratio"));
                metrics.Add(Failure(RoughnessReductionMetric, 1, 125, firstDifferences.RealizedCount, "roughness_ratio_nonfinite", "ratio"));
            }
            else
            {
                metrics.Add(Defined(RoughnessRatioMetric, ratio, 125, firstDifferences.RealizedCount, "ratio"));
                double reduction = 1d - ratio;
                metrics.Add(double.IsFinite(reduction)
                    ? Defined(RoughnessReductionMetric, reduction, 125, firstDifferences.RealizedCount, "ratio")
                    : Failure(RoughnessReductionMetric, 1, 125, firstDifferences.RealizedCount, "roughness_reduction_nonfinite", "ratio"));
            }
        }

        DescriptiveMetricValue? referenceNetChange = FindMetric(reference, "aetherion.descriptive.signal.net-change.v1");
        DescriptiveMetricValue? transformedNetChange = FindMetric(transformed, "aetherion.descriptive.signal.net-change.v1");
        if (referenceNetChange?.Status == DescriptiveMetricStatus.Available
            && transformedNetChange?.Status == DescriptiveMetricStatus.Available
            && referenceNetChange.Value.HasValue && transformedNetChange.Value.HasValue)
        {
            double netChangeDifference = transformedNetChange.Value.Value - referenceNetChange.Value.Value;
            metrics.Add(double.IsFinite(netChangeDifference)
                ? Defined(NetChangeDifferenceMetric, netChangeDifference, 126, levels.RealizedCount, levels.NumericalUnit)
                : Failure(NetChangeDifferenceMetric, 1, 126, levels.RealizedCount, "net_change_difference_nonfinite", levels.NumericalUnit));
        }
        else
        {
            metrics.Add(Undefined(NetChangeDifferenceMetric, 126, levels.RealizedCount, "undefined.net-change-unavailable", levels.NumericalUnit));
        }

        metrics.Add(CalculateDirectionAgreement(
            reference,
            transformed,
            firstDifferences,
            directionPolicy,
            cancellationToken));
        return new PairedComparisonResult(
            population,
            candidate.CandidateOrdinal,
            candidate.ScheduledOriginDate,
            candidate.InformationCutoffUtc,
            candidate.FittingSupportIdentity!,
            reference.Preflight.ExperimentIdentifier,
            transformed.Preflight.ExperimentIdentifier,
            [levels, firstDifferences, secondDifferences],
            metrics);
    }

    private static MatchedComparisonSupport MatchLevels(
        SignalTransformationResult reference,
        SignalTransformationResult transformed,
        CancellationToken cancellationToken)
    {
        TransformedObservationSeries left = reference.TransformedSignal;
        TransformedObservationSeries right = transformed.TransformedSignal;
        if (!string.Equals(left.NumericalUnit, right.NumericalUnit, StringComparison.Ordinal))
        {
            throw new ComparisonSupportIntegrityException("level_unit_mismatch");
        }

        if (left.Count != right.Count || left.Count != 126)
        {
            throw new ComparisonSupportIntegrityException("level_support_count_mismatch");
        }

        ImmutableArray<MatchedCoordinatePair>.Builder pairs = ImmutableArray.CreateBuilder<MatchedCoordinatePair>(left.Count);
        for (int index = 0; index < left.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (left.OriginalFittingRelativeCoordinates[index] != right.OriginalFittingRelativeCoordinates[index])
            {
                throw new ComparisonSupportIntegrityException("level_endpoint_coordinate_mismatch");
            }

            pairs.Add(new MatchedCoordinatePair(
                left.SourceMappings[index],
                right.SourceMappings[index],
                left.LocalNumericalIndices[index],
                right.LocalNumericalIndices[index],
                left.OriginalFittingRelativeCoordinates[index],
                right.OriginalFittingRelativeCoordinates[index],
                left.OriginalFittingRelativeCoordinates[index],
                right.OriginalFittingRelativeCoordinates[index]));
        }

        return new MatchedComparisonSupport(MatchedSupportDomain.Levels, 126, pairs, left.NumericalUnit);
    }

    private static MatchedComparisonSupport MatchDifferences(
        DescriptiveExperimentConfigurationExecution reference,
        DescriptiveExperimentConfigurationExecution transformed,
        DescriptiveExperimentOperationKind operationKind,
        MatchedSupportDomain domain,
        CancellationToken cancellationToken)
    {
        DescriptiveSeriesResult left = GetSeries(reference, operationKind);
        DescriptiveSeriesResult right = GetSeries(transformed, operationKind);
        if (left.InputObservationCount != 126 || right.InputObservationCount != 126
            || left.ExpectedOutputCount != right.ExpectedOutputCount
            || !string.Equals(left.NumericalUnit, right.NumericalUnit, StringComparison.Ordinal))
        {
            throw new ComparisonSupportIntegrityException("difference_support_contract_mismatch");
        }

        ImmutableArray<MatchedCoordinatePair>.Builder pairs = ImmutableArray.CreateBuilder<MatchedCoordinatePair>(left.Points.Length);
        if (left.Points.Length != right.Points.Length)
        {
            throw new ComparisonSupportIntegrityException("difference_realized_support_mismatch");
        }

        for (int index = 0; index < left.Points.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DescriptiveSeriesPoint leftPoint = left.Points[index];
            DescriptiveSeriesPoint rightPoint = right.Points[index];
            if (leftPoint.OriginalFittingEndpointCoordinate != rightPoint.OriginalFittingEndpointCoordinate)
            {
                throw new ComparisonSupportIntegrityException("difference_endpoint_coordinate_mismatch");
            }

            pairs.Add(new MatchedCoordinatePair(
                leftPoint.SourceMapping,
                rightPoint.SourceMapping,
                leftPoint.LocalNumericalIndex,
                rightPoint.LocalNumericalIndex,
                leftPoint.NumericalEvaluationCoordinate,
                rightPoint.NumericalEvaluationCoordinate,
                leftPoint.CausalAvailabilityCoordinate,
                rightPoint.CausalAvailabilityCoordinate));
        }

        return new MatchedComparisonSupport(domain, left.ExpectedOutputCount, pairs, left.NumericalUnit);
    }

    private static DescriptiveComparisonMetricResult CalculateDirectionAgreement(
        DescriptiveExperimentConfigurationExecution reference,
        DescriptiveExperimentConfigurationExecution transformed,
        MatchedComparisonSupport support,
        DirectionClassificationPolicy policy,
        CancellationToken cancellationToken)
    {
        Dictionary<int, double> referenceLevels = reference.Transformation!.TransformedSignal.OriginalFittingRelativeCoordinates
            .Select((coordinate, index) => (coordinate, reference.Transformation.TransformedSignal.Values[index]))
            .ToDictionary(item => item.coordinate, item => item.Item2);
        Dictionary<int, double> transformedLevels = transformed.Transformation!.TransformedSignal.OriginalFittingRelativeCoordinates
            .Select((coordinate, index) => (coordinate, transformed.Transformation.TransformedSignal.Values[index]))
            .ToDictionary(item => item.coordinate, item => item.Item2);
        DescriptiveSeriesResult referenceDifferences = GetSeries(reference, DescriptiveExperimentOperationKind.AnalyzeFirstDifferences);
        DescriptiveSeriesResult transformedDifferences = GetSeries(transformed, DescriptiveExperimentOperationKind.AnalyzeFirstDifferences);
        int[] counts = new int[9];
        int numerator = 0;
        for (int index = 0; index < support.Coordinates.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int endpoint = support.Coordinates[index].OriginalEndpointCoordinate;
            DescriptiveSeriesPoint leftDifference = referenceDifferences.Points[index];
            DescriptiveSeriesPoint rightDifference = transformedDifferences.Points[index];
            if (!referenceLevels.TryGetValue(endpoint - 1, out double referencePrevious)
                || !referenceLevels.TryGetValue(endpoint, out double referenceCurrent)
                || !transformedLevels.TryGetValue(endpoint - 1, out double transformedPrevious)
                || !transformedLevels.TryGetValue(endpoint, out double transformedCurrent))
            {
                throw new ComparisonSupportIntegrityException("direction_level_endpoint_unavailable");
            }

            if (!TryClassify(leftDifference.Value, referencePrevious, referenceCurrent, policy, out DirectionClass leftClass)
                || !TryClassify(rightDifference.Value, transformedPrevious, transformedCurrent, policy, out DirectionClass rightClass))
            {
                return new DescriptiveComparisonMetricResult(
                    DirectionAgreementMetric,
                    1,
                    ComparisonMetricStatus.CalculationFailure,
                    null,
                    support.ExpectedCount,
                    support.RealizedCount,
                    "agreement",
                    "direction_intermediate_nonfinite",
                    numerator,
                    index,
                    counts.ToImmutableArray(),
                    policy);
            }

            int cell = DirectionContingencyCellIndex(leftClass, rightClass);
            counts[cell] = checked(counts[cell] + 1);
            if (leftClass == rightClass) numerator = checked(numerator + 1);
        }

        if (support.RealizedCount == 0)
        {
            return new DescriptiveComparisonMetricResult(
                DirectionAgreementMetric,
                1,
                ComparisonMetricStatus.MathematicallyUndefined,
                null,
                support.ExpectedCount,
                0,
                "agreement",
                "undefined.no-valid-matched-pairs",
                0,
                0,
                counts.ToImmutableArray(),
                policy);
        }

        return new DescriptiveComparisonMetricResult(
            DirectionAgreementMetric,
            1,
            ComparisonMetricStatus.Defined,
            (double)numerator / support.RealizedCount,
            support.ExpectedCount,
            support.RealizedCount,
            "agreement",
            null,
            numerator,
            support.RealizedCount,
            counts.ToImmutableArray(),
            policy);
    }

    internal static bool TryClassify(
        double delta,
        double previous,
        double current,
        DirectionClassificationPolicy policy,
        out DirectionClass direction)
    {
        direction = DirectionClass.Flat;
        double tau = policy.AbsoluteTolerance
            + policy.RelativeTolerance * Math.Max(Math.Abs(previous), Math.Abs(current));
        if (!double.IsFinite(delta) || !double.IsFinite(tau)) return false;
        if (delta > tau) direction = DirectionClass.Up;
        else if (delta < -tau) direction = DirectionClass.Down;
        return true;
    }

    internal static int DirectionContingencyCellIndex(DirectionClass identityClass, DirectionClass transformedClass)
    {
        if (!Enum.IsDefined(identityClass)) throw new ArgumentOutOfRangeException(nameof(identityClass));
        if (!Enum.IsDefined(transformedClass)) throw new ArgumentOutOfRangeException(nameof(transformedClass));
        return checked((int)identityClass * 3 + (int)transformedClass);
    }

    private static DescriptiveSeriesResult GetSeries(
        DescriptiveExperimentConfigurationExecution configuration,
        DescriptiveExperimentOperationKind operationKind)
    {
        DescriptiveExperimentOperationExecution? operation = configuration.Operations.SingleOrDefault(item => item.Operation == operationKind);
        return operation?.Result.Series
            ?? throw new ComparisonSupportIntegrityException("required_difference_series_unavailable");
    }

    private static DescriptiveMetricValue? FindMetric(DescriptiveExperimentConfigurationExecution configuration, string identifier) =>
        configuration.Operations.SelectMany(operation => operation.Result.Metrics)
            .SingleOrDefault(metric => metric.Identifier == identifier);

    private static DescriptiveComparisonMetricResult Defined(
        string identifier,
        double value,
        int expected,
        int realized,
        string unit) => new(identifier, 1, ComparisonMetricStatus.Defined, value, expected, realized, unit, null);

    private static DescriptiveComparisonMetricResult Undefined(
        string identifier,
        int expected,
        int realized,
        string reason,
        string unit) => new(identifier, 1, ComparisonMetricStatus.MathematicallyUndefined, null, expected, realized, unit, reason);

    private static DescriptiveComparisonMetricResult Failure(
        string identifier,
        int version,
        int expected,
        int realized,
        string reason,
        string unit) => new(identifier, version, ComparisonMetricStatus.CalculationFailure, null, expected, realized, unit, reason);
}

internal sealed class ComparisonSupportIntegrityException(string code) : Exception(code)
{
    public string Code { get; } = code;
}
