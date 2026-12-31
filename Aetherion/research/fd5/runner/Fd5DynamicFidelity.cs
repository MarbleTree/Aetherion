using System.Globalization;
using System.Numerics;

namespace Aetherion.FD5.Runner;

public enum Fd5Direction
{
    Down = -1,
    Flat = 0,
    Up = 1,
}

public enum Fd5TurningPolarity
{
    Trough,
    Peak,
}

public sealed record Fd5DynamicSeries(
    string RepresentationId,
    string DomainId,
    string SupportId,
    string Unit,
    IReadOnlyList<double> Values,
    IReadOnlyList<long> AbsoluteObservationCoordinates,
    IReadOnlyList<int> LocalSampleCoordinates)
{
    public static Fd5DynamicSeries Create(
        string representationId,
        string domainId,
        string supportId,
        string unit,
        IReadOnlyList<double> values,
        long absoluteObservationOrigin,
        int localSampleOrigin = 0)
    {
        ArgumentNullException.ThrowIfNull(values);
        return new(
            representationId,
            domainId,
            supportId,
            unit,
            values.ToArray(),
            Enumerable.Range(0, values.Count).Select(index => checked(absoluteObservationOrigin + index)).ToArray(),
            Enumerable.Range(0, values.Count).Select(index => checked(localSampleOrigin + index)).ToArray());
    }
}

public sealed record Fd5DynamicMetricValue(
    double? Value,
    double? Numerator,
    int DenominatorCount,
    string Unit,
    string AvailabilityStatus,
    string? AvailabilityReason);

public sealed record Fd5DirectionDistribution(int Down, int Flat, int Up);

public sealed record Fd5DirectionConfusion(
    int DownDown,
    int DownFlat,
    int DownUp,
    int FlatDown,
    int FlatFlat,
    int FlatUp,
    int UpDown,
    int UpFlat,
    int UpUp,
    int DenominatorCount);

public sealed record Fd5DifferenceFidelity(
    string DifferenceOrder,
    string AvailabilityStatus,
    string? AvailabilityReason,
    double FlatThreshold,
    int ValidComparisonCount,
    int DenominatorCount,
    string Unit,
    Fd5DynamicMetricValue Mae,
    Fd5DynamicMetricValue Rmse,
    Fd5DynamicMetricValue MaximumAbsoluteError,
    Fd5DirectionDistribution ReferenceDirections,
    Fd5DirectionDistribution ReconstructedDirections,
    Fd5DirectionConfusion DirectionConfusion,
    Fd5DynamicMetricValue DirectionAgreement,
    int FlatFlatConcordanceCount,
    int ReferenceOnlyFlatCount,
    int ReconstructedOnlyFlatCount,
    IReadOnlyList<long> AbsoluteObservationCoordinates);

public sealed record Fd5TurningPoint(
    Fd5TurningPolarity Polarity,
    double AbsoluteObservationCoordinate,
    double LocalSampleCoordinate);

public sealed record Fd5TurningPointMatch(
    Fd5TurningPoint Reference,
    Fd5TurningPoint Reconstructed,
    double SignedTimingDisplacement,
    double AbsoluteTimingDisplacement);

public sealed record Fd5TurningPointFidelity(
    string AvailabilityStatus,
    string? AvailabilityReason,
    string ReferenceDetectionStatus,
    string ReconstructedDetectionStatus,
    double FlatThreshold,
    double MaximumMatchingDisplacement,
    int ReferencePeakCount,
    int ReferenceTroughCount,
    int ReconstructedPeakCount,
    int ReconstructedTroughCount,
    int MatchedCount,
    int MissedCount,
    int ExtraCount,
    IReadOnlyList<Fd5TurningPointMatch> Matches,
    IReadOnlyList<Fd5TurningPoint> Missed,
    IReadOnlyList<Fd5TurningPoint> Extra,
    Fd5DynamicMetricValue MeanSignedTimingDisplacement,
    Fd5DynamicMetricValue MeanAbsoluteTimingDisplacement,
    Fd5DynamicMetricValue Precision,
    Fd5DynamicMetricValue Recall);

public sealed record Fd5EndpointFidelity(
    string AvailabilityStatus,
    string? AvailabilityReason,
    long? AbsoluteObservationCoordinate,
    int? ReferenceLocalSampleCoordinate,
    int? ReconstructedLocalSampleCoordinate,
    double? FinalReferenceValue,
    double? FinalReconstructedValue,
    Fd5DynamicMetricValue SignedEndpointError,
    Fd5DynamicMetricValue AbsoluteEndpointError,
    double? FinalReferenceFirstDifference,
    double? FinalReconstructedFirstDifference,
    Fd5DynamicMetricValue SignedEndpointSlopeError,
    Fd5DynamicMetricValue AbsoluteEndpointSlopeError,
    Fd5DynamicMetricValue EndpointDirectionAgreement);

public sealed record Fd5DynamicFidelityAnalysis(
    string ComparisonId,
    string ReferenceRepresentationId,
    string ReconstructedRepresentationId,
    string ReferenceDomainId,
    string ReconstructedDomainId,
    string SupportId,
    string SignalUnit,
    Fd5DifferenceFidelity FirstDifferences,
    Fd5DifferenceFidelity SecondDifferences,
    Fd5TurningPointFidelity TurningPoints,
    Fd5EndpointFidelity Endpoint);

public sealed record Fd5MetricSensitivity(
    Fd5DynamicMetricValue SignedDifference,
    Fd5DynamicMetricValue AbsoluteDifference,
    Fd5DynamicMetricValue RelativeAbsoluteDifference);

