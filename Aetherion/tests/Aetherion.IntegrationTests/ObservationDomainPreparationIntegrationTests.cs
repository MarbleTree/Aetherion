using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Security.Cryptography;
using System.Text.Json;
using Aetherion.Analysis.Contracts;
using Aetherion.Analysis.TensorSpace;
using Aetherion.Application.HistoricalData;
using Aetherion.Application.Research;
using Aetherion.Application.Research.Historical;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Historical;
using Aetherion.MarketData.Validation;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;
using TensorSpace.Core.Data;
using TensorSpace.Core.Execution;

namespace Aetherion.IntegrationTests;

public sealed class ObservationDomainPreparationIntegrationTests
{
    [Fact]
    public async Task TransformationRequestDefaultsToIdentityAndRetainsPreparationQualityEvidence()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 100);
        ObservationDomainPreparationRequest preparationRequest = CreateRequest(fixture, fixture.Sessions[80]);

        SignalTransformationWorkflowResult outcome = await new SignalTransformationWorkflow().ExecuteAsync(
            new SignalTransformationRequest(preparationRequest),
            new NumericContext());

        SignalTransformationResult result = Assert.IsType<SignalTransformationResult>(outcome.Result);
        Assert.Equal(SignalTransformationStatus.Succeeded, outcome.Status);
        Assert.Equal("tensorspace.signal.identity", result.Metadata.AlgorithmDescriptor.Id);
        Assert.Same(outcome.PreparationResult!.Series, result.OriginalSeries);
        Assert.Equal(outcome.PreparationResult.SourceQualityDiagnostics.ToArray(), outcome.SourceQualityDiagnostics.ToArray());
        Assert.Equal(preparationRequest.OriginSession, result.TransformedSignal.SourceMappings[^1].OriginalSessionDate);
    }

    [Fact]
    public async Task TransformationWorkflow_DerivesRollingWarmupAndPreservesFittingDatesAndTargets()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 320);
        DateOnly origin = fixture.Sessions[300];
        SignalTransformationConfiguration[] configurations =
        [
            SignalTransformationConfiguration.Identity,
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(2),
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(3),
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(5),
        ];
        SignalTransformationWorkflowResult[] results = new SignalTransformationWorkflowResult[configurations.Length];

        for (int index = 0; index < configurations.Length; index++)
        {
            SignalTransformationConfiguration configuration = configurations[index];
            ObservationDomainPreparationRequest preparationRequest = CreateRequest(
                fixture,
                origin,
                windowPolicy: ObservationWindowPolicy.RollingObservationCount,
                rollingCount: 126,
                warmupCount: configuration.RequiredWarmupObservationCount(ObservationWindowPolicy.RollingObservationCount));
            results[index] = await new SignalTransformationWorkflow().ExecuteAsync(
                new SignalTransformationRequest(preparationRequest, configuration),
                new NumericContext());
        }

        ObservationCoordinateMapping[] expectedMappings = Assert.IsType<SignalTransformationResult>(results[0].Result)
            .OriginalSeries.FittingMappings.ToArray();
        ObservationDomainTarget[] expectedTargets = results[0].Result!.ProspectiveTargets.ToArray();
        foreach (SignalTransformationWorkflowResult outcome in results)
        {
            SignalTransformationResult transformed = Assert.IsType<SignalTransformationResult>(outcome.Result);
            DescriptiveMetricOperationResult signal = TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(transformed, new NumericContext());
            DescriptiveMetricOperationResult first = TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(transformed, new NumericContext());
            DescriptiveMetricOperationResult second = TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferences(transformed, new NumericContext());
            DescriptiveMetricOperationResult residuals = TensorSpaceDescriptiveMetricAdapter.AnalyzeResiduals(transformed, new NumericContext());
            var repeated = AnalyzeDescriptive(transformed);
            Assert.Equal(SignalTransformationStatus.Succeeded, outcome.Status);
            Assert.Equal(ObservationDomainPreparationStatus.Ready, outcome.PreparationStatus);
            Assert.True(signal.Succeeded, signal.ErrorMessage);
            Assert.True(first.Succeeded, first.ErrorMessage);
            Assert.True(second.Succeeded, second.ErrorMessage);
            Assert.True(residuals.Succeeded, residuals.ErrorMessage);
            AssertEquivalent(signal, repeated.Signal);
            AssertEquivalent(first, repeated.First);
            AssertEquivalent(second, repeated.Second);
            AssertEquivalent(residuals, repeated.Residuals);
            Assert.Equal(126, transformed.OriginalSeries.FittingValues.Length);
            Assert.Equal(126, transformed.TransformedSignal.Count);
            Assert.Equal(expectedMappings, transformed.TransformedSignal.SourceMappings.ToArray());
            Assert.Equal(expectedMappings.Select(mapping => mapping.SourceRowNumber), transformed.TransformedSignal.SourceMappings.Select(mapping => mapping.SourceRowNumber));
            Assert.Equal(expectedTargets, transformed.ProspectiveTargets.ToArray());
            Assert.Equal(fixture.Sessions.Skip(175).Take(126), transformed.TransformedSignal.SourceMappings.Select(item => item.OriginalSessionDate));
            Assert.Equal(Enumerable.Range(0, 126), Metric(signal, "aetherion.descriptive.signal.mean.v1").OriginalCoordinateSupport.Select(mapping => mapping.NumericalCoordinate));
            Assert.Equal(126, Metric(signal, "aetherion.descriptive.signal.mean.v1").SampleCount);
            Assert.Equal(125, first.Series!.ExpectedOutputCount);
            Assert.Equal(125, first.Series.RealizedOutputCount);
            Assert.Equal(Enumerable.Range(1, 125), first.Series.Points.Select(point => point.OriginalFittingEndpointCoordinate));
            Assert.Equal(124, second.Series!.ExpectedOutputCount);
            Assert.Equal(124, second.Series.RealizedOutputCount);
            Assert.Equal(Enumerable.Range(2, 124), second.Series.Points.Select(point => point.OriginalFittingEndpointCoordinate));
            Assert.Equal(transformed.TransformedSignal.EffectiveSignalIdentity, Metric(signal, "aetherion.descriptive.signal.mean.v1").EffectiveSignalIdentity);
            Assert.Equal(transformed.TransformedSignal.SourceMappings, Metric(signal, "aetherion.descriptive.signal.mean.v1").OriginalCoordinateSupport);
            Assert.Equal(transformed.TransformedSignal.SourceMappings.Select(mapping => mapping.OriginalSessionDate), Metric(signal, "aetherion.descriptive.signal.mean.v1").OriginalCoordinateSupport.Select(mapping => mapping.OriginalSessionDate));
            Assert.Equal(transformed.ResidualSignal.EffectiveSignalIdentity, Metric(residuals, "aetherion.descriptive.residual.mean.v1").EffectiveSignalIdentity);
            Assert.Equal(transformed.ResidualSignal.SourceMappings, Metric(residuals, "aetherion.descriptive.residual.mean.v1").OriginalCoordinateSupport);
            Assert.Equal(100.125m + 300, transformed.OriginalSeries.FittingValues[^1]);
        }

        Assert.Equal(0, results[0].Result!.Metadata.ExternalWarmupObservationCount);
        Assert.Equal(1, results[1].Result!.Metadata.ExternalWarmupObservationCount);
        Assert.Equal(2, results[2].Result!.Metadata.ExternalWarmupObservationCount);
        Assert.Equal(4, results[3].Result!.Metadata.ExternalWarmupObservationCount);
    }

    [Fact]
    public async Task TransformationWorkflow_RejectsContradictoryWarmupAndUsesNoExpandingPrehistory()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 100);
        SignalTransformationConfiguration configuration = SignalTransformationConfiguration.TrailingSimpleMovingAverage(5);
        ObservationDomainPreparationRequest rollingRequest = CreateRequest(
            fixture,
            fixture.Sessions[80],
            windowPolicy: ObservationWindowPolicy.RollingObservationCount,
            rollingCount: 63,
            warmupCount: 0);
        SignalTransformationWorkflow workflow = new();

        SignalTransformationWorkflowResult mismatch = await workflow.ExecuteAsync(
            new SignalTransformationRequest(rollingRequest, configuration),
            new NumericContext());
        ObservationDomainPreparationRequest expandingRequest = CreateRequest(fixture, fixture.Sessions[80]);
        SignalTransformationWorkflowResult expanding = await workflow.ExecuteAsync(
            new SignalTransformationRequest(expandingRequest, configuration),
            new NumericContext());

        Assert.Equal(SignalTransformationStatus.InvalidConfiguration, mismatch.Status);
        Assert.Null(mismatch.Result);
        Assert.Equal("aetherion.a2.signal_transformation.warmup_configuration_mismatch", Assert.Single(mismatch.Diagnostics).Code);
        SignalTransformationResult expanded = Assert.IsType<SignalTransformationResult>(expanding.Result);
        Assert.Equal(SignalTransformationStatus.Succeeded, expanding.Status);
        Assert.Empty(expanded.OriginalSeries.WarmupValues);
        Assert.Equal(4, expanded.OmittedFittingPrefixMappings.Length);
        Assert.Equal(Enumerable.Range(4, expanded.OriginalSeries.FittingValues.Length - 4), expanded.TransformedSignal.OriginalFittingRelativeCoordinates);
        Assert.Equal(fixture.Sessions[80], expanded.TransformedSignal.SourceMappings[^1].OriginalSessionDate);
        DescriptiveMetricOperationResult first = TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(expanded, new NumericContext());
        DescriptiveMetricOperationResult second = TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferences(expanded, new NumericContext());
        Assert.True(first.Succeeded, first.ErrorMessage);
        Assert.True(second.Succeeded, second.ErrorMessage);
        Assert.Equal(Enumerable.Range(5, expanded.TransformedSignal.Count - 1), first.Series!.Points.Select(point => point.OriginalFittingEndpointCoordinate));
        Assert.Equal(Enumerable.Range(6, expanded.TransformedSignal.Count - 2), second.Series!.Points.Select(point => point.OriginalFittingEndpointCoordinate));
    }

    [Fact]
    public async Task TransformationWorkflow_FuturePriceAndAvailabilityMutationsDoNotChangeCausalOutputs()
    {
        using Fixture firstFixture = await CreateFixtureAsync(sessionCount: 140, includeAvailability: true);
        using Fixture changedFixture = await CreateFixtureAsync(
            sessionCount: 140,
            includeAvailability: true,
            alterPricesFromIndex: 81,
            availabilityOverrideIndex: 110,
            availabilityOverride: new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));
        int originIndex = 80;
        DateTimeOffset cutoff = AvailabilityAt(firstFixture.Sessions[originIndex]);
        SignalTransformationConfiguration configuration = SignalTransformationConfiguration.TrailingSimpleMovingAverage(3);

        SignalTransformationResult first = Assert.IsType<SignalTransformationResult>((await new SignalTransformationWorkflow().ExecuteAsync(
            new SignalTransformationRequest(
                CreateRequest(
                    firstFixture,
                    firstFixture.Sessions[originIndex],
                    HistoricalResearchMode.StrictPointInTime,
                    cutoff,
                    ObservationWindowPolicy.RollingObservationCount,
                    63,
                    warmupCount: 2),
                configuration),
            new NumericContext())).Result);
        SignalTransformationResult changed = Assert.IsType<SignalTransformationResult>((await new SignalTransformationWorkflow().ExecuteAsync(
            new SignalTransformationRequest(
                CreateRequest(
                    changedFixture,
                    changedFixture.Sessions[originIndex],
                    HistoricalResearchMode.StrictPointInTime,
                    cutoff,
                    ObservationWindowPolicy.RollingObservationCount,
                    63,
                    warmupCount: 2),
                configuration),
            new NumericContext())).Result);

        Assert.Equal(first.TransformedSignal.Values.ToArray(), changed.TransformedSignal.Values.ToArray());
        Assert.Equal(first.ResidualSignal.Values.ToArray(), changed.ResidualSignal.Values.ToArray());
        Assert.Equal(first.TransformedSignal.SourceMappings.ToArray(), changed.TransformedSignal.SourceMappings.ToArray());
        Assert.Equal(first.ProspectiveTargets.ToArray(), changed.ProspectiveTargets.ToArray());
        Assert.All(first.TransformedSignal.SourceMappings, mapping => Assert.True(mapping.DataAvailableAtUtc <= cutoff));
        var originalDescriptive = AnalyzeDescriptive(first);
        var mutatedDescriptive = AnalyzeDescriptive(changed);
        AssertEquivalent(originalDescriptive.Signal, mutatedDescriptive.Signal);
        AssertEquivalent(originalDescriptive.First, mutatedDescriptive.First);
        AssertEquivalent(originalDescriptive.Second, mutatedDescriptive.Second);
        AssertEquivalent(originalDescriptive.Residuals, mutatedDescriptive.Residuals);
    }

    [Fact]
    public async Task TransformationWorkflow_AppendingEligibleObservationsPreservesPriorCausalOutputs()
    {
        using Fixture initialFixture = await CreateFixtureAsync(sessionCount: 100);
        using Fixture extendedFixture = await CreateFixtureAsync(sessionCount: 110);
        SignalTransformationConfiguration configuration = SignalTransformationConfiguration.TrailingSimpleMovingAverage(3);

        SignalTransformationResult initial = Assert.IsType<SignalTransformationResult>((await new SignalTransformationWorkflow().ExecuteAsync(
            new SignalTransformationRequest(
                CreateRequest(initialFixture, initialFixture.Sessions[80]),
                configuration),
            new NumericContext())).Result);
        SignalTransformationResult extended = Assert.IsType<SignalTransformationResult>((await new SignalTransformationWorkflow().ExecuteAsync(
            new SignalTransformationRequest(
                CreateRequest(extendedFixture, extendedFixture.Sessions[90]),
                configuration),
            new NumericContext())).Result);

        Assert.True(extended.TransformedSignal.Count > initial.TransformedSignal.Count);
        Assert.Equal(
            initial.TransformedSignal.Values.ToArray(),
            extended.TransformedSignal.Values.Take(initial.TransformedSignal.Count).ToArray());
        Assert.Equal(
            initial.ResidualSignal.Values.ToArray(),
            extended.ResidualSignal.Values.Take(initial.ResidualSignal.Count).ToArray());
        Assert.Equal(
            initial.TransformedSignal.OriginalFittingRelativeCoordinates.ToArray(),
            extended.TransformedSignal.OriginalFittingRelativeCoordinates.Take(initial.TransformedSignal.Count).ToArray());
        Assert.Equal(
            initial.TransformedSignal.SourceMappings.Select(item => item.OriginalSessionDate),
            extended.TransformedSignal.SourceMappings.Take(initial.TransformedSignal.Count).Select(item => item.OriginalSessionDate));

        DescriptiveMetricOperationResult initialDifferences = TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(initial, new NumericContext());
        DescriptiveMetricOperationResult extendedDifferences = TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(extended, new NumericContext());
        DescriptiveMetricOperationResult initialSecondDifferences = TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferences(initial, new NumericContext());
        DescriptiveMetricOperationResult extendedSecondDifferences = TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferences(extended, new NumericContext());
        Assert.True(initialDifferences.Succeeded, initialDifferences.ErrorMessage);
        Assert.True(extendedDifferences.Succeeded, extendedDifferences.ErrorMessage);
        Assert.True(initialSecondDifferences.Succeeded, initialSecondDifferences.ErrorMessage);
        Assert.True(extendedSecondDifferences.Succeeded, extendedSecondDifferences.ErrorMessage);
        Assert.Equal(initialDifferences.Series!.Points.Select(point => point.OriginalFittingEndpointCoordinate),
            extendedDifferences.Series!.Points.Take(initialDifferences.Series.Points.Length).Select(point => point.OriginalFittingEndpointCoordinate));
        Assert.Equal(initialDifferences.Series.Points.Select(point => point.Value),
            extendedDifferences.Series.Points.Take(initialDifferences.Series.Points.Length).Select(point => point.Value));
        Assert.Equal(initialSecondDifferences.Series!.Points.Select(point => point.OriginalFittingEndpointCoordinate),
            extendedSecondDifferences.Series!.Points.Take(initialSecondDifferences.Series.Points.Length).Select(point => point.OriginalFittingEndpointCoordinate));
        Assert.Equal(initialSecondDifferences.Series.Points.Select(point => point.Value),
            extendedSecondDifferences.Series.Points.Take(initialSecondDifferences.Series.Points.Length).Select(point => point.Value));
        Assert.NotEqual(initialDifferences.Metrics.Single(metric => metric.Identifier == "aetherion.descriptive.signal.mean-absolute-first-difference.v1").ExpectedSampleCount,
            extendedDifferences.Metrics.Single(metric => metric.Identifier == "aetherion.descriptive.signal.mean-absolute-first-difference.v1").ExpectedSampleCount);
    }

    [Fact]
    public async Task TransformationWorkflow_ExcludesDelayedObservationAndRetainsGenuineGapMetadata()
    {
        using Fixture delayedFixture = await CreateFixtureAsync(
            sessionCount: 320,
            includeAvailability: true,
            availabilityOverrideIndex: 280,
            availabilityOverride: new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));
        SignalTransformationWorkflowResult delayed = await new SignalTransformationWorkflow().ExecuteAsync(
            new SignalTransformationRequest(
                CreateRequest(
                    delayedFixture,
                    delayedFixture.Sessions[300],
                    HistoricalResearchMode.StrictPointInTime,
                    AvailabilityAt(delayedFixture.Sessions[300]),
                    ObservationWindowPolicy.RollingObservationCount,
                    63,
                    warmupCount: 2),
                SignalTransformationConfiguration.TrailingSimpleMovingAverage(3)),
            new NumericContext());
        using Fixture gapFixture = await CreateFixtureAsync(sessionCount: 320, omittedSessionIndices: [280]);
        SignalTransformationWorkflowResult gap = await new SignalTransformationWorkflow().ExecuteAsync(
            new SignalTransformationRequest(
                CreateRequest(
                    gapFixture,
                    gapFixture.Sessions[300],
                    windowPolicy: ObservationWindowPolicy.RollingObservationCount,
                    rollingCount: 63,
                    warmupCount: 2,
                    gapPolicy: ObservationGapPolicy.CompressEligibleObservations),
                SignalTransformationConfiguration.TrailingSimpleMovingAverage(3)),
            new NumericContext());

        SignalTransformationResult delayedResult = Assert.IsType<SignalTransformationResult>(delayed.Result);
        Assert.DoesNotContain(delayedResult.TransformedSignal.SourceMappings, item => item.OriginalSessionDate == delayedFixture.Sessions[280]);
        Assert.Contains(delayedResult.OriginalSeries.Diagnostics, item => item.Code.EndsWith("observation_unavailable_at_cutoff", StringComparison.Ordinal)
            && item.SessionDate == delayedFixture.Sessions[280]);
        DescriptiveMetricOperationResult delayedDifferences = TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(delayedResult, new NumericContext());
        Assert.True(delayedDifferences.Succeeded, delayedDifferences.ErrorMessage);
        Assert.DoesNotContain(delayedDifferences.Series!.Points, point => point.SourceMapping.OriginalSessionDate == delayedFixture.Sessions[280]);
        SignalTransformationResult gapResult = Assert.IsType<SignalTransformationResult>(gap.Result);
        Assert.Equal(new[] { gapFixture.Sessions[280] }, gapResult.OriginalSeries.MissingExpectedSessions.ToArray());
        Assert.DoesNotContain(gapResult.TransformedSignal.SourceMappings, item => item.OriginalSessionDate == gapFixture.Sessions[280]);
        Assert.Equal(63, gapResult.TransformedSignal.Count);
        DescriptiveMetricOperationResult gapDifferences = TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(gapResult, new NumericContext());
        Assert.True(gapDifferences.Succeeded, gapDifferences.ErrorMessage);
        Assert.DoesNotContain(gapDifferences.Series!.Points, point => point.SourceMapping.OriginalSessionDate == gapFixture.Sessions[280]);
        Assert.Contains(gapDifferences.Series.Points.Zip(gapDifferences.Series.Points.Skip(1)), pair =>
            pair.First.SourceMapping.OriginalSessionDate == gapFixture.Sessions[279]
            && pair.Second.SourceMapping.OriginalSessionDate == gapFixture.Sessions[281]
            && pair.Second.OriginalFittingEndpointCoordinate - pair.First.OriginalFittingEndpointCoordinate == 1);
        Assert.Equal("USD/normalized-adjusted-close", gapDifferences.Metrics.Single(metric => metric.Identifier == "aetherion.descriptive.signal.first-difference.v1").NumericalUnit);
    }

    [Fact]
    public async Task TransformationWorkflow_PreservesTensorSpaceBudgetFailureWithoutPartialResult()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 100);
        SignalTransformationWorkflowResult outcome = await new SignalTransformationWorkflow().ExecuteAsync(
            new SignalTransformationRequest(
                CreateRequest(
                    fixture,
                    fixture.Sessions[80],
                    windowPolicy: ObservationWindowPolicy.RollingObservationCount,
                    rollingCount: 63,
                    warmupCount: 2),
                SignalTransformationConfiguration.TrailingSimpleMovingAverage(3)),
            new NumericContext(budget: new NumericBudget(1, 1, TimeSpan.FromMinutes(1))));

        Assert.Equal(SignalTransformationStatus.ResourceBudgetFailure, outcome.Status);
        Assert.Null(outcome.Result);
        Assert.Equal("smoothing.resource_budget_exceeded", Assert.Single(outcome.Diagnostics).Code);
    }

    [Fact]
    public async Task TransformationWorkflow_PropagatesCancellationAtApplicationBoundary()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 100);
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new SignalTransformationWorkflow().ExecuteAsync(
            new SignalTransformationRequest(
                CreateRequest(fixture, fixture.Sessions[80]),
                SignalTransformationConfiguration.Identity),
            new NumericContext(),
            cancellation.Token));
    }

    [Fact]
    public async Task TransformationWorkflow_LinksDistinctCancellationTokensBeforePreparation()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 100);
        using CancellationTokenSource applicationCancellation = new();
        using CancellationTokenSource contextCancellation = new();
        bool observedLinkedToken = false;
        SignalTransformationWorkflow workflow = new(
            new ObservationDomainPreparationWorkflow(),
            (checkpoint, effectiveToken) =>
            {
                if (checkpoint == "after-preparation")
                {
                    Assert.True(effectiveToken.CanBeCanceled);
                    Assert.NotEqual(applicationCancellation.Token, effectiveToken);
                    Assert.NotEqual(contextCancellation.Token, effectiveToken);
                    observedLinkedToken = true;
                    applicationCancellation.Cancel();
                }
            });

        OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => workflow.ExecuteAsync(
            new SignalTransformationRequest(CreateRequest(fixture, fixture.Sessions[80])),
            new NumericContext(cancellationToken: contextCancellation.Token),
            applicationCancellation.Token));

        Assert.True(observedLinkedToken);
        Assert.True(exception.CancellationToken.IsCancellationRequested);
    }

    [Fact]
    public async Task TransformationWorkflow_ContextCancellationAtPublicationDoesNotReturnSuccess()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 100);
        using CancellationTokenSource contextCancellation = new();
        bool observedPublicationCheckpoint = false;
        SignalTransformationWorkflow workflow = new(
            new ObservationDomainPreparationWorkflow(),
            (checkpoint, _) =>
            {
                if (checkpoint == "before-success-publication")
                {
                    observedPublicationCheckpoint = true;
                    contextCancellation.Cancel();
                }
            });

        OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => workflow.ExecuteAsync(
            new SignalTransformationRequest(CreateRequest(fixture, fixture.Sessions[80])),
            new NumericContext(cancellationToken: contextCancellation.Token)));

        Assert.True(observedPublicationCheckpoint);
        Assert.True(exception.CancellationToken.IsCancellationRequested);
    }

    [Fact]
    public async Task ExpandingHistory_PreservesDecimalsCoordinatesAndSourceMapping_AndIsDeterministic()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 100);
        DateOnly origin = fixture.Sessions[80];
        ObservationDomainPreparationResult first = await PrepareAsync(fixture, origin);
        ObservationDomainPreparationResult second = await PrepareAsync(fixture, origin);

        ObservationDomainSeries series = Assert.IsType<ObservationDomainSeries>(first.Series);
        ObservationDomainSeries repeated = Assert.IsType<ObservationDomainSeries>(second.Series);
        Assert.Equal(ObservationDomainPreparationStatus.Ready, first.Status);
        Assert.Equal(81, series.ObservationCount);
        Assert.Equal(Enumerable.Range(0, 81), series.FittingCoordinates);
        Assert.Equal(Enumerable.Range(0, 81).Select(index => 100.125m + index), series.FittingValues);
        Assert.Equal(Enumerable.Range(0, 81).Select(index => fixture.Sessions[index]), series.FittingMappings.Select(item => item.OriginalSessionDate));
        Assert.Equal(Enumerable.Range(0, 81).Select(index => index + 2), series.FittingMappings.Select(item => item.SourceRowNumber));
        Assert.Equal("observation-domain-v1", series.CoordinatePolicyIdentifier);
        Assert.Equal(1, series.CoordinatePolicyVersion);
        Assert.Equal(series.FittingValues.ToArray(), repeated.FittingValues.ToArray());
        Assert.Equal(series.FittingMappings.ToArray(), repeated.FittingMappings.ToArray());
        Assert.Equal(series.ProspectiveTargets.ToArray(), repeated.ProspectiveTargets.ToArray());
        Assert.Equal(fixture.ImportId, series.Metadata.HistoricalImportId);
        Assert.Equal("synthetic-observation-domain-fixture", series.Metadata.SourceIdentifier);
        Assert.Equal("NYSE", series.Metadata.DeclaredMarket);
        Assert.Equal("America/New_York", series.Metadata.DeclaredTimeZoneId);
        Assert.Equal("USD/normalized-adjusted-close", series.Metadata.NumericalUnit);
    }

    [Theory]
    [InlineData(63)]
    [InlineData(126)]
    [InlineData(252)]
    public async Task RollingWindow_UsesExactlyTheRequestedEligibleObservationCount(int count)
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 320);
        int originIndex = 300;
        ObservationDomainPreparationResult result = await PrepareAsync(
            fixture,
            fixture.Sessions[originIndex],
            windowPolicy: ObservationWindowPolicy.RollingObservationCount,
            rollingCount: count);

        ObservationDomainSeries series = Assert.IsType<ObservationDomainSeries>(result.Series);
        Assert.Equal(count, series.ObservationCount);
        Assert.Equal(Enumerable.Range(0, count), series.FittingCoordinates);
        Assert.Equal(fixture.Sessions.Skip(originIndex - count + 1).Take(count), series.FittingMappings.Select(item => item.OriginalSessionDate));
        Assert.Equal(100.125m + originIndex - count + 1, series.FittingValues[0]);
        Assert.Equal(100.125m + originIndex, series.FittingValues[^1]);
        Assert.Equal(count, series.Metadata.EffectiveFittingObservationCount);
        Assert.Equal(count, series.Metadata.RequestedFittingObservationCount);
    }

    [Fact]
    public async Task RollingWindow_ReportsInsufficientHistoryInsteadOfShorteningTheRequest()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 40);
        ObservationDomainPreparationResult result = await PrepareAsync(
            fixture,
            fixture.Sessions[20],
            windowPolicy: ObservationWindowPolicy.RollingObservationCount,
            rollingCount: 63);

        Assert.Equal(ObservationDomainPreparationStatus.InsufficientHistory, result.Status);
        Assert.Null(result.Series);
        Assert.Contains(result.Diagnostics, item => item.Code.EndsWith("insufficient_fitting_history", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public async Task RollingWindow_SeparatesRequestedWarmupFromFittingCoordinates(int warmupCount)
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 140);
        int originIndex = 100;
        ObservationDomainSeries series = Assert.IsType<ObservationDomainSeries>((await PrepareAsync(
            fixture,
            fixture.Sessions[originIndex],
            windowPolicy: ObservationWindowPolicy.RollingObservationCount,
            rollingCount: 63,
            warmupCount: warmupCount)).Series);

        Assert.Equal(63, series.ObservationCount);
        Assert.Equal(warmupCount, series.WarmupValues.Length);
        Assert.Equal(Enumerable.Range(0, 63), series.FittingMappings.Select(item => item.NumericalCoordinate));
        Assert.Equal(Enumerable.Range(-warmupCount, warmupCount), series.WarmupMappings.Select(item => item.NumericalCoordinate));
        Assert.Equal(fixture.Sessions.Skip(originIndex - 62 - warmupCount).Take(warmupCount), series.WarmupMappings.Select(item => item.OriginalSessionDate));
        Assert.Equal(fixture.Sessions.Skip(originIndex - 62).Take(63), series.FittingMappings.Select(item => item.OriginalSessionDate));
        Assert.Empty(series.WarmupMappings.Select(item => item.SourceRowNumber).Intersect(series.FittingMappings.Select(item => item.SourceRowNumber)));
        Assert.Equal(warmupCount == 0 ? null : fixture.Sessions[originIndex - 62 - warmupCount], series.Metadata.WarmupStartSession);
        Assert.Equal(warmupCount == 0 ? null : fixture.Sessions[originIndex - 63], series.Metadata.WarmupEndSession);
    }

    [Fact]
    public async Task RollingWindow_ReportsInsufficientWarmupWithoutReducingIt()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 80);
        ObservationDomainPreparationResult result = await PrepareAsync(
            fixture,
            fixture.Sessions[62],
            windowPolicy: ObservationWindowPolicy.RollingObservationCount,
            rollingCount: 63,
            warmupCount: 1);

        Assert.Equal(ObservationDomainPreparationStatus.InsufficientWarmup, result.Status);
        Assert.Null(result.Series);
    }

    [Theory]
    [InlineData(40, 0, 80)]
    [InlineData(16, 4, 80)]
    [InlineData(90, 0, 80)]
    public async Task UnsupportedSourceRevision_ReturnsStructuredFailureWithSourceLocation(
        int invalidRevisionIndex,
        int warmupCount,
        int originIndex)
    {
        using Fixture fixture = await CreateFixtureAsync(
            sessionCount: 100,
            includeAvailability: true,
            providerRevisionOverrideIndex: invalidRevisionIndex,
            providerRevisionOverride: "provider\rrevision");
        ObservationDomainPreparationResult result = await PrepareAsync(
            fixture,
            fixture.Sessions[originIndex],
            windowPolicy: ObservationWindowPolicy.RollingObservationCount,
            rollingCount: 63,
            warmupCount: warmupCount);

        Assert.Equal(ObservationDomainPreparationStatus.InvalidSource, result.Status);
        Assert.Null(result.Series);
        ObservationDomainDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(fixture.Sessions[invalidRevisionIndex], diagnostic.SessionDate);
        Assert.Equal(invalidRevisionIndex + 2, diagnostic.SourceRowNumber);
        Assert.Equal("aetherion.a2.observation_domain.provider_revision_invalid", diagnostic.Code);
    }

    [Fact]
    public async Task CorruptedVerifiedImport_IsRejectedBeforeObservationPreparation()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 100);
        string sourcePath = Path.Combine(
            fixture.StorePath,
            "historical-data",
            "imports",
            fixture.ImportId,
            "source.csv");
        await File.AppendAllTextAsync(sourcePath, "tampered");

        ObservationDomainPreparationResult result = await new ObservationDomainPreparationWorkflow()
            .PrepareAsync(CreateRequest(fixture, fixture.Sessions[80]));

        Assert.Equal(ObservationDomainPreparationStatus.InvalidSource, result.Status);
        Assert.Null(result.Series);
        Assert.Contains(result.Diagnostics, item => item.Code.EndsWith("import_corrupt", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExpandingHistory_ReportsItsWarmupBoundaryExplicitly()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 80);
        ObservationDomainPreparationResult result = await PrepareAsync(fixture, fixture.Sessions[40], warmupCount: 1);

        Assert.Equal(ObservationDomainPreparationStatus.InsufficientWarmup, result.Status);
        Assert.Null(result.Series);
        Assert.Contains(result.Diagnostics, item => item.Message.Contains("precede the available eligible history", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GapCompression_ReportsMissingSessionAndDoesNotFabricateSamples()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 320, omittedSessionIndices: [280]);
        ObservationDomainPreparationResult result = await PrepareAsync(
            fixture,
            fixture.Sessions[300],
            windowPolicy: ObservationWindowPolicy.RollingObservationCount,
            rollingCount: 63,
            gapPolicy: ObservationGapPolicy.CompressEligibleObservations);

        ObservationDomainSeries series = Assert.IsType<ObservationDomainSeries>(result.Series);
        Assert.Equal(new[] { fixture.Sessions[280] }, series.MissingExpectedSessions.ToArray());
        Assert.Equal(63, series.ObservationCount);
        Assert.DoesNotContain(series.FittingMappings, item => item.OriginalSessionDate == fixture.Sessions[280]);
        Assert.DoesNotContain(series.FittingValues, value => value == 100.125m + 280);
        Assert.Contains(series.Diagnostics, item => item.Code.EndsWith("missing_expected_session_compressed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GapRejection_ReturnsFailureWithoutAPartialSeries()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 320, omittedSessionIndices: [280]);
        ObservationDomainPreparationResult result = await PrepareAsync(
            fixture,
            fixture.Sessions[300],
            windowPolicy: ObservationWindowPolicy.RollingObservationCount,
            rollingCount: 63,
            gapPolicy: ObservationGapPolicy.Reject);

        Assert.Equal(ObservationDomainPreparationStatus.MissingSessionsRejected, result.Status);
        Assert.Null(result.Series);
        Assert.Contains(result.Diagnostics, item => item.SessionDate == fixture.Sessions[280]);
    }

    [Fact]
    public async Task OrdinaryHolidaysWeekendsAndExceptionalClosures_AreNotReportedAsMissingSessions()
    {
        DateOnly exceptionalClosure = new(2023, 1, 19);
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 40, exceptionalClosures: [exceptionalClosure]);
        ObservationDomainSeries series = Assert.IsType<ObservationDomainSeries>((await PrepareAsync(
            fixture,
            fixture.Sessions[9],
            gapPolicy: ObservationGapPolicy.Reject)).Series);

        Assert.Empty(series.MissingExpectedSessions);
        Assert.Equal(
            new DateOnly[] { new(2023, 1, 18), new(2023, 1, 20), new(2023, 1, 23), new(2023, 1, 24), new(2023, 1, 25) },
            series.ProspectiveTargets.Select(item => item.TargetSession));
        Assert.Contains(exceptionalClosure, series.Metadata.ExceptionalCalendarClosures);
    }

    [Fact]
    public async Task SourceOrderNormalization_IsExplicitAndOriginalRowPositionsRemainMapped()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 20, swapFirstTwoSourceRows: true);
        ObservationDomainPreparationResult result = await PrepareAsync(fixture, fixture.Sessions[10]);
        ObservationDomainSeries series = Assert.IsType<ObservationDomainSeries>(result.Series);

        Assert.Equal(fixture.Sessions[0], series.FittingMappings[0].OriginalSessionDate);
        Assert.Equal(fixture.Sessions[1], series.FittingMappings[1].OriginalSessionDate);
        Assert.Equal(3, series.FittingMappings[0].SourceRowNumber);
        Assert.Equal(2, series.FittingMappings[1].SourceRowNumber);
        Assert.Contains(result.SourceQualityDiagnostics, item => item.Code == "csv.source_order_normalized");
    }

    [Fact]
    public async Task MissingOrigin_IsNotSilentlyMovedToAnEarlierObservation()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 100, omittedSessionIndices: [80]);
        ObservationDomainPreparationResult result = await PrepareAsync(fixture, fixture.Sessions[80]);

        Assert.Equal(ObservationDomainPreparationStatus.OriginUnavailable, result.Status);
        Assert.Null(result.Series);
    }

    [Fact]
    public async Task StrictMode_ExcludesDelayedObservationAndRecordsTheReason()
    {
        int originIndex = 100;
        using Fixture fixture = await CreateFixtureAsync(
            sessionCount: 160,
            includeAvailability: true,
            availabilityOverrideIndex: 36,
            availabilityOverride: new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));
        DateTimeOffset cutoff = AvailabilityAt(fixture.Sessions[originIndex]);
        ObservationDomainPreparationResult result = await PrepareAsync(
            fixture,
            fixture.Sessions[originIndex],
            mode: HistoricalResearchMode.StrictPointInTime,
            cutoff: cutoff,
            windowPolicy: ObservationWindowPolicy.RollingObservationCount,
            rollingCount: 63,
            warmupCount: 4);

        ObservationDomainSeries series = Assert.IsType<ObservationDomainSeries>(result.Series);
        Assert.Equal(63, series.ObservationCount);
        Assert.DoesNotContain(series.WarmupMappings, item => item.OriginalSessionDate == fixture.Sessions[36]);
        Assert.Contains(series.Diagnostics, item => item.Code.EndsWith("observation_unavailable_at_cutoff", StringComparison.Ordinal)
            && item.SessionDate == fixture.Sessions[36]);
        Assert.Empty(series.MissingExpectedSessions);
        Assert.All(series.FittingMappings, item => Assert.True(item.DataAvailableAtUtc <= cutoff));
        Assert.All(series.WarmupMappings, item => Assert.True(item.DataAvailableAtUtc <= cutoff));
        Assert.All(series.FittingMappings, item => Assert.Equal(ObservationAvailabilityEvidence.AvailableByCutoff, item.AvailabilityEvidence));
    }

    [Fact]
    public async Task StrictMode_RejectsUnknownAvailabilityInsteadOfTreatingItAsVerified()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 100);
        ObservationDomainPreparationResult result = await PrepareAsync(
            fixture,
            fixture.Sessions[80],
            mode: HistoricalResearchMode.StrictPointInTime,
            cutoff: AvailabilityAt(fixture.Sessions[80]));

        Assert.Equal(ObservationDomainPreparationStatus.ImportRejected, result.Status);
        Assert.Null(result.Series);
    }

    [Fact]
    public async Task RetrospectiveMode_PreservesUnknownAvailabilityAsUnknown()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 100);
        ObservationDomainSeries series = Assert.IsType<ObservationDomainSeries>((await PrepareAsync(fixture, fixture.Sessions[80])).Series);

        Assert.All(series.FittingMappings, item =>
        {
            Assert.Null(item.DataAvailableAtUtc);
            Assert.Equal(ObservationAvailabilityEvidence.RetrospectiveAvailabilityUnknown, item.AvailabilityEvidence);
        });
        Assert.Contains(series.Diagnostics, item => item.Code.EndsWith("retrospective_availability_unknown", StringComparison.Ordinal));
        Assert.Equal(ObservationDomainAdmissionMode.Retrospective, series.Metadata.AdmissionMode);
    }

    [Fact]
    public async Task FuturePricesAndAvailability_DoNotChangeFittingOrTargetMappings()
    {
        using Fixture firstFixture = await CreateFixtureAsync(sessionCount: 140, includeAvailability: true);
        using Fixture changedFixture = await CreateFixtureAsync(
            sessionCount: 140,
            includeAvailability: true,
            alterPricesFromIndex: 81,
            availabilityOverrideIndex: 110,
            availabilityOverride: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        int originIndex = 80;
        DateTimeOffset cutoff = AvailabilityAt(firstFixture.Sessions[originIndex]);
        ObservationDomainSeries first = Assert.IsType<ObservationDomainSeries>((await PrepareAsync(
            firstFixture,
            firstFixture.Sessions[originIndex],
            mode: HistoricalResearchMode.StrictPointInTime,
            cutoff: cutoff,
            windowPolicy: ObservationWindowPolicy.RollingObservationCount,
            rollingCount: 63,
            warmupCount: 4)).Series);
        ObservationDomainSeries changed = Assert.IsType<ObservationDomainSeries>((await PrepareAsync(
            changedFixture,
            changedFixture.Sessions[originIndex],
            mode: HistoricalResearchMode.StrictPointInTime,
            cutoff: cutoff,
            windowPolicy: ObservationWindowPolicy.RollingObservationCount,
            rollingCount: 63,
            warmupCount: 4)).Series);

        Assert.Equal(first.FittingValues.ToArray(), changed.FittingValues.ToArray());
        Assert.Equal(first.WarmupValues.ToArray(), changed.WarmupValues.ToArray());
        Assert.Equal(first.FittingMappings.ToArray(), changed.FittingMappings.ToArray());
        Assert.Equal(first.WarmupMappings.ToArray(), changed.WarmupMappings.ToArray());
        Assert.Equal(first.ProspectiveTargets.ToArray(), changed.ProspectiveTargets.ToArray());
    }

    [Fact]
    public async Task HeldOutMissingOutcome_DoesNotShiftProspectiveTargetDatesOrCoordinates()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 100, omittedSessionIndices: [82]);
        int originIndex = 80;
        ObservationDomainSeries series = Assert.IsType<ObservationDomainSeries>((await PrepareAsync(fixture, fixture.Sessions[originIndex])).Series);

        Assert.Equal(Enumerable.Range(1, 5), series.ProspectiveTargets.Select(item => item.Horizon));
        Assert.Equal(Enumerable.Range(series.ObservationCount, 5), series.ProspectiveTargets.Select(item => item.NumericalCoordinate));
        Assert.Equal("scheduled-session-as-prospective-observation-step-v1", ObservationDomainTarget.CoordinateStepPolicyIdentifier);
        Assert.Equal(
            Enumerable.Range(1, 5).Select(horizon => fixture.Calendar.AddTradingSessions(fixture.Sessions[originIndex], horizon)),
            series.ProspectiveTargets.Select(item => item.TargetSession));
        Assert.Equal(fixture.Sessions[82], series.ProspectiveTargets[1].TargetSession);
    }

    [Fact]
    public async Task TensorSpaceAdapter_UsesFiniteSamplesAndOneObservationUniformInterval()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 100);
        ObservationDomainSeries series = Assert.IsType<ObservationDomainSeries>((await PrepareAsync(fixture, fixture.Sessions[80])).Series);
        SampledSeries sampled = ObservationDomainSampledSeriesAdapter.ToFittingSeries(series);

        Assert.Equal(TimeAxisKind.Uniform, sampled.Axis.Kind);
        Assert.Equal(1d, sampled.Axis.SampleInterval);
        Assert.Equal("observation", sampled.Axis.SampleIntervalUnit);
        Assert.Equal(series.Metadata.NumericalUnit, sampled.ValueUnit);
        Assert.Equal(series.FittingValues.Select(decimal.ToDouble), sampled.Values);
        Assert.All(sampled.Values, value => Assert.True(double.IsFinite(value)));
    }

    [Fact]
    public async Task ResourceLimitIsReportedBeforeAttemptingToLoadAnImport()
    {
        ObservationDomainPreparationRequest request = new(
            Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")),
            HistoricalDatasetArtifactStore.CreateImportId(),
            "US:NYSE:DEMO",
            HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
            HistoricalImportCalendarResolver.UsEquityCalendarVersion,
            HistoricalResearchMode.Retrospective,
            new DateOnly(2023, 1, 3),
            null,
            ObservationWindowPolicy.RollingObservationCount,
            ObservationDomainResourcePolicy.MaximumPreparedObservationCount + 1,
            0,
            ObservationGapPolicy.Reject,
            true);

        ObservationDomainPreparationResult result = await new ObservationDomainPreparationWorkflow().PrepareAsync(request);

        Assert.Equal(ObservationDomainPreparationStatus.ResourceLimit, result.Status);
        Assert.Null(result.Series);
    }

    [Fact]
    public async Task InvalidConfigurationIsExplicit()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 100);
        ObservationDomainPreparationRequest request = CreateRequest(fixture, fixture.Sessions[80]) with { ExpectedInstrumentId = " " };

        ObservationDomainPreparationResult result = await new ObservationDomainPreparationWorkflow().PrepareAsync(request);

        Assert.Equal(ObservationDomainPreparationStatus.InvalidConfiguration, result.Status);
        Assert.Null(result.Series);
    }

    [Fact]
    public async Task CancellationIsPropagated()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 100);
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ObservationDomainPreparationWorkflow()
            .PrepareAsync(CreateRequest(fixture, fixture.Sessions[80]), cancellation.Token));
    }

    [Fact]
    public void DiagnosticMessages_AreSanitizedAndBoundedWithoutLosingCodeOrSourceLocation()
    {
        DateOnly sourceDate = new(2023, 1, 3);
        ObservationDomainDiagnostic diagnostic = new(
            "aetherion.a2.observation_domain.source_error",
            "Provider error\r\n" + new string('x', 1_000),
            ObservationDomainDiagnosticSeverity.Error,
            sourceDate,
            sourceRowNumber: 7);
        ObservationDomainDiagnostic controlOnly = new(
            "aetherion.a2.observation_domain.source_error",
            "\r\n\t",
            ObservationDomainDiagnosticSeverity.Error);

        Assert.Equal("aetherion.a2.observation_domain.source_error", diagnostic.Code);
        Assert.Equal(sourceDate, diagnostic.SessionDate);
        Assert.Equal(7, diagnostic.SourceRowNumber);
        Assert.True(diagnostic.Message.Length <= ObservationDomainDiagnostic.MaximumMessageLength);
        Assert.DoesNotContain(diagnostic.Message, char.IsControl);
        Assert.DoesNotContain(controlOnly.Message, char.IsControl);
        Assert.False(string.IsNullOrWhiteSpace(controlOnly.Message));
    }

    private static (DescriptiveMetricOperationResult Signal, DescriptiveMetricOperationResult First, DescriptiveMetricOperationResult Second, DescriptiveMetricOperationResult Residuals) AnalyzeDescriptive(
        SignalTransformationResult transformation)
    {
        NumericContext context = new();
        return (
            TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(transformation, context),
            TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(transformation, context),
            TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferences(transformation, context),
            TensorSpaceDescriptiveMetricAdapter.AnalyzeResiduals(transformation, context));
    }

    private static DescriptiveMetricValue Metric(DescriptiveMetricOperationResult result, string identifier) =>
        Assert.Single(result.Metrics.Where(metric => metric.Identifier == identifier));

    private static void AssertEquivalent(DescriptiveMetricOperationResult expected, DescriptiveMetricOperationResult actual)
    {
        Assert.Equal(expected.Succeeded, actual.Succeeded);
        Assert.Equal(expected.ErrorCode, actual.ErrorCode);
        Assert.Equal(expected.NumericContext, actual.NumericContext);
        Assert.Equal(expected.Metrics.Length, actual.Metrics.Length);
        for (int index = 0; index < expected.Metrics.Length; index++)
        {
            DescriptiveMetricValue left = expected.Metrics[index];
            DescriptiveMetricValue right = actual.Metrics[index];
            Assert.Equal(left.Identifier, right.Identifier);
            Assert.Equal(left.Version, right.Version);
            Assert.Equal(left.Status, right.Status);
            Assert.Equal(left.Value, right.Value);
            Assert.Equal(left.SampleCount, right.SampleCount);
            Assert.Equal(left.ExpectedSampleCount, right.ExpectedSampleCount);
            Assert.Equal(left.Denominator, right.Denominator);
            Assert.Equal(left.NumericalUnit, right.NumericalUnit);
            Assert.Equal(left.EffectiveSignalIdentity, right.EffectiveSignalIdentity);
            Assert.Equal(left.OriginalCoordinateSupport.ToArray(), right.OriginalCoordinateSupport.ToArray());
            Assert.Equal(left.ExpectedCoordinateSupport.ToArray(), right.ExpectedCoordinateSupport.ToArray());
            Assert.Equal(left.ReasonCode, right.ReasonCode);
        }

        Assert.Equal(expected.Diagnostics.Select(item => (
                item.AlgorithmDescriptor.Id,
                item.AlgorithmDescriptor.Version,
                item.EffectiveOptions,
                item.WorkEstimateVersion,
                item.EstimatedWorkUnits,
                item.MemoryEstimateVersion,
                item.EstimatedAdditionalMemoryBytes,
                item.ErrorCode,
                item.ErrorMessage,
                Warnings: string.Join("|", item.Warnings.Select(warning => warning.Code + ":" + warning.Message)))),
            actual.Diagnostics.Select(item => (
                item.AlgorithmDescriptor.Id,
                item.AlgorithmDescriptor.Version,
                item.EffectiveOptions,
                item.WorkEstimateVersion,
                item.EstimatedWorkUnits,
                item.MemoryEstimateVersion,
                item.EstimatedAdditionalMemoryBytes,
                item.ErrorCode,
                item.ErrorMessage,
                Warnings: string.Join("|", item.Warnings.Select(warning => warning.Code + ":" + warning.Message)))));
        if (expected.Series is null || actual.Series is null)
        {
            Assert.Equal(expected.Series, actual.Series);
            return;
        }

        Assert.Equal(expected.Series.MetricIdentifier, actual.Series.MetricIdentifier);
        Assert.Equal(expected.Series.ExpectedOutputCount, actual.Series.ExpectedOutputCount);
        Assert.Equal(expected.Series.RealizedOutputCount, actual.Series.RealizedOutputCount);
        Assert.Equal(expected.Series.ExpectedCoordinateSupport.ToArray(), actual.Series.ExpectedCoordinateSupport.ToArray());
        Assert.Equal(expected.Series.RealizedCoordinateSupport.ToArray(), actual.Series.RealizedCoordinateSupport.ToArray());
        Assert.Equal(expected.Series.Points.ToArray(), actual.Series.Points.ToArray());
    }

    [Fact]
    public async Task DescriptiveExperimentPreflight_SelectsAllFourConfigurationsOnOneCommonCohort()
    {
        using Fixture fixture = await CreateFixtureAsync(
            sessionCount: 130,
            importIdOverride: "import-00000000000000000000000000000001");
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(fixture.Sessions[124], fixture.Sessions[129], 1));

        DescriptiveExperimentPreflightWorkflow workflow = new();
        DescriptiveExperimentPreflightRequest request = new(fixture.StorePath, specification);
        DescriptiveExperimentPreflightResult first = await workflow.PrepareAsync(request);
        DescriptiveExperimentPreflightResult repeated = await workflow.PrepareAsync(request);

        Assert.True(first.Succeeded, string.Join(";", first.DiagnosticCodes));
        DescriptiveExperimentCohort cohort = Assert.IsType<DescriptiveExperimentCohort>(first.Cohort);
        Assert.True(repeated.Succeeded, string.Join(";", repeated.DiagnosticCodes));
        Assert.Equal(6, cohort.CandidateCount);
        Assert.Equal(1, cohort.CommonCohortEligibleCount);
        Assert.Equal(5, cohort.CommonCohortExcludedCount);
        Assert.Equal(Enumerable.Range(0, 6), cohort.CandidateOrigins.Select(candidate => candidate.CandidateOrdinal));
        Assert.Equal(fixture.Sessions.Skip(124).Take(6), cohort.CandidateOrigins.Select(candidate => candidate.ScheduledOriginDate));
        Assert.Equal([0, 1, 2, 3, 3, 4], cohort.CandidateOrigins.Select(candidate => candidate.Configurations.Count(configuration => configuration.EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible)));
        Assert.Equal(cohort.CandidateOrigins[3].Configurations[0].FittingSupportIdentity, cohort.CandidateOrigins[3].Configurations[3].FittingSupportIdentity);
        Assert.Equal([5, 4, 3, 1], cohort.ConfigurationEligibilityCounts.Select(count => count.EligibleCount));
        Assert.Equal([0, 1, 2, 4], DescriptiveExperimentConfiguration.FixedMatrix.Select(configuration => configuration.RequiredWarmupObservationCount));
        Assert.True(cohort.EligibleOrigins[0].CommonCohortMember);
        Assert.Equal(4, cohort.EligibleOrigins[0].Configurations.Length);
        Assert.All(cohort.EligibleOrigins[0].Configurations, configuration => Assert.Equal(126, configuration.RequiredFittingObservationCount));
        Assert.Single(cohort.EligibleOrigins[0].Configurations.Select(configuration => configuration.FittingSupportIdentity).Distinct());
        Assert.Equal(4, cohort.EligibleOrigins[0].Configurations.Select(configuration => configuration.WarmupSupportIdentity).Distinct().Count());
        Assert.Equal(
        [
            "aetherion.a2.warmup-support.v1:cacd0ceb556b98f5abb8ca1a5704ce64995219c23d4db856df727c535758a722",
            "aetherion.a2.warmup-support.v1:da714dfa1328a6105706c365c6104eaeed1be78b24b65682e046692c775b424a",
            "aetherion.a2.warmup-support.v1:371e90c36872cbb5aa8039e024e9b90bd657cdef59a98b9af3e5c94dced853a4",
            "aetherion.a2.warmup-support.v1:7fe31684666deebd5db70b6e83ee903a43e139aa56c4eec96baafa6c544ae556",
        ],
        cohort.EligibleOrigins[0].Configurations.Select(configuration => configuration.WarmupSupportIdentity));
        DescriptiveExperimentFittingSupport fittingSupport = Assert.IsType<DescriptiveExperimentFittingSupport>(cohort.EligibleOrigins[0].FittingSupport);
        Assert.Equal(Enumerable.Range(4, 126).Select(index => 100.125m + index), fittingSupport.OriginalAdjustedCloseValues);
        Assert.Equal(fixture.Sessions.Skip(4).Take(126), fittingSupport.OriginalCoordinateMappings.Select(mapping => mapping.OriginalSessionDate));
        Assert.Equal(Enumerable.Range(6, 126), fittingSupport.OriginalCoordinateMappings.Select(mapping => mapping.SourceRowNumber));
        Assert.Equal(Enumerable.Range(0, 126), fittingSupport.OriginalCoordinateMappings.Select(mapping => mapping.NumericalCoordinate));
        Assert.All(fittingSupport.OriginalCoordinateMappings, mapping => Assert.Equal(ObservationAvailabilityEvidence.RetrospectiveAvailabilityUnknown, mapping.AvailabilityEvidence));
        Assert.Equal(Enumerable.Range(1, 5), fittingSupport.ProspectiveTargets.Select(target => target.Horizon));
        Assert.Equal(Enumerable.Range(126, 5), fittingSupport.ProspectiveTargets.Select(target => target.NumericalCoordinate));
        Assert.Equal("aetherion.a2.fitting-support.v1:3caf34163209af1991f64b18c8d53cc1b3c40661a4b40c95a8e4848b6347f511", fittingSupport.FittingSupportIdentity);
        Assert.Equal("aetherion.a2.descriptive-preflight-cohort.v1:450f752c25feefae42fb527314422b9169095378c3dc1ecf0b63f7a8a6b63601", cohort.CohortIdentity);
        Assert.Equal(cohort.CohortIdentity, repeated.Cohort!.CohortIdentity);
        Assert.Equal(specification.SpecificationIdentity, repeated.Specification.SpecificationIdentity);
    }

    [Fact]
    public async Task WindowSensitivityPreflight_SharesWindowSnapshotsAndBuildsExpectedSupportWithoutExecution()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 300);
        DateOnly origin = fixture.Sessions[^1];
        WindowSensitivitySpecificationRequest specification = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            new WindowSensitivityOriginScheduleRequest(origin, origin, 1, origin, includeTerminalScheduledOrigin: true));

        WindowSensitivityPreflightResult result = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new WindowSensitivityPreflightRequest(fixture.StorePath, specification));

        Assert.True(result.Succeeded, string.Join(";", result.DiagnosticCodes));
        Assert.Equal(WindowSensitivityPreflightLifecycleStatus.Completed, result.Status);
        WindowSensitivityCandidatePreflight candidate = Assert.Single(result.Candidates);
        Assert.Equal(16, candidate.Configurations.Length);
        Assert.All(candidate.Configurations, cell => Assert.Equal(WindowSensitivityEligibilityStatus.Eligible, cell.EligibilityStatus));
        Assert.Equal(57, candidate.Populations.Length);
        Assert.All(candidate.Populations, population => Assert.Equal(WindowPopulationRealizedState.NotEvaluated, population.RealizedState));
        Assert.Equal(88, candidate.ExpectedSupports.Length);
        Assert.All(candidate.ExpectedSupports, support => Assert.Equal(WindowRealizedSupportState.NotEvaluated, support.RealizedState));

        for (int windowIndex = 0; windowIndex < 4; windowIndex++)
        {
            WindowSensitivityFittingSupportSnapshot shared = Assert.IsType<WindowSensitivityFittingSupportSnapshot>(candidate.Configurations[windowIndex * 4].FittingSupport);
            Assert.All(candidate.Configurations.Skip(windowIndex * 4).Take(4), cell => Assert.Same(shared, cell.FittingSupport));
            Assert.Equal(windowIndex == 3 ? 300 : new[] { 63, 126, 252 }[windowIndex], shared.AdmittedFittingCount);
            Assert.Equal(
                windowIndex == 3 ? new[] { 0, 0, 0, 0 } : new[] { 0, 1, 2, 4 },
                candidate.Configurations.Skip(windowIndex * 4).Take(4).Select(cell => cell.WarmupSupport!.Values.Length));
            Assert.Equal(
                windowIndex == 3 ? new[] { 300, 299, 298, 296 } : Enumerable.Repeat(shared.AdmittedFittingCount, 4),
                candidate.Configurations.Skip(windowIndex * 4).Take(4).Select(cell => cell.ExpectedOutputLength));
            Assert.Equal(
                windowIndex == 3 ? new[] { 0, 1, 2, 4 } : new[] { 0, 0, 0, 0 },
                candidate.Configurations.Skip(windowIndex * 4).Take(4).Select(cell => cell.ExpectedOmittedPrefix));
        }

        Assert.NotSame(candidate.Configurations[0].FittingSupport, candidate.Configurations[4].FittingSupport);
        Assert.NotEqual(candidate.Configurations[0].FittingSupport!.FittingSupportIdentity, candidate.Configurations[4].FittingSupport!.FittingSupportIdentity);
        Assert.Equal(4, candidate.Configurations.Take(4).Select(cell => cell.WarmupSupport!.WarmupSupportIdentity).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(new[] { 63, 63, 62, 61 }, candidate.ExpectedSupports
            .Where(support => support.SupportKey.StartsWith("ALL16-", StringComparison.Ordinal))
            .Select(support => support.OrderedKeys.Length));
        Assert.Equal(new[] { 126, 126, 125, 124 }, candidate.ExpectedSupports
            .Where(support => support.SupportKey.StartsWith("C03-W03-W02-E01-", StringComparison.Ordinal))
            .Select(support => support.OrderedKeys.Length));
        Assert.Equal(new[] { 126, 126, 125, 124 }, candidate.ExpectedSupports
            .Where(support => support.SupportKey.StartsWith("C03-W04-W02-E01-", StringComparison.Ordinal))
            .Select(support => support.OrderedKeys.Length));
        WindowExpectedSupportPoint firstAll16Difference = candidate.ExpectedSupports
            .Single(support => support.SupportKey == "ALL16-first-differences")
            .OrderedKeys
            .OrderBy(point => point.OrderedOperands.First(operand => operand.ConfigurationIndex == 0).SourceMapping.OriginalSessionDate)
            .First();
        WindowExpectedSupportOperand shortWindowOperand = firstAll16Difference.OrderedOperands.First(operand => operand.ConfigurationIndex == 0);
        WindowExpectedSupportOperand expandingOperand = firstAll16Difference.OrderedOperands.First(operand => operand.ConfigurationIndex == 12);
        Assert.Equal(shortWindowOperand.SourceMapping.OriginalSessionDate, expandingOperand.SourceMapping.OriginalSessionDate);
        Assert.Equal(shortWindowOperand.SourceMapping.NumericalCoordinate, shortWindowOperand.ExpectedResultSeriesLocalIndex);
        Assert.Equal(expandingOperand.SourceMapping.NumericalCoordinate, expandingOperand.ExpectedResultSeriesLocalIndex);
        Assert.Equal(shortWindowOperand.ExpectedResultSeriesLocalIndex, shortWindowOperand.TransformedValueOperandLocalIndex);
        Assert.Equal(expandingOperand.ExpectedResultSeriesLocalIndex, expandingOperand.FittingRelativeCoordinate);
        Assert.Equal(shortWindowOperand.SourceMapping.NumericalCoordinate + 0.5m, shortWindowOperand.ExpectedNumericalEvaluationCoordinate);
        Assert.Equal(expandingOperand.SourceMapping.NumericalCoordinate + 0.5m, expandingOperand.ExpectedNumericalEvaluationCoordinate);
        Assert.Equal(shortWindowOperand.SourceMapping.NumericalCoordinate + 1, shortWindowOperand.ExpectedAvailabilityCoordinate);
        Assert.Equal(expandingOperand.SourceMapping.NumericalCoordinate + 1, expandingOperand.ExpectedAvailabilityCoordinate);
        Assert.Equal(1, result.ExpectedRetentionCounts!.CandidateRecords);
        Assert.Equal(1, result.ActualRetentionCounts!.CandidateRecords);
        Assert.Equal(result.ActualRetentionCounts.ExpectedSupportOperandOccurrences, result.ActualRetentionCounts.ExpectedSupportSourceMappingReferences);
        Assert.Equal(result.ActualRetentionCounts.ExpectedSupportOperandOccurrences, result.ActualRetentionCounts.ExpectedSupportConfigurationIndexReferences);
        Assert.Equal(
            candidate.Configurations.Sum(cell => cell.DiagnosticCodes.Length + cell.WarningCodes.Length) + candidate.ExclusionReasonCodes.Length,
            result.ActualRetentionCounts.DiagnosticReferenceOccurrences);
        Assert.Equal(candidate.Configurations.Sum(cell => cell.WarningCodes.Length), result.ActualRetentionCounts.WarningReferenceOccurrences);
        Assert.Equal(42_056, result.ActualRetentionCounts.ExpectedSupportOperandOccurrences);
        Assert.Equal(65_842, result.ActualRetentionCounts.TemporarySupportIndexOperandOccurrences);
        Assert.Equal(8_775, result.ActualRetentionCounts.PeakTemporarySupportIndexOperandEntries);
        Assert.NotNull(result.PreflightIdentity);
        AssertWindowSensitivityCanonicalJsonStructures(result, candidate);
    }

    private static void AssertWindowSensitivityCanonicalJsonStructures(
        WindowSensitivityPreflightResult result,
        WindowSensitivityCandidatePreflight candidate)
    {
        static void AssertPropertyOrder(JsonElement value, params string[] expected) =>
            Assert.Equal(expected, value.EnumerateObject().Select(property => property.Name));

        static void AssertDigest(string schema, string payload, string identity)
        {
            byte[] bytes = new UTF8Encoding(false, true).GetBytes(payload);
            string expected = schema + ":" + Convert.ToHexStringLower(SHA256.HashData(bytes));
            Assert.Equal(expected, identity);
        }

        WindowSensitivitySpecification specification = Assert.IsType<WindowSensitivitySpecification>(result.Specification);
        string specificationJson = WindowSensitivityIdentity.TraceSpecificationCanonicalJson(specification);
        using (JsonDocument document = JsonDocument.Parse(specificationJson))
        {
            AssertPropertyOrder(document.RootElement,
                "canonicalization", "schema", "schemaVersion", "source", "admission", "schedulePolicy", "resolvedCandidates",
                "configurationMatrix", "admissionRules", "inventories", "numericContext", "executionPolicy", "dependency", "resources");
            AssertPropertyOrder(document.RootElement.GetProperty("source"),
                "importId", "contentFingerprint", "sourceChecksum", "instrumentId", "symbol", "exchange", "currency", "assetType",
                "sourceIdentifier", "datasetIdentifier", "priceBasis", "adjustmentPolicy", "adjustmentMethodology", "availabilityPolicy",
                "historicalEvidenceIndependentlyVerified", "sourceRevision", "sourceRetrievedAtUtc");
        }
        AssertDigest(WindowSensitivitySpecification.SchemaIdentifier, specificationJson, specification.SpecificationIdentity);

        foreach (int windowIndex in new[] { 0, 3 })
        {
            WindowSensitivityConfigurationPreflight cell = candidate.Configurations[windowIndex * 4];
            WindowSensitivityFittingSupportSnapshot fitting = Assert.IsType<WindowSensitivityFittingSupportSnapshot>(cell.FittingSupport);
            WindowSensitivityWarmupSupport fittingSeriesWarmup = Assert.IsType<WindowSensitivityWarmupSupport>(cell.WarmupSupport);
            ObservationDomainSeries series = new(
                fitting.FittingValues,
                fitting.FittingMappings,
                fittingSeriesWarmup.Values,
                fittingSeriesWarmup.Mappings,
                fitting.ProspectiveTargets,
                [],
                [],
                fitting.Metadata);
            string fittingJson = WindowSensitivityIdentity.TraceFittingSupportCanonicalJson(cell.Configuration.Window, series);
            using (JsonDocument document = JsonDocument.Parse(fittingJson))
            {
                AssertPropertyOrder(document.RootElement, "schema", "window", "metadata", "fitting", "targets");
                JsonElement metadata = document.RootElement.GetProperty("metadata");
                AssertPropertyOrder(metadata,
                    "importId", "importFingerprint", "sourceChecksum", "sourceIdentifier", "datasetIdentifier", "providerRevisionIdentifier",
                    "sourceRetrievedAtUtc", "instrumentId", "symbol", "exchange", "currency", "assetType", "priceBasis", "adjustmentPolicy",
                    "adjustmentMethodology", "availabilityPolicy", "declaredMarket", "declaredTimeZoneId", "historicalEvidenceIndependentlyVerified",
                    "calendarIdentifier", "calendarVersion", "exceptionalClosures", "admissionMode", "gapPolicy", "origin", "cutoffUtc",
                    "fittingCount", "fittingStart");
                Assert.False(metadata.TryGetProperty("fitting", out _));
                Assert.False(metadata.TryGetProperty("targets", out _));
                AssertPropertyOrder(document.RootElement.GetProperty("fitting")[0],
                    "coordinate", "sourceRow", "date", "value", "availableAtUtc", "providerRevision", "availabilityEvidence");
                AssertPropertyOrder(document.RootElement.GetProperty("targets")[0], "horizon", "coordinate", "date");
            }
            AssertDigest(WindowSensitivityIdentity.FittingSupportSchemaIdentifier, fittingJson, fitting.FittingSupportIdentity);

            WindowSensitivityWarmupSupport warmup = Assert.IsType<WindowSensitivityWarmupSupport>(
                candidate.Configurations[(windowIndex * 4) + (windowIndex == 0 ? 3 : 0)].WarmupSupport);
            string warmupJson = WindowSensitivityIdentity.TraceWarmupSupportCanonicalJson(
                fitting.FittingSupportIdentity,
                warmup.Values,
                warmup.Mappings);
            using (JsonDocument document = JsonDocument.Parse(warmupJson))
            {
                AssertPropertyOrder(document.RootElement, "schema", "fittingSupportIdentity", "warmup");
                Assert.Equal(windowIndex == 0 ? 4 : 0, document.RootElement.GetProperty("warmup").GetArrayLength());
                if (windowIndex == 0)
                {
                    Assert.Equal(-4, document.RootElement.GetProperty("warmup")[0].GetProperty("coordinate").GetInt32());
                    AssertPropertyOrder(document.RootElement.GetProperty("warmup")[0],
                        "coordinate", "sourceRow", "date", "value", "availableAtUtc", "providerRevision", "availabilityEvidence");
                }
            }
            AssertDigest(WindowSensitivityIdentity.WarmupSupportSchemaIdentifier, warmupJson, warmup.WarmupSupportIdentity);
        }

        WindowExpectedComparisonSupport support = candidate.ExpectedSupports.First(item =>
            item.ExpectedState == WindowExpectedSupportState.Available && !item.OrderedKeys.IsEmpty);
        string supportJson = WindowSensitivityIdentity.TraceExpectedSupportCanonicalJson(
            support.SupportKey,
            support.Role,
            support.Domain,
            support.ConfigurationIndexes,
            support.ExpectedState,
            support.UnavailableReasonCode,
            support.OrderedKeys);
        using (JsonDocument document = JsonDocument.Parse(supportJson))
        {
            AssertPropertyOrder(document.RootElement,
                "schema", "key", "role", "domain", "configurations", "state", "unavailableReason", "keys");
            JsonElement point = document.RootElement.GetProperty("keys")[0];
            AssertPropertyOrder(point, "key", "operands");
            AssertPropertyOrder(point.GetProperty("operands")[0],
                "configurationIndex", "expectedResultSeriesLocalIndex", "transformedValueOperandLocalIndex", "fittingRelativeCoordinate",
                "expectedNumericalEvaluationCoordinate", "expectedAvailabilityCoordinate", "sourceRow", "sessionDate", "availableAtUtc",
                "providerRevision", "availabilityEvidence");
        }
        AssertDigest(WindowSensitivityIdentity.ExpectedSupportSchemaIdentifier, supportJson, support.ExpectedSupportIdentity);

        WindowPopulationEligibility population = candidate.Populations[0];
        string populationJson = WindowSensitivityIdentity.TracePopulationCanonicalJson(
            specification.SpecificationIdentity,
            candidate.Origin.ScheduleOrdinal,
            candidate.Origin.SessionDate,
            population.PopulationKey,
            population.Eligible);
        using (JsonDocument document = JsonDocument.Parse(populationJson))
        {
            AssertPropertyOrder(document.RootElement,
                "schema", "specificationIdentity", "candidateOrdinal", "candidateSession", "populationKey", "expectedEligible");
        }
        AssertDigest(WindowSensitivityIdentity.PopulationSchemaIdentifier, populationJson, population.PopulationIdentity);

        string preflightJson = WindowSensitivityIdentity.TracePreflightCanonicalJson(
            specification,
            result.Candidates,
            result.ExpectedRetentionCounts!,
            result.ActualRetentionCounts!);
        using (JsonDocument document = JsonDocument.Parse(preflightJson))
        {
            AssertPropertyOrder(document.RootElement,
                "schema", "specificationIdentity", "candidates", "expectedRetention", "actualRetention");
            JsonElement candidateJson = document.RootElement.GetProperty("candidates")[0];
            AssertPropertyOrder(candidateJson, "ordinal", "date", "cutoffUtc", "cells", "populations", "expectedSupports");
            AssertPropertyOrder(candidateJson.GetProperty("cells")[0],
                "configuration", "status", "preparationStatus", "exclusion", "admittedCount", "fittingSupportIdentity",
                "warmupSupportIdentity", "expectedOutputLength", "omittedPrefix", "diagnosticsTruncated", "warningsTruncated", "diagnostics", "warnings");
            AssertPropertyOrder(candidateJson.GetProperty("populations")[0], "key", "eligible");
            AssertPropertyOrder(candidateJson.GetProperty("expectedSupports")[0], "key", "identity");
        }
        AssertDigest(WindowSensitivityIdentity.PreflightSchemaIdentifier, preflightJson, result.PreflightIdentity!);
    }

    [Fact]
    public async Task WindowSensitivityExecution_CompletesFixedMatrixAndUsesMatchedRollingRmsSupport()
    {
        decimal[] prices = Enumerable.Range(0, 300).Select(index => 100m + index).ToArray();
        prices[237] = 10_000m;
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 300, adjustedCloseValues: prices);
        DateOnly origin = fixture.Sessions[^1];
        WindowSensitivityPreflightRequest preflightRequest = new(
            fixture.StorePath,
            await CreateWindowSensitivitySpecificationRequestAsync(
                fixture,
                new WindowSensitivityOriginScheduleRequest(origin, origin, 1, origin, includeTerminalScheduledOrigin: true)));
        WindowSensitivityPreflightResult preflight = await new WindowSensitivityPreflightWorkflow().PrepareAsync(preflightRequest);
        Assert.True(preflight.Succeeded, string.Join(";", preflight.DiagnosticCodes));

        WindowSensitivityExecutionWorkflow executionWorkflow = new(
            new TestDependencyEvidenceProvider(),
            static (_, cancellationToken) => cancellationToken.ThrowIfCancellationRequested());
        WindowSensitivityExecutionResult result = await executionWorkflow.ExecuteAsync(
            new WindowSensitivityExecutionRequest(preflightRequest, preflight));

        Assert.True(result.Succeeded, string.Join(";", result.FailureCodes));
        Assert.Equal(WindowSensitivityExecutionLifecycleStatus.Completed, result.Status);
        WindowSensitivityCandidateExecution candidate = Assert.Single(result.Candidates);
        Assert.Equal(16, candidate.Configurations.Length);
        Assert.All(candidate.Configurations, cell => Assert.Equal(WindowSensitivityCellExecutionStatus.Succeeded, cell.Status));
        Assert.Equal(57, candidate.Populations.Length);
        Assert.Equal(88, candidate.RealizedSupports.Length);
        Assert.Equal(12, candidate.C01Comparisons.Length);
        Assert.Equal(12, candidate.C02Comparisons.Length);
        Assert.Equal(24, candidate.C03Comparisons.Length);
        Assert.Equal(1_872, result.Aggregates.Length);
        Assert.All(candidate.C02Comparisons, comparison => Assert.Equal(14, comparison.Metrics.Length));
        WindowSensitivityFullWindowMetric c02ObservationCount = candidate.C02Comparisons.Single(comparison =>
            comparison.AlternateWindow == "W03" && comparison.Transformation == "E01")
            .Metrics.Single(metric => metric.MetricIdentifier == "aetherion.descriptive.signal.observation-count.v1");
        Assert.Equal(126d, c02ObservationCount.ReferenceValue);
        Assert.Equal(252d, c02ObservationCount.ComparisonValue);
        Assert.Equal(126d, c02ObservationCount.SignedDifference);
        Assert.Equal("observation", c02ObservationCount.Unit);
        WindowSensitivityAggregateRecord c02DifferenceAggregate = result.Aggregates.Single(aggregate =>
            aggregate.PopulationKey == "P-C02-W03-W02-E01"
            && aggregate.MetricIdentifier == "aetherion.descriptive.signal.observation-count.v1"
            && aggregate.ValueRole == WindowSensitivityAggregateValueRole.C02SignedDifference);
        Assert.Equal(1, c02DifferenceAggregate.ExpectedOrigins);
        Assert.Equal(1, c02DifferenceAggregate.EligibleOrigins);
        Assert.Equal(1, c02DifferenceAggregate.AttemptedOrigins);
        Assert.Equal(1, c02DifferenceAggregate.SuccessfulOrigins);
        Assert.Equal(126d, c02DifferenceAggregate.Mean);
        Assert.Equal(126d, c02DifferenceAggregate.Minimum);
        Assert.Equal(126d, c02DifferenceAggregate.Maximum);
        Assert.Equal(
            new[] { 63, 63, 62, 61 },
            candidate.RealizedSupports.Where(support => support.Expected.SupportKey.StartsWith("ALL16-", StringComparison.Ordinal))
                .Select(support => support.Points.Length));
        Assert.Equal(
            new[] { 126, 126, 125, 124 },
            candidate.RealizedSupports.Where(support => support.Expected.SupportKey.StartsWith("C03-W03-W02-E01-", StringComparison.Ordinal))
                .Select(support => support.Points.Length));
        Assert.Equal(
            new[] { 63, 63, 63, 63 },
            candidate.Configurations.Take(4).Select(cell => cell.Transformation!.TransformedSignal.Count));
        Assert.Equal(
            new[] { 300, 299, 298, 296 },
            candidate.Configurations.Skip(12).Take(4).Select(cell => cell.Transformation!.TransformedSignal.Count));
        Assert.Equal(2_383_872, WindowSensitivityExecutionResourcePolicy.HardMaximumC01MatchedPoints);
        Assert.Equal(764_928, WindowSensitivityExecutionResourcePolicy.HardMaximumC03PrimaryPoints);
        Assert.StartsWith(WindowSensitivityExecutionIdentity.ExecutionPolicySchema + ":", result.ExecutionPolicyIdentity, StringComparison.Ordinal);
        Assert.StartsWith(WindowSensitivityExecutionIdentity.NumericalResultSchema + ":", result.NumericalResultIdentity, StringComparison.Ordinal);
        Assert.StartsWith(WindowSensitivityExecutionIdentity.ResultContentSchema + ":", result.ResultContentIdentity, StringComparison.Ordinal);
        string numericalIdentity = WindowSensitivityExecutionIdentity.CalculateNumericalResultIdentity(
            result.Specification,
            result.PreflightIdentity!,
            result.Candidates,
            result.Aggregates,
            result.DependencyEvidence!);
        (WindowSensitivityC01Comparison Comparison, int ComparisonIndex, int MetricIndex, WindowSensitivityComparisonMetric Metric) selectedMetric =
            candidate.C01Comparisons
                .SelectMany((comparison, comparisonIndex) => comparison.Metrics
                    .Select((metric, metricIndex) => (Comparison: comparison, ComparisonIndex: comparisonIndex, MetricIndex: metricIndex, Metric: metric)))
                .First(item => item.Metric.Identifier == DescriptiveExperimentComparisonEngine.NetChangeDifferenceMetric
                    && item.Metric.State == WindowSensitivityMetricState.Available);
        ImmutableArray<int> directionCounts = selectedMetric.Metric.DirectionContingencyCounts.IsEmpty
            ? default
            : selectedMetric.Metric.DirectionContingencyCounts;

        WindowSensitivityCandidateExecution ReplaceSelectedMetric(WindowSensitivityComparisonMetric replacement)
        {
            WindowSensitivityC01Comparison changedComparison = new(
                selectedMetric.Comparison.PopulationKey,
                selectedMetric.Comparison.WindowIdentifier,
                selectedMetric.Comparison.TransformedIdentifier,
                selectedMetric.Comparison.Supports,
                selectedMetric.Comparison.Metrics.SetItem(selectedMetric.MetricIndex, replacement));
            return new WindowSensitivityCandidateExecution(
                candidate.Preflight,
                candidate.Configurations,
                candidate.Populations,
                candidate.RealizedSupports,
                candidate.C01Comparisons.SetItem(selectedMetric.ComparisonIndex, changedComparison),
                candidate.C02Comparisons,
                candidate.C03Comparisons);
        }

        WindowSensitivityComparisonMetric changedValueMetric = new(
            selectedMetric.Metric.Identifier,
            selectedMetric.Metric.State,
            selectedMetric.Metric.Value!.Value + 0.125d,
            selectedMetric.Metric.ExpectedCount,
            selectedMetric.Metric.RealizedCount,
            selectedMetric.Metric.Unit,
            null,
            selectedMetric.Metric.Numerator,
            selectedMetric.Metric.Denominator,
            directionCounts,
            selectedMetric.Metric.NumericContext,
            selectedMetric.Metric.NumericalDiagnostics);
        Assert.NotEqual(numericalIdentity, WindowSensitivityExecutionIdentity.CalculateNumericalResultIdentity(
            result.Specification, result.PreflightIdentity!, [ReplaceSelectedMetric(changedValueMetric)], result.Aggregates, result.DependencyEvidence!));
        WindowSensitivityComparisonMetric changedStatusMetric = new(
            selectedMetric.Metric.Identifier,
            WindowSensitivityMetricState.CalculationFailure,
            null,
            selectedMetric.Metric.ExpectedCount,
            selectedMetric.Metric.RealizedCount,
            selectedMetric.Metric.Unit,
            "identity_mutation",
            selectedMetric.Metric.Numerator,
            selectedMetric.Metric.Denominator,
            directionCounts,
            selectedMetric.Metric.NumericContext,
            selectedMetric.Metric.NumericalDiagnostics);
        Assert.NotEqual(numericalIdentity, WindowSensitivityExecutionIdentity.CalculateNumericalResultIdentity(
            result.Specification, result.PreflightIdentity!, [ReplaceSelectedMetric(changedStatusMetric)], result.Aggregates, result.DependencyEvidence!));

        WindowSensitivityAggregateRecord aggregate = result.Aggregates.First(item => item.ExpectedOrigins == 1);
        WindowSensitivityAggregateRecord changedDenominator = new(
            aggregate.AggregateKey,
            aggregate.PopulationKey,
            aggregate.MetricIdentifier,
            aggregate.ValueRole,
            aggregate.Unit,
            aggregate.ExpectedOrigins + 1,
            aggregate.EligibleOrigins,
            aggregate.AttemptedOrigins,
            aggregate.SuccessfulOrigins,
            aggregate.OriginValues.Add(new WindowSensitivityAggregateOriginValue(
                1, WindowSensitivityMetricState.MathematicallyUndefined, null, "identity_mutation")),
            aggregate.SummaryStatus,
            aggregate.Mean,
            aggregate.Minimum,
            aggregate.Maximum,
            aggregate.SummaryFailureCode,
            aggregate.NumericContext,
            aggregate.NumericalDiagnostics);
        WindowSensitivityAggregateRecord[] changedAggregates = result.Aggregates.ToArray();
        changedAggregates[Array.IndexOf(changedAggregates, aggregate)] = changedDenominator;
        Assert.NotEqual(numericalIdentity, WindowSensitivityExecutionIdentity.CalculateNumericalResultIdentity(
            result.Specification, result.PreflightIdentity!, result.Candidates, changedAggregates, result.DependencyEvidence!));

        WindowSensitivityRealizedSupport matchedDifferences = candidate.RealizedSupports.Single(support =>
            support.Expected.SupportKey == "C01-W01-E01-E02-first-differences");
        int identityConfiguration = 0;
        int smaConfiguration = 1;
        double[] identityDifferences = matchedDifferences.Points
            .Select(point => point.EvaluatedValues.Single(value => value.ConfigurationIndex == identityConfiguration))
            .OrderBy(value => value.ResultSeriesLocalIndex)
            .Select(value => value.Value)
            .ToArray();
        DescriptiveScalarRmsResult identityRms = TensorSpaceDescriptiveMetricAdapter.AnalyzeRmsPopulation(
            identityDifferences,
            candidate.Configurations[identityConfiguration].Transformation!.TransformedSignal.NumericalUnit,
            preflight.Specification!.NumericSettings.CreateNumericContext(CancellationToken.None));
        DescriptiveMetricValue smaRms = candidate.Configurations[smaConfiguration].ScalarMetrics.Single(metric =>
            metric.Identifier == "aetherion.descriptive.signal.rms-first-difference.v1");
        WindowSensitivityComparisonMetric roughnessRatio = candidate.C01Comparisons[0].Metrics.Single(metric =>
            metric.Identifier == DescriptiveExperimentComparisonEngine.RoughnessRatioMetric);
        Assert.True(identityRms.Succeeded, identityRms.ErrorMessage);
        Assert.Equal(smaRms.Value!.Value / identityRms.RootMeanSquare!.Value, roughnessRatio.Value!.Value, 12);
        foreach ((int configurationIndex, string transformation) in new[]
        {
            (13, "E02"),
            (14, "E03"),
            (15, "E04"),
        })
        {
            WindowSensitivityRealizedSupport w04MatchedDifferences = candidate.RealizedSupports.Single(support =>
                support.Expected.SupportKey == $"C01-W04-E01-{transformation}-first-differences");
            double[] matchedIdentityValues = w04MatchedDifferences.Points
                .Select(point => point.EvaluatedValues.Single(value => value.ConfigurationIndex == 12))
                .OrderBy(value => value.ResultSeriesLocalIndex)
                .Select(value => value.Value)
                .ToArray();
            double[] matchedAlternateValues = w04MatchedDifferences.Points
                .Select(point => point.EvaluatedValues.Single(value => value.ConfigurationIndex == configurationIndex))
                .OrderBy(value => value.ResultSeriesLocalIndex)
                .Select(value => value.Value)
                .ToArray();
            DescriptiveScalarRmsResult matchedIdentityRms = TensorSpaceDescriptiveMetricAdapter.AnalyzeRmsPopulation(
                matchedIdentityValues,
                candidate.Configurations[12].Transformation!.TransformedSignal.NumericalUnit,
                preflight.Specification!.NumericSettings.CreateNumericContext(CancellationToken.None));
            DescriptiveScalarRmsResult matchedAlternateRms = TensorSpaceDescriptiveMetricAdapter.AnalyzeRmsPopulation(
                matchedAlternateValues,
                candidate.Configurations[configurationIndex].Transformation!.TransformedSignal.NumericalUnit,
                preflight.Specification.NumericSettings.CreateNumericContext(CancellationToken.None));
            Assert.True(matchedIdentityRms.Succeeded, matchedIdentityRms.ErrorMessage);
            Assert.True(matchedAlternateRms.Succeeded, matchedAlternateRms.ErrorMessage);
            int expectedMatchedLength = configurationIndex switch { 13 => 298, 14 => 297, 15 => 295, _ => throw new InvalidOperationException() };
            Assert.Equal(expectedMatchedLength, w04MatchedDifferences.Points.Length);
            DescriptiveMetricValue fullIdentityRms = candidate.Configurations[12].ScalarMetrics.Single(metric =>
                metric.Identifier == "aetherion.descriptive.signal.rms-first-difference.v1");
            Assert.NotEqual(fullIdentityRms.Value!.Value, matchedIdentityRms.RootMeanSquare!.Value);
            WindowSensitivityComparisonMetric w04Ratio = candidate.C01Comparisons.Single(comparison =>
                comparison.WindowIdentifier == "W04" && comparison.TransformedIdentifier == transformation)
                .Metrics.Single(metric => metric.Identifier == DescriptiveExperimentComparisonEngine.RoughnessRatioMetric);
            WindowSensitivityComparisonMetric w04Reduction = candidate.C01Comparisons.Single(comparison =>
                comparison.WindowIdentifier == "W04" && comparison.TransformedIdentifier == transformation)
                .Metrics.Single(metric => metric.Identifier == DescriptiveExperimentComparisonEngine.RoughnessReductionMetric);
            double expectedRatio = matchedAlternateRms.RootMeanSquare!.Value / matchedIdentityRms.RootMeanSquare!.Value;
            Assert.Equal(expectedRatio, w04Ratio.Value!.Value, 12);
            Assert.Equal(1d - expectedRatio, w04Reduction.Value!.Value, 12);

            DescriptiveMetricValue fullAlternateRms = candidate.Configurations[configurationIndex].ScalarMetrics.Single(metric =>
                metric.Identifier == "aetherion.descriptive.signal.rms-first-difference.v1");
            if (candidate.Configurations[configurationIndex].FirstDifferenceMetrics!.Series!.Points.Length == w04MatchedDifferences.Points.Length)
                Assert.Equal(BitConverter.DoubleToInt64Bits(fullAlternateRms.Value!.Value),
                    BitConverter.DoubleToInt64Bits(matchedAlternateRms.RootMeanSquare!.Value));
            else
                Assert.NotEqual(fullAlternateRms.Value!.Value, matchedAlternateRms.RootMeanSquare.Value);
        }
        Assert.Equal(12, result.NumericalOperations.Count(operation =>
            operation.Operation == WindowSensitivityNumericalOperationKind.C01MatchedIdentityRms && operation.AdapterInvoked));
        Assert.Equal(0, result.NumericalOperations.Count(operation =>
            operation.Operation == WindowSensitivityNumericalOperationKind.C01MatchedAlternateRms && operation.AdapterInvoked));
        foreach (WindowSensitivityC01Comparison comparison in candidate.C01Comparisons)
        {
            int alternateIndex = (comparison.WindowIdentifier switch { "W01" => 0, "W02" => 4, "W03" => 8, "W04" => 12, _ => throw new InvalidOperationException() })
                + int.Parse(comparison.TransformedIdentifier.AsSpan(1), System.Globalization.CultureInfo.InvariantCulture) - 1;
            WindowSensitivityRealizedSupport support = comparison.Supports.Single(item => item.Expected.Domain == WindowSupportDomain.FirstDifferences);
            Assert.Equal(Enumerable.Range(0, support.Points.Length), support.Points.Select(point =>
                point.EvaluatedValues.Single(value => value.ConfigurationIndex == alternateIndex).ResultSeriesLocalIndex).Order());
        }
        Assert.Equal(12, result.ActualRetentionCounts.C01MatchedRmsOperations);
        Assert.Equal(2L * 298, result.ActualRetentionCounts.PeakC01RmsScratchEntries);
        Assert.Equal(result.ActualRetentionCounts.AdapterInvocations,
            result.NumericalOperations.LongCount(operation => operation.AdapterInvoked));
        Assert.Equal(result.ActualRetentionCounts.TensorSpaceOperationsReserved,
            result.NumericalOperations.Sum(operation => (long)operation.TensorSpaceOperationReservations));
        Assert.Null(result.ActualRetentionCounts.TensorSpaceOperationAttemptsObserved);
        Assert.Equal(4_096, result.ActualRetentionCounts.IdentityEncodingBufferBytes);

        foreach (WindowSensitivityC01Comparison comparison in candidate.C01Comparisons.Where(item => item.WindowIdentifier == "W04"))
        {
            int alternateIndex = 12 + int.Parse(comparison.TransformedIdentifier.AsSpan(1), System.Globalization.CultureInfo.InvariantCulture) - 1;
            WindowSensitivityRealizedSupport support = comparison.Supports.Single(item => item.Expected.Domain == WindowSupportDomain.FirstDifferences);
            Assert.Equal(new[] { 12, alternateIndex }, support.Expected.ConfigurationIndexes);
            Assert.All(support.Points, point =>
            {
                Assert.Equal(new[] { 12, 12, alternateIndex, alternateIndex },
                    point.Operands.Select(operand => operand.Expected.ConfigurationIndex));
                Assert.Equal(new[] { 2, 2 }, point.Operands.GroupBy(operand => operand.Expected.ConfigurationIndex)
                    .Select(group => group.Count()));
                Assert.All(point.Operands.GroupBy(operand => operand.Expected.ConfigurationIndex), group =>
                {
                    int[] coordinates = group.Select(operand => operand.Expected.FittingRelativeCoordinate).ToArray();
                    Assert.Equal(coordinates[0] + 1, coordinates[1]);
                });
            });
        }

        WindowSensitivityC03Comparison pairC03 = candidate.C03Comparisons.Single(comparison =>
            !comparison.Primary && comparison.AlternateWindow == "W03" && comparison.Transformation == "E01");
        WindowSensitivityC03Comparison primaryC03 = candidate.C03Comparisons.Single(comparison =>
            comparison.Primary && comparison.AlternateWindow == "W03" && comparison.Transformation == "E01");
        WindowSensitivityC03DomainSummary pairLevels = pairC03.Domains.Single(domain => domain.Domain == WindowSupportDomain.Levels);
        WindowSensitivityC03DomainSummary primaryLevels = primaryC03.Domains.Single(domain => domain.Domain == WindowSupportDomain.Levels);
        Assert.Equal(126, pairLevels.RealizedCount);
        Assert.Equal(63, primaryLevels.RealizedCount);
        Assert.Equal(pairLevels.Points.Average(point => point.SignedDifference), pairLevels.Metric.Value!.Value, 12);
        Assert.Equal(primaryLevels.Points.Average(point => point.SignedDifference), primaryLevels.Metric.Value!.Value, 12);
        Assert.All(pairLevels.Points, point =>
        {
            Assert.Equal(WindowSensitivityPredicateState.EstablishedTrue, point.AuthoritativeEndpointMatch);
            Assert.Equal(WindowSensitivityPredicateState.EstablishedTrue, point.CompleteOrderedStencilMatch);
            Assert.Equal(WindowSensitivityPredicateState.EstablishedTrue, point.LocalTransformationContextMatch);
            Assert.Equal(WindowSensitivityPredicateState.EstablishedTrue, point.NumericalAgreement);
            Assert.False(point.UnexpectedExactAgreementViolation);
        });
        foreach (WindowSensitivityC03Comparison primary in candidate.C03Comparisons.Where(comparison => comparison.Primary))
        foreach (WindowSensitivityC03DomainSummary domain in primary.Domains)
        {
            int transformationIndex = int.Parse(primary.Transformation.AsSpan(1), System.Globalization.CultureInfo.InvariantCulture) - 1;
            int alternateIndex = (primary.AlternateWindow switch { "W01" => 0, "W03" => 8, "W04" => 12, _ => throw new InvalidOperationException() })
                + transformationIndex;
            int referenceIndex = 4 + transformationIndex;
            int width = domain.Domain switch
            {
                WindowSupportDomain.Levels or WindowSupportDomain.EndpointAlignedResiduals => 1,
                WindowSupportDomain.FirstDifferences => 2,
                WindowSupportDomain.SecondDifferences => 3,
                _ => throw new InvalidOperationException(),
            };
            WindowSensitivityRealizedSupport all16 = candidate.RealizedSupports.Single(support => support.Expected.SupportKey == "ALL16-" + DomainKey(domain.Domain));
            Assert.Same(all16, domain.SupportEvidence);
            Assert.Equal(WindowExpectedSupportRole.Complete16Matrix, domain.SupportEvidence.Expected.Role);
            Assert.All(domain.Points, point =>
            {
                Assert.Same(all16, point.SupportEvidence);
                Assert.Equal(width * 2, point.OrderedOperands.Length);
                Assert.Equal(
                    Enumerable.Repeat(alternateIndex, width).Concat(Enumerable.Repeat(referenceIndex, width)),
                    point.OrderedOperands.Select(operand => operand.ConfigurationIndex));
                Assert.Equal(
                    new[] { alternateIndex, referenceIndex },
                    point.OrderedOperands.Where((_, index) => index % width == 0).Select(operand => operand.ConfigurationIndex));
                foreach (IGrouping<int, WindowSensitivityComparisonOperand> stencil in point.OrderedOperands.GroupBy(operand => operand.ConfigurationIndex))
                    Assert.Equal(Enumerable.Range(stencil.First().FittingRelativeCoordinate, width), stencil.Select(operand => operand.FittingRelativeCoordinate));
            });
        }

        WindowSensitivityPreflightRequest conflictingRequest = new(
            fixture.StorePath,
            await CreateWindowSensitivitySpecificationRequestAsync(
                fixture,
                new WindowSensitivityOriginScheduleRequest(fixture.Sessions[^2], fixture.Sessions[^2], 1, fixture.Sessions[^2], includeTerminalScheduledOrigin: true)));
        int numericalStartCheckpoints = 0;
        WindowSensitivityExecutionWorkflow rejectingWorkflow = new(
            new TestDependencyEvidenceProvider(),
            (checkpoint, cancellationToken) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (checkpoint == WindowSensitivityExecutionCheckpoint.BeforeCellExecution) numericalStartCheckpoints++;
            });
        WindowSensitivityExecutionResult rejected = await rejectingWorkflow.ExecuteAsync(
            new WindowSensitivityExecutionRequest(conflictingRequest, preflight));
        Assert.Equal(WindowSensitivityExecutionLifecycleStatus.Failed, rejected.Status);
        Assert.Contains("authoritative_schedule_or_specification_mismatch", Assert.Single(rejected.FailureCodes), StringComparison.Ordinal);
        Assert.Equal(0, numericalStartCheckpoints);
    }

    [Fact]
    public async Task WindowSensitivityExecution_ClassifiesAllNineDirectionContingencyCells()
    {
        decimal[] prices = Enumerable.Repeat(10_000m, 300).ToArray();
        int coordinate = 237;
        decimal value = prices[coordinate];
        List<decimal> differences = Enumerable.Repeat(0m, 17).ToList();
        foreach (int identityClass in new[] { -1, 0, 1 })
        foreach (int smoothedClass in new[] { -1, 0, 1 })
        {
            decimal current = identityClass;
            decimal prior = smoothedClass == 0
                ? -current / 4m
                : identityClass == 0 || identityClass == smoothedClass
                    ? smoothedClass
                    : 2m * smoothedClass;
            differences.AddRange(Enumerable.Repeat(prior, 4));
            differences.Add(current);
        }
        Assert.Equal(62, differences.Count);
        for (int index = 0; index < differences.Count; index++)
        {
            value += differences[index];
            prices[coordinate + index + 1] = value;
        }

        using Fixture fixture = await CreateFixtureAsync(sessionCount: 300, adjustedCloseValues: prices);
        DateOnly origin = fixture.Sessions[^1];
        WindowSensitivityPreflightRequest request = new(
            fixture.StorePath,
            await CreateWindowSensitivitySpecificationRequestAsync(
                fixture,
                new WindowSensitivityOriginScheduleRequest(origin, origin, 1, origin, true)));
        WindowSensitivityPreflightResult preflight = await new WindowSensitivityPreflightWorkflow().PrepareAsync(request);
        WindowSensitivityExecutionResult result = await new WindowSensitivityExecutionWorkflow(
            new TestDependencyEvidenceProvider(),
            static (_, token) => token.ThrowIfCancellationRequested())
            .ExecuteAsync(new WindowSensitivityExecutionRequest(request, preflight));

        Assert.True(result.Succeeded, string.Join(";", result.FailureCodes));
        WindowSensitivityComparisonMetric direction = Assert.Single(result.Candidates[0].C01Comparisons.Single(comparison =>
            comparison.WindowIdentifier == "W01" && comparison.TransformedIdentifier == "E04").Metrics,
            metric => metric.Identifier == DescriptiveExperimentComparisonEngine.DirectionAgreementMetric);
        Assert.Equal(9, direction.DirectionContingencyCounts.Length);
        Assert.All(direction.DirectionContingencyCounts, count => Assert.True(count > 0));
        Assert.Equal(direction.RealizedCount, direction.DirectionContingencyCounts.Sum());
    }

    [Fact]
    public async Task WindowSensitivityExecution_PreservesNegativeRoughnessReductionAndExactZeroDenominator()
    {
        decimal[] ramp = Enumerable.Range(0, 300).Select(index => 100m + (index * 0.01m)).ToArray();
        for (int index = 233; index < 237; index++) ramp[index] = 1_000m;
        using Fixture rampFixture = await CreateFixtureAsync(sessionCount: 300, adjustedCloseValues: ramp);
        DateOnly rampOrigin = rampFixture.Sessions[^1];
        WindowSensitivityPreflightRequest rampRequest = new(
            rampFixture.StorePath,
            await CreateWindowSensitivitySpecificationRequestAsync(
                rampFixture,
                new WindowSensitivityOriginScheduleRequest(rampOrigin, rampOrigin, 1, rampOrigin, true)));
        WindowSensitivityPreflightResult rampPreflight = await new WindowSensitivityPreflightWorkflow().PrepareAsync(rampRequest);
        WindowSensitivityExecutionResult rampResult = await new WindowSensitivityExecutionWorkflow(
            new TestDependencyEvidenceProvider(),
            static (_, token) => token.ThrowIfCancellationRequested())
            .ExecuteAsync(new WindowSensitivityExecutionRequest(rampRequest, rampPreflight));

        Assert.True(rampResult.Succeeded, string.Join(";", rampResult.FailureCodes));
        WindowSensitivityComparisonMetric reduction = rampResult.Candidates[0].C01Comparisons.Single(comparison =>
            comparison.WindowIdentifier == "W01" && comparison.TransformedIdentifier == "E04")
            .Metrics.Single(metric => metric.Identifier == DescriptiveExperimentComparisonEngine.RoughnessReductionMetric);
        Assert.Equal(WindowSensitivityMetricState.Available, reduction.State);
        Assert.True(reduction.Value < 0d);

        using Fixture constantFixture = await CreateFixtureAsync(
            sessionCount: 300,
            adjustedCloseValues: Enumerable.Repeat(100m, 300).ToArray());
        DateOnly constantOrigin = constantFixture.Sessions[^1];
        WindowSensitivityPreflightRequest constantRequest = new(
            constantFixture.StorePath,
            await CreateWindowSensitivitySpecificationRequestAsync(
                constantFixture,
                new WindowSensitivityOriginScheduleRequest(constantOrigin, constantOrigin, 1, constantOrigin, true)));
        WindowSensitivityPreflightResult constantPreflight = await new WindowSensitivityPreflightWorkflow().PrepareAsync(constantRequest);
        WindowSensitivityExecutionResult constantResult = await new WindowSensitivityExecutionWorkflow(
            new TestDependencyEvidenceProvider(),
            static (_, token) => token.ThrowIfCancellationRequested())
            .ExecuteAsync(new WindowSensitivityExecutionRequest(constantRequest, constantPreflight));

        Assert.True(constantResult.Succeeded, string.Join(";", constantResult.FailureCodes));
        Assert.All(constantResult.Candidates[0].C01Comparisons.SelectMany(comparison => comparison.Metrics)
            .Where(metric => metric.Identifier is DescriptiveExperimentComparisonEngine.RoughnessRatioMetric
                or DescriptiveExperimentComparisonEngine.RoughnessReductionMetric), metric =>
        {
            Assert.Equal(WindowSensitivityMetricState.MathematicallyUndefined, metric.State);
            Assert.Null(metric.Value);
            Assert.Equal("undefined.zero-denominator", metric.ReasonCode);
        });
    }

    [Fact]
    public async Task WindowSensitivityExecution_ExcludesFailedConfigurationsFromAggregates()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 300);
        DateOnly origin = fixture.Sessions[^1];
        DescriptiveExperimentNumericSettings constrainedNumericSettings = new(
            17,
            1e-10,
            1e-8,
            DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
            DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier,
            1,
            1_048_576,
            30_000);
        WindowSensitivityPreflightRequest request = new(
            fixture.StorePath,
            await CreateWindowSensitivitySpecificationRequestAsync(
                fixture,
                new WindowSensitivityOriginScheduleRequest(origin, origin, 1, origin, true),
                numericSettings: constrainedNumericSettings));
        WindowSensitivityPreflightResult preflight = await new WindowSensitivityPreflightWorkflow().PrepareAsync(request);
        Assert.True(preflight.Succeeded, string.Join(";", preflight.DiagnosticCodes));

        WindowSensitivityExecutionResult result = await new WindowSensitivityExecutionWorkflow(
            new TestDependencyEvidenceProvider(),
            static (_, token) => token.ThrowIfCancellationRequested())
            .ExecuteAsync(new WindowSensitivityExecutionRequest(request, preflight));

        Assert.Equal(WindowSensitivityExecutionLifecycleStatus.CompletedWithFailures, result.Status);
        Assert.All(result.Candidates.Single().Configurations, cell => Assert.Equal(WindowSensitivityCellExecutionStatus.Failed, cell.Status));
        Assert.Contains(result.NumericalOperations, operation => operation.Status == WindowSensitivityNumericalOperationStatus.AttemptedFailed);
        Assert.Contains(result.NumericalOperations, operation => operation.Status == WindowSensitivityNumericalOperationStatus.NotAttempted);
        Assert.Equal(result.ActualRetentionCounts.AdapterInvocations,
            result.NumericalOperations.LongCount(operation => operation.AdapterInvoked));
        Assert.Equal(result.ActualRetentionCounts.TensorSpaceOperationsReserved,
            result.NumericalOperations.Sum(operation => (long)operation.TensorSpaceOperationReservations));
        Assert.All(result.Aggregates, aggregate => Assert.Equal(0, aggregate.SuccessfulOrigins));
        Assert.All(result.Candidates.Single().Populations, population =>
        {
            Assert.Equal(WindowSensitivityPopulationExecutionState.Failed, population.State);
            Assert.False(population.RealizedMember);
            Assert.Equal(
                WindowSensitivityExecutionIdentity.CalculateRealizedPopulationIdentity(
                    population.Eligibility.PopulationIdentity,
                    population.Eligibility.PopulationKey,
                    population.Eligibility.Eligible,
                    population.State),
                population.RealizedPopulationIdentity);
        });
        Assert.All(result.Aggregates.Where(aggregate => aggregate.PopulationKey == "P-MATRIX16-REALIZED"), aggregate =>
            Assert.Equal(0, aggregate.DefinedOrigins));
    }

    [Fact]
    public async Task WindowSensitivityExecution_UsesCandidateWindowTransformationOrder()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 300);
        WindowSensitivityOriginScheduleRequest schedule = new(
            fixture.Sessions[^2],
            fixture.Sessions[^1],
            1,
            fixture.Sessions[^1],
            true);
        WindowSensitivitySpecificationRequest request = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            schedule,
            new WindowSensitivityResourcePolicy(maximumCandidateOrigins: 2, maximumConfigurationRecords: 32));
        WindowSensitivityPreflightResult preflight = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, request));
        Assert.True(preflight.Succeeded, string.Join(";", preflight.DiagnosticCodes));
        Assert.Equal(2, preflight.Candidates.Length);

        WindowSensitivityExecutionResult result = await new WindowSensitivityExecutionWorkflow(
            new TestDependencyEvidenceProvider(),
            static (_, cancellationToken) => cancellationToken.ThrowIfCancellationRequested())
            .ExecuteAsync(new WindowSensitivityExecutionRequest(new(fixture.StorePath, request), preflight));

        Assert.True(result.Succeeded, string.Join(";", result.FailureCodes));
        Assert.Equal(
            Enumerable.Range(0, 2).SelectMany(candidateOrdinal => Enumerable.Range(0, 16)
                .Select(configurationIndex => (CandidateOrdinal: candidateOrdinal, ConfigurationIndex: (int?)configurationIndex))),
            result.NumericalOperations
                .Where(operation => operation.Operation == WindowSensitivityNumericalOperationKind.ConfigurationTransformation)
                .Select(operation => (operation.CandidateOrdinal, operation.ConfigurationIndex)));
    }

    [Fact]
    public async Task WindowSensitivityExecution_OperationalBudgetsDoNotAlterScientificIdentity()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 300);
        DateOnly origin = fixture.Sessions[^1];
        WindowSensitivityOriginScheduleRequest schedule = new(origin, origin, 1, origin, true);
        DescriptiveExperimentNumericSettings baselineSettings = CreateSettings();

        async Task<(WindowSensitivityPreflightResult Preflight, WindowSensitivityExecutionResult Execution)> ExecuteAsync(
            Fixture sourceFixture,
            DescriptiveExperimentNumericSettings settings)
        {
            WindowSensitivityPreflightRequest request = new(
                sourceFixture.StorePath,
                await CreateWindowSensitivitySpecificationRequestAsync(sourceFixture, schedule, numericSettings: settings));
            WindowSensitivityPreflightResult preflight = await new WindowSensitivityPreflightWorkflow().PrepareAsync(request);
            Assert.True(preflight.Succeeded, string.Join(";", preflight.DiagnosticCodes));
            WindowSensitivityExecutionResult execution = await new WindowSensitivityExecutionWorkflow(
                new TestDependencyEvidenceProvider(),
                static (_, cancellationToken) => cancellationToken.ThrowIfCancellationRequested())
                .ExecuteAsync(new WindowSensitivityExecutionRequest(request, preflight));
            Assert.True(execution.Succeeded, string.Join(";", execution.FailureCodes));
            return (preflight, execution);
        }

        (WindowSensitivityPreflightResult Preflight, WindowSensitivityExecutionResult Execution) baseline =
            await ExecuteAsync(fixture, baselineSettings);
        foreach (DescriptiveExperimentNumericSettings variedSettings in new[]
        {
            CreateSettings(maximumWorkUnits: 9_999_999),
            CreateSettings(maximumMemoryBytes: 99_000_000),
            CreateSettings(maximumExecutionMilliseconds: 29_999),
        })
        {
            (WindowSensitivityPreflightResult Preflight, WindowSensitivityExecutionResult Execution) varied =
                await ExecuteAsync(fixture, variedSettings);

            Assert.NotEqual(baseline.Preflight.Specification!.SpecificationIdentity, varied.Preflight.Specification!.SpecificationIdentity);
            Assert.NotEqual(baseline.Preflight.PreflightIdentity, varied.Preflight.PreflightIdentity);
            Assert.NotEqual(baseline.Execution.ExecutionPolicyIdentity, varied.Execution.ExecutionPolicyIdentity);
            Assert.Equal(ContextIdentities(baseline.Execution), ContextIdentities(varied.Execution));
            Assert.Equal(baseline.Execution.NumericalResultIdentity, varied.Execution.NumericalResultIdentity);
            Assert.NotEqual(baseline.Execution.ResultContentIdentity, varied.Execution.ResultContentIdentity);
            AssertScientificEvidenceEqual(baseline.Execution, varied.Execution);
        }

        (WindowSensitivityPreflightResult Preflight, WindowSensitivityExecutionResult Execution) changedNumericContext =
            await ExecuteAsync(fixture, CreateSettings(seed: 18));
        Assert.NotEqual(ContextIdentities(baseline.Execution), ContextIdentities(changedNumericContext.Execution));

        using Fixture changedInputFixture = await CreateFixtureAsync(sessionCount: 300, alterPricesFromIndex: 10);
        (WindowSensitivityPreflightResult Preflight, WindowSensitivityExecutionResult Execution) changedInput =
            await ExecuteAsync(changedInputFixture, baselineSettings);
        Assert.NotEqual(ContextIdentities(baseline.Execution), ContextIdentities(changedInput.Execution));
        Assert.NotEqual(
            baseline.Execution.Candidates.SelectMany(candidate => candidate.Configurations)
                .SelectMany(cell => cell.Transformation!.TransformedSignal.Values.Select(BitConverter.DoubleToInt64Bits)),
            changedInput.Execution.Candidates.SelectMany(candidate => candidate.Configurations)
                .SelectMany(cell => cell.Transformation!.TransformedSignal.Values.Select(BitConverter.DoubleToInt64Bits)));

        static DescriptiveExperimentNumericSettings CreateSettings(
            int seed = 17,
            long maximumWorkUnits = 10_000_000,
            long maximumMemoryBytes = 100_000_000,
            long maximumExecutionMilliseconds = 30_000) => new(
                seed,
                1e-10,
                1e-8,
                DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
                DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier,
                maximumWorkUnits,
                maximumMemoryBytes,
                maximumExecutionMilliseconds);

        static string?[] ContextIdentities(WindowSensitivityExecutionResult result) =>
            result.Candidates.SelectMany(candidate => candidate.C03Comparisons)
                .SelectMany(comparison => comparison.Domains)
                .SelectMany(domain => domain.Points)
                .SelectMany(point => point.LeftOutputContextIdentities.Concat(point.RightOutputContextIdentities))
                .ToArray();

        static void AssertScientificEvidenceEqual(WindowSensitivityExecutionResult expected, WindowSensitivityExecutionResult actual)
        {
            Assert.Equal(expected.Candidates.SelectMany(candidate => candidate.Configurations)
                    .SelectMany(cell => cell.Transformation!.TransformedSignal.Values.Select(BitConverter.DoubleToInt64Bits)),
                actual.Candidates.SelectMany(candidate => candidate.Configurations)
                    .SelectMany(cell => cell.Transformation!.TransformedSignal.Values.Select(BitConverter.DoubleToInt64Bits)));
            Assert.Equal(expected.Candidates.SelectMany(candidate => candidate.Configurations)
                    .SelectMany(cell => cell.Transformation!.ResidualSignal.Values.Select(BitConverter.DoubleToInt64Bits)),
                actual.Candidates.SelectMany(candidate => candidate.Configurations)
                    .SelectMany(cell => cell.Transformation!.ResidualSignal.Values.Select(BitConverter.DoubleToInt64Bits)));
            Assert.Equal(expected.Candidates.SelectMany(candidate => candidate.Configurations)
                    .SelectMany(cell => cell.ScalarMetrics.Select(metric => (metric.Identifier, metric.Status, metric.Value, metric.SampleCount, metric.ExpectedSampleCount, metric.Denominator, metric.NumericalUnit))),
                actual.Candidates.SelectMany(candidate => candidate.Configurations)
                    .SelectMany(cell => cell.ScalarMetrics.Select(metric => (metric.Identifier, metric.Status, metric.Value, metric.SampleCount, metric.ExpectedSampleCount, metric.Denominator, metric.NumericalUnit))));
            Assert.Equal(expected.Candidates.SelectMany(candidate => candidate.Configurations)
                    .SelectMany(cell => cell.DifferenceSeries.SelectMany(series => series.Points.Select(point =>
                        (series.MetricIdentifier, point.LocalNumericalIndex, point.OriginalFittingEndpointCoordinate, point.NumericalEvaluationCoordinate, point.CausalAvailabilityCoordinate, Value: BitConverter.DoubleToInt64Bits(point.Value))))),
                actual.Candidates.SelectMany(candidate => candidate.Configurations)
                    .SelectMany(cell => cell.DifferenceSeries.SelectMany(series => series.Points.Select(point =>
                        (series.MetricIdentifier, point.LocalNumericalIndex, point.OriginalFittingEndpointCoordinate, point.NumericalEvaluationCoordinate, point.CausalAvailabilityCoordinate, Value: BitConverter.DoubleToInt64Bits(point.Value))))));
            Assert.Equal(expected.Candidates.SelectMany(candidate => candidate.Populations.Select(population =>
                    (population.Eligibility.PopulationKey, population.Eligibility.Eligible, population.State, population.RealizedMember))),
                actual.Candidates.SelectMany(candidate => candidate.Populations.Select(population =>
                    (population.Eligibility.PopulationKey, population.Eligibility.Eligible, population.State, population.RealizedMember))));
            Assert.Equal(SupportEvidence(expected), SupportEvidence(actual));
            Assert.Equal(C01Evidence(expected), C01Evidence(actual));
            Assert.Equal(C02Evidence(expected), C02Evidence(actual));
            Assert.Equal(C03Evidence(expected), C03Evidence(actual));
            Assert.Equal(expected.Aggregates.Select(aggregate =>
                    (aggregate.AggregateKey, aggregate.ExpectedOrigins, aggregate.EligibleOrigins, aggregate.AttemptedOrigins, aggregate.SuccessfulOrigins,
                        aggregate.FailedOrigins, aggregate.DefinedOrigins, aggregate.UndefinedOrigins, aggregate.UnavailableOrigins, aggregate.SummaryStatus,
                        Mean: aggregate.Mean is null ? (long?)null : BitConverter.DoubleToInt64Bits(aggregate.Mean.Value),
                        Minimum: aggregate.Minimum is null ? (long?)null : BitConverter.DoubleToInt64Bits(aggregate.Minimum.Value),
                        Maximum: aggregate.Maximum is null ? (long?)null : BitConverter.DoubleToInt64Bits(aggregate.Maximum.Value))),
                actual.Aggregates.Select(aggregate =>
                    (aggregate.AggregateKey, aggregate.ExpectedOrigins, aggregate.EligibleOrigins, aggregate.AttemptedOrigins, aggregate.SuccessfulOrigins,
                        aggregate.FailedOrigins, aggregate.DefinedOrigins, aggregate.UndefinedOrigins, aggregate.UnavailableOrigins, aggregate.SummaryStatus,
                        Mean: aggregate.Mean is null ? (long?)null : BitConverter.DoubleToInt64Bits(aggregate.Mean.Value),
                        Minimum: aggregate.Minimum is null ? (long?)null : BitConverter.DoubleToInt64Bits(aggregate.Minimum.Value),
                        Maximum: aggregate.Maximum is null ? (long?)null : BitConverter.DoubleToInt64Bits(aggregate.Maximum.Value))));
            Assert.Equal(expected.NumericalOperations.Select(operation =>
                    (operation.CandidateOrdinal, operation.ConfigurationIndex, operation.Operation, operation.Status, operation.AdapterInvoked, operation.TensorSpaceOperationReservations)),
                actual.NumericalOperations.Select(operation =>
                    (operation.CandidateOrdinal, operation.ConfigurationIndex, operation.Operation, operation.Status, operation.AdapterInvoked, operation.TensorSpaceOperationReservations)));

            static (string SupportKey, string PointKey, int Configuration, int LocalIndex, long Value)[] SupportEvidence(
                WindowSensitivityExecutionResult result) => result.Candidates
                .SelectMany(candidate => candidate.RealizedSupports)
                .SelectMany(support => support.Points.SelectMany(point => point.Operands.Select(operand =>
                    (support.Expected.SupportKey, point.AuthoritativeKey, operand.Expected.ConfigurationIndex, operand.LocalIndex, BitConverter.DoubleToInt64Bits(operand.Value)))))
                .ToArray();

            static (string Population, string Metric, WindowSensitivityMetricState State, long? Value, int Expected, int Realized, int? Numerator, int? Denominator)[] C01Evidence(
                WindowSensitivityExecutionResult result) => result.Candidates
                .SelectMany(candidate => candidate.C01Comparisons)
                .SelectMany(comparison => comparison.Metrics.Select(metric =>
                    (comparison.PopulationKey, metric.Identifier, metric.State,
                        metric.Value is null ? (long?)null : BitConverter.DoubleToInt64Bits(metric.Value.Value),
                        metric.ExpectedCount, metric.RealizedCount, metric.Numerator, metric.Denominator)))
                .ToArray();

            static (string Population, string Metric, WindowSensitivityMetricState ReferenceState, WindowSensitivityMetricState ComparisonState,
                WindowSensitivityMetricState DifferenceState, long? Reference, long? Comparison, long? Difference)[] C02Evidence(
                WindowSensitivityExecutionResult result) => result.Candidates
                .SelectMany(candidate => candidate.C02Comparisons)
                .SelectMany(comparison => comparison.Metrics.Select(metric =>
                    (comparison.PopulationKey, metric.MetricIdentifier, metric.ReferenceState, metric.ComparisonState, metric.DifferenceState,
                        metric.ReferenceValue is null ? (long?)null : BitConverter.DoubleToInt64Bits(metric.ReferenceValue.Value),
                        metric.ComparisonValue is null ? (long?)null : BitConverter.DoubleToInt64Bits(metric.ComparisonValue.Value),
                        metric.SignedDifference is null ? (long?)null : BitConverter.DoubleToInt64Bits(metric.SignedDifference.Value))))
                .ToArray();

            static (string Population, string AlternateWindow, string Transformation, WindowSupportDomain Domain, string Key,
                int LeftIndex, int RightIndex, long Left, long Right, long Difference, long? Mean, string LeftContexts, string RightContexts,
                WindowSensitivityPredicateState EndpointMatch, WindowSensitivityPredicateState StencilMatch,
                WindowSensitivityPredicateState ContextMatch, WindowSensitivityPredicateState NumericalAgreement, bool UnexpectedViolation)[] C03Evidence(
                WindowSensitivityExecutionResult result) => result.Candidates
                .SelectMany(candidate => candidate.C03Comparisons)
                .SelectMany(comparison => comparison.Domains.SelectMany(domain => domain.Points.Select(point =>
                    (comparison.PopulationKey, comparison.AlternateWindow, comparison.Transformation, domain.Domain, point.AuthoritativeKey,
                        point.LeftConfigurationIndex, point.RightConfigurationIndex, BitConverter.DoubleToInt64Bits(point.LeftValue),
                        BitConverter.DoubleToInt64Bits(point.RightValue), BitConverter.DoubleToInt64Bits(point.SignedDifference),
                        domain.Metric.Value is null ? (long?)null : BitConverter.DoubleToInt64Bits(domain.Metric.Value.Value),
                        string.Join("\u001F", point.LeftOutputContextIdentities.Select(identity => identity ?? "<null>")),
                        string.Join("\u001F", point.RightOutputContextIdentities.Select(identity => identity ?? "<null>")),
                        point.AuthoritativeEndpointMatch, point.CompleteOrderedStencilMatch, point.LocalTransformationContextMatch,
                        point.NumericalAgreement, point.UnexpectedExactAgreementViolation))))
                .ToArray();
        }
    }

    [Theory]
    [InlineData(WindowSensitivityNumericalOperationKind.C03PrimaryMean)]
    [InlineData(WindowSensitivityNumericalOperationKind.AggregateStatistics)]
    public async Task WindowSensitivityExecution_RetainsInjectedDescriptiveFailuresWithoutInventingValues(
        WindowSensitivityNumericalOperationKind failedOperation)
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 300);
        DateOnly origin = fixture.Sessions[^1];
        WindowSensitivityPreflightRequest request = new(
            fixture.StorePath,
            await CreateWindowSensitivitySpecificationRequestAsync(
                fixture,
                new WindowSensitivityOriginScheduleRequest(origin, origin, 1, origin, true)));
        WindowSensitivityPreflightResult preflight = await new WindowSensitivityPreflightWorkflow().PrepareAsync(request);
        WindowSensitivityExecutionWorkflow workflow = new(
            new TestDependencyEvidenceProvider(),
            static (_, token) => token.ThrowIfCancellationRequested(),
            new FailingDescriptiveStatisticsAdapter(failedOperation));

        WindowSensitivityExecutionResult result = await workflow.ExecuteAsync(new WindowSensitivityExecutionRequest(request, preflight));

        Assert.Equal(WindowSensitivityExecutionLifecycleStatus.CompletedWithFailures, result.Status);
        Assert.Contains(result.NumericalOperations, operation => operation.Operation == failedOperation
            && operation.Status == WindowSensitivityNumericalOperationStatus.AttemptedFailed);
        Assert.Contains(result.FailureCodes, code => code.Contains("controlled_descriptive_failure", StringComparison.Ordinal));
        Assert.All(result.Candidates.Single().Configurations, cell => Assert.Equal(WindowSensitivityCellExecutionStatus.Succeeded, cell.Status));

        if (failedOperation == WindowSensitivityNumericalOperationKind.C03PrimaryMean)
        {
            Assert.Contains(result.Candidates.Single().C03Comparisons.SelectMany(comparison => comparison.Domains), domain =>
                domain.Metric.State == WindowSensitivityMetricState.CalculationFailure
                && domain.Metric.ReasonCode == "controlled_descriptive_failure");
            Assert.Contains(result.Aggregates, aggregate => aggregate.PopulationKey == "P-MATRIX16-REALIZED"
                && aggregate.MetricIdentifier == "aetherion.descriptive.window-sensitivity.common-coordinate.mean-signed-difference.v1"
                && aggregate.DefinedOrigins == 0);
        }
        else
        {
            Assert.Contains(result.Aggregates, aggregate => aggregate.SummaryStatus == AggregateSummaryStatus.CalculationFailure
                && aggregate.SummaryFailureCode == "controlled_descriptive_failure");
        }
    }

    [Fact]
    public async Task WindowSensitivityExecution_KeepsPartialEligibilityAndDoesNotFallbackToSupplementaryC03()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 255);
        DateOnly origin = fixture.Sessions[^1];
        WindowSensitivityPreflightRequest request = new(
            fixture.StorePath,
            await CreateWindowSensitivitySpecificationRequestAsync(
                fixture,
                new WindowSensitivityOriginScheduleRequest(origin, origin, 1, origin, true)));
        WindowSensitivityPreflightResult preflight = await new WindowSensitivityPreflightWorkflow().PrepareAsync(request);
        Assert.True(preflight.Succeeded, string.Join(";", preflight.DiagnosticCodes));

        WindowSensitivityExecutionResult result = await new WindowSensitivityExecutionWorkflow(
            new TestDependencyEvidenceProvider(),
            static (_, token) => token.ThrowIfCancellationRequested())
            .ExecuteAsync(new WindowSensitivityExecutionRequest(request, preflight));

        Assert.True(result.Succeeded, string.Join(";", result.FailureCodes));
        WindowSensitivityCandidateExecution candidate = Assert.Single(result.Candidates);
        Assert.All(candidate.Configurations, cell => Assert.Equal(
            cell.Preflight.EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible
                ? WindowSensitivityCellExecutionStatus.Succeeded
                : WindowSensitivityCellExecutionStatus.NotAttemptedPreflightExcluded,
            cell.Status));
        Assert.Equal(11, candidate.Configurations.Count(cell => cell.Status == WindowSensitivityCellExecutionStatus.Succeeded));
        Assert.All(candidate.Populations.Where(population => population.Eligibility.PopulationKey.StartsWith("P-C03-W04-", StringComparison.Ordinal)),
            population => Assert.Equal(WindowSensitivityPopulationExecutionState.Ineligible, population.State));
        Assert.All(candidate.C03Comparisons.Where(comparison => comparison.Primary), comparison =>
        {
            Assert.All(comparison.Domains, domain => Assert.Empty(domain.Points));
            Assert.All(comparison.Domains, domain => Assert.NotEqual(WindowSensitivityMetricState.Available, domain.Metric.State));
        });
        WindowSensitivityC03DomainSummary supplementary = candidate.C03Comparisons.Single(comparison =>
            !comparison.Primary && comparison.AlternateWindow == "W03" && comparison.Transformation == "E01")
            .Domains.Single(domain => domain.Domain == WindowSupportDomain.Levels);
        Assert.Equal(126, supplementary.RealizedCount);
        Assert.Equal(WindowSensitivityMetricState.Available, supplementary.Metric.State);
        Assert.All(result.Aggregates.Where(aggregate => aggregate.PopulationKey == "P-MATRIX16-REALIZED"), aggregate =>
            Assert.Equal(0, aggregate.DefinedOrigins));
    }

    [Fact]
    public async Task WindowSensitivityExecution_AcceptsExactMatchedRmsOperationLimit()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 300);
        DateOnly origin = fixture.Sessions[^1];
        WindowSensitivityPreflightRequest request = new(
            fixture.StorePath,
            await CreateWindowSensitivitySpecificationRequestAsync(
                fixture,
                new WindowSensitivityOriginScheduleRequest(origin, origin, 1, origin, true)));
        WindowSensitivityPreflightResult preflight = await new WindowSensitivityPreflightWorkflow().PrepareAsync(request);

        WindowSensitivityExecutionResult result = await new WindowSensitivityExecutionWorkflow(
            new TestDependencyEvidenceProvider(),
            static (_, token) => token.ThrowIfCancellationRequested())
            .ExecuteAsync(new WindowSensitivityExecutionRequest(
                request,
                preflight,
                new WindowSensitivityExecutionResourcePolicy(maximumC01MatchedRmsOperations: 12)));

        Assert.True(result.Succeeded, string.Join(";", result.FailureCodes));
        Assert.Equal(12, result.ActualRetentionCounts.C01MatchedRmsOperations);
        Assert.Equal(12, result.NumericalOperations.Count(operation =>
            operation.Operation == WindowSensitivityNumericalOperationKind.C01MatchedIdentityRms && operation.AdapterInvoked));
    }

    [Fact]
    public async Task WindowSensitivityExecution_RejectsMatchedRmsLimitPlusOneBeforeNumericalWork()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 300);
        DateOnly origin = fixture.Sessions[^1];
        WindowSensitivityPreflightRequest request = new(
            fixture.StorePath,
            await CreateWindowSensitivitySpecificationRequestAsync(
                fixture,
                new WindowSensitivityOriginScheduleRequest(origin, origin, 1, origin, true)));
        WindowSensitivityPreflightResult preflight = await new WindowSensitivityPreflightWorkflow().PrepareAsync(request);
        int numericalCheckpoints = 0;
        WindowSensitivityExecutionWorkflow workflow = new(
            new TestDependencyEvidenceProvider(),
            (checkpoint, token) =>
            {
                token.ThrowIfCancellationRequested();
                if (checkpoint == WindowSensitivityExecutionCheckpoint.BeforeCellExecution) numericalCheckpoints++;
            });

        WindowSensitivityExecutionResult result = await workflow.ExecuteAsync(new WindowSensitivityExecutionRequest(
            request,
            preflight,
            new WindowSensitivityExecutionResourcePolicy(maximumC01MatchedRmsOperations: 11)));

        Assert.Equal(WindowSensitivityExecutionLifecycleStatus.Failed, result.Status);
        Assert.Contains("c01_matched_rms_operation_limit", Assert.Single(result.FailureCodes), StringComparison.Ordinal);
        Assert.Empty(result.NumericalOperations);
        Assert.Equal(0, numericalCheckpoints);
    }

    [Fact]
    public async Task WindowSensitivityExecution_CancellationAtComparisonCheckpointPropagates()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 300);
        DateOnly origin = fixture.Sessions[^1];
        WindowSensitivityPreflightRequest request = new(
            fixture.StorePath,
            await CreateWindowSensitivitySpecificationRequestAsync(
                fixture,
                new WindowSensitivityOriginScheduleRequest(origin, origin, 1, origin, true)));
        WindowSensitivityPreflightResult preflight = await new WindowSensitivityPreflightWorkflow().PrepareAsync(request);
        using CancellationTokenSource cancellation = new();
        int configurationCheckpoints = 0;
        WindowSensitivityExecutionWorkflow workflow = new(
            new TestDependencyEvidenceProvider(),
            (checkpoint, token) =>
            {
                if (checkpoint == WindowSensitivityExecutionCheckpoint.BeforeCellExecution) configurationCheckpoints++;
                if (checkpoint == WindowSensitivityExecutionCheckpoint.BeforeComparison) cancellation.Cancel();
                token.ThrowIfCancellationRequested();
            });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => workflow.ExecuteAsync(
            new WindowSensitivityExecutionRequest(request, preflight), cancellation.Token));
        Assert.Equal(16, configurationCheckpoints);
    }

    [Fact]
    public async Task WindowSensitivityExecution_FailsClosedOnDependencyVerificationBeforeNumericalWork()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 300);
        DateOnly origin = fixture.Sessions[^1];
        WindowSensitivityPreflightRequest request = new(
            fixture.StorePath,
            await CreateWindowSensitivitySpecificationRequestAsync(
                fixture,
                new WindowSensitivityOriginScheduleRequest(origin, origin, 1, origin, true)));
        WindowSensitivityPreflightResult preflight = await new WindowSensitivityPreflightWorkflow().PrepareAsync(request);
        int numericalCheckpoints = 0;
        WindowSensitivityExecutionWorkflow workflow = new(
            new FailingDependencyEvidenceProvider("controlled_dependency_failure"),
            (checkpoint, token) =>
            {
                token.ThrowIfCancellationRequested();
                if (checkpoint == WindowSensitivityExecutionCheckpoint.BeforeCellExecution) numericalCheckpoints++;
            });

        WindowSensitivityExecutionResult result = await workflow.ExecuteAsync(new WindowSensitivityExecutionRequest(request, preflight));

        Assert.Equal(WindowSensitivityExecutionLifecycleStatus.Failed, result.Status);
        Assert.Contains(result.FailureCodes, code => code.StartsWith("aetherion.a2.window_execution.dependency", StringComparison.Ordinal));
        Assert.Empty(result.NumericalOperations);
        Assert.Equal(0, result.ActualRetentionCounts.AdapterInvocations);
        Assert.Equal(0, numericalCheckpoints);
    }

    private static string DomainKey(WindowSupportDomain domain) => domain switch
    {
        WindowSupportDomain.Levels => "levels",
        WindowSupportDomain.EndpointAlignedResiduals => "residuals",
        WindowSupportDomain.FirstDifferences => "first-differences",
        WindowSupportDomain.SecondDifferences => "second-differences",
        _ => throw new ArgumentOutOfRangeException(nameof(domain)),
    };

    [Fact]
    public async Task WindowSensitivityCandidate_RejectsHashConsistentContradictoryMembershipAndSupport()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 300);
        DateOnly origin = fixture.Sessions[^1];
        WindowSensitivitySpecificationRequest request = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            new WindowSensitivityOriginScheduleRequest(origin, origin, 1, origin, includeTerminalScheduledOrigin: true));
        WindowSensitivityPreflightResult result = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new WindowSensitivityPreflightRequest(fixture.StorePath, request));
        WindowSensitivitySpecification specification = result.Specification!;
        WindowSensitivityCandidatePreflight candidate = Assert.Single(result.Candidates);
        WindowSensitivityFittingSupportSnapshot endpointSnapshot = candidate.Configurations[0].FittingSupport!;
        ObservationCoordinateMapping originalMapping = endpointSnapshot.FittingMappings[0];
        ObservationCoordinateMapping nullRevisionMapping = new(
            originalMapping.NumericalCoordinate,
            originalMapping.SourceRowNumber,
            originalMapping.OriginalSessionDate,
            originalMapping.DataAvailableAtUtc,
            null,
            originalMapping.AvailabilityEvidence);
        ObservationCoordinateMapping sentinelRevisionMapping = new(
            originalMapping.NumericalCoordinate,
            originalMapping.SourceRowNumber,
            originalMapping.OriginalSessionDate,
            originalMapping.DataAvailableAtUtc,
            "<null>",
            originalMapping.AvailabilityEvidence);
        Assert.NotEqual(
            WindowSensitivityIdentity.CalculateSourceEndpointIdentity(endpointSnapshot.Metadata, nullRevisionMapping),
            WindowSensitivityIdentity.CalculateSourceEndpointIdentity(endpointSnapshot.Metadata, sentinelRevisionMapping));

        WindowPopulationEligibility population = candidate.Populations[0];
        bool fabricatedMembership = !population.Eligible;
        WindowPopulationEligibility hashConsistentPopulation = new(
            population.PopulationKey,
            fabricatedMembership,
            WindowSensitivityIdentity.CalculatePopulationIdentity(
                specification.SpecificationIdentity,
                candidate.Origin.ScheduleOrdinal,
                candidate.Origin.SessionDate,
                population.PopulationKey,
                fabricatedMembership));
        ImmutableArray<WindowPopulationEligibility> fabricatedPopulations = candidate.Populations.SetItem(0, hashConsistentPopulation);
        WindowPopulationEligibility wrongPopulationIdentity = new(
            population.PopulationKey,
            population.Eligible,
            WindowSensitivityIdentity.PopulationSchemaIdentifier + ":" + new string('0', 64));
        ImmutableArray<WindowPopulationEligibility> wrongIdentityPopulations = candidate.Populations.SetItem(0, wrongPopulationIdentity);

        WindowExpectedComparisonSupport support = candidate.ExpectedSupports[0];
        WindowExpectedSupportPoint point = support.OrderedKeys[0];
        WindowExpectedSupportOperand operand = point.OrderedOperands[0];
        WindowExpectedSupportOperand alteredOperand = new(
            operand.ConfigurationIndex,
            operand.ExpectedResultSeriesLocalIndex,
            operand.TransformedValueOperandLocalIndex,
            operand.FittingRelativeCoordinate,
            operand.ExpectedNumericalEvaluationCoordinate + 1m,
            operand.ExpectedAvailabilityCoordinate,
            operand.SourceMapping);
        WindowExpectedSupportPoint alteredPoint = new(point.AuthoritativeKey, point.OrderedOperands.SetItem(0, alteredOperand));
        ImmutableArray<WindowExpectedSupportPoint> alteredPoints = support.OrderedKeys.SetItem(0, alteredPoint);
        WindowExpectedComparisonSupport hashConsistentSupport = new(
            support.SupportKey,
            support.Role,
            support.Domain,
            support.ConfigurationIndexes,
            support.ExpectedState,
            support.UnavailableReasonCode,
            alteredPoints,
            WindowSensitivityIdentity.CalculateExpectedSupportIdentity(
                support.SupportKey,
                support.Role,
                support.Domain,
                support.ConfigurationIndexes,
                support.ExpectedState,
                support.UnavailableReasonCode,
                alteredPoints));
        ImmutableArray<WindowExpectedComparisonSupport> fabricatedSupports = candidate.ExpectedSupports.SetItem(0, hashConsistentSupport);
        WindowExpectedSupportRole incorrectRole = WindowExpectedSupportRole.C03Pair;
        WindowExpectedComparisonSupport hashConsistentWrongRole = new(
            support.SupportKey,
            incorrectRole,
            support.Domain,
            support.ConfigurationIndexes,
            support.ExpectedState,
            support.UnavailableReasonCode,
            support.OrderedKeys,
            WindowSensitivityIdentity.CalculateExpectedSupportIdentity(
                support.SupportKey,
                incorrectRole,
                support.Domain,
                support.ConfigurationIndexes,
                support.ExpectedState,
                support.UnavailableReasonCode,
                support.OrderedKeys));
        ImmutableArray<WindowExpectedComparisonSupport> wrongRoleSupports = candidate.ExpectedSupports.SetItem(0, hashConsistentWrongRole);
        WindowExpectedSupportState unavailableState = WindowExpectedSupportState.Unavailable;
        const string unavailableReason = "required_configuration_ineligible";
        WindowExpectedComparisonSupport contradictoryUnavailable = new(
            support.SupportKey,
            support.Role,
            support.Domain,
            support.ConfigurationIndexes,
            unavailableState,
            unavailableReason,
            [],
            WindowSensitivityIdentity.CalculateExpectedSupportIdentity(
                support.SupportKey,
                support.Role,
                support.Domain,
                support.ConfigurationIndexes,
                unavailableState,
                unavailableReason,
                []));
        ImmutableArray<WindowExpectedComparisonSupport> unavailableSupports = candidate.ExpectedSupports.SetItem(0, contradictoryUnavailable);

        WindowExpectedComparisonSupport RebuildSupport(
            WindowExpectedComparisonSupport original,
            WindowExpectedSupportRole role,
            WindowSupportDomain domain,
            ImmutableArray<int> configurationIndexes,
            ImmutableArray<WindowExpectedSupportPoint> orderedKeys) =>
            new(
                original.SupportKey,
                role,
                domain,
                configurationIndexes,
                original.ExpectedState,
                original.UnavailableReasonCode,
                orderedKeys,
                WindowSensitivityIdentity.CalculateExpectedSupportIdentity(
                    original.SupportKey,
                    role,
                    domain,
                    configurationIndexes,
                    original.ExpectedState,
                    original.UnavailableReasonCode,
                    orderedKeys));

        WindowExpectedComparisonSupport wrongDomain = RebuildSupport(
            support,
            support.Role,
            WindowSupportDomain.EndpointAlignedResiduals,
            support.ConfigurationIndexes,
            support.OrderedKeys);
        WindowExpectedComparisonSupport wrongConfigurationIndexes = RebuildSupport(
            support,
            support.Role,
            support.Domain,
            [0, 2],
            support.OrderedKeys);
        ImmutableArray<WindowExpectedSupportPoint> firstDifferencePoints = candidate.ExpectedSupports
            .Single(item => item.SupportKey == "C01-W01-E01-E02-first-differences")
            .OrderedKeys;
        WindowExpectedSupportPoint firstDifferencePoint = firstDifferencePoints[0];
        WindowExpectedComparisonSupport firstDifferenceSupport = candidate.ExpectedSupports
            .Single(item => item.SupportKey == "C01-W01-E01-E02-first-differences");
        ImmutableArray<WindowExpectedSupportPoint> shortStencilPoints = firstDifferencePoints.SetItem(
            0,
            new WindowExpectedSupportPoint(
                firstDifferencePoint.AuthoritativeKey,
                firstDifferencePoint.OrderedOperands.RemoveAt(0)));
        WindowExpectedComparisonSupport wrongStencilWidth = RebuildSupport(
            firstDifferenceSupport,
            firstDifferenceSupport.Role,
            firstDifferenceSupport.Domain,
            firstDifferenceSupport.ConfigurationIndexes,
            shortStencilPoints);
        ImmutableArray<WindowExpectedSupportPoint> reversedStencilPoints = firstDifferencePoints.SetItem(
            0,
            new WindowExpectedSupportPoint(
                firstDifferencePoint.AuthoritativeKey,
                firstDifferencePoint.OrderedOperands
                    .SetItem(0, firstDifferencePoint.OrderedOperands[1])
                    .SetItem(1, firstDifferencePoint.OrderedOperands[0])));
        WindowExpectedComparisonSupport wrongOperandOrdering = RebuildSupport(
            firstDifferenceSupport,
            firstDifferenceSupport.Role,
            firstDifferenceSupport.Domain,
            firstDifferenceSupport.ConfigurationIndexes,
            reversedStencilPoints);
        ObservationCoordinateMapping wrongSourceMapping = new(
            operand.SourceMapping.NumericalCoordinate,
            operand.SourceMapping.SourceRowNumber + 1,
            operand.SourceMapping.OriginalSessionDate,
            operand.SourceMapping.DataAvailableAtUtc,
            operand.SourceMapping.ProviderRevisionIdentifier,
            operand.SourceMapping.AvailabilityEvidence);
        WindowExpectedSupportOperand wrongSourceOperand = new(
            operand.ConfigurationIndex,
            operand.ExpectedResultSeriesLocalIndex,
            operand.TransformedValueOperandLocalIndex,
            operand.FittingRelativeCoordinate,
            operand.ExpectedNumericalEvaluationCoordinate,
            operand.ExpectedAvailabilityCoordinate,
            wrongSourceMapping);
        WindowExpectedComparisonSupport wrongFittingCoordinate = RebuildSupport(
            support,
            support.Role,
            support.Domain,
            support.ConfigurationIndexes,
            support.OrderedKeys.SetItem(0, new WindowExpectedSupportPoint(
                point.AuthoritativeKey,
                point.OrderedOperands.SetItem(0, new WindowExpectedSupportOperand(
                    operand.ConfigurationIndex,
                    operand.ExpectedResultSeriesLocalIndex,
                    operand.TransformedValueOperandLocalIndex,
                    operand.FittingRelativeCoordinate + 1,
                    operand.ExpectedNumericalEvaluationCoordinate,
                    operand.ExpectedAvailabilityCoordinate,
                    operand.SourceMapping)))));
        WindowExpectedComparisonSupport wrongAvailabilityCoordinate = RebuildSupport(
            support,
            support.Role,
            support.Domain,
            support.ConfigurationIndexes,
            support.OrderedKeys.SetItem(0, new WindowExpectedSupportPoint(
                point.AuthoritativeKey,
                point.OrderedOperands.SetItem(0, new WindowExpectedSupportOperand(
                    operand.ConfigurationIndex,
                    operand.ExpectedResultSeriesLocalIndex,
                    operand.TransformedValueOperandLocalIndex,
                    operand.FittingRelativeCoordinate,
                    operand.ExpectedNumericalEvaluationCoordinate,
                    operand.ExpectedAvailabilityCoordinate + 1,
                    operand.SourceMapping)))));
        WindowExpectedComparisonSupport wrongSourceSupport = RebuildSupport(
            support,
            support.Role,
            support.Domain,
            support.ConfigurationIndexes,
            support.OrderedKeys.SetItem(0, new WindowExpectedSupportPoint(
                point.AuthoritativeKey,
                point.OrderedOperands.SetItem(0, wrongSourceOperand))));

        Assert.Throws<ArgumentException>(() => new WindowSensitivityCandidatePreflight(
            specification,
            candidate.Origin,
            candidate.InformationCutoffUtc,
            candidate.Configurations,
            fabricatedPopulations,
            candidate.ExpectedSupports,
            candidate.ExclusionReasonCodes));
        Assert.Throws<ArgumentException>(() => new WindowSensitivityCandidatePreflight(
            specification,
            candidate.Origin,
            candidate.InformationCutoffUtc,
            candidate.Configurations,
            wrongIdentityPopulations,
            candidate.ExpectedSupports,
            candidate.ExclusionReasonCodes));
        Assert.Throws<ArgumentException>(() => new WindowSensitivityCandidatePreflight(
            specification,
            candidate.Origin,
            candidate.InformationCutoffUtc,
            candidate.Configurations,
            candidate.Populations,
            fabricatedSupports,
            candidate.ExclusionReasonCodes));
        Assert.Throws<ArgumentException>(() => new WindowSensitivityCandidatePreflight(
            specification,
            candidate.Origin,
            candidate.InformationCutoffUtc,
            candidate.Configurations,
            candidate.Populations,
            wrongRoleSupports,
            candidate.ExclusionReasonCodes));
        Assert.Throws<ArgumentException>(() => new WindowSensitivityCandidatePreflight(
            specification,
            candidate.Origin,
            candidate.InformationCutoffUtc,
            candidate.Configurations,
            candidate.Populations,
            unavailableSupports,
            candidate.ExclusionReasonCodes));
        Assert.Throws<ArgumentException>(() => new WindowSensitivityCandidatePreflight(
            specification,
            candidate.Origin,
            candidate.InformationCutoffUtc,
            candidate.Configurations,
            candidate.Populations,
            candidate.ExpectedSupports.SetItem(0, wrongDomain),
            candidate.ExclusionReasonCodes));
        Assert.Throws<ArgumentException>(() => new WindowSensitivityCandidatePreflight(
            specification,
            candidate.Origin,
            candidate.InformationCutoffUtc,
            candidate.Configurations,
            candidate.Populations,
            candidate.ExpectedSupports.SetItem(0, wrongConfigurationIndexes),
            candidate.ExclusionReasonCodes));
        Assert.Throws<ArgumentException>(() => new WindowSensitivityCandidatePreflight(
            specification,
            candidate.Origin,
            candidate.InformationCutoffUtc,
            candidate.Configurations,
            candidate.Populations,
            candidate.ExpectedSupports.SetItem(
                candidate.ExpectedSupports.IndexOf(firstDifferenceSupport),
                wrongStencilWidth),
            candidate.ExclusionReasonCodes));
        Assert.Throws<ArgumentException>(() => new WindowSensitivityCandidatePreflight(
            specification,
            candidate.Origin,
            candidate.InformationCutoffUtc,
            candidate.Configurations,
            candidate.Populations,
            candidate.ExpectedSupports.SetItem(
                candidate.ExpectedSupports.IndexOf(firstDifferenceSupport),
                wrongOperandOrdering),
            candidate.ExclusionReasonCodes));
        Assert.Throws<ArgumentException>(() => new WindowSensitivityCandidatePreflight(
            specification,
            candidate.Origin,
            candidate.InformationCutoffUtc,
            candidate.Configurations,
            candidate.Populations,
            candidate.ExpectedSupports.SetItem(0, wrongFittingCoordinate),
            candidate.ExclusionReasonCodes));
        Assert.Throws<ArgumentException>(() => new WindowSensitivityCandidatePreflight(
            specification,
            candidate.Origin,
            candidate.InformationCutoffUtc,
            candidate.Configurations,
            candidate.Populations,
            candidate.ExpectedSupports.SetItem(0, wrongAvailabilityCoordinate),
            candidate.ExclusionReasonCodes));
        Assert.Throws<ArgumentException>(() => new WindowSensitivityCandidatePreflight(
            specification,
            candidate.Origin,
            candidate.InformationCutoffUtc,
            candidate.Configurations,
            candidate.Populations,
            candidate.ExpectedSupports.SetItem(0, wrongSourceSupport),
            candidate.ExclusionReasonCodes));
        Assert.Throws<ArgumentException>(() => new WindowSensitivityCandidatePreflight(
            specification,
            candidate.Origin,
            DateTimeOffset.UnixEpoch,
            candidate.Configurations,
            candidate.Populations,
            candidate.ExpectedSupports,
            candidate.ExclusionReasonCodes));

        Assert.Throws<ArgumentException>(() => new WindowSensitivityCandidatePreflight(
            specification,
            candidate.Origin,
            candidate.InformationCutoffUtc,
            candidate.Configurations,
            Enumerable.Repeat(population, int.MaxValue),
            candidate.ExpectedSupports,
            candidate.ExclusionReasonCodes));

        int consumedDiagnosticCodes = 0;
        IEnumerable<string> repeatedDiagnosticCodes = Enumerable.Repeat("aetherion.a2.preflight.repeated", int.MaxValue)
            .Select(code =>
            {
                consumedDiagnosticCodes++;
                return code;
            });
        Assert.Throws<ArgumentException>(() => new WindowSensitivityCandidatePreflight(
            specification,
            candidate.Origin,
            candidate.InformationCutoffUtc,
            candidate.Configurations,
            candidate.Populations,
            candidate.ExpectedSupports,
            repeatedDiagnosticCodes));
        Assert.Equal(65, consumedDiagnosticCodes);

        WindowSensitivityPreflightRetentionCounts contradictoryCounts = result.ActualRetentionCounts! with { CandidateRecords = 0 };
        Assert.Throws<ArgumentException>(() => new WindowSensitivityPreflightResult(
            WindowSensitivityPreflightLifecycleStatus.Completed,
            specification,
            [candidate],
            [],
            result.ExpectedRetentionCounts,
            contradictoryCounts,
            result.PreflightIdentity));
    }

    [Fact]
    public async Task WindowSensitivityPreflight_AppliesIndependentEligibilityAtThe255And256ObservationBoundary()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 256);
        WindowSensitivitySpecificationRequest specification = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            new WindowSensitivityOriginScheduleRequest(fixture.Sessions[254], fixture.Sessions[255], 1, fixture.Sessions[255], false),
            new WindowSensitivityResourcePolicy(maximumCandidateOrigins: 2, maximumConfigurationRecords: 32));

        WindowSensitivityPreflightResult result = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new WindowSensitivityPreflightRequest(fixture.StorePath, specification));

        Assert.True(result.Succeeded, string.Join(";", result.DiagnosticCodes));
        Assert.Equal(2, result.Candidates.Length);
        WindowSensitivityCandidatePreflight at255 = result.Candidates[0];
        WindowSensitivityCandidatePreflight at256 = result.Candidates[1];
        Assert.Equal(11, at255.Configurations.Count(cell => cell.EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible));
        Assert.Equal(5, at255.Configurations.Count(cell => cell.EligibilityStatus == WindowSensitivityEligibilityStatus.Excluded));
        Assert.All(at256.Configurations, cell => Assert.Equal(WindowSensitivityEligibilityStatus.Eligible, cell.EligibilityStatus));
        Assert.Equal(WindowSensitivityEligibilityStatus.Excluded, at255.Configurations[11].EligibilityStatus);
        Assert.Equal(WindowSensitivityEligibilityStatus.Excluded, at255.Configurations[12].EligibilityStatus);
        Assert.Equal(WindowSensitivityEligibilityStatus.Excluded, at255.Configurations[13].EligibilityStatus);
        Assert.Equal(WindowSensitivityEligibilityStatus.Excluded, at255.Configurations[14].EligibilityStatus);
        Assert.Equal(WindowSensitivityEligibilityStatus.Excluded, at255.Configurations[15].EligibilityStatus);
        Assert.Equal(256, at256.Configurations[12].FittingSupport!.AdmittedFittingCount);
        Assert.Empty(at256.Configurations[15].WarmupSupport!.Values);
        Assert.Equal(4, at256.Configurations[15].ExpectedOmittedPrefix);
    }

    [Fact]
    public async Task WindowSensitivityPreflight_EvaluatesEveryCellAtEachCountAndWarmupThreshold()
    {
        foreach ((int firstCount, int lastCount) in new[] { (62, 67), (125, 130), (251, 256), (599, 600) })
        {
            using Fixture fixture = await CreateFixtureAsync(sessionCount: lastCount);
            int candidateCount = lastCount - firstCount + 1;
            WindowSensitivitySpecificationRequest specification = await CreateWindowSensitivitySpecificationRequestAsync(
                fixture,
                new WindowSensitivityOriginScheduleRequest(
                    fixture.Sessions[firstCount - 1],
                    fixture.Sessions[lastCount - 1],
                    1,
                    fixture.Sessions[lastCount - 1],
                    false),
                new WindowSensitivityResourcePolicy(
                    maximumCandidateOrigins: candidateCount,
                    maximumConfigurationRecords: candidateCount * WindowSensitivityConfiguration.FixedMatrix.Length));

            WindowSensitivityPreflightResult result = await new WindowSensitivityPreflightWorkflow()
                .PrepareAsync(new WindowSensitivityPreflightRequest(fixture.StorePath, specification));

            Assert.True(result.Succeeded, string.Join(";", result.DiagnosticCodes));
            Assert.Equal(candidateCount, result.Candidates.Length);
            foreach (WindowSensitivityCandidatePreflight candidate in result.Candidates)
            {
                int admittedCount = fixture.Sessions.IndexOf(candidate.Origin.SessionDate) + 1;
                for (int configurationIndex = 0; configurationIndex < 16; configurationIndex++)
                {
                    WindowSensitivityConfiguration configuration = WindowSensitivityConfiguration.FixedMatrix[configurationIndex];
                    bool expectedEligible = configuration.Window.Policy == WindowSensitivityWindowPolicy.ExpandingHistory
                        ? admittedCount is >= 256 and <= 600
                        : admittedCount >= configuration.Window.FittingCount!.Value + configuration.RequiredRollingWarmup;
                    Assert.True(
                        expectedEligible == (candidate.Configurations[configurationIndex].EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible),
                        $"Expected count {admittedCount}, cell {configuration.WindowIdentifier}-{configuration.ExperimentIdentifier}, fitting {candidate.Configurations[configurationIndex].FittingSupport?.AdmittedFittingCount}, warm-up {candidate.Configurations[configurationIndex].WarmupSupport?.Values.Length}, reason {candidate.Configurations[configurationIndex].ExclusionReasonCode}");
                }
            }
        }
    }

    [Fact]
    public async Task WindowSensitivityPreflight_RejectsExpandingHistoryAboveThe600ObservationCeiling()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 601);
        DateOnly origin = fixture.Sessions[^1];
        WindowSensitivitySpecificationRequest specification = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            new WindowSensitivityOriginScheduleRequest(origin, origin, 1, origin, true));

        WindowSensitivityPreflightResult result = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new WindowSensitivityPreflightRequest(fixture.StorePath, specification));

        Assert.Equal(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, result.Status);
        Assert.Empty(result.Candidates);
        Assert.Contains("aetherion.a2.window_preflight.expanding_fitting_observation_limit", result.DiagnosticCodes);
        Assert.Null(result.PreflightIdentity);
    }

    [Fact]
    public async Task WindowSensitivityPreflight_EnforcesLowerEffectivePreparedObservationLimitForExpandingHistory()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 301);
        DateOnly origin = fixture.Sessions[^1];
        WindowSensitivitySpecificationRequest specification = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            new WindowSensitivityOriginScheduleRequest(origin, origin, 1, origin, true),
            new WindowSensitivityResourcePolicy(maximumPreparedObservations: 300));

        WindowSensitivityPreflightResult result = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new WindowSensitivityPreflightRequest(fixture.StorePath, specification));

        Assert.Equal(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, result.Status);
        Assert.Empty(result.Candidates);
        Assert.Contains("aetherion.a2.window_preflight.prepared_observation_limit", result.DiagnosticCodes);
        Assert.Null(result.PreflightIdentity);
    }

    [Fact]
    public async Task WindowSensitivityPreflight_AppliesReducedPreparedLimitOnlyToRequiredEligibleSupport()
    {
        using Fixture earlyFixture = await CreateFixtureAsync(sessionCount: 130);
        DateOnly earlyOrigin = earlyFixture.Sessions[^1];
        WindowSensitivityOriginScheduleRequest earlySchedule = new(earlyOrigin, earlyOrigin, 1, earlyOrigin, true);
        WindowSensitivitySpecificationRequest exactLimitRequest = await CreateWindowSensitivitySpecificationRequestAsync(
            earlyFixture,
            earlySchedule,
            new WindowSensitivityResourcePolicy(maximumPreparedObservations: 130));
        WindowSensitivityPreflightResult exactLimit = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new(earlyFixture.StorePath, exactLimitRequest));

        Assert.True(exactLimit.Succeeded, string.Join(";", exactLimit.DiagnosticCodes));
        WindowSensitivityCandidatePreflight earlyCandidate = Assert.Single(exactLimit.Candidates);
        Assert.Equal(WindowSensitivityEligibilityStatus.Eligible, earlyCandidate.Configurations[7].EligibilityStatus);
        Assert.Equal(126, earlyCandidate.Configurations[7].FittingSupport!.AdmittedFittingCount);
        Assert.Equal(4, earlyCandidate.Configurations[7].WarmupSupport!.Values.Length);
        Assert.All(earlyCandidate.Configurations.Skip(12), cell => Assert.Equal("aetherion.a2.window_preflight.expanding_minimum_not_met", cell.ExclusionReasonCode));

        WindowSensitivitySpecificationRequest lowerLimitRequest = await CreateWindowSensitivitySpecificationRequestAsync(
            earlyFixture,
            earlySchedule,
            new WindowSensitivityResourcePolicy(maximumPreparedObservations: 129));
        WindowSensitivityPreflightResult lowerLimit = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new(earlyFixture.StorePath, lowerLimitRequest));
        Assert.Equal(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, lowerLimit.Status);
        Assert.Contains("aetherion.a2.window_preflight.prepared_observation_limit", lowerLimit.DiagnosticCodes);

        using Fixture mixedFixture = await CreateFixtureAsync(sessionCount: 256);
        WindowSensitivityOriginScheduleRequest mixedSchedule = new(
            mixedFixture.Sessions[129],
            mixedFixture.Sessions[255],
            126,
            mixedFixture.Sessions[255],
            true);
        WindowSensitivitySpecificationRequest mixedRequest = await CreateWindowSensitivitySpecificationRequestAsync(
            mixedFixture,
            mixedSchedule,
            new WindowSensitivityResourcePolicy(maximumCandidateOrigins: 2, maximumConfigurationRecords: 32, maximumPreparedObservations: 130));
        WindowSensitivityPreflightResult mixed = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new(mixedFixture.StorePath, mixedRequest));
        Assert.Equal(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, mixed.Status);
        Assert.Contains("aetherion.a2.window_preflight.prepared_observation_limit", mixed.DiagnosticCodes);
        Assert.Empty(mixed.Candidates);
    }

    [Fact]
    public async Task WindowSensitivityPreflight_ClassifiesEffectiveInventoryLimitsAndAcceptsEmptySchedule()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 256, importIdOverride: "import-00000000000000000000000000000002");
        WindowSensitivityOriginScheduleRequest twoOrigins = new(
            fixture.Sessions[129],
            fixture.Sessions[255],
            126,
            fixture.Sessions[255],
            true);

        WindowSensitivitySpecificationRequest candidateLimited = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            twoOrigins,
            new WindowSensitivityResourcePolicy(maximumCandidateOrigins: 1, maximumConfigurationRecords: 32));
        WindowSensitivityPreflightResult candidateLimitResult = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, candidateLimited));
        Assert.Equal(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, candidateLimitResult.Status);
        Assert.Contains("aetherion.a2.window_preflight.candidate_origin_limit", candidateLimitResult.DiagnosticCodes);

        WindowSensitivitySpecificationRequest configurationLimited = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            twoOrigins,
            new WindowSensitivityResourcePolicy(maximumCandidateOrigins: 2, maximumConfigurationRecords: 16));
        WindowSensitivityPreflightResult configurationLimitResult = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, configurationLimited));
        Assert.Equal(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, configurationLimitResult.Status);
        Assert.Contains("aetherion.a2.window_preflight.configuration_record_limit", configurationLimitResult.DiagnosticCodes);

        DateOnly origin = fixture.Sessions[^1];
        WindowSensitivityOriginScheduleRequest oneOrigin = new(origin, origin, 1, origin, true);
        WindowSensitivitySpecificationRequest fittingAtLimit = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            oneOrigin,
            new WindowSensitivityResourcePolicy(maximumFittingMappingValueEntries: 697));
        WindowSensitivityPreflightResult fittingAtLimitResult = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, fittingAtLimit));
        Assert.True(fittingAtLimitResult.Succeeded, string.Join(";", fittingAtLimitResult.DiagnosticCodes));

        WindowSensitivitySpecificationRequest fittingLimited = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            oneOrigin,
            new WindowSensitivityResourcePolicy(maximumFittingMappingValueEntries: 696));
        WindowSensitivityPreflightResult fittingLimitResult = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, fittingLimited));
        Assert.Equal(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, fittingLimitResult.Status);
        Assert.Contains("aetherion.a2.window_preflight.support_retention_limit", fittingLimitResult.DiagnosticCodes);

        WindowSensitivitySpecificationRequest warmupLimited = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            oneOrigin,
            new WindowSensitivityResourcePolicy(maximumWarmupMappingValueEntries: 20));
        WindowSensitivityPreflightResult warmupLimitResult = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, warmupLimited));
        Assert.Equal(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, warmupLimitResult.Status);
        Assert.Contains("aetherion.a2.window_preflight.support_retention_limit", warmupLimitResult.DiagnosticCodes);

        WindowSensitivityOriginScheduleRequest emptySchedule = new(
            origin.AddDays(10),
            origin.AddDays(20),
            1,
            origin,
            true);
        WindowSensitivitySpecificationRequest emptyRequest = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            emptySchedule,
            new WindowSensitivityResourcePolicy(maximumCandidateOrigins: 1, maximumConfigurationRecords: 16, maximumPreparedObservations: 130));
        WindowSensitivityPreflightResult empty = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, emptyRequest));
        Assert.True(empty.Succeeded, string.Join(";", empty.DiagnosticCodes));
        Assert.Empty(empty.Candidates);
        Assert.Empty(empty.Specification!.CandidateSchedule);
        NumericalDependencyEvidence identityDependency = await new TestDependencyEvidenceProvider().VerifyAsync(CancellationToken.None);
        WindowSensitivityIdentityTrace policyTrace = WindowSensitivityExecutionIdentity.TraceExecutionPolicyIdentity(
            empty.Specification,
            empty.PreflightIdentity!,
            WindowSensitivityExecutionResourcePolicy.Default,
            identityDependency);
        WindowSensitivityIdentityTrace numericalTrace = WindowSensitivityExecutionIdentity.TraceNumericalResultIdentity(
            empty.Specification,
            empty.PreflightIdentity!,
            Array.Empty<WindowSensitivityCandidateExecution>(),
            Array.Empty<WindowSensitivityAggregateRecord>(),
            identityDependency);
        Assert.Equal(
            "aetherion.a2.window-sensitivity-execution-policy.v1:8b9598f0c551ef09671c2ae32b2e332fae9c1919681ce21faf0e5f1e1643d5f3",
            policyTrace.Identity);
        Assert.Equal("aetherion.a2.window-sensitivity-numerical-result.v1:9a2d9ca09b64fadc78a66a2ba4e7a2fad47b053ae744d3e8aa5b188565b7b741", numericalTrace.Identity);
        Assert.Equal(69, policyTrace.Fields.Length);
        Assert.Equal(24, numericalTrace.Fields.Length);
        Assert.Equal(16, policyTrace.Fields.Count(field => field.FieldPath.StartsWith("dependencyEvidence.", StringComparison.Ordinal)));
        Assert.Equal(
            "sequential-candidate-major-window-major-transformation-major-v1",
            Assert.Single(policyTrace.Fields.Where(field => field.FieldPath == "executionOrderingIdentifier")).CanonicalValue);
        Assert.Equal(new[]
        {
            "numericSettings.RandomSeed",
            "numericSettings.AbsoluteTolerance",
            "numericSettings.RelativeTolerance",
            "numericSettings.MissingValuePolicyIdentifier",
            "numericSettings.InfiniteValuePolicyIdentifier",
        }, numericalTrace.Fields.Skip(1).Take(5).Select(field => field.FieldPath));
        WindowSensitivityIdentityFieldTrace preflightField = Assert.Single(policyTrace.Fields.Where(field => field.FieldPath == "preflightIdentity"));
        Assert.Equal(174, preflightField.ByteOffset);
        Assert.Equal(109, preflightField.PayloadLength);
        Assert.Equal(policyTrace.Identity, WindowSensitivityExecutionIdentity.CalculateExecutionPolicyIdentity(
            empty.Specification!,
            empty.PreflightIdentity!,
            WindowSensitivityExecutionResourcePolicy.Default,
            identityDependency));
        Assert.Equal(numericalTrace.Identity, WindowSensitivityExecutionIdentity.CalculateNumericalResultIdentity(
            empty.Specification!,
            empty.PreflightIdentity!,
            Array.Empty<WindowSensitivityCandidateExecution>(),
            Array.Empty<WindowSensitivityAggregateRecord>(),
            identityDependency));
        DescriptiveExperimentNumericSettings changedBudgets = new(
            17,
            1e-10,
            1e-8,
            DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
            DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier,
            9_000_000,
            200_000_000,
            60_000);
        WindowSensitivitySpecificationRequest changedBudgetRequest = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            emptySchedule,
            emptyRequest.ResourcePolicy,
            numericSettings: changedBudgets);
        WindowSensitivityPreflightResult changedBudgetPreflight = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, changedBudgetRequest));
        Assert.True(changedBudgetPreflight.Succeeded, string.Join(";", changedBudgetPreflight.DiagnosticCodes));
        Assert.NotEqual(empty.Specification.SpecificationIdentity, changedBudgetPreflight.Specification!.SpecificationIdentity);
        Assert.NotEqual(empty.PreflightIdentity, changedBudgetPreflight.PreflightIdentity);
        Assert.NotEqual(policyTrace.Identity, WindowSensitivityExecutionIdentity.CalculateExecutionPolicyIdentity(
            changedBudgetPreflight.Specification,
            changedBudgetPreflight.PreflightIdentity!,
            WindowSensitivityExecutionResourcePolicy.Default,
            identityDependency));
        Assert.Equal(numericalTrace.Identity, WindowSensitivityExecutionIdentity.CalculateNumericalResultIdentity(
            changedBudgetPreflight.Specification,
            changedBudgetPreflight.PreflightIdentity!,
            Array.Empty<WindowSensitivityCandidateExecution>(),
            Array.Empty<WindowSensitivityAggregateRecord>(),
            identityDependency));
        NumericalDependencyEvidence changedDependency = new(
            identityDependency.SourceCommit,
            identityDependency.SourceEvidenceProvenance,
            identityDependency.BuildTimeSourceWorkingTreeClean,
            identityDependency.CorePackageIdentity,
            identityDependency.CorePackageArchiveSha256,
            identityDependency.CoreResolvedPackageSha256,
            identityDependency.SignalProcessingPackageIdentity,
            identityDependency.SignalProcessingPackageArchiveSha256,
            identityDependency.SignalProcessingResolvedPackageSha256,
            identityDependency.CoreAssembly,
            identityDependency.SignalProcessingAssembly,
            identityDependency.RuntimeDescription + "-identity-mutation",
            identityDependency.ProcessArchitecture,
            identityDependency.OperatingSystemArchitecture);
        Assert.NotEqual(policyTrace.Identity, WindowSensitivityExecutionIdentity.CalculateExecutionPolicyIdentity(
            empty.Specification!, empty.PreflightIdentity!, WindowSensitivityExecutionResourcePolicy.Default, changedDependency));
        Assert.NotEqual(numericalTrace.Identity, WindowSensitivityExecutionIdentity.CalculateNumericalResultIdentity(
            empty.Specification!, empty.PreflightIdentity!, Array.Empty<WindowSensitivityCandidateExecution>(),
            Array.Empty<WindowSensitivityAggregateRecord>(), changedDependency));
        NumericalDependencyEvidence changedAssemblyPaths = new(
            identityDependency.SourceCommit,
            identityDependency.SourceEvidenceProvenance,
            identityDependency.BuildTimeSourceWorkingTreeClean,
            identityDependency.CorePackageIdentity,
            identityDependency.CorePackageArchiveSha256,
            identityDependency.CoreResolvedPackageSha256,
            identityDependency.SignalProcessingPackageIdentity,
            identityDependency.SignalProcessingPackageArchiveSha256,
            identityDependency.SignalProcessingResolvedPackageSha256,
            new NumericalAssemblyEvidence(
                identityDependency.CoreAssembly.AssemblyIdentity,
                identityDependency.CoreAssembly.Location + "-operational-path-change",
                identityDependency.CoreAssembly.Sha256),
            new NumericalAssemblyEvidence(
                identityDependency.SignalProcessingAssembly.AssemblyIdentity,
                identityDependency.SignalProcessingAssembly.Location + "-operational-path-change",
                identityDependency.SignalProcessingAssembly.Sha256),
            identityDependency.RuntimeDescription,
            identityDependency.ProcessArchitecture,
            identityDependency.OperatingSystemArchitecture);
        Assert.Equal(policyTrace.Identity, WindowSensitivityExecutionIdentity.CalculateExecutionPolicyIdentity(
            empty.Specification!, empty.PreflightIdentity!, WindowSensitivityExecutionResourcePolicy.Default, changedAssemblyPaths));
        Assert.Equal(numericalTrace.Identity, WindowSensitivityExecutionIdentity.CalculateNumericalResultIdentity(
            empty.Specification!, empty.PreflightIdentity!, Array.Empty<WindowSensitivityCandidateExecution>(),
            Array.Empty<WindowSensitivityAggregateRecord>(), changedAssemblyPaths));
        DescriptiveExperimentNumericSettings changedTolerance = new(
            17,
            2e-10,
            1e-8,
            DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
            DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier,
            10_000_000,
            100_000_000,
            30_000);
        WindowSensitivitySpecificationRequest changedToleranceRequest = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            emptySchedule,
            emptyRequest.ResourcePolicy,
            numericSettings: changedTolerance);
        WindowSensitivityPreflightResult changedTolerancePreflight = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, changedToleranceRequest));
        Assert.True(changedTolerancePreflight.Succeeded, string.Join(";", changedTolerancePreflight.DiagnosticCodes));
        Assert.NotEqual(numericalTrace.Identity, WindowSensitivityExecutionIdentity.CalculateNumericalResultIdentity(
            changedTolerancePreflight.Specification!,
            changedTolerancePreflight.PreflightIdentity!,
            Array.Empty<WindowSensitivityCandidateExecution>(),
            Array.Empty<WindowSensitivityAggregateRecord>(),
            identityDependency));
        WindowSensitivityIdentityTrace primitiveTrace = WindowSensitivityExecutionIdentity.TracePrimitiveContractFixture();
        Assert.Equal("aetherion.test.canonical-primitives.v1:5dee94b2d3a4934c31da23fc2cb4b9e5c7c1a2626dae24eca1f92798815bb594", primitiveTrace.Identity);
        Assert.Equal(16, primitiveTrace.Fields.Length);
        Assert.Equal("070400000000000000", Assert.Single(primitiveTrace.Fields.Where(field => field.FieldPath == "dateOnlyMinimum")).EncodedBytesHex);
        Assert.Equal("0704000000dab93700", Assert.Single(primitiveTrace.Fields.Where(field => field.FieldPath == "dateOnlyMaximum")).EncodedBytesHex);
        Assert.Equal("05080000000000000000000000", Assert.Single(primitiveTrace.Fields.Where(field => field.FieldPath == "negativeZeroDouble")).EncodedBytesHex);
        Assert.Equal((byte)2, Assert.Single(primitiveTrace.Fields.Where(field => field.FieldPath == "int32One")).TypeDiscriminator);
        Assert.Equal((byte)3, Assert.Single(primitiveTrace.Fields.Where(field => field.FieldPath == "int64One")).TypeDiscriminator);
        Assert.Equal((byte)4, Assert.Single(primitiveTrace.Fields.Where(field => field.FieldPath == "booleanTrue")).TypeDiscriminator);
        Assert.Equal((byte)6, Assert.Single(primitiveTrace.Fields.Where(field => field.FieldPath == "lifecycleEnumZero")).TypeDiscriminator);
        Assert.Throws<System.Text.EncoderFallbackException>(() => WindowSensitivityExecutionIdentity.TraceStringPrimitive("\ud800"));
        Assert.Throws<ArgumentOutOfRangeException>(() => WindowSensitivityExecutionIdentity.TraceDoublePrimitive(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => WindowSensitivityExecutionIdentity.TraceDoublePrimitive(double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => WindowSensitivityExecutionIdentity.TraceDoublePrimitive(double.NegativeInfinity));
        EffectiveDescriptiveNumericContext exactContext = new(
            17,
            1e-10,
            1e-8,
            10_000_000,
            95,
            TimeSpan.FromSeconds(30),
            DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
            DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier);
        Assert.NotEqual(
            WindowSensitivityExecutionIdentity.CalculateLocalTransformationContextIdentity(
                "transformation-identity", "options", "price", exactContext, identityDependency, [0d], 1, CancellationToken.None),
            WindowSensitivityExecutionIdentity.CalculateLocalTransformationContextIdentity(
                "transformation-identity", "options", "price", exactContext, identityDependency, [-0d], 1, CancellationToken.None));
        WindowSensitivityIdentityTrace populationTrace = WindowSensitivityExecutionIdentity.TraceRealizedPopulationIdentity(
            "aetherion.a2.window-sensitivity-population.v1:0000000000000000000000000000000000000000000000000000000000000000",
            "P-C02-W01-W02-E01",
            true,
            WindowSensitivityPopulationExecutionState.Failed);
        Assert.Equal("aetherion.a2.window-sensitivity-realized-population.v1:b72bf9e954b8876d71a3fb70343d3d1ee607a4b0560c95fee7712661dcec187e", populationTrace.Identity);
        Assert.Equal(6, populationTrace.Fields.Length);
        Assert.Equal("Aetherion.Research.Contracts.WindowSensitivityPopulationExecutionState", populationTrace.Fields[4].DeclaredType);
        Assert.Equal("Failed (3)", populationTrace.Fields[4].CanonicalValue);
        Assert.Throws<ArgumentException>(() => WindowSensitivityExecutionIdentity.CalculateRealizedPopulationIdentity(
            "aetherion.a2.window-sensitivity-population.v1:0000000000000000000000000000000000000000000000000000000000000000",
            "P-C02-W01-W02-E01",
            false,
            WindowSensitivityPopulationExecutionState.Failed));
        Assert.NotEqual(populationTrace.Identity, WindowSensitivityExecutionIdentity.CalculateRealizedPopulationIdentity(
            "aetherion.a2.window-sensitivity-population.v1:0000000000000000000000000000000000000000000000000000000000000000",
            "P-C02-W01-W02-E01",
            true,
            WindowSensitivityPopulationExecutionState.Succeeded));
        Assert.NotEqual(populationTrace.Identity, WindowSensitivityExecutionIdentity.CalculateRealizedPopulationIdentity(
            "aetherion.a2.window-sensitivity-population.v1:0000000000000000000000000000000000000000000000000000000000000000",
            "P-C02-W03-W02-E01",
            true,
            WindowSensitivityPopulationExecutionState.Failed));
        Assert.NotEqual(populationTrace.Identity, WindowSensitivityExecutionIdentity.CalculateRealizedPopulationIdentity(
            "aetherion.a2.window-sensitivity-population.v1:1111111111111111111111111111111111111111111111111111111111111111",
            "P-C02-W01-W02-E01",
            true,
            WindowSensitivityPopulationExecutionState.Failed));
        WindowSensitivityExecutionWorkflow executionWorkflow = new(
            new TestDependencyEvidenceProvider(),
            static (_, cancellationToken) => cancellationToken.ThrowIfCancellationRequested());
        WindowSensitivityExecutionResult execution = await executionWorkflow.ExecuteAsync(
            new WindowSensitivityExecutionRequest(new(fixture.StorePath, emptyRequest), empty));
        Assert.True(execution.Succeeded, string.Join(";", execution.FailureCodes));
        Assert.Empty(execution.Candidates);
        Assert.Equal(1_872, execution.Aggregates.Length);
        Assert.All(execution.Aggregates, aggregate => Assert.Equal(AggregateSummaryStatus.NoDefinedValues, aggregate.SummaryStatus));
        Assert.Equal(0, execution.ActualRetentionCounts.AdapterInvocations);
        Assert.Equal(0, execution.ActualRetentionCounts.TensorSpaceOperationsReserved);
    }

    [Fact]
    public void WindowSensitivityRealizedSupportIdentity_MatchesIndependentStateVectors()
    {
        ObservationCoordinateMapping mapping = new(
            0,
            7,
            new DateOnly(2024, 1, 2),
            null,
            null,
            ObservationAvailabilityEvidence.RetrospectiveAvailabilityUnknown);
        WindowExpectedSupportOperand expectedOperand = new(0, 0, 0, 0, 0m, 0, mapping);
        WindowExpectedSupportPoint expectedPoint = new("k001", [expectedOperand]);
        WindowSensitivityRealizedSupportPoint realizedPoint = new(
            "k001",
            [new WindowSensitivityRealizedOperand(expectedOperand, 0, 1.25d)],
            [new WindowSensitivityRealizedConfigurationValue(0, 0, 1.25d)]);
        (string Name, WindowExpectedSupportState ExpectedState, string? ExpectedReason,
            WindowSensitivityRealizedSupportState RealizedState, string? RealizedReason,
            bool IncludeExpectedPoint, bool IncludeRealizedPoint, string ExpectedIdentity, string Identity)[] cases =
        [
            ("available", WindowExpectedSupportState.Available, null, WindowSensitivityRealizedSupportState.Available, null, true, true,
                "aetherion.a2.window-common-support.v1:03008bc52219c7b2294bd08d6dd9f423b9642d65c213daac7ecb3944b55cafc6",
                "aetherion.a2.window-realized-support.v1:99055d89a8536407af4d1f5ea0f66fce3d74555789a6967534190367c0d9afef"),
            ("defined-empty", WindowExpectedSupportState.DefinedEmpty, null, WindowSensitivityRealizedSupportState.DefinedEmpty, null, false, false,
                "aetherion.a2.window-common-support.v1:80f11777ecc6c7db98e66ab3570cedfe853d8f615d999fd6df3d863036d6b0b3",
                "aetherion.a2.window-realized-support.v1:80e79763f95f5b723ae116f6bebedaeef2374de2237a57e027d8d3841ba7cd8b"),
            ("unavailable-expected", WindowExpectedSupportState.Unavailable, "required_configuration_ineligible",
                WindowSensitivityRealizedSupportState.UnavailableDueToExpectedSupport, "required_configuration_ineligible", false, false,
                "aetherion.a2.window-common-support.v1:5cadf68b10b2f167a57c48c42fc81b00998950b3106991f35c585011b02e4505",
                "aetherion.a2.window-realized-support.v1:154cdf4c6096326172f8dbaaf26a276426158a000658a0889864b3efced09b3f"),
            ("unavailable-configuration-failure", WindowExpectedSupportState.Available, null,
                WindowSensitivityRealizedSupportState.UnavailableDueToConfigurationFailure, "required_configuration_execution_failed", true, false,
                "aetherion.a2.window-common-support.v1:03008bc52219c7b2294bd08d6dd9f423b9642d65c213daac7ecb3944b55cafc6",
                "aetherion.a2.window-realized-support.v1:263758ff696f0baa37f07770179d4a8f8066fb53d7aafeca11597807d1bbb365"),
        ];

        foreach (var item in cases)
        {
            ImmutableArray<WindowExpectedSupportPoint> expectedPoints = item.IncludeExpectedPoint ? [expectedPoint] : [];
            string expectedIdentity = WindowSensitivityIdentity.CalculateExpectedSupportIdentity(
                "support-fixture",
                WindowExpectedSupportRole.C01Pair,
                WindowSupportDomain.Levels,
                [0],
                item.ExpectedState,
                item.ExpectedReason,
                expectedPoints);
            WindowExpectedComparisonSupport expected = new(
                "support-fixture",
                WindowExpectedSupportRole.C01Pair,
                WindowSupportDomain.Levels,
                [0],
                item.ExpectedState,
                item.ExpectedReason,
                expectedPoints,
                expectedIdentity);
            ImmutableArray<WindowSensitivityRealizedSupportPoint> realizedPoints = item.IncludeRealizedPoint ? [realizedPoint] : [];
            WindowSensitivityIdentityTrace trace = WindowSensitivityExecutionIdentity.TraceRealizedSupportIdentity(
                expected,
                item.RealizedState,
                item.RealizedReason,
                realizedPoints);

            Assert.Equal(item.ExpectedIdentity, expectedIdentity);
            Assert.Equal(item.ExpectedIdentity,
                Assert.Single(trace.Fields.Where(field => field.FieldPath == "expectedSupportIdentity")).CanonicalValue);
            Assert.Equal(item.Identity, trace.Identity);
            Assert.Equal(trace.Identity, WindowSensitivityExecutionIdentity.CalculateRealizedSupportIdentity(
                expected,
                item.RealizedState,
                item.RealizedReason,
                realizedPoints));
            if (item.Name == "available")
            {
                WindowSensitivityRealizedSupportPoint changedValuePoint = new(
                    "k001",
                    [new WindowSensitivityRealizedOperand(expectedOperand, 0, 1.5d)],
                    [new WindowSensitivityRealizedConfigurationValue(0, 0, 1.5d)]);
                Assert.NotEqual(trace.Identity, WindowSensitivityExecutionIdentity.CalculateRealizedSupportIdentity(
                    expected, item.RealizedState, item.RealizedReason, [changedValuePoint]));
                WindowSensitivityRealizedSupportPoint changedIndexPoint = new(
                    "k001",
                    [new WindowSensitivityRealizedOperand(new WindowExpectedSupportOperand(1, 0, 0, 0, 0m, 0, mapping), 0, 1.25d)],
                    [new WindowSensitivityRealizedConfigurationValue(1, 0, 1.25d)]);
                Assert.NotEqual(trace.Identity, WindowSensitivityExecutionIdentity.CalculateRealizedSupportIdentity(
                    expected, item.RealizedState, item.RealizedReason, [changedIndexPoint]));
                ObservationCoordinateMapping changedMapping = new(
                    0, 8, new DateOnly(2024, 1, 2), null, null,
                    ObservationAvailabilityEvidence.RetrospectiveAvailabilityUnknown);
                WindowExpectedSupportPoint changedMappingPoint = new(
                    "k001", [new WindowExpectedSupportOperand(0, 0, 0, 0, 0m, 0, changedMapping)]);
                ImmutableArray<WindowExpectedSupportPoint> changedMappingKeys = [changedMappingPoint];
                string changedMappingExpectedIdentity = WindowSensitivityIdentity.CalculateExpectedSupportIdentity(
                    "support-fixture", WindowExpectedSupportRole.C01Pair, WindowSupportDomain.Levels, [0],
                    WindowExpectedSupportState.Available, null, changedMappingKeys);
                WindowExpectedComparisonSupport changedMappingExpected = new(
                    "support-fixture", WindowExpectedSupportRole.C01Pair, WindowSupportDomain.Levels, [0],
                    WindowExpectedSupportState.Available, null, changedMappingKeys, changedMappingExpectedIdentity);
                Assert.NotEqual(trace.Identity, WindowSensitivityExecutionIdentity.CalculateRealizedSupportIdentity(
                    changedMappingExpected, item.RealizedState, item.RealizedReason, realizedPoints));
                WindowExpectedSupportPoint secondExpectedPoint = new("k002", [expectedOperand]);
                ImmutableArray<WindowExpectedSupportPoint> orderedExpectedPoints = [expectedPoint, secondExpectedPoint];
                string orderedExpectedIdentity = WindowSensitivityIdentity.CalculateExpectedSupportIdentity(
                    "support-fixture", WindowExpectedSupportRole.C01Pair, WindowSupportDomain.Levels, [0],
                    WindowExpectedSupportState.Available, null, orderedExpectedPoints);
                WindowExpectedComparisonSupport twoPointExpected = new(
                    "support-fixture", WindowExpectedSupportRole.C01Pair, WindowSupportDomain.Levels, [0],
                    WindowExpectedSupportState.Available, null, orderedExpectedPoints, orderedExpectedIdentity);
                WindowSensitivityRealizedSupportPoint secondRealizedPoint = new(
                    "k002",
                    [new WindowSensitivityRealizedOperand(expectedOperand, 1, 2.5d)],
                    [new WindowSensitivityRealizedConfigurationValue(0, 1, 2.5d)]);
                string orderedIdentity = WindowSensitivityExecutionIdentity.CalculateRealizedSupportIdentity(
                    twoPointExpected, item.RealizedState, item.RealizedReason, [realizedPoint, secondRealizedPoint]);
                string reversedIdentity = WindowSensitivityExecutionIdentity.CalculateRealizedSupportIdentity(
                    twoPointExpected, item.RealizedState, item.RealizedReason, [secondRealizedPoint, realizedPoint]);
                Assert.NotEqual(orderedIdentity, reversedIdentity);
            }
            _ = new WindowSensitivityRealizedSupport(
                expected,
                item.RealizedState,
                realizedPoints,
                item.RealizedReason,
                trace.Identity);
        }
    }

    [Fact]
    public async Task WindowSensitivityPreflight_StrictAdmissionUsesTheExactCandidateCutoffAndSeparateWarmup()
    {
        using Fixture fixture = await CreateFixtureAsync(
            sessionCount: 273,
            includeAvailability: true,
            availabilityOverrideIndex: 249,
            availabilityOverride: new DateTimeOffset(2023, 1, 3, 23, 0, 0, TimeSpan.Zero),
            startingSession: FirstSessionForOrdinal(249, new DateOnly(2022, 12, 29)));
        WindowSensitivitySpecificationRequest specification = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            new WindowSensitivityOriginScheduleRequest(fixture.Sessions[251], fixture.Sessions[272], 21, fixture.Sessions[272], true),
            new WindowSensitivityResourcePolicy(maximumCandidateOrigins: 2, maximumConfigurationRecords: 32),
            admissionMode: DescriptiveExperimentAdmissionMode.StrictPointInTime);

        WindowSensitivityPreflightResult result = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new WindowSensitivityPreflightRequest(fixture.StorePath, specification));

        Assert.True(result.Succeeded, string.Join(";", result.DiagnosticCodes));
        Assert.Equal(2, result.Candidates.Length);
        WindowSensitivityCandidatePreflight at251 = result.Candidates[0];
        Assert.Equal(new DateOnly(2023, 1, 3), fixture.Sessions[251]);
        Assert.Equal(new DateOnly(2023, 2, 2), fixture.Sessions[272]);
        Assert.Equal(new DateTimeOffset(2023, 1, 3, 22, 0, 0, TimeSpan.Zero), at251.InformationCutoffUtc);
        Assert.Equal(
            fixture.Sessions.Skip(188).Take(61).Concat([fixture.Sessions[250], fixture.Sessions[251]]),
            at251.Configurations[0].FittingSupport!.FittingMappings.Select(mapping => mapping.OriginalSessionDate));
        Assert.Equal(
            fixture.Sessions.Skip(184).Take(4),
            at251.Configurations[3].WarmupSupport!.Mappings.Select(mapping => mapping.OriginalSessionDate));
        Assert.Equal(
            fixture.Sessions.Skip(125).Take(124).Concat([fixture.Sessions[250], fixture.Sessions[251]]),
            at251.Configurations[4].FittingSupport!.FittingMappings.Select(mapping => mapping.OriginalSessionDate));
        Assert.Equal(
            fixture.Sessions.Skip(121).Take(4),
            at251.Configurations[7].WarmupSupport!.Mappings.Select(mapping => mapping.OriginalSessionDate));
        Assert.All(at251.Configurations.Skip(8), cell => Assert.Equal(WindowSensitivityEligibilityStatus.Excluded, cell.EligibilityStatus));
        Assert.Contains(fixture.Sessions[249], result.Candidates[1].Configurations[0].FittingSupport!.FittingMappings.Select(mapping => mapping.OriginalSessionDate));
    }

    [Fact]
    public async Task WindowSensitivityPreflight_RejectsGapsOnlyInAffectedSupportsAndCompressionPreservesPhysicalRows()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 300, omittedSessionIndices: [180]);
        WindowSensitivityOriginScheduleRequest schedule = new(fixture.Sessions[243], fixture.Sessions[243], 1, fixture.Sessions[243], false);
        WindowSensitivitySpecificationRequest rejecting = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            schedule,
            gapPolicy: ObservationGapPolicy.Reject);
        WindowSensitivitySpecificationRequest compressing = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            schedule,
            gapPolicy: ObservationGapPolicy.CompressEligibleObservations);

        WindowSensitivityPreflightWorkflow workflow = new();
        WindowSensitivityPreflightResult rejected = await workflow.PrepareAsync(new(fixture.StorePath, rejecting));
        WindowSensitivityPreflightResult compressed = await workflow.PrepareAsync(new(fixture.StorePath, compressing));

        Assert.True(rejected.Succeeded, string.Join(";", rejected.DiagnosticCodes));
        Assert.True(compressed.Succeeded, string.Join(";", compressed.DiagnosticCodes));
        WindowSensitivityCandidatePreflight rejectedCandidate = Assert.Single(rejected.Candidates);
        WindowSensitivityCandidatePreflight compressedCandidate = Assert.Single(compressed.Candidates);
        Assert.Equal(WindowSensitivityEligibilityStatus.Eligible, rejectedCandidate.Configurations[0].EligibilityStatus);
        Assert.Equal(WindowSensitivityEligibilityStatus.Excluded, rejectedCandidate.Configurations[4].EligibilityStatus);
        Assert.Equal(WindowSensitivityEligibilityStatus.Eligible, compressedCandidate.Configurations[4].EligibilityStatus);
        ImmutableArray<ObservationCoordinateMapping> fittingMappings = compressedCandidate.Configurations[4].FittingSupport!.FittingMappings;
        Assert.Equal(126, fittingMappings.Length);
        Assert.DoesNotContain(fixture.Sessions[180], fittingMappings.Select(mapping => mapping.OriginalSessionDate));
        Assert.Equal(182, Assert.Single(fittingMappings, mapping => mapping.OriginalSessionDate == fixture.Sessions[181]).SourceRowNumber);
    }

    [Fact]
    public async Task WindowSensitivityPreflight_PropagatesCancellationBeforePublication()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 300);
        DateOnly origin = fixture.Sessions[^1];
        WindowSensitivitySpecificationRequest specification = await CreateWindowSensitivitySpecificationRequestAsync(
            fixture,
            new WindowSensitivityOriginScheduleRequest(origin, origin, 1, origin, true));
        WindowSensitivityPreflightWorkflow workflow = new((checkpoint, token) =>
        {
            if (checkpoint == WindowSensitivityPreflightCheckpoint.BeforePublication)
            {
                throw new OperationCanceledException(token);
            }
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => workflow.PrepareAsync(
            new WindowSensitivityPreflightRequest(fixture.StorePath, specification)));
    }

    [Fact]
    public async Task DescriptiveExperimentExecution_ProducesMatchedConstantSignalResultsAndRepeatableIdentities()
    {
        using Fixture fixture = await CreateFixtureAsync(
            sessionCount: 130,
            adjustedCloseValues: Enumerable.Repeat(100m, 130).ToArray());
        DateOnly origin = fixture.Sessions[^1];
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, specification));
        Assert.True(preflight.Succeeded, string.Join(";", preflight.DiagnosticCodes));
        DescriptiveExperimentExecutionRequest request = new(preflight);
        DescriptiveExperimentExecutionWorkflow workflow = new();

        DescriptiveExperimentExecutionResult result = await workflow.ExecuteAsync(request);
        DescriptiveExperimentExecutionResult repeated = await workflow.ExecuteAsync(request);

        Assert.Equal(ExperimentExecutionLifecycleStatus.Completed, result.Status);
        Assert.Equal(4, result.Candidates.Single().Configurations.Length);
        Assert.All(result.Candidates.Single().Configurations, configuration => Assert.Equal(ConfigurationExecutionStatus.Succeeded, configuration.Status));
        Assert.Equal(126, result.Candidates.Single().Configurations[0].Transformation!.TransformedSignal.Count);
        Assert.Equal(126, result.Candidates.Single().Configurations[0].Transformation!.ResidualSignal.Count);
        Assert.Equal(16, result.Candidates.Single().Configurations[0].Metrics.Length);
        Assert.Equal(3, result.Comparisons.Count(comparison => comparison.Population == DescriptiveComparisonPopulation.PrimaryRealizedCohort));
        Assert.Equal(3, result.Comparisons.Count(comparison => comparison.Population == DescriptiveComparisonPopulation.SupplementaryPairwise));
        PairedComparisonResult firstComparison = result.Comparisons[0];
        Assert.Equal(126, firstComparison.Supports.Single(support => support.Domain == MatchedSupportDomain.Levels).RealizedCount);
        Assert.Equal(125, firstComparison.Supports.Single(support => support.Domain == MatchedSupportDomain.FirstDifferences).RealizedCount);
        Assert.Equal(124, firstComparison.Supports.Single(support => support.Domain == MatchedSupportDomain.SecondDifferences).RealizedCount);
        foreach (PairedComparisonResult comparison in result.Comparisons)
        {
            Assert.Equal(ComparisonMetricStatus.MathematicallyUndefined, comparison.Metrics.Single(metric => metric.Identifier == DescriptiveExperimentComparisonEngine.RoughnessRatioMetric).Status);
            Assert.Equal(ComparisonMetricStatus.MathematicallyUndefined, comparison.Metrics.Single(metric => metric.Identifier == DescriptiveExperimentComparisonEngine.RoughnessReductionMetric).Status);
            Assert.Equal(0d, comparison.Metrics.Single(metric => metric.Identifier == DescriptiveExperimentComparisonEngine.NetChangeDifferenceMetric).Value);
            DescriptiveComparisonMetricResult agreement = comparison.Metrics.Single(metric => metric.Identifier == DescriptiveExperimentComparisonEngine.DirectionAgreementMetric);
            Assert.Equal(1d, agreement.Value);
            Assert.Equal(125, agreement.Numerator);
            Assert.Equal(125, agreement.Denominator);
            Assert.Equal(125, agreement.DirectionContingencyCounts[4]);
        }

        Assert.Equal(80, result.Aggregates.Length);
        DescriptiveMetricAggregate roughness = result.Aggregates.Single(aggregate =>
            aggregate.PopulationIdentifier == "PrimaryRealizedCohort.E01-E02"
            && aggregate.MetricIdentifier == DescriptiveExperimentComparisonEngine.RoughnessRatioMetric);
        Assert.Equal(1, roughness.ExpectedOriginCount);
        Assert.Equal(1, roughness.UndefinedMetricCount);
        Assert.Equal(0, roughness.SuccessfulUnavailableMetricCount);
        Assert.Null(roughness.Mean);
        Assert.Equal(result.ExecutionPolicyIdentity!.Value, repeated.ExecutionPolicyIdentity!.Value);
        Assert.Equal(result.NumericalResultIdentity!.Value, repeated.NumericalResultIdentity!.Value);
        Assert.Equal(result.ResultContentIdentity!.Value, repeated.ResultContentIdentity!.Value);
        Assert.NotEqual(result.OperationalRunIdentity, repeated.OperationalRunIdentity);
        Assert.True(File.Exists(result.DependencyEvidence!.CoreAssembly.Location));
        Assert.True(File.Exists(result.DependencyEvidence.SignalProcessingAssembly.Location));
        Assert.Equal("499e2dff34637386bdea82663d0871fe08fe6392", result.DependencyEvidence.SourceCommit);
        Assert.Equal(NumericalDependencyBaseline.AcceptedBuildTimeSourceEvidenceProvenance, result.DependencyEvidence.SourceEvidenceProvenance);
        Assert.True(result.DependencyEvidence.BuildTimeSourceWorkingTreeClean);
        Assert.Equal("TensorSpace.Core/1.0.0", result.DependencyEvidence.CorePackageIdentity);
        Assert.Equal("TensorSpace.SignalProcessing/1.0.0", result.DependencyEvidence.SignalProcessingPackageIdentity);
        Assert.Equal(result.DependencyEvidence.CorePackageArchiveSha256, result.DependencyEvidence.CoreResolvedPackageSha256);
        Assert.Equal(result.DependencyEvidence.SignalProcessingPackageArchiveSha256, result.DependencyEvidence.SignalProcessingResolvedPackageSha256);
        Assert.Equal("d8aac149904e9634299d1e8a69f982fc65c13f3989cebef225caa506f0620525", result.DependencyEvidence.CoreAssembly.Sha256);
        Assert.Equal("3923a46537755c9d260e3b6be28d357b697f9f76a719a88891a74b2469e9c3d7", result.DependencyEvidence.SignalProcessingAssembly.Sha256);
    }

    [Fact]
    public async Task DescriptiveExperimentExecutionContracts_RejectContradictoryRetainedEvidence()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130);
        DateOnly origin = fixture.Sessions[^1];
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, specification));
        DescriptiveExperimentExecutionResult result = await new DescriptiveExperimentExecutionWorkflow(new TestDependencyEvidenceProvider())
            .ExecuteAsync(new(preflight));
        DescriptiveExperimentConfigurationExecution configuration = result.Candidates.Single().Configurations[0];

        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentConfigurationExecution(
            configuration.Preflight,
            ConfigurationExecutionStatus.Succeeded,
            configuration.Transformation,
            configuration.Operations.Take(3),
            []));
        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentConfigurationExecution(
            configuration.Preflight,
            ConfigurationExecutionStatus.Succeeded,
            configuration.Transformation,
            configuration.Operations.Reverse(),
            []));
        Assert.Throws<ArgumentException>(() => new PairedComparisonResult(
            result.Comparisons[0].Population,
            result.Comparisons[0].CandidateOrdinal,
            result.Comparisons[0].OriginSession,
            result.Comparisons[0].InformationCutoffUtc,
            result.Comparisons[0].FittingSupportIdentity,
            result.Comparisons[0].OriginExperimentIdentifier,
            result.Comparisons[0].TransformedExperimentIdentifier,
            result.Comparisons[0].Supports,
            result.Comparisons[0].Metrics.Take(3)));

        Assert.Throws<ArgumentException>(() => new ConfigurationExecutionCoverage("E01", 2, 1, 1, 1, 0, 0));
        DescriptiveMetricAggregate aggregate = result.Aggregates[0];
        Assert.Throws<ArgumentException>(() => new DescriptiveMetricAggregate(
            aggregate.PopulationIdentifier,
            aggregate.MetricIdentifier,
            aggregate.NumericalUnit,
            aggregate.ExpectedOriginCount,
            aggregate.EligibleOriginCount,
            aggregate.AttemptedOriginCount,
            aggregate.SuccessfulOriginCount,
            aggregate.PreflightExcludedOriginCount,
            aggregate.EligibleNotAttemptedOriginCount,
            aggregate.AttemptedFailedOriginCount,
            aggregate.DefinedMetricCount,
            aggregate.UndefinedMetricCount,
            aggregate.SuccessfulUnavailableMetricCount + 1,
            aggregate.SummaryStatus,
            aggregate.SummaryFailureCode,
            aggregate.NumericContext,
            aggregate.NumericalDiagnostics,
            aggregate.Mean,
            aggregate.Minimum,
            aggregate.Maximum));

        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentExecutionResult(
            ExperimentExecutionLifecycleStatus.Completed,
            result.Cohort,
            result.Candidates,
            result.Comparisons,
            result.Aggregates,
            result.Coverage,
            result.DependencyEvidence,
            result.ExecutionPolicyIdentity,
            result.NumericalResultIdentity,
            result.ResultContentIdentity,
            ["contradictory.completed.failure"],
            Guid.NewGuid()));
        ExecutionCoverage incompleteComparisonCoverage = new(
            result.Coverage.ScheduledCandidateCount,
            result.Coverage.CommonCohortEligibleCount,
            result.Coverage.PrimaryRealizedOriginCount,
            result.Coverage.AttemptedConfigurationCount,
            result.Coverage.Configurations,
            0,
            result.Coverage.SupplementaryComparisonCount);
        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentExecutionResult(
            result.Status,
            result.Cohort,
            result.Candidates,
            result.Comparisons,
            result.Aggregates,
            incompleteComparisonCoverage,
            result.DependencyEvidence,
            result.ExecutionPolicyIdentity,
            result.NumericalResultIdentity,
            result.ResultContentIdentity,
            result.FailureCodes,
            Guid.NewGuid()));
    }

    [Fact]
    public async Task DescriptiveExperimentExecution_FailedLaterOperationRetainsEvidenceButExcludesConfigurationMetricsFromAggregates()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130);
        DateOnly origin = fixture.Sessions[^1];
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, specification));
        Assert.True(preflight.Succeeded, string.Join(";", preflight.DiagnosticCodes));

        DescriptiveMetricOperationResult ExecuteInjected(
            string configurationIdentifier,
            DescriptiveExperimentOperationKind operation,
            SignalTransformationResult transformation,
            NumericContext numericContext,
            CancellationToken cancellationToken)
        {
            if (configurationIdentifier == "E04" && operation == DescriptiveExperimentOperationKind.AnalyzeFirstDifferences)
            {
                return TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(
                    transformation,
                    new NumericContext(budget: new NumericBudget(1, 1, TimeSpan.FromMinutes(1))),
                    cancellationToken);
            }

            return operation switch
            {
                DescriptiveExperimentOperationKind.AnalyzeSignal => TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(transformation, numericContext, cancellationToken),
                DescriptiveExperimentOperationKind.AnalyzeFirstDifferences => TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(transformation, numericContext, cancellationToken),
                DescriptiveExperimentOperationKind.AnalyzeSecondDifferences => TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferences(transformation, numericContext, cancellationToken),
                DescriptiveExperimentOperationKind.AnalyzeResiduals => TensorSpaceDescriptiveMetricAdapter.AnalyzeResiduals(transformation, numericContext, cancellationToken),
                _ => throw new InvalidOperationException("Unexpected descriptive operation."),
            };
        }

        DescriptiveExperimentExecutionResult result = await new DescriptiveExperimentExecutionWorkflow(
            new TestDependencyEvidenceProvider(),
            operationExecutor: ExecuteInjected)
            .ExecuteAsync(new(preflight));

        DescriptiveExperimentConfigurationExecution failedConfiguration = result.Candidates.Single().Configurations.Single(configuration =>
            configuration.Preflight.ExperimentIdentifier == "E04");
        Assert.Equal(ExperimentExecutionLifecycleStatus.CompletedWithFailures, result.Status);
        Assert.Equal(ConfigurationExecutionStatus.Failed, failedConfiguration.Status);
        Assert.Equal(2, failedConfiguration.Operations.Length);
        Assert.True(failedConfiguration.Operations[0].Result.Succeeded);
        Assert.False(failedConfiguration.Operations[1].Result.Succeeded);
        Assert.Contains(failedConfiguration.Metrics, metric => metric.Identifier == "aetherion.descriptive.signal.mean.v1" && metric.Value.HasValue);

        DescriptiveMetricAggregate e04SignalMean = result.Aggregates.Single(aggregate =>
            aggregate.PopulationIdentifier == "configuration.E04"
            && aggregate.MetricIdentifier == "aetherion.descriptive.signal.mean.v1");
        Assert.Equal(1, e04SignalMean.ExpectedOriginCount);
        Assert.Equal(1, e04SignalMean.EligibleOriginCount);
        Assert.Equal(1, e04SignalMean.AttemptedOriginCount);
        Assert.Equal(0, e04SignalMean.SuccessfulOriginCount);
        Assert.Equal(1, e04SignalMean.AttemptedFailedOriginCount);
        Assert.Equal(0, e04SignalMean.DefinedMetricCount);
        Assert.Equal(AggregateSummaryStatus.NoDefinedValues, e04SignalMean.SummaryStatus);
        Assert.Null(e04SignalMean.Mean);
        Assert.Equal(0, result.Coverage.PrimaryRealizedOriginCount);
        Assert.Empty(result.Comparisons.Where(comparison => comparison.Population == DescriptiveComparisonPopulation.PrimaryRealizedCohort));
        Assert.Equal(
            new[] { "E02", "E03" },
            result.Comparisons
                .Where(comparison => comparison.Population == DescriptiveComparisonPopulation.SupplementaryPairwise)
                .Select(comparison => comparison.TransformedExperimentIdentifier)
                .Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task DescriptiveExperimentExecution_AggregationFailureIsExplicitAndAffectsTerminalLifecycle()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130);
        DateOnly origin = fixture.Sessions[^1];
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, specification));
        DescriptiveScalarStatisticsResult FailAggregateStatistics(
            IReadOnlyList<double> values,
            string unit,
            NumericContext _,
            CancellationToken cancellationToken) => TensorSpaceDescriptiveMetricAdapter.AnalyzeScalarPopulation(
                values,
                unit,
                new NumericContext(budget: new NumericBudget(1, 1, TimeSpan.FromMinutes(1))),
                cancellationToken);

        DescriptiveExperimentExecutionResult result = await new DescriptiveExperimentExecutionWorkflow(
            new TestDependencyEvidenceProvider(),
            aggregationStatisticsAnalyzer: FailAggregateStatistics)
            .ExecuteAsync(new(preflight));

        Assert.Equal(ExperimentExecutionLifecycleStatus.CompletedWithFailures, result.Status);
        Assert.All(result.Candidates.Single().Configurations, configuration => Assert.Equal(ConfigurationExecutionStatus.Succeeded, configuration.Status));
        Assert.Contains(result.FailureCodes, code => code.StartsWith("aggregation.", StringComparison.Ordinal));
        Assert.Contains(result.Aggregates, aggregate => aggregate.SummaryStatus == AggregateSummaryStatus.CalculationFailure);
        Assert.All(result.Aggregates.Where(aggregate => aggregate.SummaryStatus == AggregateSummaryStatus.CalculationFailure), aggregate =>
        {
            Assert.NotNull(aggregate.SummaryFailureCode);
            Assert.Null(aggregate.Mean);
            Assert.NotNull(aggregate.NumericContext);
        });
    }

    [Fact]
    public async Task DescriptiveExperimentExecution_LinearRampPreservesChangesAndExpectedResidualOffsets()
    {
        using Fixture fixture = await CreateFixtureAsync(
            sessionCount: 130,
            adjustedCloseValues: Enumerable.Range(0, 130).Select(index => 100m + index).ToArray());
        DateOnly origin = fixture.Sessions[^1];
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, specification));

        DescriptiveExperimentExecutionResult result = await new DescriptiveExperimentExecutionWorkflow()
            .ExecuteAsync(new(preflight));

        Assert.Equal(ExperimentExecutionLifecycleStatus.Completed, result.Status);
        double[] expectedResidualMeanAbsolute = [0d, 0.5d, 1d, 2d];
        for (int index = 0; index < result.Candidates.Single().Configurations.Length; index++)
        {
            DescriptiveExperimentConfigurationExecution configuration = result.Candidates.Single().Configurations[index];
            Assert.Equal(1d, configuration.Metrics.Single(metric => metric.Identifier == "aetherion.descriptive.signal.mean-absolute-first-difference.v1").Value);
            Assert.Equal(0d, configuration.Metrics.Single(metric => metric.Identifier == "aetherion.descriptive.signal.mean-absolute-second-difference.v1").Value);
            Assert.Equal(expectedResidualMeanAbsolute[index], configuration.Metrics.Single(metric => metric.Identifier == "aetherion.descriptive.residual.mean-absolute.v1").Value);
        }

        foreach (PairedComparisonResult comparison in result.Comparisons)
        {
            Assert.Equal(1d, comparison.Metrics.Single(metric => metric.Identifier == DescriptiveExperimentComparisonEngine.RoughnessRatioMetric).Value);
            Assert.Equal(0d, comparison.Metrics.Single(metric => metric.Identifier == DescriptiveExperimentComparisonEngine.RoughnessReductionMetric).Value);
            Assert.Equal(0d, comparison.Metrics.Single(metric => metric.Identifier == DescriptiveExperimentComparisonEngine.NetChangeDifferenceMetric).Value);
            Assert.Equal(1d, comparison.Metrics.Single(metric => metric.Identifier == DescriptiveExperimentComparisonEngine.DirectionAgreementMetric).Value);
        }
    }

    [Fact]
    public async Task DescriptiveExperimentExecution_ValidatesPositiveFinancialSignalFamiliesAndDistinctComparisonEvidence()
    {
        (string Name, Func<int, decimal> ValueAt)[] families =
        [
            ("constant", _ => 100m),
            ("increasing-ramp", index => 100m + index * 0.25m),
            ("decreasing-ramp", index => 140m - index * 0.25m),
            ("alternating", index => index % 2 == 0 ? 101m : 99m),
            ("sinusoidal", index => 100m + (decimal)Math.Round(Math.Sin(index * Math.PI / 6d), 6)),
            ("isolated-spike", index => 100m + (index == 64 ? 9m : 0m)),
            ("level-shift", index => index >= 65 ? 106m : 100m),
            ("direction-reversal", index => index < 65 ? 100m + index * 0.1m : 106.5m - (index - 65) * 0.1m),
            ("mixed-periodic-irregular", index => 100m + index * 0.1m + (decimal)Math.Round(Math.Sin(index * Math.PI / 6d) * 0.5d, 6) + new[] { -0.2m, 0.1m, 0.3m, -0.1m, 0.2m }[index % 5]),
            ("fixed-irregular", index => 100m + new[] { 0m, 0.4m, -0.2m, 0.7m, 0.1m, -0.3m, 0.5m, -0.1m }[index % 8]),
            ("noisy-increasing-ramp", index => 100m + index * 0.25m + (index % 2 == 0 ? 0.2m : -0.2m)),
        ];

        foreach ((string name, Func<int, decimal> valueAt) in families)
        {
            decimal[] adjustedCloses = Enumerable.Range(0, 130).Select(valueAt).ToArray();
            Assert.All(adjustedCloses, value => Assert.True(value > 0m, $"{name} must represent positive adjusted-close values."));
            using Fixture fixture = await CreateFixtureAsync(sessionCount: 130, adjustedCloseValues: adjustedCloses);
            DateOnly origin = fixture.Sessions[^1];
            DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
                fixture,
                new DescriptiveExperimentOriginSchedule(origin, origin, 1));
            DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
                .PrepareAsync(new(fixture.StorePath, specification));
            Assert.True(preflight.Succeeded, $"{name}: {string.Join(";", preflight.DiagnosticCodes)}");

            DescriptiveExperimentExecutionResult result = await new DescriptiveExperimentExecutionWorkflow()
                .ExecuteAsync(new(preflight));
            Assert.Equal(ExperimentExecutionLifecycleStatus.Completed, result.Status);
            DescriptiveExperimentConfigurationExecution identity = result.Candidates.Single().Configurations[0];
            double[] signal = adjustedCloses.Skip(4).Select(value => (double)value).ToArray();
            double[] expectedFirst = Enumerable.Range(1, signal.Length - 1)
                .Select(index => signal[index] - signal[index - 1])
                .ToArray();
            double[] expectedSecond = Enumerable.Range(2, signal.Length - 2)
                .Select(index => signal[index] - 2d * signal[index - 1] + signal[index - 2])
                .ToArray();
            DescriptiveSeriesPoint[] firstPoints = identity.Operations[1].Result.Metrics
                .Single(metric => metric.Identifier == "aetherion.descriptive.signal.first-difference.v1")
                .SeriesResult!.Points.ToArray();
            DescriptiveSeriesPoint[] secondPoints = identity.Operations[2].Result.Metrics
                .Single(metric => metric.Identifier == "aetherion.descriptive.signal.second-difference.v1")
                .SeriesResult!.Points.ToArray();

            Assert.Equal(expectedFirst.Length, firstPoints.Length);
            Assert.Equal(expectedSecond.Length, secondPoints.Length);
            for (int index = 0; index < expectedFirst.Length; index++)
            {
                Assert.Equal(expectedFirst[index], firstPoints[index].Value, 11);
            }
            for (int index = 0; index < expectedSecond.Length; index++)
            {
                Assert.Equal(expectedSecond[index], secondPoints[index].Value, 10);
            }
        }

        using Fixture noisyFixture = await CreateFixtureAsync(
            sessionCount: 130,
            adjustedCloseValues: Enumerable.Range(0, 130)
                .Select(index => 100m + index * 0.25m + (index % 2 == 0 ? 0.2m : -0.2m))
                .ToArray());
        DateOnly noisyOrigin = noisyFixture.Sessions[^1];
        DescriptiveExperimentSpecification noisySpecification = await CreateDescriptiveExperimentSpecificationAsync(
            noisyFixture,
            new DescriptiveExperimentOriginSchedule(noisyOrigin, noisyOrigin, 1));
        DescriptiveExperimentPreflightResult noisyPreflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(noisyFixture.StorePath, noisySpecification));
        DescriptiveExperimentExecutionResult noisyResult = await new DescriptiveExperimentExecutionWorkflow()
            .ExecuteAsync(new(noisyPreflight));
        PairedComparisonResult noisyComparison = noisyResult.Comparisons.Single(comparison =>
            comparison.Population == DescriptiveComparisonPopulation.PrimaryRealizedCohort
            && comparison.TransformedExperimentIdentifier == "E02");
        double roughnessReduction = noisyComparison.Metrics.Single(metric => metric.Identifier == DescriptiveExperimentComparisonEngine.RoughnessReductionMetric).Value!.Value;
        DescriptiveComparisonMetricResult noisyDirection = noisyComparison.Metrics.Single(metric => metric.Identifier == DescriptiveExperimentComparisonEngine.DirectionAgreementMetric);
        Assert.True(roughnessReduction > 0d);
        Assert.True(noisyDirection.Value is > 0d and < 1d);
        Assert.Equal(125, noisyDirection.Denominator);
    }

    [Fact]
    public async Task DescriptiveExperimentExecution_ClassifiesAndCountsAllNineDirectionContingencyCells()
    {
        (DirectionClass Identity, DirectionClass Transformed, decimal PreviousChange, decimal CurrentChange)[] cases =
        [
            (DirectionClass.Down, DirectionClass.Down, -1m, -1m),
            (DirectionClass.Down, DirectionClass.Flat, 1m, -1m),
            (DirectionClass.Down, DirectionClass.Up, 3m, -1m),
            (DirectionClass.Flat, DirectionClass.Down, -1m, 0m),
            (DirectionClass.Flat, DirectionClass.Flat, 0m, 0m),
            (DirectionClass.Flat, DirectionClass.Up, 1m, 0m),
            (DirectionClass.Up, DirectionClass.Down, -3m, 1m),
            (DirectionClass.Up, DirectionClass.Flat, -1m, 1m),
            (DirectionClass.Up, DirectionClass.Up, 1m, 1m),
        ];
        decimal[] adjustedCloses = Enumerable.Repeat(100m, cases.Length * 130).ToArray();
        for (int candidate = 0; candidate < cases.Length; candidate++)
        {
            int blockStart = candidate * 130;
            int previousEndpoint = blockStart + 128;
            int currentEndpoint = blockStart + 129;
            adjustedCloses[previousEndpoint] = 100m + cases[candidate].PreviousChange;
            adjustedCloses[currentEndpoint] = adjustedCloses[previousEndpoint] + cases[candidate].CurrentChange;
        }

        Assert.All(adjustedCloses, value => Assert.True(value > 0m));
        using Fixture fixture = await CreateFixtureAsync(sessionCount: adjustedCloses.Length, adjustedCloseValues: adjustedCloses);
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(fixture.Sessions[129], fixture.Sessions[^1], 130));
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, specification));
        Assert.True(preflight.Succeeded, string.Join(";", preflight.DiagnosticCodes));
        Assert.Equal(cases.Length, preflight.Cohort!.CommonCohortEligibleCount);

        DescriptiveExperimentExecutionResult result = await new DescriptiveExperimentExecutionWorkflow()
            .ExecuteAsync(new(preflight));

        Assert.Equal(ExperimentExecutionLifecycleStatus.Completed, result.Status);
        for (int candidateOrdinal = 0; candidateOrdinal < cases.Length; candidateOrdinal++)
        {
            var (identity, transformed, _, _) = cases[candidateOrdinal];
            PairedComparisonResult comparison = result.Comparisons.Single(item =>
                item.Population == DescriptiveComparisonPopulation.PrimaryRealizedCohort
                && item.CandidateOrdinal == candidateOrdinal
                && item.TransformedExperimentIdentifier == "E02");
            DescriptiveComparisonMetricResult agreement = comparison.Metrics.Single(metric =>
                metric.Identifier == DescriptiveExperimentComparisonEngine.DirectionAgreementMetric);
            int cell = DescriptiveExperimentComparisonEngine.DirectionContingencyCellIndex(identity, transformed);
            Assert.True(agreement.DirectionContingencyCounts[cell] > 0, $"Missing actual direction cell {identity}/{transformed}.");
        }
    }

    [Fact]
    public async Task DescriptiveExperimentExecution_HandlesEmptyPrimaryCohortAndAllConfigurationsFailing()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130);
        DateOnly earlyOrigin = fixture.Sessions[128];
        DescriptiveExperimentSpecification earlySpecification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(earlyOrigin, earlyOrigin, 1));
        DescriptiveExperimentPreflightResult earlyPreflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, earlySpecification));
        Assert.True(earlyPreflight.Succeeded, string.Join(";", earlyPreflight.DiagnosticCodes));
        Assert.Equal(0, earlyPreflight.Cohort!.CommonCohortEligibleCount);

        DescriptiveExperimentExecutionResult emptyPrimary = await new DescriptiveExperimentExecutionWorkflow(new TestDependencyEvidenceProvider())
            .ExecuteAsync(new(earlyPreflight));
        Assert.Equal(ExperimentExecutionLifecycleStatus.Completed, emptyPrimary.Status);
        Assert.Equal(0, emptyPrimary.Coverage.PrimaryRealizedOriginCount);
        Assert.Empty(emptyPrimary.Comparisons.Where(comparison => comparison.Population == DescriptiveComparisonPopulation.PrimaryRealizedCohort));
        Assert.Equal(2, emptyPrimary.Comparisons.Count(comparison => comparison.Population == DescriptiveComparisonPopulation.SupplementaryPairwise));

        DateOnly eligibleOrigin = fixture.Sessions[^1];
        DescriptiveExperimentSpecification completeSpecification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(eligibleOrigin, eligibleOrigin, 1));
        DescriptiveExperimentPreflightResult completePreflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, completeSpecification));
        DescriptiveMetricOperationResult FailEverySignalOperation(
            string _,
            DescriptiveExperimentOperationKind __,
            SignalTransformationResult transformation,
            NumericContext ___,
            CancellationToken cancellationToken) => TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(
                transformation,
                new NumericContext(budget: new NumericBudget(1, 1, TimeSpan.FromMinutes(1))),
                cancellationToken);

        DescriptiveExperimentExecutionResult allFailed = await new DescriptiveExperimentExecutionWorkflow(
            new TestDependencyEvidenceProvider(),
            operationExecutor: FailEverySignalOperation)
            .ExecuteAsync(new(completePreflight));
        Assert.Equal(ExperimentExecutionLifecycleStatus.CompletedWithFailures, allFailed.Status);
        Assert.All(allFailed.Candidates.Single().Configurations, configuration => Assert.Equal(ConfigurationExecutionStatus.Failed, configuration.Status));
        Assert.Empty(allFailed.Comparisons);
        Assert.Equal(0, allFailed.Coverage.PrimaryRealizedOriginCount);
        Assert.All(allFailed.Aggregates.Where(aggregate => aggregate.PopulationIdentifier.StartsWith("configuration.", StringComparison.Ordinal)), aggregate =>
        {
            Assert.Equal(1, aggregate.ExpectedOriginCount);
            Assert.Equal(1, aggregate.AttemptedFailedOriginCount);
            Assert.Equal(0, aggregate.DefinedMetricCount);
            Assert.Equal(AggregateSummaryStatus.NoDefinedValues, aggregate.SummaryStatus);
        });
    }

    [Fact]
    public async Task DescriptiveExperimentExecution_ReportsNegativeRoughnessReductionForWarmupDiscontinuity()
    {
        decimal[] adjustedCloses = Enumerable.Range(0, 130)
            .Select(index => index < 4 ? 100m : 100m + (index - 4) * 0.1m)
            .ToArray();
        adjustedCloses[3] = 1_000m;
        using Fixture fixture = await CreateFixtureAsync(sessionCount: adjustedCloses.Length, adjustedCloseValues: adjustedCloses);
        DateOnly origin = fixture.Sessions[^1];
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, specification));
        DescriptiveExperimentExecutionResult result = await new DescriptiveExperimentExecutionWorkflow()
            .ExecuteAsync(new(preflight));
        PairedComparisonResult comparison = result.Comparisons.Single(item =>
            item.Population == DescriptiveComparisonPopulation.PrimaryRealizedCohort
            && item.TransformedExperimentIdentifier == "E02");
        DescriptiveComparisonMetricResult reduction = comparison.Metrics.Single(metric =>
            metric.Identifier == DescriptiveExperimentComparisonEngine.RoughnessReductionMetric);

        Assert.Equal(ComparisonMetricStatus.Defined, reduction.Status);
        Assert.True(reduction.Value < 0d);
    }

    [Fact]
    public async Task DescriptiveExperimentExecution_AppendingFutureDataPreservesMatchedNumericsButChangesImportIdentity()
    {
        decimal[] prefix = Enumerable.Range(0, 130).Select(index => 100m + index * 0.1m).ToArray();
        using Fixture originalFixture = await CreateFixtureAsync(sessionCount: prefix.Length, adjustedCloseValues: prefix);
        using Fixture appendedFixture = await CreateFixtureAsync(
            sessionCount: prefix.Length + 1,
            adjustedCloseValues: [.. prefix, 777m]);
        DateOnly origin = originalFixture.Sessions[129];
        DescriptiveExperimentSpecification originalSpecification = await CreateDescriptiveExperimentSpecificationAsync(
            originalFixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentSpecification appendedSpecification = await CreateDescriptiveExperimentSpecificationAsync(
            appendedFixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentPreflightResult originalPreflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(originalFixture.StorePath, originalSpecification));
        DescriptiveExperimentPreflightResult appendedPreflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(appendedFixture.StorePath, appendedSpecification));
        DescriptiveExperimentExecutionResult original = await new DescriptiveExperimentExecutionWorkflow(new TestDependencyEvidenceProvider())
            .ExecuteAsync(new(originalPreflight));
        DescriptiveExperimentExecutionResult appended = await new DescriptiveExperimentExecutionWorkflow(new TestDependencyEvidenceProvider())
            .ExecuteAsync(new(appendedPreflight));

        Assert.NotEqual(originalSpecification.SpecificationIdentity, appendedSpecification.SpecificationIdentity);
        Assert.NotEqual(original.ResultContentIdentity!.Value, appended.ResultContentIdentity!.Value);
        for (int configurationIndex = 0; configurationIndex < 4; configurationIndex++)
        {
            DescriptiveExperimentConfigurationExecution originalConfiguration = original.Candidates.Single().Configurations[configurationIndex];
            DescriptiveExperimentConfigurationExecution appendedConfiguration = appended.Candidates.Single().Configurations[configurationIndex];
            Assert.Equal(originalConfiguration.Status, appendedConfiguration.Status);
            Assert.Equal(originalConfiguration.Metrics.Length, appendedConfiguration.Metrics.Length);
            for (int metricIndex = 0; metricIndex < originalConfiguration.Metrics.Length; metricIndex++)
            {
                DescriptiveMetricValue originalMetric = originalConfiguration.Metrics[metricIndex];
                DescriptiveMetricValue appendedMetric = appendedConfiguration.Metrics[metricIndex];
                Assert.Equal(originalMetric.Identifier, appendedMetric.Identifier);
                Assert.Equal(originalMetric.Status, appendedMetric.Status);
                Assert.Equal(originalMetric.Value, appendedMetric.Value);
                Assert.Equal(originalMetric.OriginalCoordinateSupport.ToArray(), appendedMetric.OriginalCoordinateSupport.ToArray());
                Assert.Equal(originalMetric.SeriesResult?.Points.ToArray(), appendedMetric.SeriesResult?.Points.ToArray());
            }
        }
    }

    [Fact]
    public async Task DescriptiveExperimentExecution_ExecutesIndividuallyEligiblePairwiseOriginsOutsideTheCommonCohort()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130);
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(fixture.Sessions[124], fixture.Sessions[129], 1));
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, specification));

        DescriptiveExperimentExecutionResult result = await new DescriptiveExperimentExecutionWorkflow()
            .ExecuteAsync(new(preflight));

        Assert.Equal(ExperimentExecutionLifecycleStatus.Completed, result.Status);
        Assert.Equal(preflight.Cohort!.CandidateCount, result.Candidates.Length);
        foreach (DescriptiveExperimentCandidateExecution candidate in result.Candidates)
        {
            for (int index = 0; index < candidate.Configurations.Length; index++)
            {
                ConfigurationExecutionStatus expected = candidate.Preflight.Configurations[index].EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible
                    ? ConfigurationExecutionStatus.Succeeded
                    : ConfigurationExecutionStatus.NotAttemptedPreflightExcluded;
                Assert.Equal(expected, candidate.Configurations[index].Status);
            }
        }

        Assert.Equal(1, result.Coverage.PrimaryRealizedOriginCount);
        Assert.Contains(result.Comparisons, comparison =>
            comparison.Population == DescriptiveComparisonPopulation.SupplementaryPairwise
            && !result.Candidates.Single(candidate => candidate.Preflight.CandidateOrdinal == comparison.CandidateOrdinal).Preflight.CommonCohortMember);
    }

    [Fact]
    public async Task DescriptiveExperimentExecution_RejectsFabricatedIncompleteScheduleAndResourceOverrunBeforeNumericalWork()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 132);
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(fixture.Sessions[129], fixture.Sessions[131], 1));
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, specification));
        DescriptiveExperimentCohort cohort = preflight.Cohort!;
        DescriptiveExperimentCohort fabricated = DescriptiveExperimentCohort.Create(
            specification,
            cohort.EffectiveResourcePolicy,
            [cohort.CandidateOrigins[0].ScheduledOriginDate],
            [cohort.CandidateOrigins[0]]);
        DescriptiveExperimentPreflightResult fabricatedPreflight = new(
            DescriptiveExperimentPreflightStatus.Completed,
            specification,
            fabricated,
            [],
            preflight.ExecutionContext);
        int numericalOperationCount = 0;
        DescriptiveExperimentExecutionWorkflow workflow = new(
            new TestDependencyEvidenceProvider(),
            operationExecutor: (_, _, _, _, _) =>
            {
                numericalOperationCount = checked(numericalOperationCount + 1);
                throw new InvalidOperationException("Numerical operations must not run after preflight resource rejection.");
            });

        DescriptiveExperimentExecutionResult fabricatedResult = await workflow.ExecuteAsync(new(fabricatedPreflight));
        DescriptiveExperimentExecutionResult boundedResult = await workflow.ExecuteAsync(new(
            preflight,
            new DescriptiveExperimentExecutionResourcePolicy(maximumConfigurationAttempts: 0)));
        DescriptiveExperimentExecutionResult diagnosticBoundedResult = await workflow.ExecuteAsync(new(
            preflight,
            new DescriptiveExperimentExecutionResourcePolicy(maximumRetainedDiagnosticRecords: 0)));

        Assert.Equal(ExperimentExecutionLifecycleStatus.Failed, fabricatedResult.Status);
        Assert.Contains("authoritative_schedule_mismatch", fabricatedResult.FailureCodes);
        Assert.DoesNotContain(fabricatedResult.Candidates.SelectMany(candidate => candidate.Configurations),
            configuration => configuration.Status is ConfigurationExecutionStatus.Succeeded or ConfigurationExecutionStatus.Failed);
        Assert.Equal(ExperimentExecutionLifecycleStatus.Failed, boundedResult.Status);
        Assert.Contains("execution_resource_limit_exceeded", boundedResult.FailureCodes);
        Assert.Equal(0, boundedResult.Coverage.AttemptedConfigurationCount);
        Assert.Equal(ExperimentExecutionLifecycleStatus.Failed, diagnosticBoundedResult.Status);
        Assert.Contains("execution_resource_limit_exceeded", diagnosticBoundedResult.FailureCodes);
        Assert.Equal(0, diagnosticBoundedResult.Coverage.AttemptedConfigurationCount);
        Assert.Equal(0, numericalOperationCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DescriptiveExperimentExecution_FittingOrWarmupSupportMismatchIsFatalBeforeNumericalWork(bool alterFittingSupport)
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130);
        DateOnly origin = fixture.Sessions[^1];
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, specification));
        Assert.True(preflight.Succeeded, string.Join(";", preflight.DiagnosticCodes));

        DescriptiveExperimentPreflightExecutionContext context = preflight.ExecutionContext!;
        DescriptiveExperimentCandidateOrigin candidate = Assert.Single(preflight.Cohort!.CandidateOrigins);
        DescriptiveExperimentFittingSupport fittingSupport = candidate.FittingSupport!;
        if (alterFittingSupport)
        {
            ObservationDomainPreparationRequest admissionRequest = DescriptiveExperimentPreflightWorkflow.CreateAdmissionRequest(
                context.HistoricalDataStoreDirectory,
                specification);
            ObservationDomainPreparationRequest configurationRequest = DescriptiveExperimentPreflightWorkflow.CreateConfigurationRequest(
                context.HistoricalDataStoreDirectory,
                specification,
                admissionRequest,
                origin,
                candidate.InformationCutoffUtc,
                specification.Configurations[0]);
            ObservationDomainSeries originalSeries = new ObservationDomainPreparationWorkflow()
                .PrepareAdmittedDatasetForPreflight(context.Dataset, configurationRequest, CancellationToken.None)
                .Series!;
            decimal[] alteredValues = originalSeries.FittingValues.ToArray();
            alteredValues[0] += 1m;
            ObservationDomainSeries alteredSeries = new(
                alteredValues,
                originalSeries.FittingMappings,
                originalSeries.WarmupValues,
                originalSeries.WarmupMappings,
                originalSeries.ProspectiveTargets,
                originalSeries.MissingExpectedSessions,
                originalSeries.Diagnostics,
                originalSeries.Metadata);
            fittingSupport = new DescriptiveExperimentFittingSupport(alteredSeries);
        }

        const string alteredWarmupIdentity = "aetherion.a2.warmup-support.v1:0000000000000000000000000000000000000000000000000000000000000000";
        ImmutableArray<DescriptiveExperimentConfigurationPreflight> configurations = candidate.Configurations
            .Select(configuration => new DescriptiveExperimentConfigurationPreflight(
                configuration.ExperimentIdentifier,
                configuration.TransformationConfigurationIdentity,
                configuration.RequiredFittingObservationCount,
                configuration.RequiredWarmupObservationCount,
                configuration.EligibilityStatus,
                configuration.ExclusionReasonCode,
                configuration.PreparationStatusCode,
                configuration.DiagnosticCodes,
                alterFittingSupport ? fittingSupport.FittingSupportIdentity : configuration.FittingSupportIdentity,
                alterFittingSupport ? configuration.WarmupSupportIdentity : alteredWarmupIdentity,
                configuration.DiagnosticCodesTruncated))
            .ToImmutableArray();
        DescriptiveExperimentCandidateOrigin alteredCandidate = new(
            candidate.CandidateOrdinal,
            candidate.ScheduledOriginDate,
            candidate.InformationCutoffUtc,
            configurations,
            candidate.CommonCohortMember,
            candidate.ExclusionReasonCodes,
            fittingSupport);
        DescriptiveExperimentCohort alteredCohort = DescriptiveExperimentCohort.Create(
            specification,
            preflight.Cohort.EffectiveResourcePolicy,
            [origin],
            [alteredCandidate]);
        DescriptiveExperimentPreflightResult alteredPreflight = DescriptiveExperimentPreflightResult.Completed(
            specification,
            alteredCohort,
            context);
        DescriptiveExperimentExecutionWorkflow workflow = new(
            new TestDependencyEvidenceProvider(),
            operationExecutor: (_, _, _, _, _) => throw new InvalidOperationException("Numerical operations must not execute after support-integrity failure."));

        DescriptiveExperimentExecutionResult result = await workflow.ExecuteAsync(new(alteredPreflight));

        Assert.Equal(ExperimentExecutionLifecycleStatus.Failed, result.Status);
        Assert.Contains("cohort_support_identity_mismatch", result.FailureCodes);
        Assert.Equal(0, result.Coverage.AttemptedConfigurationCount);
    }

    [Fact]
    public async Task DescriptiveExperimentExecution_RejectsUnsupportedPolicyBeforeDependencyOrNumericalExecution()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130);
        DateOnly origin = fixture.Sessions[^1];
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, specification));
        int numericalOperations = 0;
        DescriptiveExperimentExecutionWorkflow workflow = new(
            new FailingDependencyEvidenceProvider("unexpected_dependency_verification"),
            operationExecutor: (_, _, _, _, _) =>
            {
                numericalOperations++;
                throw new InvalidOperationException("Numerical operations must not execute for an unsupported policy.");
            },
            supportedSpecificationValidator: _ => false);

        DescriptiveExperimentExecutionResult result = await workflow.ExecuteAsync(new(preflight));

        Assert.Equal(ExperimentExecutionLifecycleStatus.Failed, result.Status);
        Assert.Contains("unsupported_experiment_policy", result.FailureCodes);
        Assert.Equal(0, numericalOperations);
    }

    [Fact]
    public async Task DescriptiveExperimentExecution_LoadedAssemblyEvidenceMismatchFailsClosed()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130);
        DateOnly origin = fixture.Sessions[^1];
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, specification));
        DescriptiveExperimentExecutionWorkflow workflow = new(
            new FailingDependencyEvidenceProvider("loaded_assembly_hash_mismatch"),
            operationExecutor: (_, _, _, _, _) => throw new InvalidOperationException("Numerical operations must not execute without verified assemblies."));

        DescriptiveExperimentExecutionResult result = await workflow.ExecuteAsync(new(preflight));

        Assert.Equal(ExperimentExecutionLifecycleStatus.Failed, result.Status);
        Assert.Contains("dependency_verification.loaded_assembly_hash_mismatch", result.FailureCodes);
        Assert.Equal(0, result.Coverage.AttemptedConfigurationCount);
    }

    [Fact]
    public async Task DescriptiveExperimentExecution_FuturePriceMutationChangesImportIdentityButNotMatchedNumerics()
    {
        using Fixture original = await CreateFixtureAsync(sessionCount: 140);
        using Fixture futureChanged = await CreateFixtureAsync(sessionCount: 140, alterPricesFromIndex: 135);
        DateOnly origin = original.Sessions[129];
        DescriptiveExperimentSpecification originalSpecification = await CreateDescriptiveExperimentSpecificationAsync(
            original,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentSpecification changedSpecification = await CreateDescriptiveExperimentSpecificationAsync(
            futureChanged,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentPreflightWorkflow preflightWorkflow = new();
        DescriptiveExperimentPreflightResult originalPreflight = await preflightWorkflow.PrepareAsync(new(original.StorePath, originalSpecification));
        DescriptiveExperimentPreflightResult changedPreflight = await preflightWorkflow.PrepareAsync(new(futureChanged.StorePath, changedSpecification));
        DescriptiveExperimentExecutionWorkflow executionWorkflow = new(new TestDependencyEvidenceProvider());

        DescriptiveExperimentExecutionResult originalResult = await executionWorkflow.ExecuteAsync(new(originalPreflight));
        DescriptiveExperimentExecutionResult changedResult = await executionWorkflow.ExecuteAsync(new(changedPreflight));

        Assert.Equal(ExperimentExecutionLifecycleStatus.Completed, originalResult.Status);
        Assert.Equal(ExperimentExecutionLifecycleStatus.Completed, changedResult.Status);
        Assert.NotEqual(originalSpecification.Source.ContentFingerprint, changedSpecification.Source.ContentFingerprint);
        Assert.NotEqual(originalSpecification.SpecificationIdentity, changedSpecification.SpecificationIdentity);
        Assert.NotEqual(originalResult.Cohort.CohortIdentity, changedResult.Cohort.CohortIdentity);
        for (int configurationIndex = 0; configurationIndex < DescriptiveExperimentResourcePolicy.FixedConfigurationCount; configurationIndex++)
        {
            DescriptiveExperimentConfigurationExecution originalConfiguration = originalResult.Candidates.Single().Configurations[configurationIndex];
            DescriptiveExperimentConfigurationExecution changedConfiguration = changedResult.Candidates.Single().Configurations[configurationIndex];
            Assert.Equal(
                originalConfiguration.Transformation!.TransformedSignal.Values.ToArray(),
                changedConfiguration.Transformation!.TransformedSignal.Values.ToArray());
            Assert.Equal(
                originalConfiguration.Metrics.Select(metric => (
                    metric.Identifier,
                    metric.Status,
                    metric.Value,
                    metric.SampleCount,
                    metric.ExpectedSampleCount,
                    metric.NumericalUnit)).ToArray(),
                changedConfiguration.Metrics.Select(metric => (
                    metric.Identifier,
                    metric.Status,
                    metric.Value,
                    metric.SampleCount,
                    metric.ExpectedSampleCount,
                    metric.NumericalUnit)).ToArray());
        }
    }

    [Fact]
    public async Task DescriptiveExperimentExecutionIdentity_HasFixedEmptyCohortKnownAnswerVectors()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130, importIdOverride: "import-00000000000000000000000000000000");
        DateOnly weekend = new(2023, 1, 7);
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(weekend, weekend, 1));
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, specification));
        Assert.True(preflight.Succeeded, string.Join(";", preflight.DiagnosticCodes));
        Assert.Empty(preflight.Cohort!.CandidateOrigins);

        NumericalDependencyBaseline baseline = NumericalDependencyBaseline.AcceptedTensorSpaceT5;
        NumericalDependencyEvidence evidence = new(
            baseline.SourceCommit,
            NumericalDependencyBaseline.AcceptedBuildTimeSourceEvidenceProvenance,
            NumericalDependencyBaseline.AcceptedBuildTimeSourceWorkingTreeClean,
            baseline.CorePackageIdentity,
            baseline.CorePackageArchiveSha256,
            baseline.CorePackageArchiveSha256,
            baseline.SignalProcessingPackageIdentity,
            baseline.SignalProcessingPackageArchiveSha256,
            baseline.SignalProcessingPackageArchiveSha256,
            new NumericalAssemblyEvidence(
                "TensorSpace.Core, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null",
                "test-core.dll",
                baseline.CoreAssemblySha256),
            new NumericalAssemblyEvidence(
                "TensorSpace.SignalProcessing, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null",
                "test-signal.dll",
                baseline.SignalProcessingAssemblySha256),
            ".NET test runtime",
            "X64",
            "X64");
        DescriptiveExperimentExecutionResourcePolicy limits = DescriptiveExperimentExecutionResourcePolicy.Default;
        ExperimentExecutionPolicyIdentity policy = DescriptiveExperimentExecutionIdentity.CalculateExecutionPolicyIdentity(
            specification,
            preflight.Cohort,
            limits,
            CancellationToken.None);
        NumericalResultIdentity numerical = DescriptiveExperimentExecutionIdentity.CalculateNumericalResultIdentity(
            specification,
            [],
            [],
            evidence,
            CancellationToken.None);
        ExecutionCoverage coverage = new(
            0,
            0,
            0,
            0,
            DescriptiveExperimentConfiguration.FixedMatrix.Select(configuration => new ConfigurationExecutionCoverage(
                configuration.ExperimentIdentifier,
                0,
                0,
                0,
                0,
                0,
                0)),
            0,
            0);
        ResultContentIdentity content = DescriptiveExperimentExecutionIdentity.CalculateResultContentIdentity(
            ExperimentExecutionLifecycleStatus.Completed,
            preflight.Cohort,
            [],
            [],
            [],
            coverage,
            policy,
            numerical,
            [],
            CancellationToken.None);

        Assert.Equal(
            "aetherion.a2.descriptive-experiment-specification.v2:33e64ca4714ec1a877b399a2550f47c77fa54caad885e7cb7589317009b2b20b",
            specification.SpecificationIdentity);
        Assert.Equal(
            "aetherion.a2.descriptive-preflight-cohort.v1:540f68d9a5406abab8871ba55eea4f13cc797caa5b9b55735f1211387cfcc878",
            preflight.Cohort.CohortIdentity);
        Assert.Equal(
            "aetherion.a2.execution-policy.v1:aa35b54253030485127b3affdc9bba2a13a8673c4735f9651741e6d642fa6469",
            policy.Value);
        Assert.Equal(
            "aetherion.a2.numerical-result.v1:9a3a1debc62e2d244aad60c37771ff90f994701bb45e84dd78a547972bce51d4",
            numerical.Value);
        Assert.Equal(
            "aetherion.a2.result-content.v1:f17dbc9882746c642f025b30805fd42a31bdfc16f4ddd8dbae3dcd76ddd5ade0",
            content.Value);

        NumericalDependencyEvidence changedRuntimeEvidence = new(
            evidence.SourceCommit,
            evidence.SourceEvidenceProvenance,
            evidence.BuildTimeSourceWorkingTreeClean,
            evidence.CorePackageIdentity,
            evidence.CorePackageArchiveSha256,
            evidence.CoreResolvedPackageSha256,
            evidence.SignalProcessingPackageIdentity,
            evidence.SignalProcessingPackageArchiveSha256,
            evidence.SignalProcessingResolvedPackageSha256,
            evidence.CoreAssembly,
            evidence.SignalProcessingAssembly,
            ".NET alternate runtime",
            "X64",
            "X64");
        NumericalResultIdentity changedNumerical = DescriptiveExperimentExecutionIdentity.CalculateNumericalResultIdentity(
            specification,
            [],
            [],
            changedRuntimeEvidence,
            CancellationToken.None);
        Assert.NotEqual(numerical.Value, changedNumerical.Value);
        ResultContentIdentity changedLifecycle = DescriptiveExperimentExecutionIdentity.CalculateResultContentIdentity(
            ExperimentExecutionLifecycleStatus.CompletedWithFailures,
            preflight.Cohort,
            [],
            [],
            [],
            coverage,
            policy,
            numerical,
            [],
            CancellationToken.None);
        Assert.NotEqual(content.Value, changedLifecycle.Value);
    }

    [Fact]
    public async Task TensorSpaceDependencyVerificationHelpers_FailClosedOnMissingAndContradictoryEvidence()
    {
        string temporaryRoot = Path.Combine(Path.GetTempPath(), $"aetherion-dependency-evidence-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporaryRoot);
        try
        {
            NumericalDependencyVerificationException missingRestore = Assert.Throws<NumericalDependencyVerificationException>(
                () => TensorSpaceNumericalDependencyEvidenceProvider.FindProjectAssetsFile(temporaryRoot));
            Assert.Equal("project_restore_evidence_unavailable", missingRestore.Code);

            string packagePath = Path.Combine(temporaryRoot, "TensorSpace.Core.1.0.0.nupkg");
            await File.WriteAllBytesAsync(packagePath, [1, 2, 3, 4]);
            NumericalDependencyVerificationException packageHashMismatch = await Assert.ThrowsAsync<NumericalDependencyVerificationException>(
                () => TensorSpaceNumericalDependencyEvidenceProvider.VerifyPackageArchiveHashAsync(
                    packagePath,
                    new string('0', 64),
                    CancellationToken.None));
            Assert.Equal("accepted_package_archive_hash_mismatch", packageHashMismatch.Code);

            System.Reflection.Assembly coreAssembly = typeof(TensorSpace.Core.Execution.NumericContext).Assembly;
            NumericalDependencyVerificationException loadedHashMismatch = await Assert.ThrowsAsync<NumericalDependencyVerificationException>(
                () => TensorSpaceNumericalDependencyEvidenceProvider.VerifyAssemblyAsync(
                    coreAssembly,
                    coreAssembly.FullName!,
                    new string('0', 64),
                    CancellationToken.None));
            Assert.Equal("loaded_assembly_hash_mismatch", loadedHashMismatch.Code);

            System.Reflection.Assembly dynamicAssembly = System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(
                new System.Reflection.AssemblyName("Aetherion.DependencyEvidence.Dynamic"),
                System.Reflection.Emit.AssemblyBuilderAccess.Run);
            NumericalDependencyVerificationException missingLocation = await Assert.ThrowsAsync<NumericalDependencyVerificationException>(
                () => TensorSpaceNumericalDependencyEvidenceProvider.VerifyAssemblyAsync(
                    dynamicAssembly,
                    dynamicAssembly.FullName!,
                    new string('0', 64),
                    CancellationToken.None));
            Assert.Equal("loaded_assembly_identity_or_location_unavailable", missingLocation.Code);

            NumericalDependencyBaseline baseline = NumericalDependencyBaseline.AcceptedTensorSpaceT5;
            NumericalAssemblyEvidence coreEvidence = new("TensorSpace.Core, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null", "test-core.dll", baseline.CoreAssemblySha256);
            NumericalAssemblyEvidence signalEvidence = new("TensorSpace.SignalProcessing, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null", "test-signal.dll", baseline.SignalProcessingAssemblySha256);
            NumericalDependencyEvidence CreateEvidence(string sourceCommit, string provenance, bool clean) => new(
                sourceCommit,
                provenance,
                clean,
                baseline.CorePackageIdentity,
                baseline.CorePackageArchiveSha256,
                baseline.CorePackageArchiveSha256,
                baseline.SignalProcessingPackageIdentity,
                baseline.SignalProcessingPackageArchiveSha256,
                baseline.SignalProcessingPackageArchiveSha256,
                coreEvidence,
                signalEvidence,
                ".NET test runtime",
                "X64",
                "X64");

            Assert.Throws<ArgumentException>(() => CreateEvidence(
                new string('f', 40),
                NumericalDependencyBaseline.AcceptedBuildTimeSourceEvidenceProvenance,
                true));
            Assert.Throws<ArgumentException>(() => CreateEvidence(
                baseline.SourceCommit,
                "contradictory-source-provenance",
                true));
            Assert.Throws<ArgumentException>(() => CreateEvidence(
                baseline.SourceCommit,
                NumericalDependencyBaseline.AcceptedBuildTimeSourceEvidenceProvenance,
                false));
        }
        finally
        {
            Directory.Delete(temporaryRoot, recursive: true);
        }
    }

    [Theory]
    [InlineData("during-cohort-validation")]
    [InlineData("before-transformation")]
    [InlineData("before-comparison")]
    [InlineData("before-aggregate-statistics")]
    [InlineData("after-aggregate-statistics")]
    [InlineData("before-final-publication")]
    public async Task DescriptiveExperimentExecution_CancellationAtDeterministicCheckpointsPropagates(string targetCheckpoint)
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130);
        DateOnly origin = fixture.Sessions[^1];
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new(fixture.StorePath, specification));
        using CancellationTokenSource cancellation = new();
        DescriptiveExperimentExecutionWorkflow workflow = new(
            new TestDependencyEvidenceProvider(),
            (checkpoint, _) =>
            {
                if (checkpoint == targetCheckpoint) cancellation.Cancel();
            });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            workflow.ExecuteAsync(new(preflight), cancellation.Token));
    }

    [Fact]
    public async Task DescriptiveExperimentPreflight_FittingSupportIntegrityRequiresMatchingIdentitiesAndSupport()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 132);
        ObservationDomainSeries first = Assert.IsType<ObservationDomainSeries>(
            (await PrepareAsync(fixture, fixture.Sessions[130])).Series);
        ObservationDomainSeries sameSupport = Assert.IsType<ObservationDomainSeries>(
            (await PrepareAsync(fixture, fixture.Sessions[130])).Series);
        ObservationDomainSeries differentSupport = Assert.IsType<ObservationDomainSeries>(
            (await PrepareAsync(fixture, fixture.Sessions[131])).Series);
        string identity = DescriptiveExperimentSupportFingerprinter.CalculateFittingSupportIdentity(first);

        Assert.True(DescriptiveExperimentPreflightWorkflow.ValidateFittingSupportIntegrity(
            [identity, identity], [first, sameSupport], CancellationToken.None));
        Assert.False(DescriptiveExperimentPreflightWorkflow.ValidateFittingSupportIntegrity(
            [identity, "aetherion.a2.fitting-support.v1:" + new string('0', 64)], [first, sameSupport], CancellationToken.None));
        Assert.False(DescriptiveExperimentPreflightWorkflow.ValidateFittingSupportIntegrity(
            [identity, identity], [first, differentSupport], CancellationToken.None));
    }

    [Fact]
    public async Task DescriptiveExperimentPreflight_FittingSupportIntegrityFailurePublishesNoPartialCohort()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130);
        DateOnly origin = fixture.Sessions[129];
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentPreflightWorkflow workflow = new((_, _, _) => false);

        DescriptiveExperimentPreflightResult result = await workflow.PrepareAsync(
            new DescriptiveExperimentPreflightRequest(fixture.StorePath, specification));

        Assert.Equal(DescriptiveExperimentPreflightStatus.FittingSupportIntegrityFailure, result.Status);
        Assert.Null(result.Cohort);
        Assert.Equal(["aetherion.a2.preflight.fitting_support_mismatch"], result.DiagnosticCodes.ToArray());
    }

    [Fact]
    public async Task DescriptiveExperimentPreflight_DiagnosticSummariesAreBoundedAndReportOmissions()
    {
        (ImmutableArray<string> CompleteCodes, bool CompleteTruncated) =
            DescriptiveExperimentPreflightWorkflow.SummarizeDiagnosticCodes(Enumerable.Repeat("aetherion.test.repeated", 64));
        (ImmutableArray<string> OmittedCodes, bool OmittedTruncated) =
            DescriptiveExperimentPreflightWorkflow.SummarizeDiagnosticCodes(Enumerable.Repeat("aetherion.test.repeated", 65));
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130);
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(fixture.Sessions[129], fixture.Sessions[129], 1));

        Assert.False(CompleteTruncated);
        Assert.Equal(["aetherion.test.repeated"], CompleteCodes.ToArray());
        Assert.True(OmittedTruncated);
        Assert.Equal(["aetherion.test.repeated"], OmittedCodes.ToArray());
        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentPreflightResult(
            DescriptiveExperimentPreflightStatus.InvalidRequest,
            specification,
            null,
            Enumerable.Repeat("aetherion.a2.preflight.repeated", 65)));
    }

    [Fact]
    public async Task DescriptiveExperimentCohort_RejectsInconsistentSpecificationScheduleAndResources()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130);
        DateOnly origin = fixture.Sessions[129];
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentPreflightResult prepared = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(fixture.StorePath, specification));
        DescriptiveExperimentCandidateOrigin candidate = Assert.Single(prepared.Cohort!.CandidateOrigins);

        Assert.Throws<ArgumentException>(() => DescriptiveExperimentCohort.Create(
            specification,
            DescriptiveExperimentResourcePolicy.Default,
            [origin.AddDays(1)],
            [candidate]));
        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentCandidateOrigin(
            candidate.CandidateOrdinal,
            origin.AddDays(1),
            candidate.InformationCutoffUtc,
            candidate.Configurations,
            candidate.CommonCohortMember,
            candidate.ExclusionReasonCodes,
            candidate.FittingSupport));
        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentCandidateOrigin(
            candidate.CandidateOrdinal,
            candidate.ScheduledOriginDate,
            DateTimeOffset.UnixEpoch,
            candidate.Configurations,
            candidate.CommonCohortMember,
            candidate.ExclusionReasonCodes,
            candidate.FittingSupport));

        DescriptiveExperimentSpecification wrongSource = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1),
            sourceChecksumOverride: new string('c', 64));
        Assert.Throws<ArgumentException>(() => DescriptiveExperimentCohort.Create(
            wrongSource,
            DescriptiveExperimentResourcePolicy.Default,
            [origin],
            [candidate]));

        DescriptiveExperimentResourcePolicy lowerPolicy = new(1, 4, 0, 1, 1, 1);
        DescriptiveExperimentSpecification boundedSpecification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1),
            resourcePolicy: lowerPolicy);
        Assert.Throws<ArgumentException>(() => DescriptiveExperimentCohort.Create(
            boundedSpecification,
            DescriptiveExperimentResourcePolicy.Default,
            [origin],
            [candidate]));
    }

    [Fact]
    public async Task DescriptiveExperimentExecution_CompressesMissingSessionsAndKeepsMissingOriginCandidate()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 140, omittedSessionIndices: [131]);
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(fixture.Sessions[129], fixture.Sessions[133], 2));

        DescriptiveExperimentPreflightResult result = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(fixture.StorePath, specification));

        Assert.Equal(DescriptiveExperimentPreflightStatus.Completed, result.Status);
        Assert.True(result.Succeeded, string.Join(";", result.DiagnosticCodes));
        DescriptiveExperimentCohort cohort = result.Cohort!;
        Assert.Equal([fixture.Sessions[129], fixture.Sessions[131], fixture.Sessions[133]], cohort.CandidateOrigins.Select(candidate => candidate.ScheduledOriginDate));
        DescriptiveExperimentCandidateOrigin missingOrigin = cohort.CandidateOrigins[1];
        Assert.False(missingOrigin.CommonCohortMember);
        Assert.Equal("aetherion.a2.preflight.origin_observation_missing", Assert.Single(missingOrigin.ExclusionReasonCodes));
        Assert.All(missingOrigin.Configurations, configuration => Assert.Equal(DescriptiveExperimentEligibilityStatus.Excluded, configuration.EligibilityStatus));
        Assert.Contains(
            "aetherion.a2.observation_domain.missing_expected_session_compressed",
            cohort.CandidateOrigins[2].Configurations[3].DiagnosticCodes);

        DescriptiveExperimentExecutionResult execution = await new DescriptiveExperimentExecutionWorkflow(new TestDependencyEvidenceProvider())
            .ExecuteAsync(new(result));

        Assert.Equal(ExperimentExecutionLifecycleStatus.Completed, execution.Status);
        Assert.Equal(ConfigurationExecutionStatus.NotAttemptedPreflightExcluded,
            execution.Candidates[1].Configurations[0].Status);
        Assert.All(execution.Candidates[0].Configurations.Concat(execution.Candidates[2].Configurations),
            configuration => Assert.Equal(ConfigurationExecutionStatus.Succeeded, configuration.Status));
        Assert.DoesNotContain(fixture.Sessions[131], execution.Candidates[2].Configurations[0]
            .Transformation!.TransformedSignal.SourceMappings.Select(mapping => mapping.OriginalSessionDate));
    }

    [Fact]
    public async Task DescriptiveExperimentPreflight_LongWarmupGapDoesNotInvalidateShorterConfigurations()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 131, omittedSessionIndices: [1]);
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(fixture.Sessions[130], fixture.Sessions[130], 1),
            gapPolicy: ObservationGapPolicy.Reject);

        DescriptiveExperimentPreflightResult result = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(fixture.StorePath, specification));

        Assert.Equal(DescriptiveExperimentPreflightStatus.Completed, result.Status);
        Assert.True(result.Succeeded, string.Join(";", result.DiagnosticCodes));
        DescriptiveExperimentCandidateOrigin candidate = Assert.Single(result.Cohort!.CandidateOrigins);
        Assert.False(candidate.CommonCohortMember);
        Assert.Equal(
            [DescriptiveExperimentEligibilityStatus.Eligible, DescriptiveExperimentEligibilityStatus.Eligible,
                DescriptiveExperimentEligibilityStatus.Eligible, DescriptiveExperimentEligibilityStatus.Excluded],
            candidate.Configurations.Select(configuration => configuration.EligibilityStatus));
        Assert.Equal("aetherion.a2.preflight.missing_sessions_rejected", candidate.Configurations[3].ExclusionReasonCode);
        Assert.Equal(candidate.Configurations[0].FittingSupportIdentity, candidate.Configurations[3].FittingSupportIdentity);
        Assert.Equal(126, candidate.FittingSupport!.OriginalAdjustedCloseValues.Length);
    }

    [Fact]
    public async Task DescriptiveExperimentPreflight_StrictModeUsesExactOriginCutoffAndExcludesDelayedFittingData()
    {
        using Fixture fixture = await CreateFixtureAsync(
            sessionCount: 132,
            includeAvailability: true,
            availabilityOverrideIndex: 5,
            availabilityOverride: AvailabilityAt(SessionDateAtIndex(131)).AddHours(1));
        DateOnly origin = fixture.Sessions[131];
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1),
            admissionMode: DescriptiveExperimentAdmissionMode.StrictPointInTime);

        DescriptiveExperimentPreflightResult result = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(fixture.StorePath, specification));

        Assert.True(result.Succeeded, string.Join(";", result.DiagnosticCodes));
        DescriptiveExperimentCandidateOrigin candidate = Assert.Single(result.Cohort!.EligibleOrigins);
        DateTimeOffset cutoff = AvailabilityAt(origin);
        Assert.Equal(cutoff, candidate.InformationCutoffUtc);
        Assert.All(candidate.FittingSupport!.OriginalCoordinateMappings, mapping => Assert.True(mapping.DataAvailableAtUtc <= cutoff));
        Assert.DoesNotContain(fixture.Sessions[5], candidate.FittingSupport.OriginalCoordinateMappings.Select(mapping => mapping.OriginalSessionDate));

        DescriptiveExperimentExecutionResult execution = await new DescriptiveExperimentExecutionWorkflow(new TestDependencyEvidenceProvider())
            .ExecuteAsync(new(result));

        Assert.Equal(ExperimentExecutionLifecycleStatus.Completed, execution.Status);
        Assert.All(execution.Candidates.Single().Configurations, configuration =>
        {
            Assert.Equal(ConfigurationExecutionStatus.Succeeded, configuration.Status);
            Assert.DoesNotContain(fixture.Sessions[5], configuration.Transformation!.TransformedSignal.SourceMappings
                .Select(mapping => mapping.OriginalSessionDate));
        });
    }

    [Fact]
    public async Task DescriptiveExperimentPreflight_StrictModeRetainsDelayedWarmupExclusionEvidence()
    {
        using Fixture fixture = await CreateFixtureAsync(
            sessionCount: 133,
            includeAvailability: true,
            availabilityOverrideIndex: 5,
            availabilityOverride: AvailabilityAt(SessionDateAtIndex(132)).AddHours(1));
        DateOnly origin = fixture.Sessions[132];
        HistoricalDatasetStoredImport delayedWarmupImport = await new HistoricalDatasetArtifactStore(fixture.StorePath).GetAsync(fixture.ImportId, CancellationToken.None);
        Assert.Equal(fixture.Sessions[5], delayedWarmupImport.Result.Observations[5].SessionDate);
        Assert.Equal(23, delayedWarmupImport.Result.Observations[5].DataAvailableAtUtc!.Value.Hour);
        ObservationDomainPreparationResult directPreparation = await PrepareAsync(
            fixture,
            origin,
            HistoricalResearchMode.StrictPointInTime,
            AvailabilityAt(origin),
            ObservationWindowPolicy.RollingObservationCount,
            126,
            4);
        Assert.True(directPreparation.Succeeded);
        Assert.Contains(
            "aetherion.a2.observation_domain.observation_unavailable_at_cutoff",
            directPreparation.Series!.Diagnostics.Select(diagnostic => diagnostic.Code));
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1),
            admissionMode: DescriptiveExperimentAdmissionMode.StrictPointInTime);

        DescriptiveExperimentPreflightResult result = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(fixture.StorePath, specification));

        Assert.True(result.Succeeded, string.Join(";", result.DiagnosticCodes));
        DescriptiveExperimentCandidateOrigin candidate = Assert.Single(result.Cohort!.EligibleOrigins);
        Assert.Contains(
            "aetherion.a2.observation_domain.observation_unavailable_at_cutoff",
            candidate.Configurations[3].DiagnosticCodes);
        Assert.Equal(126, candidate.Configurations[3].RequiredFittingObservationCount);
        Assert.Equal(4, candidate.Configurations[3].RequiredWarmupObservationCount);
    }

    [Fact]
    public async Task DescriptiveExperimentPreflight_ExceptionalClosureIsNotEnumeratedAsCandidate()
    {
        DateOnly closure = new(2023, 1, 10);
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 10, exceptionalClosures: [closure]);
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(new DateOnly(2023, 1, 9), new DateOnly(2023, 1, 11), 1));

        DescriptiveExperimentPreflightResult result = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(fixture.StorePath, specification));

        Assert.True(result.Succeeded, string.Join(";", result.DiagnosticCodes));
        Assert.Equal([new DateOnly(2023, 1, 9), new DateOnly(2023, 1, 11)], result.Cohort!.CandidateOrigins.Select(candidate => candidate.ScheduledOriginDate));
        Assert.DoesNotContain(closure, result.Cohort.CandidateOrigins.Select(candidate => candidate.ScheduledOriginDate));
    }

    [Fact]
    public async Task DescriptiveExperimentPreflight_RejectsUnadmittedQualityWarningsAtSourceBoundary()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 140, omittedSessionIndices: [131]);
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(fixture.Sessions[132], fixture.Sessions[132], 1),
            acceptQualityWarnings: false);

        DescriptiveExperimentPreflightResult result = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(fixture.StorePath, specification));

        Assert.Equal(DescriptiveExperimentPreflightStatus.SourceRejected, result.Status);
        Assert.Null(result.Cohort);
        Assert.Contains("aetherion.a2.preflight.source_admission_rejected", result.DiagnosticCodes);
    }

    [Fact]
    public async Task DescriptiveExperimentPreflight_RejectsSourceChecksumMismatchBeforeCandidateEnumeration()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130);
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(fixture.Sessions[124], fixture.Sessions[129], 1),
            sourceChecksumOverride: new string('c', 64));

        DescriptiveExperimentPreflightResult result = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(fixture.StorePath, specification));

        Assert.Equal(DescriptiveExperimentPreflightStatus.SourceIdentityMismatch, result.Status);
        Assert.Null(result.Cohort);
        Assert.Contains("aetherion.a2.preflight.source_checksum_mismatch", result.DiagnosticCodes);
    }

    [Fact]
    public async Task DescriptiveExperimentPreflight_EmptyScheduleIsCompletedAndResourceLimitsRejectWithoutTruncation()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130);
        DescriptiveExperimentSpecification emptySpecification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(new DateOnly(2024, 1, 6), new DateOnly(2024, 1, 7), 1));
        DescriptiveExperimentPreflightResult empty = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(fixture.StorePath, emptySpecification));

        Assert.True(empty.Succeeded, string.Join(";", empty.DiagnosticCodes));
        Assert.Empty(empty.Cohort!.CandidateOrigins);
        Assert.Equal(0, empty.Cohort.CommonCohortEligibleCount);

        DescriptiveExperimentSpecification boundedSpecification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(fixture.Sessions[124], fixture.Sessions[129], 1));
        DescriptiveExperimentResourcePolicy lowerPolicy = new(2_000, 8_000, 1_024, 25_000, 5, 100_000);
        DescriptiveExperimentPreflightResult resourceRejected = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(fixture.StorePath, boundedSpecification, lowerPolicy));
        Assert.Equal(DescriptiveExperimentPreflightStatus.ResourceLimit, resourceRejected.Status);
        Assert.Null(resourceRejected.Cohort);
        Assert.Contains("aetherion.a2.preflight.calendar_date_traversal_limit", resourceRejected.DiagnosticCodes);

        DescriptiveExperimentResourcePolicy candidateLimit = new(2, 8, 1_024, 25_000, 36_600, 100_000);
        DescriptiveExperimentPreflightResult candidateLimitRejected = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(fixture.StorePath, boundedSpecification, candidateLimit));
        Assert.Equal(DescriptiveExperimentPreflightStatus.ResourceLimit, candidateLimitRejected.Status);
        Assert.Null(candidateLimitRejected.Cohort);
        Assert.Contains("aetherion.a2.preflight.candidate_origin_limit", candidateLimitRejected.DiagnosticCodes);

        DescriptiveExperimentResourcePolicy sessionLimit = new(2_000, 8_000, 1_024, 5, 36_600, 100_000);
        DescriptiveExperimentPreflightResult sessionLimitRejected = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(fixture.StorePath, boundedSpecification, sessionLimit));
        Assert.Equal(DescriptiveExperimentPreflightStatus.ResourceLimit, sessionLimitRejected.Status);
        Assert.Null(sessionLimitRejected.Cohort);
        Assert.Contains("aetherion.a2.preflight.scheduled_session_limit", sessionLimitRejected.DiagnosticCodes);
    }

    [Fact]
    public async Task DescriptiveExperimentPreflight_PropagatesCancellationWithoutPublishingACohort()
    {
        using Fixture fixture = await CreateFixtureAsync(sessionCount: 130);
        DescriptiveExperimentSpecification specification = await CreateDescriptiveExperimentSpecificationAsync(
            fixture,
            new DescriptiveExperimentOriginSchedule(fixture.Sessions[124], fixture.Sessions[129], 1));
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(fixture.StorePath, specification), cancellation.Token));
    }

    [Fact]
    public async Task DescriptiveExperimentPreflight_FuturePriceMutationPreservesInputSupportButChangesSourceIdentity()
    {
        using Fixture original = await CreateFixtureAsync(sessionCount: 140);
        using Fixture futureChanged = await CreateFixtureAsync(sessionCount: 140, alterPricesFromIndex: 131);
        DateOnly origin = original.Sessions[129];
        DescriptiveExperimentSpecification originalSpecification = await CreateDescriptiveExperimentSpecificationAsync(
            original,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentSpecification changedSpecification = await CreateDescriptiveExperimentSpecificationAsync(
            futureChanged,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));

        DescriptiveExperimentPreflightWorkflow workflow = new();
        DescriptiveExperimentPreflightResult originalResult = await workflow.PrepareAsync(new(original.StorePath, originalSpecification));
        DescriptiveExperimentPreflightResult changedResult = await workflow.PrepareAsync(new(futureChanged.StorePath, changedSpecification));

        Assert.True(originalResult.Succeeded, string.Join(";", originalResult.DiagnosticCodes));
        Assert.True(changedResult.Succeeded, string.Join(";", changedResult.DiagnosticCodes));
        DescriptiveExperimentCandidateOrigin originalCandidate = Assert.Single(originalResult.Cohort!.EligibleOrigins);
        DescriptiveExperimentCandidateOrigin changedCandidate = Assert.Single(changedResult.Cohort!.EligibleOrigins);
        Assert.Equal(originalCandidate.FittingSupport!.OriginalAdjustedCloseValues.ToArray(), changedCandidate.FittingSupport!.OriginalAdjustedCloseValues.ToArray());
        Assert.Equal(originalCandidate.FittingSupport.OriginalCoordinateMappings.ToArray(), changedCandidate.FittingSupport.OriginalCoordinateMappings.ToArray());
        Assert.Equal(originalCandidate.CommonCohortMember, changedCandidate.CommonCohortMember);
        Assert.NotEqual(originalSpecification.SpecificationIdentity, changedSpecification.SpecificationIdentity);
        Assert.NotEqual(originalCandidate.FittingSupportIdentity, changedCandidate.FittingSupportIdentity);
        Assert.NotEqual(originalResult.Cohort.CohortIdentity, changedResult.Cohort!.CohortIdentity);
    }

    [Fact]
    public async Task DescriptiveExperimentPreflight_FutureAvailabilityMutationPreservesInputSupportButChangesSourceIdentity()
    {
        using Fixture original = await CreateFixtureAsync(sessionCount: 140, includeAvailability: true);
        DateOnly changedAvailabilityDate = new(2023, 1, 3);
        UsEquityTradingCalendar calendar = new("NYSE");
        for (int index = 0; index < 135; index++)
        {
            changedAvailabilityDate = calendar.NextTradingSession(changedAvailabilityDate);
        }

        using Fixture changed = await CreateFixtureAsync(
            sessionCount: 140,
            includeAvailability: true,
            availabilityOverrideIndex: 135,
            availabilityOverride: AvailabilityAt(changedAvailabilityDate).AddHours(1));
        DateOnly origin = original.Sessions[129];
        DescriptiveExperimentSpecification originalSpecification = await CreateDescriptiveExperimentSpecificationAsync(
            original,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));
        DescriptiveExperimentSpecification changedSpecification = await CreateDescriptiveExperimentSpecificationAsync(
            changed,
            new DescriptiveExperimentOriginSchedule(origin, origin, 1));

        DescriptiveExperimentPreflightWorkflow workflow = new();
        DescriptiveExperimentPreflightResult originalResult = await workflow.PrepareAsync(new(original.StorePath, originalSpecification));
        DescriptiveExperimentPreflightResult changedResult = await workflow.PrepareAsync(new(changed.StorePath, changedSpecification));

        Assert.True(originalResult.Succeeded, string.Join(";", originalResult.DiagnosticCodes));
        Assert.True(changedResult.Succeeded, string.Join(";", changedResult.DiagnosticCodes));
        DescriptiveExperimentCandidateOrigin originalCandidate = Assert.Single(originalResult.Cohort!.EligibleOrigins);
        DescriptiveExperimentCandidateOrigin changedCandidate = Assert.Single(changedResult.Cohort!.EligibleOrigins);
        Assert.Equal(originalCandidate.FittingSupport!.OriginalAdjustedCloseValues.ToArray(), changedCandidate.FittingSupport!.OriginalAdjustedCloseValues.ToArray());
        Assert.Equal(originalCandidate.FittingSupport.OriginalCoordinateMappings.ToArray(), changedCandidate.FittingSupport.OriginalCoordinateMappings.ToArray());
        Assert.NotEqual(originalSpecification.SpecificationIdentity, changedSpecification.SpecificationIdentity);
        Assert.NotEqual(originalCandidate.FittingSupportIdentity, changedCandidate.FittingSupportIdentity);
    }

    private static async Task<DescriptiveExperimentSpecification> CreateDescriptiveExperimentSpecificationAsync(
        Fixture fixture,
        DescriptiveExperimentOriginSchedule schedule,
        DescriptiveExperimentAdmissionMode admissionMode = DescriptiveExperimentAdmissionMode.Retrospective,
        ObservationGapPolicy gapPolicy = ObservationGapPolicy.CompressEligibleObservations,
        bool acceptQualityWarnings = true,
        string? sourceChecksumOverride = null,
        DescriptiveExperimentResourcePolicy? resourcePolicy = null)
    {
        HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(fixture.StorePath)
            .GetAsync(fixture.ImportId, CancellationToken.None);
        HistoricalDatasetImportSpecification source = imported.Result.Specification;
        return new DescriptiveExperimentSpecification(
            new DescriptiveExperimentSourceReference(
                imported.ImportId,
                imported.Result.ResearchFingerprint.Value,
                sourceChecksumOverride ?? imported.Result.SourceSha256,
                source.Instrument,
                source.SourceIdentifier!,
                source.DatasetIdentifier,
                ObservationDomainSeriesMetadata.PriceBasisIdentifier,
                source.PriceAdjustmentPolicy,
                source.ProviderAdjustmentMethodology,
                source.AvailabilityPolicy.ToString(),
                imported.Result.ReadinessAssessment.HistoricalEvidenceIndependentlyVerified,
                source.ProviderRevisionIdentifier,
                source.SourceRetrievedAtUtc),
            admissionMode,
            admissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime
                ? DescriptiveExperimentSpecification.StrictOriginCutoffPolicyIdentifier
                : DescriptiveExperimentSpecification.RetrospectiveNullCutoffPolicyIdentifier,
            source.CalendarIdentifier,
            source.CalendarVersion,
            source.ExceptionalCalendarClosures,
            gapPolicy,
            acceptQualityWarnings,
            schedule,
            resourcePolicy ?? DescriptiveExperimentResourcePolicy.Default,
            new DescriptiveExperimentNumericSettings(
                17,
                1e-10,
                1e-8,
                DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
                DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier,
                10_000_000,
                100_000_000,
                30_000));
    }

    private static async Task<WindowSensitivitySpecificationRequest> CreateWindowSensitivitySpecificationRequestAsync(
        Fixture fixture,
        WindowSensitivityOriginScheduleRequest schedule,
        WindowSensitivityResourcePolicy? resourcePolicy = null,
        DescriptiveExperimentAdmissionMode admissionMode = DescriptiveExperimentAdmissionMode.Retrospective,
        ObservationGapPolicy gapPolicy = ObservationGapPolicy.CompressEligibleObservations,
        DescriptiveExperimentNumericSettings? numericSettings = null)
    {
        HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(fixture.StorePath)
            .GetAsync(fixture.ImportId, CancellationToken.None);
        HistoricalDatasetImportSpecification source = imported.Result.Specification;
        return new WindowSensitivitySpecificationRequest(
            new DescriptiveExperimentSourceReference(
                imported.ImportId,
                imported.Result.ResearchFingerprint.Value,
                imported.Result.SourceSha256,
                source.Instrument,
                source.SourceIdentifier!,
                source.DatasetIdentifier,
                ObservationDomainSeriesMetadata.PriceBasisIdentifier,
                source.PriceAdjustmentPolicy,
                source.ProviderAdjustmentMethodology,
                source.AvailabilityPolicy.ToString(),
                imported.Result.ReadinessAssessment.HistoricalEvidenceIndependentlyVerified,
                source.ProviderRevisionIdentifier,
                source.SourceRetrievedAtUtc),
            admissionMode,
            admissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime
                ? DescriptiveExperimentSpecification.StrictOriginCutoffPolicyIdentifier
                : DescriptiveExperimentSpecification.RetrospectiveNullCutoffPolicyIdentifier,
            source.CalendarIdentifier,
            source.CalendarVersion,
            source.ExceptionalCalendarClosures,
            gapPolicy,
            true,
            schedule,
            resourcePolicy ?? new WindowSensitivityResourcePolicy(maximumCandidateOrigins: 1, maximumConfigurationRecords: 16),
            numericSettings ?? new DescriptiveExperimentNumericSettings(
                17,
                1e-10,
                1e-8,
                DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
                DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier,
                10_000_000,
                100_000_000,
                30_000));
    }

    private static async Task<ObservationDomainPreparationResult> PrepareAsync(
        Fixture fixture,
        DateOnly origin,
        HistoricalResearchMode mode = HistoricalResearchMode.Retrospective,
        DateTimeOffset? cutoff = null,
        ObservationWindowPolicy windowPolicy = ObservationWindowPolicy.ExpandingHistory,
        int? rollingCount = null,
        int warmupCount = 0,
        ObservationGapPolicy gapPolicy = ObservationGapPolicy.CompressEligibleObservations) =>
        await new ObservationDomainPreparationWorkflow().PrepareAsync(
            CreateRequest(fixture, origin, mode, cutoff, windowPolicy, rollingCount, warmupCount, gapPolicy));

    private static ObservationDomainPreparationRequest CreateRequest(
        Fixture fixture,
        DateOnly origin,
        HistoricalResearchMode mode = HistoricalResearchMode.Retrospective,
        DateTimeOffset? cutoff = null,
        ObservationWindowPolicy windowPolicy = ObservationWindowPolicy.ExpandingHistory,
        int? rollingCount = null,
        int warmupCount = 0,
        ObservationGapPolicy gapPolicy = ObservationGapPolicy.CompressEligibleObservations) =>
        new(
            fixture.StorePath,
            fixture.ImportId,
            "US:NYSE:DEMO",
            HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
            HistoricalImportCalendarResolver.UsEquityCalendarVersion,
            mode,
            origin,
            cutoff,
            windowPolicy,
            rollingCount,
            warmupCount,
            gapPolicy,
            AcceptQualityWarnings: true);

    private static async Task<Fixture> CreateFixtureAsync(
        int sessionCount,
        bool includeAvailability = false,
        IEnumerable<int>? omittedSessionIndices = null,
        IEnumerable<DateOnly>? exceptionalClosures = null,
        int? alterPricesFromIndex = null,
        int? availabilityOverrideIndex = null,
        DateTimeOffset? availabilityOverride = null,
        int? providerRevisionOverrideIndex = null,
        string? providerRevisionOverride = null,
        bool swapFirstTwoSourceRows = false,
        string? importIdOverride = null,
        IReadOnlyList<decimal>? adjustedCloseValues = null,
        DateOnly? startingSession = null)
    {
        string root = Path.Combine(Path.GetTempPath(), $"aetherion-observation-domain-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        string storePath = Path.Combine(root, "historical-store");
        DateOnly[] closures = (exceptionalClosures ?? []).ToArray();
        UsEquityTradingCalendar calendar = new("NYSE", closures);
        List<DateOnly> sessions = [startingSession ?? new DateOnly(2023, 1, 3)];
        for (int index = 1; index < sessionCount; index++)
        {
            sessions.Add(calendar.NextTradingSession(sessions[^1]));
        }

        if (adjustedCloseValues is not null
            && (adjustedCloseValues.Count != sessionCount || adjustedCloseValues.Any(value => value <= 0m)))
        {
            throw new ArgumentException("Synthetic adjusted-close values must be positive and cover every scheduled session.", nameof(adjustedCloseValues));
        }

        HashSet<int> omitted = (omittedSessionIndices ?? []).ToHashSet();
        StringBuilder csv = new();
        csv.Append(includeAvailability
            ? "Date,Open,High,Low,Close,AdjustedClose,Volume,DataAvailableAtUtc,ProviderRevisionId\n"
            : "Date,Open,High,Low,Close,AdjustedClose,Volume\n");
        for (int index = 0; index < sessions.Count; index++)
        {
            if (omitted.Contains(index))
            {
                continue;
            }

            decimal price = adjustedCloseValues?[index]
                ?? 100.125m + index + (alterPricesFromIndex.HasValue && index >= alterPricesFromIndex.Value ? 500m : 0m);
            string value = price.ToString(CultureInfo.InvariantCulture);
            csv.Append(sessions[index].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                .Append(',').Append(value)
                .Append(',').Append(price + 1m)
                .Append(',').Append(price - 1m)
                .Append(',').Append(value)
                .Append(',').Append(value)
                .Append(",1000");
            if (includeAvailability)
            {
                DateTimeOffset availability = index == availabilityOverrideIndex && availabilityOverride.HasValue
                    ? availabilityOverride.Value
                    : AvailabilityAt(sessions[index]);
                csv.Append(',').Append(availability.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture))
                    .Append(',');
                string revision = index == providerRevisionOverrideIndex && providerRevisionOverride is not null
                    ? providerRevisionOverride
                    : "revision-" + index.ToString(CultureInfo.InvariantCulture);
                csv.Append('"').Append(revision.Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"');
            }

            csv.Append('\n');
        }

        HistoricalAvailabilityPolicy availabilityPolicy = includeAvailability
            ? HistoricalAvailabilityPolicy.ExplicitPerObservation
            : HistoricalAvailabilityPolicy.UnknownHistoricalAvailability;
        HistoricalDatasetImportSpecification specification = new(
            "synthetic-observation-domain-fixture",
            new Instrument("US:NYSE:DEMO", "DEMO", "NYSE", "USD", AssetType.Equity),
            "synthetic-observation-domain-fixture",
            "csv",
            "1",
            "synthetic-observation-domain.csv",
            "NYSE",
            "America/New_York",
            PriceAdjustmentPolicy.SplitAdjusted,
            HistoricalVolumeAdjustmentPolicy.Raw,
            providerRevisionIdentifier: null,
            providerAdjustmentMethodology: null,
            providerVolumeAdjustmentMethodology: null,
            sourceRetrievedAtUtc: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            availabilityPolicy,
            HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
            HistoricalImportCalendarResolver.UsEquityCalendarVersion,
            omitted.Count == 0 ? HistoricalMissingSessionPolicy.RejectImport : HistoricalMissingSessionPolicy.Warn,
            HistoricalDuplicateSessionPolicy.RejectImport,
            HistoricalInvalidRowPolicy.RejectImport,
            importAdjustedCloseColumn: true,
            importAvailabilityColumn: includeAvailability,
            importProviderRevisionColumn: includeAvailability,
            closeEqualsAdjustedCloseDeclared: false,
            exceptionalCalendarClosures: closures);
        string[] sourceLines = csv.ToString().Split('\n');
        if (swapFirstTwoSourceRows)
        {
            (sourceLines[1], sourceLines[2]) = (sourceLines[2], sourceLines[1]);
        }

        byte[] source = Encoding.UTF8.GetBytes(string.Join('\n', sourceLines));
        HistoricalDatasetImportResult imported = new CsvHistoricalMarketDataImporter().Import(specification, calendar, source);
        if (!imported.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", imported.QualityReport.Diagnostics.Select(item => item.Message)));
        }

        string importId = importIdOverride ?? HistoricalDatasetArtifactStore.CreateImportId();
        await new HistoricalDatasetArtifactStore(storePath).SaveAsync(
            importId,
            new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero),
            source,
            imported,
            CancellationToken.None);
        return new Fixture(root, storePath, importId, sessions.ToImmutableArray(), calendar);
    }

    private static DateTimeOffset AvailabilityAt(DateOnly session) =>
        new(session.ToDateTime(new TimeOnly(22, 0), DateTimeKind.Utc));

    private sealed class TestDependencyEvidenceProvider : INumericalDependencyEvidenceProvider
    {
        public Task<NumericalDependencyEvidence> VerifyAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            NumericalDependencyBaseline baseline = NumericalDependencyBaseline.AcceptedTensorSpaceT5;
            NumericalDependencyEvidence evidence = new(
                baseline.SourceCommit,
                NumericalDependencyBaseline.AcceptedBuildTimeSourceEvidenceProvenance,
                NumericalDependencyBaseline.AcceptedBuildTimeSourceWorkingTreeClean,
                baseline.CorePackageIdentity,
                baseline.CorePackageArchiveSha256,
                baseline.CorePackageArchiveSha256,
                baseline.SignalProcessingPackageIdentity,
                baseline.SignalProcessingPackageArchiveSha256,
                baseline.SignalProcessingPackageArchiveSha256,
                new NumericalAssemblyEvidence("TensorSpace.Core, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null", "test-core.dll", baseline.CoreAssemblySha256),
                new NumericalAssemblyEvidence("TensorSpace.SignalProcessing, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null", "test-signal.dll", baseline.SignalProcessingAssemblySha256),
                ".NET test runtime",
                "X64",
                "X64");
            return Task.FromResult(evidence);
        }
    }

    private sealed class FailingDependencyEvidenceProvider(string code) : INumericalDependencyEvidenceProvider
    {
        public Task<NumericalDependencyEvidence> VerifyAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromException<NumericalDependencyEvidence>(new NumericalDependencyVerificationException(code));
        }
    }

    private sealed class FailingDescriptiveStatisticsAdapter(WindowSensitivityNumericalOperationKind failedOperation)
        : IWindowSensitivityExecutionNumericalAdapter
    {
        private readonly TensorSpaceWindowSensitivityExecutionNumericalAdapter inner = new();

        public SignalTransformationAdapterResult Transform(
            ObservationDomainSeries series,
            SignalTransformationConfiguration configuration,
            NumericContext numericContext,
            CancellationToken cancellationToken) => inner.Transform(series, configuration, numericContext, cancellationToken);

        public DescriptiveMetricOperationResult AnalyzeSignal(
            SignalTransformationResult transformation,
            NumericContext numericContext,
            CancellationToken cancellationToken) => inner.AnalyzeSignal(transformation, numericContext, cancellationToken);

        public DescriptiveMetricOperationResult AnalyzeResiduals(
            SignalTransformationResult transformation,
            NumericContext numericContext,
            CancellationToken cancellationToken) => inner.AnalyzeResiduals(transformation, numericContext, cancellationToken);

        public DescriptiveMetricOperationResult AnalyzeFirstDifferences(
            SignalTransformationResult transformation,
            NumericContext numericContext,
            CancellationToken cancellationToken) => inner.AnalyzeFirstDifferences(transformation, numericContext, cancellationToken);

        public DescriptiveMetricOperationResult AnalyzeSecondDifferences(
            SignalTransformationResult transformation,
            NumericContext numericContext,
            CancellationToken cancellationToken) => inner.AnalyzeSecondDifferences(transformation, numericContext, cancellationToken);

        public DescriptiveScalarRmsResult AnalyzeRmsPopulation(
            double[] values,
            string numericalUnit,
            NumericContext numericContext,
            CancellationToken cancellationToken) => inner.AnalyzeRmsPopulation(values, numericalUnit, numericContext, cancellationToken);

        public WindowSensitivityScalarStatisticsOutcome AnalyzeScalarPopulation(
            WindowSensitivityNumericalOperationKind operation,
            IReadOnlyList<double> values,
            string numericalUnit,
            NumericContext numericContext,
            CancellationToken cancellationToken)
        {
            WindowSensitivityScalarStatisticsOutcome result = inner.AnalyzeScalarPopulation(
                operation,
                values,
                numericalUnit,
                numericContext,
                cancellationToken);
            if (operation != failedOperation || !result.Succeeded) return result;
            return result with
            {
                Succeeded = false,
                Mean = null,
                Minimum = null,
                Maximum = null,
                Diagnostics = [],
                ErrorCode = "controlled_descriptive_failure",
                ErrorMessage = "Controlled failure for execution lifecycle validation.",
            };
        }
    }

    private static DateOnly SessionDateAtIndex(int index)
    {
        UsEquityTradingCalendar calendar = new("NYSE");
        DateOnly session = new(2023, 1, 3);
        for (int current = 0; current < index; current++)
        {
            session = calendar.NextTradingSession(session);
        }

        return session;
    }

    private static DateOnly FirstSessionForOrdinal(int ordinal, DateOnly sessionAtOrdinal)
    {
        UsEquityTradingCalendar calendar = new("NYSE");
        DateOnly first = sessionAtOrdinal;
        for (int index = 0; index < ordinal; index++) first = calendar.PreviousTradingSession(first);
        return first;
    }

    private sealed class Fixture : IDisposable
    {
        public Fixture(string root, string storePath, string importId, ImmutableArray<DateOnly> sessions, UsEquityTradingCalendar calendar)
        {
            Root = root;
            StorePath = storePath;
            ImportId = importId;
            Sessions = sessions;
            Calendar = calendar;
        }

        public string Root { get; }

        public string StorePath { get; }

        public string ImportId { get; }

        public ImmutableArray<DateOnly> Sessions { get; }

        public UsEquityTradingCalendar Calendar { get; }

        public void Dispose()
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
    }
}
