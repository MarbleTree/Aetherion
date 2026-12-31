using System.Globalization;
using Aetherion.Analysis.Scientific;
using ScottPlot;

namespace Aetherion.Visualization;

public sealed class ScientificAnalysisPngRenderer
{
    private static readonly Color ReferenceColor = new("#757575");
    private static readonly Color SmoothedColor = new("#1976D2");
    private static readonly Color ReconstructionColor = new("#2E7D32");
    private static readonly Color RemovedColor = new("#EF6C00");
    private static readonly Color ErrorColor = new("#C62828");
    private static readonly Color[] ComponentColors =
    [
        new("#1565C0"), new("#6A1B9A"), new("#00838F"), new("#AD1457"),
        new("#558B2F"), new("#4527A0"), new("#EF6C00"), new("#0277BD"),
    ];

    public ScientificVisualizationResult RenderAnalysis(
        ScientificAnalysisResult analysis,
        ScientificAnalysisConfiguration configuration,
        string outputDirectory,
        ScientificVisualizationOptions? options = null,
        IEnumerable<ScientificChartKind>? chartKinds = null)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        if (!string.Equals(analysis.ConfigurationId, configuration.ConfigurationId, StringComparison.Ordinal))
        {
            throw new ArgumentException("The configuration ID must match the analysis result.", nameof(configuration));
        }

        options ??= new ScientificVisualizationOptions();
        HashSet<ScientificChartKind> kinds = chartKinds?.ToHashSet()
            ?? Enum.GetValues<ScientificChartKind>().Where(kind => kind != ScientificChartKind.ConfigurationComparison).ToHashSet();
        if (kinds.Any(kind => !Enum.IsDefined(kind)))
        {
            throw new ArgumentOutOfRangeException(nameof(chartKinds), "Chart selection contains an unsupported chart kind.");
        }

        if (kinds.Contains(ScientificChartKind.ConfigurationComparison))
        {
            throw new ArgumentException("Configuration comparison charts require RenderComparison.", nameof(chartKinds));
        }

        string directory = Path.GetFullPath(outputDirectory);
        Directory.CreateDirectory(directory);
        List<ScientificChartArtifact> artifacts = [];
        if (kinds.Contains(ScientificChartKind.SignalComparison))
        {
            RenderSignalRepresentations(analysis, configuration, directory, options, artifacts);
        }

        if (kinds.Contains(ScientificChartKind.FrequencySpectrum))
        {
            RenderFrequencySpectrum(analysis, configuration, directory, options, artifacts);
        }

        if (kinds.Contains(ScientificChartKind.WaveDecomposition))
        {
            RenderWaveDecomposition(analysis, configuration, directory, options, artifacts);
        }

        if (kinds.Contains(ScientificChartKind.DynamicFidelity))
        {
            RenderDynamicFidelity(analysis, configuration, directory, options, artifacts);
        }

        if (kinds.Contains(ScientificChartKind.EndpointDetail))
        {
            RenderEndpointDetail(analysis, configuration, directory, options, artifacts);
        }