public sealed record Fd5WindowSensitivityComparison(
    string SupportRelationship,
    IReadOnlyList<long> OverlapAbsoluteObservationCoordinates,
    IReadOnlyList<int> FirstWindowLocalSampleCoordinates,
    IReadOnlyList<int> SecondWindowLocalSampleCoordinates,
    Fd5DynamicFidelityAnalysis FirstFullSupport,
    Fd5DynamicFidelityAnalysis SecondFullSupport,
    Fd5DynamicFidelityAnalysis FirstOverlap,
    Fd5DynamicFidelityAnalysis SecondOverlap,
    Fd5MetricSensitivity FullFirstDifferenceMae,
    Fd5MetricSensitivity FullSecondDifferenceMae,
    Fd5MetricSensitivity FullEndpointValueError,
    Fd5MetricSensitivity OverlapFirstDifferenceMae,
    Fd5MetricSensitivity OverlapSecondDifferenceMae,
    Fd5MetricSensitivity OverlapEndpointValueError);

public sealed record Fd5DynamicWindowConfiguration(
    string ConfigurationId,
    string Cohort,
    string FixtureId,
    int AbsoluteObservationStart,
    int AbsoluteObservationEnd,
    string WindowId,
    string SelectorId);

public sealed record Fd5DynamicMethodOutput(
    string OutputId,
    string ConfigurationId,
    string MethodId,
    string TargetId,
    string TargetRepresentationId,
    string OutputDomainId,
    Fd5DynamicSeries Target,
    Fd5DynamicSeries Reconstruction,
    Fd5DynamicFidelityAnalysis DynamicFidelity);

public static class Fd5DynamicFidelityInventory
{
    public static IReadOnlyList<Fd5DynamicWindowConfiguration> G7Configurations { get; } = Array.AsReadOnly(new Fd5DynamicWindowConfiguration[]
    {
        new("AC/G7/A09/RECT/CS0", "G7", "A09", 1, 64, "RECT", "CS0"),
        new("AC/G7/A09/PER-HANN/CS0", "G7", "A09", 1, 64, "PER-HANN", "CS0"),
    });

    public static IReadOnlyList<Fd5HarmonicOutput> G7Outputs { get; } = Array.AsReadOnly(new Fd5HarmonicOutput[]
    {
        new("OUT/AC/G7/A09/RECT/CS0/RM1/RT1", "AC/G7/A09/RECT/CS0", "RM1", "RT1", false),
        new("OUT/AC/G7/A09/RECT/CS0/RM2/RT2", "AC/G7/A09/RECT/CS0", "RM2", "RT2", false),
        new("OUT/AC/G7/A09/PER-HANN/CS0/RM1/RT1", "AC/G7/A09/PER-HANN/CS0", "RM1", "RT1", false),
    });
}

public static class Fd5DynamicFidelityAnalyzer
{
    public const double Epsilon = 2.2204460492503130808472633361816e-16;
    public const double MaximumTurningPointDisplacement = 1d;

    public static Fd5DynamicFidelityAnalysis Analyze(Fd5DynamicSeries reference, Fd5DynamicSeries reconstruction)
    {
        return AnalyzeCore(reference, reconstruction, allowDifferentDomains: false, "RT_TARGET");
    }

    public static Fd5DynamicFidelityAnalysis AnalyzeRt4OriginalDiscrepancy(
        Fd5DynamicSeries original,
        Fd5DynamicSeries reconstruction)
    {
        return AnalyzeCore(original, reconstruction, allowDifferentDomains: true, "RT4_ORIGINAL_DISCREPANCY");
    }

    public static Fd5WindowSensitivityComparison CompareWindowSensitivity(
        Fd5DynamicSeries firstReference,
        Fd5DynamicSeries firstReconstruction,
        Fd5DynamicSeries secondReference,
        Fd5DynamicSeries secondReconstruction)
    {
        ValidateSeries(firstReference, nameof(firstReference));
        ValidateSeries(firstReconstruction, nameof(firstReconstruction));
        ValidateSeries(secondReference, nameof(secondReference));
        ValidateSeries(secondReconstruction, nameof(secondReconstruction));

        Fd5DynamicFidelityAnalysis firstFull = Analyze(firstReference, firstReconstruction);
        Fd5DynamicFidelityAnalysis secondFull = Analyze(secondReference, secondReconstruction);
        if (!SameSupport(firstReference, firstReconstruction) || !SameSupport(secondReference, secondReconstruction))
        {
            throw new ArgumentException("Window sensitivity requires an already matched target/reconstruction support for each window.");
        }

        if (firstReference.DomainId != secondReference.DomainId
            || firstReconstruction.DomainId != secondReconstruction.DomainId
            || firstReference.Unit != secondReference.Unit
            || firstReconstruction.Unit != secondReconstruction.Unit)
        {
            throw new ArgumentException("Window sensitivity requires the same target and reconstruction domains and units.");
        }

        long[] overlap = firstReference.AbsoluteObservationCoordinates
            .Intersect(firstReconstruction.AbsoluteObservationCoordinates)
            .Intersect(secondReference.AbsoluteObservationCoordinates)
            .Intersect(secondReconstruction.AbsoluteObservationCoordinates)
            .Order()
            .ToArray();
        int[] firstLocal = LocalCoordinates(firstReference, overlap);
        int[] secondLocal = LocalCoordinates(secondReference, overlap);
        string overlapId = $"OVERLAP/{firstReference.SupportId}/{secondReference.SupportId}/{CoordinateKey(overlap)}";
        Fd5DynamicFidelityAnalysis firstOverlap = Analyze(
            Project(firstReference, overlap, overlapId), Project(firstReconstruction, overlap, overlapId));
        Fd5DynamicFidelityAnalysis secondOverlap = Analyze(
            Project(secondReference, overlap, overlapId), Project(secondReconstruction, overlap, overlapId));

        return new(
            SupportRelationship(firstReference.AbsoluteObservationCoordinates, secondReference.AbsoluteObservationCoordinates),
            overlap,
            firstLocal,
            secondLocal,
            firstFull,
            secondFull,
            firstOverlap,
            secondOverlap,
            Sensitivity(firstFull.FirstDifferences.Mae, secondFull.FirstDifferences.Mae),
            Sensitivity(firstFull.SecondDifferences.Mae, secondFull.SecondDifferences.Mae),
            Sensitivity(firstFull.Endpoint.SignedEndpointError, secondFull.Endpoint.SignedEndpointError),
            Sensitivity(firstOverlap.FirstDifferences.Mae, secondOverlap.FirstDifferences.Mae),
            Sensitivity(firstOverlap.SecondDifferences.Mae, secondOverlap.SecondDifferences.Mae),
            Sensitivity(firstOverlap.Endpoint.SignedEndpointError, secondOverlap.Endpoint.SignedEndpointError));
    }

