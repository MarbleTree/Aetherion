using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TensorSpace.Core.Execution;
using TensorSpace.Core.Metadata;
using TensorSpace.SignalProcessing.Smoothing;

namespace Aetherion.Analysis.Contracts;

public enum SignalTransformationMethod
{
    Identity = 0,
    TrailingSimpleMovingAverage = 1,
}

public enum SignalTransformationStatus
{
    Succeeded = 0,
    InvalidConfiguration = 1,
    PreparationFailed = 2,
    InsufficientHistory = 3,
    InvalidNumericInput = 4,
    UnsupportedSampling = 5,
    ResourceBudgetFailure = 6,
    TimeBudgetFailure = 7,
    NumericalFailure = 8,
    InconsistentTensorSpaceResult = 9,
}

public enum SignalTransformationDiagnosticSeverity
{
    Information = 0,
    Warning = 1,
    Error = 2,
}

public sealed record SignalTransformationConfiguration
{
    public const string CurrentSchemaIdentifier = "aetherion.signal-transformation-configuration.v1";
    public const string CurrentSchemaVersion = "1.0";

    public const string IdentityAlgorithmIdentifier = "tensorspace.signal.identity";
    public const string TrailingSimpleMovingAverageAlgorithmIdentifier = "tensorspace.signal.smoothing.simple-moving-average.trailing";

    public const string IdentitySignalDomainIdentifier = "aetherion.signal.identity.numeric-representation.v1";
    public const string TrailingSimpleMovingAverageSignalDomainIdentifier = "aetherion.signal.trailing-simple-moving-average.v1";
    public const string EndpointResidualSignalDomainIdentifier = "aetherion.signal.endpoint-aligned-transformation-residual.v1";

    public SignalTransformationConfiguration(SignalTransformationMethod method, int? windowSize = null)
    {
        if (!Enum.IsDefined(method))
        {
            throw new ArgumentOutOfRangeException(nameof(method));
        }

        if (method == SignalTransformationMethod.Identity && windowSize.HasValue)
        {
            throw new ArgumentException("Identity does not accept a window size.", nameof(windowSize));
        }

        if (method == SignalTransformationMethod.TrailingSimpleMovingAverage
            && (!windowSize.HasValue || windowSize.Value <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(windowSize), "Trailing SMA requires a positive integer window size.");
        }

        Method = method;
        WindowSize = windowSize;
        ConfigurationIdentity = CalculateIdentity(method, windowSize);
    }

    public static SignalTransformationConfiguration Identity { get; } = new(SignalTransformationMethod.Identity);

    public static SignalTransformationConfiguration TrailingSimpleMovingAverage(int windowSize) =>
        new(SignalTransformationMethod.TrailingSimpleMovingAverage, windowSize);

    public SignalTransformationMethod Method { get; }

    public int? WindowSize { get; }

    public string ConfigurationSchemaIdentifier => CurrentSchemaIdentifier;

    public string ConfigurationSchemaVersion => CurrentSchemaVersion;

    public string ConfigurationIdentity { get; }

    public string AlgorithmIdentifier => Method switch
    {
        SignalTransformationMethod.Identity => IdentityAlgorithmIdentifier,
        SignalTransformationMethod.TrailingSimpleMovingAverage => TrailingSimpleMovingAverageAlgorithmIdentifier,
        _ => throw new InvalidOperationException("The validated transformation method is unsupported."),
    };

    public EffectiveSignalIdentity CreateEffectiveSignalIdentity() =>
        EffectiveSignalIdentity.CreateSignal(SignalDomainIdentifier, ConfigurationIdentity);

    public EffectiveSignalIdentity CreateEffectiveResidualIdentity() =>
        EffectiveSignalIdentity.CreateResidual(
            EndpointResidualSignalDomainIdentifier,
            ConfigurationIdentity,
            CreateEffectiveSignalIdentity());

    public string SignalDomainIdentifier => Method switch
    {
        SignalTransformationMethod.Identity => IdentitySignalDomainIdentifier,
        SignalTransformationMethod.TrailingSimpleMovingAverage => TrailingSimpleMovingAverageSignalDomainIdentifier,
        _ => throw new InvalidOperationException("The validated transformation method is unsupported."),
    };

