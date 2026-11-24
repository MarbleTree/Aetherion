using Aetherion.Analysis.Contracts;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Models;

namespace Aetherion.ResearchTests;

public sealed class TensorSpaceHarmonicForecastModelTests
{
    private static readonly Instrument Instrument = new("US:NYSE:TEST", "TEST", "NYSE", "USD");

    [Fact]
    public async Task ForecastAsync_ConstantSeriesProducesStablePositivePredictions()
    {
        ForecastModelRequest request = CreateRequest(60, _ => 125.25m, [1, 3, 5]);

        ForecastModelResult result = await new TensorSpaceHarmonicForecastModel().ForecastAsync(request, CancellationToken.None);

        Assert.All(result.Forecasts, forecast =>
        {
            Assert.Equal(ForecastStatus.Success, forecast.Status);
            Assert.InRange(forecast.PredictedAdjustedClose!.Value, 125.249999m, 125.250001m);
        });
    }

    [Fact]
    public async Task ForecastAsync_InsufficientHistoryReturnsFailureForEveryTargetWithoutFitting()
    {
        ForecastModelRequest request = CreateRequest(59, index => 100m + index, [1, 3, 5]);
        RecordingAdapter adapter = new();

        ForecastModelResult result = await new TensorSpaceHarmonicForecastModel(adapter).ForecastAsync(request, CancellationToken.None);

        Assert.Empty(adapter.ObservedValues);
        Assert.Equal(3, result.Forecasts.Length);
        Assert.All(result.Forecasts, forecast =>
        {
            Assert.Equal(ForecastStatus.InsufficientHistory, forecast.Status);
            Assert.Null(forecast.PredictedAdjustedClose);
            Assert.Contains(forecast.Diagnostics, diagnostic => diagnostic.Code == "tensorspace.harmonic.insufficient_history");
        });
    }

    [Fact]
    public async Task ForecastAsync_RequiresExactTrainingSessionSequence()
    {
        ForecastModelRequest withoutSequence = CreateRequest(60, index => 100m + index, [1], includeSequence: false);
        ForecastModelRequest mismatchedSequence = CreateRequest(
            60,
            index => 100m + index,
            [1],
            expectedSessions: sessions => [sessions[0].AddDays(-1), .. sessions]);
        TensorSpaceHarmonicForecastModel model = new(new RecordingAdapter());

        ForecastModelResult missing = await model.ForecastAsync(withoutSequence, CancellationToken.None);
        ForecastModelResult mismatched = await model.ForecastAsync(mismatchedSequence, CancellationToken.None);

        Assert.All(missing.Forecasts, forecast => Assert.Equal(ForecastStatus.InvalidInput, forecast.Status));
        Assert.Contains(Assert.Single(missing.Forecasts).Diagnostics, diagnostic => diagnostic.Code == "tensorspace.harmonic.session_sequence_required");
        Assert.All(mismatched.Forecasts, forecast => Assert.Equal(ForecastStatus.InvalidInput, forecast.Status));
        Assert.Contains(Assert.Single(mismatched.Forecasts).Diagnostics, diagnostic => diagnostic.Code == "tensorspace.harmonic.non_contiguous_sessions");
    }

    [Fact]
    public async Task ForecastAsync_PreservesSuccessfulHorizonsWhenAnotherEvaluationFails()
    {
        ForecastModelRequest request = CreateRequest(60, index => 100m + index, [1, 3, 5]);
        RecordingAdapter adapter = new(
            HarmonicEvaluationOutcome.Success(111.25),
            HarmonicEvaluationOutcome.Failure("aetherion.analysis.harmonic.non_finite_output", "Synthetic non-finite numerical evaluation."),
            HarmonicEvaluationOutcome.Success(115.75));

        ForecastModelResult result = await new TensorSpaceHarmonicForecastModel(adapter).ForecastAsync(request, CancellationToken.None);

        Assert.Equal(new[] { ForecastStatus.Success, ForecastStatus.NumericalFailure, ForecastStatus.Success }, result.Forecasts.Select(forecast => forecast.Status));
        Assert.Equal(111.25m, result.Forecasts[0].PredictedAdjustedClose);
        Assert.Null(result.Forecasts[1].PredictedAdjustedClose);
        Assert.Contains(result.Forecasts[1].Diagnostics, diagnostic => diagnostic.Code == "tensorspace.harmonic.evaluation.aetherion.analysis.harmonic.non_finite_output");
        Assert.Equal(115.75m, result.Forecasts[2].PredictedAdjustedClose);
        Assert.Equal(new[] { 59d + 1, 59d + 3, 59d + 5 }, adapter.EvaluationCoordinates);
    }

