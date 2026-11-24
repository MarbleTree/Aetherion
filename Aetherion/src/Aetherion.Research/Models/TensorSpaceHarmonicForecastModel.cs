using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using Aetherion.Analysis.Contracts;
using Aetherion.Analysis.TensorSpace;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;

namespace Aetherion.Research.Models;

public sealed class TensorSpaceHarmonicForecastModel : IForecastModel
{
    public const string ModelIdentifier = "tensorspace.harmonic";
    public const string ModelVersion = "1.0";

    private const string MissingSessionSequenceCode = "tensorspace.harmonic.session_sequence_required";
    private const string NonContiguousHistoryCode = "tensorspace.harmonic.non_contiguous_sessions";
    private const string InsufficientHistoryCode = "tensorspace.harmonic.insufficient_history";
    private const string InvalidAdjustedCloseCode = "tensorspace.harmonic.invalid_adjusted_close";
    private const string DecimalConversionCode = "tensorspace.harmonic.decimal_to_double_failed";
    private const string ResourceLimitCode = "tensorspace.harmonic.resource_limit";
    private const string FitFailureCodePrefix = "tensorspace.harmonic.fit.";
    private const string EvaluationFailureCodePrefix = "tensorspace.harmonic.evaluation.";
    private const string NonFinitePredictionCode = "tensorspace.harmonic.non_finite_prediction";
    private const string NonpositivePredictionCode = "tensorspace.harmonic.nonpositive_prediction";
    private const string DecimalOverflowCode = "tensorspace.harmonic.decimal_overflow";
    private const string DecimalUnderflowCode = "tensorspace.harmonic.decimal_underflow";
    private const string ExecutionProfileCode = "tensorspace.harmonic.execution_profile";
    private const string FitMetadataCode = "tensorspace.harmonic.fit_metadata";

    private static readonly ForecastModelIdentity modelIdentity = CreateIdentity();

    private readonly IHarmonicRegressionAdapter adapter;

    public TensorSpaceHarmonicForecastModel()
        : this(new TensorSpaceHarmonicRegressionAdapter())
    {
    }

    public TensorSpaceHarmonicForecastModel(IHarmonicRegressionAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        this.adapter = adapter;
    }

    public ForecastModelIdentity Identity => modelIdentity;

