using System.Collections.Immutable;

namespace Aetherion.Visualization;

public enum ScientificChartKind
{
    SignalComparison,
    FrequencySpectrum,
    WaveDecomposition,
    DynamicFidelity,
    EndpointDetail,
    ConfigurationComparison,
}

public sealed class ScientificVisualizationOptions
{
    public const int DefaultWidth = 1600;
    public const int DefaultHeight = 900;
    public const int DefaultEndpointDisplayLength = 10;
    public const int DefaultMaximumVisibleComponents = 8;

    public ScientificVisualizationOptions(
        int width = DefaultWidth,
        int height = DefaultHeight,
        int endpointDisplayLength = DefaultEndpointDisplayLength,
        int maximumVisibleComponents = DefaultMaximumVisibleComponents,
        IReadOnlyDictionary<long, DateOnly>? dateLabels = null)
    {
        if (width is < 640 or > 4096)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Chart width must be between 640 and 4096 pixels.");
        }

        if (height is < 480 or > 2160 || (long)width * height > 8_000_000)
        {
            throw new ArgumentOutOfRangeException(nameof(height), "Chart height or total image area exceeds the supported image limits.");
        }

        if (endpointDisplayLength <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(endpointDisplayLength));
        }

        if (maximumVisibleComponents is < 1 or > 64)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumVisibleComponents), "Visible component count must be between 1 and 64.");
        }

        Width = width;
        Height = height;
        EndpointDisplayLength = endpointDisplayLength;
        MaximumVisibleComponents = maximumVisibleComponents;
        DateLabels = dateLabels is null
            ? ImmutableDictionary<long, DateOnly>.Empty
            : dateLabels.ToImmutableDictionary();
    }

    public int Width { get; }

    public int Height { get; }

    public int EndpointDisplayLength { get; }

    public int MaximumVisibleComponents { get; }

    public ImmutableDictionary<long, DateOnly> DateLabels { get; }
}

public sealed record ScientificChartArtifact(
    string ChartType,
    string OutputPath,
    string? ConfigurationId,
    string SupportId,
    string? DomainId,
    string? Unit,
    long? FirstAbsoluteObservationCoordinate,
    long? LastAbsoluteObservationCoordinate,
    int DisplayedComponentCount,
    int OmittedComponentCount,
    string AvailabilityStatus,
    string? AvailabilityReason)
{
    public IReadOnlyList<ScientificConfigurationChartCoverage> ConfigurationCoverage { get; init; } =
        Array.Empty<ScientificConfigurationChartCoverage>();
}

public sealed record ScientificConfigurationChartCoverage(
    string ConfigurationId,
    bool Displayed,
    string? OmissionReason);

public sealed record ScientificVisualizationResult(
    IReadOnlyList<ScientificChartArtifact> Charts);