    [Fact]
    public async Task ForecastAsync_ConvertsRepresentablePricesWithoutDisplayRounding()
    {
        const double smallestPositiveScalePrice = 1e-28;
        ForecastModelRequest request = CreateRequest(60, index => 100m + index, [1, 3, 5]);
        RecordingAdapter adapter = new(
            HarmonicEvaluationOutcome.Success(smallestPositiveScalePrice),
            HarmonicEvaluationOutcome.Success(123.456789),
            HarmonicEvaluationOutcome.Success(1e20));

        ForecastModelResult result = await new TensorSpaceHarmonicForecastModel(adapter).ForecastAsync(request, CancellationToken.None);

        Assert.All(result.Forecasts, forecast => Assert.Equal(ForecastStatus.Success, forecast.Status));
        Assert.Equal(0.0000000000000000000000000001m, result.Forecasts[0].PredictedAdjustedClose);
        Assert.Equal(123.456789m, result.Forecasts[1].PredictedAdjustedClose);
        Assert.Equal(100000000000000000000m, result.Forecasts[2].PredictedAdjustedClose);
    }

    [Theory]
    [InlineData(-1d, "tensorspace.harmonic.nonpositive_prediction")]
    [InlineData(0d, "tensorspace.harmonic.nonpositive_prediction")]
    [InlineData(1e-300, "tensorspace.harmonic.decimal_underflow")]
    [InlineData(1e30, "tensorspace.harmonic.decimal_overflow")]
    public async Task ForecastAsync_RejectsUnrepresentableOrNonpositivePrices(double value, string expectedCode)
    {
        ForecastModelRequest request = CreateRequest(60, index => 100m + index, [1]);
        RecordingAdapter adapter = new(HarmonicEvaluationOutcome.Success(value));

        ForecastHorizonResult forecast = Assert.Single((await new TensorSpaceHarmonicForecastModel(adapter)
            .ForecastAsync(request, CancellationToken.None)).Forecasts);

        Assert.Equal(ForecastStatus.NumericalFailure, forecast.Status);
        Assert.Null(forecast.PredictedAdjustedClose);
        Assert.Contains(forecast.Diagnostics, diagnostic => diagnostic.Code == expectedCode);
    }

    [Fact]
    public async Task ForecastAsync_PropagatesAdapterFitFailureToEveryRequestedHorizon()
    {
        ForecastModelRequest request = CreateRequest(60, index => 100m + index, [1, 3, 5]);
        RecordingAdapter adapter = new()
        {
            FitFailure = HarmonicRegressionOutcome.FitFailure(
                HarmonicRegressionFailureKind.NumericalFailure,
                "tensorspace.fit.unusable",
                "Synthetic fit failure.")
        };

        ForecastModelResult result = await new TensorSpaceHarmonicForecastModel(adapter).ForecastAsync(request, CancellationToken.None);

        Assert.All(result.Forecasts, forecast =>
        {
            Assert.Equal(ForecastStatus.NumericalFailure, forecast.Status);
            Assert.Null(forecast.PredictedAdjustedClose);
            Assert.Contains(forecast.Diagnostics, diagnostic => diagnostic.Code == "tensorspace.harmonic.fit.tensorspace.fit.unusable");
        });
    }

