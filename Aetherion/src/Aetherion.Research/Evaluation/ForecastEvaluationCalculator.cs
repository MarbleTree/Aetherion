using System.Collections.Immutable;
using Aetherion.Domain.Research;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;

namespace Aetherion.Research.Evaluation;

public sealed class ForecastEvaluationCalculator
{
    private const string MissingOutcomePolicyRejectedCode = "evaluation.missing_outcomes_policy_rejected";
    private const string ZeroNaiveMaePolicyRejectedCode = "evaluation.zero_naive_mae_policy_rejected";
    private const string MetricNumericalFailureCode = "evaluation.metric.numerical_failure";

    private static readonly ForecastModelIdentity NaiveModelIdentity = new("baseline.naive", "1.0");
    private static readonly string EmptyConfiguration = CanonicalJsonConfiguration.Empty.CanonicalJson;

    public ForecastEvaluationCalculationResult Calculate(
        ForecastEvaluationSpecification specification,
        IEnumerable<ForecastEvaluationInput> evaluationInputs,
        DateTimeOffset evaluationAsOfUtc,
        CancellationToken cancellationToken = default)
    {
        ValidateUtc(evaluationAsOfUtc, nameof(evaluationAsOfUtc));
        return CalculateCore(specification, evaluationInputs, evaluationAsOfUtc, retrospective: false, cancellationToken);
    }

    public ForecastEvaluationCalculationResult CalculateRetrospective(
        ForecastEvaluationSpecification specification,
        IEnumerable<ForecastEvaluationInput> evaluationInputs,
        CancellationToken cancellationToken = default) =>
        CalculateCore(specification, evaluationInputs, evaluationAsOfUtc: null, retrospective: true, cancellationToken);

