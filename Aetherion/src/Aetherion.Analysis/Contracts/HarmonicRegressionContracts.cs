using System.Collections.Immutable;

namespace Aetherion.Analysis.Contracts;

public sealed record HarmonicRegressionOptions
{
    public HarmonicRegressionOptions(
        double frequencyCyclesPerSample,
        bool includeLinearTrend,
        double maximumConditionNumber,
        double relativeTolerance,
        double absoluteTolerance)
    {
        if (!double.IsFinite(frequencyCyclesPerSample)
            || frequencyCyclesPerSample <= 0
            || frequencyCyclesPerSample >= 0.5)
        {
            throw new ArgumentOutOfRangeException(
                nameof(frequencyCyclesPerSample),
                frequencyCyclesPerSample,
                "Frequency must be finite and strictly between zero and Nyquist (0.5 cycles per sample).");
        }

        if (!double.IsFinite(maximumConditionNumber) || maximumConditionNumber <= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumConditionNumber), maximumConditionNumber, "Maximum condition number must be finite and greater than one.");
        }

        if (!double.IsFinite(relativeTolerance) || relativeTolerance <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(relativeTolerance), relativeTolerance, "Relative tolerance must be finite and greater than zero.");
        }

        if (!double.IsFinite(absoluteTolerance) || absoluteTolerance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(absoluteTolerance), absoluteTolerance, "Absolute tolerance must be finite and nonnegative.");
        }

        FrequencyCyclesPerSample = frequencyCyclesPerSample;
        IncludeLinearTrend = includeLinearTrend;
        MaximumConditionNumber = maximumConditionNumber;
        RelativeTolerance = relativeTolerance;
        AbsoluteTolerance = absoluteTolerance;
    }

    public double FrequencyCyclesPerSample { get; }

    public bool IncludeLinearTrend { get; }

    public double MaximumConditionNumber { get; }

    public double RelativeTolerance { get; }

    public double AbsoluteTolerance { get; }
}

public static class HarmonicRegressionResourcePolicy
{
    public const string SampleIntervalUnit = "sample";
    public const int MaximumTrainingObservations = 100_000;
    public const int MaximumEvaluationCoordinates = 256;
    public const int MaximumIterations = 6_000_000;
    public const int MaximumMemoryMegabytes = 256;
}

public sealed record HarmonicRegressionEngineMetadata
{
    public HarmonicRegressionEngineMetadata(
        string algorithmIdentifier,
        string algorithmVersion,
        string packageVersion,
        string optionsSchemaVersion,
        string outputSchemaVersion)
    {
        AlgorithmIdentifier = RequireToken(algorithmIdentifier, nameof(algorithmIdentifier));
        AlgorithmVersion = RequireToken(algorithmVersion, nameof(algorithmVersion));
        PackageVersion = RequireToken(packageVersion, nameof(packageVersion));
        OptionsSchemaVersion = RequireToken(optionsSchemaVersion, nameof(optionsSchemaVersion));
        OutputSchemaVersion = RequireToken(outputSchemaVersion, nameof(outputSchemaVersion));
    }

    public string AlgorithmIdentifier { get; }

    public string AlgorithmVersion { get; }

    public string PackageVersion { get; }

    public string OptionsSchemaVersion { get; }

    public string OutputSchemaVersion { get; }

    private static string RequireToken(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        if (value.Any(char.IsControl))
        {
            throw new ArgumentException("Value must not contain control characters.", parameterName);
        }

        return value.Trim();
    }
}

public sealed record HarmonicRegressionDiagnostic
{
    public HarmonicRegressionDiagnostic(string code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Code = code.Trim();
        Message = message.Trim();
    }

    public string Code { get; }

    public string Message { get; }
}

public enum HarmonicRegressionFailureKind
{
    InvalidInput = 0,
    InsufficientHistory = 1,
    NumericalFailure = 2,
}

public sealed record HarmonicRegressionFitMetadata
{
    public HarmonicRegressionFitMetadata(
        HarmonicRegressionEngineMetadata engine,
        int sampleCount,
        int parameterCount,
        int numericalRank,
        double rankTolerance,
        double conditionNumber,
        double sampleInterval,
        string sampleIntervalUnit,
        string solverName,
        string solverVersion)
    {
        ArgumentNullException.ThrowIfNull(engine);
        if (sampleCount <= 0 || parameterCount <= 0 || numericalRank < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleCount), "Fit sample and rank counts are invalid.");
        }

        if (!double.IsFinite(rankTolerance) || rankTolerance < 0
            || !double.IsFinite(conditionNumber) || conditionNumber <= 0
            || !double.IsFinite(sampleInterval) || sampleInterval <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(conditionNumber), "Fit numerical metadata must be finite and valid.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sampleIntervalUnit);
        ArgumentException.ThrowIfNullOrWhiteSpace(solverName);
        ArgumentException.ThrowIfNullOrWhiteSpace(solverVersion);
        Engine = engine;
        SampleCount = sampleCount;
        ParameterCount = parameterCount;
        NumericalRank = numericalRank;
        RankTolerance = rankTolerance;
        ConditionNumber = conditionNumber;
        SampleInterval = sampleInterval;
        SampleIntervalUnit = sampleIntervalUnit.Trim();
        SolverName = solverName.Trim();
        SolverVersion = solverVersion.Trim();
    }

    public HarmonicRegressionEngineMetadata Engine { get; }

    public int SampleCount { get; }

    public int ParameterCount { get; }

    public int NumericalRank { get; }

    public double RankTolerance { get; }

    public double ConditionNumber { get; }

    public double SampleInterval { get; }

    public string SampleIntervalUnit { get; }

    public string SolverName { get; }

    public string SolverVersion { get; }
}