        return new(artifacts.AsReadOnly());
    }

    public ScientificChartArtifact RenderComparison(
        ScientificComparisonResult comparison,
        IReadOnlyList<ScientificAnalysisConfiguration> configurations,
        string outputPath,
        ScientificVisualizationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        ArgumentNullException.ThrowIfNull(configurations);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        if (configurations.Any(configuration => configuration is null)
            || comparison.Analyses.Count != configurations.Count
            || comparison.Analyses.Where((analysis, index) =>
                !string.Equals(analysis.ConfigurationId, configurations[index].ConfigurationId, StringComparison.Ordinal)).Any())
        {
            throw new ArgumentException("Comparison results and configurations must have matching IDs and order.", nameof(configurations));
        }

        options ??= new ScientificVisualizationOptions();
        string fullPath = PrepareOutputPath(outputPath);
        Plot plot = CreatePlot(options, "Configuration comparison", "No method ranking or parameter optimization is performed.");
        ScientificAnalysisResult[] available = comparison.Analyses
            .Where(item => item.Reconstruction.AvailabilityStatus == "available")
            .ToArray();
        IGrouping<(string SupportId, string DomainId, string Unit), ScientificAnalysisResult>[] compatibleGroups = available
            .GroupBy(item => (item.SupportId, item.Reconstruction.DomainId, item.Reconstruction.Unit))
            .Where(group => group.Count() >= 2
                && group.All(item => SameCoordinates(item.Original.AbsoluteObservationCoordinates,
                    group.First().Original.AbsoluteObservationCoordinates)))
            .ToArray();
        IGrouping<(string SupportId, string DomainId, string Unit), ScientificAnalysisResult>? compatibleGroup = compatibleGroups.FirstOrDefault();
        ScientificAnalysisResult[] compatible = compatibleGroup?.ToArray() ?? [];
        IReadOnlyList<ScientificConfigurationChartCoverage> coverage = BuildComparisonCoverage(
            comparison.Analyses, compatible, compatibleGroups);
        string displayedIds = string.Join(", ", coverage.Where(item => item.Displayed).Select(item => item.ConfigurationId));
        string omittedIds = string.Join(", ", coverage.Where(item => !item.Displayed).Select(item => item.ConfigurationId));
        int omittedConfigurations = coverage.Count - compatible.Length;
        string status = "unavailable_incompatible_domain";
        string? reason = "No two available reconstructions share a support, domain, unit, and absolute observation coordinates.";
        if (compatible.Length >= 2)
        {
            ScientificAnalysisResult first = compatible[0];
            status = "available";
            reason = null;
            long[] coordinates = first.Original.AbsoluteObservationCoordinates.ToArray();
            for (int resultIndex = 0; resultIndex < compatible.Length; resultIndex++)
            {
                ScientificAnalysisResult result = compatible[resultIndex];
                ScientificAnalysisConfiguration configuration = configurations.Single(item => item.ConfigurationId == result.ConfigurationId);
                string settings = $"{configuration.Smoothing}/{configuration.RemovedComponent}";
                Color reconstructionColor = ComponentColors[resultIndex % ComponentColors.Length];
                AddSeries(plot, coordinates, result.Reconstruction.Values,
                    $"{result.ConfigurationId} reconstruction ({settings})", reconstructionColor,
                    resultIndex switch
                    {
                        0 => LinePattern.Solid,
                        1 => LinePattern.Dashed,
                        _ => LinePattern.DenselyDashed,
                    },
                    options, includeLegend: true);
                ScientificSeriesRepresentation target = GetTargetRepresentation(result);
                AddSeries(plot, coordinates, target.Values,
                    $"{result.ConfigurationId} target ({settings})", ReferenceColor,
                    resultIndex switch
                    {
                        0 => LinePattern.Solid,
                        1 => LinePattern.Dotted,
                        _ => LinePattern.DenselyDashed,
                    },
                    options, includeLegend: true);
            }

            SetAbsoluteObservationAxis(plot, coordinates, options);
            plot.YLabel($"Value ({first.Reconstruction.Unit}) — domain {first.Reconstruction.DomainId}");
            plot.Title($"Compatible reconstruction overlay | support {first.SupportId}\nDisplayed ({compatible.Length}): {displayedIds} | Omitted ({omittedConfigurations}): {(omittedIds.Length == 0 ? "none" : omittedIds)}. See comparison report for omission reasons.\nTargets are configuration-specific; transformed-domain errors are not original-signal accuracy.");
        }

        if (status != "available")
        {
            plot.Title($"Configuration comparison unavailable: {reason}\nDisplayed (0): none | Omitted ({omittedConfigurations}): {(omittedIds.Length == 0 ? "none" : omittedIds)}. See comparison report for omission reasons.");
            plot.XLabel("Absolute observation coordinate");
            plot.YLabel("Value (no compatible reconstruction domain)");
            ScientificAnalysisResult? first = comparison.Analyses.FirstOrDefault();
            if (first is not null)
            {
                SetAbsoluteObservationAxis(plot, first.Original.AbsoluteObservationCoordinates, options);
            }
        }

        plot.Axes.AutoScale();
        plot.ShowLegend(Edge.Bottom);
        SavePng(plot, fullPath, options);
        ScientificAnalysisResult? reference = compatible.FirstOrDefault() ?? comparison.Analyses.FirstOrDefault();
        return CreateArtifact("configuration-comparison", fullPath, null, reference,
            status == "available" ? reference?.Reconstruction.DomainId : null,
            status == "available" ? reference?.Reconstruction.Unit : null, 0, 0, status, reason) with
        {
            ConfigurationCoverage = coverage,
        };
    }

    private static void RenderSignalRepresentations(
        ScientificAnalysisResult analysis,
        ScientificAnalysisConfiguration configuration,
        string directory,
        ScientificVisualizationOptions options,
        List<ScientificChartArtifact> artifacts)
    {
        bool sourceAndSignalUnitsMatch = string.Equals(analysis.SourceUnit, analysis.SignalUnit, StringComparison.Ordinal);
        if (sourceAndSignalUnitsMatch)
        {
            Plot plot = CreatePlot(options, "Original and smoothed signal", BuildProcessingSubtitle(configuration, analysis));
            AddSeries(plot, analysis.Original, "Original P (reference)", ReferenceColor, LinePattern.Solid, options);
            AddSeries(plot, analysis.Smoothed, "Smoothed S (causal transform; not inverted)", SmoothedColor, LinePattern.Solid, options);
            SetAbsoluteObservationAxis(plot, analysis.Original.AbsoluteObservationCoordinates, options);
            plot.YLabel($"Signal value ({analysis.SignalUnit})");
            artifacts.Add(SaveAnalysisPlot(plot, Path.Combine(directory, "signal-comparison.png"), "signal-comparison", analysis,
                "P/S", analysis.SignalUnit, 2, 0, "available", null, options));
        }
        else
        {
            artifacts.Add(RenderRepresentation(analysis.Original, "Original source signal P (reference)", ReferenceColor,
                "original-source.png", "original-source", analysis, configuration, directory, options));
            artifacts.Add(RenderRepresentation(analysis.Smoothed, "Smoothed signal S (causal transform; not inverted)", SmoothedColor,
                "smoothed-signal.png", "smoothed-signal", analysis, configuration, directory, options));
        }

        if (configuration.RemovedComponent != ScientificRemovedComponent.None)
        {
            artifacts.Add(RenderRepresentation(analysis.RemovedComponent, "Removed level/trend D (separate contribution)", RemovedColor,
                "removed-component.png", "removed-component", analysis, configuration, directory, options));
        }

        artifacts.Add(RenderResidualDomain(analysis, configuration, analysis.UntaperedResidual, "Untapered residual R",
            "untapered-residual.png", options, directory));
        artifacts.Add(RenderResidualDomain(analysis, configuration, analysis.TaperedResidual, "Tapered residual W",
            "tapered-residual.png", options, directory));
        if (analysis.Reconstruction.Target == ScientificReconstructionTarget.TransformedSignal)
        {
            Plot transformed = CreatePlot(options, "Transformed signal and reconstruction",
                BuildProcessingSubtitle(configuration, analysis));
            AddSeries(transformed, analysis.Smoothed, "Transformed signal S (reference)", ReferenceColor, LinePattern.Solid, options);
            AddReconstruction(transformed, analysis, analysis.Smoothed, options);
            if (analysis.Reconstruction.AvailabilityStatus != "available")
            {
                transformed.Title($"Transformed signal and reconstruction | {BuildProcessingSubtitle(configuration, analysis)}\n" +
                    $"Reconstruction {analysis.Reconstruction.AvailabilityStatus}: {analysis.Reconstruction.AvailabilityReason ?? "unavailable"}");
            }

            SetAbsoluteObservationAxis(transformed, analysis.Smoothed.AbsoluteObservationCoordinates, options);
            transformed.YLabel($"Transformed signal ({analysis.SignalUnit})");
            artifacts.Add(SaveAnalysisPlot(transformed, Path.Combine(directory, "transformed-signal-reconstruction.png"),
                "transformed-signal-reconstruction", analysis, "S", analysis.SignalUnit, 2, 0,
                analysis.Reconstruction.AvailabilityStatus, analysis.Reconstruction.AvailabilityReason, options));
        }
    }

    private static ScientificChartArtifact RenderResidualDomain(
        ScientificAnalysisResult analysis,
        ScientificAnalysisConfiguration configuration,
        ScientificSeriesRepresentation residual,
        string label,
        string filename,
        ScientificVisualizationOptions options,
        string directory)
    {
        Plot plot = CreatePlot(options, label,
            $"{BuildProcessingSubtitle(configuration, analysis)} | {label} is a separate mathematical domain");
        AddSeries(plot, residual, $"{label} (reference)", ReferenceColor, LinePattern.Solid, options);
        bool target = TargetDomain(configuration.ReconstructionTarget) == residual.DomainId;
        if (target)
        {
            AddReconstruction(plot, analysis, residual, options);
            if (analysis.Reconstruction.AvailabilityStatus != "available")
            {
                plot.Title($"{label} | {BuildProcessingSubtitle(configuration, analysis)}\n" +
                    $"Reconstruction {analysis.Reconstruction.AvailabilityStatus}: {analysis.Reconstruction.AvailabilityReason ?? "unavailable"}");
            }
        }

        SetAbsoluteObservationAxis(plot, residual.AbsoluteObservationCoordinates, options);
        plot.YLabel($"Residual ({residual.Unit}; domain {residual.DomainId})");
        string status = target ? analysis.Reconstruction.AvailabilityStatus : "available_reference_only";
        string? reason = target ? analysis.Reconstruction.AvailabilityReason : "The configured reconstruction targets a different representation domain.";
        return SaveAnalysisPlot(plot, Path.Combine(directory, filename), residual.DomainId, analysis,
            residual.DomainId, residual.Unit, target && analysis.Reconstruction.AvailabilityStatus == "available" ? 2 : 1,
            0, status, reason, options);
    }

    private static ScientificChartArtifact RenderRepresentation(
        ScientificSeriesRepresentation representation,
        string label,
        Color color,
        string filename,
        string type,
        ScientificAnalysisResult analysis,
        ScientificAnalysisConfiguration configuration,
        string directory,
        ScientificVisualizationOptions options)
    {
        Plot plot = CreatePlot(options, label, BuildProcessingSubtitle(configuration, analysis));
        AddSeries(plot, representation, label, color, LinePattern.Solid, options);
        SetAbsoluteObservationAxis(plot, representation.AbsoluteObservationCoordinates, options);
        plot.YLabel($"Value ({representation.Unit}; domain {representation.DomainId})");
        return SaveAnalysisPlot(plot, Path.Combine(directory, filename), type, analysis,
            representation.DomainId, representation.Unit, 1, 0, "available", null, options);
    }

    private static void RenderFrequencySpectrum(
        ScientificAnalysisResult analysis,
        ScientificAnalysisConfiguration configuration,
        string directory,
        ScientificVisualizationOptions options,
        List<ScientificChartArtifact> artifacts)
    {
        ScientificFrequencyAnalysis frequency = analysis.FrequencyAnalysis;
        Plot plot = CreatePlot(options, "One-sided frequency spectrum", BuildProcessingSubtitle(configuration, analysis));
        Fd5SelectionResult? selection = frequency.Selection;
        int displayed = 0;
        int omitted = 0;
        string status = frequency.AvailabilityStatus;
        string? reason = frequency.AvailabilityReason;
        if (frequency.AvailabilityStatus == "available" && selection is not null)
        {
            Fd5SelectionComponent[] groups = selection.Components
                .Where(component => component.PositiveBinIndex >= 0)
                .OrderBy(component => component.PositiveBinIndex)
                .ToArray();
            Fd5SelectionComponent[] selected = groups.Where(component => component.IsSelected).ToArray();
            Fd5SelectionComponent[] unselected = groups.Where(component => !component.IsSelected).ToArray();
            int observationCount = analysis.Original.Values.Count;
            AddSpectrumPoints(plot, unselected, observationCount, "Unselected frequency groups", ReferenceColor);
            AddSpectrumPoints(plot, selected, observationCount, "Selected frequency groups", ReconstructionColor);
            displayed = groups.Length;
            string dominant = selected.OrderByDescending(component => component.OneSidedAmplitude)
                .ThenBy(component => component.PositiveBinIndex).Take(5)
                .Select(component => FormatFrequencyComponent(component, observationCount))
                .DefaultIfEmpty("none")
                .Aggregate((first, next) => $"{first}; {next}");
            plot.Title($"One-sided frequency spectrum | source {frequency.SourceRepresentationId} | {frequency.Window}\n" +
                $"Selection: {selection.Status}; selected groups {selection.SelectedCount}/{selection.EligibleCount}; " +
                $"eligible-energy retention {FormatNullable(selection.SelectedEnergyRetention)} ({selection.SelectedEnergyRetentionStatus}); " +
                $"total-energy retention {FormatNullable(selection.TotalEnergyRetention)} ({selection.TotalEnergyRetentionStatus})\n" +
                $"Dominant selected: {dominant}");
            status = selection.Status;
            reason = selection.Status == "available" ? null : $"Selection status: {selection.Status}.";
        }
        else
        {
            plot.Title($"Frequency spectrum {status}: {reason ?? "No spectrum is available."}\nNo amplitudes or components are fabricated.");
        }

        plot.XLabel("Frequency (cycles per observation)");
        plot.YLabel($"One-sided amplitude ({frequency.CoefficientUnit})");
        plot.Axes.AutoScale();
        plot.ShowLegend(Edge.Bottom);
        artifacts.Add(SaveAnalysisPlot(plot, Path.Combine(directory, "frequency-spectrum.png"), "frequency-spectrum",
            analysis, frequency.SourceRepresentationId, frequency.CoefficientUnit, displayed, omitted, status, reason, options));
    }

    private static void RenderWaveDecomposition(
        ScientificAnalysisResult analysis,
        ScientificAnalysisConfiguration configuration,
        string directory,
        ScientificVisualizationOptions options,
        List<ScientificChartArtifact> artifacts)
    {
        ScientificReconstruction reconstruction = analysis.Reconstruction;
        ScientificSeriesRepresentation target = GetTargetRepresentation(analysis);
        string explanation = (reconstruction.Method == ScientificReconstructionMethod.Rm3
            ? "Fitted harmonic contributions; these are mathematical components, not established physical forces."
            : "Inverse-DFT component contributions; these are mathematical components, not established physical forces.")
            + $" {BuildProcessingSubtitle(configuration, analysis)}";
        ScientificComponentContribution[] dcContributions = reconstruction.ComponentContributions
            .Where(contribution => contribution.FrequencyCyclesPerObservation == 0)
            .ToArray();
        ScientificComponentContribution[] periodic = reconstruction.ComponentContributions
            .Where(contribution => contribution.FrequencyCyclesPerObservation is > 0)
            .OrderBy(contribution => contribution.PositiveBinIndex)
            .ToArray();
        ScientificComponentContribution[] visible = periodic.Take(options.MaximumVisibleComponents).ToArray();
        int omitted = Math.Max(0, periodic.Length - visible.Length);
        int visibleCount = 0;
        foreach (ScientificComponentContribution contribution in dcContributions)
        {
            Plot dcPlot = CreatePlot(options, $"Zero-frequency DC contribution | {contribution.ContributionId}",
                "Frequency: 0 cycles per observation; period: undefined. This spectral contribution is distinct from an RM3 fitted intercept.");
            AddSeries(dcPlot, target.AbsoluteObservationCoordinates, contribution.Values,
                contribution.ContributionId, ComponentColors[0], LinePattern.Solid, options);
            SetAbsoluteObservationAxis(dcPlot, target.AbsoluteObservationCoordinates, options);
            dcPlot.YLabel($"DC contribution ({contribution.Unit})");
            artifacts.Add(SaveAnalysisPlot(dcPlot,
                Path.Combine(directory, $"wave-dc-{SafeFileSegment(contribution.ContributionId)}.png"),
                "dc-contribution", analysis, reconstruction.DomainId, contribution.Unit, 1, 0,
                reconstruction.AvailabilityStatus, reconstruction.AvailabilityReason, options));
        }

        foreach (ScientificComponentContribution contribution in visible)
        {
            Plot componentPlot = CreatePlot(options, $"{explanation} | {contribution.ContributionId}",
                FormatContributionFrequency(contribution));
            AddSeries(componentPlot, target.AbsoluteObservationCoordinates, contribution.Values,
                contribution.ContributionId, ComponentColors[visibleCount % ComponentColors.Length], LinePattern.Solid, options);
            SetAbsoluteObservationAxis(componentPlot, target.AbsoluteObservationCoordinates, options);
            componentPlot.YLabel($"Contribution ({contribution.Unit})");
            artifacts.Add(SaveAnalysisPlot(componentPlot,
                Path.Combine(directory, $"wave-component-{SafeFileSegment(contribution.ContributionId)}.png"),
                "wave-component", analysis, reconstruction.DomainId, contribution.Unit, 1, omitted,
                reconstruction.AvailabilityStatus, reconstruction.AvailabilityReason, options));
            visibleCount++;
        }

        foreach (ScientificComponentContribution contribution in reconstruction.ComponentContributions
            .Where(item => !item.FrequencyCyclesPerObservation.HasValue))
        {
            Color color = contribution.ContributionId.Contains("intercept", StringComparison.OrdinalIgnoreCase)
                || contribution.ContributionId.Contains("fit_intercept", StringComparison.OrdinalIgnoreCase)
                ? ComponentColors[1]
                : RemovedColor;
            bool isFittedIntercept = contribution.ContributionId.Contains("intercept", StringComparison.OrdinalIgnoreCase);
            Plot contributionPlot = CreatePlot(options,
                isFittedIntercept ? "RM3 fitted intercept (not a selected DC spectrum component)" : $"Separate reconstruction contribution | {contribution.ContributionId}",
                explanation);
            AddSeries(contributionPlot, target.AbsoluteObservationCoordinates, contribution.Values,
                contribution.ContributionId, color, LinePattern.Solid, options);
            SetAbsoluteObservationAxis(contributionPlot, target.AbsoluteObservationCoordinates, options);
            contributionPlot.YLabel($"Contribution ({contribution.Unit})");
            string name = contribution.ContributionId.Contains("intercept", StringComparison.OrdinalIgnoreCase)
                ? "fitted-intercept"
                : $"wave-component-{SafeFileSegment(contribution.ContributionId)}";
            artifacts.Add(SaveAnalysisPlot(contributionPlot, Path.Combine(directory, $"{name}.png"),
                contribution.ContributionId.Contains("intercept", StringComparison.OrdinalIgnoreCase) ? "fitted-intercept" : "restored-contribution",
                analysis, reconstruction.DomainId, contribution.Unit, 1, omitted,
                reconstruction.AvailabilityStatus, reconstruction.AvailabilityReason, options));
        }

        foreach (ScientificComponentContribution contribution in reconstruction.RestoredContributions)
        {
            if (contribution.ContributionId == "D:none")
            {
                continue;
            }

            Plot restoredPlot = CreatePlot(options, $"Restored level/trend contribution | {contribution.ContributionId}",
                "Restoration is included only for the configured transformed-signal target.");
            AddSeries(restoredPlot, target.AbsoluteObservationCoordinates, contribution.Values,
                contribution.ContributionId, RemovedColor, LinePattern.Dashed, options);
            SetAbsoluteObservationAxis(restoredPlot, target.AbsoluteObservationCoordinates, options);
            restoredPlot.YLabel($"Restored contribution ({contribution.Unit})");
            artifacts.Add(SaveAnalysisPlot(restoredPlot,
                Path.Combine(directory, $"restored-{SafeFileSegment(contribution.ContributionId)}.png"),
                "restored-contribution", analysis, reconstruction.DomainId, contribution.Unit, 1, omitted,
                reconstruction.AvailabilityStatus, reconstruction.AvailabilityReason, options));
        }

        Plot combined = CreatePlot(options, "Combined reconstruction", explanation +
            (omitted > 0 ? $" {omitted} frequency components omitted from individual panels; combined curve uses the full reconstruction." : string.Empty));
        AddSeries(combined, target, $"Target {target.RepresentationId} ({target.DomainId})", ReferenceColor, LinePattern.Solid, options);
        if (reconstruction.AvailabilityStatus == "available")
        {
            AddSeries(combined, target.AbsoluteObservationCoordinates, reconstruction.Values,
                $"Full reconstruction Q ({reconstruction.Method}; {reconstruction.DomainId})", ReconstructionColor, LinePattern.Solid, options);
        }
        else
        {
            combined.Title($"Combined reconstruction {reconstruction.AvailabilityStatus}: {reconstruction.AvailabilityReason ?? "unavailable"}\nNo reconstruction values or contributions are fabricated.");
        }

        SetAbsoluteObservationAxis(combined, target.AbsoluteObservationCoordinates, options);
        combined.YLabel($"Value ({reconstruction.Unit}; domain {reconstruction.DomainId})");
        plotAutoscaleAndLegend(combined);
        artifacts.Add(SaveAnalysisPlot(combined, Path.Combine(directory, "wave-combined-reconstruction.png"),
            "wave-combined-reconstruction", analysis, reconstruction.DomainId, reconstruction.Unit,
            reconstruction.AvailabilityStatus == "available" ? 2 : 1, omitted,
            reconstruction.AvailabilityStatus, reconstruction.AvailabilityReason, options));

        if (periodic.Length == 0 && dcContributions.Length == 0
            && reconstruction.ComponentContributions.Count == 0
            && reconstruction.AvailabilityStatus == "available")
        {
            Plot empty = CreatePlot(options, "No individual frequency components selected",
                $"Valid {reconstruction.Method} reconstruction is shown in wave-combined-reconstruction.png; no periodic waves were fabricated.");
            AddSeries(empty, target.AbsoluteObservationCoordinates, reconstruction.Values,
                "Combined reconstruction", ReconstructionColor, LinePattern.Solid, options);
            SetAbsoluteObservationAxis(empty, target.AbsoluteObservationCoordinates, options);
            empty.YLabel($"Value ({reconstruction.Unit})");
            artifacts.Add(SaveAnalysisPlot(empty, Path.Combine(directory, "wave-empty-selection.png"),
                "wave-empty-selection", analysis, reconstruction.DomainId, reconstruction.Unit, 1, 0,
                "available_empty_component_set", "No individual periodic components are available for this valid result.", options));
        }
    }

    private static void RenderDynamicFidelity(
        ScientificAnalysisResult analysis,
        ScientificAnalysisConfiguration configuration,
        string directory,
        ScientificVisualizationOptions options,
        List<ScientificChartArtifact> artifacts)
    {
        ScientificReconstruction reconstruction = analysis.Reconstruction;
        Fd5DynamicFidelityAnalysis? dynamic = reconstruction.DynamicFidelity;
        ScientificSeriesRepresentation target = GetTargetRepresentation(analysis);
        if (dynamic is null || reconstruction.AvailabilityStatus != "available")
        {
            foreach ((string filename, string name, string? status, string? reason) in new[]
            {
                ("first-differences.png", "first-differences", dynamic?.FirstDifferences.AvailabilityStatus ?? "unavailable_reconstruction", reconstruction.AvailabilityReason),
                ("second-differences.png", "second-differences", dynamic?.SecondDifferences.AvailabilityStatus ?? "unavailable_reconstruction", reconstruction.AvailabilityReason),
                ("turning-points.png", "turning-points", dynamic?.TurningPoints.AvailabilityStatus ?? "unavailable_reconstruction", reconstruction.AvailabilityReason),
            })
            {
                Plot unavailable = CreatePlot(options, $"{name} unavailable: {status}",
                    $"{BuildProcessingSubtitle(configuration, analysis)} | {reason ?? "Dynamic fidelity is unavailable for this reconstruction."}");
                unavailable.XLabel("Absolute observation coordinate");
                unavailable.YLabel("Unavailable");
                artifacts.Add(SaveAnalysisPlot(unavailable, Path.Combine(directory, filename), name, analysis,
                    reconstruction.DomainId, reconstruction.Unit, 0, 0, status, reason, options));
            }

            return;
        }

        string processingSubtitle = BuildProcessingSubtitle(configuration, analysis);
        AddDifferenceChart(analysis, target, dynamic.FirstDifferences, processingSubtitle, secondDifference: false,
            Path.Combine(directory, "first-differences.png"), "First-difference comparison", options, artifacts);
        AddDifferenceChart(analysis, target, dynamic.SecondDifferences, processingSubtitle, secondDifference: true,
            Path.Combine(directory, "second-differences.png"), "Second-difference comparison", options, artifacts);
        RenderTurningPoints(analysis, target, dynamic, processingSubtitle, directory, options, artifacts);
    }

    private static void AddDifferenceChart(
        ScientificAnalysisResult analysis,
        ScientificSeriesRepresentation target,
        Fd5DifferenceFidelity fidelity,
        string processingSubtitle,
        bool secondDifference,
        string path,
        string title,
        ScientificVisualizationOptions options,
        List<ScientificChartArtifact> artifacts)
    {
        int order = secondDifference ? 2 : 1;
        if (fidelity.AvailabilityStatus != "available")
        {
            Plot unavailable = CreatePlot(options, $"{title} unavailable: {fidelity.AvailabilityStatus}",
                $"{processingSubtitle} | {fidelity.AvailabilityReason ?? "Metric data are unavailable."}");
            unavailable.XLabel("Absolute observation coordinate");
            unavailable.YLabel(fidelity.Unit);
            artifacts.Add(SaveAnalysisPlot(unavailable, path, title, analysis, fidelity.DifferenceOrder,
                fidelity.Unit, 0, 0, fidelity.AvailabilityStatus, fidelity.AvailabilityReason, options));
            return;
        }

        double[] targetDifferences = Difference(target.Values, order);
        double[] reconstructedDifferences = Difference(analysis.Reconstruction.Values, order);
        long[] coordinates = target.AbsoluteObservationCoordinates.Skip(order).ToArray();
        Plot plot = CreatePlot(options, title,
            $"Direction agreement: {FormatMetric(fidelity.DirectionAgreement)}; denominator n={fidelity.DenominatorCount}. Zero line is shown.");
        AddSeries(plot, coordinates, targetDifferences, "Reference difference", ReferenceColor, LinePattern.Solid, options);
        AddSeries(plot, coordinates, reconstructedDifferences, "Reconstruction difference", ReconstructionColor, LinePattern.Dashed, options);
        var zero = plot.Add.HorizontalLine(0);
        zero.Color = ErrorColor;
        zero.LinePattern = LinePattern.Dotted;
        SetAbsoluteObservationAxis(plot, coordinates, options);
        plot.YLabel($"{(secondDifference ? "Second" : "First")} difference ({fidelity.Unit})");
        plotAutoscaleAndLegend(plot);
        artifacts.Add(SaveAnalysisPlot(plot, path, secondDifference ? "second-differences" : "first-differences",
            analysis, fidelity.DifferenceOrder, fidelity.Unit, 2, 0, fidelity.AvailabilityStatus, fidelity.AvailabilityReason, options));
    }

    private static void RenderTurningPoints(
        ScientificAnalysisResult analysis,
        ScientificSeriesRepresentation target,
        Fd5DynamicFidelityAnalysis dynamic,
        string processingSubtitle,
        string directory,
        ScientificVisualizationOptions options,
        List<ScientificChartArtifact> artifacts)
    {
        Fd5TurningPointFidelity fidelity = dynamic.TurningPoints;
        Plot plot = CreatePlot(options, "Turning-point fidelity",
            $"{processingSubtitle} | reference peaks/troughs {fidelity.ReferencePeakCount}/{fidelity.ReferenceTroughCount}; " +
            $"reconstructed {fidelity.ReconstructedPeakCount}/{fidelity.ReconstructedTroughCount}; " +
            $"matched {fidelity.MatchedCount}, missed {fidelity.MissedCount}, extra {fidelity.ExtraCount}; " +
            $"mean signed/absolute timing displacement {FormatMetric(fidelity.MeanSignedTimingDisplacement)} / " +
            $"{FormatMetric(fidelity.MeanAbsoluteTimingDisplacement)}.");
        AddSeries(plot, target, "Reference target", ReferenceColor, LinePattern.Solid, options);
        AddSeries(plot, target.AbsoluteObservationCoordinates, analysis.Reconstruction.Values,
            "Reconstruction", ReconstructionColor, LinePattern.Dashed, options);
        if (fidelity.AvailabilityStatus == "available")
        {
            AddTurningMarkers(plot, target, fidelity.Missed, "Missed reference turns", ErrorColor, MarkerShape.FilledCircle);
            AddTurningMarkers(plot, target, fidelity.Extra, "Extra reconstructed turns", RemovedColor, MarkerShape.FilledDiamond);
            bool includeMatchedLegend = true;
            foreach (Fd5TurningPointMatch match in fidelity.Matches)
            {
                AddTurningMatchConnector(plot, target, analysis.Reconstruction.Values, match);
                AddTurningMarkers(plot, target, [match.Reference], $"Matched reference {match.Reference.Polarity}",
                    SmoothedColor, MarkerShape.FilledCircle, includeMatchedLegend);
                AddTurningMarkers(plot, target, [match.Reconstructed], $"Matched reconstruction {match.Reconstructed.Polarity}",
                    ReconstructionColor, MarkerShape.FilledCircle, includeMatchedLegend);
                includeMatchedLegend = false;
            }
        }
        else
        {
            plot.Title($"Turning-point fidelity unavailable: {fidelity.AvailabilityStatus} | {processingSubtitle}\n" +
                (fidelity.AvailabilityReason ?? "No turning-point result."));
        }

        SetAbsoluteObservationAxis(plot, target.AbsoluteObservationCoordinates, options);
        plot.YLabel($"Value ({target.Unit}; domain {target.DomainId})");
        plotAutoscaleAndLegend(plot);
        artifacts.Add(SaveAnalysisPlot(plot, Path.Combine(directory, "turning-points.png"), "turning-points", analysis,
            target.DomainId, target.Unit, fidelity.MatchedCount, fidelity.MissedCount + fidelity.ExtraCount,
            fidelity.AvailabilityStatus, fidelity.AvailabilityReason, options));
    }

    private static void AddTurningMarkers(
        Plot plot,
        ScientificSeriesRepresentation target,
        IReadOnlyList<Fd5TurningPoint> points,
        string label,
        Color color,
        MarkerShape marker,
        bool includeLegend = true)
    {
        if (points.Count == 0)
        {
            return;
        }

        long origin = target.AbsoluteObservationCoordinates[0];
        double[] x = points.Select(point => point.AbsoluteObservationCoordinate - origin).ToArray();
        double[] y = points.Select(point => Interpolate(target.Values, point.LocalSampleCoordinate - target.LocalSampleCoordinates[0])).ToArray();
        var scatter = plot.Add.Scatter(x, y);
        scatter.Color = color;
        scatter.LineWidth = 0;
        scatter.MarkerSize = 9;
        scatter.MarkerShape = marker;
        scatter.LegendText = includeLegend ? label : string.Empty;
    }

    private static void AddTurningMatchConnector(
        Plot plot,
        ScientificSeriesRepresentation target,
        IReadOnlyList<double> reconstruction,
        Fd5TurningPointMatch match)
    {
        long origin = target.AbsoluteObservationCoordinates[0];
        double[] x = [
            match.Reference.AbsoluteObservationCoordinate - origin,
            match.Reconstructed.AbsoluteObservationCoordinate - origin,
        ];
        double[] y = [
            Interpolate(target.Values, match.Reference.LocalSampleCoordinate - target.LocalSampleCoordinates[0]),
            Interpolate(reconstruction, match.Reconstructed.LocalSampleCoordinate - target.LocalSampleCoordinates[0]),
        ];
        var connector = plot.Add.Scatter(x, y);
        connector.Color = new Color("#90A4AE");
        connector.LineWidth = 1;
        connector.LinePattern = LinePattern.Dotted;
        connector.MarkerSize = 0;
        connector.LegendText = string.Empty;
    }

    private static void RenderEndpointDetail(
        ScientificAnalysisResult analysis,
        ScientificAnalysisConfiguration configuration,
        string directory,
        ScientificVisualizationOptions options,
        List<ScientificChartArtifact> artifacts)
    {
        ScientificReconstruction reconstruction = analysis.Reconstruction;
        ScientificSeriesRepresentation target = GetTargetRepresentation(analysis);
        Fd5EndpointFidelity endpoint = reconstruction.DynamicFidelity?.Endpoint
            ?? new("unavailable_reconstruction", reconstruction.AvailabilityReason, null, null, null,
                null, null,
                new(null, null, 0, reconstruction.Unit, "unavailable_reconstruction", reconstruction.AvailabilityReason),
                new(null, null, 0, reconstruction.Unit, "unavailable_reconstruction", reconstruction.AvailabilityReason),
                null, null,
                new(null, null, 0, reconstruction.Unit, "unavailable_reconstruction", reconstruction.AvailabilityReason),
                new(null, null, 0, reconstruction.Unit, "unavailable_reconstruction", reconstruction.AvailabilityReason),
                new(null, null, 0, "1", "unavailable_reconstruction", reconstruction.AvailabilityReason));
        int visibleCount = Math.Min(options.EndpointDisplayLength, target.Values.Count);
        int start = target.Values.Count - visibleCount;
        long[] coordinates = target.AbsoluteObservationCoordinates.Skip(start).ToArray();
        Plot plot = CreatePlot(options, $"Endpoint detail — final {visibleCount} observations",
            $"{BuildProcessingSubtitle(configuration, analysis)}\n" +
            $"Final reference {FormatNullable(endpoint.FinalReferenceValue)}; reconstructed {FormatNullable(endpoint.FinalReconstructedValue)}; " +
            $"signed error {FormatMetric(endpoint.SignedEndpointError)}; absolute error {FormatMetric(endpoint.AbsoluteEndpointError)}\n" +
            $"Reference/reconstructed endpoint slopes {FormatNullable(endpoint.FinalReferenceFirstDifference)} / {FormatNullable(endpoint.FinalReconstructedFirstDifference)}; " +
            $"slope error {FormatMetric(endpoint.SignedEndpointSlopeError)}; direction agreement {FormatMetric(endpoint.EndpointDirectionAgreement)}");
        AddSeries(plot, coordinates, target.Values.Skip(start).ToArray(), "Reference target", ReferenceColor, LinePattern.Solid, options);
        if (reconstruction.AvailabilityStatus == "available")
        {
            AddSeries(plot, coordinates, reconstruction.Values.Skip(start).ToArray(),
                $"Reconstruction ({reconstruction.Method}; {reconstruction.DomainId})", ReconstructionColor, LinePattern.Dashed, options);
        }
        SetAbsoluteObservationAxis(plot, coordinates, options);
        plot.YLabel($"Value ({target.Unit}; domain {target.DomainId})");
        plotAutoscaleAndLegend(plot);
        artifacts.Add(SaveAnalysisPlot(plot, Path.Combine(directory, "endpoint-detail.png"), "endpoint-detail", analysis,
            reconstruction.DomainId, reconstruction.Unit, reconstruction.AvailabilityStatus == "available" ? 2 : 1,
            0, endpoint.AvailabilityStatus, endpoint.AvailabilityReason, options));
    }

    private static void AddSpectrumPoints(
        Plot plot,
        IReadOnlyList<Fd5SelectionComponent> groups,
        int observationCount,
        string label,
        Color color)
    {
        if (groups.Count == 0)
        {
            return;
        }

        double[] x = groups.Select(component => (double)component.PositiveBinIndex / observationCount).ToArray();
        double[] y = groups.Select(component => component.OneSidedAmplitude).ToArray();
        var scatter = plot.Add.Scatter(x, y);
        scatter.Color = color;
        scatter.LineWidth = 0;
        scatter.MarkerSize = 7;
        scatter.MarkerShape = MarkerShape.FilledCircle;
        scatter.LegendText = label;
    }

    private static string FormatFrequencyComponent(Fd5SelectionComponent component, int observationCount)
    {
        double frequency = (double)component.PositiveBinIndex / observationCount;
        string period = component.PositiveBinIndex == 0
            ? "period undefined (DC)"
            : $"period {(1 / frequency).ToString("R", CultureInfo.InvariantCulture)} observations";
        return $"k={component.PositiveBinIndex}, {frequency:R} cycles/observation, {period}";
    }

    private static string FormatContributionFrequency(ScientificComponentContribution contribution) =>
        contribution.FrequencyCyclesPerObservation is { } frequency
            ? $"{frequency.ToString("R", CultureInfo.InvariantCulture)} cycles/observation; " +
              (frequency == 0 ? "period undefined (DC)" : $"period {(1 / frequency).ToString("R", CultureInfo.InvariantCulture)} observations")
            : $"{contribution.ContributionId}; no periodic frequency";

    private static string BuildProcessingSubtitle(ScientificAnalysisConfiguration configuration, ScientificAnalysisResult analysis) =>
        $"Configuration {configuration.ConfigurationId} | smoothing {configuration.Smoothing}; removed {configuration.RemovedComponent}; " +
        $"window {configuration.SpectralWindow}; reconstruction {configuration.ReconstructionMethod}/{configuration.ReconstructionTarget}; " +
        $"support {analysis.SupportId}; {analysis.SignalUnit}";

    private static void AddReconstruction(
        Plot plot,
        ScientificAnalysisResult analysis,
        ScientificSeriesRepresentation target,
        ScientificVisualizationOptions options)
    {
        if (analysis.Reconstruction.AvailabilityStatus == "available"
            && analysis.Reconstruction.DomainId == target.DomainId
            && analysis.Reconstruction.Unit == target.Unit
            && analysis.Reconstruction.Values.Count == target.Values.Count)
        {
            AddSeries(plot, target.AbsoluteObservationCoordinates, analysis.Reconstruction.Values,
                $"Reconstruction Q ({analysis.Reconstruction.Method}; {analysis.Reconstruction.DomainId})",
                ReconstructionColor, LinePattern.Dashed, options);
        }
    }

    private static void AddSeries(
        Plot plot,
        ScientificSeriesRepresentation representation,
        string label,
        Color color,
        LinePattern pattern,
        ScientificVisualizationOptions options) =>
        AddSeries(plot, representation.AbsoluteObservationCoordinates, representation.Values, label, color, pattern, options);

    private static void AddSeries(
        Plot plot,
        IReadOnlyList<long> absoluteCoordinates,
        IReadOnlyList<double> values,
        string label,
        Color color,
        LinePattern pattern,
        ScientificVisualizationOptions options,
        bool includeLegend = true)
    {
        if (absoluteCoordinates.Count != values.Count)
        {
            throw new ArgumentException("A plotted series must preserve its exact observation-coordinate support.", nameof(values));
        }

        if (values.Count == 0)
        {
            return;
        }

        long origin = absoluteCoordinates[0];
        double[] x = absoluteCoordinates.Select(coordinate => (double)(coordinate - origin)).ToArray();
        var scatter = plot.Add.Scatter(x, values.ToArray());
        scatter.Color = color;
        scatter.LineWidth = 2;
        scatter.LinePattern = pattern;
        scatter.MarkerSize = values.Count == 1 ? 6 : 0;
        scatter.LegendText = includeLegend ? label : string.Empty;
    }

    private static Plot CreatePlot(ScientificVisualizationOptions options, string title, string subtitle)
    {
        Plot plot = new();
        plot.Title($"{title}\n{subtitle}");
        plot.Axes.Title.Label.FontSize = 18;
        plot.Axes.Bottom.Label.FontSize = 14;
        plot.Axes.Left.Label.FontSize = 14;
        plot.Axes.Bottom.TickLabelStyle.FontSize = 11;
        plot.Axes.Left.TickLabelStyle.FontSize = 11;
        return plot;
    }

    private static void SetAbsoluteObservationAxis(Plot plot, IReadOnlyList<long> coordinates, ScientificVisualizationOptions options)
    {
        if (coordinates.Count == 0)
        {
            plot.XLabel("Absolute observation coordinate");
            return;
        }

        long origin = coordinates[0];
        int maxTicks = Math.Max(2, Math.Min(8, options.Width / 220));
        int tickCount = Math.Min(coordinates.Count, maxTicks);
        int[] indexes = tickCount == 1
            ? [0]
            : Enumerable.Range(0, tickCount).Select(index => (int)Math.Round(index * (coordinates.Count - 1d) / (tickCount - 1))).Distinct().ToArray();
        double[] positions = indexes.Select(index => (double)(coordinates[index] - origin)).ToArray();
        string[] labels = indexes.Select(index => options.DateLabels.TryGetValue(coordinates[index], out DateOnly date)
            ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : coordinates[index].ToString(CultureInfo.InvariantCulture)).ToArray();
        plot.Axes.Bottom.SetTicks(positions, labels);
        plot.XLabel("Absolute observation coordinate (source dates are labels only)");
        if (coordinates.Count > 1)
        {
            plot.Axes.SetLimitsX(-0.5, (double)(coordinates[^1] - origin) + 0.5);
        }
    }

    private static void plotAutoscaleAndLegend(Plot plot)
    {
        plot.Axes.AutoScale();
        plot.ShowLegend(Edge.Bottom);
        plot.Legend.Orientation = Orientation.Horizontal;
        plot.Legend.TightHorizontalWrapping = true;
    }

    private static ScientificChartArtifact SaveAnalysisPlot(
        Plot plot,
        string path,
        string type,
        ScientificAnalysisResult analysis,
        string? domain,
        string? unit,
        int displayed,
        int omitted,
        string status,
        string? reason,
        ScientificVisualizationOptions options)
    {
        plotAutoscaleAndLegend(plot);
        SavePng(plot, path, options);
        return CreateArtifact(type, path, analysis.ConfigurationId, analysis, domain, unit,
            displayed, omitted, status, reason);
    }

    private static ScientificChartArtifact CreateArtifact(
        string type,
        string path,
        string? configurationId,
        ScientificAnalysisResult? analysis,
        string? domain,
        string? unit,
        int displayed,
        int omitted,
        string status,
        string? reason) => new(
            type, path, configurationId, analysis?.SupportId ?? string.Empty, domain, unit,
            analysis?.Original.AbsoluteObservationCoordinates.FirstOrDefault(),
            analysis?.Original.AbsoluteObservationCoordinates.LastOrDefault(),
            displayed, omitted, status, reason);

    private static string PrepareOutputPath(string path)
    {
        string fullPath = Path.GetFullPath(path);
        if (!string.Equals(Path.GetExtension(fullPath), ".png", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Scientific chart output must have a .png extension.", nameof(path));
        }

        string? directory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("Scientific chart output requires a parent directory.", nameof(path));
        }

        Directory.CreateDirectory(directory);
        if (File.Exists(fullPath))
        {
            throw new IOException($"Chart output already exists and will not be overwritten: {fullPath}");
        }

        return fullPath;
    }

    private static void SavePng(Plot plot, string outputPath, ScientificVisualizationOptions options)
    {
        string fullPath = PrepareOutputPath(outputPath);
        string directory = Path.GetDirectoryName(fullPath)!;
        string temporaryPath = Path.Combine(directory, $".{Path.GetFileNameWithoutExtension(fullPath)}.{Guid.NewGuid():N}.tmp.png");
        try
        {
            plot.SavePng(temporaryPath, options.Width, options.Height);
            File.Move(temporaryPath, fullPath);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static ScientificSeriesRepresentation GetTargetRepresentation(ScientificAnalysisResult analysis) =>
        analysis.Reconstruction.Target switch
        {
            ScientificReconstructionTarget.TaperedResidual => analysis.TaperedResidual,
            ScientificReconstructionTarget.UntaperedResidual => analysis.UntaperedResidual,
            ScientificReconstructionTarget.TransformedSignal => analysis.Smoothed,
            _ => throw new ArgumentOutOfRangeException(nameof(analysis.Reconstruction.Target)),
        };

    private static string TargetDomain(ScientificReconstructionTarget target) => target switch
    {
        ScientificReconstructionTarget.TaperedResidual => "W",
        ScientificReconstructionTarget.UntaperedResidual => "R",
        ScientificReconstructionTarget.TransformedSignal => "S",
        _ => throw new ArgumentOutOfRangeException(nameof(target)),
    };

    private static IReadOnlyList<ScientificConfigurationChartCoverage> BuildComparisonCoverage(
        IReadOnlyList<ScientificAnalysisResult> analyses,
        IReadOnlyList<ScientificAnalysisResult> displayed,
        IReadOnlyList<IGrouping<(string SupportId, string DomainId, string Unit), ScientificAnalysisResult>> compatibleGroups)
    {
        ScientificAnalysisResult? reference = displayed.FirstOrDefault();
        HashSet<string> displayedIds = displayed.Select(item => item.ConfigurationId).ToHashSet(StringComparer.Ordinal);
        List<ScientificConfigurationChartCoverage> coverage = new(analyses.Count);
        foreach (ScientificAnalysisResult analysis in analyses)
        {
            if (displayedIds.Contains(analysis.ConfigurationId))
            {
                coverage.Add(new(analysis.ConfigurationId, true, null));
                continue;
            }

            List<string> reasons = [];
            if (analysis.Reconstruction.AvailabilityStatus != "available")
            {
                reasons.Add($"reconstruction unavailable ({analysis.Reconstruction.AvailabilityStatus}): {analysis.Reconstruction.AvailabilityReason ?? "no reason provided"}");
            }

            if (reference is not null)
            {
                if (!string.Equals(analysis.SupportId, reference.SupportId, StringComparison.Ordinal))
                {
                    reasons.Add($"incompatible support ({analysis.SupportId} vs {reference.SupportId})");
                }

                if (!string.Equals(analysis.Reconstruction.DomainId, reference.Reconstruction.DomainId, StringComparison.Ordinal))
                {
                    reasons.Add($"incompatible reconstruction domain ({analysis.Reconstruction.DomainId} vs {reference.Reconstruction.DomainId})");
                }

                if (!string.Equals(analysis.Reconstruction.Unit, reference.Reconstruction.Unit, StringComparison.Ordinal))
                {
                    reasons.Add($"incompatible unit ({analysis.Reconstruction.Unit} vs {reference.Reconstruction.Unit})");
                }

                if (!SameCoordinates(analysis.Original.AbsoluteObservationCoordinates, reference.Original.AbsoluteObservationCoordinates))
                {
                    reasons.Add("absolute observation coordinates differ");
                }
            }

            IGrouping<(string SupportId, string DomainId, string Unit), ScientificAnalysisResult>? otherGroup =
                compatibleGroups.FirstOrDefault(group => !group.Any(item => displayedIds.Contains(item.ConfigurationId))
                    && group.Any(item => item.ConfigurationId == analysis.ConfigurationId));
            if (otherGroup is not null)
            {
                reasons.Add($"belongs to another compatible group (support {otherGroup.Key.SupportId}, domain {otherGroup.Key.DomainId}, unit {otherGroup.Key.Unit}); only one overlay is rendered");
            }

            if (reasons.Count == 0)
            {
                reasons.Add("not part of a compatible group with at least two available reconstructions sharing support, domain, unit, and coordinates");
            }

            coverage.Add(new(analysis.ConfigurationId, false, string.Join("; ", reasons)));
        }

        return coverage.AsReadOnly();
    }

    private static bool SameCoordinates(IReadOnlyList<long> first, IReadOnlyList<long> second) => first.SequenceEqual(second);

    private static double[] Difference(IReadOnlyList<double> values, int order)
    {
        if (order == 1)
        {
            return Enumerable.Range(1, Math.Max(0, values.Count - 1)).Select(index => values[index] - values[index - 1]).ToArray();
        }

        return Enumerable.Range(2, Math.Max(0, values.Count - 2))
            .Select(index => values[index] - (2 * values[index - 1]) + values[index - 2]).ToArray();
    }

    private static double Interpolate(IReadOnlyList<double> values, double localIndex)
    {
        int lower = Math.Clamp((int)Math.Floor(localIndex), 0, values.Count - 1);
        int upper = Math.Min(values.Count - 1, lower + 1);
        double fraction = Math.Clamp(localIndex - lower, 0, 1);
        return values[lower] + ((values[upper] - values[lower]) * fraction);
    }

    private static string FormatNullable(double? value) => value?.ToString("G6", CultureInfo.InvariantCulture) ?? "unavailable";

    private static string FormatMetric(Fd5DynamicMetricValue metric) =>
        metric.Value is { } value && metric.AvailabilityStatus == "available"
            ? $"{value.ToString("G6", CultureInfo.InvariantCulture)} {metric.Unit} (n={metric.DenominatorCount})"
            : $"{metric.AvailabilityStatus}: {metric.AvailabilityReason ?? "value unavailable"}";

    private static string SafeFileSegment(string value)
    {
        string safe = string.Concat(value.Select(character => char.IsLetterOrDigit(character) || character is '-' or '_' ? character : '-'));
        return string.IsNullOrWhiteSpace(safe) ? "component" : safe;
    }

}