    public int RequiredWarmupObservationCount(ObservationWindowPolicy windowPolicy)
    {
        if (!Enum.IsDefined(windowPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(windowPolicy));
        }
        return Method == SignalTransformationMethod.TrailingSimpleMovingAverage
            && windowPolicy == ObservationWindowPolicy.RollingObservationCount
                ? WindowSize!.Value - 1
                : 0;
    }

    public string EffectiveOptions => Method == SignalTransformationMethod.Identity
        ? "{}"
        : "{\"windowSize\":" + WindowSize!.Value.ToString(CultureInfo.InvariantCulture) + "}";

    private static string CalculateIdentity(SignalTransformationMethod method, int? windowSize)
    {
        string canonical = string.Join('\n',
            CurrentSchemaIdentifier,
            CurrentSchemaVersion,
            method.ToString(),
            windowSize?.ToString(CultureInfo.InvariantCulture) ?? "none");
        string digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
        return "aetherion.signal-transformation-configuration.v1:" + digest;
    }
}

public sealed record EffectiveSignalIdentity
{
    public const string CurrentSchemaIdentifier = "aetherion.effective-signal-identity.v1";
    public const string CurrentSchemaVersion = "1.0";

    private EffectiveSignalIdentity(
        string domainFamilyIdentifier,
        string transformationConfigurationIdentity,
        string? originatingSignalIdentity)
    {
        DomainFamilyIdentifier = domainFamilyIdentifier;
        TransformationConfigurationIdentity = transformationConfigurationIdentity;
        OriginatingSignalIdentity = originatingSignalIdentity;
        SchemaIdentifier = CurrentSchemaIdentifier;
        SchemaVersion = CurrentSchemaVersion;
        string canonical = string.Join('\n',
            SchemaIdentifier,
            SchemaVersion,
            DomainFamilyIdentifier,
            TransformationConfigurationIdentity,
            OriginatingSignalIdentity ?? "none");
        string digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
        Value = SchemaIdentifier + ":" + digest;
    }

    public string SchemaIdentifier { get; }

    public string SchemaVersion { get; }

    public string DomainFamilyIdentifier { get; }

    public string TransformationConfigurationIdentity { get; }

    public string? OriginatingSignalIdentity { get; }

    public string Value { get; }

    internal static EffectiveSignalIdentity CreateSignal(
        string domainFamilyIdentifier,
        string transformationConfigurationIdentity) =>
        new(domainFamilyIdentifier, transformationConfigurationIdentity, null);

    internal static EffectiveSignalIdentity CreateResidual(
        string residualDomainFamilyIdentifier,
        string transformationConfigurationIdentity,
        EffectiveSignalIdentity originatingSignalIdentity)
    {
        ArgumentNullException.ThrowIfNull(originatingSignalIdentity);
        return new(
            residualDomainFamilyIdentifier,
            transformationConfigurationIdentity,
            originatingSignalIdentity.Value);
    }
}

public sealed record SignalTransformationDiagnostic
{
    public SignalTransformationDiagnostic(string code, string message, SignalTransformationDiagnosticSeverity severity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentNullException.ThrowIfNull(message);
        if (!Enum.IsDefined(severity))
        {
            throw new ArgumentOutOfRangeException(nameof(severity));
        }

        Code = code.Trim();
        Message = Sanitize(message);
        Severity = severity;
    }

    public string Code { get; }

    public string Message { get; }

    public SignalTransformationDiagnosticSeverity Severity { get; }

    private static string Sanitize(string message)
    {
        StringBuilder builder = new(Math.Min(message.Length, 512));
        foreach (char character in message)
        {
            builder.Append(char.IsControl(character) ? ' ' : character);
            if (builder.Length == 512)
            {
                break;
            }
        }

        string sanitized = builder.ToString().Trim();
        return sanitized.Length == 0 ? "No printable diagnostic details were provided." : sanitized;
    }
}

