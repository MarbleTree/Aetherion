using System.Text.Json;
using Aetherion.Analysis.Scientific;
using Aetherion.Visualization;

public sealed class ScientificVisualizationIntegrationTests
{
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];

    [Fact]
    public void EmptyInverseAndInterceptOnlyResults_RenderWithoutFabricatingPeriodicComponents()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            ScientificAnalysisInput input = new("constant-series", Enumerable.Repeat(12d, 33).ToArray(), 700, 200, "USD/share", "USD/share");
            ScientificObservationWindow window = new(1, 32);
            ScientificSelectionConfiguration selection = ScientificSelectionConfiguration.Cs2();
            ScientificAnalysisConfiguration inverseConfiguration = new("empty-rm2", window,
                ScientificSmoothing.TrailingMa2, ScientificRemovedComponent.Mean, ScientificSpectralWindow.Rectangular,
                selection, ScientificReconstructionMethod.Rm2, ScientificReconstructionTarget.UntaperedResidual);
            ScientificAnalysisConfiguration harmonicConfiguration = new("intercept-rm3", window,
                ScientificSmoothing.TrailingMa2, ScientificRemovedComponent.Mean, ScientificSpectralWindow.Rectangular,
                selection, ScientificReconstructionMethod.Rm3, ScientificReconstructionTarget.UntaperedResidual);
            ScientificAnalysisEngine engine = new();
            ScientificAnalysisResult inverse = engine.Analyze(input, inverseConfiguration);
            ScientificAnalysisResult harmonic = engine.Analyze(input, harmonicConfiguration);

            Assert.Equal("no_eligible_components", inverse.FrequencyAnalysis.Selection!.Status);
            Assert.Equal(0, inverse.FrequencyAnalysis.Selection.SelectedCount);
            Assert.Equal("available", inverse.Reconstruction.AvailabilityStatus);
            Assert.Empty(inverse.Reconstruction.ComponentContributions);
            Assert.All(inverse.Reconstruction.Values, value => Assert.Equal(0, value, 12));

            Assert.Equal("no_eligible_components", harmonic.FrequencyAnalysis.Selection!.Status);
            Assert.Equal(0, harmonic.FrequencyAnalysis.Selection.SelectedCount);
            Assert.False(harmonic.FrequencyAnalysis.Selection.Components.Single(component => component.PositiveBinIndex == 0).IsSelected);
            Assert.Equal("available", harmonic.Reconstruction.AvailabilityStatus);
            Assert.Contains(harmonic.Reconstruction.ComponentContributions, component => component.ContributionId == "fit_intercept");
            Assert.DoesNotContain(harmonic.Reconstruction.ComponentContributions, component => component.FrequencyCyclesPerObservation.HasValue);

            ScientificAnalysisPngRenderer renderer = new();
            ScientificChartKind[] kinds = [ScientificChartKind.FrequencySpectrum, ScientificChartKind.WaveDecomposition];
            ScientificVisualizationResult inverseCharts = renderer.RenderAnalysis(inverse, inverseConfiguration,
                Path.Combine(root, "inverse"), chartKinds: kinds);
            ScientificVisualizationResult harmonicCharts = renderer.RenderAnalysis(harmonic, harmonicConfiguration,
                Path.Combine(root, "harmonic"), chartKinds: kinds);

            Assert.Contains(inverseCharts.Charts, chart => chart.ChartType == "frequency-spectrum" && chart.AvailabilityStatus == "no_eligible_components");
            Assert.Contains(inverseCharts.Charts, chart => chart.ChartType == "wave-empty-selection");
            Assert.Contains(harmonicCharts.Charts, chart => chart.ChartType == "fitted-intercept");
            Assert.DoesNotContain(harmonicCharts.Charts, chart => chart.ChartType == "wave-component");
            Assert.DoesNotContain(harmonicCharts.Charts, chart => chart.ChartType == "dc-contribution");
            AssertPngsAreValid(inverseCharts.Charts.Concat(harmonicCharts.Charts));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Renderer_PreservesAbsoluteSupportAndReportsIncompatibleAndFailedStates()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            ScientificAnalysisInput input = new("support-test", Enumerable.Range(0, 16).Select(index => Math.Sin(index)).ToArray(), 8_000, 90, "USD/share", "USD/share");
            ScientificAnalysisConfiguration incompatibleConfiguration = new("incompatible-rm1",
                new ScientificObservationWindow(0, 16), ScientificSmoothing.Identity, ScientificRemovedComponent.None,
                ScientificSpectralWindow.Rectangular, ScientificSelectionConfiguration.Cs1(1),
                ScientificReconstructionMethod.Rm1, ScientificReconstructionTarget.UntaperedResidual);
            ScientificAnalysisResult availableInputs = new ScientificAnalysisEngine().Analyze(input, incompatibleConfiguration);
            ScientificAnalysisPngRenderer renderer = new();
            ScientificVisualizationResult incompatibleCharts = renderer.RenderAnalysis(availableInputs, incompatibleConfiguration,
                Path.Combine(root, "incompatible"), chartKinds: [ScientificChartKind.SignalComparison, ScientificChartKind.FrequencySpectrum]);

            Assert.Equal("incompatible", availableInputs.Reconstruction.AvailabilityStatus);
            Assert.Contains(incompatibleCharts.Charts, chart => chart.ChartType == "frequency-spectrum"
                && chart.AvailabilityStatus == "not_run_incompatible_reconstruction");
            ScientificChartArtifact signal = Assert.Single(incompatibleCharts.Charts, chart => chart.ChartType == "signal-comparison");
            Assert.Equal(8_000, signal.FirstAbsoluteObservationCoordinate);
            Assert.Equal(8_015, signal.LastAbsoluteObservationCoordinate);

            ScientificObservationWindow comparisonWindow = new(0, 16);
            ScientificAnalysisConfiguration taperedConfiguration = new("tapered-target", comparisonWindow,
                ScientificSmoothing.Identity, ScientificRemovedComponent.None, ScientificSpectralWindow.Rectangular,
                ScientificSelectionConfiguration.Cs1(1), ScientificReconstructionMethod.Rm1,
                ScientificReconstructionTarget.TaperedResidual);
            ScientificAnalysisConfiguration residualConfiguration = new("residual-target", comparisonWindow,
                ScientificSmoothing.Identity, ScientificRemovedComponent.None, ScientificSpectralWindow.Rectangular,
                ScientificSelectionConfiguration.Cs1(1), ScientificReconstructionMethod.Rm2,
                ScientificReconstructionTarget.UntaperedResidual);
            ScientificAnalysisConfiguration[] comparisonConfigurations = [taperedConfiguration, residualConfiguration];
            ScientificComparisonResult comparison = new ScientificAnalysisEngine().Compare(
                "incompatible-domains", input, comparisonConfigurations);
            ScientificChartArtifact comparisonArtifact = renderer.RenderComparison(
                comparison, comparisonConfigurations, Path.Combine(root, "incompatible-comparison.png"));
            Assert.Equal("unavailable_incompatible_domain", comparison.Comparisons[0].AvailabilityStatus);
            Assert.Equal("unavailable_incompatible_domain", comparisonArtifact.AvailabilityStatus);

            ScientificAnalysisResult failed = availableInputs with
            {
                AvailabilityStatus = "failed",
                AvailabilityReason = "test spectral failure",
                FrequencyAnalysis = availableInputs.FrequencyAnalysis with
                {
                    AvailabilityStatus = "failed",
                    AvailabilityReason = "test spectral failure",
                    Bins = Array.Empty<ScientificFrequencyBin>(),
                    Selection = null,
                },
                Reconstruction = availableInputs.Reconstruction with
                {
                    AvailabilityStatus = "failed",
                    AvailabilityReason = "test spectral failure",
                    Values = Array.Empty<double>(),
                    ComponentContributions = Array.Empty<ScientificComponentContribution>(),
                    RestoredContributions = Array.Empty<ScientificComponentContribution>(),
                    Fidelity = null,
                    DynamicFidelity = null,
                },
            };
            ScientificVisualizationResult failedCharts = renderer.RenderAnalysis(failed, incompatibleConfiguration,
                Path.Combine(root, "failed"), chartKinds: [ScientificChartKind.FrequencySpectrum, ScientificChartKind.DynamicFidelity]);
            Assert.Contains(failedCharts.Charts, chart => chart.AvailabilityStatus == "failed");
            AssertPngsAreValid(failedCharts.Charts.Append(comparisonArtifact));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ComparisonChart_ReportsEveryDisplayedAndOmittedConfiguration()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            double[] observations = Enumerable.Range(0, 24)
                .Select(index => 15 + (0.25 * index) + Math.Sin(2 * Math.PI * index / 7))
                .ToArray();
            ScientificAnalysisInput input = new("comparison-coverage", observations, 5_000, 30, "USD/share", "USD/share");
            ScientificObservationWindow primaryWindow = new(1, 20);
            ScientificObservationWindow alternateWindow = new(2, 19);
            ScientificAnalysisConfiguration[] configurations =
            [
                CreateConfiguration("shown-identity", primaryWindow, ScientificSmoothing.Identity),
                CreateConfiguration("shown-ma2", primaryWindow, ScientificSmoothing.TrailingMa2),
                CreateConfiguration("other-support-1", alternateWindow, ScientificSmoothing.Identity),
                CreateConfiguration("other-support-2", alternateWindow, ScientificSmoothing.TrailingMa2),
                new("other-domain", primaryWindow, ScientificSmoothing.Identity, ScientificRemovedComponent.None,
                    ScientificSpectralWindow.Rectangular, ScientificSelectionConfiguration.Cs1(1),
                    ScientificReconstructionMethod.Rm1, ScientificReconstructionTarget.TaperedResidual),
                new("unavailable", primaryWindow, ScientificSmoothing.Identity, ScientificRemovedComponent.None,
                    ScientificSpectralWindow.Rectangular, ScientificSelectionConfiguration.Cs1(1),
                    ScientificReconstructionMethod.Rm2, ScientificReconstructionTarget.TaperedResidual),
                CreateConfiguration("other-unit", primaryWindow, ScientificSmoothing.Identity),
            ];
            ScientificComparisonResult comparison = new ScientificAnalysisEngine().Compare("coverage", input, configurations);
            ScientificAnalysisResult[] analyses = comparison.Analyses.ToArray();
            int otherUnitIndex = Array.FindIndex(analyses, item => item.ConfigurationId == "other-unit");
            analyses[otherUnitIndex] = analyses[otherUnitIndex] with
            {
                Reconstruction = analyses[otherUnitIndex].Reconstruction with { Unit = "EUR/share" },
            };
            comparison = comparison with { Analyses = analyses };

            ScientificAnalysisPngRenderer renderer = new();
            ScientificChartArtifact chart = renderer.RenderComparison(
                comparison, configurations, Path.Combine(root, "configuration-comparison.png"));

            Assert.Equal("available", chart.AvailabilityStatus);
            Assert.Equal(0, chart.DisplayedComponentCount);
            Assert.Equal(0, chart.OmittedComponentCount);
            Assert.Equal(2, chart.ConfigurationCoverage.Count(item => item.Displayed));
            Assert.Equal(5, chart.ConfigurationCoverage.Count(item => !item.Displayed));
            Assert.Contains(chart.ConfigurationCoverage, item => item.ConfigurationId == "shown-identity" && item.Displayed);
            Assert.Contains(chart.ConfigurationCoverage, item => item.ConfigurationId == "shown-ma2" && item.Displayed);
            Assert.Contains(chart.ConfigurationCoverage, item => item.ConfigurationId == "other-support-1"
                && item.OmissionReason!.Contains("incompatible support", StringComparison.Ordinal)
                && item.OmissionReason.Contains("another compatible group", StringComparison.Ordinal));
            Assert.Contains(chart.ConfigurationCoverage, item => item.ConfigurationId == "other-domain"
                && item.OmissionReason!.Contains("incompatible reconstruction domain", StringComparison.Ordinal));
            Assert.Contains(chart.ConfigurationCoverage, item => item.ConfigurationId == "unavailable"
                && item.OmissionReason!.Contains("reconstruction unavailable", StringComparison.Ordinal));
            Assert.Contains(chart.ConfigurationCoverage, item => item.ConfigurationId == "other-unit"
                && item.OmissionReason!.Contains("incompatible unit", StringComparison.Ordinal));

            ScientificAnalysisReportFiles reports = await ScientificAnalysisReportWriter.WriteAsync(
                analyses, configurations, comparison, [chart], root);
            using JsonDocument summary = JsonDocument.Parse(await File.ReadAllTextAsync(reports.JsonSummaryPath));
            Assert.Equal(configurations.Length, summary.RootElement.GetProperty("analyses").GetArrayLength());
            JsonElement chartMetadata = summary.RootElement.GetProperty("chartArtifacts")[0];
            Assert.Equal(2, chartMetadata.GetProperty("displayedConfigurationCount").GetInt32());
            Assert.Equal(5, chartMetadata.GetProperty("omittedConfigurationCount").GetInt32());
            Assert.Contains("another compatible group", await File.ReadAllTextAsync(reports.ComparisonMarkdownPath!));
            AssertPngIsValid(chart.OutputPath);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void WaveDecomposition_RendersDcSeparatelyAndLimitsOnlyPositiveFrequencyComponents()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            const int count = 32;
            double[] observations = Enumerable.Range(0, count)
                .Select(index => 10 + Math.Cos(2 * Math.PI * 3 * index / count) + 0.5 * Math.Sin(2 * Math.PI * 6 * index / count))
                .ToArray();
            ScientificAnalysisConfiguration configuration = new("all-components", new(0, count),
                ScientificSmoothing.Identity, ScientificRemovedComponent.None, ScientificSpectralWindow.Rectangular,
                ScientificSelectionConfiguration.Cs0(), ScientificReconstructionMethod.Rm2,
                ScientificReconstructionTarget.UntaperedResidual);
            ScientificAnalysisResult analysis = new ScientificAnalysisEngine().Analyze(
                new ScientificAnalysisInput("dc-series", observations, 100, 0, "unit", "unit"), configuration);
            int positiveFrequencyCount = analysis.Reconstruction.ComponentContributions
                .Count(item => item.FrequencyCyclesPerObservation is > 0);

            ScientificVisualizationResult charts = new ScientificAnalysisPngRenderer().RenderAnalysis(
                analysis, configuration, Path.Combine(root, "charts"),
                new ScientificVisualizationOptions(maximumVisibleComponents: 1), [ScientificChartKind.WaveDecomposition]);

            ScientificChartArtifact dc = Assert.Single(charts.Charts, chart => chart.ChartType == "dc-contribution");
            Assert.Equal(1, dc.DisplayedComponentCount);
            Assert.Equal(0, dc.OmittedComponentCount);
            ScientificChartArtifact periodic = Assert.Single(charts.Charts, chart => chart.ChartType == "wave-component");
            Assert.Equal(1, periodic.DisplayedComponentCount);
            Assert.Equal(positiveFrequencyCount - 1, periodic.OmittedComponentCount);
            ScientificChartArtifact combined = Assert.Single(charts.Charts, chart => chart.ChartType == "wave-combined-reconstruction");
            Assert.Equal(positiveFrequencyCount - 1, combined.OmittedComponentCount);
            AssertPngsAreValid(charts.Charts);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ScientificCli_MapsConfigurationsAndWritesComparisonChartsAndReports()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            string configurationPath = Path.Combine(root, "analysis.json");
            string json = """
                {
                  "schemaId": "aetherion.scientific-analysis-config.v1",
                  "schemaVersion": 1,
                  "comparisonId": "cli-mapping-test",
                  "outputDirectory": "output",
                  "input": {
                    "supportId": "cli-test-series",
                    "observations": [10, 11, 12, 11, 10, 9, 10, 11, 12],
                    "absoluteObservationOrigin": 300,
                    "localSampleOrigin": 40,
                    "sourceUnit": "USD/share",
                    "signalUnit": "USD/share",
                    "observationDates": ["2025-01-02", "2025-01-03", "2025-01-06", "2025-01-07", "2025-01-08", "2025-01-09", "2025-01-10", "2025-01-13", "2025-01-14"]
                  },
                  "configurations": [
                    {
                      "configurationId": "identity",
                      "observationWindow": { "startIndex": 1, "count": 8 },
                      "smoothing": "identity",
                      "removedComponent": "none",
                      "spectralWindow": "rectangular",
                      "selection": { "method": "cs1", "topK": 1 },
                      "reconstructionMethod": "rm2",
                      "reconstructionTarget": "untaperedResidual"
                    },
                    {
                      "configurationId": "moving-average",
                      "observationWindow": { "startIndex": 1, "count": 8 },
                      "smoothing": "trailingMa2",
                      "removedComponent": "none",
                      "spectralWindow": "rectangular",
                      "selection": { "method": "cs1", "topK": 1 },
                      "reconstructionMethod": "rm2",
                      "reconstructionTarget": "untaperedResidual"
                    }
                  ]
                }
                """;
            await File.WriteAllTextAsync(configurationPath, json);
            using StringWriter output = new();
            int exitCode = await ScientificAnalysisCliHost.RunAsync(
                ["run", "--config", configurationPath, "--charts", "signal,frequency,comparison", "--endpoint-length", "3"],
                output,
                CancellationToken.None);

            Assert.True(exitCode == 0, output.ToString());
            string outputDirectory = Path.Combine(root, "output");
            string summaryPath = Path.Combine(outputDirectory, "analysis-summary.json");
            string reportPath = Path.Combine(outputDirectory, "comparison-summary.md");
            string comparisonChartPath = Path.Combine(outputDirectory, "configuration-comparison.png");
            Assert.True(File.Exists(summaryPath));
            Assert.True(File.Exists(reportPath));
            AssertPngIsValid(comparisonChartPath);

            using JsonDocument summary = JsonDocument.Parse(await File.ReadAllTextAsync(summaryPath));
            JsonElement analyses = summary.RootElement.GetProperty("analyses");
            Assert.Equal(2, analyses.GetArrayLength());
            Assert.Equal("TrailingMa2", analyses[1].GetProperty("configuration").GetProperty("smoothing").GetString());
            Assert.Equal("R", analyses[1].GetProperty("reconstruction").GetProperty("domainId").GetString());
            Assert.Equal("available", summary.RootElement.GetProperty("comparisons")[0].GetProperty("availabilityStatus").GetString());
            JsonElement chartMetadata = Assert.Single(summary.RootElement.GetProperty("chartArtifacts").EnumerateArray(),
                chart => chart.GetProperty("chartType").GetString() == "configuration-comparison");
            Assert.Equal(2, chartMetadata.GetProperty("displayedConfigurationCount").GetInt32());
            Assert.Equal(0, chartMetadata.GetProperty("omittedConfigurationCount").GetInt32());
            Assert.Contains("Original-domain discrepancy", await File.ReadAllTextAsync(reportPath), StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Configuration comparison chart coverage", await File.ReadAllTextAsync(reportPath), StringComparison.OrdinalIgnoreCase);
            Assert.Contains("no configuration is identified as a winner", await File.ReadAllTextAsync(reportPath), StringComparison.OrdinalIgnoreCase);
        }

        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static ScientificAnalysisConfiguration CreateConfiguration(
        string id,
        ScientificObservationWindow window,
        ScientificSmoothing smoothing) => new(id, window, smoothing, ScientificRemovedComponent.None,
        ScientificSpectralWindow.Rectangular, ScientificSelectionConfiguration.Cs1(1),
        ScientificReconstructionMethod.Rm2, ScientificReconstructionTarget.UntaperedResidual);

    private static string CreateTemporaryDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), $"aetherion-scientific-visualization-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static void AssertPngsAreValid(IEnumerable<ScientificChartArtifact> artifacts)
    {
        foreach (ScientificChartArtifact artifact in artifacts)
        {
            AssertPngIsValid(artifact.OutputPath);
        }
    }

    private static void AssertPngIsValid(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        Assert.True(bytes.Length > 1_000);
        Assert.Equal(PngSignature, bytes[..PngSignature.Length]);
    }
}
