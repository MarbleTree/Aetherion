using System.Collections.Immutable;

namespace Aetherion.Visualization;

public enum ForecastReplayChartSeriesKind
{
    ActualAdjustedClose = 0,
    Sma10 = 1,
    Sma20 = 2,
    NaiveForecast = 3,
    HistoricalDriftForecast = 4,
    TensorSpaceHarmonicForecast = 5,
    ActualHeldOutAdjustedClose = 6
}

public enum ForecastReplayChartLinePattern
{
    Solid = 0,
    Dashed = 1,
    Dotted = 2,
    DenselyDashed = 3
}

public enum ForecastReplayChartMarker
{
    None = 0,
    Circle = 1,
    Square = 2,
    Diamond = 3
}

public enum ForecastReplayChartView
{
    HistoricalOverview = 0,
    ForecastDetail = 1
}

public sealed record ForecastReplayChartSeriesStyle(
    string ColorHex,
    ForecastReplayChartLinePattern LinePattern,
    ForecastReplayChartMarker Marker);

public sealed class ForecastReplayChartOptions
{
    public const int MinimumWidth = 640;
    public const int MinimumHeight = 480;
    public const int DefaultWidth = 1600;
    public const int DefaultHeight = 900;
    public const int MaximumWidth = 4096;
    public const int MaximumHeight = 2160;
    public const long MaximumPixelCount = 8_000_000;
    public const int MaximumVisibleHistoricalObservations = 10_000;
    public const int MaximumVisibleHistoricalSessions = MaximumVisibleHistoricalObservations;
    public const int MaximumTitleLength = 80;