    private static Fd5DynamicFidelityAnalysis AnalyzeCore(
        Fd5DynamicSeries reference,
        Fd5DynamicSeries reconstruction,
        bool allowDifferentDomains,
        string comparisonId)
    {
        ValidateSeries(reference, nameof(reference));
        ValidateSeries(reconstruction, nameof(reconstruction));

        string? mismatch = null;
        string status = "available";
        if (reference.Unit != reconstruction.Unit)
        {
            status = "unavailable_incompatible_domain";
            mismatch = "Signal units differ.";
        }
        else if (!allowDifferentDomains && reference.DomainId != reconstruction.DomainId)
        {
            status = "unavailable_incompatible_domain";
            mismatch = "Representation domains differ.";
        }
        else if (reference.SupportId != reconstruction.SupportId
            || !reference.AbsoluteObservationCoordinates.SequenceEqual(reconstruction.AbsoluteObservationCoordinates)
            || !reference.LocalSampleCoordinates.SequenceEqual(reconstruction.LocalSampleCoordinates))
        {
            status = "unavailable_incompatible_support";
            mismatch = "Reference and reconstruction do not have identical support and coordinate mappings.";
        }

        Fd5DifferenceFidelity first = status == "available"
            ? AnalyzeDifferences(reference, reconstruction, secondDifference: false)
            : UnavailableDifference("first", status, mismatch, FirstDifferenceUnit(reference.Unit), 0);
        Fd5DifferenceFidelity second = status == "available"
            ? AnalyzeDifferences(reference, reconstruction, secondDifference: true)
            : UnavailableDifference("second", status, mismatch, SecondDifferenceUnit(reference.Unit), 0);
        Fd5TurningPointFidelity turns = status == "available"
            ? AnalyzeTurningPoints(reference, reconstruction)
            : UnavailableTurningPoints(status, mismatch);
        Fd5EndpointFidelity endpoint = status == "available"
            ? AnalyzeEndpoint(reference, reconstruction)
            : UnavailableEndpoint(status, mismatch, reference.Unit);

        return new(comparisonId, reference.RepresentationId, reconstruction.RepresentationId,
            reference.DomainId, reconstruction.DomainId, reference.SupportId, reference.Unit, first, second, turns, endpoint);
    }

    private static Fd5DifferenceFidelity AnalyzeDifferences(
        Fd5DynamicSeries reference,
        Fd5DynamicSeries reconstruction,
        bool secondDifference)
    {
        int minimumCount = secondDifference ? 3 : 2;
        int differenceCount = Math.Max(0, reference.Values.Count - (secondDifference ? 2 : 1));
        string order = secondDifference ? "second" : "first";
        string unit = secondDifference ? SecondDifferenceUnit(reference.Unit) : FirstDifferenceUnit(reference.Unit);
        double[] targetDifferences = Difference(reference.Values, secondDifference);
        double[] estimateDifferences = Difference(reconstruction.Values, secondDifference);
        double threshold = secondDifference
            ? FlatThreshold(Difference(reference.Values, secondDifference: false),
                Difference(reconstruction.Values, secondDifference: false))
            : FlatThreshold(reference.Values, reconstruction.Values);
        long[] coordinates = Enumerable.Range(secondDifference ? 2 : 1, differenceCount)
            .Select(index => reference.AbsoluteObservationCoordinates[index])
            .ToArray();

        if (reference.Values.Count < minimumCount)
        {
            return UnavailableDifference(order, "unavailable_insufficient_samples",
                $"At least {minimumCount} matched observations are required.", unit, threshold);
        }

        double[] errors = targetDifferences.Select((value, index) => estimateDifferences[index] - value).ToArray();
        EnsureFinite(errors, "difference errors");
        double absoluteErrorSum = errors.Sum(Math.Abs);
        double squaredErrorSum = errors.Sum(error => error * error);
        EnsureFinite([absoluteErrorSum, squaredErrorSum], "difference error aggregates");
        double maximumAbsoluteError = errors.Max(Math.Abs);

        Fd5Direction[] targetDirections = targetDifferences.Select(value => Classify(value, threshold)).ToArray();
        Fd5Direction[] estimateDirections = estimateDifferences.Select(value => Classify(value, threshold)).ToArray();
        Fd5DirectionDistribution targetCounts = Distribution(targetDirections);
        Fd5DirectionDistribution estimateCounts = Distribution(estimateDirections);
        Fd5DirectionConfusion confusion = Confusion(targetDirections, estimateDirections);
        int jointNonFlat = targetDirections.Zip(estimateDirections)
            .Count(pair => pair.First != Fd5Direction.Flat && pair.Second != Fd5Direction.Flat);
        int agreement = targetDirections.Zip(estimateDirections)
            .Count(pair => pair.First != Fd5Direction.Flat && pair.First == pair.Second);
        int flatFlat = confusion.FlatFlat;
        int referenceOnlyFlat = confusion.FlatDown + confusion.FlatUp;
        int reconstructionOnlyFlat = confusion.DownFlat + confusion.UpFlat;

        return new(order, "available", null, threshold, differenceCount, differenceCount, unit,
            Available(absoluteErrorSum / differenceCount, absoluteErrorSum, differenceCount, unit),
            Available(Math.Sqrt(squaredErrorSum / differenceCount), squaredErrorSum, differenceCount, unit),
            Available(maximumAbsoluteError, maximumAbsoluteError, differenceCount, unit),
            targetCounts, estimateCounts, confusion,
            jointNonFlat == 0
                ? Unavailable("unavailable_insufficient_samples", "No jointly non-flat direction comparisons exist.", "fraction")
                : Available((double)agreement / jointNonFlat, agreement, jointNonFlat, "fraction"),
            flatFlat, referenceOnlyFlat, reconstructionOnlyFlat, coordinates);
    }

