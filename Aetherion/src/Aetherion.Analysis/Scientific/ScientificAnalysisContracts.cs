using System.Collections.ObjectModel;
using System.Numerics;

namespace Aetherion.Analysis.Scientific;

public enum ScientificSmoothing
{
    Identity,
    TrailingMa2,
    TrailingMa3,
    TrailingMa5,
}

public enum ScientificRemovedComponent
{
    None,
    Mean,
    LinearTrend,
}

public enum ScientificSpectralWindow
{
    Rectangular,
    PeriodicHann,
    PeriodicHamming,
}

public enum ScientificComponentSelection
{
    Cs0,
    Cs1,
    Cs2,
    Cs3,
}

public enum ScientificReconstructionMethod
{
    Rm1,
    Rm2,
    Rm3,
}

public enum ScientificReconstructionTarget
{
    TaperedResidual,
    UntaperedResidual,
    TransformedSignal,
}

public sealed record ScientificObservationWindow
{
    public ScientificObservationWindow(int startIndex, int count)
    {
        if (startIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startIndex));
        }

        if (count < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "At least two observations are required for frequency analysis.");
        }

        StartIndex = startIndex;
        Count = count;
    }

    public int StartIndex { get; }

    public int Count { get; }
}

public sealed record ScientificSelectionConfiguration
{
    private ScientificSelectionConfiguration(ScientificComponentSelection method, int? topK, double? cumulativeEnergyFraction)
    {
        if (!Enum.IsDefined(method))
        {
            throw new ArgumentOutOfRangeException(nameof(method));
        }

        if (method == ScientificComponentSelection.Cs1 && (!topK.HasValue || topK.Value <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(topK), "CS1 requires a positive top-K value.");
        }

        if (method != ScientificComponentSelection.Cs1 && topK.HasValue)
        {
            throw new ArgumentException("Top-K is valid only for CS1.", nameof(topK));
        }

        if (method == ScientificComponentSelection.Cs3
            && (!cumulativeEnergyFraction.HasValue || !double.IsFinite(cumulativeEnergyFraction.Value)
                || cumulativeEnergyFraction.Value <= 0 || cumulativeEnergyFraction.Value > 1))
        {
            throw new ArgumentOutOfRangeException(nameof(cumulativeEnergyFraction), "CS3 requires an energy fraction in (0,1].");
        }

        if (method != ScientificComponentSelection.Cs3 && cumulativeEnergyFraction.HasValue)
        {
            throw new ArgumentException("A cumulative-energy fraction is valid only for CS3.", nameof(cumulativeEnergyFraction));
        }

        Method = method;
        TopK = topK;
        CumulativeEnergyFraction = cumulativeEnergyFraction;
    }

    public ScientificComponentSelection Method { get; }

    public int? TopK { get; }

    public double? CumulativeEnergyFraction { get; }

    public static ScientificSelectionConfiguration Cs0() => new(ScientificComponentSelection.Cs0, null, null);

    public static ScientificSelectionConfiguration Cs1(int topK) => new(ScientificComponentSelection.Cs1, topK, null);

    public static ScientificSelectionConfiguration Cs2() => new(ScientificComponentSelection.Cs2, null, null);

    public static ScientificSelectionConfiguration Cs3(double cumulativeEnergyFraction) =>
        new(ScientificComponentSelection.Cs3, null, cumulativeEnergyFraction);
}

public sealed record ScientificAnalysisConfiguration
{
    public ScientificAnalysisConfiguration(
        string configurationId,
        ScientificObservationWindow observationWindow,
        ScientificSmoothing smoothing,
        ScientificRemovedComponent removedComponent,
        ScientificSpectralWindow spectralWindow,
        ScientificSelectionConfiguration selection,
        ScientificReconstructionMethod reconstructionMethod,
        ScientificReconstructionTarget reconstructionTarget)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configurationId);
        ArgumentNullException.ThrowIfNull(observationWindow);
        ArgumentNullException.ThrowIfNull(selection);
        if (!Enum.IsDefined(smoothing) || !Enum.IsDefined(removedComponent)
            || !Enum.IsDefined(spectralWindow) || !Enum.IsDefined(reconstructionMethod)
            || !Enum.IsDefined(reconstructionTarget))
        {
            throw new ArgumentOutOfRangeException(nameof(smoothing), "Analysis configuration contains an unsupported enum value.");
        }

        ConfigurationId = configurationId.Trim();
        ObservationWindow = observationWindow;
        Smoothing = smoothing;
        RemovedComponent = removedComponent;
        SpectralWindow = spectralWindow;
        Selection = selection;
        ReconstructionMethod = reconstructionMethod;
        ReconstructionTarget = reconstructionTarget;
    }

    public string ConfigurationId { get; }

    public ScientificObservationWindow ObservationWindow { get; }

    public ScientificSmoothing Smoothing { get; }

    public ScientificRemovedComponent RemovedComponent { get; }

    public ScientificSpectralWindow SpectralWindow { get; }

    public ScientificSelectionConfiguration Selection { get; }

    public ScientificReconstructionMethod ReconstructionMethod { get; }

    public ScientificReconstructionTarget ReconstructionTarget { get; }
}

