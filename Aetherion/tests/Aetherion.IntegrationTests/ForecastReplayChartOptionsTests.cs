using Aetherion.Visualization;

namespace Aetherion.IntegrationTests;

public sealed class ForecastReplayChartOptionsTests
{
    [Theory]
    [InlineData(319, 900)]
    [InlineData(4097, 900)]
    [InlineData(1600, 239)]
    [InlineData(1600, 2161)]
    [InlineData(4096, 2160)]
    public void Constructor_RejectsDimensionsOutsideResourceLimits(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ForecastReplayChartOptions(width: width, height: height));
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
}