    public Task<ForecastModelResult> ForecastAsync(ForecastModelRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        TensorSpaceHarmonicForecastConfiguration configuration =
            TensorSpaceHarmonicForecastConfiguration.Parse(request.ModelConfiguration);
        ForecastDiagnostic profile = CreateExecutionProfile(request, configuration);

        TrainingSessionSequence? sessionSequence = request.TrainingSessionSequence;
        if (sessionSequence is null)
        {
            return Task.FromResult(CreateFailureResult(
                request,
                ForecastStatus.InvalidInput,
                MissingSessionSequenceCode,
                "A calendar-validated training-session sequence is required for harmonic sample indexing.",
                [profile],
                cancellationToken));
        }

        if (!sessionSequence.MatchesObservations(request.TrainingObservations, cancellationToken))
        {
            return Task.FromResult(CreateFailureResult(
                request,
                ForecastStatus.InvalidInput,
                NonContiguousHistoryCode,
                "Training observations must exactly match every expected trading session; missing sessions are not imputed.",
                [profile],
                cancellationToken));
        }

        if (request.TrainingObservations.Length < configuration.MinimumObservations)
        {
            return Task.FromResult(CreateFailureResult(
                request,
                ForecastStatus.InsufficientHistory,
                InsufficientHistoryCode,
                $"Harmonic fitting requires {configuration.MinimumObservations.ToString(CultureInfo.InvariantCulture)} eligible observations; received {request.TrainingObservations.Length.ToString(CultureInfo.InvariantCulture)}.",
                [profile],
                cancellationToken));
        }

        if (request.TrainingObservations.Length > HarmonicRegressionResourcePolicy.MaximumTrainingObservations
            || request.Targets.Length > HarmonicRegressionResourcePolicy.MaximumEvaluationCoordinates)
        {
            return Task.FromResult(CreateFailureResult(
                request,
                ForecastStatus.NumericalFailure,
                ResourceLimitCode,
                "The request exceeds the fixed TensorSpace harmonic resource policy.",
                [profile],
                cancellationToken));
        }

        double[] adjustedCloses = new double[request.TrainingObservations.Length];
        for (int index = 0; index < adjustedCloses.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            decimal? adjustedClose = request.TrainingObservations[index].Bar.AdjustedClose;
            if (!adjustedClose.HasValue || adjustedClose.Value <= 0)
            {
                return Task.FromResult(CreateFailureResult(
                    request,
                    ForecastStatus.InvalidInput,
                    InvalidAdjustedCloseCode,
                    $"Training observation {index.ToString(CultureInfo.InvariantCulture)} has no positive adjusted close.",
                    [profile],
                    cancellationToken));
            }

            double converted = decimal.ToDouble(adjustedClose.Value);
            if (!double.IsFinite(converted) || converted <= 0)
            {
                return Task.FromResult(CreateFailureResult(
                    request,
                    ForecastStatus.NumericalFailure,
                    DecimalConversionCode,
                    $"Adjusted close at observation {index.ToString(CultureInfo.InvariantCulture)} cannot be represented as a positive finite double.",
                    [profile],
                    cancellationToken));
            }

            adjustedCloses[index] = converted;
        }

        double lastSampleIndex = adjustedCloses.Length - 1d;
        double[] evaluationCoordinates = new double[request.Targets.Length];
        for (int index = 0; index < evaluationCoordinates.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            evaluationCoordinates[index] = lastSampleIndex + request.Targets[index].Horizon.TradingDays;
        }

        HarmonicRegressionOptions adapterOptions = new(
            configuration.FrequencyCyclesPerSession,
            configuration.IncludeLinearTrend,
            configuration.MaximumConditionNumber,
            configuration.RelativeTolerance,
            configuration.AbsoluteTolerance);
        HarmonicRegressionOutcome fit = adapter.FitAndEvaluate(
            adjustedCloses,
            evaluationCoordinates,
            $"{request.Instrument.Currency}/adjusted-close",
            adapterOptions,
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        if (!fit.IsFitSuccessful)
        {
            ForecastStatus fitStatus = fit.FailureKind switch
            {
                HarmonicRegressionFailureKind.InvalidInput => ForecastStatus.InvalidInput,
                HarmonicRegressionFailureKind.InsufficientHistory => ForecastStatus.InsufficientHistory,
                HarmonicRegressionFailureKind.NumericalFailure => ForecastStatus.NumericalFailure,
                _ => throw new InvalidOperationException("The harmonic adapter returned an unsupported failure kind.")
            };
            List<ForecastDiagnostic> fitDiagnostics = [profile];
            fitDiagnostics.AddRange(ConvertDiagnostics(fit.Diagnostics));
            fitDiagnostics.Add(new ForecastDiagnostic(
                FitFailureCodePrefix + fit.ErrorCode,
                fit.ErrorMessage ?? "The harmonic adapter returned a fit failure without a message."));
            if (fit.FitMetadata is not null)
            {
                fitDiagnostics.Add(CreateFitMetadataDiagnostic(fit.FitMetadata));
            }

            return Task.FromResult(CreateFailureResult(
                request,
                fitStatus,
                fitDiagnostics.ToImmutableArray(),
                cancellationToken));
        }

        if (fit.FitMetadata is null || fit.Evaluations.Length != request.Targets.Length)
        {
            throw new InvalidOperationException("The harmonic adapter returned inconsistent fit metadata or evaluation count.");
        }

        ForecastDiagnostic fitMetadata = CreateFitMetadataDiagnostic(fit.FitMetadata);
        ImmutableArray<ForecastDiagnostic> fitWarnings = ConvertDiagnostics(fit.Diagnostics);
        ImmutableArray<ForecastHorizonResult>.Builder forecasts = ImmutableArray.CreateBuilder<ForecastHorizonResult>(request.Targets.Length);
        for (int index = 0; index < request.Targets.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ForecastTarget target = request.Targets[index];
            HarmonicEvaluationOutcome evaluation = fit.Evaluations[index];
            List<ForecastDiagnostic> diagnostics = [profile, fitMetadata, .. fitWarnings];
            diagnostics.AddRange(ConvertDiagnostics(evaluation.Diagnostics));
            if (!evaluation.IsSuccess)
            {
                diagnostics.Add(new ForecastDiagnostic(
                    EvaluationFailureCodePrefix + evaluation.ErrorCode,
                    evaluation.ErrorMessage ?? "The harmonic adapter returned an evaluation failure without a message."));
                forecasts.Add(new ForecastHorizonResult(
                    target.Horizon,
                    target.TargetSession,
                    ForecastStatus.NumericalFailure,
                    diagnostics: diagnostics));
                continue;
            }

            if (!TryConvertPrediction(evaluation.Value!.Value, out decimal prediction, out string failureCode, out string failureMessage))
            {
                diagnostics.Add(new ForecastDiagnostic(failureCode, failureMessage));
                forecasts.Add(new ForecastHorizonResult(
                    target.Horizon,
                    target.TargetSession,
                    ForecastStatus.NumericalFailure,
                    diagnostics: diagnostics));
                continue;
            }

            forecasts.Add(new ForecastHorizonResult(
                target.Horizon,
                target.TargetSession,
                ForecastStatus.Success,
                prediction,
                diagnostics));
        }

        ForecastModelResult result = new(
            Identity,
            request.Instrument,
            request.OriginSession,
            request.OriginInformationCutoffUtc,
            forecasts.ToImmutable());
        result.ValidateFor(request, Identity);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(result);
    }

    private static ForecastModelIdentity CreateIdentity()
    {
        HarmonicRegressionEngineMetadata metadata = TensorSpaceHarmonicRegressionAdapter.EngineMetadata;
        string implementationMetadata = "{"
            + $"\"algorithmIdentifier\":{JsonSerializer.Serialize(metadata.AlgorithmIdentifier)},"
            + $"\"algorithmVersion\":{JsonSerializer.Serialize(metadata.AlgorithmVersion)},"
            + $"\"extrapolationEnabled\":true,"
            + "\"illConditioningPolicy\":\"Reject\","
            + $"\"maximumEvaluationCoordinates\":{HarmonicRegressionResourcePolicy.MaximumEvaluationCoordinates.ToString(CultureInfo.InvariantCulture)},"
            + $"\"maximumIterations\":{HarmonicRegressionResourcePolicy.MaximumIterations.ToString(CultureInfo.InvariantCulture)},"
            + $"\"maximumMemoryMegabytes\":{HarmonicRegressionResourcePolicy.MaximumMemoryMegabytes.ToString(CultureInfo.InvariantCulture)},"
            + $"\"maximumTrainingObservations\":{HarmonicRegressionResourcePolicy.MaximumTrainingObservations.ToString(CultureInfo.InvariantCulture)},"
            + $"\"optionsSchemaVersion\":{JsonSerializer.Serialize(metadata.OptionsSchemaVersion)},"
            + $"\"outputSchemaVersion\":{JsonSerializer.Serialize(metadata.OutputSchemaVersion)},"
            + $"\"packageVersion\":{JsonSerializer.Serialize(metadata.PackageVersion)},"
            + $"\"sampleIntervalUnit\":{JsonSerializer.Serialize(HarmonicRegressionResourcePolicy.SampleIntervalUnit)},"
            + "\"wallClockLimit\":null}";
        return new ForecastModelIdentity(
            ModelIdentifier,
            ModelVersion,
            new CanonicalJsonConfiguration(implementationMetadata));
    }

    private static ForecastDiagnostic CreateExecutionProfile(
        ForecastModelRequest request,
        TensorSpaceHarmonicForecastConfiguration configuration) =>
        new(
            ExecutionProfileCode,
            $"configuration={request.ModelConfiguration.CanonicalJson}; sampleCount={request.TrainingObservations.Length.ToString(CultureInfo.InvariantCulture)}; "
            + $"sampleInterval=1 {HarmonicRegressionResourcePolicy.SampleIntervalUnit}; extrapolation=enabled; "
            + $"resourcePolicy=maxTrainingObservations:{HarmonicRegressionResourcePolicy.MaximumTrainingObservations.ToString(CultureInfo.InvariantCulture)},"
            + $"maxEvaluationCoordinates:{HarmonicRegressionResourcePolicy.MaximumEvaluationCoordinates.ToString(CultureInfo.InvariantCulture)},"
            + $"maxIterations:{HarmonicRegressionResourcePolicy.MaximumIterations.ToString(CultureInfo.InvariantCulture)},"
            + $"maxMemoryMegabytes:{HarmonicRegressionResourcePolicy.MaximumMemoryMegabytes.ToString(CultureInfo.InvariantCulture)},maxWallClockTime:none; "
            + $"conditionPolicy=Reject; frequency={configuration.FrequencyCyclesPerSession.ToString("R", CultureInfo.InvariantCulture)} cycles/session.");

    private static ForecastDiagnostic CreateFitMetadataDiagnostic(HarmonicRegressionFitMetadata metadata) =>
        new(
            FitMetadataCode,
            $"algorithm={metadata.Engine.AlgorithmIdentifier}/{metadata.Engine.AlgorithmVersion}; TensorSpace.SignalProcessing={metadata.Engine.PackageVersion}; "
            + $"samples={metadata.SampleCount.ToString(CultureInfo.InvariantCulture)}; parameters={metadata.ParameterCount.ToString(CultureInfo.InvariantCulture)}; "
            + $"rank={metadata.NumericalRank.ToString(CultureInfo.InvariantCulture)}; conditionNumber={metadata.ConditionNumber.ToString("R", CultureInfo.InvariantCulture)}; "
            + $"rankTolerance={metadata.RankTolerance.ToString("R", CultureInfo.InvariantCulture)}; "
            + $"solver={metadata.SolverName} {metadata.SolverVersion}; timeAxis={metadata.SampleInterval.ToString("R", CultureInfo.InvariantCulture)} {metadata.SampleIntervalUnit}.");

    private static bool TryConvertPrediction(
        double value,
        out decimal prediction,
        out string diagnosticCode,
        out string diagnosticMessage)
    {
        prediction = default;
        if (!double.IsFinite(value))
        {
            diagnosticCode = NonFinitePredictionCode;
            diagnosticMessage = "The harmonic model produced a non-finite adjusted-close prediction.";
            return false;
        }

        if (value <= 0)
        {
            diagnosticCode = NonpositivePredictionCode;
            diagnosticMessage = "The harmonic model produced a nonpositive adjusted-close prediction.";
            return false;
        }

        try
        {
            prediction = checked((decimal)value);
        }
        catch (OverflowException)
        {
            diagnosticCode = DecimalOverflowCode;
            diagnosticMessage = "The harmonic prediction is outside the representable decimal range.";
            return false;
        }

        if (prediction <= 0)
        {
            diagnosticCode = DecimalUnderflowCode;
            diagnosticMessage = "The positive harmonic prediction rounded to zero during decimal conversion.";
            return false;
        }

        diagnosticCode = string.Empty;
        diagnosticMessage = string.Empty;
        return true;
    }

    private static ForecastModelResult CreateFailureResult(
        ForecastModelRequest request,
        ForecastStatus status,
        string code,
        string message,
        IEnumerable<ForecastDiagnostic> additionalDiagnostics,
        CancellationToken cancellationToken)
    {
        ImmutableArray<ForecastDiagnostic>.Builder diagnostics = ImmutableArray.CreateBuilder<ForecastDiagnostic>();
        diagnostics.AddRange(additionalDiagnostics);
        diagnostics.Add(new ForecastDiagnostic(code, message));
        return CreateFailureResult(request, status, diagnostics.ToImmutable(), cancellationToken);
    }

    private static ForecastModelResult CreateFailureResult(
        ForecastModelRequest request,
        ForecastStatus status,
        IEnumerable<ForecastDiagnostic> diagnostics,
        CancellationToken cancellationToken)
    {
        ImmutableArray<ForecastDiagnostic> copiedDiagnostics = diagnostics.ToImmutableArray();
        ImmutableArray<ForecastHorizonResult>.Builder forecasts = ImmutableArray.CreateBuilder<ForecastHorizonResult>(request.Targets.Length);
        foreach (ForecastTarget target in request.Targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            forecasts.Add(new ForecastHorizonResult(
                target.Horizon,
                target.TargetSession,
                status,
                diagnostics: copiedDiagnostics));
        }

        ForecastModelResult result = new(
            modelIdentity,
            request.Instrument,
            request.OriginSession,
            request.OriginInformationCutoffUtc,
            forecasts.ToImmutable());
        result.ValidateFor(request, modelIdentity);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    private static ImmutableArray<ForecastDiagnostic> ConvertDiagnostics(IEnumerable<HarmonicRegressionDiagnostic> diagnostics) =>
        diagnostics
            .Select(diagnostic => new ForecastDiagnostic(
                $"tensorspace.harmonic.warning.{diagnostic.Code}",
                diagnostic.Message))
            .ToImmutableArray();
}