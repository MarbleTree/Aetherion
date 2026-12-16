using System.Text.Json;
using System.Numerics;
using TensorSpace.Core.Data;
using TensorSpace.Core.Execution;
using TensorSpace.SignalProcessing.Harmonic;
using Aetherion.FD5.Runner;
using Aetherion.FD5.Verifier;

namespace Aetherion.FD5.Tests;

public sealed class Fd5HarmonicFitRunnerTests
{
    [Fact]
    public void FrozenInventoryHasExactConfigurationOutputAndFitCounts()
    {
        Assert.Equal(67, Fd5HarmonicDiagnosticsInventory.Configurations.Count);
        Assert.Equal(153, Fd5HarmonicDiagnosticsInventory.Outputs.Count);
        Assert.Equal(44, Fd5HarmonicDiagnosticsInventory.Outputs.Count(output => output.TargetId == "RT1"));
        Assert.Equal(85, Fd5HarmonicDiagnosticsInventory.Outputs.Count(output => output.TargetId == "RT2"));
        Assert.Equal(24, Fd5HarmonicDiagnosticsInventory.Outputs.Count(output => output.TargetId == "RT3"));
        Assert.Equal(41, Fd5HarmonicDiagnosticsInventory.ExpectedFitAttemptCount);
        Assert.Equal(new[] { "G0", "G2", "G6", "G8", "G9" },
            Fd5HarmonicDiagnosticsInventory.FitAttemptCohortCounts.Keys);
        Assert.Contains(Fd5HarmonicDiagnosticsInventory.Configurations,
            configuration => configuration.ConfigurationId == "AC/G8/A01/DIRECT-KNOWN");
        Assert.DoesNotContain(Fd5HarmonicDiagnosticsInventory.Configurations,
            configuration => configuration.ConfigurationId.Contains("AC/G6/C03/CS1", StringComparison.Ordinal));
        Assert.Equal(new[] { "2.5/32" }, Fd5HarmonicDiagnosticsInventory.DirectKnownFrequencies("C09"));
        Assert.Empty(Fd5HarmonicDiagnosticsInventory.DirectKnownFrequencies("A10"));
    }

    [Theory]
    [InlineData("IDENTITY")]
    [InlineData("MA2")]
    [InlineData("MA3")]
    [InlineData("MA5")]
    public void IdentityAndSmoothingTransformsDoNotRemoveAnAdditionalComponent(string transformId)
    {
        double[] samples = [1.25, -2.5, 3.75];

        (double[] removed, double[] residual) = Fd5SelectionStudy.RemoveComponent(samples, transformId);

        Assert.Equal(new double[samples.Length], removed);
        Assert.Equal(samples, residual);
    }

