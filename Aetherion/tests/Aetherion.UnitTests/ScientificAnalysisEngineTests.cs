using Aetherion.Analysis.Scientific;

namespace Aetherion.UnitTests;

public sealed class ScientificAnalysisEngineTests
{
    private readonly ScientificAnalysisEngine engine = new();

    [Fact]
    public void Configuration_RejectsInvalidSelectionParameters()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ScientificSelectionConfiguration.Cs1(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ScientificSelectionConfiguration.Cs3(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => ScientificSelectionConfiguration.Cs3(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ScientificSelectionConfiguration.Cs3(1.01));
    }

    [Fact]
    public void Analyze_UsesActualPrecedingSamplesForCausalSmoothingAndPreservesOriginal()
    {
        double[] observations = [80, 10, 12, 13, 14, 15, 16, 17, 18];
        ScientificAnalysisInput input = Input(observations);
        ScientificAnalysisConfiguration configuration = Configuration(
            "ma2", 1, 6, ScientificSmoothing.TrailingMa2, ScientificRemovedComponent.None,
            ScientificReconstructionMethod.Rm2, ScientificReconstructionTarget.UntaperedResidual);

        ScientificAnalysisResult result = engine.Analyze(input, configuration);

        Assert.Equal(observations.Skip(1).Take(6), result.Original.Values);
        Assert.Equal(new[] { 80d }, result.Warmup.Observations);
        Assert.Equal(new long[] { 80 }, result.Warmup.AbsoluteObservationCoordinates);
        Assert.Equal(new[] { 3 }, result.Warmup.LocalSampleCoordinates);
        Assert.Equal(45, result.Smoothed.Values[0]);
        Assert.Equal(11, result.Smoothed.Values[1]);
        Assert.Equal(81, result.Original.AbsoluteObservationCoordinates[0]);
        Assert.Equal(4, result.Original.LocalSampleCoordinates[0]);
        Assert.Equal(result.SupportId, result.Smoothed.SupportId);
        Assert.Equal("USD/share", result.SourceUnit);
        Assert.Equal("USD/share", result.SignalUnit);
        double[] changedFuture = [80, 10, 12, 13, 14, 15, 16, -1000, 9000];
        ScientificAnalysisResult futureChanged = engine.Analyze(Input(changedFuture), configuration);
        Assert.Equal(result.Smoothed.Values, futureChanged.Smoothed.Values);
    }

    [Fact]
    public void Analyze_RejectsSmoothingWithoutActualWarmupObservations()
    {
        ScientificAnalysisConfiguration configuration = Configuration(
            "warmup", 0, 8, ScientificSmoothing.TrailingMa3, ScientificRemovedComponent.None,
            ScientificReconstructionMethod.Rm2, ScientificReconstructionTarget.UntaperedResidual);

        Assert.Throws<ArgumentException>(() => engine.Analyze(Input(Enumerable.Range(0, 8).Select(index => (double)index).ToArray()), configuration));
    }

    [Fact]
    public void Analyze_Rm2RestoresTrendOnlyForTransformedTargetAndContributionsReconcile()
    {
        const int count = 64;
        double[] observations = Enumerable.Range(0, count)
            .Select(index => 100 + (0.25 * index) + (2 * Math.Cos(2 * Math.PI * 5 * index / count)))
            .ToArray();
        ScientificAnalysisConfiguration configuration = Configuration(
            "trend-restored", 0, count, ScientificSmoothing.Identity, ScientificRemovedComponent.LinearTrend,
            ScientificReconstructionMethod.Rm2, ScientificReconstructionTarget.TransformedSignal);

        ScientificAnalysisResult result = engine.Analyze(Input(observations), configuration);

        Assert.Equal("available", result.AvailabilityStatus);
        Assert.Equal("S", result.Reconstruction.DomainId);
        Assert.Equal(2, result.Reconstruction.RestoredContributions.Count);
        Assert.Equal("D:intercept", result.Reconstruction.RestoredContributions[0].ContributionId);
        Assert.Equal("D:linear_trend", result.Reconstruction.RestoredContributions[1].ContributionId);
        Assert.Equal(count, result.Reconstruction.ComponentContributions[0].Values.Count);
        for (int index = 0; index < count; index++)
        {
            double sum = result.Reconstruction.ComponentContributions.Sum(component => component.Values[index])
                + result.Reconstruction.RestoredContributions.Sum(component => component.Values[index]);
            Assert.InRange(Math.Abs(sum - result.Reconstruction.Values[index]), 0, 1e-9);
            Assert.InRange(Math.Abs(result.Reconstruction.Values[index] - result.Smoothed.Values[index]), 0, 1e-9);
        }
    }

    [Fact]
    public void Analyze_Rm1TargetsOnlyTaperedResidualAndReportsDynamicAndEndpointMetrics()
    {
        const int count = 64;
        double[] observations = Enumerable.Range(0, count)
            .Select(index => 3 + Math.Sin(2 * Math.PI * 7 * index / count))
            .ToArray();
        ScientificAnalysisConfiguration configuration = Configuration(
            "hann-rm1", 0, count, ScientificSmoothing.Identity, ScientificRemovedComponent.None,
            ScientificReconstructionMethod.Rm1, ScientificReconstructionTarget.TaperedResidual,
            ScientificSpectralWindow.PeriodicHann);

        ScientificAnalysisResult result = engine.Analyze(Input(observations), configuration);

        Assert.Equal("available", result.Reconstruction.AvailabilityStatus);
        Assert.Equal("W", result.Reconstruction.DomainId);
        Assert.Equal("not_applicable_tapered_domain", result.OriginalDomainFidelity.AvailabilityStatus);
        Assert.Equal("available", result.Reconstruction.Fidelity!.Mae.AvailabilityStatus);
        Assert.InRange(result.Reconstruction.Fidelity.Mae.Value!.Value, 0, 1e-10);
        Assert.Equal("available", result.Reconstruction.DynamicFidelity!.FirstDifferences.AvailabilityStatus);
        Assert.Equal("available", result.Reconstruction.DynamicFidelity.Endpoint.AvailabilityStatus);
        Assert.InRange(result.Reconstruction.DynamicFidelity.Endpoint.AbsoluteEndpointError.Value!.Value, 0, 1e-10);
        Assert.Equal("W", result.FrequencyAnalysis.SourceRepresentationId);
        Assert.Equal(count, result.FrequencyAnalysis.Bins.Count);
    }

    [Fact]
    public void Analyze_Rm3FitsSelectedInteriorFrequencyAndExposesComponentsAndDiagnostics()
    {
        const int count = 64;
        double[] observations = Enumerable.Range(0, count)
            .Select(index => 25 + (4 * Math.Cos((2 * Math.PI * 5 * index / count) + 0.3)))
            .ToArray();
        ScientificAnalysisConfiguration configuration = Configuration(
            "harmonic", 0, count, ScientificSmoothing.Identity, ScientificRemovedComponent.None,
            ScientificReconstructionMethod.Rm3, ScientificReconstructionTarget.UntaperedResidual,
            selection: ScientificSelectionConfiguration.Cs1(1));

        ScientificAnalysisResult result = engine.Analyze(Input(observations), configuration);

        Assert.Equal("available", result.Reconstruction.AvailabilityStatus);
        Assert.Equal("available", result.Reconstruction.FitDiagnostics!.AvailabilityStatus);
        Assert.Equal(3, result.Reconstruction.FitDiagnostics.ParameterCount);
        Assert.Equal(2, result.Reconstruction.ComponentContributions.Count);
        Assert.Equal("fit_intercept", result.Reconstruction.ComponentContributions[^1].ContributionId);
        Assert.True(result.Reconstruction.Fidelity!.Mae.Value < 1e-8);
        Assert.Equal("available_reconstruction_vs_original", result.OriginalDomainFidelity.AvailabilityStatus);
    }

    [Fact]
    public void Analyze_ReturnsExplicitIncompatibleAndFailedStates()
    {
        ScientificAnalysisInput input = Input(Enumerable.Range(0, 16).Select(index => 5d).ToArray());
        ScientificAnalysisResult incompatible = engine.Analyze(input, Configuration(
            "bad-target", 0, 16, ScientificSmoothing.Identity, ScientificRemovedComponent.None,
            ScientificReconstructionMethod.Rm1, ScientificReconstructionTarget.UntaperedResidual));
        ScientificAnalysisResult failedFit = engine.Analyze(input, Configuration(
            "empty-fit", 0, 16, ScientificSmoothing.Identity, ScientificRemovedComponent.None,
            ScientificReconstructionMethod.Rm3, ScientificReconstructionTarget.UntaperedResidual,
            selection: ScientificSelectionConfiguration.Cs2()));
        ScientificAnalysisResult emptyInverse = engine.Analyze(input, Configuration(
            "empty-inverse", 0, 16, ScientificSmoothing.Identity, ScientificRemovedComponent.None,
            ScientificReconstructionMethod.Rm2, ScientificReconstructionTarget.UntaperedResidual,
            selection: ScientificSelectionConfiguration.Cs2()));
        ScientificAnalysisResult failedSpectrum = engine.Analyze(Input([double.MaxValue, double.MaxValue]), Configuration(
            "numeric-failure", 0, 2, ScientificSmoothing.Identity, ScientificRemovedComponent.None,
            ScientificReconstructionMethod.Rm2, ScientificReconstructionTarget.UntaperedResidual));

        Assert.Equal("incompatible", incompatible.AvailabilityStatus);
        Assert.Equal("not_run_incompatible_reconstruction", incompatible.FrequencyAnalysis.AvailabilityStatus);
        Assert.Equal("unavailable", failedFit.Reconstruction.AvailabilityStatus);
        Assert.Equal("unavailable_empty_frequency_set", failedFit.Reconstruction.FitDiagnostics!.AvailabilityStatus);
        Assert.Equal("no_eligible_components", failedFit.FrequencyAnalysis.Selection!.Status);
        Assert.Null(failedFit.Reconstruction.Fidelity);
        Assert.Equal("unavailable", emptyInverse.Reconstruction.AvailabilityStatus);
        Assert.Equal("No frequency components were selected (no_eligible_components).", emptyInverse.Reconstruction.AvailabilityReason);
        Assert.Equal("failed", failedSpectrum.AvailabilityStatus);
        Assert.Equal("failed", failedSpectrum.FrequencyAnalysis.AvailabilityStatus);
    }

    [Fact]
    public void Analyze_Rm3DoesNotSilentlyDropSelectedNyquist()
    {
        double[] observations = Enumerable.Range(0, 16).Select(index => index % 2 == 0 ? 1d : -1d).ToArray();
        ScientificAnalysisResult result = engine.Analyze(Input(observations), Configuration(
            "nyquist-fit", 0, observations.Length, ScientificSmoothing.Identity, ScientificRemovedComponent.None,
            ScientificReconstructionMethod.Rm3, ScientificReconstructionTarget.UntaperedResidual));

        Assert.Equal("unavailable", result.Reconstruction.AvailabilityStatus);
        Assert.Equal("unavailable_unsupported_frequency_endpoint", result.Reconstruction.FitDiagnostics!.AvailabilityStatus);
        Assert.Equal("tensorspace.harmonic.unsupported_nyquist", result.Reconstruction.FitDiagnostics.ErrorCode);
        Assert.Empty(result.Reconstruction.Values);
    }

    [Fact]
    public void Compare_AnalyzesOnlySuppliedConfigurationsOnMatchedSupport()
    {
        const int count = 64;
        double[] observations = Enumerable.Range(0, count + 1)
            .Select(index => 50 + Math.Cos(2 * Math.PI * 4 * index / count))
            .ToArray();
        ScientificAnalysisInput input = Input(observations);
        ScientificAnalysisConfiguration identity = Configuration(
            "identity", 1, count, ScientificSmoothing.Identity, ScientificRemovedComponent.None,
            ScientificReconstructionMethod.Rm2, ScientificReconstructionTarget.UntaperedResidual);
        ScientificAnalysisConfiguration ma2 = Configuration(
            "ma2", 1, count, ScientificSmoothing.TrailingMa2, ScientificRemovedComponent.None,
            ScientificReconstructionMethod.Rm2, ScientificReconstructionTarget.UntaperedResidual);

        ScientificComparisonResult result = engine.Compare("two-explicit-methods", input, [identity, ma2]);

        Assert.Equal("two-explicit-methods", result.ComparisonId);
        Assert.Equal(new[] { "identity", "ma2" }, result.Analyses.Select(analysis => analysis.AnalysisId));
        Assert.Single(result.Comparisons);
        Assert.Equal("available", result.Comparisons[0].AvailabilityStatus);
        Assert.Equal(result.Analyses[0].SupportId, result.Analyses[1].SupportId);
        Assert.Equal("available_transformed_vs_original_discrepancy", result.Analyses[1].OriginalDomainFidelity.AvailabilityStatus);
    }

    [Fact]
    public void Compare_ReportsIncompatibleReconstructionDomainsWithoutTreatingThemAsEquivalent()
    {
        ScientificAnalysisInput input = Input(Enumerable.Range(0, 32).Select(index => (double)index).ToArray());
        ScientificAnalysisConfiguration tapered = Configuration(
            "tapered", 0, 32, ScientificSmoothing.Identity, ScientificRemovedComponent.None,
            ScientificReconstructionMethod.Rm1, ScientificReconstructionTarget.TaperedResidual);
        ScientificAnalysisConfiguration residual = Configuration(
            "residual", 0, 32, ScientificSmoothing.Identity, ScientificRemovedComponent.None,
            ScientificReconstructionMethod.Rm2, ScientificReconstructionTarget.UntaperedResidual);

        ScientificComparisonResult result = engine.Compare("domain-check", input, [tapered, residual]);

        Assert.Single(result.Comparisons);
        Assert.Equal("unavailable_incompatible_domain", result.Comparisons[0].AvailabilityStatus);
        Assert.Null(result.Comparisons[0].Pointwise);
    }

    private static ScientificAnalysisInput Input(IReadOnlyList<double> observations) =>
        new("fixture/synthetic", observations, 80, 3, "USD/share", "USD/share");

    private static ScientificAnalysisConfiguration Configuration(
        string id,
        int start,
        int count,
        ScientificSmoothing smoothing,
        ScientificRemovedComponent removed,
        ScientificReconstructionMethod method,
        ScientificReconstructionTarget target,
        ScientificSpectralWindow window = ScientificSpectralWindow.Rectangular,
        ScientificSelectionConfiguration? selection = null) => new(
            id, new ScientificObservationWindow(start, count), smoothing, removed, window,
            selection ?? ScientificSelectionConfiguration.Cs0(), method, target);
}