    private ForecastEvaluationCalculationResult CalculateCore(
        ForecastEvaluationSpecification specification,
        IEnumerable<ForecastEvaluationInput> evaluationInputs,
        DateTimeOffset? evaluationAsOfUtc,
        bool retrospective,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(evaluationInputs);
        cancellationToken.ThrowIfCancellationRequested();

        ImmutableArray<ForecastEvaluationInput> inputs = evaluationInputs.ToImmutableArray();
        if (inputs.Any(input => input is null))
        {
            throw new ArgumentException("Evaluation inputs cannot contain null entries.", nameof(evaluationInputs));
        }

        ValidateInputs(inputs, evaluationAsOfUtc, retrospective, cancellationToken);
        ForecastEvaluationWindowIdentity windowIdentity = new(specification);
        ImmutableArray<ForecastEvaluationRecord> records = CreateRecords(
            inputs,
            specification.DirectionalAccuracyTiePolicy,
            cancellationToken);

        bool missingOutcomePolicyRejected = specification.MissingOutcomePolicy == MissingOutcomePolicy.RequireCompleteWindow
            && inputs.Any(input =>
                input.Disposition == ForecastEvaluationDisposition.IncludedInEvaluationWindow
                && !input.HasScoreableOutcome);
        ImmutableArray<ForecastEvaluationDiagnostic>.Builder diagnostics = ImmutableArray.CreateBuilder<ForecastEvaluationDiagnostic>();
        if (missingOutcomePolicyRejected)
        {
            diagnostics.Add(new ForecastEvaluationDiagnostic(
                MissingOutcomePolicyRejectedCode,
                retrospective
                    ? "Evaluation requires every in-window target to have an imported retrospective outcome; all metric calculations were withheld."
                    : "Evaluation requires every in-window target outcome to be available by the as-of timestamp; all metric calculations were withheld."));
        }

        ImmutableArray<ForecastEvaluationAggregate> aggregates = BuildAggregates(
            records,
            specification,
            windowIdentity,
            missingOutcomePolicyRejected,
            diagnostics,
            cancellationToken);

        bool zeroNaiveMaePolicyRejected = !missingOutcomePolicyRejected
            && specification.Metrics.Contains(ForecastMetric.RelativeMaeVsNaive)
            && specification.RelativeMetricDenominatorPolicy == RelativeMetricDenominatorPolicy.RejectEvaluationWhenNaiveMaeIsZero
            && aggregates.Any(aggregate => !IsNaiveBaselineAggregate(aggregate)
                && aggregate.BaselineComparison.RelativeMae.Status == ForecastMetricCalculationStatus.UndefinedZeroNaiveMae);
        ForecastEvaluationStatus status = missingOutcomePolicyRejected
            ? ForecastEvaluationStatus.RejectedByMissingOutcomePolicy
            : zeroNaiveMaePolicyRejected
                ? ForecastEvaluationStatus.RejectedByZeroNaiveMaePolicy
                : ForecastEvaluationStatus.Completed;

        if (zeroNaiveMaePolicyRejected)
        {
            diagnostics.Add(new ForecastEvaluationDiagnostic(
                ZeroNaiveMaePolicyRejectedCode,
                "The configured denominator policy rejects evaluation because at least one matched naive cohort has zero MAE; all metric calculations were withheld."));
            aggregates = BuildAggregates(
                records,
                specification,
                windowIdentity,
                notCalculatedByPolicy: true,
                diagnostics,
                cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ForecastEvaluationCalculationResult(status, windowIdentity, records, aggregates, diagnostics.ToImmutable());
    }

    private static void ValidateInputs(
        ImmutableArray<ForecastEvaluationInput> inputs,
        DateTimeOffset? evaluationAsOfUtc,
        bool retrospective,
        CancellationToken cancellationToken)
    {
        HashSet<ForecastEvaluationIdentity> identities = [];
        Dictionary<ForecastModelIdentity, string> configurationsByModel = [];
        foreach (ForecastEvaluationInput input in inputs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (input.IsRetrospective != retrospective)
            {
                throw new ArgumentException("Evaluation inputs must all use the entry point matching their evidence mode.", nameof(inputs));
            }

            if (!identities.Add(input.Identity))
            {
                throw new ArgumentException("Duplicate forecast evaluation identity was supplied.", nameof(inputs));
            }

            if (!retrospective
                && input.OutcomeStatus == ForecastOutcomeStatus.Available
                && input.OutcomeAvailableAtUtc!.Value > evaluationAsOfUtc!.Value)
            {
                throw new ArgumentException("An outcome marked available occurs after the evaluation-as-of timestamp.", nameof(inputs));
            }

            if (!retrospective
                && input.OutcomeStatus == ForecastOutcomeStatus.NotYetAvailable
                && input.OutcomeAvailableAtUtc!.Value <= evaluationAsOfUtc!.Value)
            {
                throw new ArgumentException("An outcome marked not-yet-available is not later than the evaluation-as-of timestamp.", nameof(inputs));
            }

            string configuration = input.Identity.ModelConfiguration.CanonicalJson;
            if (configurationsByModel.TryGetValue(input.Identity.ModelIdentity, out string? previousConfiguration)
                && !string.Equals(previousConfiguration, configuration, StringComparison.Ordinal))
            {
                throw new ArgumentException("One model identity cannot have conflicting canonical model configurations.", nameof(inputs));
            }

            configurationsByModel[input.Identity.ModelIdentity] = configuration;
        }

        foreach (IGrouping<(string InstrumentId, DateOnly TargetSession), ForecastEvaluationInput> outcomeGroup in inputs
            .GroupBy(input => (input.Identity.InstrumentId, input.Identity.TargetSession)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            ForecastEvaluationInput first = outcomeGroup.First();
            if (outcomeGroup.Any(input => input.OutcomeStatus != first.OutcomeStatus
                || input.ObservedAdjustedClose != first.ObservedAdjustedClose
                || input.OutcomeAvailableAtUtc != first.OutcomeAvailableAtUtc))
            {
                throw new ArgumentException("Conflicting outcome records were supplied for one instrument and target session.", nameof(inputs));
            }
        }

        foreach (IGrouping<(string InstrumentId, DateOnly OriginSession, DateTimeOffset? CutoffUtc), ForecastEvaluationInput> originGroup in inputs
            .GroupBy(input => (
                input.Identity.InstrumentId,
                input.Identity.OriginSession,
                input.Identity.OriginInformationCutoffUtc)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            decimal? originPrice = originGroup.First().OriginAdjustedClose;
            if (originGroup.Any(input => input.OriginAdjustedClose != originPrice))
            {
                throw new ArgumentException("Conflicting origin adjusted-close values were supplied for the same forecast origin.", nameof(inputs));
            }
        }
    }

    private static ImmutableArray<ForecastEvaluationRecord> CreateRecords(
        ImmutableArray<ForecastEvaluationInput> inputs,
        DirectionalAccuracyTiePolicy tiePolicy,
        CancellationToken cancellationToken)
    {
        ImmutableArray<ForecastEvaluationRecord>.Builder records = ImmutableArray.CreateBuilder<ForecastEvaluationRecord>(inputs.Length);
        foreach (ForecastEvaluationInput input in inputs
            .OrderBy(input => input.Identity.InstrumentId, StringComparer.Ordinal)
            .ThenBy(input => input.Identity.ModelIdentity.ModelIdentifier, StringComparer.Ordinal)
            .ThenBy(input => input.Identity.ModelIdentity.ModelVersion, StringComparer.Ordinal)
            .ThenBy(input => input.Identity.ModelIdentity.ImplementationMetadata?.CanonicalJson, StringComparer.Ordinal)
            .ThenBy(input => input.Identity.ModelConfiguration.CanonicalJson, StringComparer.Ordinal)
            .ThenBy(input => input.Identity.OriginSession)
            .ThenBy(input => input.Identity.OriginInformationCutoffUtc)
            .ThenBy(input => input.Identity.TargetSession)
            .ThenBy(input => input.Identity.HorizonTradingDays))
        {
            cancellationToken.ThrowIfCancellationRequested();
            bool scoreable = input.ForecastStatus == ForecastStatus.Success
                && input.HasScoreableOutcome
                && input.Disposition == ForecastEvaluationDisposition.IncludedInEvaluationWindow;
            if (!scoreable)
            {
                records.Add(new ForecastEvaluationRecord(input, null, null, null, null, null));
                continue;
            }

            decimal signedError = checked(input.PredictedAdjustedClose!.Value - input.ObservedAdjustedClose!.Value);
            decimal absoluteError = decimal.Abs(signedError);
            double doubleError = decimal.ToDouble(absoluteError);
            double squaredError = doubleError * doubleError;
            if (!double.IsFinite(squaredError))
            {
                throw new ArithmeticException("Squared forecast error is outside the finite double range.");
            }

            ForecastPriceDirection? predictedDirection = null;
            ForecastPriceDirection? observedDirection = null;
            bool? directionallyCorrect = null;
            if (input.OriginAdjustedClose.HasValue)
            {
                predictedDirection = GetDirection(input.PredictedAdjustedClose!.Value.CompareTo(input.OriginAdjustedClose.Value));
                observedDirection = GetDirection(input.ObservedAdjustedClose!.Value.CompareTo(input.OriginAdjustedClose.Value));
                directionallyCorrect = GetDirectionalCorrectness(predictedDirection.Value, observedDirection.Value, tiePolicy);
            }

            records.Add(new ForecastEvaluationRecord(
                input,
                absoluteError,
                squaredError,
                predictedDirection,
                observedDirection,
                directionallyCorrect));
        }

        return records.ToImmutable();
    }

    private static ImmutableArray<ForecastEvaluationAggregate> BuildAggregates(
        ImmutableArray<ForecastEvaluationRecord> records,
        ForecastEvaluationSpecification specification,
        ForecastEvaluationWindowIdentity windowIdentity,
        bool notCalculatedByPolicy,
        ImmutableArray<ForecastEvaluationDiagnostic>.Builder diagnostics,
        CancellationToken cancellationToken)
    {
        Dictionary<AggregateKey, ImmutableArray<ForecastEvaluationRecord>> groups = records
            .GroupBy(record => AggregateKey.From(record.Identity))
            .ToDictionary(group => group.Key, group => group.ToImmutableArray());

        ImmutableArray<ForecastEvaluationAggregate>.Builder aggregates = ImmutableArray.CreateBuilder<ForecastEvaluationAggregate>(groups.Count);
        foreach (KeyValuePair<AggregateKey, ImmutableArray<ForecastEvaluationRecord>> group in groups
            .OrderBy(item => item.Key.InstrumentId, StringComparer.Ordinal)
            .ThenBy(item => item.Key.ModelIdentifier, StringComparer.Ordinal)
            .ThenBy(item => item.Key.ModelVersion, StringComparer.Ordinal)
            .ThenBy(item => item.Key.ImplementationMetadata, StringComparer.Ordinal)
            .ThenBy(item => item.Key.ModelConfiguration, StringComparer.Ordinal)
            .ThenBy(item => item.Key.HorizonTradingDays))
        {
            cancellationToken.ThrowIfCancellationRequested();
            ImmutableArray<ForecastEvaluationRecord> groupRecords = group.Value;
            AggregateKey key = group.Key;
            ForecastModelIdentity modelIdentity = groupRecords[0].Identity.ModelIdentity;
            ImmutableArray<ForecastEvaluationRecord> scoreableRecords = groupRecords
                .Where(record => record.IsScoreable)
                .ToImmutableArray();
            AggregateKey? naiveIdentity = FindNaiveIdentity(groups, key);
            ImmutableArray<ForecastEvaluationRecord> naiveGroup = naiveIdentity.HasValue ? groups[naiveIdentity.Value] : [];
            Dictionary<ForecastCohortKey, ForecastEvaluationRecord> naiveByCohort = naiveGroup
                .Where(record => record.IsScoreable)
                .ToDictionary(record => ForecastCohortKey.From(record.Identity));
            List<(ForecastEvaluationRecord Model, ForecastEvaluationRecord Naive)> matched = [];
            foreach (ForecastEvaluationRecord modelRow in scoreableRecords)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (naiveByCohort.TryGetValue(ForecastCohortKey.From(modelRow.Identity), out ForecastEvaluationRecord? naiveRow))
                {
                    matched.Add((modelRow, naiveRow));
                }
            }

            decimal[] modelMatchedErrors = matched
                .Select(pair => pair.Model.AbsoluteError!.Value)
                .ToArray();
            decimal[] naiveMatchedErrors = matched
                .Select(pair => pair.Naive.AbsoluteError!.Value)
                .ToArray();
            MaeCalculation modelMatchedMaeCalculation = matched.Count == 0 || notCalculatedByPolicy
                ? MaeCalculation.Empty
                : CalculateMae(modelMatchedErrors);
            MaeCalculation naiveMatchedMaeCalculation = matched.Count == 0 || notCalculatedByPolicy
                ? MaeCalculation.Empty
                : CalculateMae(naiveMatchedErrors);

            int modelFailuresExcluded = CountPairedFailures(groupRecords, naiveGroup, isModelFailure: true);
            int naiveFailuresExcluded = CountPairedFailures(groupRecords, naiveGroup, isModelFailure: false);
            ForecastMetricResult relativeMae = CreateRelativeMaeResult(
                specification,
                naiveIdentity.HasValue,
                matched.Count,
                modelMatchedMaeCalculation,
                naiveMatchedMaeCalculation,
                notCalculatedByPolicy,
                diagnostics);
            ForecastBaselineComparison comparison = new(
                relativeMae,
                scoreableRecords.Length,
                naiveGroup.Count(record => record.IsScoreable),
                matched.Count,
                modelFailuresExcluded,
                naiveFailuresExcluded,
                scoreableRecords.Length - matched.Count,
                naiveGroup.Count(record => record.IsScoreable) - matched.Count,
                modelMatchedMaeCalculation.DecimalMean,
                naiveMatchedMaeCalculation.DecimalMean);

            ImmutableArray<ForecastMetricResult>.Builder metrics = ImmutableArray.CreateBuilder<ForecastMetricResult>(Enum.GetValues<ForecastMetric>().Length);
            foreach (ForecastMetric metric in Enum.GetValues<ForecastMetric>().Order())
            {
                cancellationToken.ThrowIfCancellationRequested();
                metrics.Add(CreateMetricResult(
                    metric,
                    specification,
                    groupRecords,
                    scoreableRecords,
                    relativeMae,
                    notCalculatedByPolicy,
                    diagnostics));
            }

            aggregates.Add(new ForecastEvaluationAggregate(
                windowIdentity,
                key.InstrumentId,
                modelIdentity,
                groupRecords[0].Identity.ModelConfiguration,
                key.HorizonTradingDays,
                metrics.ToImmutable(),
                comparison,
                groupRecords.Length,
                groupRecords.Count(record => record.ForecastStatus == ForecastStatus.Success),
                groupRecords.Count(record => record.ForecastStatus != ForecastStatus.Success),
                groupRecords.Count(record => record.OutcomeStatus is ForecastOutcomeStatus.Available or ForecastOutcomeStatus.RetrospectiveValue),
                groupRecords.Count(record => record.OutcomeStatus == ForecastOutcomeStatus.Missing),
                groupRecords.Count(record => record.OutcomeStatus == ForecastOutcomeStatus.NotYetAvailable),
                groupRecords.Count(record => record.OutcomeStatus == ForecastOutcomeStatus.AvailabilityUnknown),
                groupRecords.Count(record => record.OutcomeStatus is ForecastOutcomeStatus.InvalidAdjustedClose or ForecastOutcomeStatus.IncompatibleAdjustmentPolicy),
                scoreableRecords.Length,
                groupRecords.Count(record => record.Disposition == ForecastEvaluationDisposition.ExcludedFromEvaluationWindow),
                groupRecords.Count(record => record.DirectionallyCorrect.HasValue),
                matched.Count));
        }

        return aggregates.ToImmutable();
    }

    private static ForecastMetricResult CreateMetricResult(
        ForecastMetric metric,
        ForecastEvaluationSpecification specification,
        ImmutableArray<ForecastEvaluationRecord> groupRecords,
        ImmutableArray<ForecastEvaluationRecord> scoreableRecords,
        ForecastMetricResult relativeMae,
        bool notCalculatedByPolicy,
        ImmutableArray<ForecastEvaluationDiagnostic>.Builder diagnostics)
    {
        int denominator = metric switch
        {
            ForecastMetric.MeanAbsoluteError or ForecastMetric.RootMeanSquaredError => scoreableRecords.Length,
            ForecastMetric.DirectionalAccuracy => groupRecords.Count(record => record.DirectionallyCorrect.HasValue),
            ForecastMetric.RelativeMaeVsNaive => relativeMae.Denominator,
            _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, "Unsupported forecast metric.")
        };

        if (!specification.Metrics.Contains(metric))
        {
            return new ForecastMetricResult(metric, ForecastMetricCalculationStatus.NotSelected, null, null, null, denominator);
        }

        if (notCalculatedByPolicy)
        {
            return new ForecastMetricResult(metric, ForecastMetricCalculationStatus.NotCalculatedPolicyRejected, null, null, null, denominator);
        }

        if (metric == ForecastMetric.RelativeMaeVsNaive)
        {
            return relativeMae;
        }

        if (denominator == 0)
        {
            return new ForecastMetricResult(metric, ForecastMetricCalculationStatus.UndefinedEmptyCohort, null, null, metric == ForecastMetric.DirectionalAccuracy ? 0 : null, 0);
        }

        try
        {
            return metric switch
            {
                ForecastMetric.MeanAbsoluteError => CreateMaeResult(scoreableRecords, diagnostics),
                ForecastMetric.RootMeanSquaredError => CreateRmseResult(scoreableRecords),
                ForecastMetric.DirectionalAccuracy => CreateDirectionalAccuracyResult(groupRecords),
                _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, "Unsupported forecast metric.")
            };
        }
        catch (OverflowException)
        {
            diagnostics.Add(new ForecastEvaluationDiagnostic(
                MetricNumericalFailureCode,
                $"Metric {metric} could not be calculated because its numeric representation overflowed."));
            return new ForecastMetricResult(metric, ForecastMetricCalculationStatus.NumericalFailure, null, null, null, denominator);
        }
    }

    private static ForecastMetricResult CreateRelativeMaeResult(
        ForecastEvaluationSpecification specification,
        bool naiveBaselineAvailable,
        int matchedCount,
        MaeCalculation modelMae,
        MaeCalculation naiveMae,
        bool notCalculatedByPolicy,
        ImmutableArray<ForecastEvaluationDiagnostic>.Builder diagnostics)
    {
        if (!specification.Metrics.Contains(ForecastMetric.RelativeMaeVsNaive))
        {
            return new ForecastMetricResult(ForecastMetric.RelativeMaeVsNaive, ForecastMetricCalculationStatus.NotSelected, null, null, null, matchedCount);
        }

        if (notCalculatedByPolicy)
        {
            return new ForecastMetricResult(ForecastMetric.RelativeMaeVsNaive, ForecastMetricCalculationStatus.NotCalculatedPolicyRejected, null, null, null, matchedCount);
        }

        if (!naiveBaselineAvailable)
        {
            return new ForecastMetricResult(ForecastMetric.RelativeMaeVsNaive, ForecastMetricCalculationStatus.UnavailableNaiveBaseline, null, null, null, 0);
        }

        if (matchedCount == 0)
        {
            return new ForecastMetricResult(ForecastMetric.RelativeMaeVsNaive, ForecastMetricCalculationStatus.UndefinedEmptyCohort, null, null, null, 0);
        }

        if (modelMae.IsNumericalFailure || naiveMae.IsNumericalFailure
            || !modelMae.Mean.HasValue || !naiveMae.Mean.HasValue)
        {
            diagnostics.Add(new ForecastEvaluationDiagnostic(
                MetricNumericalFailureCode,
                "Relative MAE could not be calculated because a matched-cohort MAE is outside its supported numeric representation."));
            return new ForecastMetricResult(ForecastMetric.RelativeMaeVsNaive, ForecastMetricCalculationStatus.NumericalFailure, null, null, null, matchedCount);
        }

        if (naiveMae.IsAllErrorsExactlyZero)
        {
            return new ForecastMetricResult(ForecastMetric.RelativeMaeVsNaive, ForecastMetricCalculationStatus.UndefinedZeroNaiveMae, null, null, null, matchedCount);
        }

        if (naiveMae.Mean.Value <= 0)
        {
            diagnostics.Add(new ForecastEvaluationDiagnostic(
                MetricNumericalFailureCode,
                "Naive matched-cohort MAE is positive but its calculated denominator is not positive."));
            return new ForecastMetricResult(ForecastMetric.RelativeMaeVsNaive, ForecastMetricCalculationStatus.NumericalFailure, null, null, null, matchedCount);
        }

        double relativeMae = modelMae.Mean.Value / naiveMae.Mean.Value;
        if (!double.IsFinite(relativeMae))
        {
            diagnostics.Add(new ForecastEvaluationDiagnostic(
                MetricNumericalFailureCode,
                "Relative MAE is outside the finite double range for the matched cohort."));
            return new ForecastMetricResult(ForecastMetric.RelativeMaeVsNaive, ForecastMetricCalculationStatus.NumericalFailure, null, null, null, matchedCount);
        }

        return new ForecastMetricResult(ForecastMetric.RelativeMaeVsNaive, ForecastMetricCalculationStatus.Calculated, relativeMae, null, null, matchedCount);
    }

    private static ForecastMetricResult CreateMaeResult(
        ImmutableArray<ForecastEvaluationRecord> rows,
        ImmutableArray<ForecastEvaluationDiagnostic>.Builder diagnostics)
    {
        MaeCalculation mae = CalculateMae(rows.Select(row => row.AbsoluteError!.Value).ToArray());
        if (mae.IsNumericalFailure || !mae.Mean.HasValue)
        {
            diagnostics.Add(new ForecastEvaluationDiagnostic(
                MetricNumericalFailureCode,
                "MAE is outside its supported numeric representation."));
            return new ForecastMetricResult(
                ForecastMetric.MeanAbsoluteError,
                ForecastMetricCalculationStatus.NumericalFailure,
                null,
                null,
                null,
                rows.Length);
        }

        return new ForecastMetricResult(
            ForecastMetric.MeanAbsoluteError,
            ForecastMetricCalculationStatus.Calculated,
            mae.Mean.Value,
            mae.DecimalMean,
            null,
            rows.Length);
    }

    private static ForecastMetricResult CreateRmseResult(ImmutableArray<ForecastEvaluationRecord> rows)
    {
        double scale = 0;
        double scaledSquares = 1;
        foreach (ForecastEvaluationRecord row in rows)
        {
            double error = decimal.ToDouble(row.AbsoluteError!.Value);
            if (error == 0)
            {
                continue;
            }

            if (scale < error)
            {
                double ratio = scale / error;
                scaledSquares = 1 + (scaledSquares * ratio * ratio);
                scale = error;
            }
            else
            {
                double ratio = error / scale;
                scaledSquares += ratio * ratio;
            }
        }

        double rmse = scale == 0 ? 0 : scale * Math.Sqrt(scaledSquares / rows.Length);
        if (!double.IsFinite(rmse))
        {
            throw new OverflowException("RMSE is not finite.");
        }

        return new ForecastMetricResult(
            ForecastMetric.RootMeanSquaredError,
            ForecastMetricCalculationStatus.Calculated,
            rmse,
            null,
            null,
            rows.Length);
    }

    private static ForecastMetricResult CreateDirectionalAccuracyResult(ImmutableArray<ForecastEvaluationRecord> rows)
    {
        int numerator = rows.Count(row => row.DirectionallyCorrect == true);
        int denominator = rows.Count(row => row.DirectionallyCorrect.HasValue);
        if (denominator == 0)
        {
            return new ForecastMetricResult(ForecastMetric.DirectionalAccuracy, ForecastMetricCalculationStatus.UndefinedEmptyCohort, null, null, 0, 0);
        }

        double accuracy = numerator / (double)denominator;
        return new ForecastMetricResult(ForecastMetric.DirectionalAccuracy, ForecastMetricCalculationStatus.Calculated, accuracy, null, numerator, denominator);
    }

    private static int CountPairedFailures(
        ImmutableArray<ForecastEvaluationRecord> modelRows,
        ImmutableArray<ForecastEvaluationRecord> naiveRows,
        bool isModelFailure)
    {
        ImmutableArray<ForecastEvaluationRecord> primary = isModelFailure ? modelRows : naiveRows;
        ImmutableArray<ForecastEvaluationRecord> counterpart = isModelFailure ? naiveRows : modelRows;
        Dictionary<ForecastCohortKey, ForecastEvaluationRecord> counterpartByKey = counterpart
            .ToDictionary(record => ForecastCohortKey.From(record.Identity));
        return primary.Count(row => row.ForecastStatus != ForecastStatus.Success
            && counterpartByKey.TryGetValue(ForecastCohortKey.From(row.Identity), out ForecastEvaluationRecord? other)
            && other.IsScoreable);
    }

    private static MaeCalculation CalculateMae(decimal[] errors)
    {
        if (errors.Length == 0)
        {
            return MaeCalculation.Empty;
        }

        bool allErrorsExactlyZero = errors.All(error => error == 0m);
        if (allErrorsExactlyZero)
        {
            return new MaeCalculation(false, true, 0d, 0m, false);
        }

        double sum = 0;
        double compensation = 0;
        decimal decimalMean = 0;
        bool decimalMeanAvailable = true;
        for (int index = 0; index < errors.Length; index++)
        {
            decimal error = errors[index];
            if (error < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(errors), "Absolute errors must be nonnegative.");
            }

            double value = decimal.ToDouble(error);
            double next = sum + value;
            if (!double.IsFinite(next))
            {
                return MaeCalculation.NumericalFailure;
            }

            compensation += sum >= value
                ? (sum - next) + value
                : (value - next) + sum;
            sum = next;

            if (decimalMeanAvailable)
            {
                try
                {
                    decimal difference = error - decimalMean;
                    decimal increment = difference / (index + 1);
                    decimal nextMean = decimalMean + increment;
                    if (increment * (index + 1) != difference || nextMean - decimalMean != increment)
                    {
                        decimalMeanAvailable = false;
                    }
                    else
                    {
                        decimalMean = nextMean;
                    }
                }
                catch (OverflowException)
                {
                    decimalMeanAvailable = false;
                }
            }
        }

        double mean = (sum + compensation) / errors.Length;
        if (!double.IsFinite(mean) || mean <= 0)
        {
            return MaeCalculation.NumericalFailure;
        }

        decimal? decimalMeanValue = decimalMeanAvailable && decimalMean > 0
            ? decimalMean
            : null;
        return new MaeCalculation(false, false, mean, decimalMeanValue, false);
    }