    [Fact]
    public void HarmonicSpectrumReuseReconcilesTheFrozenFreshEvaluationInventory()
    {
        Fd5HarmonicConfiguration[] configurations = Fd5HarmonicDiagnosticsInventory.Configurations
            .Where(configuration => configuration.WindowId != "NONE")
            .ToArray();

        string[] cacheKeys = configurations
            .Select(configuration => Fd5SelectionStudy.HarmonicSpectrumCacheKey(configuration, configuration.FixtureId))
            .ToArray();

        Assert.Equal(51, cacheKeys.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(
            Fd5SelectionStudy.HarmonicSpectrumCacheKey(
                configurations.Single(configuration => configuration.ConfigurationId == "AC/G1/C09/PER-HANN/CS0"), "C09"),
            Fd5SelectionStudy.HarmonicSpectrumCacheKey(
                configurations.Single(configuration => configuration.ConfigurationId == "AC/G8/C09/CS1-K1"), "C09"));
        Assert.NotEqual(
            Fd5SelectionStudy.HarmonicSpectrumCacheKey(
                configurations.Single(configuration => configuration.ConfigurationId == "AC/G3/A09/MA2/CS0"), "A09"),
            Fd5SelectionStudy.HarmonicSpectrumCacheKey(
                configurations.Single(configuration => configuration.ConfigurationId == "AC/G9/A09/MA2/CS1-K1"), "A09"));
    }

    [Theory]
    [InlineData("RECT")]
    [InlineData("PER-HANN")]
    [InlineData("PER-HAMM")]
    public void FreshHarmonicSpectrumAppliesItsWindowExactlyOnce(string windowId)
    {
        double[] residual = [1.25, -2.5, 0.75, 4.0, -1.5, 3.25, 2.0, -0.5];
        double[] windowedResidual = residual.Select((value, index) => value * (windowId switch
        {
            "RECT" => 1,
            "PER-HANN" => 0.5 - (0.5 * Math.Cos(2 * Math.PI * index / residual.Length)),
            "PER-HAMM" => 0.54 - (0.46 * Math.Cos(2 * Math.PI * index / residual.Length)),
            _ => throw new ArgumentOutOfRangeException(nameof(windowId)),
        })).ToArray();

        Complex[] actual = Fd5SelectionStudy.EstimateWindowedResidualSpectrum(residual, windowId, "TEST/windowed-residual");
        Complex[] expected = DirectDft(windowedResidual);

        Assert.Equal(expected.Length, actual.Length);
        for (int bin = 0; bin < expected.Length; bin++)
        {
            Assert.InRange(Complex.Abs(actual[bin] - expected[bin]), 0, 1e-10);
        }
    }

    [Fact]
    public void SharedSpectrumReferenceRequiresOneCachedSpectrumInstance()
    {
        string referenceId = "SP/FRESH/AC/G1/C09/PER-HANN/CS0";
        Complex[] cachedSpectrum = [Complex.One, Complex.ImaginaryOne];

        Complex[] resolved = Fd5SelectionStudy.ResolveSharedSpectrumReference(referenceId,
        [
            (referenceId, cachedSpectrum),
            (referenceId, cachedSpectrum),
        ]);

        Assert.Same(cachedSpectrum, resolved);
        Assert.Throws<InvalidOperationException>(() => Fd5SelectionStudy.ResolveSharedSpectrumReference(referenceId,
        [
            (referenceId, cachedSpectrum),
            (referenceId, [Complex.Zero]),
        ]));
        Assert.Throws<InvalidOperationException>(() => Fd5SelectionStudy.ResolveSharedSpectrumReference(referenceId,
            [("SP/FRESH/OTHER", cachedSpectrum)]));
    }

    [Fact]
    public void HarmonicPreflightVerifiesFrozenWarmupsAndHistoricalBindings()
    {
        Fd5HarmonicPreflightResult result = Fd5SelectionStudy.VerifyHarmonicPrerequisites(FindRepositoryRoot());

        Assert.Equal("013a1c233692860064ea3e83752c091880833e15", result.FrozenProtocolCommit);
        Assert.Equal(4, result.CausalWarmupSamplesPerFixture);
        Assert.False(result.ExternalCp24ScopeArtifactAvailable);
        Assert.Equal(new[] { "L10", "L11", "L12", "L13" }, result.ObservedSourceCsvSha256.Keys.Order(StringComparer.Ordinal));
        Assert.All(result.ObservedSampleCounts.Values, sampleCount => Assert.Equal(32, sampleCount));
        Assert.All(result.ObservedCoordinateOrigins.Values, coordinateOrigin => Assert.Equal(400, coordinateOrigin));
    }

    [Fact]
    public void RunnerRejectsDirectKnownOrFixtureDeclaredFrequencyProvenanceDrift()
    {
        SampledSeries residual = CreateSeries(Enumerable.Range(0, 40).Select(index => Math.Sin(index)).ToArray());
        Fd5HarmonicFitRequest directKnown = new(
            "FIT/AC/G6/C03/DIRECT-KNOWN", "AC/G6/C03/DIRECT-KNOWN", "SEL/key",
            "direct_known_selector", ["1/5"], "R", residual);
        Fd5HarmonicFitRequest fixtureDeclared = new(
            "FIT/AC/G2/C07/CS0", "AC/G2/C07/CS0", "SEL/key",
            "fixture_declared", ["1/20"], "R", residual);

        Assert.Throws<ArgumentException>(() => Fd5HarmonicFitRunner.Attempt(directKnown));
        Assert.Throws<ArgumentException>(() => Fd5HarmonicFitRunner.Attempt(fixtureDeclared));
    }

    [Fact]
    public void FitRegistryReusesOneAttemptOnlyForTheExactResidualInstance()
    {
        double[] values = Enumerable.Range(0, 64).Select(index => Math.Cos(2 * Math.PI * index / 8)).ToArray();
        SampledSeries residual = CreateSeries(values);
        Fd5HarmonicFitRequest request = new(
            "FIT/AC/G8/A01/CS1-K1", "AC/G8/A01/CS1-K1", "SEL/AC/G8/A01/CS1-K1",
            "selected_frequency_list", ["1/8"], "R", residual);
        Fd5HarmonicFitRegistry registry = new();

        Fd5HarmonicFitAttemptResult first = registry.AttemptOnce(request);
        Fd5HarmonicFitAttemptResult reused = registry.AttemptOnce(request);

        Assert.Same(first, reused);
        Assert.Single(registry.Results);
        Assert.Throws<InvalidOperationException>(() => registry.AttemptOnce(request with { UntaperedResidual = CreateSeries(values) }));
    }

    [Fact]
    public void PackageVerifierRefusesAcceptedCompleteAndUnpinnedReviewModes()
    {
        Assert.Throws<InvalidDataException>(() => Fd5HarmonicDiagnosticsPackageVerifier.Verify(
            "unused-package", "unused-report", "unused-repository", Fd5VerificationMode.AcceptedComplete));
        Assert.Throws<InvalidDataException>(() => Fd5HarmonicDiagnosticsPackageVerifier.Verify(
            "unused-package", "unused-report", "unused-repository", Fd5VerificationMode.ReviewCandidate));
    }

    [Fact]
    public void AttemptUsesExactResidualAndPreservesFullArrayDiagnostics()
    {
        double[] values = Enumerable.Range(0, 64)
            .Select(index => 1.25 + (2.5 * Math.Cos(2 * Math.PI * 7 * index / 64)))
            .ToArray();
        SampledSeries residual = CreateSeries(values);
        Fd5HarmonicFitRequest request = new(
            "FIT/AC/G3/C03/MA2/CS0",
            "AC/G8/A01/CS1-K1",
            "SEL/AC/G8/A01/CS1-K1",
            "selected_frequency_list",
            ["7/64"],
            "R",
            residual);

        Fd5HarmonicFitAttemptResult result = Fd5HarmonicFitRunner.Attempt(request);

        Assert.NotNull(result.Fit);
        Assert.Same(residual, result.Fit.SourceSeries);
        Assert.Equal("[\"7/64\"]", result.Diagnostics.FrequencyListJson);
        Assert.Equal("FullArray", result.Diagnostics.SingularValueRetention);
        Assert.Equal("ColumnNormalized", result.Diagnostics.DesignConvention);
        Assert.Equal(64, result.Diagnostics.SampleCount);
        Assert.Equal(3, result.Diagnostics.ParameterCount);
        Assert.Equal("Succeeded", result.Diagnostics.AttemptStatus);
        Assert.Null(result.Diagnostics.FailureStage);
        Assert.NotNull(result.Diagnostics.SingularValuesJson);
        HarmonicSolverDiagnostics solver = Assert.IsType<HarmonicSolverDiagnostics>(result.Fit.SolverDiagnostics);
        Assert.Equal(solver.SingularValues, JsonSerializer.Deserialize<double[]>(result.Diagnostics.SingularValuesJson));

        Fd5HarmonicFitDiagnosticsVerifier.Validate(
            AsEvidence(result.Diagnostics), values, ["7/64"], request.ConfigurationId, request.SelectionId,
            request.FrequencySource, request.SourceRepresentationId);
    }

    [Fact]
    public void AttemptRetainsSameAttemptConditionRejectionDiagnostics()
    {
        double[] values = Enumerable.Range(0, 128).Select(index => (double)index).ToArray();
        SampledSeries residual = CreateSeries(values);
        Fd5HarmonicFitRequest request = new(
            "FIT/AC/G9/A01/MA2/CS1-K2",
            "AC/G9/A01/MA2/CS1-K2",
            "SEL/AC/G9/A01/MA2/CS1-K2",
            "selected_frequency_list",
            ["7/128", "7.000000000128/128"],
            "R",
            residual);

        Fd5HarmonicFitAttemptResult result = Fd5HarmonicFitRunner.Attempt(request);

        Assert.Null(result.Fit);
        Assert.Equal("Rejected", result.Diagnostics.AttemptStatus);
        Assert.NotNull(result.Diagnostics.FailureStage);
        Assert.NotNull(result.Diagnostics.FailureCode);
        Assert.NotNull(result.Diagnostics.SingularValuesJson);
        Fd5HarmonicFitDiagnosticsVerifier.Validate(
            AsEvidence(result.Diagnostics), values, request.OrderedFrequencyTokens, request.ConfigurationId,
            request.SelectionId, request.FrequencySource, request.SourceRepresentationId);
    }

    [Fact]
    public void AttemptPreservesCancellationWithoutInventingSolverDiagnostics()
    {
        double[] values = Enumerable.Range(0, 16).Select(index => Math.Sin(index)).ToArray();
        SampledSeries residual = CreateSeries(values);
        Fd5HarmonicFitRequest request = new(
            "FIT/AC/G6/C03/DIRECT-KNOWN",
            "AC/G6/C03/DIRECT-KNOWN",
            "SEL/AC/G6/C03/DIRECT-KNOWN",
            "direct_known_selector",
            ["3/16"],
            "R",
            residual);
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        Fd5HarmonicFitAttemptResult result = Fd5HarmonicFitRunner.Attempt(
            request,
            new NumericContext(cancellationToken: cancellation.Token));

        Assert.Null(result.Fit);
        Assert.Equal("Rejected", result.Diagnostics.AttemptStatus);
        Assert.Equal("Cancellation", result.Diagnostics.FailureStage);
        Assert.Equal("harmonic.cancellation_requested", result.Diagnostics.FailureCode);
        Assert.Null(result.Diagnostics.SingularValuesJson);
        Assert.Null(result.Diagnostics.RankTolerance);
        Fd5HarmonicFitDiagnosticsVerifier.Validate(
            AsEvidence(result.Diagnostics), values, request.OrderedFrequencyTokens, request.ConfigurationId,
            request.SelectionId, request.FrequencySource, request.SourceRepresentationId);
    }

    [Fact]
    public void IndependentVerifierRejectsChangedFrequencyOrderAndConditionNumber()
    {
        double[] values = Enumerable.Range(0, 32).Select(index => Math.Cos(2 * Math.PI * index / 8)).ToArray();
        Fd5HarmonicFitRequest request = new(
            "FIT/key", "AC/G8/A01/CS1-K1", "SEL/key", "selected_frequency_list", ["1/8"], "R",
            CreateSeries(values));
        Fd5FitDiagnosticEvidence row = AsEvidence(Fd5HarmonicFitRunner.Attempt(request).Diagnostics);

        Assert.Throws<InvalidDataException>(() => Fd5HarmonicFitDiagnosticsVerifier.Validate(
            row, values, ["1/4"], request.ConfigurationId, request.SelectionId,
            request.FrequencySource, request.SourceRepresentationId));
        Assert.Throws<InvalidDataException>(() => Fd5HarmonicFitDiagnosticsVerifier.Validate(
            row with { ConditionNumber = row.ConditionNumber + 1 }, values, ["1/8"],
            request.ConfigurationId, request.SelectionId, request.FrequencySource,
            request.SourceRepresentationId));
        Assert.Throws<InvalidDataException>(() => Fd5HarmonicFitDiagnosticsVerifier.Validate(
            row with { SourceSeriesSha256 = new string('0', 64) }, values, ["1/8"],
            request.ConfigurationId, request.SelectionId, request.FrequencySource,
            request.SourceRepresentationId));

        double[] alteredSingularValues = JsonSerializer.Deserialize<double[]>(row.SingularValuesJson!)!;
        alteredSingularValues[0] *= 1.01;
        double maximum = alteredSingularValues.Max();
        double minimum = alteredSingularValues.Min();
        double rankTolerance = Math.Max(values.Length, alteredSingularValues.Length)
            * 2.2204460492503130808472633361816e-16 * maximum;
        Fd5FitDiagnosticEvidence alteredDiagnostics = row with
        {
            SingularValuesJson = JsonSerializer.Serialize(alteredSingularValues),
            MinimumSingularValue = minimum,
            MaximumSingularValue = maximum,
            RankTolerance = rankTolerance,
            NumericalRank = alteredSingularValues.Count(value => value > rankTolerance),
            ConditionNumber = maximum / minimum,
        };
        Assert.Throws<InvalidDataException>(() => Fd5HarmonicFitDiagnosticsVerifier.Validate(
            alteredDiagnostics, values, ["1/8"], request.ConfigurationId,
            request.SelectionId, request.FrequencySource, request.SourceRepresentationId));
    }

    private static SampledSeries CreateSeries(IReadOnlyList<double> values) =>
        new(values, TimeAxis.CreateUniform(values.Count, 1, "observation"), "unit");

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Aetherion", "research", "fd5", "results-fd5-2-r1", "analysis_manifest.v1.json")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root containing the FD5.2 R1 package.");
    }

    private static Complex[] DirectDft(IReadOnlyList<double> samples)
    {
        Complex[] result = new Complex[samples.Count];
        for (int bin = 0; bin < samples.Count; bin++)
        {
            for (int index = 0; index < samples.Count; index++)
            {
                double angle = -2 * Math.PI * bin * index / samples.Count;
                result[bin] += samples[index] * new Complex(Math.Cos(angle), Math.Sin(angle));
            }
        }

        return result;
    }

    private static Fd5FitDiagnosticEvidence AsEvidence(Fd5FitDiagnosticsRow row) => new(
        row.FitId, row.ConfigurationId, row.SelectionId, row.FrequencySource, row.FrequencyListJson,
        row.SourceRepresentationId, row.SampleCount, row.ParameterCount, row.IncludeLinearTrend,
        row.IllConditioningPolicy, row.SingularValueRetention, row.DesignConvention, row.RankTolerance,
        row.NumericalRank, row.MinimumSingularValue, row.MaximumSingularValue, row.ConditionNumber,
        row.SingularValuesJson, row.SourceSeriesSha256, row.AttemptStatus, row.FailureStage, row.FailureCode);
}