    private static Fd5TurningPointFidelity AnalyzeTurningPoints(Fd5DynamicSeries reference, Fd5DynamicSeries reconstruction)
    {
        double threshold = FlatThreshold(reference.Values, reconstruction.Values);
        if (reference.Values.Count < 3)
        {
            return UnavailableTurningPoints("unavailable_insufficient_samples", "At least three matched observations are required.", threshold);
        }

        IReadOnlyList<Fd5TurningPoint> target = DetectTurningPoints(reference, threshold, out string referenceStatus);
        IReadOnlyList<Fd5TurningPoint> estimate = DetectTurningPoints(reconstruction, threshold, out string reconstructionStatus);
        MatchPlan plan = MatchTurningPoints(target, estimate);
        HashSet<int> matchedTarget = plan.Pairs.Select(pair => pair.ReferenceIndex).ToHashSet();
        HashSet<int> matchedEstimate = plan.Pairs.Select(pair => pair.ReconstructedIndex).ToHashSet();
        Fd5TurningPoint[] missed = target.Where((_, index) => !matchedTarget.Contains(index)).ToArray();
        Fd5TurningPoint[] extra = estimate.Where((_, index) => !matchedEstimate.Contains(index)).ToArray();
        Fd5TurningPointMatch[] matches = plan.Pairs.Select(pair =>
        {
            Fd5TurningPoint targetPoint = target[pair.ReferenceIndex];
            Fd5TurningPoint estimatePoint = estimate[pair.ReconstructedIndex];
            double displacement = estimatePoint.AbsoluteObservationCoordinate - targetPoint.AbsoluteObservationCoordinate;
            return new Fd5TurningPointMatch(targetPoint, estimatePoint, displacement, Math.Abs(displacement));
        }).ToArray();
        string status = target.Count == 0
            ? referenceStatus == "flat_no_turning_points" && reconstructionStatus == "flat_no_turning_points"
                ? "flat_no_turning_points"
                : "unavailable_no_reference_turning_points"
            : "available";
        string? reason = status switch
        {
            "flat_no_turning_points" => "Both matched series are flat and contain no turning points.",
            "unavailable_no_reference_turning_points" => "No reference turning point exists; turning-point precision and recall are unavailable.",
            _ => null,
        };
        Fd5DynamicMetricValue precision = target.Count == 0
            ? Unavailable("unavailable_no_reference_turning_points",
                "Precision is unavailable because the reference contains no turning points; extra reconstruction turns remain counted.", "fraction")
            : estimate.Count == 0
                ? Unavailable("unavailable_zero_denominator", "The reconstruction contains no turning points.", "fraction")
            : Available((double)matches.Length / estimate.Count, matches.Length, estimate.Count, "fraction");
        Fd5DynamicMetricValue recall = target.Count == 0
            ? Unavailable("unavailable_no_reference_turning_points", "Recall is unavailable because the reference contains no turning points.", "fraction")
            : Available((double)matches.Length / target.Count, matches.Length, target.Count, "fraction");
        Fd5DynamicMetricValue meanSigned = matches.Length == 0
            ? Unavailable("unavailable_insufficient_samples", "No turning points were matched.", "observation")
            : Available(matches.Average(match => match.SignedTimingDisplacement), matches.Sum(match => match.SignedTimingDisplacement), matches.Length, "observation");
        Fd5DynamicMetricValue meanAbsolute = matches.Length == 0
            ? Unavailable("unavailable_insufficient_samples", "No turning points were matched.", "observation")
            : Available(matches.Average(match => match.AbsoluteTimingDisplacement), matches.Sum(match => match.AbsoluteTimingDisplacement), matches.Length, "observation");

        return new(status, reason, referenceStatus, reconstructionStatus, threshold, MaximumTurningPointDisplacement,
            target.Count(point => point.Polarity == Fd5TurningPolarity.Peak),
            target.Count(point => point.Polarity == Fd5TurningPolarity.Trough),
            estimate.Count(point => point.Polarity == Fd5TurningPolarity.Peak),
            estimate.Count(point => point.Polarity == Fd5TurningPolarity.Trough),
            matches.Length, missed.Length, extra.Length, matches, missed, extra, meanSigned, meanAbsolute, precision, recall);
    }