    private static AggregateKey? FindNaiveIdentity(
        IReadOnlyDictionary<AggregateKey, ImmutableArray<ForecastEvaluationRecord>> groups,
        AggregateKey modelKey)
    {
        foreach (AggregateKey candidate in groups.Keys)
        {
            if (string.Equals(candidate.InstrumentId, modelKey.InstrumentId, StringComparison.Ordinal)
                && string.Equals(candidate.ModelIdentifier, NaiveModelIdentity.ModelIdentifier, StringComparison.Ordinal)
                && string.Equals(candidate.ModelVersion, NaiveModelIdentity.ModelVersion, StringComparison.Ordinal)
                && candidate.ImplementationMetadata is null
                && string.Equals(candidate.ModelConfiguration, EmptyConfiguration, StringComparison.Ordinal)
                && candidate.HorizonTradingDays == modelKey.HorizonTradingDays)
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool IsNaiveBaselineAggregate(ForecastEvaluationAggregate aggregate) =>
        aggregate.ModelIdentity.Equals(NaiveModelIdentity)
        && string.Equals(aggregate.ModelConfiguration.CanonicalJson, EmptyConfiguration, StringComparison.Ordinal);

    private readonly record struct MaeCalculation(
        bool IsEmpty,
        bool IsAllErrorsExactlyZero,
        double? Mean,
        decimal? DecimalMean,
        bool IsNumericalFailure)
    {
        public static MaeCalculation Empty { get; } = new(true, false, null, null, false);

        public static MaeCalculation NumericalFailure { get; } = new(false, false, null, null, true);
    }

    private static ForecastPriceDirection GetDirection(int comparison) => comparison switch
    {
        < 0 => ForecastPriceDirection.Down,
        0 => ForecastPriceDirection.Flat,
        > 0 => ForecastPriceDirection.Up
    };

    private static bool? GetDirectionalCorrectness(
        ForecastPriceDirection predicted,
        ForecastPriceDirection observed,
        DirectionalAccuracyTiePolicy tiePolicy)
    {
        bool hasFlatDirection = predicted == ForecastPriceDirection.Flat || observed == ForecastPriceDirection.Flat;
        if (tiePolicy == DirectionalAccuracyTiePolicy.ExcludeFromDenominator && hasFlatDirection)
        {
            return null;
        }

        return tiePolicy switch
        {
            DirectionalAccuracyTiePolicy.CountAsIncorrect => !hasFlatDirection && predicted == observed,
            DirectionalAccuracyTiePolicy.CountAsCorrectOnlyWhenBothFlat => predicted == observed,
            DirectionalAccuracyTiePolicy.ExcludeFromDenominator => predicted == observed,
            _ => throw new ArgumentOutOfRangeException(nameof(tiePolicy), tiePolicy, "Unsupported directional tie policy.")
        };
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value == default || value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Evaluation-as-of timestamp must be non-default UTC.", parameterName);
        }
    }

    private readonly record struct AggregateKey(
        string InstrumentId,
        string ModelIdentifier,
        string ModelVersion,
        string? ImplementationMetadata,
        string ModelConfiguration,
        int HorizonTradingDays)
    {
        public static AggregateKey From(ForecastEvaluationIdentity identity) => new(
            identity.InstrumentId,
            identity.ModelIdentity.ModelIdentifier,
            identity.ModelIdentity.ModelVersion,
            identity.ModelIdentity.ImplementationMetadata?.CanonicalJson,
            identity.ModelConfiguration.CanonicalJson,
            identity.HorizonTradingDays);
    }

    private readonly record struct ForecastCohortKey(
        string InstrumentId,
        DateOnly OriginSession,
        DateTimeOffset? OriginInformationCutoffUtc,
        DateOnly TargetSession,
        int HorizonTradingDays)
    {
        public static ForecastCohortKey From(ForecastEvaluationIdentity identity) => new(
            identity.InstrumentId,
            identity.OriginSession,
            identity.OriginInformationCutoffUtc,
            identity.TargetSession,
            identity.HorizonTradingDays);
    }

    private sealed class ForecastIdentityComparer : IComparer<ForecastEvaluationIdentity>
    {
        public static ForecastIdentityComparer Instance { get; } = new();

        public int Compare(ForecastEvaluationIdentity? left, ForecastEvaluationIdentity? right)
        {
            if (ReferenceEquals(left, right))
            {
                return 0;
            }

            if (left is null)
            {
                return -1;
            }

            if (right is null)
            {
                return 1;
            }

            int comparison = StringComparer.Ordinal.Compare(left.InstrumentId, right.InstrumentId);
            comparison = comparison != 0 ? comparison : StringComparer.Ordinal.Compare(left.ModelIdentity.ModelIdentifier, right.ModelIdentity.ModelIdentifier);
            comparison = comparison != 0 ? comparison : StringComparer.Ordinal.Compare(left.ModelIdentity.ModelVersion, right.ModelIdentity.ModelVersion);
            comparison = comparison != 0
                ? comparison
                : StringComparer.Ordinal.Compare(left.ModelIdentity.ImplementationMetadata?.CanonicalJson, right.ModelIdentity.ImplementationMetadata?.CanonicalJson);
            comparison = comparison != 0 ? comparison : StringComparer.Ordinal.Compare(left.ModelConfiguration.CanonicalJson, right.ModelConfiguration.CanonicalJson);
            comparison = comparison != 0 ? comparison : left.OriginSession.CompareTo(right.OriginSession);
            comparison = comparison != 0 ? Nullable.Compare(left.OriginInformationCutoffUtc, right.OriginInformationCutoffUtc) : comparison;
            comparison = comparison != 0 ? left.TargetSession.CompareTo(right.TargetSession) : comparison;
            return comparison != 0 ? left.HorizonTradingDays.CompareTo(right.HorizonTradingDays) : comparison;
        }
    }

    private sealed class AggregateKeyComparer : IComparer<AggregateKey>
    {
        public static AggregateKeyComparer Instance { get; } = new();

        public int Compare(AggregateKey left, AggregateKey right)
        {
            int comparison = StringComparer.Ordinal.Compare(left.InstrumentId, right.InstrumentId);
            comparison = comparison != 0 ? comparison : StringComparer.Ordinal.Compare(left.ModelIdentifier, right.ModelIdentifier);
            comparison = comparison != 0 ? comparison : StringComparer.Ordinal.Compare(left.ModelVersion, right.ModelVersion);
            comparison = comparison != 0 ? comparison : StringComparer.Ordinal.Compare(left.ImplementationMetadata, right.ImplementationMetadata);
            comparison = comparison != 0 ? comparison : StringComparer.Ordinal.Compare(left.ModelConfiguration, right.ModelConfiguration);
            return comparison != 0 ? left.HorizonTradingDays.CompareTo(right.HorizonTradingDays) : comparison;
        }
    }
}