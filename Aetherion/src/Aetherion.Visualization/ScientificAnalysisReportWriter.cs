using System.Globalization;
using System.Text;
using System.Text.Json;
using Aetherion.Analysis.Scientific;

namespace Aetherion.Visualization;

public sealed record ScientificAnalysisReportFiles(string JsonSummaryPath, string? ComparisonMarkdownPath);

public static class ScientificAnalysisReportWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static async Task<ScientificAnalysisReportFiles> WriteAsync(
        IReadOnlyList<ScientificAnalysisResult> analyses,
        IReadOnlyList<ScientificAnalysisConfiguration> configurations,
        ScientificComparisonResult? comparison,
        IReadOnlyList<ScientificChartArtifact> charts,
        string outputDirectory,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(analyses);
        ArgumentNullException.ThrowIfNull(configurations);
        ArgumentNullException.ThrowIfNull(charts);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        if (analyses.Count == 0 || analyses.Count != configurations.Count
            || analyses.Where((analysis, index) => !string.Equals(
                analysis.ConfigurationId, configurations[index].ConfigurationId, StringComparison.Ordinal)).Any())
        {
            throw new ArgumentException("Analysis results and configurations must be nonempty and have matching IDs and order.", nameof(configurations));
        }

        string directory = Path.GetFullPath(outputDirectory);
        Directory.CreateDirectory(directory);
        string jsonPath = Path.Combine(directory, "analysis-summary.json");
        object summary = new
        {
            schemaId = "aetherion.scientific-analysis-summary.v1",
            comparisonId = comparison?.ComparisonId,
            analysisCount = analyses.Count,
            analyses = analyses.Select((analysis, index) => BuildAnalysisSummary(
                analysis, configurations[index], charts.Where(chart => chart.ConfigurationId == analysis.ConfigurationId), directory)).ToArray(),
            comparisons = comparison?.Comparisons.Select(BuildComparisonSummary).ToArray() ?? [],
            chartArtifacts = charts.Select(chart => new
            {
                chart.ChartType,
                outputPath = Path.GetRelativePath(directory, chart.OutputPath),
                chart.ConfigurationId,
                chart.SupportId,
                chart.DomainId,
                chart.Unit,
                chart.FirstAbsoluteObservationCoordinate,
                chart.LastAbsoluteObservationCoordinate,
                xAxisCoordinateBasis = "absolute observation coordinates; optional source dates are labels only",
                chart.DisplayedComponentCount,
                chart.OmittedComponentCount,
                displayedConfigurationCount = chart.ConfigurationCoverage.Count(item => item.Displayed),
                omittedConfigurationCount = chart.ConfigurationCoverage.Count(item => !item.Displayed),
                configurationCoverage = chart.ConfigurationCoverage.Select(item => new
                {
                    item.ConfigurationId,
                    item.Displayed,
                    item.OmissionReason,
                }).ToArray(),
                chart.AvailabilityStatus,
                chart.AvailabilityReason,
            }).ToArray(),
        };
        await WriteNewFileAsync(jsonPath, async stream =>
        {
            await JsonSerializer.SerializeAsync(stream, summary, JsonOptions, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }, cancellationToken).ConfigureAwait(false);

        string? markdownPath = null;
        if (analyses.Count > 1)
        {
            markdownPath = Path.Combine(directory, "comparison-summary.md");
            string markdown = BuildComparisonMarkdown(analyses, configurations, comparison, charts, directory);
            await WriteNewFileAsync(markdownPath, async stream =>
            {
                await using StreamWriter writer = new(stream, new UTF8Encoding(false), leaveOpen: true);
                await writer.WriteAsync(markdown.AsMemory(), cancellationToken).ConfigureAwait(false);
                await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }

        return new(jsonPath, markdownPath);
    }

    private static object BuildAnalysisSummary(
        ScientificAnalysisResult analysis,
        ScientificAnalysisConfiguration configuration,
        IEnumerable<ScientificChartArtifact> charts,
        string outputDirectory)
    {
        ScientificReconstruction reconstruction = analysis.Reconstruction;
        Fd5DynamicFidelityAnalysis? dynamic = reconstruction.DynamicFidelity;
        Fd5SelectionResult? selection = analysis.FrequencyAnalysis.Selection;
        return new
        {
            analysis.AnalysisId,
            analysis.ConfigurationId,
            analysis.AvailabilityStatus,
            analysis.AvailabilityReason,
            configuration = new
            {
                configuration.ConfigurationId,
                observationWindow = new { configuration.ObservationWindow.StartIndex, configuration.ObservationWindow.Count },
                smoothing = configuration.Smoothing.ToString(),
                removedComponent = configuration.RemovedComponent.ToString(),
                spectralWindow = configuration.SpectralWindow.ToString(),
                selection = new
                {
                    method = configuration.Selection.Method.ToString(),
                    configuration.Selection.TopK,
                    configuration.Selection.CumulativeEnergyFraction,
                },
                reconstructionMethod = configuration.ReconstructionMethod.ToString(),
                reconstructionTarget = configuration.ReconstructionTarget.ToString(),
            },
            support = new
            {
                analysis.SupportId,
                observationCount = analysis.Original.Values.Count,
                firstAbsoluteCoordinate = analysis.Original.AbsoluteObservationCoordinates.FirstOrDefault(),
                lastAbsoluteCoordinate = analysis.Original.AbsoluteObservationCoordinates.LastOrDefault(),
                firstLocalCoordinate = analysis.Original.LocalSampleCoordinates.FirstOrDefault(),
                lastLocalCoordinate = analysis.Original.LocalSampleCoordinates.LastOrDefault(),
                warmupSupportId = analysis.Warmup.SupportId,
                warmupCount = analysis.Warmup.Observations.Count,
            },
            units = new { analysis.SourceUnit, analysis.SignalUnit },
            representations = new
            {
                original = RepresentationSummary(analysis.Original),
                smoothed = RepresentationSummary(analysis.Smoothed),
                removedComponent = RepresentationSummary(analysis.RemovedComponent),
                untaperedResidual = RepresentationSummary(analysis.UntaperedResidual),
                windowWeights = RepresentationSummary(analysis.WindowWeights),
                taperedResidual = RepresentationSummary(analysis.TaperedResidual),
            },
            frequencyAnalysis = new
            {
                analysis.FrequencyAnalysis.AvailabilityStatus,
                analysis.FrequencyAnalysis.AvailabilityReason,
                analysis.FrequencyAnalysis.SourceRepresentationId,
                spectralWindow = analysis.FrequencyAnalysis.Window.ToString(),
                analysis.FrequencyAnalysis.CoefficientUnit,
                analysis.FrequencyAnalysis.FrequencyUnit,
                binCount = analysis.FrequencyAnalysis.Bins.Count,
                frequencyGroups = selection?.Components.Select(component => new
                {
                    component.ComponentGroupId,
                    component.PositiveBinIndex,
                    component.ConjugateBinIndex,
                    component.ComponentKind,
                    frequencyCyclesPerObservation = analysis.Original.Values.Count == 0
                        ? (double?)null
                        : (double)component.PositiveBinIndex / analysis.Original.Values.Count,
                    periodObservations = component.PositiveBinIndex == 0 || analysis.Original.Values.Count == 0
                        ? (double?)null
                        : (double)analysis.Original.Values.Count / component.PositiveBinIndex,
                    component.OneSidedAmplitude,
                    component.Energy,
                    component.IsEligible,
                    component.EligibilityReason,
                    component.Rank,
                    component.IsSelected,
                    component.SelectionReason,
                }).ToArray() ?? [],
                selectionStatus = selection?.Status,
                selectionReason = selection is null ? analysis.FrequencyAnalysis.AvailabilityReason : null,
                selectedGroupCount = selection?.SelectedCount,
                eligibleGroupCount = selection?.EligibleCount,
                selectionRequestedCount = selection?.RequestedCount,
                selectedEnergy = selection?.SelectedEnergy,
                eligibleEnergy = selection?.EligibleEnergy,
                totalSpectrumEnergy = selection?.TotalSpectrumEnergy,
                selectedEnergyRetention = selection?.SelectedEnergyRetention,
                selectedEnergyRetentionStatus = selection?.SelectedEnergyRetentionStatus,
                totalEnergyRetention = selection?.TotalEnergyRetention,
                totalEnergyRetentionStatus = selection?.TotalEnergyRetentionStatus,
                excludedDcEnergy = selection?.ExcludedDcEnergy,
                excludedNyquistEnergy = selection?.ExcludedNyquistEnergy,
            },
            reconstruction = new
            {
                reconstruction.AvailabilityStatus,
                reconstruction.AvailabilityReason,
                method = reconstruction.Method.ToString(),
                target = reconstruction.Target.ToString(),
                reconstruction.DomainId,
                reconstruction.RepresentationId,
                reconstruction.Unit,
                valueCount = reconstruction.Values.Count,
                reconstruction.MaximumImaginaryResidual,
                pointwiseFidelity = PointwiseSummary(reconstruction.Fidelity),
                componentContributions = reconstruction.ComponentContributions.Select(ContributionSummary).ToArray(),
                restoredContributions = reconstruction.RestoredContributions.Select(ContributionSummary).ToArray(),
                fitDiagnostics = reconstruction.FitDiagnostics,
            },
            fidelity = new
            {
                firstDifferences = DifferenceSummary(dynamic?.FirstDifferences),
                secondDifferences = DifferenceSummary(dynamic?.SecondDifferences),
                turningPoints = TurningPointSummary(dynamic?.TurningPoints),
                endpoint = EndpointSummary(dynamic?.Endpoint),
                originalDomainDiscrepancy = new
                {
                    analysis.OriginalDomainFidelity.AvailabilityStatus,
                    analysis.OriginalDomainFidelity.AvailabilityReason,
                    pointwise = PointwiseSummary(analysis.OriginalDomainFidelity.Pointwise),
                    dynamic = DynamicSummary(analysis.OriginalDomainFidelity.Dynamic),
                },
                interpretation = "Reconstruction fidelity is not forecasting accuracy. Transformed-domain metrics are not equivalent to original-signal accuracy.",
            },
            charts = charts.Select(chart => Path.GetRelativePath(outputDirectory, chart.OutputPath)).ToArray(),
        };
    }

    private static object BuildComparisonSummary(ScientificAnalysisComparison comparison) => new
    {
        comparison.FirstAnalysisId,
        comparison.SecondAnalysisId,
        comparison.AvailabilityStatus,
        comparison.AvailabilityReason,
        pointwise = PointwiseSummary(comparison.Pointwise),
        dynamic = DynamicSummary(comparison.DynamicFidelity),
    };

    private static object RepresentationSummary(ScientificSeriesRepresentation representation) => new
    {
        representation.RepresentationId,
        representation.DomainId,
        representation.SupportId,
        representation.Unit,
        valueCount = representation.Values.Count,
        firstAbsoluteCoordinate = representation.AbsoluteObservationCoordinates.FirstOrDefault(),
        lastAbsoluteCoordinate = representation.AbsoluteObservationCoordinates.LastOrDefault(),
        firstLocalCoordinate = representation.LocalSampleCoordinates.FirstOrDefault(),
        lastLocalCoordinate = representation.LocalSampleCoordinates.LastOrDefault(),
    };

    private static object? PointwiseSummary(ScientificPointwiseFidelity? fidelity) => fidelity is null ? null : new
    {
        fidelity.ComparisonDomain,
        fidelity.SupportId,
        fidelity.DenominatorCount,
        mae = MetricSummary(fidelity.Mae),
        rmse = MetricSummary(fidelity.Rmse),
        maximumAbsoluteError = MetricSummary(fidelity.MaximumAbsoluteError),
    };

    private static object? DifferenceSummary(Fd5DifferenceFidelity? fidelity) => fidelity is null ? null : new
    {
        fidelity.DifferenceOrder,
        fidelity.AvailabilityStatus,
        fidelity.AvailabilityReason,
        fidelity.FlatThreshold,
        fidelity.ValidComparisonCount,
        fidelity.DenominatorCount,
        fidelity.Unit,
        mae = MetricSummary(fidelity.Mae),
        rmse = MetricSummary(fidelity.Rmse),
        maximumAbsoluteError = MetricSummary(fidelity.MaximumAbsoluteError),
        referenceDirections = fidelity.ReferenceDirections,
        reconstructedDirections = fidelity.ReconstructedDirections,
        directionConfusion = fidelity.DirectionConfusion,
        directionAgreement = MetricSummary(fidelity.DirectionAgreement),
    };

    private static object? TurningPointSummary(Fd5TurningPointFidelity? fidelity) => fidelity is null ? null : new
    {
        fidelity.AvailabilityStatus,
        fidelity.AvailabilityReason,
        fidelity.ReferenceDetectionStatus,
        fidelity.ReconstructedDetectionStatus,
        fidelity.FlatThreshold,
        fidelity.MaximumMatchingDisplacement,
        fidelity.ReferencePeakCount,
        fidelity.ReferenceTroughCount,
        fidelity.ReconstructedPeakCount,
        fidelity.ReconstructedTroughCount,
        fidelity.MatchedCount,
        fidelity.MissedCount,
        fidelity.ExtraCount,
        meanSignedTimingDisplacement = MetricSummary(fidelity.MeanSignedTimingDisplacement),
        meanAbsoluteTimingDisplacement = MetricSummary(fidelity.MeanAbsoluteTimingDisplacement),
        precision = MetricSummary(fidelity.Precision),
        recall = MetricSummary(fidelity.Recall),
        matches = fidelity.Matches.Select(match => new
        {
            reference = match.Reference,
            reconstructed = match.Reconstructed,
            match.SignedTimingDisplacement,
            match.AbsoluteTimingDisplacement,
        }).ToArray(),
        missed = fidelity.Missed,
        extra = fidelity.Extra,
    };

    private static object? EndpointSummary(Fd5EndpointFidelity? endpoint) => endpoint is null ? null : new
    {
        endpoint.AvailabilityStatus,
        endpoint.AvailabilityReason,
        endpoint.AbsoluteObservationCoordinate,
        endpoint.ReferenceLocalSampleCoordinate,
        endpoint.ReconstructedLocalSampleCoordinate,
        endpoint.FinalReferenceValue,
        endpoint.FinalReconstructedValue,
        signedEndpointError = MetricSummary(endpoint.SignedEndpointError),
        absoluteEndpointError = MetricSummary(endpoint.AbsoluteEndpointError),
        endpoint.FinalReferenceFirstDifference,
        endpoint.FinalReconstructedFirstDifference,
        signedEndpointSlopeError = MetricSummary(endpoint.SignedEndpointSlopeError),
        absoluteEndpointSlopeError = MetricSummary(endpoint.AbsoluteEndpointSlopeError),
        endpointDirectionAgreement = MetricSummary(endpoint.EndpointDirectionAgreement),
    };

    private static object? DynamicSummary(Fd5DynamicFidelityAnalysis? dynamic) => dynamic is null ? null : new
    {
        dynamic.ComparisonId,
        dynamic.ReferenceRepresentationId,
        dynamic.ReconstructedRepresentationId,
        dynamic.ReferenceDomainId,
        dynamic.ReconstructedDomainId,
        dynamic.SupportId,
        dynamic.SignalUnit,
        firstDifferences = DifferenceSummary(dynamic.FirstDifferences),
        secondDifferences = DifferenceSummary(dynamic.SecondDifferences),
        turningPoints = TurningPointSummary(dynamic.TurningPoints),
        endpoint = EndpointSummary(dynamic.Endpoint),
    };

    private static object ContributionSummary(ScientificComponentContribution contribution) => new
    {
        contribution.ContributionId,
        contribution.PositiveBinIndex,
        contribution.FrequencyCyclesPerObservation,
        periodObservations = contribution.FrequencyCyclesPerObservation is > 0
            ? 1 / contribution.FrequencyCyclesPerObservation
            : null,
        contribution.Unit,
        valueCount = contribution.Values.Count,
    };

    private static object MetricSummary(ScientificPointwiseMetric metric) => new
    {
        metric.Value,
        metric.Numerator,
        metric.DenominatorCount,
        metric.Unit,
        metric.AvailabilityStatus,
        metric.AvailabilityReason,
    };

    private static object MetricSummary(Fd5DynamicMetricValue metric) => new
    {
        metric.Value,
        metric.Numerator,
        metric.DenominatorCount,
        metric.Unit,
        metric.AvailabilityStatus,
        metric.AvailabilityReason,
    };

    private static string BuildComparisonMarkdown(
        IReadOnlyList<ScientificAnalysisResult> analyses,
        IReadOnlyList<ScientificAnalysisConfiguration> configurations,
        ScientificComparisonResult? comparison,
        IReadOnlyList<ScientificChartArtifact> charts,
        string outputDirectory)
    {
        StringBuilder text = new();
        text.AppendLine("# Scientific analysis comparison");
        text.AppendLine();
        text.AppendLine("This report presents only caller-supplied configurations. It does not rank methods, tune parameters, or establish forecasting performance.");
        text.AppendLine();
        for (int index = 0; index < analyses.Count; index++)
        {
            ScientificAnalysisResult analysis = analyses[index];
            ScientificAnalysisConfiguration configuration = configurations[index];
            ScientificReconstruction reconstruction = analysis.Reconstruction;
            Fd5SelectionResult? selection = analysis.FrequencyAnalysis.Selection;
            Fd5DynamicFidelityAnalysis? dynamic = reconstruction.DynamicFidelity;
            text.AppendLine($"## {Escape(configuration.ConfigurationId)}");
            text.AppendLine();
            text.AppendLine($"- Configuration: smoothing `{configuration.Smoothing}`, removed `{configuration.RemovedComponent}`, spectral window `{configuration.SpectralWindow}`, selection `{configuration.Selection.Method}` (K={configuration.Selection.TopK?.ToString(CultureInfo.InvariantCulture) ?? "n/a"}, energy={Format(configuration.Selection.CumulativeEnergyFraction)}), reconstruction `{configuration.ReconstructionMethod}/{configuration.ReconstructionTarget}`.");
            text.AppendLine($"- Support: `{Escape(analysis.SupportId)}`, n={analysis.Original.Values.Count}, absolute coordinates {analysis.Original.AbsoluteObservationCoordinates.FirstOrDefault()}–{analysis.Original.AbsoluteObservationCoordinates.LastOrDefault()}, source unit `{Escape(analysis.SourceUnit)}`, signal unit `{Escape(analysis.SignalUnit)}`.");
            text.AppendLine($"- Reconstruction: `{reconstruction.AvailabilityStatus}`; domain `{Escape(reconstruction.DomainId)}`, method `{reconstruction.Method}`, target `{reconstruction.Target}`, unit `{Escape(reconstruction.Unit)}`. {Escape(reconstruction.AvailabilityReason ?? string.Empty)}");
            text.AppendLine($"- Selection: `{selection?.Status ?? analysis.FrequencyAnalysis.AvailabilityStatus}`; selected groups {selection?.SelectedCount.ToString(CultureInfo.InvariantCulture) ?? "unavailable"}/{selection?.EligibleCount.ToString(CultureInfo.InvariantCulture) ?? "unavailable"}; eligible-energy retention {Format(selection?.SelectedEnergyRetention)} ({selection?.SelectedEnergyRetentionStatus ?? "unavailable"}); total-energy retention {Format(selection?.TotalEnergyRetention)} ({selection?.TotalEnergyRetentionStatus ?? "unavailable"}). {Escape(analysis.FrequencyAnalysis.AvailabilityReason ?? string.Empty)}");
            text.AppendLine($"- Pointwise target fidelity: MAE {FormatMetric(reconstruction.Fidelity?.Mae)}, RMSE {FormatMetric(reconstruction.Fidelity?.Rmse)}, max absolute error {FormatMetric(reconstruction.Fidelity?.MaximumAbsoluteError)}. These are measured against the declared reconstruction target, not necessarily P.");
            text.AppendLine($"- First differences: MAE {FormatMetric(dynamic?.FirstDifferences.Mae)}, RMSE {FormatMetric(dynamic?.FirstDifferences.Rmse)}, maximum absolute error {FormatMetric(dynamic?.FirstDifferences.MaximumAbsoluteError)}, direction agreement {FormatMetric(dynamic?.FirstDifferences.DirectionAgreement)}.");
            text.AppendLine($"- Second differences: MAE {FormatMetric(dynamic?.SecondDifferences.Mae)}, RMSE {FormatMetric(dynamic?.SecondDifferences.Rmse)}, maximum absolute error {FormatMetric(dynamic?.SecondDifferences.MaximumAbsoluteError)}, curvature/direction agreement {FormatMetric(dynamic?.SecondDifferences.DirectionAgreement)}.");
            text.AppendLine($"- Turning points: reference peaks/troughs {dynamic?.TurningPoints.ReferencePeakCount.ToString(CultureInfo.InvariantCulture) ?? "unavailable"}/{dynamic?.TurningPoints.ReferenceTroughCount.ToString(CultureInfo.InvariantCulture) ?? "unavailable"}; reconstructed {dynamic?.TurningPoints.ReconstructedPeakCount.ToString(CultureInfo.InvariantCulture) ?? "unavailable"}/{dynamic?.TurningPoints.ReconstructedTroughCount.ToString(CultureInfo.InvariantCulture) ?? "unavailable"}; matched/missed/extra {dynamic?.TurningPoints.MatchedCount.ToString(CultureInfo.InvariantCulture) ?? "unavailable"}/{dynamic?.TurningPoints.MissedCount.ToString(CultureInfo.InvariantCulture) ?? "unavailable"}/{dynamic?.TurningPoints.ExtraCount.ToString(CultureInfo.InvariantCulture) ?? "unavailable"}; mean signed/absolute displacement {FormatMetric(dynamic?.TurningPoints.MeanSignedTimingDisplacement)}/{FormatMetric(dynamic?.TurningPoints.MeanAbsoluteTimingDisplacement)}.");
            text.AppendLine($"- Endpoint: signed/absolute value error {FormatMetric(dynamic?.Endpoint.SignedEndpointError)}/{FormatMetric(dynamic?.Endpoint.AbsoluteEndpointError)}; signed/absolute slope error {FormatMetric(dynamic?.Endpoint.SignedEndpointSlopeError)}/{FormatMetric(dynamic?.Endpoint.AbsoluteEndpointSlopeError)}; direction agreement {FormatMetric(dynamic?.Endpoint.EndpointDirectionAgreement)}.");
            text.AppendLine($"- Original-domain discrepancy: `{analysis.OriginalDomainFidelity.AvailabilityStatus}`; MAE {FormatMetric(analysis.OriginalDomainFidelity.Pointwise?.Mae)}, first-difference MAE {FormatMetric(analysis.OriginalDomainFidelity.Dynamic?.FirstDifferences.Mae)}, endpoint value error {FormatMetric(analysis.OriginalDomainFidelity.Dynamic?.Endpoint.SignedEndpointError)}. {Escape(analysis.OriginalDomainFidelity.AvailabilityReason ?? "This discrepancy is distinct from transformed-domain reconstruction fidelity.")}");
            if (analysis.AvailabilityStatus != "available")
            {
                text.AppendLine($"- Analysis availability: `{analysis.AvailabilityStatus}` — {Escape(analysis.AvailabilityReason ?? "No reason provided.")}");
            }

            foreach (ScientificChartArtifact chart in charts.Where(chart => chart.ConfigurationId == analysis.ConfigurationId))
            {
                text.AppendLine($"- Chart `{Escape(chart.ChartType)}`: `{Escape(Path.GetRelativePath(outputDirectory, chart.OutputPath))}` — `{Escape(chart.AvailabilityStatus)}`{(chart.AvailabilityReason is null ? string.Empty : $": {Escape(chart.AvailabilityReason)}")}; omitted components={chart.OmittedComponentCount}.");
            }

            text.AppendLine();
        }

        ScientificChartArtifact[] coverageCharts = charts.Where(chart => chart.ConfigurationCoverage.Count > 0).ToArray();
        if (coverageCharts.Length > 0)
        {
            text.AppendLine("## Configuration comparison chart coverage");
            text.AppendLine();
            foreach (ScientificChartArtifact chart in coverageCharts)
            {
                text.AppendLine($"Displayed configurations: {chart.ConfigurationCoverage.Count(item => item.Displayed)}; omitted configurations: {chart.ConfigurationCoverage.Count(item => !item.Displayed)}.");
                text.AppendLine();
                text.AppendLine("| Configuration | Chart status | Omission reason |");
                text.AppendLine("|---|---|---|");
                foreach (ScientificConfigurationChartCoverage item in chart.ConfigurationCoverage)
                {
                    text.AppendLine($"| {Escape(item.ConfigurationId)} | {(item.Displayed ? "displayed" : "omitted")} | {Escape(item.OmissionReason ?? string.Empty)} |");
                }

                text.AppendLine();
            }
        }

        text.AppendLine("## Pairwise compatible-domain comparisons");
        text.AppendLine();
        if (comparison is null || comparison.Comparisons.Count == 0)
        {
            text.AppendLine("No pairwise comparisons were produced.");
        }
        else
        {
            text.AppendLine("| First | Second | Status | Domain MAE | First-difference MAE | Second-difference MAE | Reason |");
            text.AppendLine("|---|---|---|---:|---:|---:|---|");
            foreach (ScientificAnalysisComparison pair in comparison.Comparisons)
            {
                text.AppendLine($"| {Escape(pair.FirstAnalysisId)} | {Escape(pair.SecondAnalysisId)} | {Escape(pair.AvailabilityStatus)} | {Escape(FormatMetric(pair.Pointwise?.Mae))} | {Escape(FormatMetric(pair.DynamicFidelity?.FirstDifferences.Mae))} | {Escape(FormatMetric(pair.DynamicFidelity?.SecondDifferences.Mae))} | {Escape(pair.AvailabilityReason ?? string.Empty)} |");
            }
        }

        text.AppendLine();
        text.AppendLine("Configurations with different smoothing methods have distinct transformed targets; compare their transformed-domain metrics only within their declared targets. Original-domain discrepancy is reported separately when units and support permit it. No configuration is identified as a winner.");
        return text.ToString();
    }

    private static string FormatMetric(ScientificPointwiseMetric? metric) => metric is null
        ? "unavailable (no metric)"
        : metric.Value is { } value && metric.AvailabilityStatus == "available"
            ? $"{value.ToString("G6", CultureInfo.InvariantCulture)} {metric.Unit} (n={metric.DenominatorCount})"
            : $"{metric.AvailabilityStatus} (n={metric.DenominatorCount}; {metric.AvailabilityReason ?? "no value"})";

    private static string FormatMetric(Fd5DynamicMetricValue? metric) => metric is null
        ? "unavailable (no metric)"
        : metric.Value is { } value && metric.AvailabilityStatus == "available"
            ? $"{value.ToString("G6", CultureInfo.InvariantCulture)} {metric.Unit} (n={metric.DenominatorCount})"
            : $"{metric.AvailabilityStatus} (n={metric.DenominatorCount}; {metric.AvailabilityReason ?? "no value"})";

    private static string Format(double? value) => value?.ToString("G6", CultureInfo.InvariantCulture) ?? "unavailable";

    private static string Escape(string value) => value.Replace("|", "\\|", StringComparison.Ordinal).Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);

    private static async Task WriteNewFileAsync(
        string path,
        Func<FileStream, Task> writeContent,
        CancellationToken cancellationToken)
    {
        string directory = Path.GetDirectoryName(path)!;
        string temporaryPath = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (FileStream stream = new(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await writeContent(stream).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, path);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }
}