    private static Fd5EndpointFidelity AnalyzeEndpoint(Fd5DynamicSeries reference, Fd5DynamicSeries reconstruction)
    {
        int count = reference.Values.Count;
        if (count == 0)
        {
            return UnavailableEndpoint("unavailable_insufficient_samples", "The matched support has no observations.", reference.Unit);
        }

        int last = count - 1;
        double referenceValue = reference.Values[last];
        double estimateValue = reconstruction.Values[last];
        double signedError = estimateValue - referenceValue;
        EnsureFinite([signedError], "endpoint error");
        Fd5DynamicMetricValue signed = Available(signedError, signedError, 1, reference.Unit);
        Fd5DynamicMetricValue absolute = Available(Math.Abs(signedError), Math.Abs(signedError), 1, reference.Unit);
        if (count < 2)
        {
            return new("available_value_only", "At least two matched observations are required for endpoint slope.",
                reference.AbsoluteObservationCoordinates[last], reference.LocalSampleCoordinates[last],
                reconstruction.LocalSampleCoordinates[last], referenceValue, estimateValue, signed, absolute,
                null, null,
                Unavailable("unavailable_insufficient_samples", "At least two matched observations are required.", FirstDifferenceUnit(reference.Unit)),
                Unavailable("unavailable_insufficient_samples", "At least two matched observations are required.", FirstDifferenceUnit(reference.Unit)),
                Unavailable("unavailable_insufficient_samples", "At least two matched observations are required.", "fraction"));
        }

        double referenceSlope = reference.Values[last] - reference.Values[last - 1];
        double estimateSlope = reconstruction.Values[last] - reconstruction.Values[last - 1];
        double slopeError = estimateSlope - referenceSlope;
        EnsureFinite([referenceSlope, estimateSlope, slopeError], "endpoint slope");
        double threshold = FlatThreshold(reference.Values, reconstruction.Values);
        Fd5Direction targetDirection = Classify(referenceSlope, threshold);
        Fd5Direction estimateDirection = Classify(estimateSlope, threshold);
        Fd5DirectionConfusion confusion = Confusion([targetDirection], [estimateDirection]);
        bool bothNonFlat = targetDirection != Fd5Direction.Flat && estimateDirection != Fd5Direction.Flat;
        Fd5DynamicMetricValue agreement = bothNonFlat
            ? Available(targetDirection == estimateDirection ? 1 : 0, targetDirection == estimateDirection ? 1 : 0, 1, "fraction")
            : Unavailable("unavailable_insufficient_samples", "Endpoint direction agreement requires two non-flat endpoint slopes.", "fraction");
        return new("available", null, reference.AbsoluteObservationCoordinates[last], reference.LocalSampleCoordinates[last],
            reconstruction.LocalSampleCoordinates[last], referenceValue, estimateValue, signed, absolute,
            referenceSlope, estimateSlope,
            Available(slopeError, slopeError, 1, FirstDifferenceUnit(reference.Unit)),
            Available(Math.Abs(slopeError), Math.Abs(slopeError), 1, FirstDifferenceUnit(reference.Unit)),
            agreement);
    }

    private static IReadOnlyList<Fd5TurningPoint> DetectTurningPoints(
        Fd5DynamicSeries series,
        double threshold,
        out string status)
    {
        double[] differences = Difference(series.Values, secondDifference: false);
        Fd5Direction[] directions = differences.Select(value => Classify(value, threshold)).ToArray();
        List<int> nonFlatIndices = [];
        for (int index = 0; index < directions.Length; index++)
        {
            if (directions[index] != Fd5Direction.Flat)
            {
                nonFlatIndices.Add(index);
            }
        }

        List<Fd5TurningPoint> points = [];
        for (int index = 1; index < nonFlatIndices.Count; index++)
        {
            int previousIndex = nonFlatIndices[index - 1];
            int currentIndex = nonFlatIndices[index];
            Fd5Direction previous = directions[previousIndex];
            Fd5Direction current = directions[currentIndex];
            if (previous == current)
            {
                continue;
            }

            double absoluteCoordinate;
            double localCoordinate;
            if (currentIndex - previousIndex > 1)
            {
                absoluteCoordinate = Midpoint(series.AbsoluteObservationCoordinates[previousIndex + 1],
                    series.AbsoluteObservationCoordinates[currentIndex]);
                localCoordinate = Midpoint(series.LocalSampleCoordinates[previousIndex + 1],
                    series.LocalSampleCoordinates[currentIndex]);
            }
            else
            {
                absoluteCoordinate = series.AbsoluteObservationCoordinates[previousIndex + 1];
                localCoordinate = series.LocalSampleCoordinates[previousIndex + 1];
            }

            points.Add(new(previous == Fd5Direction.Up ? Fd5TurningPolarity.Peak : Fd5TurningPolarity.Trough,
                absoluteCoordinate, localCoordinate));
        }

        status = points.Count > 0
            ? "available"
            : nonFlatIndices.Count == 0 ? "flat_no_turning_points" : "available_no_turning_points";
        return points.AsReadOnly();
    }

    private sealed record IndexedMatch(int ReferenceIndex, int ReconstructedIndex);
    private sealed record MatchPlan(IReadOnlyList<IndexedMatch> Pairs, double TotalAbsoluteDisplacement);

    private static MatchPlan MatchTurningPoints(IReadOnlyList<Fd5TurningPoint> reference, IReadOnlyList<Fd5TurningPoint> reconstruction)
    {
        MatchPlan empty = new(Array.Empty<IndexedMatch>(), 0);
        MatchPlan[,] plans = new MatchPlan[reference.Count + 1, reconstruction.Count + 1];
        for (int referenceIndex = reference.Count; referenceIndex >= 0; referenceIndex--)
        {
            for (int reconstructionIndex = reconstruction.Count; reconstructionIndex >= 0; reconstructionIndex--)
            {
                if (referenceIndex == reference.Count && reconstructionIndex == reconstruction.Count)
                {
                    plans[referenceIndex, reconstructionIndex] = empty;
                    continue;
                }

                MatchPlan? best = null;
                if (referenceIndex < reference.Count)
                {
                    best = plans[referenceIndex + 1, reconstructionIndex];
                }

                if (reconstructionIndex < reconstruction.Count)
                {
                    best = Better(best, plans[referenceIndex, reconstructionIndex + 1], reference, reconstruction);
                }

                if (referenceIndex < reference.Count && reconstructionIndex < reconstruction.Count)
                {
                    Fd5TurningPoint target = reference[referenceIndex];
                    Fd5TurningPoint estimate = reconstruction[reconstructionIndex];
                    double displacement = Math.Abs(estimate.AbsoluteObservationCoordinate - target.AbsoluteObservationCoordinate);
                    if (target.Polarity == estimate.Polarity && displacement <= MaximumTurningPointDisplacement)
                    {
                        MatchPlan tail = plans[referenceIndex + 1, reconstructionIndex + 1];
                        IndexedMatch[] pairs = new IndexedMatch[tail.Pairs.Count + 1];
                        pairs[0] = new(referenceIndex, reconstructionIndex);
                        for (int index = 0; index < tail.Pairs.Count; index++)
                        {
                            pairs[index + 1] = tail.Pairs[index];
                        }

                        MatchPlan candidate = new(pairs, tail.TotalAbsoluteDisplacement + displacement);
                        best = Better(best, candidate, reference, reconstruction);
                    }
                }

                plans[referenceIndex, reconstructionIndex] = best ?? empty;
            }
        }

        return plans[0, 0];
    }

