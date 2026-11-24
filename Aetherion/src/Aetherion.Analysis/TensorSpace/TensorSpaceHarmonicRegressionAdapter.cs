using System.Collections.Immutable;
using System.Globalization;
using Aetherion.Analysis.Contracts;
using TensorSpace.Core.Data;
using TensorSpace.Core.Diagnostics;
using TensorSpace.Core.Execution;
using TensorSpace.Core.Metadata;
using TensorSpace.SignalProcessing.Harmonic;

namespace Aetherion.Analysis.TensorSpace;

public sealed class TensorSpaceHarmonicRegressionAdapter : IHarmonicRegressionAdapter
{
    public const string SampleIntervalUnit = HarmonicRegressionResourcePolicy.SampleIntervalUnit;
    public const int MaximumTrainingObservations = HarmonicRegressionResourcePolicy.MaximumTrainingObservations;
    public const int MaximumEvaluationCoordinates = HarmonicRegressionResourcePolicy.MaximumEvaluationCoordinates;
    public const int MaximumIterations = HarmonicRegressionResourcePolicy.MaximumIterations;
    public const int MaximumMemoryMegabytes = HarmonicRegressionResourcePolicy.MaximumMemoryMegabytes;

    private const string ResourceLimitCode = "aetherion.analysis.harmonic.resource_limit";
    private const string InvalidInputCode = "aetherion.analysis.harmonic.invalid_input";
    private const string NonFiniteInputCode = "aetherion.analysis.harmonic.non_finite_input";
    private const string InvalidCoordinateCode = "aetherion.analysis.harmonic.invalid_coordinate";
    private const string ConditionNumberExceededCode = "aetherion.analysis.harmonic.condition_number_exceeded";
    private const string NonFiniteOutputCode = "aetherion.analysis.harmonic.non_finite_output";

    private readonly HarmonicRegressor regressor;
    private readonly HarmonicModelEvaluator evaluator;

    public TensorSpaceHarmonicRegressionAdapter()
        : this(new HarmonicRegressor(), new HarmonicModelEvaluator())
    {
    }

    public TensorSpaceHarmonicRegressionAdapter(HarmonicRegressor regressor, HarmonicModelEvaluator evaluator)
    {
        ArgumentNullException.ThrowIfNull(regressor);
        ArgumentNullException.ThrowIfNull(evaluator);
        this.regressor = regressor;
        this.evaluator = evaluator;
    }

    public static HarmonicRegressionEngineMetadata EngineMetadata { get; } = CreateEngineMetadata();

