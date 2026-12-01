using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using Aetherion.Analysis.TensorSpace;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using TensorSpace.Core.Data;
using TensorSpace.Core.Diagnostics;
using TensorSpace.Core.Execution;
using TensorSpace.SignalProcessing.Analysis.Statistics;
using TensorSpace.SignalProcessing.Smoothing;

namespace Aetherion.UnitTests;

public sealed class TensorSpaceSignalTransformationAdapterTests
{
    [Fact]
    public void Configuration_ProvidesIdentityAndVersionedTrailingWindowsWithDistinctIdentity()
    {
        SignalTransformationConfiguration identity = SignalTransformationConfiguration.Identity;
        Assert.Equal(SignalTransformationConfiguration.CurrentSchemaIdentifier, identity.ConfigurationSchemaIdentifier);
        Assert.Equal("1.0", identity.ConfigurationSchemaVersion);
        Assert.Equal("tensorspace.signal.identity", identity.AlgorithmIdentifier);
        Assert.Null(identity.WindowSize);
        Assert.Equal("{}", identity.EffectiveOptions);

        foreach (int windowSize in new[] { 1, 2, 3, 5, 7 })
        {
            SignalTransformationConfiguration sma = SignalTransformationConfiguration.TrailingSimpleMovingAverage(windowSize);
            Assert.Equal("tensorspace.signal.smoothing.simple-moving-average.trailing", sma.AlgorithmIdentifier);
            Assert.Equal(windowSize, sma.WindowSize);
            Assert.Equal($"{{\"windowSize\":{windowSize}}}", sma.EffectiveOptions);
            Assert.NotEqual(identity.ConfigurationIdentity, sma.ConfigurationIdentity);
        }

        Assert.NotEqual(
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(1).AlgorithmIdentifier,
            identity.AlgorithmIdentifier);
        Assert.NotEqual(
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(1).ConfigurationIdentity,
            identity.ConfigurationIdentity);
    }