public sealed class ScientificAnalysisInput
{
    public ScientificAnalysisInput(
        string supportId,
        IReadOnlyList<double> observations,
        long absoluteObservationOrigin,
        int localSampleOrigin,
        string sourceUnit,
        string signalUnit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(supportId);
        ArgumentNullException.ThrowIfNull(observations);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceUnit);
        ArgumentException.ThrowIfNullOrWhiteSpace(signalUnit);
        SupportId = supportId.Trim();
        Observations = Array.AsReadOnly(observations.ToArray());
        AbsoluteObservationOrigin = absoluteObservationOrigin;
        LocalSampleOrigin = localSampleOrigin;
        SourceUnit = sourceUnit.Trim();
        SignalUnit = signalUnit.Trim();
    }

    public string SupportId { get; }

    public ReadOnlyCollection<double> Observations { get; }

    public long AbsoluteObservationOrigin { get; }

    public int LocalSampleOrigin { get; }

    public string SourceUnit { get; }

    public string SignalUnit { get; }
}

public sealed record ScientificSeriesRepresentation(
    string RepresentationId,
    string DomainId,
    string SupportId,
    string Unit,
    IReadOnlyList<double> Values,
    IReadOnlyList<long> AbsoluteObservationCoordinates,
    IReadOnlyList<int> LocalSampleCoordinates);

public sealed record ScientificWarmupSupport(
    string SupportId,
    string Unit,
    IReadOnlyList<double> Observations,
    IReadOnlyList<long> AbsoluteObservationCoordinates,
    IReadOnlyList<int> LocalSampleCoordinates);

public sealed record ScientificFrequencyBin(
    int SignedBinIndex,
    double FrequencyCyclesPerObservation,
    double? PeriodObservations,
    Complex Coefficient,
    double CoefficientMagnitude);

public sealed record ScientificFrequencyAnalysis(
    string AvailabilityStatus,
    string? AvailabilityReason,
    string SpectrumRepresentationId,
    string SourceRepresentationId,
    string CoefficientUnit,
    string FrequencyUnit,
    ScientificSpectralWindow Window,
    IReadOnlyList<ScientificFrequencyBin> Bins,
    Fd5SelectionResult? Selection);

public sealed record ScientificPointwiseMetric(
    double? Value,
    double? Numerator,
    int DenominatorCount,
    string Unit,
    string AvailabilityStatus,
    string? AvailabilityReason);

public sealed record ScientificPointwiseFidelity(
    string ComparisonDomain,
    string SupportId,
    int DenominatorCount,
    ScientificPointwiseMetric Mae,
    ScientificPointwiseMetric Rmse,
    ScientificPointwiseMetric MaximumAbsoluteError);

public sealed record ScientificComponentContribution(
    string ContributionId,
    int? PositiveBinIndex,
    double? FrequencyCyclesPerObservation,
    string Unit,
    IReadOnlyList<double> Values);

public sealed record ScientificFitDiagnostics(
    string AvailabilityStatus,
    string? ErrorCode,
    string? ErrorMessage,
    int? SampleCount,
    int? ParameterCount,
    int? NumericalRank,
    double? ConditionNumber,
    double? ResidualRootMeanSquare,
    int? ResidualDegreesOfFreedom,
    string? AlgorithmId,
    string? AlgorithmVersion,
    string? SolverName,
    string? SolverVersion)
{
    public string? PackageVersion { get; init; }

    public double? RankTolerance { get; init; }

    public double? CenterSampleIndex { get; init; }

    public double? SampleInterval { get; init; }

    public string? SampleIntervalUnit { get; init; }

    public string? FrequencyUnit { get; init; }

    public string? IllConditioningPolicy { get; init; }

    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
}

public sealed record ScientificReconstruction(
    string AvailabilityStatus,
    string? AvailabilityReason,
    ScientificReconstructionMethod Method,
    ScientificReconstructionTarget Target,
    string DomainId,
    string RepresentationId,
    string Unit,
    IReadOnlyList<double> Values,
    IReadOnlyList<ScientificComponentContribution> ComponentContributions,
    IReadOnlyList<ScientificComponentContribution> RestoredContributions,
    ScientificFitDiagnostics? FitDiagnostics,
    double? MaximumImaginaryResidual,
    ScientificPointwiseFidelity? Fidelity,
    Fd5DynamicFidelityAnalysis? DynamicFidelity);

public sealed record ScientificOriginalDomainFidelity(
    string AvailabilityStatus,
    string? AvailabilityReason,
    ScientificPointwiseFidelity? Pointwise,
    Fd5DynamicFidelityAnalysis? Dynamic);

public sealed record ScientificAnalysisResult(
    string AnalysisId,
    string ConfigurationId,
    string AvailabilityStatus,
    string? AvailabilityReason,
    string SourceUnit,
    string SignalUnit,
    string SupportId,
    ScientificWarmupSupport Warmup,
    ScientificSeriesRepresentation Original,
    ScientificSeriesRepresentation Smoothed,
    ScientificSeriesRepresentation RemovedComponent,
    ScientificSeriesRepresentation UntaperedResidual,
    ScientificSeriesRepresentation WindowWeights,
    ScientificSeriesRepresentation TaperedResidual,
    ScientificFrequencyAnalysis FrequencyAnalysis,
    ScientificReconstruction Reconstruction,
    ScientificOriginalDomainFidelity OriginalDomainFidelity);

public sealed record ScientificAnalysisComparison(
    string FirstAnalysisId,
    string SecondAnalysisId,
    string AvailabilityStatus,
    string? AvailabilityReason,
    ScientificPointwiseFidelity? Pointwise,
    Fd5DynamicFidelityAnalysis? DynamicFidelity);

public sealed record ScientificComparisonResult(
    string ComparisonId,
    IReadOnlyList<ScientificAnalysisResult> Analyses,
    IReadOnlyList<ScientificAnalysisComparison> Comparisons);