public sealed record HarmonicEvaluationOutcome
{
    private HarmonicEvaluationOutcome(
        double? value,
        string? errorCode,
        string? errorMessage,
        IEnumerable<HarmonicRegressionDiagnostic>? diagnostics)
    {
        if (value.HasValue && (!double.IsFinite(value.Value) || !string.IsNullOrEmpty(errorCode) || !string.IsNullOrEmpty(errorMessage)))
        {
            throw new ArgumentException("A successful numerical evaluation must contain one finite value and no failure details.", nameof(value));
        }

        if (!value.HasValue)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
            ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);
        }

        Value = value;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
        Diagnostics = diagnostics?.ToImmutableArray() ?? ImmutableArray<HarmonicRegressionDiagnostic>.Empty;
        if (Diagnostics.Any(diagnostic => diagnostic is null))
        {
            throw new ArgumentException("Diagnostics cannot contain null entries.", nameof(diagnostics));
        }
    }

    public double? Value { get; }

    public string? ErrorCode { get; }

    public string? ErrorMessage { get; }

    public ImmutableArray<HarmonicRegressionDiagnostic> Diagnostics { get; }

    public bool IsSuccess => Value.HasValue;

    public static HarmonicEvaluationOutcome Success(double value, IEnumerable<HarmonicRegressionDiagnostic>? diagnostics = null) =>
        new(value, null, null, diagnostics);

    public static HarmonicEvaluationOutcome Failure(
        string errorCode,
        string errorMessage,
        IEnumerable<HarmonicRegressionDiagnostic>? diagnostics = null) =>
        new(null, errorCode, errorMessage, diagnostics);
}

public sealed record HarmonicRegressionOutcome
{
    private HarmonicRegressionOutcome(
        bool isFitSuccessful,
        HarmonicRegressionFailureKind? failureKind,
        string? errorCode,
        string? errorMessage,
        HarmonicRegressionFitMetadata? fitMetadata,
        IEnumerable<HarmonicRegressionDiagnostic>? diagnostics,
        IEnumerable<HarmonicEvaluationOutcome> evaluations)
    {
        ArgumentNullException.ThrowIfNull(evaluations);
        ImmutableArray<HarmonicEvaluationOutcome> copiedEvaluations = evaluations.ToImmutableArray();
        if (copiedEvaluations.Any(evaluation => evaluation is null))
        {
            throw new ArgumentException("Evaluation outcomes cannot contain null entries.", nameof(evaluations));
        }

        if (isFitSuccessful)
        {
            ArgumentNullException.ThrowIfNull(fitMetadata);
            if (copiedEvaluations.IsEmpty
                || failureKind.HasValue
                || !string.IsNullOrEmpty(errorCode)
                || !string.IsNullOrEmpty(errorMessage))
            {
                throw new ArgumentException("A successful fit requires metadata and evaluation outcomes without fit failure details.");
            }
        }
        else
        {
            if (!failureKind.HasValue || !Enum.IsDefined(failureKind.Value))
            {
                throw new ArgumentOutOfRangeException(nameof(failureKind), failureKind, "A supported failure kind is required for a failed fit.");
            }

            ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
            ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);
            if (!copiedEvaluations.IsEmpty)
            {
                throw new ArgumentException("A failed fit cannot contain per-coordinate evaluation outcomes.", nameof(evaluations));
            }
        }

        IsFitSuccessful = isFitSuccessful;
        FailureKind = failureKind;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
        FitMetadata = fitMetadata;
        Diagnostics = diagnostics?.ToImmutableArray() ?? ImmutableArray<HarmonicRegressionDiagnostic>.Empty;
        if (Diagnostics.Any(diagnostic => diagnostic is null))
        {
            throw new ArgumentException("Diagnostics cannot contain null entries.", nameof(diagnostics));
        }

        Evaluations = copiedEvaluations;
    }

    public bool IsFitSuccessful { get; }

    public HarmonicRegressionFailureKind? FailureKind { get; }

    public string? ErrorCode { get; }

    public string? ErrorMessage { get; }

    public HarmonicRegressionFitMetadata? FitMetadata { get; }

    public ImmutableArray<HarmonicRegressionDiagnostic> Diagnostics { get; }

    public ImmutableArray<HarmonicEvaluationOutcome> Evaluations { get; }

    public static HarmonicRegressionOutcome FitFailure(
        HarmonicRegressionFailureKind failureKind,
        string errorCode,
        string errorMessage,
        HarmonicRegressionFitMetadata? fitMetadata = null,
        IEnumerable<HarmonicRegressionDiagnostic>? diagnostics = null) =>
        new(false, failureKind, errorCode, errorMessage, fitMetadata, diagnostics, []);

    public static HarmonicRegressionOutcome FitSuccess(
        HarmonicRegressionFitMetadata fitMetadata,
        IEnumerable<HarmonicEvaluationOutcome> evaluations,
        IEnumerable<HarmonicRegressionDiagnostic>? diagnostics = null) =>
        new(true, null, null, null, fitMetadata, diagnostics, evaluations);
}

public interface IHarmonicRegressionAdapter
{
    HarmonicRegressionOutcome FitAndEvaluate(
        IReadOnlyList<double> observations,
        IReadOnlyList<double> evaluationCoordinates,
        string valueUnit,
        HarmonicRegressionOptions options,
        CancellationToken cancellationToken);
}