    private static MatchPlan Better(
        MatchPlan? first,
        MatchPlan second,
        IReadOnlyList<Fd5TurningPoint> reference,
        IReadOnlyList<Fd5TurningPoint> reconstruction)
    {
        if (first is null || second.Pairs.Count > first.Pairs.Count
            || (second.Pairs.Count == first.Pairs.Count && second.TotalAbsoluteDisplacement < first.TotalAbsoluteDisplacement)
            || (second.Pairs.Count == first.Pairs.Count
                && second.TotalAbsoluteDisplacement == first.TotalAbsoluteDisplacement
                && ComparePairs(second.Pairs, first.Pairs, reference, reconstruction) < 0))
        {
            return second;
        }

        return first;
    }

    private static int ComparePairs(
        IReadOnlyList<IndexedMatch> first,
        IReadOnlyList<IndexedMatch> second,
        IReadOnlyList<Fd5TurningPoint> reference,
        IReadOnlyList<Fd5TurningPoint> reconstruction)
    {
        for (int index = 0; index < Math.Min(first.Count, second.Count); index++)
        {
            Fd5TurningPoint firstTarget = reference[first[index].ReferenceIndex];
            Fd5TurningPoint secondTarget = reference[second[index].ReferenceIndex];
            int targetComparison = firstTarget.AbsoluteObservationCoordinate.CompareTo(secondTarget.AbsoluteObservationCoordinate);
            if (targetComparison != 0)
            {
                return targetComparison;
            }

            int estimateComparison = reconstruction[first[index].ReconstructedIndex].AbsoluteObservationCoordinate
                .CompareTo(reconstruction[second[index].ReconstructedIndex].AbsoluteObservationCoordinate);
            if (estimateComparison != 0)
            {
                return estimateComparison;
            }
        }

        return first.Count.CompareTo(second.Count);
    }

    private static double[] Difference(IReadOnlyList<double> values, bool secondDifference)
    {
        int firstIndex = secondDifference ? 2 : 1;
        double[] result = new double[Math.Max(0, values.Count - firstIndex)];
        for (int index = firstIndex; index < values.Count; index++)
        {
            result[index - firstIndex] = secondDifference
                ? values[index] - (2 * values[index - 1]) + values[index - 2]
                : values[index] - values[index - 1];
        }

        EnsureFinite(result, secondDifference ? "second differences" : "first differences");
        return result;
    }

    private static double FlatThreshold(IReadOnlyList<double> first, IReadOnlyList<double> second) =>
        64 * Epsilon * Math.Max(1, Math.Max(MaximumAbsolute(first), MaximumAbsolute(second)));

    private static double FlatThreshold(double[] first, double[] second) =>
        64 * Epsilon * Math.Max(1, Math.Max(MaximumAbsolute(first), MaximumAbsolute(second)));

    private static double MaximumAbsolute(IReadOnlyList<double> values) => values.Count == 0 ? 0 : values.Max(Math.Abs);

    private static Fd5Direction Classify(double value, double threshold) => value > threshold
        ? Fd5Direction.Up
        : value < -threshold ? Fd5Direction.Down : Fd5Direction.Flat;

    private static Fd5DirectionDistribution Distribution(IEnumerable<Fd5Direction> values)
    {
        Fd5Direction[] items = values.ToArray();
        return new(items.Count(value => value == Fd5Direction.Down), items.Count(value => value == Fd5Direction.Flat),
            items.Count(value => value == Fd5Direction.Up));
    }

    private static Fd5DirectionConfusion Confusion(IReadOnlyList<Fd5Direction> reference, IReadOnlyList<Fd5Direction> reconstruction)
    {
        int Count(Fd5Direction target, Fd5Direction estimate) => reference.Zip(reconstruction)
            .Count(pair => pair.First == target && pair.Second == estimate);
        return new(Count(Fd5Direction.Down, Fd5Direction.Down), Count(Fd5Direction.Down, Fd5Direction.Flat), Count(Fd5Direction.Down, Fd5Direction.Up),
            Count(Fd5Direction.Flat, Fd5Direction.Down), Count(Fd5Direction.Flat, Fd5Direction.Flat), Count(Fd5Direction.Flat, Fd5Direction.Up),
            Count(Fd5Direction.Up, Fd5Direction.Down), Count(Fd5Direction.Up, Fd5Direction.Flat), Count(Fd5Direction.Up, Fd5Direction.Up),
            reference.Count);
    }