public sealed class TransformedObservationSeries
{
    internal TransformedObservationSeries(
        EffectiveSignalIdentity effectiveSignalIdentity,
        string numericalUnit,
        IEnumerable<double> values,
        IEnumerable<int> localNumericalIndices,
        IEnumerable<int> originalFittingRelativeCoordinates,
        IEnumerable<ObservationCoordinateMapping> sourceMappings)
    {
        ArgumentNullException.ThrowIfNull(effectiveSignalIdentity);
        ArgumentException.ThrowIfNullOrWhiteSpace(numericalUnit);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(localNumericalIndices);
        ArgumentNullException.ThrowIfNull(originalFittingRelativeCoordinates);
        ArgumentNullException.ThrowIfNull(sourceMappings);

        EffectiveSignalIdentity = effectiveSignalIdentity;
        NumericalUnit = numericalUnit.Trim();
        Values = ImmutableArray.CreateRange(values);
        LocalNumericalIndices = ImmutableArray.CreateRange(localNumericalIndices);
        OriginalFittingRelativeCoordinates = ImmutableArray.CreateRange(originalFittingRelativeCoordinates);
        SourceMappings = ImmutableArray.CreateRange(sourceMappings);
        if (Values.IsEmpty
            || Values.Length != LocalNumericalIndices.Length
            || Values.Length != OriginalFittingRelativeCoordinates.Length
            || Values.Length != SourceMappings.Length)
        {
            throw new ArgumentException("Transformed values, local indices, fitting coordinates, and source mappings must be nonempty and aligned.");
        }

        for (int index = 0; index < Values.Length; index++)
        {
            if (!double.IsFinite(Values[index])
                || LocalNumericalIndices[index] != index
                || OriginalFittingRelativeCoordinates[index] < 0
                || SourceMappings[index].NumericalCoordinate != OriginalFittingRelativeCoordinates[index]
                || (index > 0 && OriginalFittingRelativeCoordinates[index] != OriginalFittingRelativeCoordinates[index - 1] + 1)
                || (index > 0 && OriginalFittingRelativeCoordinates[index] <= OriginalFittingRelativeCoordinates[index - 1]))
            {
                throw new ArgumentException("Transformed values must be finite and mapped to increasing original fitting coordinates.");
            }
        }
    }

    public string SignalDomainIdentifier => EffectiveSignalIdentity.DomainFamilyIdentifier;

    public EffectiveSignalIdentity EffectiveSignalIdentity { get; }

    public string NumericalUnit { get; }

    public ImmutableArray<double> Values { get; }

    public ImmutableArray<int> LocalNumericalIndices { get; }

    public ImmutableArray<int> OriginalFittingRelativeCoordinates { get; }

    public ImmutableArray<ObservationCoordinateMapping> SourceMappings { get; }

    public int Count => Values.Length;
}

public sealed class SignalTransformationMetadata
{
    internal SignalTransformationMetadata(
        SignalTransformationConfiguration configuration,
        SmoothingDiagnostics diagnostics,
        int fittingObservationCount,
        int externalWarmupObservationCount,
        int firstFittingRelativeCoordinate,
        NumericBudget budget,
        IEnumerable<SignalTransformationDiagnostic> executionDiagnostics)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(budget);
        ArgumentNullException.ThrowIfNull(executionDiagnostics);
        if (fittingObservationCount <= 0
            || externalWarmupObservationCount < 0
            || firstFittingRelativeCoordinate < 0
            || firstFittingRelativeCoordinate >= fittingObservationCount
            || diagnostics.OutputSampleCount != fittingObservationCount - firstFittingRelativeCoordinate)
        {
            throw new ArgumentException("Transformation input and output metadata are inconsistent.");
        }

