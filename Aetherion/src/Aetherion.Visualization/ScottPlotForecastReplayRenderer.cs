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
    string EffectiveSubtitle,
    ImmutableArray<DateOnly> AxisLabelDates,
    ImmutableDictionary<string, string> ResearchMetadata,
    ForecastReplayChartOptions EffectiveOptions,
    string ChartDataFingerprint,
    string ScottPlotVersion,
    ForecastReplayDependencyMetadata DependencyMetadata,
    string OperatingSystem,
    string RuntimeFramework,
    string RuntimeIdentifier,
    string FontRenderConfiguration,
    string ReplayRequestFingerprint,
    string HistoricalImportFingerprint,
    string HistoricalResearchFingerprint,
    ImmutableArray<ForecastReplayChartDiagnostic> RenderingDiagnostics);

public sealed record ForecastReplayDependencyMetadata(
    ImmutableDictionary<string, string> ManagedAssemblyVersions,
    ImmutableDictionary<string, string> ResolvedNuGetPackageVersions,
    ImmutableDictionary<string, string> NativeAssetPackageVersions,
    ImmutableDictionary<string, string> NativeRuntimeVersions);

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
        ForecastReplayDependencyMetadata dependencyMetadata = GetDependencyMetadata();
        string scottPlotVersion = dependencyMetadata.ResolvedNuGetPackageVersions["ScottPlot"];
        string effectiveTitle = BuildTitle(chartData);
        string effectiveSubtitle = BuildSubtitle(chartData);
        ImmutableArray<DateOnly> axisLabelDates = GetAxisTicks(chartData)
            .Select(item => chartData.Sessions[item.SessionOrdinal].SessionDate)
            .ToImmutableArray();
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            Plot plot = CreatePlot(chartData, effectiveTitle, effectiveSubtitle);
            plot.SavePng(temporaryPath, chartData.Options.Width, chartData.Options.Height);
            cancellationToken.ThrowIfCancellationRequested();

            string checksum = VerifyAndHashPng(temporaryPath, chartData.Options.Width, chartData.Options.Height);
            cancellationToken.ThrowIfCancellationRequested();

            ImmutableArray<ForecastReplayChartDiagnostic>.Builder diagnostics =
                ImmutableArray.CreateBuilder<ForecastReplayChartDiagnostic>(chartData.Diagnostics.Length + 8);
            diagnostics.AddRange(chartData.Diagnostics);
            diagnostics.Add(new ForecastReplayChartDiagnostic(
                "chart.evaluation_region_vertical_x_span",
                "Evaluation targets use a vertical band spanning their horizontal-axis coordinates."));
            diagnostics.Add(new ForecastReplayChartDiagnostic(
                "chart.legend_external_panel",
                "The legend is rendered in a figure-edge panel outside the data area."));
            foreach (ForecastReplayChartSeries movingAverage in chartData.Series.Where(series =>
                series.Kind is ForecastReplayChartSeriesKind.Sma10 or ForecastReplayChartSeriesKind.Sma20))
            {
                if (movingAverage.IsVisible
                    && HasOriginAnchorForPostOriginSegment(movingAverage, chartData.ForecastOriginOrdinal, chartData.VisibleEndOrdinal))
                {
                    diagnostics.Add(new ForecastReplayChartDiagnostic(
                        "chart.sma_origin_anchor_added",
                        $"{movingAverage.Label} uses its available origin value as a visual anchor for the display-only post-origin segment."));
                }
            }

            foreach (ForecastReplayChartSeries forecastSeries in chartData.Series.Where(series =>
                series.IsVisible && series.Kind is (ForecastReplayChartSeriesKind.NaiveForecast
                    or ForecastReplayChartSeriesKind.HistoricalDriftForecast
                    or ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast)))
            {
                if (forecastSeries.Points.Count(point => point.Value.HasValue) == 1)
                {
                    diagnostics.Add(new ForecastReplayChartDiagnostic(
                        "chart.forecast_singleton_marker_added",
                        $"{forecastSeries.Label} has one available forecast; a distinct fallback marker keeps the isolated point visible."));
                }
            }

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
                effectiveSubtitle,
                axisLabelDates,
                BuildResearchMetadata(chartData),
                chartData.Options,
                chartData.ChartDataFingerprint,
                scottPlotVersion,
                dependencyMetadata,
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

    private static Plot CreatePlot(ForecastReplayChartData chartData, string effectiveTitle, string effectiveSubtitle)
    {
        Plot plot = new();
        double evaluationStart = chartData.ForecastOriginOrdinal + 0.5;
        double evaluationEnd = chartData.VisibleEndOrdinal + 0.5;
        // HorizontalSpan takes horizontal-axis values and fills the plot vertically; VerticalSpan shades a y-value range.
        var evaluationSpan = plot.Add.HorizontalSpan(evaluationStart, evaluationEnd);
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
        ImmutableArray<ForecastReplayChartAxisTick> axisTicks = GetAxisTicks(chartData);
        plot.Axes.Bottom.SetTicks(
            axisTicks.Select(item => (double)item.SessionOrdinal).ToArray(),
            axisTicks.Select(item => item.Label).ToArray());
        plot.XLabel("Historical observation index; forecast targets retain scheduled-session horizons");
        plot.YLabel($"{chartData.PriceBasis} ({chartData.Currency})");
        plot.Title($"{effectiveTitle}\n{effectiveSubtitle}\n{GetCompactIntegrityWarning(chartData)}");
        plot.ShowLegend(Edge.Right);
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
            ForecastReplayChartPoint? originAnchor = series.Points.SingleOrDefault(
                point => point.SessionOrdinal == chartData.ForecastOriginOrdinal && point.Value.HasValue);
            bool firstPostOriginIsAvailable = heldOutPoints[0].SessionOrdinal == chartData.ForecastOriginOrdinal + 1
                && heldOutPoints[0].Value.HasValue;
            ForecastReplayChartPoint[] displayPoints = originAnchor is not null && firstPostOriginIsAvailable
                ? [originAnchor, .. heldOutPoints]
                : heldOutPoints;
            ForecastReplayChartSeries displayOnlySeries = series with
            {
                Label = $"{series.Label} post-origin (display-only)",
                Style = series.PostOriginStyle,
                PostOriginStyle = null,
                Points = displayPoints.ToImmutableArray()
            };
            AddSeries(plot, displayOnlySeries, displayPoints, series.PostOriginStyle, chartData.Options);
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
        bool hasSingleForecastObservation = points.Count(point => point.Value.HasValue) == 1
            && series.Kind is ForecastReplayChartSeriesKind.NaiveForecast
                or ForecastReplayChartSeriesKind.HistoricalDriftForecast
                or ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast;
        scatter.MarkerSize = hasSingleForecastObservation
            ? Math.Max(options.ForecastMarkerSize, 5)
            : GetMarkerSize(series.Kind, style.Marker, options);
        scatter.MarkerShape = hasSingleForecastObservation && style.Marker == ForecastReplayChartMarker.None
            ? ToScottPlotMarker(GetFallbackForecastMarker(series.Kind))
            : ToScottPlotMarker(style.Marker);
        scatter.LegendText = includeLegend ? series.Label : string.Empty;
    }

    private static string BuildTitle(ForecastReplayChartData chartData)
    {
        return chartData.Options.Title
            ?? $"{(chartData.Options.View == ForecastReplayChartView.HistoricalOverview ? "Historical overview" : "Forecast detail")} - {chartData.InstrumentSymbol}";
    }

    private static string BuildSubtitle(ForecastReplayChartData chartData)
    {
        HistoricalForecastReplayTrainingWindow window = chartData.TrainingWindow;
        string training = window.ActualTrainingObservationCount.HasValue
            ? $"{window.RequestedPolicy.Mode}, n={window.ActualTrainingObservationCount.Value}"
            : $"{window.RequestedPolicy.Mode}, no model input";
        return $"{chartData.Exchange} | {FormatDate(chartData.ForecastOriginDate)} | Normalized adj. close ({chartData.Currency}; {chartData.PriceAdjustmentPolicy}) | {training}";
    }

    private static string GetCompactIntegrityWarning(ForecastReplayChartData chartData) =>
        chartData.ResearchMode == HistoricalResearchMode.Retrospective
            ? "RETROSPECTIVE — point-in-time availability unverified"
            : "STRICT cutoff applied — provider timestamps unauthenticated";

    private static ImmutableArray<ForecastReplayChartAxisTick> GetAxisTicks(ForecastReplayChartData chartData)
    {
        int visibleSessionSpan = chartData.VisibleEndOrdinal - chartData.VisibleStartOrdinal + 1;
        double plotWidth = chartData.Options.Width * 0.66;
        int sessionsBetweenLabels = Math.Max(1, (int)Math.Ceiling(76 * visibleSessionSpan / plotWidth));
        List<int> ordinals = [];
        int lastHistoricalLabelOrdinal = chartData.ForecastOriginOrdinal - sessionsBetweenLabels;
        for (int ordinal = chartData.VisibleStartOrdinal; ordinal <= lastHistoricalLabelOrdinal; ordinal += sessionsBetweenLabels)
        {
            ordinals.Add(ordinal);
        }

        if (ordinals.Count == 0 || ordinals[^1] != chartData.ForecastOriginOrdinal)
        {
            ordinals.Add(chartData.ForecastOriginOrdinal);
        }

        if (chartData.Options.View == ForecastReplayChartView.ForecastDetail)
        {
            for (int ordinal = chartData.ForecastOriginOrdinal + 1; ordinal <= chartData.VisibleEndOrdinal; ordinal++)
            {
                ordinals.Add(ordinal);
            }
        }
        else
        {
            double evaluationLabelSeparation = (chartData.VisibleEndOrdinal - chartData.ForecastOriginOrdinal) * plotWidth / visibleSessionSpan;
            if (evaluationLabelSeparation >= 76 && chartData.VisibleEndOrdinal > chartData.ForecastOriginOrdinal)
            {
                ordinals.Add(chartData.VisibleEndOrdinal);
            }
        }

        return ordinals.Distinct().Order()
            .Select(ordinal => new ForecastReplayChartAxisTick(
                ordinal,
                ordinal > chartData.ForecastOriginOrdinal && chartData.Options.View == ForecastReplayChartView.ForecastDetail
                    ? FormatCompactDate(chartData.Sessions[ordinal].SessionDate)
                    : FormatDate(chartData.Sessions[ordinal].SessionDate)))
            .ToImmutableArray();
    }

    private static bool HasOriginAnchorForPostOriginSegment(
        ForecastReplayChartSeries series,
        int originOrdinal,
        int visibleEndOrdinal)
    {
        return series.Points.Any(point => point.SessionOrdinal == originOrdinal && point.Value.HasValue)
            && series.Points.Any(point => point.SessionOrdinal == originOrdinal + 1 && point.Value.HasValue)
            && originOrdinal < visibleEndOrdinal;
    }

    private static ImmutableDictionary<string, string> BuildResearchMetadata(ForecastReplayChartData chartData)
    {
        ImmutableDictionary<string, string>.Builder metadata = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        metadata["instrument.id"] = chartData.InstrumentIdentifier;
        metadata["instrument.symbol"] = chartData.InstrumentSymbol;
        metadata["instrument.exchange"] = chartData.Exchange;
        metadata["instrument.currency"] = chartData.Currency;
        metadata["origin.date"] = FormatDate(chartData.ForecastOriginDate);
        metadata["price.basis"] = chartData.PriceBasis;
        metadata["price.adjustmentPolicy"] = chartData.PriceAdjustmentPolicy;
        metadata["research.mode"] = chartData.ResearchMode.ToString();
        metadata["research.integrityWarning"] = chartData.ResearchIntegrityWarning;
        metadata["research.interpretation"] = "A single-origin replay is descriptive and is not evidence of forecast superiority or profitability.";
        metadata["research.provenanceLimitations"] = string.Join(Environment.NewLine, chartData.ProvenanceLimitations);
        metadata["training.requestedPolicy"] = System.Text.Json.JsonSerializer.Serialize(chartData.TrainingWindow.RequestedPolicy);
        metadata["training.expectedStart"] = FormatNullableDate(chartData.TrainingWindow.ExpectedStartSession);
        metadata["training.expectedEnd"] = FormatDate(chartData.TrainingWindow.ExpectedEndSession);
        metadata["training.expectedScheduledSessions"] = chartData.TrainingWindow.ExpectedScheduledSessionCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        metadata["training.availableEligibleObservations"] = chartData.TrainingWindow.AvailableEligibleObservationCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        metadata["training.originAvailable"] = chartData.TrainingWindow.OriginAvailable.ToString();
        metadata["training.originStatus"] = chartData.TrainingWindow.OriginStatus.ToString();
        metadata["training.windowEligible"] = chartData.TrainingWindow.TrainingWindowEligible.ToString();
        metadata["training.actualObservationCount"] = chartData.TrainingWindow.ActualTrainingObservationCount?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "unavailable";
        metadata["training.actualStart"] = FormatNullableDate(chartData.TrainingWindow.ActualTrainingStartSession);
        metadata["training.actualEnd"] = FormatNullableDate(chartData.TrainingWindow.ActualTrainingEndSession);
        metadata["training.modelExecutions"] = System.Text.Json.JsonSerializer.Serialize(chartData.TrainingWindow.ModelExecutions);
        metadata["training.diagnostics"] = System.Text.Json.JsonSerializer.Serialize(chartData.TrainingWindow.Diagnostics);
        metadata["source.metadata"] = System.Text.Json.JsonSerializer.Serialize(chartData.SourceMetadata);
        metadata["display.requestedStart"] = FormatDate(chartData.RequestedDisplayStartSession);
        metadata["display.requestedWarmupStart"] = FormatDate(chartData.RequestedWarmupStartSession);
        metadata["display.firstAvailableEligibleObservation"] = FormatNullableDate(chartData.FirstAvailableEligibleHistoricalSession);
        metadata["display.visibleHistoricalSessionCount"] = chartData.VisibleHistoricalSessionCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        metadata["display.view"] = chartData.Options.View.ToString();
        metadata["display.evaluationRegionOrientation"] = "Vertical band over horizontal target coordinates";
        metadata["display.legendPlacement"] = "Right edge panel outside data area";
        metadata["display.missingExpectedSessionCount"] = chartData.MissingExpectedSessions.Length.ToString(System.Globalization.CultureInfo.InvariantCulture);
        metadata["display.missingExpectedSessions"] = System.Text.Json.JsonSerializer.Serialize(chartData.MissingExpectedSessions);
        metadata["display.observationDateMap"] = System.Text.Json.JsonSerializer.Serialize(chartData.ObservationSequence.Observations.Select(observation => new
        {
            observation.ObservationIndex,
            sessionDate = FormatDate(observation.SessionDate),
            observation.SourceObservationIdentity,
            observation.EligibleAtResearchCutoff
        }));
        metadata["display.axisLabelDates"] = System.Text.Json.JsonSerializer.Serialize(GetAxisTicks(chartData).Select(item => chartData.Sessions[item.SessionOrdinal].SessionDate));
        metadata["display.scheduledTargetDates"] = System.Text.Json.JsonSerializer.Serialize(chartData.Sessions
            .Where(session => session.IsEvaluationTarget)
            .Select(session => session.SessionDate));
        metadata["replay.requestFingerprint"] = chartData.ReplayRequestFingerprint;
        metadata["historical.importFingerprint"] = chartData.HistoricalImportFingerprint;
        metadata["historical.researchFingerprint"] = chartData.HistoricalResearchFingerprint;
        foreach (ForecastReplayChartModelMetadata model in chartData.Models)
        {
            metadata[$"model.{model.ModelIdentifier}.version"] = model.ModelVersion;
            metadata[$"model.{model.ModelIdentifier}.configuration"] = model.CanonicalConfiguration;
        }

        return metadata.ToImmutable();
    }

    private static ForecastReplayChartMarker GetFallbackForecastMarker(ForecastReplayChartSeriesKind kind) => kind switch
    {
        ForecastReplayChartSeriesKind.NaiveForecast => ForecastReplayChartMarker.Circle,
        ForecastReplayChartSeriesKind.HistoricalDriftForecast => ForecastReplayChartMarker.Square,
        ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast => ForecastReplayChartMarker.Diamond,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Only forecast series have fallback markers.")
    };

    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static string FormatCompactDate(DateOnly date) => date.ToString("MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static string FormatNullableDate(DateOnly? date) => date.HasValue ? FormatDate(date.Value) : "unavailable";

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

    private static ForecastReplayDependencyMetadata GetDependencyMetadata()
    {
        ImmutableDictionary<string, string>.Builder managedVersions = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        Assembly scottPlot = typeof(Plot).Assembly;
        Assembly skiaSharp = Assembly.Load(new AssemblyName("SkiaSharp"));
        Assembly skiaSharpHarfBuzz = Assembly.Load(new AssemblyName("SkiaSharp.HarfBuzz"));
        Assembly harfBuzzSharp = Assembly.Load(new AssemblyName("HarfBuzzSharp"));
        managedVersions.Add("ScottPlot", FormatAssemblyVersion(scottPlot));
        managedVersions.Add("SkiaSharp", FormatAssemblyVersion(skiaSharp));
        managedVersions.Add("SkiaSharp.HarfBuzz", FormatAssemblyVersion(skiaSharpHarfBuzz));
        managedVersions.Add("HarfBuzzSharp", FormatAssemblyVersion(harfBuzzSharp));

        string? skiaNativePackage;
        string? harfBuzzNativePackage;
        if (OperatingSystem.IsWindows())
        {
            skiaNativePackage = "SkiaSharp.NativeAssets.Win32";
            harfBuzzNativePackage = "HarfBuzzSharp.NativeAssets.Win32";
        }
        else if (OperatingSystem.IsMacOS())
        {
            skiaNativePackage = "SkiaSharp.NativeAssets.macOS";
            harfBuzzNativePackage = "HarfBuzzSharp.NativeAssets.macOS";
        }
        else if (OperatingSystem.IsLinux())
        {
            skiaNativePackage = "SkiaSharp.NativeAssets.Linux.NoDependencies";
            harfBuzzNativePackage = "HarfBuzzSharp.NativeAssets.Linux";
        }
        else
        {
            skiaNativePackage = null;
            harfBuzzNativePackage = null;
        }

        HashSet<string> expectedPackageNames = new(StringComparer.Ordinal)
        {
            "ScottPlot",
            "SkiaSharp",
            "SkiaSharp.HarfBuzz",
            "HarfBuzzSharp"
        };
        if (skiaNativePackage is not null && harfBuzzNativePackage is not null)
        {
            expectedPackageNames.Add(skiaNativePackage);
            expectedPackageNames.Add(harfBuzzNativePackage);
        }

        ImmutableDictionary<string, string>.Builder resolvedPackages = ReadResolvedPackageVersions(expectedPackageNames);
        ImmutableDictionary<string, string>.Builder nativeAssets = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        if (skiaNativePackage is not null && harfBuzzNativePackage is not null)
        {
            nativeAssets.Add(skiaNativePackage, resolvedPackages[skiaNativePackage]);
            nativeAssets.Add(harfBuzzNativePackage, resolvedPackages[harfBuzzNativePackage]);
        }

        ImmutableDictionary<string, string> nativeRuntimeVersions = ImmutableDictionary<string, string>.Empty
            .Add("SkiaSharp", "unavailable: native runtime version is not exposed by the managed API")
            .Add("HarfBuzzSharp", "unavailable: native runtime version is not exposed by the managed API");

        return new ForecastReplayDependencyMetadata(
            managedVersions.ToImmutable(),
            resolvedPackages.ToImmutable(),
            nativeAssets.ToImmutable(),
            nativeRuntimeVersions);
    }

    private static ImmutableDictionary<string, string>.Builder ReadResolvedPackageVersions(HashSet<string> expectedPackageNames)
    {
        ImmutableDictionary<string, string>.Builder versions = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        foreach (string depsPath in GetDependencyFiles())
        {
            if (!File.Exists(depsPath))
            {
                continue;
            }

            using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(depsPath));
            if (!document.RootElement.TryGetProperty("libraries", out System.Text.Json.JsonElement libraries))
            {
                continue;
            }

            foreach (System.Text.Json.JsonProperty library in libraries.EnumerateObject())
            {
                int separator = library.Name.LastIndexOf('/');
                if (separator <= 0)
                {
                    continue;
                }

                string packageName = library.Name[..separator];
                if (expectedPackageNames.Contains(packageName))
                {
                    versions[packageName] = library.Name[(separator + 1)..];
                }
            }
        }

        foreach (string packageName in expectedPackageNames)
        {
            if (!versions.ContainsKey(packageName))
            {
                versions.Add(packageName, "unavailable");
            }
        }

        return versions;
    }

    private static IEnumerable<string> GetDependencyFiles()
    {
        object? configuredFiles = AppContext.GetData("APP_CONTEXT_DEPS_FILES");
        if (configuredFiles is string configuredPathList)
        {
            foreach (string path in configuredPathList.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                yield return path;
            }
        }
        else if (configuredFiles is string[] configuredPaths)
        {
            foreach (string path in configuredPaths)
            {
                yield return path;
            }
        }

        Assembly? entryAssembly = Assembly.GetEntryAssembly();
        if (!string.IsNullOrWhiteSpace(entryAssembly?.Location))
        {
            yield return Path.ChangeExtension(entryAssembly.Location, ".deps.json");
        }
    }

    private static string FormatAssemblyVersion(Assembly assembly) => assembly.GetName().Version?.ToString() ?? "unavailable";

    private sealed record ForecastReplayChartAxisTick(int SessionOrdinal, string Label);
}