using Aetherion.Analysis.Contracts;
using Aetherion.Analysis.TensorSpace;
using TensorSpace.Core.Data;
using TensorSpace.Core.Diagnostics;
using TensorSpace.Core.Execution;
using TensorSpace.SignalProcessing.Harmonic;

namespace Aetherion.UnitTests;

public sealed class TensorSpaceHarmonicRegressionAdapterTests
{
    private const double AbsoluteTolerance = 1e-7;
    private const double RelativeTolerance = 1e-10;

    private readonly TensorSpaceHarmonicRegressionAdapter adapter = new();

    [Fact]
    public void FitAndEvaluate_RecoversFixedFrequencyHarmonicAtMultipleFutureCoordinates()
    {
        const int sampleCount = 100;
        const double frequency = 0.05;
        const double intercept = 135.5;
        const double cosineCoefficient = 4.25;
        const double sineCoefficient = -1.75;
        double center = (sampleCount - 1) / 2d;
        double[] observations = Enumerable.Range(0, sampleCount)
            .Select(index => intercept
                + (cosineCoefficient * Math.Cos(2 * Math.PI * frequency * (index - center)))
                + (sineCoefficient * Math.Sin(2 * Math.PI * frequency * (index - center))))
            .ToArray();
        double[] coordinates = [sampleCount, sampleCount + 2, sampleCount + 4];

        HarmonicRegressionOutcome result = adapter.FitAndEvaluate(
            observations,
            coordinates,
            "USD/adjusted-close",
            Options(frequency, includeLinearTrend: false),
            CancellationToken.None);

        Assert.True(result.IsFitSuccessful, result.ErrorMessage);
        HarmonicRegressionFitMetadata metadata = Assert.IsType<HarmonicRegressionFitMetadata>(result.FitMetadata);
        Assert.Equal(sampleCount, metadata.SampleCount);
        Assert.Equal(3, metadata.ParameterCount);
        Assert.Equal(metadata.ParameterCount, metadata.NumericalRank);
        Assert.Equal("sample", metadata.SampleIntervalUnit);
        Assert.Equal("1.0.0", metadata.Engine.PackageVersion);
        Assert.Equal("tensorspace.signal-processing.fixed-frequency-harmonic-fit", metadata.Engine.AlgorithmIdentifier);
        Assert.Equal(coordinates.Length, result.Evaluations.Length);
        for (int index = 0; index < coordinates.Length; index++)
        {
            double expected = intercept
                + (cosineCoefficient * Math.Cos(2 * Math.PI * frequency * (coordinates[index] - center)))
                + (sineCoefficient * Math.Sin(2 * Math.PI * frequency * (coordinates[index] - center)));
            AssertClose(expected, Assert.IsType<double>(result.Evaluations[index].Value));
            Assert.Contains(
                result.Evaluations[index].Diagnostics,
                diagnostic => diagnostic.Code == HarmonicModelErrorCodes.ExtrapolationEvaluated);
        }
    }

    [Fact]
    public void FitAndEvaluate_RecoversLinearTrendAndHarmonicComponent()
    {
        const int sampleCount = 120;
        const double frequency = 0.05;
        const double interceptAtCenter = 105.25;
        const double slope = 0.075;
        const double cosineCoefficient = 2.5;
        const double sineCoefficient = -0.625;
        double center = (sampleCount - 1) / 2d;
        double[] observations = Enumerable.Range(0, sampleCount)
            .Select(index => interceptAtCenter
                + (slope * (index - center))
                + (cosineCoefficient * Math.Cos(2 * Math.PI * frequency * (index - center)))
                + (sineCoefficient * Math.Sin(2 * Math.PI * frequency * (index - center))))
            .ToArray();
        double[] coordinates = [sampleCount, sampleCount + 2, sampleCount + 4];

        HarmonicRegressionOutcome result = adapter.FitAndEvaluate(
            observations,
            coordinates,
            "USD/adjusted-close",
            Options(frequency, includeLinearTrend: true),
            CancellationToken.None);

        Assert.True(result.IsFitSuccessful, result.ErrorMessage);
        Assert.Equal(4, Assert.IsType<HarmonicRegressionFitMetadata>(result.FitMetadata).ParameterCount);
        for (int index = 0; index < coordinates.Length; index++)
        {
            double expected = interceptAtCenter
                + (slope * (coordinates[index] - center))
                + (cosineCoefficient * Math.Cos(2 * Math.PI * frequency * (coordinates[index] - center)))
                + (sineCoefficient * Math.Sin(2 * Math.PI * frequency * (coordinates[index] - center)));
            AssertClose(expected, Assert.IsType<double>(result.Evaluations[index].Value));
        }
    }

