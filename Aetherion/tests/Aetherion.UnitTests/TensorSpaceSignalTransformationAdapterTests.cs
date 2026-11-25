using Aetherion.Analysis.Contracts;
using Aetherion.Analysis.TensorSpace;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using TensorSpace.Core.Execution;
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