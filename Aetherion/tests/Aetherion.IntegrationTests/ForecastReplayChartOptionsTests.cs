using Aetherion.Visualization;

namespace Aetherion.IntegrationTests;

public sealed class ForecastReplayChartOptionsTests
{
    [Theory]
    [InlineData(639, 900)]
    [InlineData(4097, 900)]
    [InlineData(1600, 479)]
    [InlineData(1600, 2161)]
    [InlineData(4096, 2160)]
    public void Constructor_RejectsDimensionsOutsideResourceLimits(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ForecastReplayChartOptions(width: width, height: height));
    }

    [Fact]
    public void Constructor_RejectsOverlongMainTitle()
    {
        Assert.Throws<ArgumentException>(() => new ForecastReplayChartOptions(title: new string('x', ForecastReplayChartOptions.MaximumTitleLength + 1)));
    }

    [Fact]
    public void Constructor_RejectsUnsupportedAndDuplicateVisibleModels()
    {
        Assert.Throws<ArgumentException>(() => new ForecastReplayChartOptions(visibleModels: ["baseline.naive", "baseline.naive"]));
        Assert.Throws<ArgumentException>(() => new ForecastReplayChartOptions(visibleModels: ["other.model"]));
    }

    [Fact]
    public void Constructor_RejectsInvalidSeriesColorsAndIndistinguishableForecastStyles()
    {
        Assert.Throws<ArgumentException>(() => new ForecastReplayChartOptions(seriesStyles: new Dictionary<ForecastReplayChartSeriesKind, ForecastReplayChartSeriesStyle>
        {
            [ForecastReplayChartSeriesKind.Sma10] = new("blue", ForecastReplayChartLinePattern.Solid, ForecastReplayChartMarker.None)
        }));

        ForecastReplayChartSeriesStyle sameStyle = new("#111111", ForecastReplayChartLinePattern.Solid, ForecastReplayChartMarker.Circle);
        Assert.Throws<ArgumentException>(() => new ForecastReplayChartOptions(seriesStyles: new Dictionary<ForecastReplayChartSeriesKind, ForecastReplayChartSeriesStyle>
        {
            [ForecastReplayChartSeriesKind.NaiveForecast] = sameStyle,
            [ForecastReplayChartSeriesKind.HistoricalDriftForecast] = sameStyle,
            [ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast] = sameStyle
        }));

        ForecastReplayChartOptions singleVisibleModel = new(
            visibleModels: ["baseline.naive"],
            seriesStyles: new Dictionary<ForecastReplayChartSeriesKind, ForecastReplayChartSeriesStyle>
            {
                [ForecastReplayChartSeriesKind.NaiveForecast] = sameStyle,
                [ForecastReplayChartSeriesKind.HistoricalDriftForecast] = sameStyle,
                [ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast] = sameStyle
            });
        Assert.Single(singleVisibleModel.VisibleModels);
    }

    [Fact]
    public void Constructor_RequiresVisibleNumericalSeriesAndDistinctLinesWhenForecastMarkersAreDisabled()
    {
        Assert.Throws<ArgumentException>(() => new ForecastReplayChartOptions(
            visibleModels: [],
            showActualAdjustedClose: false,
            showActualHeldOutAdjustedClose: false,
            showSma10: false,
            showSma20: false));

        ForecastReplayChartSeriesStyle samePattern = new("#111111", ForecastReplayChartLinePattern.Solid, ForecastReplayChartMarker.Circle);
        Assert.Throws<ArgumentException>(() => new ForecastReplayChartOptions(
            forecastMarkerSize: 0,
            seriesStyles: new Dictionary<ForecastReplayChartSeriesKind, ForecastReplayChartSeriesStyle>
            {
                [ForecastReplayChartSeriesKind.NaiveForecast] = samePattern,
                [ForecastReplayChartSeriesKind.HistoricalDriftForecast] = samePattern with { Marker = ForecastReplayChartMarker.Square },
                [ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast] = samePattern with { Marker = ForecastReplayChartMarker.Diamond }
            }));

        ForecastReplayChartOptions lineOnly = new(forecastMarkerSize: 0);
        Assert.Equal(3, new[]
        {
            lineOnly.SeriesStyles[ForecastReplayChartSeriesKind.NaiveForecast].LinePattern,
            lineOnly.SeriesStyles[ForecastReplayChartSeriesKind.HistoricalDriftForecast].LinePattern,
            lineOnly.SeriesStyles[ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast].LinePattern
        }.Distinct().Count());
    }

    [Fact]
    public void Constructor_RejectsPostOriginMovingAveragePatternMatchingHistoricalPattern()
    {
        Assert.Throws<ArgumentException>(() => new ForecastReplayChartOptions(
            postOriginMovingAverageLinePattern: ForecastReplayChartLinePattern.Solid));
    }

    [Fact]
    public void Constructor_NormalizesSupportedHexColorsAndKeepsAllThreeModelsVisibleByDefault()
    {
        ForecastReplayChartOptions options = new(seriesStyles: new Dictionary<ForecastReplayChartSeriesKind, ForecastReplayChartSeriesStyle>
        {
            [ForecastReplayChartSeriesKind.Sma10] = new("#abcdef", ForecastReplayChartLinePattern.Solid, ForecastReplayChartMarker.None)
        });

        Assert.Equal("#ABCDEF", options.SeriesStyles[ForecastReplayChartSeriesKind.Sma10].ColorHex);
        Assert.Equal(3, options.VisibleModels.Count);
        Assert.True(options.ShowSma10);
        Assert.True(options.ShowSma20);
    }

    [Fact]
    public void Constructor_AcceptsMinimumSupportedDimensions()
    {
        ForecastReplayChartOptions options = new(width: 640, height: 480);

        Assert.Equal(640, options.Width);
        Assert.Equal(480, options.Height);
    }

    [Fact]
    public void Constructor_ForecastDetailDefaultsToObservationFocusedSeries()
    {
        ForecastReplayChartOptions options = new(view: ForecastReplayChartView.ForecastDetail);

        Assert.Equal(ForecastReplayChartView.ForecastDetail, options.View);
        Assert.False(options.ShowSma10);
        Assert.False(options.ShowSma20);
        Assert.True(options.ShowActualAdjustedClose);
        Assert.True(options.ShowActualHeldOutAdjustedClose);
    }

    [Fact]
    public void Constructor_RejectsUnsupportedChartView()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ForecastReplayChartOptions(view: (ForecastReplayChartView)int.MaxValue));
    }
}