    private static readonly ImmutableHashSet<string> SupportedModels = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "baseline.naive",
        "baseline.drift",
        "tensorspace.harmonic");

    private static readonly ImmutableDictionary<ForecastReplayChartSeriesKind, ForecastReplayChartSeriesStyle> DefaultStyles =
        new Dictionary<ForecastReplayChartSeriesKind, ForecastReplayChartSeriesStyle>
        {
            [ForecastReplayChartSeriesKind.ActualAdjustedClose] = new("#1565C0", ForecastReplayChartLinePattern.Solid, ForecastReplayChartMarker.Circle),
            [ForecastReplayChartSeriesKind.Sma10] = new("#EF6C00", ForecastReplayChartLinePattern.Solid, ForecastReplayChartMarker.None),
            [ForecastReplayChartSeriesKind.Sma20] = new("#2E7D32", ForecastReplayChartLinePattern.Solid, ForecastReplayChartMarker.None),
            [ForecastReplayChartSeriesKind.NaiveForecast] = new("#6A1B9A", ForecastReplayChartLinePattern.Dashed, ForecastReplayChartMarker.Circle),
            [ForecastReplayChartSeriesKind.HistoricalDriftForecast] = new("#C62828", ForecastReplayChartLinePattern.DenselyDashed, ForecastReplayChartMarker.Square),
            [ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast] = new("#00838F", ForecastReplayChartLinePattern.Dotted, ForecastReplayChartMarker.Diamond),
            [ForecastReplayChartSeriesKind.ActualHeldOutAdjustedClose] = new("#1565C0", ForecastReplayChartLinePattern.Dotted, ForecastReplayChartMarker.Square)
        }.ToImmutableDictionary();

    public ForecastReplayChartOptions(
        int width = DefaultWidth,
        int height = DefaultHeight,
        int? historicalDisplaySessionCount = null,
        string? title = null,
        IEnumerable<string>? visibleModels = null,
        bool showActualAdjustedClose = true,
        bool? showSma10 = null,
        bool? showSma20 = null,
        IReadOnlyDictionary<ForecastReplayChartSeriesKind, ForecastReplayChartSeriesStyle>? seriesStyles = null,
        ForecastReplayChartLinePattern postOriginMovingAverageLinePattern = ForecastReplayChartLinePattern.Dotted,
        float lineWidth = 2.5f,
        float actualMarkerSize = 5,
        float forecastMarkerSize = 9,
        ForecastReplayChartView view = ForecastReplayChartView.HistoricalOverview,
        bool showActualHeldOutAdjustedClose = true,
        int? historicalDisplayObservationCount = null)
    {
        if (width is < MinimumWidth or > MaximumWidth)
        {
            throw new ArgumentOutOfRangeException(nameof(width), $"Chart width must be between {MinimumWidth} and {MaximumWidth} pixels.");
        }

        if (height is < MinimumHeight or > MaximumHeight)
        {
            throw new ArgumentOutOfRangeException(nameof(height), $"Chart height must be between {MinimumHeight} and {MaximumHeight} pixels.");
        }

        if ((long)width * height > MaximumPixelCount)
        {
            throw new ArgumentOutOfRangeException(nameof(width), $"Chart allocation must not exceed {MaximumPixelCount:N0} pixels.");
        }

        if (historicalDisplaySessionCount.HasValue && historicalDisplayObservationCount.HasValue)
        {
            throw new ArgumentException("Specify the visible history range once, using observation-count semantics.", nameof(historicalDisplayObservationCount));
        }

        int? requestedObservationCount = historicalDisplayObservationCount ?? historicalDisplaySessionCount;
        if (requestedObservationCount is < 1 or > MaximumVisibleHistoricalObservations)
        {
            throw new ArgumentOutOfRangeException(
                historicalDisplayObservationCount.HasValue ? nameof(historicalDisplayObservationCount) : nameof(historicalDisplaySessionCount),
                $"Visible history must be between 1 and {MaximumVisibleHistoricalObservations} eligible observations.");
        }

        if (title is not null && (string.IsNullOrWhiteSpace(title) || title.Length > MaximumTitleLength || title.Any(char.IsControl)))
        {
            throw new ArgumentException($"Chart title must be non-empty, at most {MaximumTitleLength} characters, and contain no control characters.", nameof(title));
        }

        if (!Enum.IsDefined(postOriginMovingAverageLinePattern))
        {
            throw new ArgumentOutOfRangeException(nameof(postOriginMovingAverageLinePattern));
        }

        if (!Enum.IsDefined(view))
        {
            throw new ArgumentOutOfRangeException(nameof(view));
        }

        if (!float.IsFinite(lineWidth) || lineWidth is < 0.5f or > 8f
            || !float.IsFinite(actualMarkerSize) || actualMarkerSize is < 0 or > 20
            || !float.IsFinite(forecastMarkerSize) || forecastMarkerSize is < 0 or > 24)
        {
            throw new ArgumentOutOfRangeException(nameof(lineWidth), "Line and marker sizes are outside supported presentation limits.");
        }

        Width = width;
        Height = height;
        HistoricalDisplayObservationCount = requestedObservationCount;
        Title = title;
        View = view;
        VisibleModels = NormalizeVisibleModels(visibleModels);
        ShowActualAdjustedClose = showActualAdjustedClose;
        ShowActualHeldOutAdjustedClose = showActualHeldOutAdjustedClose;
        ShowSma10 = showSma10 ?? view == ForecastReplayChartView.HistoricalOverview;
        ShowSma20 = showSma20 ?? view == ForecastReplayChartView.HistoricalOverview;
        PostOriginMovingAverageLinePattern = postOriginMovingAverageLinePattern;
        LineWidth = lineWidth;
        ActualMarkerSize = actualMarkerSize;
        ForecastMarkerSize = forecastMarkerSize;
        SeriesStyles = MergeStyles(seriesStyles);
        EnsureNumericalSeriesVisible();
        EnsureForecastStylesAreDistinct(SeriesStyles, ForecastMarkerSize);
        EnsureMovingAverageStylesAreDistinct(SeriesStyles, PostOriginMovingAverageLinePattern);
    }

    public int Width { get; }

    public int Height { get; }

    public int? HistoricalDisplayObservationCount { get; }

    public int? HistoricalDisplaySessionCount => HistoricalDisplayObservationCount;

    public string? Title { get; }

    public ForecastReplayChartView View { get; }

    public ImmutableHashSet<string> VisibleModels { get; }

    public bool ShowActualAdjustedClose { get; }

    public bool ShowActualHeldOutAdjustedClose { get; }

    public bool ShowSma10 { get; }

    public bool ShowSma20 { get; }

    public ForecastReplayChartLinePattern PostOriginMovingAverageLinePattern { get; }

    public float LineWidth { get; }

    public float ActualMarkerSize { get; }

    public float ForecastMarkerSize { get; }

    public ImmutableDictionary<ForecastReplayChartSeriesKind, ForecastReplayChartSeriesStyle> SeriesStyles { get; }

    internal static ImmutableHashSet<string> AllSupportedModels => SupportedModels;

    private static ImmutableHashSet<string> NormalizeVisibleModels(IEnumerable<string>? visibleModels)
    {
        if (visibleModels is null)
        {
            return SupportedModels;
        }

        ImmutableHashSet<string>.Builder models = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        foreach (string model in visibleModels)
        {
            if (string.IsNullOrWhiteSpace(model))
            {
                throw new ArgumentException("Visible model identifiers must be non-empty.", nameof(visibleModels));
            }

            string normalized = model.Trim();
            if (!SupportedModels.Contains(normalized) || !models.Add(normalized))
            {
                throw new ArgumentException($"Visible model '{normalized}' is unsupported or duplicated.", nameof(visibleModels));
            }
        }

        return models.ToImmutable();
    }

    private static ImmutableDictionary<ForecastReplayChartSeriesKind, ForecastReplayChartSeriesStyle> MergeStyles(
        IReadOnlyDictionary<ForecastReplayChartSeriesKind, ForecastReplayChartSeriesStyle>? suppliedStyles)
    {
        ImmutableDictionary<ForecastReplayChartSeriesKind, ForecastReplayChartSeriesStyle>.Builder styles = DefaultStyles.ToBuilder();
        if (suppliedStyles is not null)
        {
            foreach ((ForecastReplayChartSeriesKind kind, ForecastReplayChartSeriesStyle style) in suppliedStyles)
            {
                if (!Enum.IsDefined(kind) || style is null)
                {
                    throw new ArgumentException("Series styles must use supported series identifiers and non-null values.", nameof(suppliedStyles));
                }

                if (!Enum.IsDefined(style.LinePattern) || !Enum.IsDefined(style.Marker))
                {
                    throw new ArgumentException("Series style contains an unsupported line pattern or marker.", nameof(suppliedStyles));
                }

                styles[kind] = style with { ColorHex = NormalizeColor(style.ColorHex, nameof(suppliedStyles)) };
            }
        }

        return styles.ToImmutable();
    }

    private static string NormalizeColor(string colorHex, string parameterName)
    {
        if (colorHex is null || colorHex.Length != 7 || colorHex[0] != '#'
            || colorHex.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") >= 0)
        {
            throw new ArgumentException("Series colors must be six-digit hexadecimal values in #RRGGBB form.", parameterName);
        }

        return colorHex.ToUpperInvariant();
    }

    private void EnsureNumericalSeriesVisible()
    {
        if (!ShowActualAdjustedClose && !ShowActualHeldOutAdjustedClose && !ShowSma10 && !ShowSma20 && VisibleModels.Count == 0)
        {
            throw new ArgumentException("At least one numerical chart series must be visible.");
        }
    }

    private void EnsureForecastStylesAreDistinct(
        ImmutableDictionary<ForecastReplayChartSeriesKind, ForecastReplayChartSeriesStyle> styles,
        float forecastMarkerSize)
    {
        (ForecastReplayChartSeriesKind Kind, string Model)[] forecastSeries =
        [
            (ForecastReplayChartSeriesKind.NaiveForecast, "baseline.naive"),
            (ForecastReplayChartSeriesKind.HistoricalDriftForecast, "baseline.drift"),
            (ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast, "tensorspace.harmonic")
        ];
        ForecastReplayChartSeriesStyle[] forecastStyles = forecastSeries
            .Where(item => VisibleModels.Contains(item.Model))
            .Select(item => styles[item.Kind])
            .ToArray();
        bool markersVisible = forecastMarkerSize > 0
            && forecastStyles.All(style => style.Marker != ForecastReplayChartMarker.None);
        for (int first = 0; first < forecastStyles.Length; first++)
        {
            for (int second = first + 1; second < forecastStyles.Length; second++)
            {
                bool linePatternDiffers = forecastStyles[first].LinePattern != forecastStyles[second].LinePattern;
                bool markerDiffers = markersVisible && forecastStyles[first].Marker != forecastStyles[second].Marker;
                if (!linePatternDiffers && !markerDiffers)
                {
                    throw new ArgumentException(
                        "Visible forecast models must differ by line pattern, or by marker shape when all forecast markers are enabled.",
                        nameof(styles));
                }
            }
        }
    }

    private void EnsureMovingAverageStylesAreDistinct(
        ImmutableDictionary<ForecastReplayChartSeriesKind, ForecastReplayChartSeriesStyle> styles,
        ForecastReplayChartLinePattern postOriginPattern)
    {
        if ((ShowSma10 && styles[ForecastReplayChartSeriesKind.Sma10].LinePattern == postOriginPattern)
            || (ShowSma20 && styles[ForecastReplayChartSeriesKind.Sma20].LinePattern == postOriginPattern))
        {
            throw new ArgumentException("Visible post-origin moving averages must use a different line pattern from their historical segments.", "postOriginMovingAverageLinePattern");
        }
    }
}