    private static Fd5DifferenceFidelity UnavailableDifference(string order, string status, string? reason, string unit, double threshold)
    {
        Fd5DynamicMetricValue unavailable = Unavailable(status, reason, unit);
        Fd5DynamicMetricValue noDirection = Unavailable(status, reason, "fraction");
        return new(order, status, reason, threshold, 0, 0, unit, unavailable, unavailable, unavailable,
            new(0, 0, 0), new(0, 0, 0), new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0), noDirection, 0, 0, 0,
            Array.Empty<long>());
    }

    private static Fd5TurningPointFidelity UnavailableTurningPoints(string status, string? reason, double threshold = 0)
    {
        Fd5DynamicMetricValue unavailableDisplacement = Unavailable(status, reason, "observation");
        Fd5DynamicMetricValue unavailableFraction = Unavailable(status, reason, "fraction");
        return new(status, reason, status, status, threshold, MaximumTurningPointDisplacement, 0, 0, 0, 0, 0, 0, 0,
            Array.Empty<Fd5TurningPointMatch>(), Array.Empty<Fd5TurningPoint>(), Array.Empty<Fd5TurningPoint>(),
            unavailableDisplacement, unavailableDisplacement, unavailableFraction, unavailableFraction);
    }

    private static Fd5EndpointFidelity UnavailableEndpoint(string status, string? reason, string unit)
    {
        Fd5DynamicMetricValue value = Unavailable(status, reason, unit);
        Fd5DynamicMetricValue slope = Unavailable(status, reason, FirstDifferenceUnit(unit));
        Fd5DynamicMetricValue direction = Unavailable(status, reason, "fraction");
        return new(status, reason, null, null, null, null, null, value, value, null, null, slope, slope, direction);
    }

    private static Fd5DynamicMetricValue Available(double value, double numerator, int denominator, string unit) =>
        new(value, numerator, denominator, unit, "available", null);

    private static Fd5DynamicMetricValue Unavailable(string status, string? reason, string unit) =>
        new(null, null, 0, unit, status, reason);

    private static Fd5MetricSensitivity Sensitivity(Fd5DynamicMetricValue first, Fd5DynamicMetricValue second)
    {
        if (first.AvailabilityStatus != "available" || second.AvailabilityStatus != "available"
            || first.Value is not double firstValue || second.Value is not double secondValue)
        {
            string status = first.AvailabilityStatus != "available" ? first.AvailabilityStatus : second.AvailabilityStatus;
            string reason = "Both window supports must provide an available metric.";
            return new(Unavailable(status, reason, first.Unit), Unavailable(status, reason, first.Unit), Unavailable(status, reason, "fraction"));
        }

        double difference = secondValue - firstValue;
        double absolute = Math.Abs(difference);
        Fd5DynamicMetricValue signedMetric = Available(difference, difference, 1, first.Unit);
        Fd5DynamicMetricValue absoluteMetric = Available(absolute, absolute, 1, first.Unit);
        Fd5DynamicMetricValue relative = firstValue == 0
            ? Unavailable("unavailable_zero_denominator", "Relative sensitivity is undefined when the first metric is zero.", "fraction")
            : Available(absolute / Math.Abs(firstValue), absolute, 1, "fraction");
        return new(signedMetric, absoluteMetric, relative);
    }

    private static Fd5DynamicSeries Project(Fd5DynamicSeries series, IReadOnlyList<long> coordinates, string supportId)
    {
        Dictionary<long, int> indices = series.AbsoluteObservationCoordinates
            .Select((coordinate, index) => (coordinate, index))
            .ToDictionary(item => item.coordinate, item => item.index);
        int[] positions = coordinates.Select(coordinate => indices[coordinate]).ToArray();
        return new(series.RepresentationId, series.DomainId, supportId, series.Unit,
            positions.Select(index => series.Values[index]).ToArray(),
            coordinates.ToArray(), positions.Select(index => series.LocalSampleCoordinates[index]).ToArray());
    }

    private static int[] LocalCoordinates(Fd5DynamicSeries series, IReadOnlyList<long> coordinates)
    {
        Dictionary<long, int> indices = series.AbsoluteObservationCoordinates
            .Select((coordinate, index) => (coordinate, index))
            .ToDictionary(item => item.coordinate, item => item.index);
        return coordinates.Select(coordinate => series.LocalSampleCoordinates[indices[coordinate]]).ToArray();
    }

    private static string SupportRelationship(IReadOnlyList<long> first, IReadOnlyList<long> second)
    {
        if (first.SequenceEqual(second))
        {
            return "same_support";
        }

        bool firstWithinSecond = first.Count > 0 && second.Count > 0
            && first[0] >= second[0] && first[first.Count - 1] <= second[second.Count - 1];
        bool secondWithinFirst = first.Count > 0 && second.Count > 0
            && second[0] >= first[0] && second[second.Count - 1] <= first[first.Count - 1];
        if (firstWithinSecond || secondWithinFirst)
        {
            return "nested";
        }

        return first.Intersect(second).Any() ? "overlapping" : "disjoint";
    }

    private static bool SameSupport(Fd5DynamicSeries first, Fd5DynamicSeries second) =>
        first.SupportId == second.SupportId
        && first.AbsoluteObservationCoordinates.SequenceEqual(second.AbsoluteObservationCoordinates)
        && first.LocalSampleCoordinates.SequenceEqual(second.LocalSampleCoordinates);

    private static string CoordinateKey(IReadOnlyList<long> coordinates) => coordinates.Count == 0
        ? "EMPTY"
        : string.Create(CultureInfo.InvariantCulture, $"{coordinates[0]}-{coordinates[^1]}-{coordinates.Count}");

    private static double Midpoint(double first, double last) => first + ((last - first) / 2);

    private static string FirstDifferenceUnit(string unit) => $"{unit}/observation";
    private static string SecondDifferenceUnit(string unit) => $"{unit}/observation^2";

    private static void ValidateSeries(Fd5DynamicSeries series, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(series, parameterName);
        ArgumentException.ThrowIfNullOrWhiteSpace(series.RepresentationId, parameterName);
        ArgumentException.ThrowIfNullOrWhiteSpace(series.DomainId, parameterName);
        ArgumentException.ThrowIfNullOrWhiteSpace(series.SupportId, parameterName);
        ArgumentException.ThrowIfNullOrWhiteSpace(series.Unit, parameterName);
        ArgumentNullException.ThrowIfNull(series.Values, parameterName);
        ArgumentNullException.ThrowIfNull(series.AbsoluteObservationCoordinates, parameterName);
        ArgumentNullException.ThrowIfNull(series.LocalSampleCoordinates, parameterName);
        if (series.Values.Count != series.AbsoluteObservationCoordinates.Count
            || series.Values.Count != series.LocalSampleCoordinates.Count)
        {
            throw new ArgumentException("Values and both coordinate maps must have equal lengths.", parameterName);
        }

        EnsureFinite(series.Values, "series values");
        for (int index = 0; index < series.Values.Count; index++)
        {
            if (index > 0 && (series.AbsoluteObservationCoordinates[index] != series.AbsoluteObservationCoordinates[index - 1] + 1
                || series.LocalSampleCoordinates[index] != series.LocalSampleCoordinates[index - 1] + 1))
            {
                throw new ArgumentException("A series must be contiguous in both absolute and local observation coordinates.", parameterName);
            }
        }
    }

    private static void EnsureFinite(IEnumerable<double> values, string description)
    {
        if (values.Any(value => !double.IsFinite(value)))
        {
            throw new ArithmeticException($"FD5 dynamic analysis produced a non-finite value in {description}.");
        }
    }
}

