using System.Collections.Immutable;
using System.Globalization;
using System.Text;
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
        Assert.True(initialDifferences.Succeeded, initialDifferences.ErrorMessage);
        Assert.True(extendedDifferences.Succeeded, extendedDifferences.ErrorMessage);
        Assert.Equal(initialDifferences.Series!.Points.Select(point => point.OriginalFittingEndpointCoordinate),
            extendedDifferences.Series!.Points.Take(initialDifferences.Series.Points.Length).Select(point => point.OriginalFittingEndpointCoordinate));
        Assert.Equal(initialDifferences.Series.Points.Select(point => point.Value),
            extendedDifferences.Series.Points.Take(initialDifferences.Series.Points.Length).Select(point => point.Value));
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
        bool swapFirstTwoSourceRows = false)
    {
        string root = Path.Combine(Path.GetTempPath(), $"aetherion-observation-domain-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        string storePath = Path.Combine(root, "historical-store");
        DateOnly[] closures = (exceptionalClosures ?? []).ToArray();
        UsEquityTradingCalendar calendar = new("NYSE", closures);
        List<DateOnly> sessions = [new DateOnly(2023, 1, 3)];
        for (int index = 1; index < sessionCount; index++)
        {
            sessions.Add(calendar.NextTradingSession(sessions[^1]));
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

            decimal price = 100.125m + index + (alterPricesFromIndex.HasValue && index >= alterPricesFromIndex.Value ? 500m : 0m);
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

        string importId = HistoricalDatasetArtifactStore.CreateImportId();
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
