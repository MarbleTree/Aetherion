using TensorSpace.Core.Data;
using TensorSpace.Core.Diagnostics;
using TensorSpace.Core.Execution;
using TensorSpace.SignalProcessing.Analysis;
using TensorSpace.SignalProcessing.Analysis.FitQuality;
using TensorSpace.SignalProcessing.Harmonic;

namespace Aetherion.UnitTests;

public sealed class TensorSpaceT26HarmonicDiagnosticsIntegrationTests
{
    private const double MachineEpsilon = 2.2204460492503131e-16;

    [Fact]
    public void Attempt_PublishesFullArrayDiagnosticsForTheExactSourceAndReconcilesThem()
    {
        const int sampleCount = 128;
        double[] frequencies = [7d / sampleCount, 19d / sampleCount];
        double[] values = Enumerable.Range(0, sampleCount)
            .Select(index => 1.25
                + (2.5 * Math.Cos(2 * Math.PI * frequencies[0] * index))
                - (0.75 * Math.Sin(2 * Math.PI * frequencies[1] * index)))
            .ToArray();
        SampledSeries source = CreateSeries(values);
        HarmonicFitOptions options = new(
            frequencies,
            includeLinearTrend: false,
            illConditioningPolicy: IllConditioningPolicy.Reject,
            singularValueRetention: HarmonicSingularValueRetention.FullArray,
            retainSourceSeries: true);

        HarmonicFitAttempt attempt = new HarmonicRegressor().Attempt(source, options, new NumericContext());

        Assert.Equal(HarmonicFitOutcome.Succeeded, attempt.Outcome);
        Assert.Null(attempt.FailureStage);
        Assert.Null(attempt.FailureCode);
        Assert.Null(attempt.Diagnostics);
        Assert.True(attempt.Fit.IsSuccess);
        HarmonicFitResult fit = attempt.Fit.Value;
        HarmonicSolverDiagnostics solver = Assert.IsType<HarmonicSolverDiagnostics>(fit.SolverDiagnostics);
        Assert.Same(source, fit.SourceSeries);
        Assert.Equal(HarmonicSingularValueRetention.FullArray, solver.Retention);
        Assert.Equal(HarmonicDesignConvention.ColumnNormalized, solver.DesignConvention);
        Assert.Equal(sampleCount, solver.SampleCount);

        int expectedParameterCount = 1 + (2 * frequencies.Length);
        Assert.Equal(expectedParameterCount, solver.ParameterCount);
        Assert.Equal(expectedParameterCount, solver.SingularValues.Length);
        Assert.All(solver.SingularValues, value => Assert.True(double.IsFinite(value) && value >= 0));

        double maximum = solver.SingularValues.Max();
        double minimum = solver.SingularValues.Min();
        Assert.Equal(maximum, solver.MaximumSingularValue);
        Assert.Equal(minimum, solver.MinimumSingularValue);
        double expectedRankTolerance = Math.Max(sampleCount, expectedParameterCount) * MachineEpsilon * maximum;
        Assert.Equal(expectedRankTolerance, fit.Diagnostics.RankTolerance);
        Assert.Equal(
            solver.SingularValues.Count(value => value > fit.Diagnostics.RankTolerance),
            fit.Diagnostics.NumericalRank);
        Assert.Equal(expectedParameterCount, fit.Diagnostics.NumericalRank);
        Assert.Equal(maximum / minimum, fit.Diagnostics.ConditionNumber);

        FitQualityOptions identityOnly = new(FitQualitySelection.None, SourceVerificationMode.ReferenceIdentity);
        NumericResult<FitQualityResult> identityCheck = new FitQualityAnalyzer().Analyze(
            source,
            fit,
            identityOnly,
            new NumericContext());
        Assert.True(identityCheck.IsSuccess);
        Assert.Equal(SourceVerificationVerdict.VerifiedByReferenceIdentity, identityCheck.Value.SourceVerification);
        Assert.Equal(AnalysisMetricState.NotRequested, identityCheck.Value.TotalSumOfSquares.State);
        Assert.Equal(AnalysisMetricState.NotRequested, identityCheck.Value.CoefficientOfDetermination.State);

        SampledSeries equalContentCopy = CreateSeries(values.ToArray());
        NumericResult<FitQualityResult> mismatchedIdentity = new FitQualityAnalyzer().Analyze(
            equalContentCopy,
            fit,
            identityOnly,
            new NumericContext());
        Assert.False(mismatchedIdentity.IsSuccess);
        Assert.Equal(AnalysisErrorCodes.SourceSeriesMismatch, mismatchedIdentity.ErrorCode);
    }