    [Fact]
    public async Task ForecastAsync_IsDeterministicAndUsesTheConfiguredTrainingSeries()
    {
        decimal precisePrice = 123.4567890123456789012345678m;
        ForecastModelRequest request = CreateRequest(60, index => index == 59 ? precisePrice : 100m + index, [1, 3]);
        RecordingAdapter adapter = new(
            HarmonicEvaluationOutcome.Success(127.123456789),
            HarmonicEvaluationOutcome.Success(128.123456789));
        TensorSpaceHarmonicForecastModel model = new(adapter);

        ForecastModelResult first = await model.ForecastAsync(request, CancellationToken.None);
        ForecastModelResult repeated = await model.ForecastAsync(request, CancellationToken.None);

        Assert.Equal(
            first.Forecasts.Select(forecast => (forecast.Horizon, forecast.TargetSession, forecast.Status, forecast.PredictedAdjustedClose)),
            repeated.Forecasts.Select(forecast => (forecast.Horizon, forecast.TargetSession, forecast.Status, forecast.PredictedAdjustedClose)));
        Assert.Equal(
            first.Forecasts.SelectMany(forecast => forecast.Diagnostics).Select(diagnostic => (diagnostic.Code, diagnostic.Message)),
            repeated.Forecasts.SelectMany(forecast => forecast.Diagnostics).Select(diagnostic => (diagnostic.Code, diagnostic.Message)));
        Assert.Equal((double)precisePrice, adapter.ObservedValues[^1]);
        Assert.Equal("tensorspace.harmonic", model.Identity.ModelIdentifier);
        Assert.Equal("1.0", model.Identity.ModelVersion);
        Assert.Contains("\"packageVersion\":\"1.0.0\"", model.Identity.ImplementationMetadata!.CanonicalJson, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ForecastAsync_PropagatesCancellationBeforeExecution()
    {
        ForecastModelRequest request = CreateRequest(60, index => 100m + index, [1]);
        RecordingAdapter adapter = new();
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await new TensorSpaceHarmonicForecastModel(adapter).ForecastAsync(request, cancellation.Token));
        Assert.Empty(adapter.ObservedValues);
    }

    [Fact]
    public void Configuration_RejectsUnknownDuplicateAndInvalidProperties()
    {
        string defaults = TensorSpaceHarmonicForecastConfiguration.Default.ToCanonicalConfiguration().CanonicalJson;
        string invalidFrequency = defaults.Replace("\"frequencyCyclesPerSession\":0.05", "\"frequencyCyclesPerSession\":0.5", StringComparison.Ordinal);

        Assert.Throws<ArgumentException>(() => TensorSpaceHarmonicForecastConfiguration.Parse(new CanonicalJsonConfiguration("{\"unexpected\":1}")));
        Assert.Throws<ArgumentException>(() => new CanonicalJsonConfiguration("{\"frequencyCyclesPerSession\":0.05,\"frequencyCyclesPerSession\":0.1}"));
        Assert.Throws<ArgumentOutOfRangeException>(() => TensorSpaceHarmonicForecastConfiguration.Parse(new CanonicalJsonConfiguration(invalidFrequency)));
    }

    private static ForecastModelRequest CreateRequest(
        int observationCount,
        Func<int, decimal> priceAt,
        int[] horizons,
        bool includeSequence = true,
        Func<DateOnly[], DateOnly[]>? expectedSessions = null)
    {
        DateOnly start = new(2025, 1, 6);
        DateOnly[] sessions = Enumerable.Range(0, observationCount)
            .Select(index => start.AddDays(index))
            .ToArray();
        ForecastTrainingObservation[] observations = sessions
            .Select((session, index) => new ForecastTrainingObservation(CreateBar(session, priceAt(index)), AvailabilityAt(session)))
            .ToArray();
        DateOnly origin = sessions[^1];
        ForecastTarget[] targets = horizons
            .Select(horizon => new ForecastTarget(new ForecastHorizon(horizon), origin.AddDays(horizon)))
            .ToArray();
        TrainingSessionSequence? sequence = includeSequence
            ? new TrainingSessionSequence("test.exchange", "calendar-v1", expectedSessions?.Invoke(sessions) ?? sessions)
            : null;

        return new ForecastModelRequest(
            Instrument,
            origin,
            AvailabilityAt(origin),
            observations,
            targets,
            TensorSpaceHarmonicForecastConfiguration.Default.ToCanonicalConfiguration(),
            trainingSessionSequence: sequence);
    }

    private static MarketBar CreateBar(DateOnly session, decimal price)
    {
        DateTimeOffset availableAtUtc = AvailabilityAt(session);
        MarketDataProvenance provenance = new("synthetic", availableAtUtc, PriceAdjustmentPolicy.Raw, dataAvailableAtUtc: availableAtUtc);
        return new MarketBar(Instrument, session, price, price, price, price, price, price, PriceAdjustmentPolicy.Raw, provenance);
    }

    private static DateTimeOffset AvailabilityAt(DateOnly session) =>
        new(session.Year, session.Month, session.Day, 22, 0, 0, TimeSpan.Zero);

    private sealed class RecordingAdapter(params HarmonicEvaluationOutcome[] evaluations) : IHarmonicRegressionAdapter
    {
        private static readonly HarmonicRegressionEngineMetadata Engine = new("test.harmonic", "1.0", "1.0.0", "1", "1");

        public HarmonicRegressionOutcome? FitFailure { get; init; }

        public double[] ObservedValues { get; private set; } = [];

        public double[] EvaluationCoordinates { get; private set; } = [];

        public HarmonicRegressionOutcome FitAndEvaluate(
            IReadOnlyList<double> observations,
            IReadOnlyList<double> evaluationCoordinates,
            string valueUnit,
            HarmonicRegressionOptions options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ObservedValues = observations.ToArray();
            EvaluationCoordinates = evaluationCoordinates.ToArray();
            if (FitFailure is not null)
            {
                return FitFailure;
            }

            HarmonicRegressionFitMetadata metadata = new(
                Engine,
                observations.Count,
                4,
                4,
                1e-8,
                1.5,
                1,
                "sample",
                "test-solver",
                "1.0");
            HarmonicEvaluationOutcome[] results = evaluations.Length == 0
                ? evaluationCoordinates.Select(_ => HarmonicEvaluationOutcome.Success(120)).ToArray()
                : evaluations;
            if (results.Length != evaluationCoordinates.Count)
            {
                throw new InvalidOperationException("Test adapter output count must match evaluation coordinates.");
            }

            return HarmonicRegressionOutcome.FitSuccess(metadata, results);
        }
    }
}