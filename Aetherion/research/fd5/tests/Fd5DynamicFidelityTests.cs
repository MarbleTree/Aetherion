using Aetherion.FD5.Runner;

namespace Aetherion.FD5.Tests;

public sealed class Fd5DynamicFidelityTests
{
    [Fact]
    public void IdenticalAndConstantSeriesHaveZeroErrorsAndExplicitFlatAgreement()
    {
        double[] values = [3, 3, 3, 3, 3];
        Fd5DynamicFidelityAnalysis analysis = Analyze(values, values);

        Assert.Equal(0, analysis.FirstDifferences.Mae.Value);
        Assert.Equal(0, analysis.FirstDifferences.Rmse.Value);
        Assert.Equal(0, analysis.FirstDifferences.MaximumAbsoluteError.Value);
        Assert.Equal(4, analysis.FirstDifferences.ValidComparisonCount);
        Assert.Equal(4, analysis.FirstDifferences.FlatFlatConcordanceCount);
        Assert.Equal(4, analysis.FirstDifferences.DirectionConfusion.FlatFlat);
        Assert.Null(analysis.FirstDifferences.DirectionAgreement.Value);
        Assert.Equal("flat_no_turning_points", analysis.TurningPoints.AvailabilityStatus);
        Assert.Equal(0, analysis.Endpoint.AbsoluteEndpointError.Value);
        Assert.Equal("unavailable_insufficient_samples", analysis.Endpoint.EndpointDirectionAgreement.AvailabilityStatus);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void LinearSeriesHaveConstantFirstDifferenceAndFlatCurvature(double slope)
    {
        double[] values = Enumerable.Range(0, 6).Select(index => 2 + slope * index).ToArray();
        Fd5DynamicFidelityAnalysis analysis = Analyze(values, values);

        Assert.Equal(0, analysis.FirstDifferences.Mae.Value);
        Assert.Equal(5, analysis.FirstDifferences.ValidComparisonCount);
        Assert.Equal(slope > 0 ? 5 : 0, analysis.FirstDifferences.ReferenceDirections.Up);
        Assert.Equal(slope < 0 ? 5 : 0, analysis.FirstDifferences.ReferenceDirections.Down);
        Assert.Equal(0, analysis.SecondDifferences.Mae.Value);
        Assert.Equal(4, analysis.SecondDifferences.ValidComparisonCount);
        Assert.Equal(4, analysis.SecondDifferences.FlatFlatConcordanceCount);
        Assert.Equal(slope, analysis.Endpoint.FinalReferenceFirstDifference);
    }

    [Fact]
    public void QuadraticSeriesHaveKnownSecondDifferenceAndAmplitudeScalingKeepsDirectionSeparateFromError()
    {
        double[] quadratic = Enumerable.Range(0, 7).Select(index => (double)(index * index)).ToArray();
        Assert.All(Difference(quadratic, second: true), value => Assert.Equal(2, value, 12));
        Fd5DynamicFidelityAnalysis identical = Analyze(quadratic, quadratic);
        Assert.Equal(64 * Fd5DynamicFidelityAnalyzer.Epsilon * 11, identical.SecondDifferences.FlatThreshold);

        double[] scaled = quadratic.Select(value => 2 * value).ToArray();
        Fd5DynamicFidelityAnalysis scaledAnalysis = Analyze(quadratic, scaled);
        Assert.Equal(1, scaledAnalysis.FirstDifferences.DirectionAgreement.Value);
        Assert.Equal(1, scaledAnalysis.SecondDifferences.DirectionAgreement.Value);
        Assert.Equal(72, scaledAnalysis.Endpoint.FinalReconstructedValue);
        Assert.Equal(22, scaledAnalysis.Endpoint.FinalReconstructedFirstDifference);
    }

    [Fact]
    public void DifferenceDirectionsUseFrozenFlatThresholdAndConfusionDenominator()
    {
        double threshold = 64 * Fd5DynamicFidelityAnalyzer.Epsilon;
        Fd5DynamicFidelityAnalysis analysis = Analyze([0, threshold / 4, 1, 0], [0, 0, 1, 1]);

        Assert.Equal(64 * Fd5DynamicFidelityAnalyzer.Epsilon, analysis.FirstDifferences.FlatThreshold);
        Assert.Equal(3, analysis.FirstDifferences.DirectionConfusion.DenominatorCount);
        Assert.Equal(1, analysis.FirstDifferences.ReferenceDirections.Flat);
        Assert.Equal(2, analysis.FirstDifferences.ReconstructedDirections.Flat);
        Assert.Equal(1, analysis.FirstDifferences.FlatFlatConcordanceCount);
        Assert.Equal(0, analysis.FirstDifferences.ReferenceOnlyFlatCount);
        Assert.Equal(1, analysis.FirstDifferences.ReconstructedOnlyFlatCount);
        Assert.Equal(1, analysis.FirstDifferences.DirectionAgreement.DenominatorCount);
    }

    [Fact]
    public void PeriodicTurningPointsMatchWithSignedAndAbsoluteDisplacement()
    {
        double[] reference = [0, 1, 0, -1, 0, 1, 0, -1, 0, 1];
        double[] shifted = [0, 0, 1, 0, -1, 0, 1, 0, -1, 0];
        Fd5DynamicFidelityAnalysis analysis = Analyze(reference, shifted);

        Assert.Equal(4, analysis.TurningPoints.ReferencePeakCount + analysis.TurningPoints.ReferenceTroughCount);
        Assert.Equal(4, analysis.TurningPoints.MatchedCount);
        Assert.Equal(0, analysis.TurningPoints.MissedCount);
        Assert.Equal(0, analysis.TurningPoints.ExtraCount);
        Assert.All(analysis.TurningPoints.Matches, match => Assert.Equal(1, match.SignedTimingDisplacement));
        Assert.Equal(1, analysis.TurningPoints.MeanSignedTimingDisplacement.Value);
        Assert.Equal(1, analysis.TurningPoints.MeanAbsoluteTimingDisplacement.Value);
        Assert.Equal(1, analysis.TurningPoints.Precision.Value);
        Assert.Equal(1, analysis.TurningPoints.Recall.Value);
    }

    [Fact]
    public void FlatRunProducesSingleMidpointTurningPointAndMonotoneHasNone()
    {
        Fd5DynamicSeries plateau = Series([0, 1, 1, 1, 0]);
        Fd5DynamicSeries same = Series([0, 1, 1, 1, 0]);
        Fd5DynamicFidelityAnalysis plateauAnalysis = Fd5DynamicFidelityAnalyzer.Analyze(plateau, same);
        Fd5DynamicFidelityAnalysis monotone = Analyze([0, 1, 2, 3], [0, 1, 2, 3]);

        Fd5TurningPoint point = Assert.Single(plateauAnalysis.TurningPoints.Matches).Reference;
        Assert.Equal(Fd5TurningPolarity.Peak, point.Polarity);
        Assert.Equal(2.5, point.AbsoluteObservationCoordinate);
        Assert.Equal(2.5, point.LocalSampleCoordinate);
        Assert.Equal("available_no_turning_points", monotone.TurningPoints.ReferenceDetectionStatus);
        Assert.Equal("unavailable_no_reference_turning_points", monotone.TurningPoints.AvailabilityStatus);
        Assert.Null(monotone.TurningPoints.Recall.Value);
        Assert.Equal("unavailable_zero_denominator", monotone.TurningPoints.Recall.AvailabilityStatus);
    }

    [Fact]
    public void MissingAndExtraTurningPointsRemainExplicitAndAreNotMatchedAcrossPolarity()
    {
        Fd5DynamicFidelityAnalysis missing = Analyze([0, 1, 0, -1, 0], [0, 1, 2, 3, 4]);
        Fd5DynamicFidelityAnalysis extra = Analyze([0, 1, 2, 3, 4], [0, 1, 0, 1, 0]);

        Assert.Equal(2, missing.TurningPoints.MissedCount);
        Assert.Equal(0, missing.TurningPoints.MatchedCount);
        Assert.Equal(3, extra.TurningPoints.ExtraCount);
        Assert.Equal(0, extra.TurningPoints.MatchedCount);
        Assert.Equal("unavailable_insufficient_samples", missing.TurningPoints.MeanAbsoluteTimingDisplacement.AvailabilityStatus);
    }

    [Fact]
    public void InsufficientAndMismatchedSupportRemainUnavailableWithoutFabricatedDifferences()
    {
        Fd5DynamicFidelityAnalysis insufficient = Analyze([2], [3]);
        Assert.Equal("unavailable_insufficient_samples", insufficient.FirstDifferences.AvailabilityStatus);
        Assert.Equal(0, insufficient.FirstDifferences.DenominatorCount);
        Assert.Equal("unavailable_insufficient_samples", insufficient.SecondDifferences.AvailabilityStatus);
        Assert.Equal("available_value_only", insufficient.Endpoint.AvailabilityStatus);
        Assert.Null(insufficient.Endpoint.SignedEndpointSlopeError.Value);
        Assert.Equal(1, insufficient.Endpoint.SignedEndpointError.Value);

        Fd5DynamicFidelityAnalysis mismatch = Fd5DynamicFidelityAnalyzer.Analyze(
            Series([1, 2, 3], absoluteOrigin: 0), Series([1, 2, 3], absoluteOrigin: 1));
        Assert.Equal("unavailable_incompatible_support", mismatch.FirstDifferences.AvailabilityStatus);
        Assert.Equal("unavailable_incompatible_support", mismatch.Endpoint.AvailabilityStatus);
    }

    [Fact]
    public void Rt4OriginalComparisonRemainsDistinctFromRepresentationDomainFidelity()
    {
        Fd5DynamicSeries original = new("P", "P", "support", "unit", [1, 2, 3], [0, 1, 2], [0, 1, 2]);
        Fd5DynamicSeries reconstruction = new("OUT", "R", "support", "unit", [1, 2, 4], [0, 1, 2], [0, 1, 2]);

        Fd5DynamicFidelityAnalysis strict = Fd5DynamicFidelityAnalyzer.Analyze(original, reconstruction);
        Fd5DynamicFidelityAnalysis rt4 = Fd5DynamicFidelityAnalyzer.AnalyzeRt4OriginalDiscrepancy(original, reconstruction);

        Assert.Equal("unavailable_incompatible_domain", strict.FirstDifferences.AvailabilityStatus);
        Assert.Equal("RT4_ORIGINAL_DISCREPANCY", rt4.ComparisonId);
        Assert.Equal("P", rt4.ReferenceDomainId);
        Assert.Equal("R", rt4.ReconstructedDomainId);
        Assert.Equal(1d, rt4.Endpoint.SignedEndpointError.Value);
    }

    [Fact]
    public void NestedWindowSensitivityReportsFullAndCommonPrefixComparisons()
    {
        double[] shortTarget = Enumerable.Range(0, 64).Select(index => (double)index).ToArray();
        double[] longTarget = Enumerable.Range(0, 128).Select(index => (double)index).ToArray();
        double[] shortEstimate = shortTarget.ToArray();
        double[] longEstimate = longTarget.Select((value, index) => value + (index >= 64 ? 1 : 0)).ToArray();
        Fd5WindowSensitivityComparison comparison = Fd5DynamicFidelityAnalyzer.CompareWindowSensitivity(
            Series(shortTarget, "A09"), Series(shortEstimate, "A09"),
            Series(longTarget, "A09b"), Series(longEstimate, "A09b"));

        Assert.Equal("nested", comparison.SupportRelationship);
        Assert.Equal(64, comparison.OverlapAbsoluteObservationCoordinates.Count);
        Assert.Equal(0, comparison.FirstWindowLocalSampleCoordinates[0]);
        Assert.Equal(0, comparison.SecondWindowLocalSampleCoordinates[0]);
        Assert.Equal(1d / 127, comparison.FullFirstDifferenceMae.AbsoluteDifference.Value);
        Assert.Equal(1d / 127, comparison.FullFirstDifferenceMae.SignedDifference.Value);
        Assert.Equal(0, comparison.OverlapFirstDifferenceMae.AbsoluteDifference.Value);
        Assert.Equal(0d, comparison.OverlapSecondDifferenceMae.AbsoluteDifference.Value);
    }

    [Fact]
    public void ShiftedG7SupportRetainsAbsoluteAndLocalCoordinatesAndExactThreeOutputMatrix()
    {
        Assert.Equal(new[] { "AC/G7/A09/RECT/CS0", "AC/G7/A09/PER-HANN/CS0" },
            Fd5DynamicFidelityInventory.G7Configurations.Select(configuration => configuration.ConfigurationId));
        Assert.Equal(new[] { "RM1/RT1", "RM2/RT2", "RM1/RT1" },
            Fd5DynamicFidelityInventory.G7Outputs.Select(output => $"{output.MethodId}/{output.TargetId}"));

        IReadOnlyList<Fd5DynamicMethodOutput> outputs = Fd5DynamicFidelityStudy.ExecuteG7EndpointShift();
        Assert.Equal(3, outputs.Count);
        Assert.All(outputs, output =>
        {
            Assert.Equal(1L, output.Target.AbsoluteObservationCoordinates[0]);
            Assert.Equal(64L, output.Target.AbsoluteObservationCoordinates[^1]);
            Assert.Equal(0, output.Target.LocalSampleCoordinates[0]);
            Assert.Equal(63, output.Reconstruction.LocalSampleCoordinates[^1]);
            Assert.Equal("available", output.DynamicFidelity.Endpoint.AvailabilityStatus);
            Assert.Equal("available", output.DynamicFidelity.FirstDifferences.AvailabilityStatus);
        });

        double[] nativeA09 = Enumerable.Range(0, 64).Select(index => Fd5Study.Evaluate("A09", index)).ToArray();
        Fd5DynamicSeries nativeTarget = Fd5DynamicSeries.Create("W", "W", "A09-native", Fd5Study.SignalUnit,
            nativeA09, absoluteObservationOrigin: 0);
        Fd5DynamicMethodOutput nativeOutput = new("OUT/AC/G0/A09/RM1/RT1", "AC/G0/A09/CS0", "RM1", "RT1",
            "W", "W", nativeTarget, nativeTarget, Fd5DynamicFidelityAnalyzer.Analyze(nativeTarget, nativeTarget));
        Fd5WindowSensitivityComparison shifted = Fd5DynamicFidelityStudy.CompareExistingOutputs(nativeOutput, outputs[0]);
        Assert.Equal("overlapping", shifted.SupportRelationship);
        Assert.Equal(63, shifted.OverlapAbsoluteObservationCoordinates.Count);
        Assert.Equal(1, shifted.FirstWindowLocalSampleCoordinates[0]);
        Assert.Equal(0, shifted.SecondWindowLocalSampleCoordinates[0]);
        Assert.Equal(1L, shifted.OverlapAbsoluteObservationCoordinates[0]);
        Assert.Equal(63L, shifted.OverlapAbsoluteObservationCoordinates[^1]);
    }

    [Fact]
    public void InvalidCoordinatesAndNonFiniteInputsFailExplicitly()
    {
        Fd5DynamicSeries gapped = new("P", "R", "support", "unit", [0, 1, 2], [0, 1, 3], [0, 1, 2]);
        Assert.Throws<ArgumentException>(() => Fd5DynamicFidelityAnalyzer.Analyze(gapped, gapped));
        Assert.Throws<ArithmeticException>(() => Analyze([0, double.NaN], [0, 1]));
    }

    private static Fd5DynamicFidelityAnalysis Analyze(IReadOnlyList<double> reference, IReadOnlyList<double> reconstruction) =>
        Fd5DynamicFidelityAnalyzer.Analyze(Series(reference), Series(reconstruction));

    private static Fd5DynamicSeries Series(
        IReadOnlyList<double> values,
        string support = "support",
        long absoluteOrigin = 0,
        int localOrigin = 0) =>
        Fd5DynamicSeries.Create("P", "R", support, "unit", values, absoluteOrigin, localOrigin);

    private static double[] Difference(IReadOnlyList<double> values, bool second)
    {
        int start = second ? 2 : 1;
        return Enumerable.Range(start, Math.Max(0, values.Count - start))
            .Select(index => second
                ? values[index] - (2 * values[index - 1]) + values[index - 2]
                : values[index] - values[index - 1])
            .ToArray();
    }
}
