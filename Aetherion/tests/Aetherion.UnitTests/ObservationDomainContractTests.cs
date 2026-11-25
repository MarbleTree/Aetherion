using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;

namespace Aetherion.UnitTests;

public sealed class ObservationDomainContractTests
{
    private static readonly DateOnly FirstSession = new(2023, 1, 3);
    private static readonly DateTimeOffset Availability = new(2023, 1, 3, 22, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Series_DefensivelyCopiesCallerCollectionsAndExposesImmutableArrays()
    {
        List<decimal> fittingValues = [100m, 101m];
        List<ObservationCoordinateMapping> fittingMappings = [
            Mapping(0, 2, FirstSession),
            Mapping(1, 3, FirstSession.AddDays(1))];
        List<decimal> warmupValues = [99m];
        List<ObservationCoordinateMapping> warmupMappings = [Mapping(-1, 1, FirstSession.AddDays(-1))];
        List<ObservationDomainTarget> targets = Targets(2, FirstSession.AddDays(2));
        List<DateOnly> missingSessions = [];
        List<ObservationDomainDiagnostic> diagnostics = [];
        ObservationDomainSeries series = CreateSeries(
            fittingValues,
            fittingMappings,
            warmupValues,
            warmupMappings,
            targets,
            missingSessions,
            diagnostics,
            warmupStart: FirstSession.AddDays(-1),
            warmupEnd: FirstSession.AddDays(-1));

        fittingValues[0] = 999m;
        fittingMappings.Clear();
        warmupValues.Clear();
        warmupMappings.Clear();
        targets.Clear();
        missingSessions.Add(FirstSession);
        diagnostics.Add(new ObservationDomainDiagnostic("test.added", "added later", ObservationDomainDiagnosticSeverity.Warning));

        Assert.Equal(new[] { 100m, 101m }, series.FittingValues.ToArray());
        Assert.Equal(new[] { 99m }, series.WarmupValues.ToArray());
        Assert.Equal(2, series.FittingMappings.Length);
        Assert.Single(series.WarmupMappings);
        Assert.Equal(5, series.ProspectiveTargets.Length);
        Assert.Empty(series.MissingExpectedSessions);
        Assert.Empty(series.Diagnostics);
    }

    [Fact]
    public void Series_AcceptsMaximumCombinedFitAndWarmupBoundary()
    {
        int fittingCount = ObservationDomainResourcePolicy.MaximumPreparedObservationCount - 1;
        DateOnly fittingStart = new(2000, 1, 1);
        DateOnly origin = fittingStart.AddDays(fittingCount - 1);
        List<decimal> fittingValues = Enumerable.Repeat(100m, fittingCount).ToList();
        List<ObservationCoordinateMapping> fittingMappings = Enumerable.Range(0, fittingCount)
            .Select(index => Mapping(index, index + 2, fittingStart.AddDays(index)))
            .ToList();
        DateOnly warmupDate = fittingStart.AddDays(-1);

        ObservationDomainSeries series = CreateSeries(
            fittingValues,
            fittingMappings,
            [99m],
            [Mapping(-1, 1, warmupDate)],
            Targets(fittingCount, origin.AddDays(1)),
            [],
            [],
            origin,
            fittingStart,
            warmupStart: warmupDate,
            warmupEnd: warmupDate);

        Assert.Equal(ObservationDomainResourcePolicy.MaximumPreparedObservationCount, series.ObservationCount + series.WarmupValues.Length);
    }

    [Fact]
    public void Series_RejectsOversizedCallerEnumerableAfterOnlyOneItemBeyondLimit()
    {
        int yielded = 0;
        IEnumerable<decimal> OversizedValues()
        {
            for (int index = 0; index <= ObservationDomainResourcePolicy.MaximumPreparedObservationCount; index++)
            {
                yielded++;
                yield return 100m;
            }
        }

        ObservationDomainSeriesMetadata metadata = Metadata(FirstSession, FirstSession, 1, 0, null, null);
        ArgumentException exception = Assert.Throws<ArgumentException>(() => new ObservationDomainSeries(
            OversizedValues(),
            [],
            [],
            [],
            Targets(1, FirstSession.AddDays(1)),
            [],
            [],
            metadata));

        Assert.Contains("maximum supported count", exception.Message, StringComparison.Ordinal);
        Assert.Equal(ObservationDomainResourcePolicy.MaximumPreparedObservationCount + 1, yielded);
    }

    [Fact]
    public void Series_RejectsExcessMappingsWithoutMaterializingTheUnboundedTail()
    {
        int yielded = 0;
        IEnumerable<ObservationCoordinateMapping> OversizedMappings()
        {
            for (int index = 0; index < 3; index++)
            {
                yielded++;
                yield return Mapping(index, index + 2, FirstSession.AddDays(index));
            }
        }

        ObservationDomainSeriesMetadata metadata = Metadata(FirstSession, FirstSession, 1, 0, null, null);
        ArgumentException exception = Assert.Throws<ArgumentException>(() => new ObservationDomainSeries(
            [100m],
            OversizedMappings(),
            [],
            [],
            Targets(1, FirstSession.AddDays(1)),
            [],
            [],
            metadata));

        Assert.Contains("maximum supported count", exception.Message, StringComparison.Ordinal);
        Assert.Equal(2, yielded);
    }

    [Fact]
    public void Series_RejectsCombinedFitAndWarmupAboveLimit()
    {
        int fittingCount = ObservationDomainResourcePolicy.MaximumPreparedObservationCount;
        List<decimal> fittingValues = Enumerable.Repeat(100m, fittingCount).ToList();
        List<ObservationCoordinateMapping> fittingMappings = Enumerable.Range(0, fittingCount)
            .Select(index => Mapping(index, index + 2, FirstSession.AddDays(index)))
            .ToList();

        ObservationDomainSeriesMetadata metadata = Metadata(
            FirstSession.AddDays(fittingCount - 1),
            FirstSession,
            fittingCount,
            0,
            null,
            null);
        Assert.Throws<ArgumentException>(() => new ObservationDomainSeries(
            fittingValues,
            fittingMappings,
            [99m],
            [Mapping(-1, 1, FirstSession.AddDays(-1))],
            Targets(fittingCount, FirstSession.AddDays(fittingCount)),
            [],
            [],
            metadata));
    }

    [Fact]
    public void Series_AcceptsStrictAndKnownRetrospectiveAvailabilityWithoutConflatingVerification()
    {
        ObservationDomainSeriesMetadata strictMetadata = Metadata(
            FirstSession,
            FirstSession,
            1,
            0,
            null,
            null,
            ObservationDomainAdmissionMode.StrictPointInTime,
            Availability);
        ObservationDomainSeries strictSeries = new(
            [100m],
            [Mapping(0, 2, FirstSession, Availability, ObservationAvailabilityEvidence.AvailableByCutoff)],
            [],
            [],
            Targets(1, FirstSession.AddDays(1)),
            [],
            [],
            strictMetadata);

        ObservationDomainSeriesMetadata retrospectiveMetadata = Metadata(FirstSession, FirstSession, 1, 0, null, null);
        ObservationDomainSeries retrospectiveSeries = new(
            [100m],
            [Mapping(0, 2, FirstSession, Availability, ObservationAvailabilityEvidence.RetrospectiveAvailabilityKnown)],
            [],
            [],
            Targets(1, FirstSession.AddDays(1)),
            [],
            [],
            retrospectiveMetadata);

        Assert.False(strictSeries.Metadata.HistoricalEvidenceIndependentlyVerified);
        Assert.Equal(ObservationAvailabilityEvidence.AvailableByCutoff, strictSeries.FittingMappings[0].AvailabilityEvidence);
        Assert.False(retrospectiveSeries.Metadata.HistoricalEvidenceIndependentlyVerified);
        Assert.Equal(ObservationAvailabilityEvidence.RetrospectiveAvailabilityKnown, retrospectiveSeries.FittingMappings[0].AvailabilityEvidence);
    }

    [Fact]
    public void Series_RejectsDuplicateSourceRowsAndInvalidCoordinateAlignment()
    {
        List<ObservationCoordinateMapping> duplicateRows = [
            Mapping(0, 2, FirstSession),
            Mapping(1, 2, FirstSession.AddDays(1))];
        Assert.Throws<ArgumentException>(() => CreateSeries([100m, 101m], duplicateRows, [], [], Targets(2, FirstSession.AddDays(2)), [], []));

        List<ObservationCoordinateMapping> invalidCoordinates = [
            Mapping(1, 2, FirstSession),
            Mapping(1, 3, FirstSession.AddDays(1))];
        Assert.Throws<ArgumentException>(() => CreateSeries([100m, 101m], invalidCoordinates, [], [], Targets(2, FirstSession.AddDays(2)), [], []));
    }

    [Fact]
    public void Series_RejectsWarmupFittingSourceOverlap()
    {
        List<ObservationCoordinateMapping> warmupMappings = [Mapping(-1, 2, FirstSession.AddDays(-1))];
        List<ObservationCoordinateMapping> fittingMappings = [Mapping(0, 2, FirstSession)];

        Assert.Throws<ArgumentException>(() => CreateSeries(
            [100m], fittingMappings, [99m], warmupMappings, Targets(1, FirstSession.AddDays(1)), [], [],
            FirstSession, FirstSession, warmupStart: FirstSession.AddDays(-1), warmupEnd: FirstSession.AddDays(-1)));
    }

    [Theory]
    [InlineData(ObservationAvailabilityEvidence.AvailableByCutoff, true)]
    [InlineData(ObservationAvailabilityEvidence.RetrospectiveAvailabilityKnown, true)]
    [InlineData(ObservationAvailabilityEvidence.RetrospectiveAvailabilityUnknown, false)]
    public void Mapping_AcceptsConsistentAvailabilityEvidence(
        ObservationAvailabilityEvidence evidence,
        bool timestampPresent)
    {
        ObservationCoordinateMapping mapping = Mapping(
            0,
            2,
            FirstSession,
            timestampPresent ? Availability : null,
            evidence);

        Assert.Equal(timestampPresent, mapping.DataAvailableAtUtc.HasValue);
        Assert.Equal(evidence, mapping.AvailabilityEvidence);
    }

    [Theory]
    [InlineData(ObservationAvailabilityEvidence.AvailableByCutoff, false)]
    [InlineData(ObservationAvailabilityEvidence.RetrospectiveAvailabilityKnown, false)]
    [InlineData(ObservationAvailabilityEvidence.RetrospectiveAvailabilityUnknown, true)]
    public void Mapping_RejectsContradictoryAvailabilityEvidence(
        ObservationAvailabilityEvidence evidence,
        bool timestampPresent)
    {
        Assert.Throws<ArgumentException>(() => Mapping(
            0,
            2,
            FirstSession,
            timestampPresent ? Availability : null,
            evidence));
    }

    [Fact]
    public void Series_RequiresStrictEvidenceToBeAtOrBeforeCutoff()
    {
        DateTimeOffset cutoff = Availability;
        ObservationCoordinateMapping laterAvailable = Mapping(
            0,
            2,
            FirstSession,
            cutoff.AddMinutes(1),
            ObservationAvailabilityEvidence.AvailableByCutoff);
        ObservationDomainSeriesMetadata metadata = Metadata(
            FirstSession,
            FirstSession,
            1,
            0,
            null,
            null,
            ObservationDomainAdmissionMode.StrictPointInTime,
            cutoff);

        Assert.Throws<ArgumentException>(() => new ObservationDomainSeries(
            [100m],
            [laterAvailable],
            [],
            [],
            Targets(1, FirstSession.AddDays(1)),
            [],
            [],
            metadata));
    }

    [Fact]
    public void Series_RejectsRetrospectiveClassificationAsCutoffVerified()
    {
        ObservationDomainSeriesMetadata metadata = Metadata(FirstSession, FirstSession, 1, 0, null, null);
        Assert.Throws<ArgumentException>(() => new ObservationDomainSeries(
            [100m],
            [Mapping(0, 2, FirstSession, Availability, ObservationAvailabilityEvidence.AvailableByCutoff)],
            [],
            [],
            Targets(1, FirstSession.AddDays(1)),
            [],
            [],
            metadata));
    }

    [Fact]
    public void Series_RequiresStrictOriginCutoffToEqualOriginAvailability()
    {
        ObservationDomainSeriesMetadata metadata = Metadata(
            FirstSession,
            FirstSession,
            1,
            0,
            null,
            null,
            ObservationDomainAdmissionMode.StrictPointInTime,
            Availability.AddMinutes(1));
        Assert.Throws<ArgumentException>(() => new ObservationDomainSeries(
            [100m],
            [Mapping(0, 2, FirstSession, Availability, ObservationAvailabilityEvidence.AvailableByCutoff)],
            [],
            [],
            Targets(1, FirstSession.AddDays(1)),
            [],
            [],
            metadata));
    }

    [Fact]
    public void Series_AcceptsValidCompressedMissingSessionAndCanonicalizesOrder()
    {
        DateOnly fittingStart = FirstSession;
        DateOnly origin = FirstSession.AddDays(2);
        ObservationDomainSeries series = CreateSeries(
            [100m, 102m],
            [Mapping(0, 2, FirstSession), Mapping(1, 4, origin)],
            [],
            [],
            Targets(2, origin.AddDays(1)),
            [FirstSession.AddDays(1)],
            [],
            origin,
            fittingStart);

        Assert.Equal(new[] { FirstSession.AddDays(1) }, series.MissingExpectedSessions.ToArray());
    }

    [Fact]
    public void Series_RejectsInvalidMissingSessionMetadataAndDuplicateDates()
    {
        ObservationDomainSeriesMetadata metadata = Metadata(FirstSession, FirstSession, 1, 0, null, null);
        ObservationCoordinateMapping mapping = Mapping(0, 2, FirstSession);
        List<ObservationDomainTarget> targets = Targets(1, FirstSession.AddDays(1));

        Assert.Throws<ArgumentException>(() => new ObservationDomainSeries(
            [100m], [mapping], [], [], targets, [default], [], metadata));
        Assert.Throws<ArgumentException>(() => new ObservationDomainSeries(
            [100m], [mapping], [], [], targets, [FirstSession.AddDays(-1)], [], metadata));
        Assert.Throws<ArgumentException>(() => new ObservationDomainSeries(
            [100m], [mapping], [], [], targets, [FirstSession], [], metadata));
        Assert.Throws<ArgumentException>(() => new ObservationDomainSeries(
            [100m], [mapping], [], [], targets, [FirstSession.AddDays(1), FirstSession.AddDays(1)], [], metadata));

        DateOnly warmupDate = FirstSession.AddDays(-1);
        ObservationDomainSeriesMetadata warmupMetadata = Metadata(
            FirstSession,
            FirstSession,
            1,
            1,
            warmupDate,
            warmupDate);
        Assert.Throws<ArgumentException>(() => new ObservationDomainSeries(
            [100m],
            [mapping],
            [99m],
            [Mapping(-1, 1, warmupDate)],
            targets,
            [warmupDate],
            [],
            warmupMetadata));

        ObservationDomainSeriesMetadata closureMetadata = Metadata(
            FirstSession,
            FirstSession,
            1,
            0,
            null,
            null,
            exceptionalClosures: [FirstSession.AddDays(1)]);
        Assert.Throws<ArgumentException>(() => new ObservationDomainSeries(
            [100m], [mapping], [], [], targets, [FirstSession.AddDays(1)], [], closureMetadata));

        ObservationDomainSeriesMetadata rejectGapMetadata = Metadata(
            FirstSession,
            FirstSession,
            1,
            0,
            null,
            null,
            gapPolicy: ObservationGapPolicy.Reject);
        Assert.Throws<ArgumentException>(() => new ObservationDomainSeries(
            [100m], [mapping], [], [], targets, [FirstSession.AddDays(1)], [], rejectGapMetadata));
    }

    [Fact]
    public void Series_RejectsTargetsWithInvalidCoordinates()
    {
        List<ObservationDomainTarget> invalidTargets = Targets(1, FirstSession.AddDays(1));
        invalidTargets[0] = new ObservationDomainTarget(1, 9, FirstSession.AddDays(1));

        Assert.Throws<ArgumentException>(() => CreateSeries([100m], [Mapping(0, 2, FirstSession)], [], [], invalidTargets, [], []));
    }

    private static ObservationDomainSeries CreateSeries(
        IEnumerable<decimal> fittingValues,
        IEnumerable<ObservationCoordinateMapping> fittingMappings,
        IEnumerable<decimal> warmupValues,
        IEnumerable<ObservationCoordinateMapping> warmupMappings,
        IEnumerable<ObservationDomainTarget> targets,
        IEnumerable<DateOnly> missingSessions,
        IEnumerable<ObservationDomainDiagnostic> diagnostics,
        DateOnly? origin = null,
        DateOnly? fittingStart = null,
        DateOnly? warmupStart = null,
        DateOnly? warmupEnd = null,
        ObservationDomainAdmissionMode admissionMode = ObservationDomainAdmissionMode.Retrospective,
        ObservationGapPolicy gapPolicy = ObservationGapPolicy.CompressEligibleObservations,
        DateTimeOffset? cutoff = null,
        IEnumerable<DateOnly>? exceptionalClosures = null)
    {
        ImmutableArray<decimal> fitValues = fittingValues.ToImmutableArray();
        ImmutableArray<decimal> warmValues = warmupValues.ToImmutableArray();
        DateOnly actualOrigin = origin ?? FirstSession.AddDays(fitValues.Length - 1);
        DateOnly actualFittingStart = fittingStart ?? actualOrigin.AddDays(-(fitValues.Length - 1));
        ObservationDomainSeriesMetadata metadata = Metadata(
            actualOrigin,
            actualFittingStart,
            fitValues.Length,
            warmValues.Length,
            warmupStart,
            warmupEnd,
            admissionMode,
            cutoff,
            gapPolicy,
            exceptionalClosures);
        return new ObservationDomainSeries(
            fitValues,
            fittingMappings,
            warmValues,
            warmupMappings,
            targets,
            missingSessions,
            diagnostics,
            metadata);
    }

    private static ObservationDomainSeriesMetadata Metadata(
        DateOnly origin,
        DateOnly fittingStart,
        int fittingCount,
        int warmupCount,
        DateOnly? warmupStart,
        DateOnly? warmupEnd,
        ObservationDomainAdmissionMode admissionMode = ObservationDomainAdmissionMode.Retrospective,
        DateTimeOffset? cutoff = null,
        ObservationGapPolicy gapPolicy = ObservationGapPolicy.CompressEligibleObservations,
        IEnumerable<DateOnly>? exceptionalClosures = null) =>
        new(
            new Instrument("US:NYSE:TEST", "TEST", "NYSE", "USD", AssetType.Equity),
            "import-0123456789abcdef0123456789abcdef",
            "aetherion.a1.historical-import.v1:" + new string('a', 64),
            new string('b', 64),
            "synthetic-test",
            "synthetic-test-dataset",
            null,
            Availability,
            "NYSE",
            "America/New_York",
            "UnknownHistoricalAvailability",
            "calendar-test",
            "1",
            exceptionalClosures ?? [],
            PriceAdjustmentPolicy.SplitAdjusted,
            null,
            historicalEvidenceIndependentlyVerified: false,
            admissionMode,
            origin,
            cutoff,
            fittingCount == 0 ? ObservationWindowPolicy.ExpandingHistory : ObservationWindowPolicy.RollingObservationCount,
            fittingCount == 0 ? null : fittingCount,
            fittingCount,
            fittingStart,
            warmupCount,
            warmupStart,
            warmupEnd,
            gapPolicy);

    private static ObservationCoordinateMapping Mapping(
        int coordinate,
        int sourceRow,
        DateOnly date,
        DateTimeOffset? availability = null,
        ObservationAvailabilityEvidence evidence = ObservationAvailabilityEvidence.RetrospectiveAvailabilityUnknown) =>
        new(coordinate, sourceRow, date, availability, null, evidence);

    private static List<ObservationDomainTarget> Targets(int fittingCount, DateOnly firstTargetDate) =>
        Enumerable.Range(1, 5)
            .Select(horizon => new ObservationDomainTarget(
                horizon,
                fittingCount - 1 + horizon,
                firstTargetDate.AddDays(horizon - 1)))
            .ToList();
}
