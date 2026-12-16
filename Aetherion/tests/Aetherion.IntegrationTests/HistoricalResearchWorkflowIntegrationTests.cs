using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aetherion.Application.HistoricalData;
using Aetherion.Application.Research;
using Aetherion.Application.Research.Historical;
using Aetherion.Domain.Research;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Historical;
using Aetherion.Research.Contracts;
using Aetherion.Visualization;

namespace Aetherion.IntegrationTests;

public sealed class HistoricalResearchWorkflowIntegrationTests
{
    [Fact]
    public async Task RetrospectiveWorkflow_ExecutesAllModelsAndHorizons_PersistsVerifiedArtifactsAndRunsCliCommands()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(root, includeAvailability: false);
            string configuration = await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.Retrospective);
            using StringWriter runOutput = new();
            int runExit = await AetherionCliHost.RunAsync(["a1", "historical", "run", "--config", configuration], runOutput, CancellationToken.None);
            Assert.Equal(0, runExit);
            Assert.Contains("RESEARCH MODE: RETROSPECTIVE", runOutput.ToString(), StringComparison.Ordinal);
            string runId = Assert.Single(runOutput.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries),
                line => line.StartsWith("Historical research run completed:", StringComparison.Ordinal)).Split(' ')[4];

            HistoricalResearchArtifactStore store = new(
                Path.Combine(root, "research-store"),
                Path.Combine(root, "historical-store"));
            HistoricalResearchStoredRun stored = await store.GetAsync(runId, CancellationToken.None);
            Assert.Equal(HistoricalResearchMode.Retrospective, stored.Report.Experiment.ResearchMode);
            Assert.False(stored.Report.Experiment.CutoffEnforcementPerformed);
            Assert.False(stored.Report.Dataset.AvailabilityMetadataComplete);
            Assert.False(stored.Report.Dataset.HistoricalEvidenceIndependentlyVerified);
            Assert.Equal(150, stored.ForecastLedger.Length);
            Assert.Equal(150, stored.EvaluationLedger.Length);
            Assert.All(stored.ForecastLedger, row => Assert.Null(row.OriginInformationCutoffUtc));
            Assert.Equal(new[] { 1, 2, 3, 4, 5 }, stored.Report.ModelResults.Select(item => item.HorizonTradingSessions).Distinct().Order().ToArray());
            Assert.Contains(stored.Report.ModelResults, item => item.ModelIdentifier == "baseline.naive");
            Assert.Contains(stored.Report.ModelResults, item => item.ModelIdentifier == "baseline.drift");
            Assert.Contains(stored.Report.ModelResults, item => item.ModelIdentifier == "tensorspace.harmonic");
            Assert.Equal(15, stored.Report.ModelResults.Length);
            Assert.All(stored.Report.ModelResults, item => Assert.Equal(item.EligibleOriginCount, item.ForecastAttemptCount));
            Assert.All(stored.EvaluationLedger, row => Assert.Null(row.OutcomeAvailableAtUtc));
            Assert.All(stored.EvaluationLedger.Where(row => row.ObservedAdjustedClose.HasValue), row => Assert.Equal(ForecastOutcomeStatus.RetrospectiveValue, row.OutcomeStatus));
            Assert.Equal(HistoricalResearchArtifactStore.Export(stored), HistoricalResearchArtifactStore.Export(stored));
            Assert.Contains(stored.Report.MatchedCohorts, cohort => cohort.CommonScoreableOriginTargetCount > 0);

            using StringWriter output = new();
            int inspect = await AetherionCliHost.RunAsync(
                ["a1", "historical", "inspect", "--run", runId, "--store", Path.Combine(root, "research-store"), "--historical-data-store", Path.Combine(root, "historical-store")],
                output,
                CancellationToken.None);
            Assert.Equal(0, inspect);
            Assert.Contains("RESEARCH MODE: RETROSPECTIVE", output.ToString(), StringComparison.Ordinal);
            Assert.Contains("Matched three-model cohort", output.ToString(), StringComparison.Ordinal);

            output.GetStringBuilder().Clear();
            int list = await AetherionCliHost.RunAsync(
                ["a1", "historical", "list", "--store", Path.Combine(root, "research-store"), "--historical-data-store", Path.Combine(root, "historical-store")],
                output,
                CancellationToken.None);
            Assert.Equal(0, list);
            Assert.Contains(runId, output.ToString(), StringComparison.Ordinal);

            string exportPath = Path.Combine(root, "historical-export.json");
            int export = await AetherionCliHost.RunAsync(
                ["a1", "historical", "export", "--run", runId, "--store", Path.Combine(root, "research-store"), "--historical-data-store", Path.Combine(root, "historical-store"), "--output", exportPath],
                output,
                CancellationToken.None);
            Assert.Equal(0, export);
            using JsonDocument exportDocument = JsonDocument.Parse(await File.ReadAllBytesAsync(exportPath));
            Assert.Equal("aetherion.a1.historical-research-export.v1", exportDocument.RootElement.GetProperty("schemaId").GetString());

            string artifactDirectory = Path.Combine(root, "research-store", "historical-research", "runs", runId);
            string reportPath = Path.Combine(artifactDirectory, "report.json");
            byte[] reportBytes = await File.ReadAllBytesAsync(reportPath);
            await File.AppendAllTextAsync(reportPath, " ", new UTF8Encoding(false));
            await Assert.ThrowsAsync<CorruptHistoricalResearchArtifactException>(
                () => store.GetAsync(runId, CancellationToken.None));
            await File.WriteAllBytesAsync(reportPath, reportBytes);

            JsonNode report = JsonNode.Parse(reportBytes)!;
            report["modelResults"]![0]!["metrics"]![0]!["value"] = JsonValue.Create(987.0);
            byte[] changedReport = JsonSerializer.SerializeToUtf8Bytes(report, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllBytesAsync(reportPath, changedReport);
            string manifestPath = Path.Combine(artifactDirectory, "manifest.json");
            JsonNode manifest = JsonNode.Parse(await File.ReadAllTextAsync(manifestPath))!;
            JsonObject reportChecksum = Assert.IsType<JsonObject>(Assert.Single(
                manifest["checksums"]!.AsArray(),
                item => item!["name"]!.GetValue<string>() == "report.json"));
            reportChecksum["sha256"] = Convert.ToHexString(SHA256.HashData(changedReport)).ToLowerInvariant();
            await File.WriteAllTextAsync(manifestPath, manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            await Assert.ThrowsAsync<CorruptHistoricalResearchArtifactException>(
                () => store.GetAsync(runId, CancellationToken.None));
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task Visualization_BuildsSessionGapsIndicatorsAndHeadlessPngWithoutChangingResearchArtifacts()
    {
        string root = CreateDirectory();
        try
        {
            DateOnly exceptionalClosure = new(2023, 1, 4);
            DateOnly ordinaryHoliday = new(2023, 1, 16);
            int[] omittedSessionIndices = [100, 159];
            string importId = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                sessionCount: 161,
                exceptionalCalendarClosures: [exceptionalClosure],
                omitSessionIndices: omittedSessionIndices);
            HistoricalForecastReplayRequest request = CreateReplayRequest(
                root,
                importId,
                trainingWindow: new TrainingWindowSpecification(
                    TrainingWindowMode.Expanding,
                    60,
                    null,
                    MissingSessionBehavior.AllowGapsWithoutImputation));
            HistoricalForecastReplayResult replay = await new HistoricalForecastReplayWorkflow().ReplayAsync(request);
            ForecastReplayChartDataBuilder builder = new();
            ForecastReplayChartData data = builder.Build(replay);

            Assert.Equal(90, data.VisibleHistoricalObservationCount);
            Assert.Equal(19, data.VisibleStartOrdinal);
            Assert.Equal(replay.Content.DisplayContext.RequestedWarmupStartSession, data.ObservationSequence.Observations[0].SessionDate);
            Assert.Equal(replay.Content.DisplayContext.RequestedDisplayStartSession, data.ObservationSequence.Observations[data.VisibleStartOrdinal].SessionDate);
            Assert.Equal(replay.Content.ForecastOrigin, data.Sessions[data.ForecastOriginOrdinal].SessionDate);
            Assert.Equal(replay.Content.ScheduledTargetDates, data.Sessions.Skip(data.ForecastOriginOrdinal + 1).Select(session => session.SessionDate));
            Assert.Equal(114, data.Sessions.Length);
            Assert.DoesNotContain(data.Sessions, session => session.SessionDate == exceptionalClosure);
            Assert.DoesNotContain(data.Sessions, session => session.SessionDate == ordinaryHoliday);
            Assert.DoesNotContain(data.Sessions, session => session.SessionDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday);
            Assert.Equal(Enumerable.Range(0, data.ObservationSequence.Observations.Length), data.ObservationSequence.Observations.Select(item => item.ObservationIndex));
            Assert.Equal(data.ObservationSequence.Observations.Select(item => item.Value), data.ObservationSequence.Values);
            Assert.Equal(data.ObservationSequence.Observations.Select(item => item.SessionDate), data.ObservationSequence.OriginalSessionDates);
            Assert.Equal("NormalizedAdjustedClose", data.ObservationSequence.PriceBasis);
            Assert.All(data.ObservationSequence.Observations, observation =>
            {
                Assert.True(observation.EligibleAtResearchCutoff);
                Assert.Equal(observation.SessionDate, replay.Content.HistoricalPriceSeries[observation.ObservationIndex].SessionDate);
                Assert.NotEmpty(observation.SourceObservationIdentity);
                Assert.Equal("synthetic-integration-fixture-not-market-data", observation.SourceIdentifier);
            });

            ForecastReplayChartSeries actual = Assert.Single(data.Series, series => series.Kind == ForecastReplayChartSeriesKind.ActualAdjustedClose);
            DateOnly missingHistoricalDate = replay.Content.DisplayContext.ScheduledHistoricalSessions
                .First(date => !replay.Content.HistoricalPriceSeries.Any(point => point.SessionDate == date));
            Assert.Equal(CreateSessions(161, [exceptionalClosure])[100], missingHistoricalDate);
            Assert.DoesNotContain(actual.Points, point => point.SessionDate == missingHistoricalDate);
            Assert.Contains(data.MissingExpectedSessions, item => item.SessionDate == missingHistoricalDate
                && item.Reason == HistoricalForecastReplayMissingSessionReason.NoSourceObservation);
            int observationAfterGap = data.ObservationSequence.Observations
                .Select((observation, index) => (observation, index))
                .First(item => item.observation.SessionDate > missingHistoricalDate).index;
            int observationBeforeGap = observationAfterGap - 1;
            int scheduledBeforeGap = replay.Content.DisplayContext.ScheduledHistoricalSessions.IndexOf(
                data.ObservationSequence.Observations[observationBeforeGap].SessionDate);
            int scheduledAfterGap = replay.Content.DisplayContext.ScheduledHistoricalSessions.IndexOf(
                data.ObservationSequence.Observations[observationAfterGap].SessionDate);
            Assert.Equal(2, scheduledAfterGap - scheduledBeforeGap);
            Assert.Equal(1, data.ObservationSequence.Observations[observationAfterGap].ObservationIndex
                - data.ObservationSequence.Observations[observationBeforeGap].ObservationIndex);
            Assert.All(actual.Points, point => Assert.True(point.Value.HasValue));
            ForecastReplayChartSeries heldOutActual = Assert.Single(data.Series, item => item.Kind == ForecastReplayChartSeriesKind.ActualHeldOutAdjustedClose);
            Assert.Null(heldOutActual.Points.Single(point => point.SessionDate == replay.Content.ScheduledTargetDates[^2]).Value);
            Assert.All(heldOutActual.Points, point => Assert.True(point.IsDisplayOnly));
            Assert.Equal("NormalizedAdjustedClose", data.PriceBasis);
            Assert.Equal("SplitAdjusted", data.PriceAdjustmentPolicy);
            Assert.Equal("USD", data.Currency);
            Assert.StartsWith("WARNING: Retrospective", data.ResearchIntegrityWarning, StringComparison.Ordinal);

            ForecastReplayChartSeries sma10 = Assert.Single(data.Series, series => series.Kind == ForecastReplayChartSeriesKind.Sma10);
            ForecastReplayChartSeries sma20 = Assert.Single(data.Series, series => series.Kind == ForecastReplayChartSeriesKind.Sma20);
            decimal expectedFirstVisibleSma20 = data.ObservationSequence.Values
                .Skip(data.VisibleStartOrdinal - 19)
                .Take(20)
                .Average();
            Assert.Equal(expectedFirstVisibleSma20, sma20.Points[data.VisibleStartOrdinal].Value);
            Assert.NotNull(sma10.Points[data.ForecastOriginOrdinal].Value);
            Assert.NotNull(sma20.Points[data.ForecastOriginOrdinal].Value);
            int checkedMa10Index = observationAfterGap + 9;
            Assert.Equal(data.ObservationSequence.Values.Skip(checkedMa10Index - 9).Take(10).Average(), sma10.Points[checkedMa10Index].Value);
            int checkedMaIndex = observationAfterGap + 19;
            Assert.Equal(data.ObservationSequence.Values.Skip(checkedMaIndex - 19).Take(20).Average(), sma20.Points[checkedMaIndex].Value);
            Assert.All(sma10.Points.Skip(data.ForecastOriginOrdinal + 1), point => Assert.True(point.IsDisplayOnly));
            Assert.All(sma20.Points.Skip(data.ForecastOriginOrdinal + 1), point => Assert.True(point.IsDisplayOnly));

            ForecastReplayChartSeries[] forecastSeries = data.Series
                .Where(series => series.Kind is ForecastReplayChartSeriesKind.NaiveForecast
                    or ForecastReplayChartSeriesKind.HistoricalDriftForecast
                    or ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast)
                .ToArray();
            Assert.Equal(3, forecastSeries.Length);
            Assert.All(forecastSeries, series => Assert.Equal(5, series.Points.Length));
            Assert.All(forecastSeries, series => Assert.DoesNotContain(series.Points, point => point.SessionOrdinal == data.ForecastOriginOrdinal));
            Assert.Equal(3, forecastSeries.Select(series => (series.Style.ColorHex, series.Style.LinePattern, series.Style.Marker)).Distinct().Count());
            Assert.Single(data.Sessions, session => session.IsForecastOrigin);
            Assert.Equal(5, data.Sessions.Count(session => session.IsEvaluationTarget));

            string changedImportId = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                alterPricesFromIndex: 156,
                sessionCount: 161,
                exceptionalCalendarClosures: [exceptionalClosure],
                omitSessionIndices: omittedSessionIndices);
            HistoricalForecastReplayResult changedReplay = await new HistoricalForecastReplayWorkflow().ReplayAsync(
                CreateReplayRequest(
                    root,
                    changedImportId,
                    trainingWindow: new TrainingWindowSpecification(
                        TrainingWindowMode.Expanding,
                        60,
                        null,
                        MissingSessionBehavior.AllowGapsWithoutImputation)));
            ForecastReplayChartData changedData = builder.Build(changedReplay);
            ForecastReplayChartSeries changedSma10 = Assert.Single(changedData.Series, series => series.Kind == ForecastReplayChartSeriesKind.Sma10);
            Assert.Equal(sma10.Points.Take(data.ForecastOriginOrdinal + 1).Select(point => point.Value),
                changedSma10.Points.Take(data.ForecastOriginOrdinal + 1).Select(point => point.Value));
            Assert.NotEqual(sma10.Points[data.ForecastOriginOrdinal + 1].Value, changedSma10.Points[data.ForecastOriginOrdinal + 1].Value);

            ForecastReplayChartData shortDisplay = builder.Build(
                replay,
                new ForecastReplayChartOptions(width: 800, height: 600, historicalDisplaySessionCount: 45));
            Assert.Equal(45, shortDisplay.VisibleHistoricalSessionCount);
            Assert.NotEqual(data.ChartDataFingerprint, shortDisplay.ChartDataFingerprint);
            Assert.Equal(replay.Content.ReplayRequestFingerprint, shortDisplay.ReplayRequestFingerprint);
            Assert.Equal(replay.Content.Reproducibility.HistoricalResearchFingerprint, shortDisplay.HistoricalResearchFingerprint);
            ForecastReplayChartSeries[] shortDisplayForecasts = shortDisplay.Series.Where(series => series.Kind is ForecastReplayChartSeriesKind.NaiveForecast
                or ForecastReplayChartSeriesKind.HistoricalDriftForecast
                or ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast).ToArray();
            for (int modelIndex = 0; modelIndex < forecastSeries.Length; modelIndex++)
            {
                Assert.Equal(forecastSeries[modelIndex].Points.Select(point => point.Value),
                    shortDisplayForecasts.Single(series => series.Kind == forecastSeries[modelIndex].Kind).Points.Select(point => point.Value));
            }

            string runDirectory = Path.Combine(root, "research-store", "historical-research", "runs", replay.OperationalMetadata.HistoricalResearchRunId);
            Dictionary<string, string> artifactHashesBefore = GetFileHashes(runDirectory);
            string pngPath = Path.Combine(root, "synthetic-replay.png");
            string chartDataFingerprintBeforeRender = data.ChartDataFingerprint;
            decimal?[][] forecastValuesBeforeRender = forecastSeries.Select(series => series.Points.Select(point => point.Value).ToArray()).ToArray();
            ForecastReplayChartRenderResult rendered = new ScottPlotForecastReplayRenderer().Render(data, pngPath);
            byte[] pngBytes = await File.ReadAllBytesAsync(pngPath);
            Assert.Equal(1600, rendered.Width);
            Assert.Equal(900, rendered.Height);
            Assert.Equal(90, rendered.VisibleHistoricalSessionCount);
            Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, pngBytes[..8]);
            Assert.Equal(1600, System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(pngBytes.AsSpan(16, 4)));
            Assert.Equal(900, System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(pngBytes.AsSpan(20, 4)));
            Assert.Equal(Convert.ToHexString(SHA256.HashData(pngBytes)).ToLowerInvariant(), rendered.PngSha256);
            Assert.Equal(replay.Content.ReplayRequestFingerprint, rendered.ReplayRequestFingerprint);
            Assert.Equal(replay.Content.Reproducibility.HistoricalImportFingerprint, rendered.HistoricalImportFingerprint);
            Assert.Equal(replay.Content.Reproducibility.HistoricalResearchFingerprint, rendered.HistoricalResearchFingerprint);
            Assert.Equal("Historical overview - DEMO", rendered.EffectiveTitle);
            Assert.Contains("NYSE", rendered.EffectiveSubtitle, StringComparison.Ordinal);
            Assert.Contains("Normalized adj. close (USD; SplitAdjusted)", rendered.EffectiveSubtitle, StringComparison.Ordinal);
            Assert.Contains("Expanding, n=", rendered.EffectiveSubtitle, StringComparison.Ordinal);
            Assert.Contains("synthetic-integration-fixture-not-market-data", rendered.ResearchMetadata["source.metadata"], StringComparison.Ordinal);
            Assert.Contains("single-origin replay is descriptive", rendered.ResearchMetadata["research.interpretation"], StringComparison.Ordinal);
            Assert.Contains("WARNING: Retrospective; historical availability is not point-in-time verified", rendered.ResearchMetadata["research.integrityWarning"], StringComparison.Ordinal);
            Assert.Equal("NormalizedAdjustedClose", rendered.ResearchMetadata["price.basis"]);
            Assert.Equal("USD", rendered.ResearchMetadata["instrument.currency"]);
            Assert.Equal("Vertical band over horizontal target coordinates", rendered.ResearchMetadata["display.evaluationRegionOrientation"]);
            Assert.Equal("Bottom figure panel outside data area", rendered.ResearchMetadata["display.legendPlacement"]);
            Assert.Equal("Horizontal, compact, and tightly wrapped", rendered.ResearchMetadata["display.legendOrientation"]);
            Assert.Equal("Trading date", rendered.ResearchMetadata["display.xAxisTitle"]);
            Assert.Contains("contiguous observation indices", rendered.ResearchMetadata["display.coordinateSemantics"], StringComparison.Ordinal);
            Assert.Equal(new[]
            {
                "Historical price", "Actual (held-out)", "MA-10", "MA-10 (held-out)", "MA-20", "MA-20 (held-out)",
                "Naive v1.0", "Drift v1.0", "Harmonic v1.0"
            }, JsonSerializer.Deserialize<string[]>(rendered.ResearchMetadata["display.legendLabels"]));
            Assert.Equal("16", rendered.ResearchMetadata["display.titleFontSize"]);
            Assert.Equal("Vertical dashed line; no axis annotation; origin date is in the subtitle.", rendered.ResearchMetadata["display.originMarker"]);
            Assert.Contains(replay.Content.ForecastOrigin.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), rendered.EffectiveSubtitle, StringComparison.Ordinal);
            Assert.DoesNotContain(rendered.AxisLabelDates, date => date == replay.Content.ForecastOrigin);
            Assert.Contains(rendered.RenderingDiagnostics, diagnostic => diagnostic.Code == "chart.evaluation_region_vertical_x_span");
            Assert.Contains(rendered.RenderingDiagnostics, diagnostic => diagnostic.Code == "chart.legend_bottom_external_panel");
            Assert.Contains(rendered.RenderingDiagnostics, diagnostic => diagnostic.Code == "chart.actual_origin_connector_added");
            Assert.Equal(
                forecastSeries.Count(series => series.Points[0].Value.HasValue),
                rendered.RenderingDiagnostics.Count(diagnostic => diagnostic.Code == "chart.forecast_origin_connector_added"));
            Assert.Equal(chartDataFingerprintBeforeRender, data.ChartDataFingerprint);
            Assert.Equal(forecastValuesBeforeRender, forecastSeries.Select(series => series.Points.Select(point => point.Value).ToArray()).ToArray());
            Assert.Equal(replay.Content.TrainingWindow.ActualTrainingObservationCount?.ToString(CultureInfo.InvariantCulture),
                rendered.ResearchMetadata["training.actualObservationCount"]);
            Assert.Equal(replay.Content.DisplayContext.RequestedWarmupStartSession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                rendered.ResearchMetadata["display.requestedWarmupStart"]);
            Assert.Contains("model.tensorspace.harmonic.version", rendered.ResearchMetadata.Keys);
            Assert.Contains("model.tensorspace.harmonic.configuration", rendered.ResearchMetadata.Keys);
            Assert.Equal(replay.Content.ScheduledTargetDates, data.Sessions.Skip(data.ForecastOriginOrdinal + 1).Select(session => session.SessionDate));
            Assert.All(rendered.AxisLabelDates, date => Assert.Contains(data.Sessions, session => session.SessionDate == date));
            Assert.Contains(rendered.RenderingDiagnostics, diagnostic => diagnostic.Code == "chart.sma_origin_anchor_added");
            Assert.All(forecastSeries, series => Assert.Contains("v1.0", series.Label, StringComparison.Ordinal));
            Assert.StartsWith("5.1.59", rendered.ScottPlotVersion, StringComparison.Ordinal);
            Assert.NotEqual("unavailable", rendered.DependencyMetadata.ResolvedNuGetPackageVersions["ScottPlot"]);
            Assert.Equal("3.119.0", rendered.DependencyMetadata.ResolvedNuGetPackageVersions["SkiaSharp"]);
            Assert.Equal("3.119.0", rendered.DependencyMetadata.ResolvedNuGetPackageVersions["SkiaSharp.HarfBuzz"]);
            Assert.Equal("8.3.1.1", rendered.DependencyMetadata.ResolvedNuGetPackageVersions["HarfBuzzSharp"]);
            (string skiaNativePackage, string harfBuzzNativePackage) = GetPlatformNativeAssetPackageIds();
            Assert.Equal("3.119.0", rendered.DependencyMetadata.NativeAssetPackageVersions[skiaNativePackage]);
            Assert.Equal("8.3.1.1", rendered.DependencyMetadata.NativeAssetPackageVersions[harfBuzzNativePackage]);
            Assert.Equal(2, rendered.DependencyMetadata.NativeAssetPackageVersions.Count);
            Assert.Contains("unavailable:", rendered.DependencyMetadata.NativeRuntimeVersions["SkiaSharp"], StringComparison.Ordinal);
            Assert.Contains("ScottPlot", rendered.DependencyMetadata.ManagedAssemblyVersions.Keys);
            Assert.Contains("HarfBuzzSharp", rendered.DependencyMetadata.ManagedAssemblyVersions.Keys);
            Assert.False(string.IsNullOrWhiteSpace(rendered.RuntimeIdentifier));
            Assert.Equal(artifactHashesBefore, GetFileHashes(runDirectory));

            ForecastReplayChartData minimumChartData = builder.Build(
                replay,
                new ForecastReplayChartOptions(
                    width: ForecastReplayChartOptions.MinimumWidth,
                    height: ForecastReplayChartOptions.MinimumHeight));
            ForecastReplayChartRenderResult minimumRendered = new ScottPlotForecastReplayRenderer().Render(
                minimumChartData,
                Path.Combine(root, "minimum-size.png"));
            Assert.Equal(640, minimumRendered.Width);
            Assert.Equal(480, minimumRendered.Height);
            Assert.True(minimumRendered.AxisLabelDates.Length < rendered.AxisLabelDates.Length);
            Assert.Equal("12", minimumRendered.ResearchMetadata["display.titleFontSize"]);
            Assert.Equal("8", minimumRendered.ResearchMetadata["display.tickFontSize"]);
            Assert.Equal("9", minimumRendered.ResearchMetadata["display.legendFontSize"]);
            int[] visibleLabelOrdinals = rendered.AxisLabelDates
                .Select(date => data.Sessions.Single(session => session.SessionDate == date).SessionOrdinal)
                .ToArray();
            double pixelsPerSession = rendered.Width * 0.9 / (data.VisibleEndOrdinal - data.VisibleStartOrdinal + 1);
            Assert.All(visibleLabelOrdinals.Zip(visibleLabelOrdinals.Skip(1)), pair =>
                Assert.True((pair.Second - pair.First) * pixelsPerSession >= 64));

            HistoricalForecastReplayContent missingFirstEvaluationContent = replay.Content with
            {
                Targets = replay.Content.Targets.SetItem(0, replay.Content.Targets[0] with
                {
                    ActualStatus = ForecastOutcomeStatus.Missing,
                    ActualAdjustedClose = null,
                    ActualAvailableAtUtc = null
                })
            };
            ForecastReplayChartData missingFirstEvaluationData = builder.Build(replay with { Content = missingFirstEvaluationContent });
            ForecastReplayChartRenderResult missingFirstEvaluationRender = new ScottPlotForecastReplayRenderer().Render(
                missingFirstEvaluationData,
                Path.Combine(root, "missing-first-evaluation.png"));
            Assert.DoesNotContain(missingFirstEvaluationRender.RenderingDiagnostics,
                diagnostic => diagnostic.Code == "chart.sma_origin_anchor_added");
            Assert.DoesNotContain(missingFirstEvaluationRender.RenderingDiagnostics,
                diagnostic => diagnostic.Code == "chart.actual_origin_connector_added");

            ForecastReplayChartData detailData = builder.Build(
                replay,
                new ForecastReplayChartOptions(view: ForecastReplayChartView.ForecastDetail));
            Assert.Equal(10, detailData.VisibleHistoricalObservationCount);
            Assert.False(detailData.Series.Single(item => item.Kind == ForecastReplayChartSeriesKind.Sma10).IsVisible);
            Assert.False(detailData.Series.Single(item => item.Kind == ForecastReplayChartSeriesKind.Sma20).IsVisible);
            foreach (ForecastReplayChartSeries overviewForecast in forecastSeries)
            {
                ForecastReplayChartSeries detailForecast = Assert.Single(detailData.Series, item => item.Kind == overviewForecast.Kind);
                Assert.Equal(overviewForecast.Points.Select(point => (point.SessionDate, point.SessionOrdinal, point.Value, point.Status)),
                    detailForecast.Points.Select(point => (point.SessionDate, point.SessionOrdinal, point.Value, point.Status)));
            }

            ForecastReplayChartRenderResult detailRendered = new ScottPlotForecastReplayRenderer().Render(
                detailData,
                Path.Combine(root, "forecast-detail.png"));
            Assert.Equal(replay.Content.ScheduledTargetDates, detailRendered.AxisLabelDates.Where(date => date > replay.Content.ForecastOrigin));
            Assert.Equal("ForecastDetail", detailRendered.ResearchMetadata["display.view"]);
            using (JsonDocument detailTicks = JsonDocument.Parse(detailRendered.ResearchMetadata["display.axisTickLabels"]))
            {
                string[] targetLabels = detailTicks.RootElement.EnumerateArray()
                    .Where(tick => tick.GetProperty("ordinal").GetInt32() > detailData.ForecastOriginOrdinal)
                    .Select(tick => tick.GetProperty("label").GetString()!)
                    .ToArray();
                Assert.Equal(replay.Content.ScheduledTargetDates.Select(date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), targetLabels);
            }

            ForecastReplayChartData minimumDetailData = builder.Build(
                replay,
                new ForecastReplayChartOptions(
                    width: ForecastReplayChartOptions.MinimumWidth,
                    height: ForecastReplayChartOptions.MinimumHeight,
                    view: ForecastReplayChartView.ForecastDetail));
            ForecastReplayChartRenderResult minimumDetailRendered = new ScottPlotForecastReplayRenderer().Render(
                minimumDetailData,
                Path.Combine(root, "minimum-forecast-detail.png"));
            Assert.Equal(640, minimumDetailRendered.Width);
            Assert.Equal(480, minimumDetailRendered.Height);
            Assert.Equal(replay.Content.ScheduledTargetDates, minimumDetailRendered.AxisLabelDates.Where(date => date > replay.Content.ForecastOrigin));
            using (JsonDocument minimumDetailTicks = JsonDocument.Parse(minimumDetailRendered.ResearchMetadata["display.axisTickLabels"]))
            {
                string[] targetLabels = minimumDetailTicks.RootElement.EnumerateArray()
                    .Where(tick => tick.GetProperty("ordinal").GetInt32() > minimumDetailData.ForecastOriginOrdinal)
                    .Select(tick => tick.GetProperty("label").GetString()!)
                    .ToArray();
                Assert.Equal(
                    replay.Content.ScheduledTargetDates.Select(date => date.ToString("yyyy-\nMM-dd", CultureInfo.InvariantCulture)),
                    targetLabels);
            }

            HistoricalForecastReplayContent failedForecastContent = replay.Content with
            {
                Targets = replay.Content.Targets.Select((target, targetIndex) => target with
                {
                    ActualStatus = targetIndex == 2 ? ForecastOutcomeStatus.Missing : target.ActualStatus,
                    ActualAdjustedClose = targetIndex == 2 ? null : target.ActualAdjustedClose,
                    ActualAvailableAtUtc = targetIndex == 2 ? null : target.ActualAvailableAtUtc,
                    Forecasts = target.Forecasts.Select(forecast => forecast.ModelIdentifier == "tensorspace.harmonic"
                        || (forecast.ModelIdentifier == "baseline.naive" && targetIndex > 0)
                        ? forecast with { ForecastStatus = ForecastStatus.ModelFailure, PredictedAdjustedClose = null }
                        : forecast).ToImmutableArray()
                }).ToImmutableArray()
            };
            ForecastReplayChartData singletonForecastData = builder.Build(
                replay with { Content = failedForecastContent },
                new ForecastReplayChartOptions(
                    visibleModels: ["baseline.naive"],
                    showActualAdjustedClose: false,
                    showSma10: false,
                    showSma20: false,
                    forecastMarkerSize: 0,
                    seriesStyles: new Dictionary<ForecastReplayChartSeriesKind, ForecastReplayChartSeriesStyle>
                    {
                        [ForecastReplayChartSeriesKind.NaiveForecast] = new("#6A1B9A", ForecastReplayChartLinePattern.Dashed, ForecastReplayChartMarker.None)
                    }));
            ForecastReplayChartSeries singletonForecast = Assert.Single(singletonForecastData.Series,
                series => series.Kind == ForecastReplayChartSeriesKind.NaiveForecast);
            Assert.Equal(5, singletonForecast.Points.Length);
            Assert.Single(singletonForecast.Points, point => point.Value.HasValue);
            Assert.Contains(singletonForecastData.Series, series => series.Kind == ForecastReplayChartSeriesKind.HistoricalDriftForecast && !series.IsVisible);
            Assert.Contains(singletonForecastData.Series, series => series.Kind == ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast && !series.IsVisible);
            Assert.DoesNotContain(singletonForecast.Points, point => point.SessionOrdinal == singletonForecastData.ForecastOriginOrdinal);
            Assert.All(Assert.Single(singletonForecastData.Series, series => series.Kind == ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast).Points,
                point => Assert.Null(point.Value));

            HistoricalForecastReplayContent allFailedContent = replay.Content with
            {
                Targets = replay.Content.Targets.Select(target => target with
                {
                    Forecasts = target.Forecasts.Select(forecast => forecast with
                    {
                        ForecastStatus = ForecastStatus.ModelFailure,
                        PredictedAdjustedClose = null
                    }).ToImmutableArray()
                }).ToImmutableArray()
            };
            Assert.Throws<ForecastReplayChartDataException>(() => builder.Build(
                replay with { Content = allFailedContent },
                new ForecastReplayChartOptions(
                    visibleModels: ["baseline.naive"],
                    showActualAdjustedClose: false,
                    showSma10: false,
                    showSma20: false,
                    showActualHeldOutAdjustedClose: false)));

            ForecastReplayChartRenderResult singletonRendered = new ScottPlotForecastReplayRenderer().Render(
                singletonForecastData,
                Path.Combine(root, "singleton-forecast.png"));
            Assert.Contains(singletonRendered.RenderingDiagnostics, diagnostic => diagnostic.Code == "chart.forecast_singleton_marker_added");
            Assert.Contains(singletonRendered.RenderingDiagnostics, diagnostic => diagnostic.Code == "chart.forecast_origin_connector_added");

            ForecastReplayChartData availabilityData = builder.Build(
                replay with { Content = failedForecastContent },
                new ForecastReplayChartOptions(view: ForecastReplayChartView.ForecastDetail));
            ForecastReplayChartRenderResult availabilityRendered = new ScottPlotForecastReplayRenderer().Render(
                availabilityData,
                Path.Combine(root, "availability-summary.png"));
            Assert.Equal(
                "Actual outcomes: 3/5 available; Naive: 1/5 available; Drift: 0/5 available; Harmonic: 0/5 available",
                availabilityRendered.ResearchMetadata["display.availabilitySummary"]);
            Assert.DoesNotContain(
                "Harmonic v1.0",
                JsonSerializer.Deserialize<string[]>(availabilityRendered.ResearchMetadata["display.originConnectors"]) ?? []);

            await SaveOptionalDemonstrationPngs(root, replay, data);

            await Assert.ThrowsAsync<IOException>(() => Task.Run(() => new ScottPlotForecastReplayRenderer().Render(data, pngPath)));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Task.Run(() => new ScottPlotForecastReplayRenderer().Render(
                data,
                Path.Combine(root, "cancelled.png"),
                new CancellationToken(canceled: true))));
            Assert.Equal(pngBytes, await File.ReadAllBytesAsync(pngPath));
            Assert.Equal(artifactHashesBefore, GetFileHashes(runDirectory));
            Assert.Empty(Directory.GetFiles(root, "*.tmp.png", SearchOption.TopDirectoryOnly));
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task Visualization_StrictAvailabilityPreservesUnavailableHistoricalGapsAndDoesNotAuthenticateTimestamps()
    {
        string root = CreateDirectory();
        try
        {
            List<DateOnly> sessions = CreateSessions(260);
            int delayedIndex = 150;
            DateTimeOffset delayedAvailability = new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
            string importId = await ImportFixtureAsync(
                root,
                includeAvailability: true,
                availabilityDelayIndex: delayedIndex,
                delayedAvailabilityAtUtc: delayedAvailability,
                sessionCount: sessions.Count);
            DateTimeOffset cutoff = new(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);
            HistoricalForecastReplayResult replay = await new HistoricalForecastReplayWorkflow().ReplayAsync(
                CreateReplayRequest(
                    root,
                    importId,
                    HistoricalResearchMode.StrictPointInTime,
                    origin: sessions[160],
                    evaluationAsOfUtc: cutoff));
            ForecastReplayChartData data = new ForecastReplayChartDataBuilder().Build(replay);

            Assert.Equal(HistoricalResearchMode.StrictPointInTime, data.ResearchMode);
            Assert.Contains("not independently authenticated", data.ResearchIntegrityWarning, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(replay.Content.HistoricalPriceSeries, point => point.SessionDate == sessions[delayedIndex]);
            Assert.DoesNotContain(data.ObservationSequence.Observations, point => point.SessionDate == sessions[delayedIndex]);
            Assert.Contains(data.MissingExpectedSessions, item => item.SessionDate == sessions[delayedIndex]
                && item.Reason == HistoricalForecastReplayMissingSessionReason.NotEligibleAtResearchCutoff);
            Assert.Contains(replay.Content.DisplayContext.ScheduledHistoricalSessions, date => date == sessions[delayedIndex]);
            DateTimeOffset originCutoff = Assert.IsType<DateTimeOffset>(replay.Content.OriginInformationCutoffUtc);
            Assert.All(data.ObservationSequence.Observations, observation =>
            {
                Assert.True(observation.EligibleAtResearchCutoff);
                Assert.True(observation.DataAvailableAtUtc.HasValue && observation.DataAvailableAtUtc.Value <= originCutoff);
                Assert.Equal(originCutoff, observation.ResearchCutoffUtc);
            });
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task Visualization_UninvokedModelRequestsRemainUnavailableAndDoNotClaimTrainingData()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(root, includeAvailability: false, sessionCount: 130);
            TrainingWindowSpecification insufficientWindow = new(
                TrainingWindowMode.Expanding,
                200,
                null,
                MissingSessionBehavior.AllowGapsWithoutImputation);
            HistoricalForecastReplayResult replay = await new HistoricalForecastReplayWorkflow().ReplayAsync(
                CreateReplayRequest(root, importId, trainingWindow: insufficientWindow));
            ForecastReplayChartData data = new ForecastReplayChartDataBuilder().Build(replay);

            Assert.Null(data.TrainingWindow.ActualTrainingObservationCount);
            Assert.All(data.TrainingWindow.ModelExecutions, model => Assert.False(model.ForecastAttempted));
            Assert.All(
                data.Series.Where(series => series.Model is not null),
                series => Assert.All(series.Points, point =>
                {
                    Assert.Null(point.Value);
                    Assert.StartsWith("InsufficientHistory/", point.Status, StringComparison.Ordinal);
                }));
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task ResearchRunWorkflow_RejectsDatasetFromDifferentConfiguredImportBeforePublishingArtifacts()
    {
        string root = CreateDirectory();
        try
        {
            string firstImportId = await ImportFixtureAsync(root, includeAvailability: false, sessionCount: 130);
            string secondImportId = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                alterPricesFromIndex: 100,
                sessionCount: 130);
            HistoricalResearchRunConfiguration firstConfiguration = await HistoricalResearchRunConfiguration.LoadAsync(
                await WriteResearchConfigurationAsync(root, firstImportId, HistoricalResearchMode.Retrospective),
                CancellationToken.None);
            HistoricalResearchRunConfiguration secondConfiguration = await HistoricalResearchRunConfiguration.LoadAsync(
                await WriteResearchConfigurationAsync(root, secondImportId, HistoricalResearchMode.Retrospective),
                CancellationToken.None);
            HistoricalDatasetArtifactStore importStore = new(Path.Combine(root, "historical-store"));
            HistoricalResearchDatasetAdapter adapter = new();
            HistoricalResearchDataset firstDataset = adapter.Adapt(
                await importStore.GetAsync(firstImportId, CancellationToken.None),
                firstConfiguration);
            HistoricalResearchDataset secondDataset = adapter.Adapt(
                await importStore.GetAsync(secondImportId, CancellationToken.None),
                secondConfiguration);

            await Assert.ThrowsAsync<HistoricalResearchAdmissionException>(
                () => new HistoricalResearchRunWorkflow().RunAsync(firstConfiguration, secondDataset, CancellationToken.None));

            Assert.False(Directory.Exists(Path.Combine(root, "research-store", "historical-research", "runs")));

            string strictImportId = await ImportFixtureAsync(root, includeAvailability: true, sessionCount: 130);
            HistoricalResearchRunConfiguration strictConfiguration = await HistoricalResearchRunConfiguration.LoadAsync(
                await WriteResearchConfigurationAsync(root, strictImportId, HistoricalResearchMode.StrictPointInTime),
                CancellationToken.None);
            HistoricalResearchRunConfiguration retrospectiveConfiguration = await HistoricalResearchRunConfiguration.LoadAsync(
                await WriteResearchConfigurationAsync(root, strictImportId, HistoricalResearchMode.Retrospective),
                CancellationToken.None);
            HistoricalDatasetStoredImport strictImport = await importStore.GetAsync(strictImportId, CancellationToken.None);
            HistoricalResearchDataset strictDataset = adapter.Adapt(strictImport, strictConfiguration);
            HistoricalResearchDataset retrospectiveDataset = adapter.Adapt(strictImport, retrospectiveConfiguration);
            await Assert.ThrowsAsync<HistoricalResearchAdmissionException>(
                () => new HistoricalResearchRunWorkflow().RunAsync(strictConfiguration, retrospectiveDataset, CancellationToken.None));
            Assert.False(Directory.Exists(Path.Combine(root, "research-store", "historical-research", "runs")));

            HistoricalResearchRunOutcome accepted = await new HistoricalResearchRunWorkflow()
                .RunAsync(firstConfiguration, firstDataset, CancellationToken.None);
            Assert.NotEmpty(accepted.RunId);
            Assert.True(Directory.Exists(Path.Combine(root, "research-store", "historical-research", "runs", accepted.RunId)));
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task Replay_UsesNormalizedAdjustedCloseWithoutRawCloseSubstitution()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                sessionCount: 500,
                adjustedCloseOffset: 1m);
            HistoricalForecastReplayResult replay = await new HistoricalForecastReplayWorkflow().ReplayAsync(
                CreateReplayRequest(root, importId),
                CancellationToken.None);
            List<DateOnly> sessions = CreateSessions(500);
            int originIndex = sessions.IndexOf(replay.Content.ForecastOrigin);
            decimal rawClose = 100m + (originIndex * 0.12m) + (decimal)Math.Sin(originIndex * 0.17) * 2m;

            HistoricalForecastReplayPricePoint originPrice = Assert.Single(
                replay.Content.HistoricalPriceSeries,
                point => point.SessionDate == replay.Content.ForecastOrigin);
            Assert.Equal(decimal.Round(rawClose, 4) + 1m, originPrice.NormalizedAdjustedClose);
            Assert.NotEqual(rawClose, originPrice.NormalizedAdjustedClose);
            HistoricalForecastReplayForecast naive = Assert.Single(
                replay.Content.Targets[0].Forecasts,
                forecast => forecast.ModelIdentifier == "baseline.naive");
            Assert.Equal(decimal.Round(rawClose, 4) + 1m, naive.PredictedAdjustedClose);
            int finalIndex = sessions.Count - 1;
            decimal finalRawClose = 100m + (finalIndex * 0.12m) + (decimal)Math.Sin(finalIndex * 0.17) * 2m;
            Assert.Equal(decimal.Round(finalRawClose, 4) + 1m, replay.Content.Targets[^1].ActualAdjustedClose);
            Assert.NotEqual(finalRawClose, replay.Content.Targets[^1].ActualAdjustedClose);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task Replay_DefaultOriginUsesFiveScheduledSessionsBeforeFinalObservationAndVerifiedA1Artifacts()
    {
        string root = CreateDirectory();
        try
        {
            const int sessionCount = 500;
            string importId = await ImportFixtureAsync(root, includeAvailability: false, sessionCount: sessionCount);
            HistoricalForecastReplayResult replay = await new HistoricalForecastReplayWorkflow().ReplayAsync(
                CreateReplayRequest(root, importId),
                CancellationToken.None);
            List<DateOnly> sessions = CreateSessions(sessionCount);
            HistoricalForecastReplayContent content = replay.Content;

            Assert.Equal(sessions[^6], content.ForecastOrigin);
            Assert.Equal(sessions[^5..], content.ScheduledTargetDates);
            Assert.Equal(5, content.Targets.Length);
            Assert.All(content.Targets, target =>
            {
                Assert.Equal(ForecastOutcomeStatus.RetrospectiveValue, target.ActualStatus);
                Assert.Equal(3, target.Forecasts.Length);
                Assert.All(target.Forecasts, forecast => Assert.Equal(content.ForecastOrigin, forecast.OriginDate));
            });
            Assert.All(content.Targets.SelectMany(target => target.Forecasts), forecast =>
            {
                Assert.Equal(HistoricalForecastReplayEvaluationStatus.Scored, forecast.EvaluationStatus);
                Assert.NotNull(forecast.PredictedAdjustedClose);
                Assert.NotNull(forecast.SignedForecastError);
                Assert.NotNull(forecast.AbsoluteError);
                HistoricalForecastReplayTarget target = content.Targets.Single(item => item.TargetDate == forecast.TargetDate);
                Assert.Equal(forecast.PredictedAdjustedClose - target.ActualAdjustedClose, forecast.SignedForecastError);
                Assert.Equal(forecast.SignedForecastError / target.ActualAdjustedClose * 100m, forecast.PercentageError);
            });
            Assert.All(content.ModelHorizonMetrics, metric => Assert.Equal(1, metric.ScoreableForecastCount));
            Assert.All(content.MatchedCohorts, cohort => Assert.Equal(1, cohort.CommonScoreableOriginTargetCount));
            Assert.Equal("America/New_York", content.SourceMetadata.DeclaredTimeZoneId);
            Assert.Equal("UnknownHistoricalAvailability", content.SourceMetadata.AvailabilityPolicy);
            Assert.NotNull(content.SourceMetadata.SourceRetrievedAtUtc);
            Assert.Equal(495, content.TrainingWindow.ActualTrainingObservationCount);
            Assert.Equal(495, content.TrainingWindow.AvailableEligibleObservationCount);
            Assert.Equal(495, content.TrainingWindow.ExpectedScheduledSessionCount);
            Assert.True(content.TrainingWindow.TrainingWindowEligible);
            Assert.All(content.TrainingWindow.ModelExecutions, model =>
            {
                Assert.True(model.ForecastAttempted);
                Assert.Equal(WalkForwardModelExecutionStatus.Completed, model.ExecutionStatus);
                Assert.Equal(content.TrainingWindow.ActualTrainingObservationCount, model.TrainingObservationCount);
            });
            Assert.Equal(90, content.DisplayContext.HistoricalDisplaySessionCount);
            Assert.Equal(5, content.DisplayContext.EvaluationSessionCount);
            Assert.Contains(content.ProvenanceLimitations, item => item.Contains("single-origin replay", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(content.ProvenanceLimitations, item => item.Contains("Retrospective analysis", StringComparison.Ordinal));
            Assert.Contains(content.ProvenanceLimitations, item => item.Contains("Historical per-observation availability is unknown", StringComparison.Ordinal));

            HistoricalResearchStoredRun verified = await new HistoricalResearchArtifactStore(
                    Path.Combine(root, "research-store"),
                    Path.Combine(root, "historical-store"))
                .GetAsync(replay.OperationalMetadata.HistoricalResearchRunId, CancellationToken.None);
            Assert.Equal(content.Reproducibility.HistoricalResearchFingerprint, verified.Specification.ResearchFingerprint);
            Assert.Equal(content.Reproducibility.HistoricalImportFingerprint, verified.Report.Dataset.HistoricalImportFingerprint);
            Assert.Equal(15, verified.ForecastLedger.Length);
            Assert.Equal(15, verified.EvaluationLedger.Length);
            Assert.Equal("CountAsIncorrect", verified.Specification.Data.DirectionalAccuracyTiePolicy);

            HistoricalForecastReplayResult repeated = await new HistoricalForecastReplayWorkflow().ReplayAsync(
                CreateReplayRequest(root, importId),
                CancellationToken.None);
            Assert.Equal(content.ReplayRequestFingerprint, repeated.Content.ReplayRequestFingerprint);
            Assert.StartsWith("aetherion.a2-v.historical-forecast-replay.v4:", content.ReplayRequestFingerprint, StringComparison.Ordinal);
            Assert.Equal(
                content.ReplayRequestFingerprint,
                CreateReplayRequest(root, importId).CreateRequestFingerprint(
                    content.Reproducibility.HistoricalImportFingerprint,
                    content.ForecastOrigin,
                    content.Reproducibility.Models));
            HistoricalResearchModelSpecification harmonic = Assert.Single(
                content.Reproducibility.Models,
                model => model.ModelIdentifier == "tensorspace.harmonic");
            ImmutableArray<HistoricalResearchModelSpecification> changedModels = content.Reproducibility.Models
                .SetItem(
                    content.Reproducibility.Models.IndexOf(harmonic),
                    harmonic with { CanonicalConfiguration = harmonic.CanonicalConfiguration.Replace("0.05", "0.06", StringComparison.Ordinal) });
            Assert.NotEqual(
                content.ReplayRequestFingerprint,
                CreateReplayRequest(root, importId).CreateRequestFingerprint(
                    content.Reproducibility.HistoricalImportFingerprint,
                    content.ForecastOrigin,
                    changedModels));
            Assert.Equal(GetNumericalForecasts(content), GetNumericalForecasts(repeated.Content));
            Assert.Equal(
                content.ModelHorizonMetrics.SelectMany(result => result.Metrics.Select(metric =>
                    (result.ModelIdentifier, result.HorizonTradingSessions, metric.Metric, metric.Status, metric.Value, metric.ExactPriceValue))),
                repeated.Content.ModelHorizonMetrics.SelectMany(result => result.Metrics.Select(metric =>
                    (result.ModelIdentifier, result.HorizonTradingSessions, metric.Metric, metric.Status, metric.Value, metric.ExactPriceValue))));
            Assert.NotEqual(replay.OperationalMetadata.HistoricalResearchRunId, repeated.OperationalMetadata.HistoricalResearchRunId);

            HistoricalResearchRunOutcome directA1Run = await new HistoricalResearchRunWorkflow().RunAsync(
                await WriteResearchConfigurationAsync(
                    root,
                    importId,
                    HistoricalResearchMode.Retrospective,
                    singleOrigin: content.ForecastOrigin),
                CancellationToken.None);
            HistoricalResearchStoredRun directA1 = await new HistoricalResearchArtifactStore(
                    Path.Combine(root, "research-store"),
                    Path.Combine(root, "historical-store"))
                .GetAsync(directA1Run.RunId, CancellationToken.None);
            Assert.Equal(
                directA1.ForecastLedger[0].TrainingWindowStartSession,
                content.TrainingWindow.ModelExecutions.Single(model => model.ModelIdentifier == directA1.ForecastLedger[0].ModelIdentifier).TrainingStartSession);
            Assert.Equal(
                directA1.ForecastLedger[0].TrainingObservationCount,
                content.TrainingWindow.ModelExecutions.Single(model => model.ModelIdentifier == directA1.ForecastLedger[0].ModelIdentifier).TrainingObservationCount);
            Assert.Equal(
                directA1.ForecastLedger
                    .OrderBy(row => row.ModelIdentifier, StringComparer.Ordinal)
                    .ThenBy(row => row.HorizonTradingSessions)
                    .Select(row => (row.ModelIdentifier, row.HorizonTradingSessions, row.ForecastStatus, row.PredictedAdjustedClose)),
                content.Targets.SelectMany(target => target.Forecasts)
                    .OrderBy(forecast => forecast.ModelIdentifier, StringComparer.Ordinal)
                    .ThenBy(forecast => forecast.HorizonTradingSessions)
                    .Select(forecast => (forecast.ModelIdentifier, forecast.HorizonTradingSessions, forecast.ForecastStatus, forecast.PredictedAdjustedClose)));
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task Replay_PreservesNumericalModelFailuresAndDiagnostics()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                sessionCount: 500,
                extremePriceIndex: 100);
            HistoricalForecastReplayResult replay = await new HistoricalForecastReplayWorkflow().ReplayAsync(
                CreateReplayRequest(root, importId),
                CancellationToken.None);
            HistoricalForecastReplayForecast[] failures = replay.Content.Targets
                .SelectMany(target => target.Forecasts)
                .Where(forecast => forecast.ForecastStatus == ForecastStatus.NumericalFailure)
                .ToArray();

            Assert.NotEmpty(failures);
            Assert.All(failures, forecast => Assert.NotEmpty(forecast.Diagnostics));
            Assert.Contains(replay.Content.ModelHorizonMetrics, metric => metric.OtherForecastFailureCount > 0);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task Replay_UsesCalendarForWeekendsHolidaysAndExceptionalClosures()
    {
        string root = CreateDirectory();
        try
        {
            List<DateOnly> baseSessions = CreateSessions(500);
            DateOnly exceptionalClosure = baseSessions[^3];
            DateOnly[] closures = [exceptionalClosure];
            string importId = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                sessionCount: 500,
                exceptionalCalendarClosures: closures);
            HistoricalForecastReplayResult replay = await new HistoricalForecastReplayWorkflow().ReplayAsync(
                CreateReplayRequest(root, importId),
                CancellationToken.None);
            UsEquityTradingCalendar calendar = new("NYSE", closures);

            Assert.False(calendar.IsTradingSession(exceptionalClosure));
            Assert.False(calendar.IsTradingSession(new DateOnly(2023, 1, 16)));
            Assert.Equal(calendar.AddTradingSessions(replay.Content.ForecastOrigin, 1), replay.Content.ScheduledTargetDates[0]);
            Assert.All(replay.Content.ScheduledTargetDates, date =>
            {
                Assert.True(calendar.IsTradingSession(date));
                Assert.NotEqual(DayOfWeek.Saturday, date.DayOfWeek);
                Assert.NotEqual(DayOfWeek.Sunday, date.DayOfWeek);
            });
            Assert.DoesNotContain(exceptionalClosure, replay.Content.ScheduledTargetDates);
            Assert.Equal(CreateSessions(500, closures)[^6], replay.Content.ForecastOrigin);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task Replay_MissingTargetDoesNotShiftCalendarTargetsAndExplicitOriginsAreValidated()
    {
        string root = CreateDirectory();
        try
        {
            List<DateOnly> sessions = CreateSessions(500);
            int missingIndex = sessions.Count - 4;
            string importId = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                omitSessionIndex: missingIndex,
                sessionCount: sessions.Count);
            HistoricalForecastReplayWorkflow workflow = new();
            HistoricalForecastReplayResult replay = await workflow.ReplayAsync(
                CreateReplayRequest(root, importId),
                CancellationToken.None);

            Assert.Equal(sessions[^6], replay.Content.ForecastOrigin);
            Assert.Equal(sessions[^5..], replay.Content.ScheduledTargetDates);
            Assert.Equal(sessions[missingIndex], replay.Content.Targets[1].TargetDate);
            Assert.Equal(ForecastOutcomeStatus.Missing, replay.Content.Targets[1].ActualStatus);
            Assert.Null(replay.Content.Targets[1].ActualAdjustedClose);
            Assert.All(replay.Content.Targets[1].Forecasts, forecast =>
            {
                Assert.Equal(HistoricalForecastReplayEvaluationStatus.MissingOutcome, forecast.EvaluationStatus);
                Assert.Null(forecast.AbsoluteError);
                Assert.Null(forecast.PercentageError);
            });
            Assert.Equal(ForecastOutcomeStatus.RetrospectiveValue, replay.Content.Targets[2].ActualStatus);

            DateOnly explicitOrigin = sessions[300];
            HistoricalForecastReplayResult explicitReplay = await workflow.ReplayAsync(
                CreateReplayRequest(root, importId, origin: explicitOrigin),
                CancellationToken.None);
            Assert.Equal(explicitOrigin, explicitReplay.Content.ForecastOrigin);
            Assert.Equal(sessions.Skip(301).Take(5), explicitReplay.Content.ScheduledTargetDates);

            HistoricalForecastReplayException weekend = await Assert.ThrowsAsync<HistoricalForecastReplayException>(
                () => workflow.ReplayAsync(CreateReplayRequest(root, importId, origin: new DateOnly(2024, 1, 6)), CancellationToken.None));
            Assert.Equal("replay.origin_not_a_session", weekend.Code);

            string missingOriginImportId = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                omitSessionIndex: 300,
                sessionCount: sessions.Count);
            HistoricalForecastReplayException missingOrigin = await Assert.ThrowsAsync<HistoricalForecastReplayException>(
                () => workflow.ReplayAsync(CreateReplayRequest(root, missingOriginImportId, origin: explicitOrigin), CancellationToken.None));
            Assert.Equal("replay.origin_unavailable", missingOrigin.Code);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task Replay_ExpandingRollingAndDisplayPoliciesDoNotLeakIntoForecastInputs()
    {
        string root = CreateDirectory();
        try
        {
            List<DateOnly> sessions = CreateSessions(500);
            string importId = await ImportFixtureAsync(root, includeAvailability: false, sessionCount: sessions.Count);
            DateOnly origin = sessions[400];
            HistoricalForecastReplayWorkflow workflow = new();
            HistoricalForecastReplayResult expanding = await workflow.ReplayAsync(
                CreateReplayRequest(root, importId, origin: origin),
                CancellationToken.None);
            HistoricalForecastReplayResult rolling = await workflow.ReplayAsync(
                CreateReplayRequest(root, importId, origin: origin, trainingWindow: new TrainingWindowSpecification(
                    TrainingWindowMode.Rolling,
                    60,
                    252,
                    MissingSessionBehavior.RejectWindow)),
                CancellationToken.None);
            HistoricalForecastReplayResult rolling63 = await workflow.ReplayAsync(
                CreateReplayRequest(root, importId, origin: origin, trainingWindow: new TrainingWindowSpecification(
                    TrainingWindowMode.Rolling,
                    60,
                    63,
                    MissingSessionBehavior.RejectWindow)),
                CancellationToken.None);
            HistoricalForecastReplayResult rolling126 = await workflow.ReplayAsync(
                CreateReplayRequest(root, importId, origin: origin, trainingWindow: new TrainingWindowSpecification(
                    TrainingWindowMode.Rolling,
                    60,
                    126,
                    MissingSessionBehavior.RejectWindow)),
                CancellationToken.None);
            HistoricalForecastReplayResult shortDisplay = await workflow.ReplayAsync(
                CreateReplayRequest(root, importId, origin: origin, displayContextLength: 30),
                CancellationToken.None);

            Assert.Equal(401, expanding.Content.TrainingWindow.ActualTrainingObservationCount);
            Assert.Equal(252, rolling.Content.TrainingWindow.ActualTrainingObservationCount);
            Assert.Equal(63, rolling63.Content.TrainingWindow.ActualTrainingObservationCount);
            Assert.Equal(126, rolling126.Content.TrainingWindow.ActualTrainingObservationCount);
            Assert.Equal(30, shortDisplay.Content.DisplayContext.HistoricalDisplaySessionCount);
            Assert.Equal(90, expanding.Content.DisplayContext.HistoricalDisplaySessionCount);
            Assert.Equal(49, shortDisplay.Content.DisplayContext.ExpectedHistoricalSessionCount);
            Assert.Equal(49, shortDisplay.Content.DisplayContext.AvailableEligibleHistoricalObservationCount);
            Assert.Equal(0, shortDisplay.Content.DisplayContext.MissingScheduledSessionCount);
            Assert.Equal(109, expanding.Content.DisplayContext.ExpectedHistoricalSessionCount);
            Assert.Equal(109, expanding.Content.DisplayContext.AvailableEligibleHistoricalObservationCount);
            Assert.Equal(0, expanding.Content.DisplayContext.MissingScheduledSessionCount);
            Assert.Equal(
                MoveBackwardSessions(
                    new UsEquityTradingCalendar("NYSE"),
                    expanding.Content.DisplayContext.RequestedDisplayStartSession,
                    19),
                expanding.Content.DisplayContext.RequestedWarmupStartSession);
            Assert.Equal(
                GetNumericalForecasts(expanding.Content),
                GetNumericalForecasts(shortDisplay.Content));
            Assert.Equal(
                expanding.Content.Reproducibility.HistoricalResearchFingerprint,
                shortDisplay.Content.Reproducibility.HistoricalResearchFingerprint);
            Assert.NotEqual(expanding.Content.ReplayRequestFingerprint, shortDisplay.Content.ReplayRequestFingerprint);
            Assert.Equal(expanding.Content.TrainingWindow.ExpectedStartSession, shortDisplay.Content.TrainingWindow.ExpectedStartSession);
            Assert.Equal(expanding.Content.TrainingWindow.ActualTrainingObservationCount, shortDisplay.Content.TrainingWindow.ActualTrainingObservationCount);
            Assert.Equal(90, expanding.Content.HistoricalPriceSeries.Count(point => point.IsWithinDisplayContext));
            Assert.Equal(30, shortDisplay.Content.HistoricalPriceSeries.Count(point => point.IsWithinDisplayContext));
            Assert.True(shortDisplay.Content.DisplayContext.RequestedWarmupStartSession
                < shortDisplay.Content.DisplayContext.RequestedDisplayStartSession);
            Assert.True(expanding.Content.HistoricalPriceSeries.Any(point =>
                point.SessionDate < expanding.Content.DisplayContext.RequestedDisplayStartSession
                && point.SessionDate >= expanding.Content.DisplayContext.RequestedWarmupStartSession));

            string missingTrainingImport = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                omitSessionIndex: 300,
                sessionCount: sessions.Count);
            HistoricalForecastReplayResult rejectedGap = await workflow.ReplayAsync(
                CreateReplayRequest(root, missingTrainingImport, origin: origin),
                CancellationToken.None);
            HistoricalForecastReplayResult preservedGap = await workflow.ReplayAsync(
                CreateReplayRequest(root, missingTrainingImport, origin: origin, trainingWindow: new TrainingWindowSpecification(
                    TrainingWindowMode.Expanding,
                    60,
                    null,
                    MissingSessionBehavior.AllowGapsWithoutImputation)),
                CancellationToken.None);
            Assert.False(rejectedGap.Content.TrainingWindow.TrainingWindowEligible);
            Assert.Equal(401, rejectedGap.Content.TrainingWindow.ExpectedScheduledSessionCount);
            Assert.Equal(400, rejectedGap.Content.TrainingWindow.AvailableEligibleObservationCount);
            Assert.Null(rejectedGap.Content.TrainingWindow.ActualTrainingObservationCount);
            Assert.All(rejectedGap.Content.TrainingWindow.ModelExecutions, model =>
            {
                Assert.False(model.ForecastAttempted);
                Assert.Equal(WalkForwardModelExecutionStatus.NotInvoked, model.ExecutionStatus);
                Assert.Null(model.TrainingObservationCount);
            });
            Assert.Equal(400, preservedGap.Content.TrainingWindow.ActualTrainingObservationCount);
            Assert.True(preservedGap.Content.TrainingWindow.TrainingWindowEligible);
            Assert.All(preservedGap.Content.Targets, target =>
            {
                Assert.All(target.Forecasts.Where(forecast => forecast.ModelIdentifier == "baseline.naive"), forecast =>
                    Assert.Equal(ForecastStatus.Success, forecast.ForecastStatus));
                Assert.All(target.Forecasts.Where(forecast => forecast.ModelIdentifier is "baseline.drift" or "tensorspace.harmonic"), forecast =>
                {
                    Assert.Equal(ForecastStatus.InvalidInput, forecast.ForecastStatus);
                    Assert.Contains(forecast.Diagnostics, diagnostic => diagnostic.Code.EndsWith("non_contiguous_sessions", StringComparison.Ordinal));
                });
            });
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task Replay_HeldOutPriceMutationsChangeEvaluationButNotForecastsAndStrictModeKeepsCutoffs()
    {
        string root = CreateDirectory();
        try
        {
            const int sessionCount = 500;
            List<DateOnly> sessions = CreateSessions(sessionCount);
            string firstImportId = await ImportFixtureAsync(root, includeAvailability: false, sessionCount: sessionCount);
            string changedImportId = await ImportFixtureAsync(root, includeAvailability: false, alterPricesFromIndex: sessionCount - 5, sessionCount: sessionCount);
            HistoricalForecastReplayWorkflow workflow = new();
            HistoricalForecastReplayResult first = await workflow.ReplayAsync(CreateReplayRequest(root, firstImportId), CancellationToken.None);
            HistoricalForecastReplayResult changed = await workflow.ReplayAsync(CreateReplayRequest(root, changedImportId), CancellationToken.None);

            Assert.Equal(GetNumericalForecasts(first.Content), GetNumericalForecasts(changed.Content));
            Assert.NotEqual(first.Content.Targets[0].ActualAdjustedClose, changed.Content.Targets[0].ActualAdjustedClose);
            Assert.NotEqual(
                first.Content.Targets[0].Forecasts[0].SignedForecastError,
                changed.Content.Targets[0].Forecasts[0].SignedForecastError);
            Assert.NotEqual(first.Content.Reproducibility.HistoricalImportFingerprint, changed.Content.Reproducibility.HistoricalImportFingerprint);

            string strictImportId = await ImportFixtureAsync(root, includeAvailability: true, sessionCount: sessionCount);
            HistoricalForecastReplayResult strict = await workflow.ReplayAsync(
                CreateReplayRequest(root, strictImportId, mode: HistoricalResearchMode.StrictPointInTime),
                CancellationToken.None);
            Assert.All(strict.Content.Targets.SelectMany(target => target.Forecasts), forecast =>
                Assert.Equal(HistoricalForecastReplayEvaluationStatus.Scored, forecast.EvaluationStatus));
            Assert.Equal(new DateTimeOffset(sessions[^6].ToDateTime(new TimeOnly(22, 0), DateTimeKind.Utc)), strict.Content.OriginInformationCutoffUtc);
            Assert.False(strict.Content.Dataset.HistoricalEvidenceIndependentlyVerified);
            Assert.True(strict.Content.Dataset.AvailabilityMetadataComplete);
            Assert.Contains(strict.Content.ProvenanceLimitations, item => item.Contains("CSV claims are not independently authenticated", StringComparison.Ordinal));

            DateTimeOffset originAvailability = new(sessions[^6].ToDateTime(new TimeOnly(22, 0), DateTimeKind.Utc));
            HistoricalForecastReplayResult strictAtOrigin = await workflow.ReplayAsync(
                CreateReplayRequest(
                    root,
                    strictImportId,
                    mode: HistoricalResearchMode.StrictPointInTime,
                    evaluationAsOfUtc: originAvailability),
                CancellationToken.None);
            Assert.All(strictAtOrigin.Content.Targets, target =>
            {
                Assert.Equal(ForecastOutcomeStatus.NotYetAvailable, target.ActualStatus);
                Assert.Null(target.ActualAdjustedClose);
                Assert.All(target.Forecasts, forecast =>
                    Assert.Equal(HistoricalForecastReplayEvaluationStatus.OutcomeNotYetAvailable, forecast.EvaluationStatus));
            });

            int delayedAvailabilityIndex = 292;
            DateOnly explicitOrigin = sessions[400];
            DateTimeOffset originCutoff = new(explicitOrigin.ToDateTime(new TimeOnly(22, 0), DateTimeKind.Utc));
            string delayedTrainingImportId = await ImportFixtureAsync(
                root,
                includeAvailability: true,
                availabilityDelayIndex: delayedAvailabilityIndex,
                delayedAvailabilityAtUtc: originCutoff.AddHours(1),
                sessionCount: sessionCount);
            HistoricalForecastReplayResult delayedTraining = await workflow.ReplayAsync(
                CreateReplayRequest(
                    root,
                    delayedTrainingImportId,
                    mode: HistoricalResearchMode.StrictPointInTime,
                    origin: explicitOrigin,
                    evaluationAsOfUtc: originCutoff),
                CancellationToken.None);
            Assert.Equal(originCutoff, delayedTraining.Content.OriginInformationCutoffUtc);
            HistoricalDatasetStoredImport delayedStored = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(delayedTrainingImportId, CancellationToken.None);
            Assert.Equal(
                originCutoff.AddHours(1),
                delayedStored.Result.Observations.Single(item => item.SessionDate == sessions[delayedAvailabilityIndex]).DataAvailableAtUtc);
            HistoricalForecastReplayRequest delayedRequest = CreateReplayRequest(
                root,
                delayedTrainingImportId,
                mode: HistoricalResearchMode.StrictPointInTime,
                origin: explicitOrigin,
                evaluationAsOfUtc: originCutoff);
            HistoricalResearchRunConfiguration delayedConfiguration = HistoricalResearchRunConfiguration.CreateForReplay(
                delayedRequest,
                explicitOrigin,
                sessions.Skip(401).Take(5).ToImmutableArray());
            HistoricalResearchDataset delayedDataset = new HistoricalResearchDatasetAdapter().Adapt(delayedStored, delayedConfiguration);
            Assert.Equal(
                originCutoff.AddHours(1),
                delayedDataset.Snapshot.Bars.Single(bar => bar.SessionDate == sessions[delayedAvailabilityIndex]).Provenance?.DataAvailableAtUtc);
            PointInTimeTrainingWindowBuilder pointInTimeBuilder = new();
            Assert.True(pointInTimeBuilder.TryResolveStartSession(
                delayedDataset.Snapshot,
                explicitOrigin,
                originCutoff,
                delayedRequest.TrainingWindow,
                delayedDataset.Calendar,
                CancellationToken.None,
                out DateOnly delayedStart,
                out _));
            PointInTimeTrainingWindow reconstructed = pointInTimeBuilder.Build(
                delayedDataset.Snapshot,
                explicitOrigin,
                originCutoff,
                delayedStart,
                delayedRequest.TrainingWindow,
                delayedDataset.Calendar,
                delayedConfiguration.CalendarIdentifier,
                delayedConfiguration.CalendarVersion,
                delayedDataset.Snapshot.Bars.ToDictionary(bar => bar.SessionDate),
                CancellationToken.None);
            Assert.Equal(400, reconstructed.Observations.Length);
            Assert.True(delayedTraining.Content.TrainingWindow.OriginAvailable);
            Assert.False(delayedTraining.Content.TrainingWindow.TrainingWindowEligible);
            Assert.Equal(401, delayedTraining.Content.TrainingWindow.ExpectedScheduledSessionCount);
            Assert.Equal(400, delayedTraining.Content.TrainingWindow.AvailableEligibleObservationCount);
            Assert.Null(delayedTraining.Content.TrainingWindow.ActualTrainingObservationCount);
            Assert.All(delayedTraining.Content.TrainingWindow.ModelExecutions, model =>
            {
                Assert.False(model.ForecastAttempted);
                Assert.Equal(WalkForwardModelExecutionStatus.NotInvoked, model.ExecutionStatus);
                Assert.Null(model.TrainingObservationCount);
            });
            Assert.Equal(110, delayedTraining.Content.DisplayContext.ExpectedHistoricalSessionCount);
            Assert.Equal(109, delayedTraining.Content.DisplayContext.AvailableEligibleHistoricalObservationCount);
            Assert.Equal(1, delayedTraining.Content.DisplayContext.MissingScheduledSessionCount);
            Assert.Equal(delayedTraining.Content.HistoricalPriceSeries[0].SessionDate,
                delayedTraining.Content.DisplayContext.FirstAvailableEligibleHistoricalSession);
            Assert.Equal(19, delayedTraining.Content.HistoricalPriceSeries.Count(point =>
                point.SessionDate < delayedTraining.Content.DisplayContext.RequestedDisplayStartSession));
            Assert.Equal(90, delayedTraining.Content.DisplayContext.HistoricalDisplayObservationCount);
            Assert.DoesNotContain(delayedTraining.Content.HistoricalPriceSeries, point => point.SessionDate == sessions[delayedAvailabilityIndex]);

            string delayedRollingImportId = await ImportFixtureAsync(
                root,
                includeAvailability: true,
                availabilityDelayIndex: 350,
                delayedAvailabilityAtUtc: originCutoff.AddHours(1),
                sessionCount: sessionCount);
            HistoricalForecastReplayResult delayedRolling = await workflow.ReplayAsync(
                CreateReplayRequest(
                    root,
                    delayedRollingImportId,
                    mode: HistoricalResearchMode.StrictPointInTime,
                    origin: explicitOrigin,
                    trainingWindow: new TrainingWindowSpecification(
                        TrainingWindowMode.Rolling,
                        60,
                        63,
                        MissingSessionBehavior.RejectWindow),
                    evaluationAsOfUtc: originCutoff),
                CancellationToken.None);
            Assert.False(delayedRolling.Content.TrainingWindow.TrainingWindowEligible);
            Assert.Equal(63, delayedRolling.Content.TrainingWindow.ExpectedScheduledSessionCount);
            Assert.Equal(62, delayedRolling.Content.TrainingWindow.AvailableEligibleObservationCount);
            Assert.Null(delayedRolling.Content.TrainingWindow.ActualTrainingObservationCount);
            Assert.All(delayedRolling.Content.TrainingWindow.ModelExecutions, model =>
            {
                Assert.False(model.ForecastAttempted);
                Assert.Equal(WalkForwardModelExecutionStatus.NotInvoked, model.ExecutionStatus);
                Assert.Null(model.TrainingObservationCount);
            });
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task Replay_InsufficientHistoryAndUnavailableAdjustedCloseRemainExplicitAndCancellationIsHonored()
    {
        string root = CreateDirectory();
        try
        {
            string shortImportId = await ImportFixtureAsync(root, includeAvailability: false, sessionCount: 60);
            List<DateOnly> sessions = CreateSessions(60);
            HistoricalForecastReplayResult insufficient = await new HistoricalForecastReplayWorkflow().ReplayAsync(
                CreateReplayRequest(root, shortImportId),
                CancellationToken.None);
            Assert.False(insufficient.Content.TrainingWindow.TrainingWindowEligible);
            Assert.Equal(55, insufficient.Content.DisplayContext.ExpectedHistoricalSessionCount);
            Assert.Equal(55, insufficient.Content.DisplayContext.AvailableEligibleHistoricalObservationCount);
            Assert.Equal(0, insufficient.Content.DisplayContext.MissingScheduledSessionCount);
            Assert.Equal(55, insufficient.Content.DisplayContext.HistoricalDisplayObservationCount);
            Assert.Equal(sessions[0], insufficient.Content.DisplayContext.FirstAvailableEligibleHistoricalSession);
            Assert.Equal(sessions[0], insufficient.Content.HistoricalPriceSeries[0].SessionDate);
            Assert.All(insufficient.Content.Targets.SelectMany(target => target.Forecasts), forecast =>
                Assert.Equal(ForecastStatus.InsufficientHistory, forecast.ForecastStatus));
            Assert.Contains(insufficient.Content.Diagnostics, item => item.Code == "historical.research.training_window.insufficient_history");

            string unknownAdjustmentId = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                priceAdjustmentPolicy: "Unknown",
                sessionCount: 500);
            HistoricalForecastReplayException noRawFallback = await Assert.ThrowsAsync<HistoricalForecastReplayException>(
                () => new HistoricalForecastReplayWorkflow().ReplayAsync(CreateReplayRequest(root, unknownAdjustmentId), CancellationToken.None));
            Assert.Equal("replay.adjusted_close_unavailable", noRawFallback.Code);
            Assert.Contains("raw close is not used as a fallback", noRawFallback.Message, StringComparison.Ordinal);
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CreateReplayRequest(root, shortImportId, displayContextLength: 10_001));

            using CancellationTokenSource canceled = new();
            canceled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => new HistoricalForecastReplayWorkflow().ReplayAsync(CreateReplayRequest(root, shortImportId), canceled.Token));
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task GetAsync_RejectsRechecksummedReportDescriptionAndInterpretationTampering()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(root, includeAvailability: false, omitSessionIndex: 75);
            string configuration = await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.Retrospective);
            HistoricalResearchRunOutcome outcome = await new HistoricalResearchRunWorkflow().RunAsync(configuration, CancellationToken.None);
            string artifactDirectory = Path.Combine(root, "research-store", "historical-research", "runs", outcome.RunId);
            HistoricalResearchArtifactStore store = new(Path.Combine(root, "research-store"), Path.Combine(root, "historical-store"));
            byte[] originalReport = await File.ReadAllBytesAsync(Path.Combine(artifactDirectory, "report.json"));
            byte[] originalManifest = await File.ReadAllBytesAsync(Path.Combine(artifactDirectory, "manifest.json"));
            Action<JsonNode>[] mutations =
            [
                report => report["dataset"]!["observationCount"] = report["dataset"]!["observationCount"]!.GetValue<int>() + 1,
                report => report["dataset"]!["firstSession"] = "2022-01-03",
                report => report["dataset"]!["lastSession"] = "2026-01-03",
                report => report["dataset"]!["qualityWarningCount"] = report["dataset"]!["qualityWarningCount"]!.GetValue<int>() + 1,
                report => report["dataset"]!["missingTradingSessionCount"] = report["dataset"]!["missingTradingSessionCount"]!.GetValue<int>() + 1,
                report => report["dataset"]!["rejectedRowCount"] = report["dataset"]!["rejectedRowCount"]!.GetValue<int>() + 1,
                report => report["dataset"]!["qualityFindings"]!.AsArray().Add(new JsonObject { ["code"] = "tampered", ["message"] = "forged diagnostic" }),
                report => report["methodologicalLimitations"]!.AsArray().RemoveAt(0),
                report => report["interpretationGuidance"]![0] = "TensorSpace harmonic forecasting guarantees profitable trades.",
                report => SetMetricValue(report, "meanAbsoluteError", 987.0),
                report => SetMetricValue(report, "rootMeanSquaredError", 987.0),
                report => SetMetricValue(report, "directionalAccuracy", 987.0),
                report => report["matchedCohorts"]![0]!["models"]![0]!["meanAbsoluteError"]!["value"] = 987.0
            ];

            foreach (Action<JsonNode> mutate in mutations)
            {
                await RewriteReportAndChecksumAsync(artifactDirectory, mutate);
                try
                {
                    await Assert.ThrowsAsync<CorruptHistoricalResearchArtifactException>(
                        () => store.GetAsync(outcome.RunId, CancellationToken.None));
                }
                finally
                {
                    await File.WriteAllBytesAsync(Path.Combine(artifactDirectory, "report.json"), originalReport);
                    await File.WriteAllBytesAsync(Path.Combine(artifactDirectory, "manifest.json"), originalManifest);
                }
            }

            HistoricalResearchStoredRun validRun = await store.GetAsync(outcome.RunId, CancellationToken.None);
            Assert.Equal(importId, validRun.Report.Dataset.HistoricalImportId);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task GetAsync_RejectsSubstitutedAndMissingReferencedHistoricalImports()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(root, includeAvailability: false);
            string replacementImportId = await ImportFixtureAsync(root, includeAvailability: false, alterPricesFromIndex: 85);
            string configuration = await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.Retrospective);
            HistoricalResearchRunOutcome outcome = await new HistoricalResearchRunWorkflow().RunAsync(configuration, CancellationToken.None);
            HistoricalResearchArtifactStore store = new(Path.Combine(root, "research-store"), Path.Combine(root, "historical-store"));
            HistoricalResearchStoredRun validRun = await store.GetAsync(outcome.RunId, CancellationToken.None);
            Assert.Equal(importId, validRun.Report.Dataset.HistoricalImportId);

            string importsDirectory = Path.Combine(root, "historical-store", "historical-data", "imports");
            string referencedImportDirectory = Path.Combine(importsDirectory, importId);
            string replacementImportDirectory = Path.Combine(importsDirectory, replacementImportId);
            Directory.Delete(referencedImportDirectory, recursive: true);
            Directory.Move(replacementImportDirectory, referencedImportDirectory);
            HistoricalResearchArtifactStoreException substituted = await Assert.ThrowsAsync<HistoricalResearchArtifactStoreException>(
                () => store.GetAsync(outcome.RunId, CancellationToken.None));
            Assert.Contains(importId, substituted.Message, StringComparison.Ordinal);
            Assert.Contains("could not be located or verified", substituted.Message, StringComparison.Ordinal);

            Directory.Delete(referencedImportDirectory, recursive: true);
            HistoricalResearchArtifactStoreException missing = await Assert.ThrowsAsync<HistoricalResearchArtifactStoreException>(
                () => store.GetAsync(outcome.RunId, CancellationToken.None));
            Assert.Contains(importId, missing.Message, StringComparison.Ordinal);
            Assert.Contains("could not be located or verified", missing.Message, StringComparison.Ordinal);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task StrictWorkflow_EnforcesDeclaredCutoffsWithoutClaimingIndependentVerification()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(root, includeAvailability: true);
            string configuration = await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.StrictPointInTime);
            HistoricalResearchRunOutcome outcome = await new HistoricalResearchRunWorkflow().RunAsync(configuration, CancellationToken.None);

            Assert.Equal(HistoricalResearchMode.StrictPointInTime, outcome.Execution.Report.Experiment.ResearchMode);
            Assert.True(outcome.Execution.Report.Experiment.CutoffEnforcementPerformed);
            Assert.True(outcome.Execution.Report.Experiment.AvailabilityMetadataSupplied);
            Assert.True(outcome.Execution.Report.Dataset.AvailabilityMetadataComplete);
            Assert.False(outcome.Execution.Report.Experiment.IndependentHistoricalEvidenceVerified);
            Assert.False(outcome.Execution.Report.Dataset.HistoricalEvidenceIndependentlyVerified);
            Assert.All(outcome.Execution.ForecastLedger, row => Assert.NotNull(row.OriginInformationCutoffUtc));
            Assert.All(outcome.Execution.EvaluationLedger, row => Assert.NotNull(row.OriginInformationCutoffUtc));
            Assert.All(outcome.Execution.EvaluationLedger.Where(row => row.OutcomeStatus == ForecastOutcomeStatus.Available), row => Assert.NotNull(row.OutcomeAvailableAtUtc));
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task RetrospectiveWorkflow_PreservesUnknownSourceRetrievalTimeThroughArtifacts()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                includeSourceRetrievedAt: false);
            HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(importId, CancellationToken.None);
            HistoricalResearchRunConfiguration configuration = await LoadRetrospectiveConfigurationAsync(root, importId);
            HistoricalResearchDataset dataset = new HistoricalResearchDatasetAdapter().Adapt(imported, configuration);

            Assert.Null(imported.Result.Specification.SourceRetrievedAtUtc);
            Assert.Null(dataset.Snapshot.Provenance.RetrievedAtUtc);
            Assert.All(dataset.Snapshot.Bars, bar => Assert.Null(bar.Provenance?.RetrievedAtUtc));
            Assert.Equal(imported.ImportedAtUtc, dataset.Snapshot.CreatedAtUtc);

            JsonElement snapshotJson = JsonSerializer.SerializeToElement(dataset.Snapshot);
            Assert.Equal(JsonValueKind.Null, snapshotJson.GetProperty("Provenance").GetProperty("RetrievedAtUtc").ValueKind);
            Assert.Equal(JsonValueKind.Null, snapshotJson.GetProperty("Bars")[0].GetProperty("Provenance").GetProperty("RetrievedAtUtc").ValueKind);

            HistoricalResearchRunOutcome outcome = await new HistoricalResearchRunWorkflow().RunAsync(
                await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.Retrospective),
                CancellationToken.None);
            HistoricalResearchArtifactStore store = new(Path.Combine(root, "research-store"), Path.Combine(root, "historical-store"));
            HistoricalResearchStoredRun stored = await store.GetAsync(outcome.RunId, CancellationToken.None);

            Assert.Null(stored.Specification.Data.SourceRetrievedAtUtc);
            Assert.Null(stored.Report.Dataset.SourceRetrievedAtUtc);
            Assert.Contains(stored.Report.MethodologicalLimitations, item => item.Contains("Source retrieval time is unknown", StringComparison.Ordinal));
            Assert.Contains(stored.Report.MethodologicalLimitations, item => item.Contains("Historical per-observation availability is unknown", StringComparison.Ordinal));
            Assert.Contains(stored.Report.MethodologicalLimitations, item => item.Contains("no retrieval timestamp or historical availability timestamp was inferred or fabricated", StringComparison.Ordinal));

            using StringWriter inspectOutput = new();
            int inspectExit = await AetherionCliHost.RunAsync(
                ["a1", "historical", "inspect", "--run", outcome.RunId, "--store", Path.Combine(root, "research-store"), "--historical-data-store", Path.Combine(root, "historical-store")],
                inspectOutput,
                CancellationToken.None);
            Assert.Equal(0, inspectExit);
            Assert.Contains("Source retrieval time: UNKNOWN", inspectOutput.ToString(), StringComparison.Ordinal);

            string runDirectory = Path.Combine(root, "research-store", "historical-research", "runs", outcome.RunId);
            using JsonDocument specificationDocument = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(runDirectory, "specification.json")));
            Assert.Equal(JsonValueKind.Null, specificationDocument.RootElement.GetProperty("specification").GetProperty("sourceRetrievedAtUtc").ValueKind);
            using JsonDocument reportDocument = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(runDirectory, "report.json")));
            Assert.Equal(JsonValueKind.Null, reportDocument.RootElement.GetProperty("dataset").GetProperty("sourceRetrievedAtUtc").ValueKind);
            using JsonDocument manifestDocument = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(runDirectory, "manifest.json")));
            Assert.False(manifestDocument.RootElement.TryGetProperty("sourceRetrievedAtUtc", out _));
            using JsonDocument exportDocument = JsonDocument.Parse(HistoricalResearchArtifactStore.Export(stored));
            Assert.Equal(JsonValueKind.Null, exportDocument.RootElement.GetProperty("specification").GetProperty("specification").GetProperty("sourceRetrievedAtUtc").ValueKind);
            Assert.Equal(JsonValueKind.Null, exportDocument.RootElement.GetProperty("report").GetProperty("dataset").GetProperty("sourceRetrievedAtUtc").ValueKind);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task RetrospectiveAdmission_RejectsStructurallyInvalidImport()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(root, includeAvailability: false, includeSourceRetrievedAt: false, invalidOhlc: true);
            HistoricalResearchRunConfiguration configuration = await LoadRetrospectiveConfigurationAsync(root, importId);
            HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(importId, CancellationToken.None);

            HistoricalResearchAdmissionException exception = Assert.Throws<HistoricalResearchAdmissionException>(
                () => new HistoricalResearchDatasetAdapter().Adapt(imported, configuration));

            Assert.Contains("structurally invalid", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task RetrospectiveAdmission_RejectsMissingUsableAdjustedClose()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                includeSourceRetrievedAt: false,
                priceAdjustmentPolicy: "Unknown");
            HistoricalResearchRunConfiguration configuration = await LoadRetrospectiveConfigurationAsync(root, importId);
            HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(importId, CancellationToken.None);

            HistoricalResearchAdmissionException exception = Assert.Throws<HistoricalResearchAdmissionException>(
                () => new HistoricalResearchDatasetAdapter().Adapt(imported, configuration));

            Assert.Contains("semantically usable normalized adjusted close", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Theory]
    [InlineData("instrument")]
    [InlineData("calendar")]
    public async Task RetrospectiveAdmission_RejectsConfiguredIdentityMismatch(string mismatch)
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(root, includeAvailability: false, includeSourceRetrievedAt: false);
            string configurationPath = await WriteResearchConfigurationAsync(
                root,
                importId,
                HistoricalResearchMode.Retrospective,
                expectedInstrumentId: mismatch == "instrument" ? "US:NASDAQ:OTHER" : null,
                calendarIdentifier: mismatch == "calendar" ? "other-calendar" : null);
            HistoricalResearchRunConfiguration configuration = await HistoricalResearchRunConfiguration.LoadAsync(configurationPath, CancellationToken.None);
            HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(importId, CancellationToken.None);

            HistoricalResearchAdmissionException exception = Assert.Throws<HistoricalResearchAdmissionException>(
                () => new HistoricalResearchDatasetAdapter().Adapt(imported, configuration));

            Assert.Contains(mismatch == "instrument" ? "instrument identity" : "calendar identity", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Theory]
    [InlineData("source")]
    [InlineData("market")]
    [InlineData("time-zone")]
    public async Task RetrospectiveAdmission_RejectsMissingUnrelatedProvenance(string missingField)
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                includeSourceRetrievedAt: false,
                sourceIdentifier: missingField == "source" ? null : "synthetic-integration-fixture-not-market-data",
                declaredMarket: missingField == "market" ? null : "NYSE",
                declaredTimeZoneId: missingField == "time-zone" ? null : "America/New_York");
            HistoricalResearchRunConfiguration configuration = await LoadRetrospectiveConfigurationAsync(root, importId);
            HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(importId, CancellationToken.None);

            HistoricalResearchAdmissionException exception = Assert.Throws<HistoricalResearchAdmissionException>(
                () => new HistoricalResearchDatasetAdapter().Adapt(imported, configuration));

            Assert.Contains("compatible dataset", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task StrictAdmission_RejectsUnknownSourceRetrievalTimeEvenWhenAvailabilityIsComplete()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(
                root,
                includeAvailability: true,
                includeSourceRetrievedAt: false);
            HistoricalResearchRunConfiguration configuration = await HistoricalResearchRunConfiguration.LoadAsync(
                await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.StrictPointInTime),
                CancellationToken.None);
            HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(importId, CancellationToken.None);

            HistoricalResearchAdmissionException exception = Assert.Throws<HistoricalResearchAdmissionException>(
                () => new HistoricalResearchDatasetAdapter().Adapt(imported, configuration));

            Assert.Contains("source retrieval time", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task StrictAdmission_RejectsUnknownAvailabilityAndFingerprintIgnoresOperationalImportId()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(root, includeAvailability: false);
            string configurationPath = await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.StrictPointInTime);
            HistoricalResearchRunConfiguration configuration = await HistoricalResearchRunConfiguration.LoadAsync(configurationPath, CancellationToken.None);
            HistoricalDatasetStoredImport stored = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(importId, CancellationToken.None);
            HistoricalResearchAdmissionException exception = Assert.Throws<HistoricalResearchAdmissionException>(
                () => new HistoricalResearchDatasetAdapter().Adapt(stored, configuration));
            Assert.Contains("complete explicit availability metadata", exception.Message, StringComparison.Ordinal);

            string secondImportId = await ImportFixtureAsync(root, includeAvailability: false);
            HistoricalDatasetStoredImport secondStored = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(secondImportId, CancellationToken.None);
            HistoricalResearchRunConfiguration firstRetrospectiveConfiguration = await LoadRetrospectiveConfigurationAsync(root, importId);
            HistoricalResearchRunConfiguration secondConfiguration = await LoadRetrospectiveConfigurationAsync(root, secondImportId);
            HistoricalResearchDataset firstDataset = new HistoricalResearchDatasetAdapter().Adapt(stored, firstRetrospectiveConfiguration);
            HistoricalResearchDataset secondDataset = new HistoricalResearchDatasetAdapter().Adapt(secondStored, secondConfiguration);
            HistoricalResearchExperimentSpecification firstSpecification = HistoricalResearchExperimentSpecification.Create(firstRetrospectiveConfiguration, firstDataset);
            HistoricalResearchExperimentSpecification secondSpecification = HistoricalResearchExperimentSpecification.Create(secondConfiguration, secondDataset);
            Assert.Equal(stored.Result.ResearchFingerprint, secondStored.Result.ResearchFingerprint);
            Assert.Equal(firstSpecification.ResearchFingerprint, secondSpecification.ResearchFingerprint);
            Assert.NotEqual(firstSpecification.Data.HistoricalImportId, secondSpecification.Data.HistoricalImportId);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task RetrospectiveExecution_ExcludesFuturePriceChangesAndNeverInterpolatesMissingSessions()
    {
        string root = CreateDirectory();
        try
        {
            string originalImportId = await ImportFixtureAsync(root, includeAvailability: false);
            string changedFutureImportId = await ImportFixtureAsync(root, includeAvailability: false, alterPricesFromIndex: 85);
            HistoricalResearchRunConfiguration originalConfiguration = await HistoricalResearchRunConfiguration.LoadAsync(
                await WriteResearchConfigurationAsync(root, originalImportId, HistoricalResearchMode.Retrospective),
                CancellationToken.None);
            HistoricalResearchRunConfiguration changedConfiguration = await HistoricalResearchRunConfiguration.LoadAsync(
                await WriteResearchConfigurationAsync(root, changedFutureImportId, HistoricalResearchMode.Retrospective),
                CancellationToken.None);
            HistoricalDatasetArtifactStore importStore = new(Path.Combine(root, "historical-store"));
            HistoricalResearchDatasetAdapter adapter = new();
            HistoricalResearchDataset originalDataset = adapter.Adapt(await importStore.GetAsync(originalImportId, CancellationToken.None), originalConfiguration);
            HistoricalResearchDataset changedDataset = adapter.Adapt(await importStore.GetAsync(changedFutureImportId, CancellationToken.None), changedConfiguration);
            HistoricalResearchExecution original = await new HistoricalResearchExecutor().ExecuteAsync(originalConfiguration, originalDataset);
            HistoricalResearchExecution changed = await new HistoricalResearchExecutor().ExecuteAsync(changedConfiguration, changedDataset);
            Assert.Equal(
                original.ForecastLedger.Select(row => (row.ModelIdentifier, row.OriginSession, row.HorizonTradingSessions, row.ForecastStatus, row.PredictedAdjustedClose)),
                changed.ForecastLedger.Select(row => (row.ModelIdentifier, row.OriginSession, row.HorizonTradingSessions, row.ForecastStatus, row.PredictedAdjustedClose)));

            string missingImportId = await ImportFixtureAsync(root, includeAvailability: false, omitSessionIndex: 75);
            HistoricalResearchRunConfiguration missingConfiguration = await HistoricalResearchRunConfiguration.LoadAsync(
                await WriteResearchConfigurationAsync(root, missingImportId, HistoricalResearchMode.Retrospective),
                CancellationToken.None);
            HistoricalResearchDataset missingDataset = adapter.Adapt(await importStore.GetAsync(missingImportId, CancellationToken.None), missingConfiguration);
            HistoricalResearchExecution missing = await new HistoricalResearchExecutor().ExecuteAsync(missingConfiguration, missingDataset);
            Assert.Contains(missing.ForecastLedger, row =>
                !row.OriginEligible
                && row.Diagnostics.Any(diagnostic => diagnostic.Code == "historical.research.training_window.incomplete"));
            Assert.DoesNotContain(missing.ForecastLedger, row =>
                row.OriginSession > missing.Dataset.Snapshot.Bars[75].SessionDate
                && row.OriginEligible);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    private static (string Skia, string HarfBuzz) GetPlatformNativeAssetPackageIds()
    {
        if (OperatingSystem.IsWindows())
        {
            return ("SkiaSharp.NativeAssets.Win32", "HarfBuzzSharp.NativeAssets.Win32");
        }

        if (OperatingSystem.IsMacOS())
        {
            return ("SkiaSharp.NativeAssets.macOS", "HarfBuzzSharp.NativeAssets.macOS");
        }

        if (OperatingSystem.IsLinux())
        {
            return ("SkiaSharp.NativeAssets.Linux.NoDependencies", "HarfBuzzSharp.NativeAssets.Linux");
        }

        throw new PlatformNotSupportedException("The visualization integration test requires Windows, macOS, or Linux.");
    }

    private static async Task SaveOptionalDemonstrationPngs(
        string root,
        HistoricalForecastReplayResult replay,
        ForecastReplayChartData defaultChartData)
    {
        string? outputDirectory = Environment.GetEnvironmentVariable("AETHERION_A2V3R3_DEMO_DIR");
        if (string.IsNullOrWhiteSpace(outputDirectory))
        {
            return;
        }

        Directory.CreateDirectory(outputDirectory);
        string token = Guid.NewGuid().ToString("N");
        ScottPlotForecastReplayRenderer renderer = new();
        ForecastReplayChartDataBuilder builder = new();
        string completeImportId = await ImportFixtureAsync(root, includeAvailability: false, sessionCount: 161);
        HistoricalForecastReplayResult completeReplay = await new HistoricalForecastReplayWorkflow().ReplayAsync(
            CreateReplayRequest(root, completeImportId));
        ForecastReplayChartData completeOverview = builder.Build(completeReplay);
        ForecastReplayChartData completeDetail = builder.Build(
            completeReplay,
            new ForecastReplayChartOptions(view: ForecastReplayChartView.ForecastDetail));
        List<(string Name, ForecastReplayChartData Data)> demonstrations =
        [
            ("historical-overview-complete-1600x900", completeOverview),
            ("forecast-detail-complete-1600x900", completeDetail),
            ("historical-overview-missing-observations-1600x900", defaultChartData),
            ("minimum-supported-640x480", builder.Build(
                completeReplay,
                new ForecastReplayChartOptions(width: ForecastReplayChartOptions.MinimumWidth, height: ForecastReplayChartOptions.MinimumHeight)))
        ];

        HistoricalForecastReplayContent failedContent = replay.Content with
        {
            Targets = replay.Content.Targets.Select((target, targetIndex) => target with
            {
                ActualStatus = targetIndex == 2 ? ForecastOutcomeStatus.Missing : target.ActualStatus,
                ActualAdjustedClose = targetIndex == 2 ? null : target.ActualAdjustedClose,
                ActualAvailableAtUtc = targetIndex == 2 ? null : target.ActualAvailableAtUtc,
                Forecasts = target.Forecasts.Select(forecast => forecast.ModelIdentifier == "tensorspace.harmonic"
                    || (forecast.ModelIdentifier == "baseline.naive" && targetIndex > 0)
                    ? forecast with { ForecastStatus = ForecastStatus.ModelFailure, PredictedAdjustedClose = null }
                    : forecast).ToImmutableArray()
            }).ToImmutableArray()
        };
        demonstrations.Add(("forecast-detail-missing-outcomes-failed-forecasts-1600x900", builder.Build(
            replay with { Content = failedContent },
            new ForecastReplayChartOptions(view: ForecastReplayChartView.ForecastDetail))));

        foreach ((string name, ForecastReplayChartData data) in demonstrations)
        {
            string path = Path.Combine(outputDirectory, $"a2v3-r3-{name}-{token}.png");
            ForecastReplayChartRenderResult result = renderer.Render(data, path);
            Console.WriteLine($"A2-V.3 R3 demo: {result.OutputPath} | {result.Width}x{result.Height} | SHA-256 {result.PngSha256}");
        }
    }

    private static async Task<string> ImportFixtureAsync(
        string root,
        bool includeAvailability,
        int? alterPricesFromIndex = null,
        int? omitSessionIndex = null,
        int? availabilityDelayIndex = null,
        DateTimeOffset? delayedAvailabilityAtUtc = null,
        bool includeSourceRetrievedAt = true,
        bool invalidOhlc = false,
        string priceAdjustmentPolicy = "SplitAdjusted",
        string? sourceIdentifier = "synthetic-integration-fixture-not-market-data",
        string? declaredMarket = "NYSE",
        string? declaredTimeZoneId = "America/New_York",
        int sessionCount = 130,
        IEnumerable<DateOnly>? exceptionalCalendarClosures = null,
        decimal adjustedCloseOffset = 0m,
        int? extremePriceIndex = null,
        IEnumerable<int>? omitSessionIndices = null)
    {
        string csvPath = Path.Combine(root, "synthetic.csv");
        string importConfigurationPath = Path.Combine(root, $"import-{Guid.NewGuid():N}.json");
        string storePath = Path.Combine(root, "historical-store");
        DateOnly[] closures = (exceptionalCalendarClosures ?? []).ToArray();
        HashSet<int> omittedIndices = (omitSessionIndices ?? []).ToHashSet();
        if (omitSessionIndex.HasValue)
        {
            omittedIndices.Add(omitSessionIndex.Value);
        }

        UsEquityTradingCalendar calendar = new("NYSE", closures);
        DateOnly firstSession = new(2023, 1, 3);
        List<DateOnly> sessions = [firstSession];
        for (int index = 1; index < sessionCount; index++)
        {
            sessions.Add(calendar.NextTradingSession(sessions[^1]));
        }

        StringBuilder csv = new();
        csv.Append(includeAvailability
            ? "Date,Open,High,Low,Close,AdjustedClose,Volume,DataAvailableAtUtc,ProviderRevisionId\n"
            : "Date,Open,High,Low,Close,AdjustedClose,Volume\n");
        for (int index = 0; index < sessions.Count; index++)
        {
            if (omittedIndices.Contains(index))
            {
                continue;
            }

            decimal price = index == extremePriceIndex
                ? decimal.MaxValue
                : 100m + (index * 0.12m) + (decimal)Math.Sin(index * 0.17) * 2m;
            if (alterPricesFromIndex.HasValue && index >= alterPricesFromIndex.Value)
            {
                price += 500m;
            }
            string value = price.ToString("0.0000", CultureInfo.InvariantCulture);
            string openValue = invalidOhlc && index == 10
                ? (price + 2m).ToString("0.0000", CultureInfo.InvariantCulture)
                : value;
            string adjustedValue = (price + adjustedCloseOffset).ToString("0.0000", CultureInfo.InvariantCulture);
            string date = sessions[index].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            csv.Append(date).Append(',').Append(openValue).Append(',').Append(value).Append(',').Append(value).Append(',').Append(value).Append(',').Append(adjustedValue).Append(",1000");
            if (includeAvailability)
            {
                DateTimeOffset availability = index == availabilityDelayIndex && delayedAvailabilityAtUtc.HasValue
                    ? delayedAvailabilityAtUtc.Value
                    : new DateTimeOffset(sessions[index].ToDateTime(new TimeOnly(22, 0), DateTimeKind.Utc));
                csv.Append(',').Append(availability.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)).Append(",rev-").Append(index.ToString(CultureInfo.InvariantCulture));
            }

            csv.Append('\n');
        }

        await File.WriteAllTextAsync(csvPath, csv.ToString(), new UTF8Encoding(false));
        object importConfiguration = new
        {
            schemaId = HistoricalDatasetImportConfigurationLoader.SchemaIdentifier,
            schemaVersion = 1,
            sourceCsvPath = Path.GetFileName(csvPath),
            storageDirectory = "historical-store",
            specification = new
            {
                datasetIdentifier = "synthetic-historical-integration-fixture",
                instrument = new { instrumentId = "US:NYSE:DEMO", symbol = "DEMO", exchange = "NYSE", currency = "USD", assetType = "Equity" },
                sourceIdentifier,
                sourceFormat = "csv",
                sourceFormatVersion = "1",
                sourceFilename = "synthetic.csv",
                declaredMarket,
                declaredTimeZoneId,
                priceAdjustmentPolicy,
                volumeAdjustmentPolicy = "Raw",
                providerRevisionIdentifier = (string?)null,
                providerAdjustmentMethodology = (string?)null,
                providerVolumeAdjustmentMethodology = (string?)null,
                sourceRetrievedAtUtc = includeSourceRetrievedAt ? "2025-01-01T00:00:00Z" : null,
                availabilityPolicy = includeAvailability ? "ExplicitPerObservation" : "UnknownHistoricalAvailability",
                calendarIdentifier = HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
                calendarVersion = HistoricalImportCalendarResolver.UsEquityCalendarVersion,
                missingSessionPolicy = omittedIndices.Count > 0 ? "Warn" : "RejectImport",
                duplicateSessionPolicy = "RejectImport",
                invalidRowPolicy = "RejectImport",
                importAdjustedCloseColumn = true,
                importAvailabilityColumn = includeAvailability,
                importProviderRevisionColumn = includeAvailability,
                closeEqualsAdjustedCloseDeclared = false,
                exceptionalCalendarClosures = closures.Select(date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToArray(),
                importSchemaVersion = 1
            }
        };
        await File.WriteAllTextAsync(importConfigurationPath, JsonSerializer.Serialize(importConfiguration), new UTF8Encoding(false));
        HistoricalDatasetImportOutcome outcome = await new HistoricalDatasetImportWorkflow().ImportAsync(importConfigurationPath, CancellationToken.None);
        return outcome.StoredImport.ImportId;
    }

    private static async Task<string> WriteResearchConfigurationAsync(
        string root,
        string importId,
        HistoricalResearchMode mode,
        string? expectedInstrumentId = null,
        string? calendarIdentifier = null,
        DateOnly? singleOrigin = null)
    {
        HistoricalResearchRunConfigurationMetadata metadata = GetFixtureRange();
        UsEquityTradingCalendar calendar = new("NYSE");
        DateOnly originStart = singleOrigin ?? metadata.OriginStartSession;
        DateOnly originEnd = singleOrigin ?? metadata.OriginEndSession;
        DateOnly evaluationStart = singleOrigin.HasValue ? calendar.NextTradingSession(singleOrigin.Value) : metadata.EvaluationStartSession;
        DateOnly evaluationEnd = singleOrigin.HasValue ? calendar.AddTradingSessions(singleOrigin.Value, 5) : metadata.EvaluationEndSession;
        object configuration = new
        {
            schemaVersion = 1,
            historicalDataStore = "historical-store",
            historicalImportId = importId,
            researchStore = "research-store",
            expectedInstrumentId = expectedInstrumentId ?? "US:NYSE:DEMO",
            calendar = new
            {
                identifier = calendarIdentifier ?? HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
                version = HistoricalImportCalendarResolver.UsEquityCalendarVersion
            },
            researchMode = mode.ToString(),
            originStartSession = originStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            originEndSession = originEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            originStrideTradingSessions = 1,
            evaluationStartSession = evaluationStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            evaluationEndSession = evaluationEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            horizons = new[] { 1, 2, 3, 4, 5 },
            trainingWindow = new { mode = "Expanding", minimumObservationCount = 60, maximumLookbackTradingSessions = (int?)null, missingSessionBehavior = "RejectWindow" },
            evaluation = new { metrics = new[] { "MeanAbsoluteError", "RootMeanSquaredError", "DirectionalAccuracy", "RelativeMaeVsNaive" }, missingOutcomePolicy = "RetainAsUnscored", directionalAccuracyTiePolicy = "CountAsIncorrect", relativeMetricDenominatorPolicy = "MarkUndefinedWhenNaiveMaeIsZero" },
            evaluationAsOfPolicy = mode == HistoricalResearchMode.StrictPointInTime ? "ExplicitUtcTimestamp" : "RetrospectiveImportedSnapshot",
            evaluationAsOfUtc = mode == HistoricalResearchMode.StrictPointInTime ? "2025-02-01T00:00:00Z" : null,
            acceptQualityWarnings = true,
            models = new object[]
            {
                new { identifier = "baseline.naive", version = "1.0", configuration = new { } },
                new { identifier = "baseline.drift", version = "1.0", configuration = new { } },
                new { identifier = "tensorspace.harmonic", version = "1.0", configuration = new { schemaVersion = 1, frequencyCyclesPerSession = 0.05, includeLinearTrend = true, minimumObservations = 60, maximumConditionNumber = 10000000, relativeTolerance = 1e-8, absoluteTolerance = 1e-10 } }
            }
        };
        string path = Path.Combine(root, $"research-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(configuration), new UTF8Encoding(false));
        return path;
    }

    private static HistoricalForecastReplayRequest CreateReplayRequest(
        string root,
        string importId,
        HistoricalResearchMode mode = HistoricalResearchMode.Retrospective,
        DateOnly? origin = null,
        TrainingWindowSpecification? trainingWindow = null,
        int displayContextLength = 90,
        DateTimeOffset? evaluationAsOfUtc = null) =>
        new(
            Path.Combine(root, "historical-store"),
            importId,
            Path.Combine(root, "research-store"),
            "US:NYSE:DEMO",
            HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
            HistoricalImportCalendarResolver.UsEquityCalendarVersion,
            origin,
            trainingWindow ?? new TrainingWindowSpecification(
                TrainingWindowMode.Expanding,
                60,
                null,
                MissingSessionBehavior.RejectWindow),
            mode,
            mode == HistoricalResearchMode.StrictPointInTime
                ? evaluationAsOfUtc ?? new DateTimeOffset(2025, 2, 1, 0, 0, 0, TimeSpan.Zero)
                : null,
            DirectionalAccuracyTiePolicy.CountAsIncorrect,
            acceptQualityWarnings: true,
            displayContextObservationCount: displayContextLength);

    private static List<DateOnly> CreateSessions(int count, IEnumerable<DateOnly>? exceptionalClosures = null)
    {
        UsEquityTradingCalendar calendar = new("NYSE", exceptionalClosures);
        List<DateOnly> sessions = [new DateOnly(2023, 1, 3)];
        for (int index = 1; index < count; index++)
        {
            sessions.Add(calendar.NextTradingSession(sessions[^1]));
        }

        return sessions;
    }

    private static DateOnly MoveBackwardSessions(UsEquityTradingCalendar calendar, DateOnly date, int count)
    {
        DateOnly current = date;
        for (int index = 0; index < count; index++)
        {
            current = calendar.PreviousTradingSession(current);
        }

        return current;
    }

    private static IEnumerable<(string ModelIdentifier, int Horizon, ForecastStatus Status, decimal? Prediction)> GetNumericalForecasts(
        HistoricalForecastReplayContent content) =>
        content.Targets.SelectMany(target => target.Forecasts)
            .Select(forecast => (forecast.ModelIdentifier, forecast.HorizonTradingSessions, forecast.ForecastStatus, forecast.PredictedAdjustedClose));

    private static async Task<HistoricalResearchRunConfiguration> LoadRetrospectiveConfigurationAsync(string root, string importId) =>
        await HistoricalResearchRunConfiguration.LoadAsync(
            await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.Retrospective),
            CancellationToken.None);

    private static void SetMetricValue(JsonNode report, string metricName, double value)
    {
        JsonNode metric = report["modelResults"]!.AsArray()
            .SelectMany(result => result!["metrics"]!.AsArray())
            .First(item => string.Equals(item!["metric"]!.GetValue<string>(), metricName, StringComparison.Ordinal))!;
        metric["value"] = value;
    }

    private static async Task RewriteReportAndChecksumAsync(string artifactDirectory, Action<JsonNode> mutate)
    {
        string reportPath = Path.Combine(artifactDirectory, "report.json");
        string manifestPath = Path.Combine(artifactDirectory, "manifest.json");
        JsonNode report = JsonNode.Parse(await File.ReadAllBytesAsync(reportPath))!;
        mutate(report);
        byte[] reportBytes = JsonSerializer.SerializeToUtf8Bytes(report, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllBytesAsync(reportPath, reportBytes);
        JsonNode manifest = JsonNode.Parse(await File.ReadAllBytesAsync(manifestPath))!;
        JsonObject reportChecksum = Assert.IsType<JsonObject>(Assert.Single(
            manifest["checksums"]!.AsArray(),
            item => item!["name"]!.GetValue<string>() == "report.json"));
        reportChecksum["sha256"] = Convert.ToHexString(SHA256.HashData(reportBytes)).ToLowerInvariant();
        await File.WriteAllTextAsync(manifestPath, manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    private static HistoricalResearchRunConfigurationMetadata GetFixtureRange()
    {
        UsEquityTradingCalendar calendar = new("NYSE");
        DateOnly start = new(2023, 1, 3);
        DateOnly originStart = start;
        for (int index = 0; index < 70; index++) originStart = calendar.NextTradingSession(originStart);
        DateOnly originEnd = originStart;
        for (int index = 0; index < 9; index++) originEnd = calendar.NextTradingSession(originEnd);
        DateOnly evaluationStart = calendar.NextTradingSession(originStart);
        DateOnly evaluationEnd = originEnd;
        for (int index = 0; index < 5; index++) evaluationEnd = calendar.NextTradingSession(evaluationEnd);
        return new HistoricalResearchRunConfigurationMetadata(originStart, originEnd, evaluationStart, evaluationEnd);
    }

    private static string CreateDirectory()
    {
        string root = Path.Combine(Path.GetTempPath(), $"aetherion-historical-research-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        return root;
    }

    private static void DeleteDirectory(string root)
    {
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }

    private static Dictionary<string, string> GetFileHashes(string directory) => Directory.GetFiles(directory)
        .Order(StringComparer.Ordinal)
        .ToDictionary(
            path => Path.GetFileName(path)!,
            path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant(),
            StringComparer.Ordinal);

    private sealed record HistoricalResearchRunConfigurationMetadata(
        DateOnly OriginStartSession,
        DateOnly OriginEndSession,
        DateOnly EvaluationStartSession,
        DateOnly EvaluationEndSession);
}