    [Fact]
    public void Configuration_RejectsUnsupportedMethodsContradictoryOptionsAndInvalidWindows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SignalTransformationConfiguration((SignalTransformationMethod)9));
        Assert.Throws<ArgumentException>(() => new SignalTransformationConfiguration(SignalTransformationMethod.Identity, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SignalTransformationConfiguration(SignalTransformationMethod.TrailingSimpleMovingAverage));
        Assert.Throws<ArgumentOutOfRangeException>(() => SignalTransformationConfiguration.TrailingSimpleMovingAverage(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SignalTransformationConfiguration.TrailingSimpleMovingAverage(-2));
        Assert.Throws<ArgumentOutOfRangeException>(() => SignalTransformationConfiguration.Identity.RequiredWarmupObservationCount((ObservationWindowPolicy)9));
    }

    [Fact]
    public void EffectiveSignalIdentity_IsVersionedConfigurationSpecificAndIndependentOfInput()
    {
        SignalTransformationConfiguration identity = SignalTransformationConfiguration.Identity;
        EffectiveSignalIdentity identityDomain = identity.CreateEffectiveSignalIdentity();
        EffectiveSignalIdentity repeatedIdentityDomain = SignalTransformationConfiguration.Identity.CreateEffectiveSignalIdentity();
        Assert.Equal(identityDomain, repeatedIdentityDomain);
        Assert.Equal(EffectiveSignalIdentity.CurrentSchemaIdentifier, identityDomain.SchemaIdentifier);
        Assert.Equal(EffectiveSignalIdentity.CurrentSchemaVersion, identityDomain.SchemaVersion);
        Assert.Equal(identity.SignalDomainIdentifier, identityDomain.DomainFamilyIdentifier);
        Assert.Equal(identity.ConfigurationIdentity, identityDomain.TransformationConfigurationIdentity);

        string[] effectiveIdentities = new[] { 1, 2, 3, 5, 7 }
            .Select(window => SignalTransformationConfiguration.TrailingSimpleMovingAverage(window).CreateEffectiveSignalIdentity().Value)
            .ToArray();
        Assert.Equal(effectiveIdentities.Length, effectiveIdentities.Distinct(StringComparer.Ordinal).Count());
        Assert.DoesNotContain(identityDomain.Value, effectiveIdentities);
        SignalTransformationConfiguration sma2 = SignalTransformationConfiguration.TrailingSimpleMovingAverage(2);
        SignalTransformationConfiguration sma5 = SignalTransformationConfiguration.TrailingSimpleMovingAverage(5);
        Assert.Equal(sma2.SignalDomainIdentifier, sma5.SignalDomainIdentifier);
        Assert.NotEqual(sma2.CreateEffectiveSignalIdentity().Value, sma5.CreateEffectiveSignalIdentity().Value);

        ObservationDomainSeries shortInput = CreateSeries([1m, 2m, 3m]);
        ObservationDomainSeries longInput = CreateSeries([1m, 2m, 3m, 4m]);
        EffectiveSignalIdentity shortInputIdentity = RequireSuccess(Transform(shortInput, identity)).TransformedSignal.EffectiveSignalIdentity;
        EffectiveSignalIdentity longInputIdentity = RequireSuccess(Transform(longInput, identity)).TransformedSignal.EffectiveSignalIdentity;
        Assert.Equal(shortInputIdentity, longInputIdentity);
        Assert.NotEqual(shortInput.FittingValues.Length, longInput.FittingValues.Length);
    }

    [Fact]
    public void EffectiveResidualIdentity_IsDistinctAndIncludesItsOriginatingConfiguration()
    {
        SignalTransformationConfiguration sma2 = SignalTransformationConfiguration.TrailingSimpleMovingAverage(2);
        SignalTransformationConfiguration sma5 = SignalTransformationConfiguration.TrailingSimpleMovingAverage(5);
        EffectiveSignalIdentity sma2Signal = sma2.CreateEffectiveSignalIdentity();
        EffectiveSignalIdentity sma2Residual = sma2.CreateEffectiveResidualIdentity();
        EffectiveSignalIdentity sma5Residual = sma5.CreateEffectiveResidualIdentity();

        Assert.Equal(SignalTransformationConfiguration.EndpointResidualSignalDomainIdentifier, sma2Residual.DomainFamilyIdentifier);
        Assert.NotEqual(sma2Signal.DomainFamilyIdentifier, sma2Residual.DomainFamilyIdentifier);
        Assert.Equal(sma2.ConfigurationIdentity, sma2Residual.TransformationConfigurationIdentity);
        Assert.Equal(sma2Signal.Value, sma2Residual.OriginatingSignalIdentity);
        Assert.NotEqual(sma2Residual.Value, sma5Residual.Value);
        Assert.NotEqual(sma2.CreateEffectiveSignalIdentity().Value, sma2Residual.Value);
    }

    [Fact]
    public void Identity_PreservesNumericalRepresentationAndCreatesZeroResidual()
    {
        decimal[] originalValues = [100.125m, 100.25m, 100.375m];
        ObservationDomainSeries source = CreateSeries(originalValues);
        double[] expected = originalValues.Select(decimal.ToDouble).ToArray();

        SignalTransformationResult result = RequireSuccess(Transform(source, SignalTransformationConfiguration.Identity));

        Assert.Equal(expected, result.TransformedSignal.Values.ToArray());
        Assert.All(result.ResidualSignal.Values, residual => Assert.Equal(0d, residual));
        Assert.Equal(SignalTransformationConfiguration.IdentitySignalDomainIdentifier, result.TransformedSignal.SignalDomainIdentifier);
        Assert.Equal(SignalTransformationConfiguration.EndpointResidualSignalDomainIdentifier, result.ResidualSignal.SignalDomainIdentifier);
        Assert.Equal(SignalTransformationConfiguration.Identity.ConfigurationIdentity, result.TransformedSignal.EffectiveSignalIdentity.TransformationConfigurationIdentity);
        Assert.Equal(result.TransformedSignal.EffectiveSignalIdentity.Value, result.ResidualSignal.EffectiveSignalIdentity.OriginatingSignalIdentity);
        Assert.NotEqual(result.TransformedSignal.EffectiveSignalIdentity.Value, result.ResidualSignal.EffectiveSignalIdentity.Value);
        Assert.Equal("USD/normalized-adjusted-close", result.TransformedSignal.NumericalUnit);
        Assert.Equal(new[] { 0, 1, 2 }, result.TransformedSignal.LocalNumericalIndices.ToArray());
        Assert.Equal(new[] { 0, 1, 2 }, result.TransformedSignal.OriginalFittingRelativeCoordinates.ToArray());
        Assert.Equal(source.FittingValues.ToArray(), result.OriginalSeries.FittingValues.ToArray());
        Assert.Empty(result.OmittedFittingPrefixMappings);
        Assert.Equal(source.ProspectiveTargets.ToArray(), result.ProspectiveTargets.ToArray());
        Assert.Equal("input-sample", result.Metadata.EndpointAlignmentConvention);
        Assert.Equal(0, result.Metadata.OutputToInputIndexOffset);
        Assert.True(result.Metadata.IsCausal);
    }

    [Fact]
    public void TrailingSma_MatchesIndependentConstantRampAlternatingSpikeAndFractionalFixtures()
    {
        AssertSamples([4m, 4m, 4m, 4m, 4m], 3, [4d, 4d, 4d], [0d, 0d, 0d]);
        AssertSamples([1m, 3m, 5m, 7m, 9m], 3, [3d, 5d, 7d], [2d, 2d, 2d]);
        AssertSamples([9m, 7m, 5m, 3m, 1m], 3, [7d, 5d, 3d], [-2d, -2d, -2d]);
        AssertSamples([1m, 9m, 1m, 9m, 1m], 2, [5d, 5d, 5d, 5d], [4d, -4d, 4d, -4d]);
        AssertSamples([1m, 1m, 13m, 1m, 1m], 3, [5d, 5d, 5d], [8d, -4d, -4d]);

        SignalTransformationResult fractional = RequireSuccess(Transform(
            CreateSeries([0.1m, 0.2m, 0.3m]),
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(3)));
        Assert.Equal(0.2d, fractional.TransformedSignal.Values[0], 15);
        Assert.Equal(decimal.ToDouble(0.3m) - 0.2d, fractional.ResidualSignal.Values[0]);
    }

    [Fact]
    public void TrailingSmaResidualsAreTheTensorSpaceEndpointAlignedDoubleResiduals()
    {
        ObservationDomainSeries source = CreateSeries([1.25m, 2.5m, 5.75m, 8.125m]);
        SignalTransformationResult result = RequireSuccess(Transform(
            source,
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(2)));

        Assert.Equal(
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(2).CreateEffectiveSignalIdentity(),
            result.TransformedSignal.EffectiveSignalIdentity);
        Assert.Equal(
            result.TransformedSignal.EffectiveSignalIdentity.Value,
            result.ResidualSignal.EffectiveSignalIdentity.OriginatingSignalIdentity);
        for (int outputIndex = 0; outputIndex < result.TransformedSignal.Count; outputIndex++)
        {
            int fittingCoordinate = result.TransformedSignal.OriginalFittingRelativeCoordinates[outputIndex];
            double endpoint = decimal.ToDouble(source.FittingValues[fittingCoordinate]);
            Assert.Equal(endpoint - result.TransformedSignal.Values[outputIndex], result.ResidualSignal.Values[outputIndex]);
            Assert.Equal(result.TransformedSignal.SourceMappings[outputIndex], result.ResidualSignal.SourceMappings[outputIndex]);
        }
    }

    [Theory]
    [InlineData(63)]
    [InlineData(126)]
    [InlineData(252)]
    public void RollingWindow_PreservesExactFitCountDatesAndCoordinatesForEveryConfiguration(int fittingCount)
    {
        foreach (SignalTransformationConfiguration configuration in Configurations())
        {
            int warmupCount = configuration.RequiredWarmupObservationCount(ObservationWindowPolicy.RollingObservationCount);
            decimal[] warmup = Enumerable.Range(1, warmupCount).Select(index => (decimal)index).ToArray();
            decimal[] fitting = Enumerable.Range(warmupCount + 1, fittingCount).Select(index => (decimal)index).ToArray();
            ObservationDomainSeries source = CreateSeries(
                fitting,
                ObservationWindowPolicy.RollingObservationCount,
                warmup);

            SignalTransformationResult result = RequireSuccess(Transform(source, configuration));

            Assert.Equal(fittingCount, result.TransformedSignal.Count);
            Assert.Equal(warmupCount, result.Metadata.ExternalWarmupObservationCount);
            Assert.Equal(Enumerable.Range(0, fittingCount), result.TransformedSignal.OriginalFittingRelativeCoordinates);
            Assert.Equal(source.FittingMappings.ToArray(), result.TransformedSignal.SourceMappings.ToArray());
            Assert.Equal(source.FittingMappings.Select(item => item.OriginalSessionDate), result.TransformedSignal.SourceMappings.Select(item => item.OriginalSessionDate));
            Assert.Equal(source.FittingValues.ToArray(), result.OriginalSeries.FittingValues.ToArray());
            Assert.Empty(result.OmittedFittingPrefixMappings);
            Assert.Equal(source.ProspectiveTargets.ToArray(), result.ProspectiveTargets.ToArray());

            if (configuration.Method == SignalTransformationMethod.TrailingSimpleMovingAverage)
            {
                int windowSize = configuration.WindowSize!.Value;
                double expectedFirst = Enumerable.Range(1, windowSize).Average();
                Assert.Equal(expectedFirst, result.TransformedSignal.Values[0]);
                Assert.Equal(windowSize - 1, result.Metadata.OutputToInputIndexOffset);
                Assert.Equal((windowSize - 1) / 2d, result.Metadata.TheoreticalGroupDelaySamples);
                Assert.Equal((double)fitting[^1] - (windowSize - 1) / 2d, result.TransformedSignal.Values[^1], 10);
            }
            else
            {
                Assert.Equal((double)fitting[^1], result.TransformedSignal.Values[^1]);
                Assert.Equal((double)fitting[0], result.TransformedSignal.Values[0]);
                Assert.Equal(0, result.Metadata.OutputToInputIndexOffset);
                Assert.Equal(0d, result.Metadata.TheoreticalGroupDelaySamples);
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(9)]
    public void ExpandingHistory_UsesZeroExternalWarmupAndRetainsOmittedPrefixMapping(int windowSize)
    {
        const int fittingCount = 9;
        decimal[] fitting = Enumerable.Range(1, fittingCount).Select(index => (decimal)index).ToArray();
        ObservationDomainSeries source = CreateSeries(fitting, ObservationWindowPolicy.ExpandingHistory);
        SignalTransformationConfiguration configuration = windowSize == 0
            ? SignalTransformationConfiguration.Identity
            : SignalTransformationConfiguration.TrailingSimpleMovingAverage(windowSize);

        SignalTransformationResult result = RequireSuccess(Transform(source, configuration));

        Assert.Empty(source.WarmupValues);
        int expectedOffset = configuration.Method == SignalTransformationMethod.Identity ? 0 : windowSize - 1;
        Assert.Equal(fittingCount - expectedOffset, result.TransformedSignal.Count);
        Assert.Equal(Enumerable.Range(expectedOffset, fittingCount - expectedOffset), result.TransformedSignal.OriginalFittingRelativeCoordinates);
        Assert.Equal(Enumerable.Range(0, expectedOffset), result.OmittedFittingPrefixCoordinates);
        Assert.Equal(source.FittingMappings.Take(expectedOffset).ToArray(), result.OmittedFittingPrefixMappings.ToArray());
        Assert.Equal(source.FittingMappings.Skip(expectedOffset).ToArray(), result.TransformedSignal.SourceMappings.ToArray());
        Assert.Equal(Enumerable.Range(0, result.TransformedSignal.Count), result.TransformedSignal.LocalNumericalIndices);
        Assert.Equal(source.ProspectiveTargets.ToArray(), result.ProspectiveTargets.ToArray());
        Assert.Equal(fittingCount - expectedOffset, result.Metadata.OutputObservationCount);
        Assert.Equal(expectedOffset, result.Metadata.FirstValidInputIndex);
        Assert.Equal(fittingCount - 1, result.Metadata.LastValidInputIndex);
    }

    [Fact]
    public void ExpandingHistory_SmaWindowEqualToInputProducesOneOutputAtLastOriginalCoordinate()
    {
        ObservationDomainSeries source = CreateSeries([1m, 2m, 3m, 4m]);
        SignalTransformationResult result = RequireSuccess(Transform(
            source,
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(4)));

        Assert.Single(result.TransformedSignal.Values);
        Assert.Equal(2.5d, result.TransformedSignal.Values[0]);
        Assert.Equal(new[] { 3 }, result.TransformedSignal.OriginalFittingRelativeCoordinates.ToArray());
        Assert.Equal(new[] { 0, 1, 2 }, result.OmittedFittingPrefixCoordinates.ToArray());
    }

    [Fact]
    public void ExpandingHistory_SmaWindowLargerThanInputFailsWithStableTensorSpaceCodeAndNoResult()
    {
        ObservationDomainSeries source = CreateSeries([1m, 2m, 3m]);
        SignalTransformationAdapterResult outcome = Transform(
            source,
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(4));

        Assert.False(outcome.Succeeded);
        Assert.Equal(SignalTransformationStatus.InsufficientHistory, outcome.Status);
        Assert.Null(outcome.Result);
        Assert.Equal(SmoothingErrorCodes.WindowExceedsInput, Assert.Single(outcome.Diagnostics).Code);
    }

    [Fact]
    public void RollingWarmupMismatchIsRejectedInsteadOfOverridden()
    {
        ObservationDomainSeries source = CreateSeries(
            [10m, 11m, 12m],
            ObservationWindowPolicy.RollingObservationCount,
            warmupValues: [9m]);
        SignalTransformationAdapterResult outcome = Transform(
            source,
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(3));

        Assert.False(outcome.Succeeded);
        Assert.Equal(SignalTransformationStatus.InvalidConfiguration, outcome.Status);
        Assert.Null(outcome.Result);
        Assert.Equal(
            "aetherion.a2.signal_transformation.warmup_configuration_mismatch",
            Assert.Single(outcome.Diagnostics).Code);
    }

    [Fact]
    public void TensorSpaceBudgetFailurePreservesStableCodeAndReturnsNoPartialSignal()
    {
        ObservationDomainSeries source = CreateSeries([1m, 2m, 3m, 4m, 5m]);
        NumericContext context = new(budget: new NumericBudget(1, 1, TimeSpan.FromMinutes(1)));
        SignalTransformationAdapterResult outcome = TensorSpaceSignalTransformationAdapter.Transform(
            source,
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(2),
            context);

        Assert.False(outcome.Succeeded);
        Assert.Equal(SignalTransformationStatus.ResourceBudgetFailure, outcome.Status);
        Assert.Null(outcome.Result);
        Assert.Equal(SmoothingErrorCodes.ResourceBudgetExceeded, Assert.Single(outcome.Diagnostics).Code);
    }

    [Fact]
    public void TensorSpaceTimeBudgetFailurePreservesStableCodeAndReturnsNoPartialSignal()
    {
        ObservationDomainSeries source = CreateSeries([1m, 2m, 3m, 4m, 5m]);
        NumericContext context = new(budget: new NumericBudget(50_000, 1, TimeSpan.FromTicks(1)));
        SignalTransformationAdapterResult outcome = TensorSpaceSignalTransformationAdapter.Transform(
            source,
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(2),
            context);

        Assert.False(outcome.Succeeded);
        Assert.Equal(SignalTransformationStatus.TimeBudgetFailure, outcome.Status);
        Assert.Null(outcome.Result);
        Assert.Equal(SmoothingErrorCodes.TimeBudgetExceeded, Assert.Single(outcome.Diagnostics).Code);
    }

    [Fact]
    public void TensorSpaceCancellationIsPropagatedWithoutPublishingPartialOutput()
    {
        ObservationDomainSeries source = CreateSeries([1m, 2m, 3m, 4m, 5m]);
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => TensorSpaceSignalTransformationAdapter.Transform(
            source,
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(2),
            new NumericContext(cancellationToken: cancellation.Token)));
    }

    [Fact]
    public void ApplicationCancellationIsLinkedBeforeInputConversion()
    {
        ObservationDomainSeries source = CreateSeries([1m, 2m, 3m, 4m]);
        using CancellationTokenSource applicationCancellation = new();
        using CancellationTokenSource contextCancellation = new();
        bool observedLinkedToken = false;

        OperationCanceledException exception = Assert.ThrowsAny<OperationCanceledException>(() =>
            TensorSpaceSignalTransformationAdapter.Transform(
                source,
                SignalTransformationConfiguration.Identity,
                new NumericContext(cancellationToken: contextCancellation.Token),
                applicationCancellation.Token,
                (checkpoint, effectiveToken) =>
                {
                    if (checkpoint == "input-conversion")
                    {
                        Assert.True(effectiveToken.CanBeCanceled);
                        Assert.NotEqual(applicationCancellation.Token, effectiveToken);
                        Assert.NotEqual(contextCancellation.Token, effectiveToken);
                        observedLinkedToken = true;
                        applicationCancellation.Cancel();
                    }
                }));

        Assert.True(observedLinkedToken);
        Assert.True(exception.CancellationToken.IsCancellationRequested);
    }

    [Fact]
    public void NumericContextCancellationIsObservedDuringInputConversion()
    {
        ObservationDomainSeries source = CreateSeries([1m, 2m, 3m, 4m]);
        using CancellationTokenSource contextCancellation = new();
        bool observedInputConversion = false;

        OperationCanceledException exception = Assert.ThrowsAny<OperationCanceledException>(() =>
            TensorSpaceSignalTransformationAdapter.Transform(
                source,
                SignalTransformationConfiguration.Identity,
                new NumericContext(cancellationToken: contextCancellation.Token),
                CancellationToken.None,
                (checkpoint, _) =>
                {
                    if (checkpoint == "input-conversion")
                    {
                        observedInputConversion = true;
                        contextCancellation.Cancel();
                    }
                }));

        Assert.True(observedInputConversion);
        Assert.True(exception.CancellationToken.IsCancellationRequested);
    }

    [Fact]
    public void CancellationDuringOutputMappingPreventsAdapterSuccess()
    {
        ObservationDomainSeries source = CreateSeries([1m, 2m, 3m, 4m]);
        using CancellationTokenSource applicationCancellation = new();
        bool observedOutputMapping = false;

        OperationCanceledException exception = Assert.ThrowsAny<OperationCanceledException>(() =>
            TensorSpaceSignalTransformationAdapter.Transform(
                source,
                SignalTransformationConfiguration.TrailingSimpleMovingAverage(2),
                new NumericContext(),
                applicationCancellation.Token,
                (checkpoint, _) =>
                {
                    if (checkpoint == "output-mapping")
                    {
                        observedOutputMapping = true;
                        applicationCancellation.Cancel();
                    }
                }));

        Assert.True(observedOutputMapping);
        Assert.True(exception.CancellationToken.IsCancellationRequested);
    }

    [Fact]
    public void CancellationImmediatelyBeforeAdapterPublicationPreventsSuccess()
    {
        ObservationDomainSeries source = CreateSeries([1m, 2m, 3m, 4m]);
        using CancellationTokenSource contextCancellation = new();
        bool observedPublicationCheckpoint = false;

        OperationCanceledException exception = Assert.ThrowsAny<OperationCanceledException>(() =>
            TensorSpaceSignalTransformationAdapter.Transform(
                source,
                SignalTransformationConfiguration.Identity,
                new NumericContext(cancellationToken: contextCancellation.Token),
                CancellationToken.None,
                (checkpoint, _) =>
                {
                    if (checkpoint == "before-success-publication")
                    {
                        observedPublicationCheckpoint = true;
                        contextCancellation.Cancel();
                    }
                }));

        Assert.True(observedPublicationCheckpoint);
        Assert.True(exception.CancellationToken.IsCancellationRequested);
    }

    [Fact]
    public void RepeatedExecutionIsDeterministicAndRetainsTensorSpaceDescriptorAndBudgets()
    {
        ObservationDomainSeries source = CreateSeries([1.125m, 2.25m, 3.5m, 4.875m, 6.25m]);
        SignalTransformationConfiguration configuration = SignalTransformationConfiguration.TrailingSimpleMovingAverage(3);
        NumericContext context = new(budget: new NumericBudget(50_000, 32, TimeSpan.FromSeconds(15)));

        SignalTransformationResult first = RequireSuccess(TensorSpaceSignalTransformationAdapter.Transform(source, configuration, context));
        SignalTransformationResult second = RequireSuccess(TensorSpaceSignalTransformationAdapter.Transform(source, configuration, context));

        Assert.Equal(first.TransformedSignal.Values.ToArray(), second.TransformedSignal.Values.ToArray());
        Assert.Equal(first.ResidualSignal.Values.ToArray(), second.ResidualSignal.Values.ToArray());
        Assert.Equal(first.TransformedSignal.SourceMappings.ToArray(), second.TransformedSignal.SourceMappings.ToArray());
        Assert.Equal(first.Metadata.ConfigurationIdentity, second.Metadata.ConfigurationIdentity);
        Assert.Equal(first.TransformedSignal.EffectiveSignalIdentity, second.TransformedSignal.EffectiveSignalIdentity);
        Assert.Equal(first.ResidualSignal.EffectiveSignalIdentity, second.ResidualSignal.EffectiveSignalIdentity);
        Assert.Equal("tensorspace.signal.smoothing.simple-moving-average.trailing", first.Metadata.AlgorithmDescriptor.Id);
        Assert.Equal(new Version(1, 0, 0), first.Metadata.AlgorithmDescriptor.Version);
        Assert.Equal("1.0", first.Metadata.OptionsSchemaVersion);
        Assert.Equal("1.0", first.Metadata.OutputSchemaVersion);
        Assert.Equal("{\"windowSize\":3}", first.Metadata.EffectiveOptions);
        Assert.Equal(5, first.Metadata.InputObservationCount);
        Assert.Equal(5, first.Metadata.TensorSpaceInputSampleCount);
        Assert.Equal(3, first.Metadata.OutputObservationCount);
        Assert.Equal(50_000, first.Metadata.MaximumWorkUnits);
        Assert.Equal(32, first.Metadata.MaximumMemoryMegabytes);
        Assert.Equal(TimeSpan.FromSeconds(15), first.Metadata.MaximumWallClockTime);
        Assert.Equal(1, first.Metadata.WorkEstimateVersion);
        Assert.Equal(1, first.Metadata.MemoryEstimateVersion);
        Assert.True(first.Metadata.EstimatedWorkUnits > 0);
        Assert.True(first.Metadata.EstimatedAdditionalMemoryBytes > 0);
    }

    [Fact]
    public void DescriptiveMetrics_UsePopulationStatisticsAndExactRawDifferenceAlignment()
    {
        SignalTransformationResult transformation = RequireSuccess(Transform(
            CreateSeries([100m, 102m, 105m, 109m]),
            SignalTransformationConfiguration.Identity));

        DescriptiveMetricOperationResult signal = TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(transformation, new NumericContext());
        Assert.True(signal.Succeeded, signal.ErrorMessage);
        Assert.Equal(4d, Metric(signal, "aetherion.descriptive.signal.observation-count.v1").Value);
        Assert.Equal(100d, Metric(signal, "aetherion.descriptive.signal.minimum.v1").Value);
        Assert.Equal(109d, Metric(signal, "aetherion.descriptive.signal.maximum.v1").Value);
        Assert.Equal(104d, Metric(signal, "aetherion.descriptive.signal.mean.v1").Value);
        Assert.Equal(Math.Sqrt(11.5d), Metric(signal, "aetherion.descriptive.signal.standard-deviation.population.v1").Value.GetValueOrDefault(), 12);
        Assert.Equal(9d, Metric(signal, "aetherion.descriptive.signal.net-change.v1").Value);
        Assert.Equal(4, Metric(signal, "aetherion.descriptive.signal.mean.v1").OriginalCoordinateSupport.Length);

        DescriptiveMetricOperationResult first = TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(transformation, new NumericContext());
        Assert.True(first.Succeeded, first.ErrorMessage);
        Assert.Equal(new[] { 2d, 3d, 4d }, first.Series!.Points.Select(point => point.Value));
        Assert.Equal(new[] { 1, 2, 3 }, first.Series.Points.Select(point => point.OriginalFittingEndpointCoordinate));
        Assert.Equal(new[] { 0.5d, 1.5d, 2.5d }, first.Series.Points.Select(point => point.NumericalEvaluationCoordinate));
        Assert.Equal(new[] { 1, 2, 3 }, first.Series.Points.Select(point => point.CausalAvailabilityCoordinate));
        Assert.Null(Metric(first, "aetherion.descriptive.signal.first-difference.v1").Value);
        Assert.Equal(first.Series.Points, Metric(first, "aetherion.descriptive.signal.first-difference.v1").SeriesResult!.Points);
        Assert.Equal(3d, Metric(first, "aetherion.descriptive.signal.mean-absolute-first-difference.v1").Value);
        Assert.Equal(Math.Sqrt(29d / 3d), Metric(first, "aetherion.descriptive.signal.rms-first-difference.v1").Value.GetValueOrDefault(), 12);

        DescriptiveMetricOperationResult second = TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferences(transformation, new NumericContext());
        Assert.True(second.Succeeded, second.ErrorMessage);
        Assert.Equal(new[] { 1d, 1d }, second.Series!.Points.Select(point => point.Value));
        Assert.Equal(new[] { 2, 3 }, second.Series.Points.Select(point => point.OriginalFittingEndpointCoordinate));
        Assert.Equal(new[] { 1d, 2d }, second.Series.Points.Select(point => point.NumericalEvaluationCoordinate));
        Assert.Equal(1d, Metric(second, "aetherion.descriptive.signal.mean-absolute-second-difference.v1").Value);
        Assert.Equal(1d, Metric(second, "aetherion.descriptive.signal.rms-second-difference.v1").Value);
    }

    [Fact]
    public void DescriptiveMetrics_KeepAbsoluteMagnitudeDistinctFromMeanAbsoluteDeviation()
    {
        SignalTransformationResult transformation = RequireSuccess(Transform(
            CreateSeries([100m, 102m, 105m, 109m]),
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(2)));

        DescriptiveMetricOperationResult residuals = TensorSpaceDescriptiveMetricAdapter.AnalyzeResiduals(transformation, new NumericContext());

        Assert.True(residuals.Succeeded, residuals.ErrorMessage);
        Assert.Equal(1.5d, Metric(residuals, "aetherion.descriptive.residual.mean.v1").Value.GetValueOrDefault(), 12);
        Assert.Equal(1.5d, Metric(residuals, "aetherion.descriptive.residual.mean-absolute.v1").Value.GetValueOrDefault(), 12);
        Assert.Equal(Math.Sqrt(7.25d / 3d), Metric(residuals, "aetherion.descriptive.residual.rms.v1").Value.GetValueOrDefault(), 12);
        Assert.Equal(2d, Metric(residuals, "aetherion.descriptive.residual.maximum-absolute.v1").Value);
        Assert.Equal(new[] { 1, 2, 3 }, Metric(residuals, "aetherion.descriptive.residual.mean-absolute.v1").OriginalCoordinateSupport.Select(item => item.NumericalCoordinate));

        SignalTransformationResult constantResidual = RequireSuccess(Transform(
            CreateSeries([100m, 104m, 108m, 112m, 116m]),
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(2)));
        DescriptiveMetricOperationResult constantResidualMetrics = TensorSpaceDescriptiveMetricAdapter.AnalyzeResiduals(constantResidual, new NumericContext());
        Assert.Equal(new[] { 2d, 2d, 2d, 2d }, constantResidual.ResidualSignal.Values);
        Assert.Equal(2d, Metric(constantResidualMetrics, "aetherion.descriptive.residual.mean.v1").Value);
        Assert.Equal(2d, Metric(constantResidualMetrics, "aetherion.descriptive.residual.mean-absolute.v1").Value);
        Assert.Equal(2d, Metric(constantResidualMetrics, "aetherion.descriptive.residual.rms.v1").Value);
        Assert.Equal(2d, Metric(constantResidualMetrics, "aetherion.descriptive.residual.maximum-absolute.v1").Value);
        Assert.Equal(0d, constantResidual.ResidualSignal.Values.Average(value => Math.Abs(value - constantResidual.ResidualSignal.Values.Average())));

        SignalTransformationResult decreasing = RequireSuccess(Transform(
            CreateSeries([110m, 108m, 105m, 101m]),
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(2)));
        DescriptiveMetricOperationResult signed = TensorSpaceDescriptiveMetricAdapter.AnalyzeResiduals(decreasing, new NumericContext());
        Assert.Equal(-1.5d, Metric(signed, "aetherion.descriptive.residual.mean.v1").Value.GetValueOrDefault(), 12);
        Assert.Equal(1.5d, Metric(signed, "aetherion.descriptive.residual.mean-absolute.v1").Value.GetValueOrDefault(), 12);
    }

    [Fact]
    public void DescriptiveMetrics_PreserveIdentityZeroResidualsAndSingletonSemantics()
    {
        SignalTransformationResult singleton = RequireSuccess(Transform(
            CreateSeries([100m]),
            SignalTransformationConfiguration.Identity));
        DescriptiveMetricOperationResult signal = TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(singleton, new NumericContext());
        Assert.Equal(0d, Metric(signal, "aetherion.descriptive.signal.standard-deviation.population.v1").Value);
        DescriptiveMetricValue netChange = Metric(signal, "aetherion.descriptive.signal.net-change.v1");
        Assert.Equal(DescriptiveMetricStatus.MathematicallyUndefined, netChange.Status);
        Assert.Equal("aetherion.descriptive.insufficient_samples", netChange.ReasonCode);
        Assert.Null(netChange.Value);
        Assert.Equal(1, netChange.ExpectedSampleCount);
        Assert.Equal(0, netChange.RealizedSampleCount);
        Assert.Equal(singleton.TransformedSignal.SourceMappings, netChange.ExpectedCoordinateSupport);
        Assert.Empty(netChange.OriginalCoordinateSupport);

        DescriptiveMetricOperationResult failedSignal = TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(
            singleton,
            new NumericContext(budget: new NumericBudget(1, 1, TimeSpan.FromMinutes(1))));
        DescriptiveMetricValue failedNetChange = Metric(failedSignal, "aetherion.descriptive.signal.net-change.v1");
        Assert.Equal(DescriptiveMetricStatus.MathematicallyUndefined, failedNetChange.Status);
        Assert.Equal(1, failedNetChange.ExpectedSampleCount);
        Assert.Equal(singleton.TransformedSignal.SourceMappings, failedNetChange.ExpectedCoordinateSupport);
        Assert.Empty(failedNetChange.OriginalCoordinateSupport);
        Assert.Equal(DescriptiveMetricStatus.MathematicallyUndefined, TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(singleton, new NumericContext()).Series!.Status);
        Assert.Equal(DescriptiveMetricStatus.MathematicallyUndefined, TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferences(singleton, new NumericContext()).Series!.Status);

        SignalTransformationResult pair = RequireSuccess(Transform(
            CreateSeries([100m, 102m]),
            SignalTransformationConfiguration.Identity));
        Assert.Equal(DescriptiveMetricStatus.Available, TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(pair, new NumericContext()).Series!.Status);
        Assert.Equal(DescriptiveMetricStatus.MathematicallyUndefined, TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferences(pair, new NumericContext()).Series!.Status);

        SignalTransformationResult identity = RequireSuccess(Transform(
            CreateSeries([100m, 102m, 105m]),
            SignalTransformationConfiguration.Identity));
        DescriptiveMetricOperationResult residuals = TensorSpaceDescriptiveMetricAdapter.AnalyzeResiduals(identity, new NumericContext());
        Assert.True(residuals.Succeeded, residuals.ErrorMessage);
        Assert.Equal(0d, Metric(residuals, "aetherion.descriptive.residual.mean.v1").Value);
        Assert.Equal(0d, Metric(residuals, "aetherion.descriptive.residual.mean-absolute.v1").Value);
        Assert.Equal(0d, Metric(residuals, "aetherion.descriptive.residual.rms.v1").Value);
        Assert.Equal(0d, Metric(residuals, "aetherion.descriptive.residual.maximum-absolute.v1").Value);
    }

    [Fact]
    public void DescriptiveMetricContracts_EnforcePublishedAndExpectedSupportInvariants()
    {
        SignalTransformationResult transformation = RequireSuccess(Transform(
            CreateSeries([100m, 102m]),
            SignalTransformationConfiguration.Identity));
        EffectiveSignalIdentity identity = transformation.TransformedSignal.EffectiveSignalIdentity;
        string unit = transformation.TransformedSignal.NumericalUnit;
        string family = transformation.TransformedSignal.SignalDomainIdentifier;
        ObservationCoordinateMapping[] mappings = transformation.TransformedSignal.SourceMappings.ToArray();

        DescriptiveMetricValue validScalar = new(
            "test.metric.v1", "1", DescriptiveMetricStatus.Available, 2d, 2, null, unit, family, identity,
            mappings.ToImmutableArray(), [], null);
        Assert.Equal(2, validScalar.RealizedSampleCount);
        Assert.Throws<ArgumentException>(() => new DescriptiveMetricValue(
            "test.metric.v1", "1", DescriptiveMetricStatus.Available, 2d, 2, null, unit, family, identity,
            [], [], null));
        Assert.Throws<ArgumentException>(() => new DescriptiveMetricValue(
            "test.metric.v1", "1", DescriptiveMetricStatus.MathematicallyUndefined, null, 1, null, unit, family, identity,
            mappings.ToImmutableArray(), [], "test.undefined", expectedSampleCount: 2, expectedCoordinateSupport: mappings.ToImmutableArray()));
        Assert.Throws<ArgumentException>(() => new DescriptiveMetricValue(
            "test.metric.v1", "1", DescriptiveMetricStatus.NumericalExecutionFailure, null, 0, null, unit, family, identity,
            mappings.ToImmutableArray(), [], null, expectedSampleCount: 2, expectedCoordinateSupport: mappings.ToImmutableArray()));

        ObservationCoordinateMapping endpoint = mappings[1];
        DescriptiveSeriesPoint point = new(0, 1, 0.5d, 1, 2d, endpoint);
        DescriptiveSeriesResult validSeries = new(
            "test.series.v1", "1", DescriptiveMetricStatus.Available, [point], 2, unit, family, identity, 1, [], null,
            1, 1, [endpoint], [endpoint]);
        DescriptiveMetricValue validSeriesMetric = new(
            "test.series.v1", "1", DescriptiveMetricStatus.Available, null, 1, null, unit, family, identity,
            [endpoint], [], null, validSeries, 1, [endpoint]);
        Assert.Single(validSeriesMetric.SeriesResult!.Points);
        Assert.Throws<ArgumentException>(() => new DescriptiveSeriesResult(
            "test.series.v1", "1", DescriptiveMetricStatus.Available, [point], 2, unit, family, identity, 1, [], null,
            1, 1, [mappings[0]], [endpoint]));

        DescriptiveMetricOperationResult available = TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(transformation, new NumericContext());
        DescriptiveMetricOperationResult failed = TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(
            transformation,
            new NumericContext(budget: new NumericBudget(1, 1, TimeSpan.FromMinutes(1))));
        Assert.Throws<ArgumentException>(() => new DescriptiveMetricOperationResult(
            true, transformation, failed.Metrics, failed.Series, failed.Diagnostics, available.NumericContext, null, null));
        Assert.Throws<ArgumentException>(() => new DescriptiveMetricOperationResult(
            false, transformation, available.Metrics, null, available.Diagnostics, available.NumericContext, "test.failure", "failed"));
    }

    [Fact]
    public void DescriptiveMetrics_ExcludeExpandingPrefixAndKeepAlternatingMovementAvailable()
    {
        SignalTransformationResult smoothed = RequireSuccess(Transform(
            CreateSeries([100m, 101m, 102m, 103m]),
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(2)));
        DescriptiveMetricOperationResult first = TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(smoothed, new NumericContext());
        Assert.Equal(new[] { 2, 3 }, first.Series!.Points.Select(point => point.OriginalFittingEndpointCoordinate));
        Assert.Equal(new[] { 1.5d, 2.5d }, first.Series.Points.Select(point => point.NumericalEvaluationCoordinate));

        SignalTransformationResult alternating = RequireSuccess(Transform(
            CreateSeries([101m, 99m, 101m, 99m, 101m, 99m]),
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(2)));
        Assert.All(alternating.TransformedSignal.Values, value => Assert.Equal(100d, value));
        Assert.Equal(new[] { -1d, 1d, -1d, 1d, -1d }, alternating.ResidualSignal.Values);
        DescriptiveMetricOperationResult smoothFirst = TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(alternating, new NumericContext());
        DescriptiveMetricOperationResult smoothSecond = TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferences(alternating, new NumericContext());
        Assert.All(smoothFirst.Series!.Points, point => Assert.Equal(0d, point.Value));
        Assert.All(smoothSecond.Series!.Points, point => Assert.Equal(0d, point.Value));

        SignalTransformationResult raw = RequireSuccess(Transform(
            CreateSeries([101m, 99m, 101m, 99m, 101m, 99m]),
            SignalTransformationConfiguration.Identity));
        Assert.Equal(new[] { -2d, 2d, -2d, 2d, -2d }, TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(raw, new NumericContext()).Series!.Points.Select(point => point.Value));
    }

    [Fact]
    public void DescriptiveMetrics_LinkApplicationAndNumericContextCancellation()
    {
        SignalTransformationResult transformation = RequireSuccess(Transform(
            CreateSeries([100m, 101m, 102m]),
            SignalTransformationConfiguration.Identity));
        using CancellationTokenSource application = new();
        using CancellationTokenSource context = new();
        application.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(
            transformation,
            new NumericContext(cancellationToken: context.Token),
            application.Token));

        context.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => TensorSpaceDescriptiveMetricAdapter.AnalyzeResiduals(
            transformation,
            new NumericContext(cancellationToken: context.Token)));
    }

    [Fact]
    public void ScalarPopulationStatistics_UseTensorSpaceForKnownAnswersAndLargeFiniteMeans()
    {
        (double[] Values, double Mean, double Minimum, double Maximum)[] fixtures =
        [
            ([7d], 7d, 7d, 7d),
            ([-9d, 3d, 6d], 0d, -9d, 6d),
            ([4d, 4d, 4d, 4d], 4d, 4d, 4d),
            ([1.4e308d, 1.4e308d], 1.4e308d, 1.4e308d, 1.4e308d),
        ];

        foreach ((double[] values, double mean, double minimum, double maximum) in fixtures)
        {
            DescriptiveScalarStatisticsResult result = TensorSpaceDescriptiveMetricAdapter.AnalyzeScalarPopulation(
                values,
                "USD",
                new NumericContext());

            Assert.True(result.Succeeded, result.ErrorMessage);
            Assert.Equal(values.Length, result.ObservationCount);
            Assert.Equal("USD", result.NumericalUnit);
            Assert.Equal(mean, result.Mean);
            Assert.Equal(minimum, result.Minimum);
            Assert.Equal(maximum, result.Maximum);
            Assert.Single(result.Diagnostics);
        }
    }

    [Fact]
    public void ScalarPopulationStatistics_RejectEmptyAndExposeBudgetFailureAndCancellation()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TensorSpaceDescriptiveMetricAdapter.AnalyzeScalarPopulation(
            [],
            "USD",
            new NumericContext()));

        DescriptiveScalarStatisticsResult failed = TensorSpaceDescriptiveMetricAdapter.AnalyzeScalarPopulation(
            [1d, 2d, 3d],
            "USD",
            new NumericContext(budget: new NumericBudget(1, 1, TimeSpan.FromMinutes(1))));
        Assert.False(failed.Succeeded);
        Assert.NotNull(failed.ErrorCode);
        Assert.Null(failed.Mean);
        Assert.Single(failed.Diagnostics);

        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => TensorSpaceDescriptiveMetricAdapter.AnalyzeScalarPopulation(
            [1d, 2d, 3d],
            "USD",
            new NumericContext(),
            cancellation.Token));
    }

    [Fact]
    public void DescriptiveMetrics_CoverIndependentKnownAnswerSignalFamilies()
    {
        (decimal[] Input, double[] First, double[] Second)[] fixtures =
        [
            ([104m, 104m, 104m, 104m, 104m], [0d, 0d, 0d, 0d], [0d, 0d, 0d]),
            ([101m, 102m, 103m, 104m], [1d, 1d, 1d], [0d, 0d]),
            ([104m, 103m, 102m, 101m], [-1d, -1d, -1d], [0d, 0d]),
            ([101m, 99m, 101m, 99m, 101m, 99m], [-2d, 2d, -2d, 2d, -2d], [4d, -4d, 4d, -4d]),
            ([100m, 101m, 100m, 99m, 100m, 101m, 100m, 99m], [1d, -1d, -1d, 1d, 1d, -1d, -1d], [-2d, 0d, 2d, 0d, -2d, 0d]),
            ([100m, 100m, 109m, 100m, 100m, 100m], [0d, 9d, -9d, 0d, 0d], [9d, -18d, 9d, 0d]),
            ([100m, 100m, 106m, 106m, 106m, 106m], [0d, 6d, 0d, 0d, 0d], [6d, -6d, 0d, 0d]),
            ([101m, 102m, 103m, 102m, 101m], [1d, 1d, -1d, -1d], [0d, -2d, 0d]),
            ([100m, 102m, 101m, 104m, 103m, 106m], [2d, -1d, 3d, -1d, 3d], [-3d, 4d, -4d, 4d]),
            ([101m, 97m, 103m, 100m, 105m, 98m, 104m], [-4d, 6d, -3d, 5d, -7d, 6d], [10d, -9d, 8d, -12d, 13d]),
        ];

        foreach ((decimal[] input, double[] expectedFirst, double[] expectedSecond) in fixtures)
        {
            SignalTransformationResult transformation = RequireSuccess(Transform(
                CreateSeries(input),
                SignalTransformationConfiguration.Identity));
            DescriptiveMetricOperationResult first = TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(transformation, new NumericContext());
            DescriptiveMetricOperationResult second = TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferences(transformation, new NumericContext());

            Assert.True(first.Succeeded, first.ErrorMessage);
            Assert.True(second.Succeeded, second.ErrorMessage);
            Assert.Equal(expectedFirst, first.Series!.Points.Select(point => point.Value));
            Assert.Equal(expectedSecond, second.Series!.Points.Select(point => point.Value));
        }
    }

    [Fact]
    public void DescriptiveMetrics_IsolateRequestedStatisticsAndExposeNumericalFailures()
    {
        SignalTransformationResult transformation = RequireSuccess(Transform(
            CreateSeries([100m, 102m, 105m, 109m]),
            SignalTransformationConfiguration.Identity));
        DescriptiveMetricOperationResult valid = TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(transformation, new NumericContext());
        Assert.All(valid.Diagnostics, diagnostic =>
        {
            Assert.Equal("statistics=1099", diagnostic.EffectiveOptions);
        });

        NumericContext constrained = new(budget: new NumericBudget(1, 1, TimeSpan.FromMinutes(1)));
        DescriptiveMetricOperationResult failure = TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(transformation, constrained);
        Assert.False(failure.Succeeded);
        Assert.Equal("analysis.resource_budget_exceeded", failure.ErrorCode);
        Assert.All(failure.Metrics, metric => Assert.Equal(DescriptiveMetricStatus.NumericalExecutionFailure, metric.Status));
        Assert.Null(Metric(failure, "aetherion.descriptive.signal.mean.v1").Value);
    }

    [Fact]
    public void DescriptiveMetrics_RejectEffectiveResidualIdentityMismatch()
    {
        SignalTransformationResult valid = RequireSuccess(Transform(
            CreateSeries([100m, 102m, 105m]),
            SignalTransformationConfiguration.Identity));
        SignalTransformationConfiguration wrongConfiguration = SignalTransformationConfiguration.TrailingSimpleMovingAverage(2);
        TransformedObservationSeries wrongResidual = new(
            wrongConfiguration.CreateEffectiveResidualIdentity(),
            valid.ResidualSignal.NumericalUnit,
            valid.ResidualSignal.Values,
            valid.ResidualSignal.LocalNumericalIndices,
            valid.ResidualSignal.OriginalFittingRelativeCoordinates,
            valid.ResidualSignal.SourceMappings);
        SignalTransformationResult inconsistent = new(
            valid.OriginalSeries,
            valid.TransformedSignal,
            wrongResidual,
            valid.Metadata);

        DescriptiveMetricOperationResult rejected = TensorSpaceDescriptiveMetricAdapter.AnalyzeResiduals(inconsistent, new NumericContext());

        Assert.False(rejected.Succeeded);
        Assert.Equal("aetherion.descriptive.effective_identity_mismatch", rejected.ErrorCode);

        TransformedObservationSeries wrongSignal = new(
            wrongConfiguration.CreateEffectiveSignalIdentity(),
            valid.TransformedSignal.NumericalUnit,
            valid.TransformedSignal.Values,
            valid.TransformedSignal.LocalNumericalIndices,
            valid.TransformedSignal.OriginalFittingRelativeCoordinates,
            valid.TransformedSignal.SourceMappings);
        SignalTransformationResult inconsistentSignal = new(
            valid.OriginalSeries,
            wrongSignal,
            valid.ResidualSignal,
            valid.Metadata);
        DescriptiveMetricOperationResult rejectedSignal = TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(inconsistentSignal, new NumericContext());

        Assert.False(rejectedSignal.Succeeded);
        Assert.Equal("aetherion.descriptive.effective_identity_mismatch", rejectedSignal.ErrorCode);
    }

    [Fact]
    public void DescriptiveMetrics_PreserveOrderedDiagnosticsAndVersionedResourceEstimates()
    {
        SignalTransformationResult transformation = RequireSuccess(Transform(
            CreateSeries([100m, 102m, 105m, 109m]),
            SignalTransformationConfiguration.Identity));

        DescriptiveMetricOperationResult first = TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(transformation, new NumericContext());
        Assert.Equal(
            new[]
            {
                "tensorspace.signal.analysis.differential.backward-first-difference",
                "tensorspace.signal.analysis.statistics.descriptive",
                "aetherion.analysis.descriptive.absolute-value-projection",
                "tensorspace.signal.analysis.statistics.descriptive",
            },
            first.Diagnostics.Select(item => item.AlgorithmDescriptor.Id));
        Assert.Collection(first.Diagnostics,
            difference => AssertDiagnosticEstimates(difference, 1, 1),
            rms =>
            {
                AssertDiagnosticEstimates(rms, 1, 1);
                Assert.Contains("statistics=", rms.EffectiveOptions, StringComparison.Ordinal);
            },
            projection =>
            {
                AssertDiagnosticEstimates(projection, 1, 1);
                Assert.Equal(3, projection.EstimatedWorkUnits);
                Assert.Equal(3 * 2 * sizeof(double), projection.EstimatedAdditionalMemoryBytes);
            },
            mean => AssertDiagnosticEstimates(mean, 1, 1));

        DescriptiveMetricValue series = Metric(first, "aetherion.descriptive.signal.first-difference.v1");
        DescriptiveMetricValue absolute = Metric(first, "aetherion.descriptive.signal.mean-absolute-first-difference.v1");
        DescriptiveMetricValue rmsMetric = Metric(first, "aetherion.descriptive.signal.rms-first-difference.v1");
        Assert.Equal(new[] { first.Diagnostics[0] }, series.NumericalDiagnostics);
        Assert.Equal(new[] { first.Diagnostics[0], first.Diagnostics[2], first.Diagnostics[3] }, absolute.NumericalDiagnostics);
        Assert.Equal(new[] { first.Diagnostics[0], first.Diagnostics[1] }, rmsMetric.NumericalDiagnostics);

        DescriptiveMetricOperationResult residuals = TensorSpaceDescriptiveMetricAdapter.AnalyzeResiduals(transformation, new NumericContext());
        Assert.Collection(residuals.Diagnostics,
            residual => AssertDiagnosticEstimates(residual, 1, 1),
            projection => AssertDiagnosticEstimates(projection, 1, 1),
            absoluteStatistics => AssertDiagnosticEstimates(absoluteStatistics, 1, 1));

        NumericContext constrained = new(budget: new NumericBudget(1, 1, TimeSpan.FromMinutes(1)));
        DescriptiveMetricOperationResult failed = TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(transformation, constrained);
        DescriptiveNumericalDiagnostic failedStep = Assert.Single(failed.Diagnostics);
        Assert.False(failedStep.EstimatesAvailable);
        Assert.Null(failedStep.WorkEstimateVersion);
        Assert.Null(failedStep.EstimatedWorkUnits);
        Assert.Null(failedStep.MemoryEstimateVersion);
        Assert.Null(failedStep.EstimatedAdditionalMemoryBytes);
    }

    [Fact]
    public void DescriptiveMetrics_FailuresKeepExpectedAndRealizedDifferenceSupportSeparate()
    {
        SignalTransformationResult transformation = RequireSuccess(Transform(
            CreateSeries([100m, 102m, 105m, 109m]),
            SignalTransformationConfiguration.Identity));
        NumericContext constrained = new(budget: new NumericBudget(1, 1, TimeSpan.FromMinutes(1)));

        foreach ((int order, string id, Func<SignalTransformationResult, NumericContext, DescriptiveMetricOperationResult> analyze) in new[]
        {
            (1, "aetherion.descriptive.signal.first-difference.v1", (Func<SignalTransformationResult, NumericContext, DescriptiveMetricOperationResult>)((input, context) => TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(input, context))),
            (2, "aetherion.descriptive.signal.second-difference.v1", (input, context) => TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferences(input, context)),
        })
        {
            DescriptiveMetricOperationResult failed = analyze(transformation, constrained);
            Assert.False(failed.Succeeded);
            Assert.Equal("analysis.resource_budget_exceeded", failed.ErrorCode);
            DescriptiveSeriesResult series = Assert.IsType<DescriptiveSeriesResult>(failed.Series);
            Assert.Equal(4, series.InputObservationCount);
            Assert.Equal(4 - order, series.ExpectedOutputCount);
            Assert.Equal(0, series.RealizedOutputCount);
            Assert.Empty(series.Points);
            Assert.Equal(Enumerable.Range(order, 4 - order), series.ExpectedCoordinateSupport.Select(mapping => mapping.NumericalCoordinate));
            Assert.Empty(series.RealizedCoordinateSupport);
            Assert.Equal(series.ExpectedOutputCount, Metric(failed, id).ExpectedSampleCount);
            Assert.Equal(0, Metric(failed, id).RealizedSampleCount);
            Assert.Equal(series.ExpectedCoordinateSupport, Metric(failed, id).ExpectedCoordinateSupport);
            Assert.Empty(Metric(failed, id).OriginalCoordinateSupport);
            Assert.Equal("USD/normalized-adjusted-close", Metric(failed, id).NumericalUnit);
        }

        DescriptiveMetricOperationResult signalFailure = TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(transformation, constrained);
        Assert.Equal("observation", Metric(signalFailure, "aetherion.descriptive.signal.observation-count.v1").NumericalUnit);
        Assert.Equal(4, Metric(signalFailure, "aetherion.descriptive.signal.observation-count.v1").ExpectedSampleCount);
        Assert.Equal(0, Metric(signalFailure, "aetherion.descriptive.signal.observation-count.v1").RealizedSampleCount);

        NumericResult<DescriptiveStatisticsResult> forcedRmsFailure = NumericResult<DescriptiveStatisticsResult>.Failure(
            "test.summary_failure",
            "Deterministic injected RMS-stage failure.");
        DescriptiveMetricOperationResult failedAfterDifference = TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferencesForTesting(
            transformation,
            new NumericContext(),
            CancellationToken.None,
            static (_, _) => { },
            (_, _) => forcedRmsFailure);
        Assert.False(failedAfterDifference.Succeeded);
        Assert.Equal("test.summary_failure", failedAfterDifference.ErrorCode);
        Assert.Equal(2, failedAfterDifference.Diagnostics.Length);
        Assert.Null(Metric(failedAfterDifference, "aetherion.descriptive.signal.first-difference.v1").SeriesResult);
        Assert.Empty(failedAfterDifference.Series!.Points);
        Assert.Equal(3, failedAfterDifference.Series.ExpectedOutputCount);
        Assert.Equal(3, failedAfterDifference.Series.RealizedOutputCount);
        Assert.Equal(failedAfterDifference.Series.ExpectedCoordinateSupport, failedAfterDifference.Series.RealizedCoordinateSupport);
        Assert.Empty(Metric(failedAfterDifference, "aetherion.descriptive.signal.mean-absolute-first-difference.v1").NumericalDiagnostics.Where(item => item.AlgorithmDescriptor.Id == "tensorspace.signal.analysis.statistics.descriptive"));
        Assert.Null(Metric(failedAfterDifference, "aetherion.descriptive.signal.rms-first-difference.v1").Value);
    }

    [Fact]
    public void DescriptiveMetrics_CancellationWinsValidationAndInterruptsEachBoundedStage()
    {
        SignalTransformationResult transformation = RequireSuccess(Transform(
            CreateSeries([100m, 102m, 105m, 109m]),
            SignalTransformationConfiguration.Identity));

        using CancellationTokenSource application = new();
        using CancellationTokenSource context = new();
        Assert.ThrowsAny<OperationCanceledException>(() => TensorSpaceDescriptiveMetricAdapter.AnalyzeSignalForTesting(
            transformation,
            new NumericContext(cancellationToken: context.Token),
            application.Token,
            (checkpoint, _) =>
            {
                if (checkpoint == "transformation-validation")
                {
                    application.Cancel();
                }
            }));
        Assert.False(context.IsCancellationRequested);

        using CancellationTokenSource projectionApplication = new();
        using CancellationTokenSource projectionContext = new();
        Assert.ThrowsAny<OperationCanceledException>(() => TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferencesForTesting(
            transformation,
            new NumericContext(cancellationToken: projectionContext.Token),
            projectionApplication.Token,
            (checkpoint, _) =>
            {
                if (checkpoint == "absolute-value-projection")
                {
                    projectionContext.Cancel();
                }
            }));
        Assert.False(projectionApplication.IsCancellationRequested);

        using CancellationTokenSource mappingApplication = new();
        using CancellationTokenSource mappingContext = new();
        Assert.ThrowsAny<OperationCanceledException>(() => TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferencesForTesting(
            transformation,
            new NumericContext(cancellationToken: mappingContext.Token),
            mappingApplication.Token,
            (checkpoint, _) =>
            {
                if (checkpoint == "difference-coordinate-mapping")
                {
                    mappingApplication.Cancel();
                }
            }));
        Assert.False(mappingContext.IsCancellationRequested);

        using CancellationTokenSource publicationApplication = new();
        using CancellationTokenSource publicationContext = new();
        Assert.ThrowsAny<OperationCanceledException>(() => TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferencesForTesting(
            transformation,
            new NumericContext(cancellationToken: publicationContext.Token),
            publicationApplication.Token,
            (checkpoint, _) =>
            {
                if (checkpoint == "before-difference-result-publication")
                {
                    publicationContext.Cancel();
                }
            }));
        Assert.False(publicationApplication.IsCancellationRequested);
    }

    [Fact]
    public void DescriptiveMetrics_RequireCanonicalTransformationOptions()
    {
        SignalTransformationResult identity = RequireSuccess(Transform(
            CreateSeries([100m, 102m, 105m]),
            SignalTransformationConfiguration.Identity));
        SignalTransformationResult sma = RequireSuccess(Transform(
            CreateSeries([100m, 102m, 105m]),
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(2)));

        Assert.True(TensorSpaceDescriptiveMetricAdapter.ValidateTransformationOptionsForTesting(identity, "{}"));
        Assert.False(TensorSpaceDescriptiveMetricAdapter.ValidateTransformationOptionsForTesting(identity, "{\"windowSize\":1}"));
        Assert.False(TensorSpaceDescriptiveMetricAdapter.ValidateTransformationOptionsForTesting(identity, "{ }"));
        Assert.True(TensorSpaceDescriptiveMetricAdapter.ValidateTransformationOptionsForTesting(sma, "{\"windowSize\":2}"));
        Assert.False(TensorSpaceDescriptiveMetricAdapter.ValidateTransformationOptionsForTesting(sma, "{ \"windowSize\":2}"));
        Assert.False(TensorSpaceDescriptiveMetricAdapter.ValidateTransformationOptionsForTesting(sma, "{\"windowSize\":02}"));
        Assert.False(TensorSpaceDescriptiveMetricAdapter.ValidateTransformationOptionsForTesting(sma, "{\"windowSize\":3}"));
        Assert.False(TensorSpaceDescriptiveMetricAdapter.ValidateTransformationOptionsForTesting(sma, "{\"windowSize\":2,\"unused\":true}"));
    }

    [Fact]
    public void DescriptiveMetrics_UseExactRollingWarmupFor126FittingObservations()
    {
        foreach (SignalTransformationConfiguration configuration in Configurations())
        {
            int warmupCount = configuration.RequiredWarmupObservationCount(ObservationWindowPolicy.RollingObservationCount);
            decimal[] warmup = Enumerable.Range(97, warmupCount).Select(value => (decimal)value).ToArray();
            decimal[] fitting = Enumerable.Range(101, 126).Select(value => (decimal)value).ToArray();
            ObservationDomainSeries source = CreateSeries(fitting, ObservationWindowPolicy.RollingObservationCount, warmup);
            SignalTransformationResult transformation = RequireSuccess(Transform(source, configuration));

            DescriptiveMetricOperationResult signal = TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(transformation, new NumericContext());
            DescriptiveMetricOperationResult first = TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(transformation, new NumericContext());
            DescriptiveMetricOperationResult second = TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferences(transformation, new NumericContext());

            Assert.True(signal.Succeeded, signal.ErrorMessage);
            Assert.True(first.Succeeded, first.ErrorMessage);
            Assert.True(second.Succeeded, second.ErrorMessage);
            Assert.Equal(126, transformation.TransformedSignal.Count);
            Assert.Equal(Enumerable.Range(0, 126), Metric(signal, "aetherion.descriptive.signal.mean.v1").OriginalCoordinateSupport.Select(mapping => mapping.NumericalCoordinate));
            Assert.Equal(125, first.Series!.Points.Length);
            Assert.Equal(124, second.Series!.Points.Length);
            Assert.Equal(1, first.Series.Points[0].OriginalFittingEndpointCoordinate);
            Assert.Equal(2, second.Series.Points[0].OriginalFittingEndpointCoordinate);
            Assert.Equal(warmupCount, transformation.Metadata.ExternalWarmupObservationCount);
            Assert.Empty(transformation.OmittedFittingPrefixCoordinates);
        }
    }

    private static DescriptiveMetricValue Metric(DescriptiveMetricOperationResult result, string identifier) =>
        Assert.Single(result.Metrics.Where(metric => metric.Identifier == identifier));

    private static void AssertDiagnosticEstimates(DescriptiveNumericalDiagnostic diagnostic, int workVersion, int memoryVersion)
    {
        Assert.True(diagnostic.EstimatesAvailable);
        Assert.Equal(workVersion, diagnostic.WorkEstimateVersion);
        Assert.True(diagnostic.EstimatedWorkUnits >= 0);
        Assert.Equal(memoryVersion, diagnostic.MemoryEstimateVersion);
        Assert.True(diagnostic.EstimatedAdditionalMemoryBytes >= 0);
    }

    private static void AssertSamples(decimal[] input, int windowSize, double[] expected, double[] expectedResiduals)
    {
        SignalTransformationResult result = RequireSuccess(Transform(
            CreateSeries(input),
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(windowSize)));

        Assert.Equal(expected, result.TransformedSignal.Values.ToArray());
        Assert.Equal(expectedResiduals, result.ResidualSignal.Values.ToArray());
    }

    private static SignalTransformationAdapterResult Transform(
        ObservationDomainSeries source,
        SignalTransformationConfiguration configuration) =>
        TensorSpaceSignalTransformationAdapter.Transform(source, configuration, new NumericContext());

    private static SignalTransformationResult RequireSuccess(SignalTransformationAdapterResult outcome)
    {
        Assert.True(outcome.Succeeded, string.Join("; ", outcome.Diagnostics.Select(item => $"{item.Code}: {item.Message}")));
        return Assert.IsType<SignalTransformationResult>(outcome.Result);
    }

    private static IEnumerable<SignalTransformationConfiguration> Configurations()
    {
        yield return SignalTransformationConfiguration.Identity;
        yield return SignalTransformationConfiguration.TrailingSimpleMovingAverage(1);
        yield return SignalTransformationConfiguration.TrailingSimpleMovingAverage(2);
        yield return SignalTransformationConfiguration.TrailingSimpleMovingAverage(3);
        yield return SignalTransformationConfiguration.TrailingSimpleMovingAverage(5);
    }

    private static ObservationDomainSeries CreateSeries(
        decimal[] fittingValues,
        ObservationWindowPolicy windowPolicy = ObservationWindowPolicy.ExpandingHistory,
        decimal[]? warmupValues = null)
    {
        warmupValues ??= [];
        if (windowPolicy == ObservationWindowPolicy.ExpandingHistory && warmupValues.Length != 0)
        {
            throw new ArgumentException("Expanding history does not accept external warm-up.", nameof(warmupValues));
        }

        DateOnly firstDate = new(2023, 1, 3);
        DateOnly fittingStartDate = firstDate.AddDays(warmupValues.Length);
        DateOnly originDate = fittingStartDate.AddDays(fittingValues.Length - 1);
        DateOnly? warmupStart = warmupValues.Length == 0 ? null : firstDate;
        DateOnly? warmupEnd = warmupValues.Length == 0 ? null : fittingStartDate.AddDays(-1);
        ObservationDomainSeriesMetadata metadata = new(
            new Instrument("US:NYSE:TEST", "TEST", "NYSE", "USD", AssetType.Equity),
            "import-0123456789abcdef0123456789abcdef",
            "aetherion.a1.historical-import.v1:" + new string('a', 64),
            new string('b', 64),
            "synthetic-test",
            "synthetic-test-dataset",
            null,
            null,
            "NYSE",
            "America/New_York",
            "UnknownHistoricalAvailability",
            "calendar-test",
            "1",
            [],
            PriceAdjustmentPolicy.SplitAdjusted,
            null,
            historicalEvidenceIndependentlyVerified: false,
            ObservationDomainAdmissionMode.Retrospective,
            originDate,
            null,
            windowPolicy,
            windowPolicy == ObservationWindowPolicy.RollingObservationCount ? fittingValues.Length : null,
            fittingValues.Length,
            fittingStartDate,
            warmupValues.Length,
            warmupStart,
            warmupEnd,
            ObservationGapPolicy.CompressEligibleObservations);

        ObservationCoordinateMapping[] fittingMappings = Enumerable.Range(0, fittingValues.Length)
            .Select(index => Mapping(index, index + warmupValues.Length + 2, fittingStartDate.AddDays(index)))
            .ToArray();
        ObservationCoordinateMapping[] warmupMappings = Enumerable.Range(0, warmupValues.Length)
            .Select(index => Mapping(index - warmupValues.Length, index + 2, firstDate.AddDays(index)))
            .ToArray();
        ObservationDomainTarget[] targets = Enumerable.Range(1, 5)
            .Select(horizon => new ObservationDomainTarget(horizon, fittingValues.Length - 1 + horizon, originDate.AddDays(horizon)))
            .ToArray();

        return new ObservationDomainSeries(
            fittingValues,
            fittingMappings,
            warmupValues,
            warmupMappings,
            targets,
            [],
            [],
            metadata);
    }

    private static ObservationCoordinateMapping Mapping(int coordinate, int sourceRow, DateOnly date) =>
        new(
            coordinate,
            sourceRow,
            date,
            null,
            null,
            ObservationAvailabilityEvidence.RetrospectiveAvailabilityUnknown);
}