    public HarmonicRegressionOutcome FitAndEvaluate(
        IReadOnlyList<double> observations,
        IReadOnlyList<double> evaluationCoordinates,
        string valueUnit,
        HarmonicRegressionOptions options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(observations);
        ArgumentNullException.ThrowIfNull(evaluationCoordinates);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(valueUnit);
        cancellationToken.ThrowIfCancellationRequested();

        if (observations.Count == 0 || evaluationCoordinates.Count == 0)
        {
            return HarmonicRegressionOutcome.FitFailure(
                HarmonicRegressionFailureKind.InvalidInput,
                InvalidInputCode,
                "At least one training observation and one evaluation coordinate are required.");
        }

        if (observations.Count > MaximumTrainingObservations || evaluationCoordinates.Count > MaximumEvaluationCoordinates)
        {
            return HarmonicRegressionOutcome.FitFailure(
                HarmonicRegressionFailureKind.NumericalFailure,
                ResourceLimitCode,
                $"The fixed adapter resource policy permits at most {MaximumTrainingObservations.ToString(CultureInfo.InvariantCulture)} training observations and "
                + $"{MaximumEvaluationCoordinates.ToString(CultureInfo.InvariantCulture)} evaluation coordinates.");
        }

        double[] copiedObservations = new double[observations.Count];
        for (int index = 0; index < copiedObservations.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            double value = observations[index];
            if (!double.IsFinite(value))
            {
                return HarmonicRegressionOutcome.FitFailure(
                    HarmonicRegressionFailureKind.InvalidInput,
                    NonFiniteInputCode,
                    $"Training value at index {index.ToString(CultureInfo.InvariantCulture)} is not finite.");
            }

            copiedObservations[index] = value;
        }

        double[] copiedCoordinates = new double[evaluationCoordinates.Count];
        for (int index = 0; index < copiedCoordinates.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            copiedCoordinates[index] = evaluationCoordinates[index];
        }

        SampledSeries sampledSeries = new(
            copiedObservations,
            TimeAxis.CreateUniform(copiedObservations.Length, 1, SampleIntervalUnit),
            valueUnit.Trim());
        HarmonicFitOptions fitOptions = new(
            [options.FrequencyCyclesPerSample],
            options.IncludeLinearTrend,
            IllConditioningPolicy.Reject);
        NumericContext context = new(
            relativeTolerance: options.RelativeTolerance,
            absoluteTolerance: options.AbsoluteTolerance,
            budget: new NumericBudget(MaximumIterations, MaximumMemoryMegabytes, maxWallClockTime: null),
            cancellationToken: cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        NumericResult<HarmonicFitResult> fit = regressor.Fit(sampledSeries, fitOptions, context);
        cancellationToken.ThrowIfCancellationRequested();
        if (!fit.IsSuccess)
        {
            return HarmonicRegressionOutcome.FitFailure(
                string.Equals(fit.ErrorCode, HarmonicFitErrorCodes.InsufficientSamples, StringComparison.Ordinal)
                    ? HarmonicRegressionFailureKind.InsufficientHistory
                    : HarmonicRegressionFailureKind.NumericalFailure,
                fit.ErrorCode,
                fit.ErrorMessage,
                diagnostics: ConvertWarnings(fit.Warnings));
        }

        HarmonicFitDiagnostics fitDiagnostics = fit.Value.Diagnostics;
        HarmonicRegressionFitMetadata fitMetadata = new(
            EngineMetadata,
            fitDiagnostics.SampleCount,
            fitDiagnostics.ParameterCount,
            fitDiagnostics.NumericalRank,
            fitDiagnostics.RankTolerance,
            fitDiagnostics.ConditionNumber,
            fitDiagnostics.SampleInterval,
            fitDiagnostics.SampleIntervalUnit,
            fitDiagnostics.SolverName,
            fitDiagnostics.SolverVersion);
        ImmutableArray<HarmonicRegressionDiagnostic> fitWarnings = ConvertWarnings(fit.Warnings);
        if (fitDiagnostics.ConditionNumber > options.MaximumConditionNumber)
        {
            string conditionNumber = fitDiagnostics.ConditionNumber.ToString("R", CultureInfo.InvariantCulture);
            string maximumConditionNumber = options.MaximumConditionNumber.ToString("R", CultureInfo.InvariantCulture);
            return HarmonicRegressionOutcome.FitFailure(
                HarmonicRegressionFailureKind.NumericalFailure,
                ConditionNumberExceededCode,
                $"Observed condition number {conditionNumber} exceeds the configured maximum {maximumConditionNumber}.",
                fitMetadata,
                fitWarnings.Add(new HarmonicRegressionDiagnostic(
                    ConditionNumberExceededCode,
                    $"Observed condition number {conditionNumber} exceeds the configured maximum {maximumConditionNumber}.")));
        }

        cancellationToken.ThrowIfCancellationRequested();
        HarmonicModelSnapshot model = fit.Value.ToModelSnapshot();
        ImmutableArray<HarmonicEvaluationOutcome>.Builder evaluations = ImmutableArray.CreateBuilder<HarmonicEvaluationOutcome>(copiedCoordinates.Length);
        HarmonicEvaluationOptions evaluationOptions = new(allowExtrapolation: true);
        for (int index = 0; index < copiedCoordinates.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            double coordinate = copiedCoordinates[index];
            if (!double.IsFinite(coordinate))
            {
                evaluations.Add(HarmonicEvaluationOutcome.Failure(
                    InvalidCoordinateCode,
                    $"Evaluation coordinate at index {index.ToString(CultureInfo.InvariantCulture)} is not finite."));
                continue;
            }

            NumericResult<HarmonicEvaluationResult> evaluation = evaluator.EvaluateMany(
                model,
                [coordinate],
                context,
                evaluationOptions);
            cancellationToken.ThrowIfCancellationRequested();
            if (!evaluation.IsSuccess)
            {
                evaluations.Add(HarmonicEvaluationOutcome.Failure(
                    evaluation.ErrorCode,
                    evaluation.ErrorMessage,
                    ConvertWarnings(evaluation.Warnings)));
                continue;
            }

            if (evaluation.Value.Values.Length != 1 || !double.IsFinite(evaluation.Value.Values[0]))
            {
                evaluations.Add(HarmonicEvaluationOutcome.Failure(
                    NonFiniteOutputCode,
                    $"Evaluation at coordinate {coordinate.ToString("R", CultureInfo.InvariantCulture)} did not produce one finite value."));
                continue;
            }

            evaluations.Add(HarmonicEvaluationOutcome.Success(
                evaluation.Value.Values[0],
                ConvertWarnings(evaluation.Warnings)));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return HarmonicRegressionOutcome.FitSuccess(fitMetadata, evaluations.ToImmutable(), fitWarnings);
    }

    private static HarmonicRegressionEngineMetadata CreateEngineMetadata()
    {
        AlgorithmDescriptor descriptor = HarmonicRegressor.AlgorithmDescriptor;
        return new HarmonicRegressionEngineMetadata(
            descriptor.Id,
            descriptor.Version.ToString(),
            TensorSpaceIntegrationInfo.SignalProcessingPackageVersion.ToString(),
            descriptor.OptionsSchemaVersion,
            descriptor.OutputSchemaVersion);
    }

    private static ImmutableArray<HarmonicRegressionDiagnostic> ConvertWarnings(IEnumerable<NumericWarning> warnings) =>
        warnings
            .Select(warning => new HarmonicRegressionDiagnostic(warning.Code, warning.Message))
            .ToImmutableArray();
}