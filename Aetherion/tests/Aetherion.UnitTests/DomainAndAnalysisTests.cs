using Aetherion.Analysis.TensorSpace;
using Aetherion.Domain.Entities;
using Aetherion.Domain.Research;
using TensorSpace.Core.Execution;
using TensorSpace.SignalProcessing.Harmonic;

namespace Aetherion.UnitTests;

public sealed class DomainAndAnalysisTests
{
    [Fact]
    public void InstrumentCtor_BlankSymbol_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new Instrument("SPY.US", " ", "NYSEARCA", "USD"));
    }

    [Fact]
    public void ForecastHorizonCtor_ZeroTradingDays_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ForecastHorizon(0));
    }

    [Fact]
    public void TensorSpaceHarmonicSignalEvaluator_WithInterceptOnlyModel_ReturnsConstantValues()
    {
        var parameters = new HarmonicModelParameters(
            trainingSampleCount: 5,
            centerSampleIndex: 2,
            sampleInterval: 1,
            sampleIntervalUnit: "day",
            valueUnit: "usd",
            interceptAtCenter: 123.45,
            linearTrendSlopePerSample: null,
            harmonics: Array.Empty<HarmonicModelComponent>());

        var model = new HarmonicModelSnapshot(HarmonicModelDescriptor.Current, parameters);
        var evaluator = new TensorSpaceHarmonicSignalEvaluator();

        var result = evaluator.EvaluateMany(model, new[] { 0d, 2d, 4d }, new NumericContext());

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.Values.Length);
        Assert.All(result.Value.Values, value => Assert.Equal(123.45, value, precision: 8));
    }
}