    [Fact]
    public void FitAndEvaluate_EnablesExtrapolationOnlyThroughTheAdapterEvaluationPath()
    {
        const int sampleCount = 64;
        const double frequency = 7d / sampleCount;
        double[] observations = Enumerable.Range(0, sampleCount)
            .Select(index => 100 + (3 * Math.Cos(2 * Math.PI * frequency * index)))
            .ToArray();
        SampledSeries sampledSeries = new(
            observations,
            TimeAxis.CreateUniform(sampleCount, 1, TensorSpaceHarmonicRegressionAdapter.SampleIntervalUnit),
            "USD/adjusted-close");
        NumericResult<HarmonicFitResult> fit = new HarmonicRegressor().Fit(
            sampledSeries,
            new HarmonicFitOptions([frequency]),
            new NumericContext());
        Assert.True(fit.IsSuccess);
        HarmonicModelSnapshot model = fit.Value.ToModelSnapshot();
        NumericResult<HarmonicEvaluationResult> defaultEvaluation = new HarmonicModelEvaluator().EvaluateMany(
            model,
            [sampleCount],
            new NumericContext());

        HarmonicRegressionOutcome adapterEvaluation = adapter.FitAndEvaluate(
            observations,
            [sampleCount],
            "USD/adjusted-close",
            Options(frequency, includeLinearTrend: false),
            CancellationToken.None);

        Assert.False(defaultEvaluation.IsSuccess);
        Assert.Equal(HarmonicModelErrorCodes.ExtrapolationNotAllowed, defaultEvaluation.ErrorCode);
        Assert.True(adapterEvaluation.IsFitSuccessful, adapterEvaluation.ErrorMessage);
        Assert.True(Assert.Single(adapterEvaluation.Evaluations).IsSuccess);
        Assert.Contains(
            Assert.Single(adapterEvaluation.Evaluations).Diagnostics,
            diagnostic => diagnostic.Code == HarmonicModelErrorCodes.ExtrapolationEvaluated);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.1)]
    [InlineData(0.5)]
    [InlineData(0.75)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void HarmonicRegressionOptions_RejectsInvalidFrequency(double frequency)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Options(frequency, includeLinearTrend: true));
    }

    [Fact]
    public void FitAndEvaluate_MapsRankDeficiencyToNumericalFailure()
    {
        const int sampleCount = 64;
        double[] observations = Enumerable.Repeat(100d, sampleCount).ToArray();

        HarmonicRegressionOutcome result = adapter.FitAndEvaluate(
            observations,
            [sampleCount],
            "USD/adjusted-close",
            Options(1e-300, includeLinearTrend: false),
            CancellationToken.None);

        Assert.False(result.IsFitSuccessful);
        Assert.Equal(HarmonicRegressionFailureKind.NumericalFailure, result.FailureKind);
        Assert.Empty(result.Evaluations);
        Assert.NotEmpty(result.ErrorCode!);
    }

    [Fact]
    public void FitAndEvaluate_RejectsNonFiniteTrainingInputAndPropagatesCancellation()
    {
        HarmonicRegressionOutcome invalid = adapter.FitAndEvaluate(
            [100, double.PositiveInfinity, 101, 102],
            [4],
            "USD/adjusted-close",
            Options(0.05, includeLinearTrend: true),
            CancellationToken.None);
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        Assert.False(invalid.IsFitSuccessful);
        Assert.Equal(HarmonicRegressionFailureKind.InvalidInput, invalid.FailureKind);
        Assert.Equal("aetherion.analysis.harmonic.non_finite_input", invalid.ErrorCode);
        Assert.Throws<OperationCanceledException>(() => adapter.FitAndEvaluate(
            [100, 101, 102, 103],
            [4],
            "USD/adjusted-close",
            Options(0.05, includeLinearTrend: true),
            cancellation.Token));
    }

    private static HarmonicRegressionOptions Options(double frequency, bool includeLinearTrend) =>
        new(
            frequency,
            includeLinearTrend,
            maximumConditionNumber: 10_000_000,
            relativeTolerance: 1e-8,
            absoluteTolerance: 1e-10);

    private static void AssertClose(double expected, double actual)
    {
        double allowedError = AbsoluteTolerance + (RelativeTolerance * Math.Abs(expected));
        Assert.True(Math.Abs(expected - actual) <= allowedError, $"Expected {expected:R}, received {actual:R}; allowed error {allowedError:R}.");
    }
}