    [Fact]
    public void Attempt_SupportsInterceptOnlyFullArrayDiagnostics()
    {
        SampledSeries source = CreateSeries([1d, 2d, 4d, 8d, 16d, 32d]);
        HarmonicFitOptions options = new(
            [],
            includeLinearTrend: false,
            illConditioningPolicy: IllConditioningPolicy.Reject,
            singularValueRetention: HarmonicSingularValueRetention.FullArray,
            retainSourceSeries: true);

        HarmonicFitAttempt attempt = new HarmonicRegressor().Attempt(source, options, new NumericContext());

        Assert.Equal(HarmonicFitOutcome.Succeeded, attempt.Outcome);
        Assert.True(attempt.Fit.IsSuccess);
        HarmonicFitResult fit = attempt.Fit.Value;
        HarmonicSolverDiagnostics solver = Assert.IsType<HarmonicSolverDiagnostics>(fit.SolverDiagnostics);
        Assert.Same(source, fit.SourceSeries);
        Assert.Equal(1, solver.ParameterCount);
        Assert.Single(solver.SingularValues);
        Assert.Equal(1, fit.Diagnostics.NumericalRank);
        Assert.True(double.IsFinite(solver.SingularValues[0]) && solver.SingularValues[0] > 0);
        Assert.Equal(solver.SingularValues[0], solver.MinimumSingularValue);
        Assert.Equal(solver.SingularValues[0], solver.MaximumSingularValue);
    }

    [Fact]
    public void Attempt_RejectsIllConditionedDesignAndKeepsStageDiagnostics()
    {
        const int sampleCount = 128;
        double firstFrequency = 7d / sampleCount;
        double[] values = Enumerable.Range(0, sampleCount).Select(index => (double)index).ToArray();
        SampledSeries source = CreateSeries(values);
        HarmonicFitOptions options = new(
            [firstFrequency, firstFrequency + 1e-12],
            includeLinearTrend: false,
            illConditioningPolicy: IllConditioningPolicy.Reject,
            singularValueRetention: HarmonicSingularValueRetention.FullArray,
            retainSourceSeries: true);

        HarmonicFitAttempt attempt = new HarmonicRegressor().Attempt(source, options, new NumericContext());

        Assert.Equal(HarmonicFitOutcome.Rejected, attempt.Outcome);
        Assert.False(attempt.Fit.IsSuccess);
        Assert.Equal(HarmonicFitErrorCodes.IllConditioned, attempt.FailureCode);
        Assert.Equal(HarmonicFitFailureStage.ConditionRejection, attempt.FailureStage);
        HarmonicFitFailureDiagnostics diagnostics = Assert.IsType<HarmonicFitFailureDiagnostics>(attempt.Diagnostics);
        Assert.Equal(HarmonicSingularValueRetention.FullArray, options.SingularValueRetention);
        Assert.Equal(5, diagnostics.SingularValues.Length);
        Assert.All(diagnostics.SingularValues, value => Assert.True(double.IsFinite(value) && value >= 0));
        Assert.Equal(diagnostics.SingularValues.Max(), diagnostics.MaximumSingularValue);
        Assert.Equal(diagnostics.SingularValues.Min(), diagnostics.MinimumSingularValue);
        Assert.Equal(5, diagnostics.NumericalRank);
        Assert.True(diagnostics.ConditionNumberAvailable);
        Assert.True(diagnostics.ConditionNumber > 67_108_864d);
    }

    [Fact]
    public void Attempt_PreservesCancellationAndResourceFailureStagesWithoutInventedDiagnostics()
    {
        SampledSeries source = CreateSeries(Enumerable.Range(0, 64).Select(index => Math.Sin(index)).ToArray());
        HarmonicFitOptions options = new(
            [7d / 64],
            includeLinearTrend: false,
            illConditioningPolicy: IllConditioningPolicy.Reject,
            singularValueRetention: HarmonicSingularValueRetention.FullArray,
            retainSourceSeries: true);

        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        HarmonicFitAttempt cancelled = new HarmonicRegressor().Attempt(
            source,
            options,
            new NumericContext(cancellationToken: cancellation.Token));

        Assert.Equal(HarmonicFitOutcome.Rejected, cancelled.Outcome);
        Assert.Equal(HarmonicFitFailureStage.Cancellation, cancelled.FailureStage);
        Assert.Equal(HarmonicFitErrorCodes.CancellationRequested, cancelled.FailureCode);
        Assert.Null(cancelled.Diagnostics);

        HarmonicFitAttempt exhausted = new HarmonicRegressor().Attempt(
            source,
            options,
            new NumericContext(budget: new NumericBudget(1, 1, maxWallClockTime: null)));

        Assert.Equal(HarmonicFitOutcome.Rejected, exhausted.Outcome);
        Assert.Equal(HarmonicFitFailureStage.ResourceBudget, exhausted.FailureStage);
        Assert.Equal(HarmonicFitErrorCodes.ResourceBudgetExceeded, exhausted.FailureCode);
        Assert.Null(exhausted.Diagnostics);
    }

    private static SampledSeries CreateSeries(IReadOnlyList<double> values) =>
        new(values, TimeAxis.CreateUniform(values.Count, 1, "observation"), "unit");
}