        ConfigurationSchemaIdentifier = configuration.ConfigurationSchemaIdentifier;
        ConfigurationSchemaVersion = configuration.ConfigurationSchemaVersion;
        ConfigurationIdentity = configuration.ConfigurationIdentity;
        AlgorithmDescriptor = new AlgorithmDescriptor(
            diagnostics.AlgorithmDescriptor.Id,
            diagnostics.AlgorithmDescriptor.Version,
            diagnostics.AlgorithmDescriptor.Capability,
            diagnostics.AlgorithmDescriptor.RequiredSamplingAssumption,
            diagnostics.AlgorithmDescriptor.OptionsSchemaVersion,
            diagnostics.AlgorithmDescriptor.OutputSchemaVersion);
        EffectiveOptions = configuration.EffectiveOptions;
        InputObservationCount = fittingObservationCount;
        ExternalWarmupObservationCount = externalWarmupObservationCount;
        TensorSpaceInputSampleCount = diagnostics.InputSampleCount;
        OutputObservationCount = diagnostics.OutputSampleCount;
        FirstValidInputIndex = diagnostics.FirstValidInputIndex;
        LastValidInputIndex = diagnostics.LastValidInputIndex;
        FirstFittingRelativeOutputCoordinate = firstFittingRelativeCoordinate;
        LastFittingRelativeOutputCoordinate = fittingObservationCount - 1;
        OutputToInputIndexOffset = diagnostics.OutputToInputIndexOffset;
        EndpointAlignmentConvention = diagnostics.EndpointAlignmentConvention;
        IsCausal = diagnostics.IsCausal;
        TheoreticalGroupDelaySamples = diagnostics.TheoreticalGroupDelaySamples;
        SampleInterval = diagnostics.SampleInterval;
        SampleIntervalUnit = diagnostics.SampleIntervalUnit;
        NumericalUnit = diagnostics.ValueUnit;
        WorkEstimateVersion = diagnostics.WorkEstimateVersion;
        EstimatedWorkUnits = diagnostics.EstimatedWorkUnits;
        MemoryEstimateVersion = diagnostics.MemoryEstimateVersion;
        EstimatedAdditionalMemoryBytes = diagnostics.EstimatedAdditionalMemoryBytes;
        MaximumWorkUnits = budget.MaxIterations;
        MaximumMemoryMegabytes = budget.MaxMemoryMegabytes;
        MaximumWallClockTime = budget.MaxWallClockTime;
        ExecutionDiagnostics = ImmutableArray.CreateRange(executionDiagnostics);
    }

    public string ConfigurationSchemaIdentifier { get; }

    public string ConfigurationSchemaVersion { get; }

    public string ConfigurationIdentity { get; }

    public AlgorithmDescriptor AlgorithmDescriptor { get; }

    public string AlgorithmImplementationVersion => AlgorithmDescriptor.Version.ToString();

    public string OptionsSchemaVersion => AlgorithmDescriptor.OptionsSchemaVersion;

    public string OutputSchemaVersion => AlgorithmDescriptor.OutputSchemaVersion;

    public string EffectiveOptions { get; }

    public int InputObservationCount { get; }

    public int ExternalWarmupObservationCount { get; }

    public int TensorSpaceInputSampleCount { get; }

    public int OutputObservationCount { get; }

    public int FirstValidInputIndex { get; }

    public int LastValidInputIndex { get; }

    public int FirstFittingRelativeOutputCoordinate { get; }

    public int LastFittingRelativeOutputCoordinate { get; }

    public int OutputToInputIndexOffset { get; }

    public string EndpointAlignmentConvention { get; }

    public bool IsCausal { get; }

    public double? TheoreticalGroupDelaySamples { get; }

    public double SampleInterval { get; }

    public string SampleIntervalUnit { get; }

    public string NumericalUnit { get; }

    public int WorkEstimateVersion { get; }

    public long EstimatedWorkUnits { get; }

    public int MemoryEstimateVersion { get; }

    public long EstimatedAdditionalMemoryBytes { get; }

    public int MaximumWorkUnits { get; }

    public int MaximumMemoryMegabytes { get; }

    public TimeSpan? MaximumWallClockTime { get; }

    public ImmutableArray<SignalTransformationDiagnostic> ExecutionDiagnostics { get; }
}