public static class Fd5DynamicFidelityStudy
{
    public static Fd5WindowSensitivityComparison CompareExistingOutputs(
        Fd5DynamicMethodOutput first,
        Fd5DynamicMethodOutput second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (first.MethodId != second.MethodId || first.TargetId != second.TargetId
            || first.TargetRepresentationId != second.TargetRepresentationId
            || first.OutputDomainId != second.OutputDomainId)
        {
            throw new ArgumentException("Window sensitivity requires the same reconstruction method and target domain.");
        }

        return Fd5DynamicFidelityAnalyzer.CompareWindowSensitivity(
            first.Target, first.Reconstruction, second.Target, second.Reconstruction);
    }

    public static IReadOnlyList<Fd5DynamicMethodOutput> ExecuteG7EndpointShift()
    {
        List<Fd5DynamicMethodOutput> outputs = [];
        foreach (Fd5DynamicWindowConfiguration configuration in Fd5DynamicFidelityInventory.G7Configurations)
        {
            double[] observations = Enumerable.Range(configuration.AbsoluteObservationStart,
                configuration.AbsoluteObservationEnd - configuration.AbsoluteObservationStart + 1)
                .Select(coordinate => Fd5Study.Evaluate(configuration.FixtureId, coordinate))
                .ToArray();
            double[] window = CreateWindow(observations.Length, configuration.WindowId);
            double[] weighted = observations.Select((value, index) => value * window[index]).ToArray();
            Complex[] spectrum = Fd5SelectionStudy.EstimateWindowedResidualSpectrum(
                observations, configuration.WindowId, configuration.ConfigurationId);
            Fd5SelectionResult selection = Fd5SelectionEngine.SelectAll(configuration.FixtureId, weighted, spectrum);

            foreach (Fd5HarmonicOutput output in Fd5DynamicFidelityInventory.G7Outputs
                .Where(item => item.ConfigurationId == configuration.ConfigurationId))
            {
                Complex[] reconstructed = output.MethodId switch
                {
                    "RM1" => Fd5Study.DirectIdft(spectrum),
                    "RM2" => Fd5SelectionEngine.Reconstruct(spectrum,
                        selection.Components.Where(component => component.IsSelected)
                            .Select(component => component.PositiveBinIndex).ToHashSet()),
                    _ => throw new InvalidOperationException($"Unsupported G7 reconstruction method {output.MethodId}."),
                };
                string targetId = output.TargetId switch
                {
                    "RT1" => "W",
                    "RT2" => "R",
                    _ => throw new InvalidOperationException($"Unsupported G7 target {output.TargetId}."),
                };
                double[] targetValues = output.TargetId == "RT1" ? weighted : observations;
                double[] reconstructedValues = reconstructed.Select(value => value.Real).ToArray();
                Fd5DynamicSeries target = Fd5DynamicSeries.Create(targetId, targetId,
                    $"A09-absolute-{configuration.AbsoluteObservationStart}-{configuration.AbsoluteObservationEnd}",
                    Fd5Study.SignalUnit, targetValues, configuration.AbsoluteObservationStart);
                Fd5DynamicSeries estimate = Fd5DynamicSeries.Create(output.OutputId, targetId, target.SupportId,
                    Fd5Study.SignalUnit, reconstructedValues, configuration.AbsoluteObservationStart);
                outputs.Add(new(output.OutputId, configuration.ConfigurationId, output.MethodId, output.TargetId,
                    targetId, targetId, target, estimate, Fd5DynamicFidelityAnalyzer.Analyze(target, estimate)));
            }
        }

        if (outputs.Count != 3 || outputs.Select(output => output.OutputId).Distinct(StringComparer.Ordinal).Count() != 3)
        {
            throw new InvalidOperationException("FD5.4 G7 output matrix did not reconcile to the three approved method/target outputs.");
        }

        return outputs.AsReadOnly();
    }

    private static double[] CreateWindow(int length, string windowId) => windowId switch
    {
        "RECT" => Enumerable.Repeat(1d, length).ToArray(),
        "PER-HANN" => Enumerable.Range(0, length)
            .Select(index => 0.5 * (1 - Math.Cos((2 * Math.PI * index) / length))).ToArray(),
        _ => throw new ArgumentOutOfRangeException(nameof(windowId), windowId, "Unknown G7 periodic window."),
    };
}
