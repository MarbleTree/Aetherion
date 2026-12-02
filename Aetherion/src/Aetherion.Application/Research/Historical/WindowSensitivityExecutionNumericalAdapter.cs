using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using Aetherion.Analysis.TensorSpace;
using Aetherion.Domain.Entities;
using Aetherion.Research.Contracts;
using TensorSpace.Core.Execution;

namespace Aetherion.Application.Research.Historical;

internal sealed record WindowSensitivityScalarStatisticsOutcome(
    bool Succeeded,
    int ObservationCount,
    string NumericalUnit,
    double? Mean,
    double? Minimum,
    double? Maximum,
    EffectiveDescriptiveNumericContext NumericContext,
    ImmutableArray<DescriptiveNumericalDiagnostic> Diagnostics,
    string? ErrorCode,
    string? ErrorMessage)
{
    public static WindowSensitivityScalarStatisticsOutcome From(DescriptiveScalarStatisticsResult result) => new(
        result.Succeeded,
        result.ObservationCount,
        result.NumericalUnit,
        result.Mean,
        result.Minimum,
        result.Maximum,
        result.NumericContext,
        result.Diagnostics,
        result.ErrorCode,
        result.ErrorMessage);
}

internal interface IWindowSensitivityExecutionNumericalAdapter
{
    SignalTransformationAdapterResult Transform(
        ObservationDomainSeries series,
        SignalTransformationConfiguration configuration,
        NumericContext numericContext,
        CancellationToken cancellationToken);

    DescriptiveMetricOperationResult AnalyzeSignal(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken);

    DescriptiveMetricOperationResult AnalyzeResiduals(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken);

    DescriptiveMetricOperationResult AnalyzeFirstDifferences(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken);

    DescriptiveMetricOperationResult AnalyzeSecondDifferences(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken);

    DescriptiveScalarRmsResult AnalyzeRmsPopulation(
        double[] values,
        string numericalUnit,
        NumericContext numericContext,
        CancellationToken cancellationToken);

    WindowSensitivityScalarStatisticsOutcome AnalyzeScalarPopulation(
        WindowSensitivityNumericalOperationKind operation,
        IReadOnlyList<double> values,
        string numericalUnit,
        NumericContext numericContext,
        CancellationToken cancellationToken);
}

internal sealed class TensorSpaceWindowSensitivityExecutionNumericalAdapter : IWindowSensitivityExecutionNumericalAdapter
{
    public SignalTransformationAdapterResult Transform(
        ObservationDomainSeries series,
        SignalTransformationConfiguration configuration,
        NumericContext numericContext,
        CancellationToken cancellationToken) =>
        TensorSpaceSignalTransformationAdapter.Transform(series, configuration, numericContext, cancellationToken);

    public DescriptiveMetricOperationResult AnalyzeSignal(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken) =>
        TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(transformation, numericContext, cancellationToken);

    public DescriptiveMetricOperationResult AnalyzeResiduals(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken) =>
        TensorSpaceDescriptiveMetricAdapter.AnalyzeResiduals(transformation, numericContext, cancellationToken);

    public DescriptiveMetricOperationResult AnalyzeFirstDifferences(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken) =>
        TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(transformation, numericContext, cancellationToken);

    public DescriptiveMetricOperationResult AnalyzeSecondDifferences(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken) =>
        TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferences(transformation, numericContext, cancellationToken);

    public DescriptiveScalarRmsResult AnalyzeRmsPopulation(
        double[] values,
        string numericalUnit,
        NumericContext numericContext,
        CancellationToken cancellationToken) =>
        TensorSpaceDescriptiveMetricAdapter.AnalyzeRmsPopulation(values, numericalUnit, numericContext, cancellationToken);

    public WindowSensitivityScalarStatisticsOutcome AnalyzeScalarPopulation(
        WindowSensitivityNumericalOperationKind operation,
        IReadOnlyList<double> values,
        string numericalUnit,
        NumericContext numericContext,
        CancellationToken cancellationToken) =>
        WindowSensitivityScalarStatisticsOutcome.From(
            TensorSpaceDescriptiveMetricAdapter.AnalyzeScalarPopulation(values, numericalUnit, numericContext, cancellationToken));
}