public sealed class SignalTransformationResult
{
    internal SignalTransformationResult(
        ObservationDomainSeries originalSeries,
        TransformedObservationSeries transformedSignal,
        TransformedObservationSeries residualSignal,
        SignalTransformationMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(originalSeries);
        ArgumentNullException.ThrowIfNull(transformedSignal);
        ArgumentNullException.ThrowIfNull(residualSignal);
        ArgumentNullException.ThrowIfNull(metadata);
        if (transformedSignal.Count != metadata.OutputObservationCount
            || residualSignal.Count != metadata.OutputObservationCount
            || !string.Equals(transformedSignal.NumericalUnit, originalSeries.Metadata.NumericalUnit, StringComparison.Ordinal)
            || !string.Equals(residualSignal.NumericalUnit, originalSeries.Metadata.NumericalUnit, StringComparison.Ordinal)
            || transformedSignal.OriginalFittingRelativeCoordinates[0] != metadata.FirstFittingRelativeOutputCoordinate
            || transformedSignal.OriginalFittingRelativeCoordinates[^1] != metadata.LastFittingRelativeOutputCoordinate
            || !transformedSignal.OriginalFittingRelativeCoordinates.SequenceEqual(residualSignal.OriginalFittingRelativeCoordinates)
            || !transformedSignal.SourceMappings.SequenceEqual(residualSignal.SourceMappings))
        {
            throw new ArgumentException("Transformed and residual signals must share the validated output coordinates, source mappings, and units.");
        }

        for (int index = 0; index < transformedSignal.Count; index++)
        {
            int coordinate = transformedSignal.OriginalFittingRelativeCoordinates[index];
            if (coordinate != metadata.FirstFittingRelativeOutputCoordinate + index
                || coordinate >= originalSeries.FittingMappings.Length
                || !Equals(transformedSignal.SourceMappings[index], originalSeries.FittingMappings[coordinate]))
            {
                throw new ArgumentException("Transformed output mappings must refer to the original fitting observations.");
            }
        }

        OriginalSeries = originalSeries;
        TransformedSignal = transformedSignal;
        ResidualSignal = residualSignal;
        Metadata = metadata;
        OmittedFittingPrefixMappings = originalSeries.FittingMappings
            .Take(metadata.FirstFittingRelativeOutputCoordinate)
            .ToImmutableArray();
        OmittedFittingPrefixCoordinates = Enumerable.Range(0, metadata.FirstFittingRelativeOutputCoordinate)
            .ToImmutableArray();
    }

    public ObservationDomainSeries OriginalSeries { get; }

    public TransformedObservationSeries TransformedSignal { get; }

    public TransformedObservationSeries ResidualSignal { get; }

    public SignalTransformationMetadata Metadata { get; }

    public ImmutableArray<ObservationDomainTarget> ProspectiveTargets => OriginalSeries.ProspectiveTargets;

    public ImmutableArray<ObservationCoordinateMapping> OmittedFittingPrefixMappings { get; }

    public ImmutableArray<int> OmittedFittingPrefixCoordinates { get; }
}

public sealed class SignalTransformationAdapterResult
{
    private SignalTransformationAdapterResult(
        SignalTransformationStatus status,
        SignalTransformationResult? result,
        IEnumerable<SignalTransformationDiagnostic> diagnostics)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        ArgumentNullException.ThrowIfNull(diagnostics);
        if ((status == SignalTransformationStatus.Succeeded) != (result is not null))
        {
            throw new ArgumentException("Only a successful transformation may contain a complete result.", nameof(result));
        }

        Status = status;
        Result = result;
        Diagnostics = ImmutableArray.CreateRange(diagnostics);
    }

    public SignalTransformationStatus Status { get; }

    public bool Succeeded => Status == SignalTransformationStatus.Succeeded;

    public SignalTransformationResult? Result { get; }

    public ImmutableArray<SignalTransformationDiagnostic> Diagnostics { get; }

    internal static SignalTransformationAdapterResult Success(
        SignalTransformationResult result,
        IEnumerable<SignalTransformationDiagnostic> diagnostics) =>
        new(SignalTransformationStatus.Succeeded, result, diagnostics);

    internal static SignalTransformationAdapterResult Failure(
        SignalTransformationStatus status,
        SignalTransformationDiagnostic diagnostic) =>
        new(status, null, [diagnostic]);
}