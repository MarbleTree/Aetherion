using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Aetherion.Application.Research.Historical;
using ScottPlot;

namespace Aetherion.Visualization;

public sealed record ForecastReplayChartRenderResult(
    string OutputPath,
    string PngSha256,
    int Width,
    int Height,
    int VisibleHistoricalSessionCount,
    DateOnly VisibleStartSession,
    DateOnly VisibleEndSession,
    string EffectiveTitle,
    ForecastReplayChartOptions EffectiveOptions,
    string ChartDataFingerprint,
    string ScottPlotVersion,
    ImmutableDictionary<string, string> NativeDependencyVersions,
    string OperatingSystem,
    string RuntimeFramework,
    string RuntimeIdentifier,
    string FontRenderConfiguration,
    string ReplayRequestFingerprint,
    string HistoricalImportFingerprint,
    string HistoricalResearchFingerprint,
    ImmutableArray<ForecastReplayChartDiagnostic> RenderingDiagnostics);

public sealed class ScottPlotForecastReplayRenderer
{
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];

    public ForecastReplayChartRenderResult Render(
        ForecastReplayChartData chartData,
        string outputPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chartData);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        cancellationToken.ThrowIfCancellationRequested();

        string fullOutputPath = Path.GetFullPath(outputPath);
        if (!string.Equals(Path.GetExtension(fullOutputPath), ".png", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Headless chart output must use a .png file extension.", nameof(outputPath));
        }

        string? outputDirectory = Path.GetDirectoryName(fullOutputPath);
        if (string.IsNullOrWhiteSpace(outputDirectory) || !Directory.Exists(outputDirectory))
        {
            throw new DirectoryNotFoundException("The PNG output directory must already exist.");
        }

        if (File.Exists(fullOutputPath))
        {
            throw new IOException("Chart output already exists; existing files are never overwritten.");
        }

        string temporaryPath = Path.Combine(
            outputDirectory,
            $".{Path.GetFileNameWithoutExtension(fullOutputPath)}.{Guid.NewGuid():N}.tmp.png");
        string scottPlotVersion = GetPackageVersion(typeof(Plot).Assembly);
        ImmutableDictionary<string, string> nativeDependencyVersions = GetNativeDependencyVersions();
        string effectiveTitle = BuildTitle(chartData);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            Plot plot = CreatePlot(chartData, effectiveTitle);
            plot.SavePng(temporaryPath, chartData.Options.Width, chartData.Options.Height);
            cancellationToken.ThrowIfCancellationRequested();

            string checksum = VerifyAndHashPng(temporaryPath, chartData.Options.Width, chartData.Options.Height);
            cancellationToken.ThrowIfCancellationRequested();

            ImmutableArray<ForecastReplayChartDiagnostic>.Builder diagnostics =
                ImmutableArray.CreateBuilder<ForecastReplayChartDiagnostic>(chartData.Diagnostics.Length + 1);
            diagnostics.AddRange(chartData.Diagnostics);
            diagnostics.Add(new ForecastReplayChartDiagnostic("chart.render_completed", "Headless PNG rendering completed and the staged image was published without overwriting an existing file."));

            ForecastReplayChartRenderResult result = new(
                fullOutputPath,
                checksum,
                chartData.Options.Width,
                chartData.Options.Height,
                chartData.VisibleHistoricalSessionCount,
                chartData.Sessions[chartData.VisibleStartOrdinal].SessionDate,
                chartData.Sessions[chartData.VisibleEndOrdinal].SessionDate,
                effectiveTitle,
                chartData.Options,
                chartData.ChartDataFingerprint,
                scottPlotVersion,
                nativeDependencyVersions,
                RuntimeInformation.OSDescription,
                RuntimeInformation.FrameworkDescription,
                RuntimeInformation.RuntimeIdentifier,
                "SkiaSharp with the default Skia font manager and operating-system font fallback; fonts are not pinned.",
                chartData.ReplayRequestFingerprint,
                chartData.HistoricalImportFingerprint,
                chartData.HistoricalResearchFingerprint,
                diagnostics.ToImmutable());
            File.Move(temporaryPath, fullOutputPath);
            return result;
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static Plot CreatePlot(ForecastReplayChartData chartData, string effectiveTitle)
    {
        Plot plot = new();
        double evaluationStart = chartData.ForecastOriginOrdinal + 0.5;
        double evaluationEnd = chartData.VisibleEndOrdinal + 0.5;
        var evaluationSpan = plot.Add.VerticalSpan(evaluationStart, evaluationEnd);
        evaluationSpan.FillStyle.Color = new Color("#EAF2F8");

        foreach (ForecastReplayChartSeries series in chartData.Series.Where(item => item.IsVisible))
        {
            if (series.Kind is ForecastReplayChartSeriesKind.Sma10 or ForecastReplayChartSeriesKind.Sma20)
            {
                AddMovingAverageSegments(plot, series, chartData);
            }
            else
            {
                AddSeries(plot, series, chartData.VisibleStartOrdinal, chartData.VisibleEndOrdinal, chartData.Options);
            }
        }

        var originLine = plot.Add.VerticalLine(chartData.ForecastOriginOrdinal);
        originLine.Color = new Color("#263238");
        originLine.LineWidth = 2;
        originLine.LinePattern = LinePattern.Dashed;
        originLine.Text = $"Origin {FormatDate(chartData.ForecastOriginDate)}";

        plot.Axes.AutoScale();
        double visibleLeft = chartData.VisibleStartOrdinal - 0.5;
        double visibleRight = chartData.VisibleEndOrdinal + 0.5;
        plot.Axes.SetLimits(visibleLeft, visibleRight);
        plot.Axes.Bottom.SetTicks(GetTickPositions(chartData), GetTickLabels(chartData));
        plot.XLabel("Scheduled trading session");
        plot.YLabel($"Normalized adjusted close ({chartData.Currency})");
        plot.Title(effectiveTitle);
        plot.ShowLegend(Edge.Bottom);
        return plot;
    }

    private static void AddMovingAverageSegments(Plot plot, ForecastReplayChartSeries series, ForecastReplayChartData chartData)
    {
        ForecastReplayChartPoint[] historicalPoints = series.Points
            .Where(point => point.SessionOrdinal >= chartData.VisibleStartOrdinal
                && point.SessionOrdinal <= chartData.ForecastOriginOrdinal)
            .ToArray();
        AddSeries(plot, series, historicalPoints, series.Style, chartData.Options);

        ForecastReplayChartPoint[] heldOutPoints = series.Points
            .Where(point => point.SessionOrdinal > chartData.ForecastOriginOrdinal
                && point.SessionOrdinal <= chartData.VisibleEndOrdinal)
            .ToArray();
        if (heldOutPoints.Length > 0 && series.PostOriginStyle is not null)
        {
            ForecastReplayChartSeries displayOnlySeries = series with
            {
                Label = $"{series.Label} post-origin (display-only)",
                Style = series.PostOriginStyle,
                PostOriginStyle = null,
                Points = heldOutPoints.ToImmutableArray()
            };
            AddSeries(plot, displayOnlySeries, heldOutPoints, series.PostOriginStyle, chartData.Options);
        }
    }

    private static void AddSeries(
        Plot plot,
        ForecastReplayChartSeries series,
        int visibleStartOrdinal,
        int visibleEndOrdinal,
        ForecastReplayChartOptions options)
    {
        ForecastReplayChartPoint[] points = series.Points
            .Where(point => point.SessionOrdinal >= visibleStartOrdinal && point.SessionOrdinal <= visibleEndOrdinal)
            .ToArray();
        AddSeries(plot, series, points, series.Style, options);
    }

    private static void AddSeries(
        Plot plot,
        ForecastReplayChartSeries series,
        IReadOnlyList<ForecastReplayChartPoint> points,
        ForecastReplayChartSeriesStyle style,
        ForecastReplayChartOptions options,
        bool includeLegend = true)
    {
        double[] x = points.Select(point => (double)point.SessionOrdinal).ToArray();
        double[] y = points.Select(point => point.Value.HasValue ? (double)point.Value.Value : double.NaN).ToArray();
        var scatter = plot.Add.Scatter(x, y);
        scatter.Color = new Color(style.ColorHex);
        scatter.LineWidth = options.LineWidth;
        scatter.LinePattern = ToScottPlotLinePattern(style.LinePattern);
        scatter.MarkerSize = GetMarkerSize(series.Kind, style.Marker, options);
        scatter.MarkerShape = ToScottPlotMarker(style.Marker);
        scatter.LegendText = includeLegend ? series.Label : string.Empty;
    }

    private static string BuildTitle(ForecastReplayChartData chartData)
    {
        string title = chartData.Options.Title ?? $"Historical forecast replay: {chartData.InstrumentSymbol}";
        string identity = $"{chartData.InstrumentSymbol} ({chartData.InstrumentIdentifier}; {chartData.Exchange})";
        string instrumentDetails = $"{identity} | Origin {FormatDate(chartData.ForecastOriginDate)} | {chartData.PriceBasis}; {chartData.PriceAdjustmentPolicy}; {chartData.Currency}";
        string trainingPolicy = DescribeTrainingWindow(chartData.TrainingWindow);
        string trainingData = chartData.TrainingWindow.ActualTrainingObservationCount.HasValue
            ? $"Actual model input: {chartData.TrainingWindow.ActualTrainingObservationCount.Value} observations, "
                + $"{FormatNullableDate(chartData.TrainingWindow.ActualTrainingStartSession)} through {FormatNullableDate(chartData.TrainingWindow.ActualTrainingEndSession)}"
            : "Actual model input: no model invocation supplied training observations";
        string source = $"Source {chartData.SourceMetadata.SourceIdentifier ?? "unspecified"}; retrieved {FormatTimestamp(chartData.SourceMetadata.SourceRetrievedAtUtc)}; availability {chartData.SourceMetadata.AvailabilityPolicy}; calendar {chartData.SourceMetadata.CalendarIdentifier}/{chartData.SourceMetadata.CalendarVersion}";
        string evidenceLimitation = "Single-origin results are descriptive and are not evidence of forecast superiority or profitability.";
        return string.Join('\n', title, instrumentDetails, $"{chartData.ResearchMode} | Training policy: {trainingPolicy}", trainingData, source, evidenceLimitation, chartData.ResearchIntegrityWarning);
    }

    private static string DescribeTrainingWindow(HistoricalForecastReplayTrainingWindow window)
    {
        string mode = window.RequestedPolicy.Mode.ToString();
        string limit = window.RequestedPolicy.MaximumLookbackTradingSessions.HasValue
            ? $"{window.RequestedPolicy.MaximumLookbackTradingSessions.Value} scheduled sessions"
            : "unbounded lookback";
        return $"{mode}, minimum {window.RequestedPolicy.MinimumObservationCount}, {limit}, missing sessions {window.RequestedPolicy.MissingSessionBehavior}";
    }

    private static double[] GetTickPositions(ForecastReplayChartData chartData)
    {
        SortedSet<int> ordinals = [];
        for (int ordinal = chartData.VisibleStartOrdinal; ordinal <= chartData.ForecastOriginOrdinal; ordinal += 10)
        {
            ordinals.Add(ordinal);
        }

        ordinals.Add(chartData.ForecastOriginOrdinal);
        for (int ordinal = chartData.ForecastOriginOrdinal + 1; ordinal <= chartData.VisibleEndOrdinal; ordinal++)
        {
            ordinals.Add(ordinal);
        }

        return ordinals.Select(ordinal => (double)ordinal).ToArray();
    }

    private static string[] GetTickLabels(ForecastReplayChartData chartData)
    {
        return GetTickPositions(chartData)
            .Select(position => FormatDate(chartData.Sessions[(int)position].SessionDate))
            .ToArray();
    }

    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static string FormatNullableDate(DateOnly? date) => date.HasValue ? FormatDate(date.Value) : "unavailable";

    private static string FormatTimestamp(DateTimeOffset? timestamp) => timestamp?.ToString("O", System.Globalization.CultureInfo.InvariantCulture) ?? "unknown";

    private static float GetMarkerSize(
        ForecastReplayChartSeriesKind kind,
        ForecastReplayChartMarker marker,
        ForecastReplayChartOptions options) => kind switch
    {
        ForecastReplayChartSeriesKind.ActualAdjustedClose => options.ActualMarkerSize,
        ForecastReplayChartSeriesKind.NaiveForecast or
            ForecastReplayChartSeriesKind.HistoricalDriftForecast or
            ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast => options.ForecastMarkerSize,
        _ => marker == ForecastReplayChartMarker.None ? 0 : options.ActualMarkerSize
    };

    private static LinePattern ToScottPlotLinePattern(ForecastReplayChartLinePattern pattern) => pattern switch
    {
        ForecastReplayChartLinePattern.Solid => LinePattern.Solid,
        ForecastReplayChartLinePattern.Dashed => LinePattern.Dashed,
        ForecastReplayChartLinePattern.Dotted => LinePattern.Dotted,
        ForecastReplayChartLinePattern.DenselyDashed => LinePattern.DenselyDashed,
        _ => throw new ArgumentOutOfRangeException(nameof(pattern), pattern, "Unsupported chart line pattern.")
    };

    private static MarkerShape ToScottPlotMarker(ForecastReplayChartMarker marker) => marker switch
    {
        ForecastReplayChartMarker.None => MarkerShape.None,
        ForecastReplayChartMarker.Circle => MarkerShape.FilledCircle,
        ForecastReplayChartMarker.Square => MarkerShape.FilledSquare,
        ForecastReplayChartMarker.Diamond => MarkerShape.FilledDiamond,
        _ => throw new ArgumentOutOfRangeException(nameof(marker), marker, "Unsupported chart marker.")
    };

    private static string VerifyAndHashPng(string path, int expectedWidth, int expectedHeight)
    {
        using FileStream stream = File.OpenRead(path);
        Span<byte> header = stackalloc byte[24];
        stream.ReadExactly(header);
        if (!header[..PngSignature.Length].SequenceEqual(PngSignature)
            || BinaryPrimitives.ReadInt32BigEndian(header[16..20]) != expectedWidth
            || BinaryPrimitives.ReadInt32BigEndian(header[20..24]) != expectedHeight)
        {
            throw new InvalidDataException("ScottPlot produced a PNG with an invalid signature or unexpected dimensions.");
        }

        stream.Position = 0;
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static ImmutableDictionary<string, string> GetNativeDependencyVersions()
    {
        ImmutableDictionary<string, string>.Builder versions = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        Assembly skiaSharp = Assembly.Load(new AssemblyName("SkiaSharp"));
        Assembly skiaSharpHarfBuzz = Assembly.Load(new AssemblyName("SkiaSharp.HarfBuzz"));
        Assembly harfBuzzSharp = Assembly.Load(new AssemblyName("HarfBuzzSharp"));
        string skiaSharpVersion = GetPackageVersion(skiaSharp);
        string skiaSharpHarfBuzzVersion = GetPackageVersion(skiaSharpHarfBuzz);
        string harfBuzzSharpVersion = GetPackageVersion(harfBuzzSharp);
        versions.Add("SkiaSharp", skiaSharpVersion);
        versions.Add("SkiaSharp.HarfBuzz", skiaSharpHarfBuzzVersion);
        versions.Add("HarfBuzzSharp", harfBuzzSharpVersion);

        if (OperatingSystem.IsWindows())
        {
            versions.Add("SkiaSharp.NativeAssets.Win32", skiaSharpVersion);
            versions.Add("HarfBuzzSharp.NativeAssets.Win32", harfBuzzSharpVersion);
        }
        else if (OperatingSystem.IsMacOS())
        {
            versions.Add("SkiaSharp.NativeAssets.macOS", skiaSharpVersion);
            versions.Add("HarfBuzzSharp.NativeAssets.macOS", harfBuzzSharpVersion);
        }
        else if (OperatingSystem.IsLinux())
        {
            versions.Add("SkiaSharp.NativeAssets.Linux.NoDependencies", skiaSharpVersion);
            versions.Add("HarfBuzzSharp.NativeAssets.Linux", harfBuzzSharpVersion);
        }
        else
        {
            throw new PlatformNotSupportedException("The active operating system has no declared SkiaSharp/HarfBuzz native package mapping.");
        }

        return versions.ToImmutable();
    }

    private static string GetPackageVersion(Assembly assembly)
    {
        string? informationalVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(informationalVersion))
        {
            throw new InvalidOperationException($"Assembly '{assembly.GetName().Name}' does not expose its package version.");
        }

        return informationalVersion.Split('+', 2)[0];
    }
}