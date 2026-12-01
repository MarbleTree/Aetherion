using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using Aetherion.Analysis.Contracts;
using Aetherion.Research.Contracts;
using Aetherion.Research.Specifications;

namespace Aetherion.Research.Fingerprinting;

internal static class DescriptiveExperimentExecutionIdentity
{
    private const string Binary64Schema = "aetherion.a2.canonical-binary64.v1";

    public static ExperimentExecutionPolicyIdentity CalculateExecutionPolicyIdentity(
        DescriptiveExperimentSpecification specification,
        DescriptiveExperimentCohort cohort,
        DescriptiveExperimentExecutionResourcePolicy limits,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IdentityHasher writer = new();
        writer.Append("aetherion.a2.execution-policy.v1");
        writer.Append(specification.SpecificationIdentity);
        writer.Append(cohort.CohortIdentity);
        writer.Append(specification.CohortPolicyIdentifier);
        writer.Append(specification.CohortPolicyVersion);
        writer.Append(specification.DeterministicResultPolicyIdentifier);
        writer.Append(specification.DeterministicResultPolicyVersion);
        writer.Append(specification.DirectionClassificationPolicy.Identifier);
        writer.Append(specification.DirectionClassificationPolicy.Version);
        writer.Append(specification.DirectionClassificationPolicy.AbsoluteTolerance);
        writer.Append(specification.DirectionClassificationPolicy.RelativeTolerance);
        AppendNullableInt32(writer, specification.NumericSettings.RandomSeed);
        writer.Append(specification.NumericSettings.AbsoluteTolerance);
        writer.Append(specification.NumericSettings.RelativeTolerance);
        writer.Append(specification.NumericSettings.MissingValuePolicyIdentifier);
        writer.Append(specification.NumericSettings.InfiniteValuePolicyIdentifier);
        writer.Append(specification.NumericSettings.MaximumWorkUnits);
        writer.Append(specification.NumericSettings.MaximumMemoryBytes);
        writer.Append(specification.NumericSettings.EffectiveMaximumMemoryBytes);
        writer.Append(specification.NumericSettings.MaximumExecutionMilliseconds);
        writer.Append(limits.MaximumConfigurationAttempts);
        writer.Append(limits.MaximumNumericalAdapterInvocations);
        writer.Append(limits.MaximumRetainedNumericalSeriesValues);
        writer.Append(limits.MaximumRetainedCoordinateMappings);
        writer.Append(limits.MaximumRetainedMetricRecords);
        writer.Append(limits.MaximumRetainedComparisonRecords);
        writer.Append(limits.MaximumRetainedMatchedCoordinatePairs);
        writer.Append(limits.MaximumRetainedDiagnosticRecords);
        writer.Append(limits.MaximumRetainedDiagnosticSummaryReferences);
        writer.Append(limits.MaximumRetainedDiagnosticWarningReferences);
        writer.Append(limits.MaximumWarningsPerDiagnostic);
        writer.Append(limits.MaximumRetainedAggregates);
        return new ExperimentExecutionPolicyIdentity(writer.Finish("aetherion.a2.execution-policy.v1"));
    }

    public static NumericalResultIdentity CalculateNumericalResultIdentity(
        DescriptiveExperimentSpecification specification,
        IReadOnlyList<DescriptiveExperimentCandidateExecution> candidates,
        IReadOnlyList<DescriptiveMetricAggregate> aggregates,
        NumericalDependencyEvidence evidence,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(aggregates);
        ArgumentNullException.ThrowIfNull(evidence);
        using IdentityHasher writer = new();
        writer.Append("aetherion.a2.numerical-result.v1");
        writer.Append(specification.SpecificationIdentity);
        writer.Append(evidence.SourceCommit);
        writer.Append(evidence.SourceEvidenceProvenance);
        writer.Append(evidence.BuildTimeSourceWorkingTreeClean);
        writer.Append(evidence.CorePackageIdentity);
        writer.Append(evidence.CorePackageArchiveSha256);
        writer.Append(evidence.CoreResolvedPackageSha256);
        writer.Append(evidence.SignalProcessingPackageIdentity);
        writer.Append(evidence.SignalProcessingPackageArchiveSha256);
        writer.Append(evidence.SignalProcessingResolvedPackageSha256);
        AppendAssemblyIdentity(writer, evidence.CoreAssembly);
        AppendAssemblyIdentity(writer, evidence.SignalProcessingAssembly);
        writer.Append(evidence.RuntimeDescription);
        writer.Append(evidence.ProcessArchitecture);
        writer.Append(evidence.OperatingSystemArchitecture);
        AppendNullableInt32(writer, specification.NumericSettings.RandomSeed);
        writer.Append(specification.NumericSettings.AbsoluteTolerance);
        writer.Append(specification.NumericSettings.RelativeTolerance);
        writer.Append(specification.NumericSettings.MissingValuePolicyIdentifier);
        writer.Append(specification.NumericSettings.InfiniteValuePolicyIdentifier);

        writer.Append(candidates.Count);
        foreach (DescriptiveExperimentCandidateExecution candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            writer.Append(candidate.Preflight.CandidateOrdinal);
            writer.Append(candidate.Preflight.ScheduledOriginDate.DayNumber);
            writer.Append(candidate.Preflight.InformationCutoffUtc?.UtcTicks ?? long.MinValue);
            writer.Append(candidate.Configurations.Length);
            foreach (DescriptiveExperimentConfigurationExecution configuration in candidate.Configurations)
            {
                cancellationToken.ThrowIfCancellationRequested();
                writer.Append(configuration.Preflight.ExperimentIdentifier);
                writer.Append(configuration.Status.ToString());
                writer.Append(configuration.Preflight.FittingSupportIdentity ?? string.Empty);
                writer.Append(configuration.Preflight.WarmupSupportIdentity ?? string.Empty);
                writer.Append(configuration.Transformation is not null);
                if (configuration.Transformation is not null)
                {
                    AppendTransformation(writer, configuration.Transformation, cancellationToken);
                }

                writer.Append(configuration.TransformationDiagnostics.Length);
                foreach (SignalTransformationDiagnostic diagnostic in configuration.TransformationDiagnostics)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    writer.Append(diagnostic.Code);
                    writer.Append(diagnostic.Severity.ToString());
                }

                writer.Append(configuration.Operations.Length);
                foreach (DescriptiveExperimentOperationExecution operation in configuration.Operations)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    writer.Append(operation.Operation.ToString());
                    AppendOperation(writer, operation.Result, cancellationToken);
                }
            }
        }

        writer.Append(aggregates.Count);
        foreach (DescriptiveMetricAggregate aggregate in aggregates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AppendAggregate(writer, aggregate, cancellationToken);
        }

        return new NumericalResultIdentity(writer.Finish("aetherion.a2.numerical-result.v1"));
    }

    public static ResultContentIdentity CalculateResultContentIdentity(
        ExperimentExecutionLifecycleStatus status,
        DescriptiveExperimentCohort cohort,
        IReadOnlyList<DescriptiveExperimentCandidateExecution> candidates,
        IReadOnlyList<PairedComparisonResult> comparisons,
        IReadOnlyList<DescriptiveMetricAggregate> aggregates,
        ExecutionCoverage coverage,
        ExperimentExecutionPolicyIdentity executionPolicyIdentity,
        NumericalResultIdentity numericalResultIdentity,
        IReadOnlyList<string> failureCodes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cohort);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(comparisons);
        ArgumentNullException.ThrowIfNull(aggregates);
        ArgumentNullException.ThrowIfNull(coverage);
        ArgumentNullException.ThrowIfNull(failureCodes);
        using IdentityHasher writer = new();
        writer.Append("aetherion.a2.result-content.v1");
        writer.Append(status.ToString());
        writer.Append(cohort.CohortIdentity);
        writer.Append(executionPolicyIdentity.Value);
        writer.Append(numericalResultIdentity.Value);
        writer.Append(candidates.Count);
        foreach (DescriptiveExperimentCandidateExecution candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            writer.Append(candidate.Preflight.CandidateOrdinal);
            writer.Append(candidate.Preflight.CommonCohortMember);
            writer.Append(candidate.Configurations.Length);
            foreach (DescriptiveExperimentConfigurationExecution configuration in candidate.Configurations)
            {
                cancellationToken.ThrowIfCancellationRequested();
                writer.Append(configuration.Preflight.ExperimentIdentifier);
                writer.Append(configuration.Preflight.EligibilityStatus.ToString());
                writer.Append(configuration.Status.ToString());
                writer.Append(configuration.DiagnosticCodes.Length);
                foreach (string code in configuration.DiagnosticCodes) writer.Append(code);
                writer.Append(configuration.Operations.Length);
                foreach (DescriptiveExperimentOperationExecution operation in configuration.Operations)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    writer.Append(operation.Operation.ToString());
                    writer.Append(operation.Result.Succeeded);
                    writer.Append(operation.Result.ErrorCode ?? string.Empty);
                    AppendDiagnostics(writer, operation.Result.Diagnostics, cancellationToken);
                }
            }
        }

        writer.Append(comparisons.Count);
        foreach (PairedComparisonResult comparison in comparisons)
        {
            cancellationToken.ThrowIfCancellationRequested();
            writer.Append(comparison.Population.ToString());
            writer.Append(comparison.CandidateOrdinal);
            writer.Append(comparison.OriginSession.DayNumber);
            writer.Append(comparison.InformationCutoffUtc?.UtcTicks ?? long.MinValue);
            writer.Append(comparison.FittingSupportIdentity);
            writer.Append(comparison.OriginExperimentIdentifier);
            writer.Append(comparison.TransformedExperimentIdentifier);
            writer.Append(comparison.Supports.Length);
            foreach (MatchedComparisonSupport support in comparison.Supports)
            {
                writer.Append(support.Domain.ToString());
                writer.Append(support.ExpectedCount);
                writer.Append(support.NumericalUnit);
                writer.Append(support.Coordinates.Length);
                foreach (MatchedCoordinatePair coordinate in support.Coordinates)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    writer.Append(coordinate.OriginalEndpointCoordinate);
                    writer.Append(coordinate.ReferenceLocalNumericalIndex);
                    writer.Append(coordinate.TransformedLocalNumericalIndex);
                    writer.Append(coordinate.ReferenceEvaluationCoordinate);
                    writer.Append(coordinate.TransformedEvaluationCoordinate);
                    writer.Append(coordinate.ReferenceCausalAvailabilityCoordinate);
                    writer.Append(coordinate.TransformedCausalAvailabilityCoordinate);
                    AppendMapping(writer, coordinate.Reference);
                }
            }

            writer.Append(comparison.Metrics.Length);
            foreach (DescriptiveComparisonMetricResult metric in comparison.Metrics)
            {
                AppendComparisonMetric(writer, metric);
            }
        }

        writer.Append(aggregates.Count);
        foreach (DescriptiveMetricAggregate aggregate in aggregates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AppendAggregate(writer, aggregate, cancellationToken);
        }

        writer.Append(coverage.ScheduledCandidateCount);
        writer.Append(coverage.CommonCohortEligibleCount);
        writer.Append(coverage.PrimaryRealizedOriginCount);
        writer.Append(coverage.AttemptedConfigurationCount);
        writer.Append(coverage.PrimaryComparisonCount);
        writer.Append(coverage.SupplementaryComparisonCount);
        writer.Append(coverage.Configurations.Length);
        foreach (ConfigurationExecutionCoverage item in coverage.Configurations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            writer.Append(item.ExperimentIdentifier);
            writer.Append(item.ExpectedOriginCount);
            writer.Append(item.EligibleOriginCount);
            writer.Append(item.AttemptedOriginCount);
            writer.Append(item.SuccessfulOriginCount);
            writer.Append(item.FailedOriginCount);
            writer.Append(item.PreflightExcludedOriginCount);
        }

        writer.Append(failureCodes.Count);
        foreach (string code in failureCodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            writer.Append(code);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ResultContentIdentity(writer.Finish("aetherion.a2.result-content.v1"));
    }

    private static void AppendAggregate(
        IdentityHasher writer,
        DescriptiveMetricAggregate aggregate,
        CancellationToken cancellationToken)
    {
        writer.Append(aggregate.PopulationIdentifier);
        writer.Append(aggregate.MetricIdentifier);
        writer.Append(aggregate.NumericalUnit);
        writer.Append(aggregate.ExpectedOriginCount);
        writer.Append(aggregate.EligibleOriginCount);
        writer.Append(aggregate.AttemptedOriginCount);
        writer.Append(aggregate.SuccessfulOriginCount);
        writer.Append(aggregate.PreflightExcludedOriginCount);
        writer.Append(aggregate.EligibleNotAttemptedOriginCount);
        writer.Append(aggregate.AttemptedFailedOriginCount);
        writer.Append(aggregate.DefinedMetricCount);
        writer.Append(aggregate.UndefinedMetricCount);
        writer.Append(aggregate.SuccessfulUnavailableMetricCount);
        writer.Append(aggregate.CoverageNumerator);
        writer.Append(aggregate.CoverageDenominator);
        writer.Append(aggregate.SummaryStatus.ToString());
        writer.Append(aggregate.SummaryFailureCode ?? string.Empty);
        AppendNumericContext(writer, aggregate.NumericContext);
        AppendDiagnostics(writer, aggregate.NumericalDiagnostics, cancellationToken);
        AppendNullableDouble(writer, aggregate.Mean);
        AppendNullableDouble(writer, aggregate.Minimum);
        AppendNullableDouble(writer, aggregate.Maximum);
    }

    private static void AppendNumericContext(IdentityHasher writer, EffectiveDescriptiveNumericContext? context)
    {
        writer.Append(context is not null);
        if (context is null) return;
        AppendNullableInt32(writer, context.Seed);
        writer.Append(context.AbsoluteTolerance);
        writer.Append(context.RelativeTolerance);
        writer.Append(context.MaximumWorkUnits);
        writer.Append(context.MaximumMemoryMegabytes);
        writer.Append(context.MaximumWallClockTime?.Ticks ?? long.MinValue);
        writer.Append(context.MissingValuePolicy);
        writer.Append(context.InfiniteValuePolicy);
    }

    internal static string CalculateBinary64KnownAnswerIdentity(IEnumerable<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        using IdentityHasher writer = new();
        writer.Append(Binary64Schema);
        int count = 0;
        foreach (double value in values)
        {
            writer.Append(value);
            count = checked(count + 1);
        }

        return writer.Finish(Binary64Schema, count);
    }

    private static void AppendAssemblyIdentity(IdentityHasher writer, NumericalAssemblyEvidence assembly)
    {
        writer.Append(assembly.AssemblyIdentity);
        writer.Append(assembly.Sha256);
    }

    private static void AppendTransformation(
        IdentityHasher writer,
        SignalTransformationResult transformation,
        CancellationToken cancellationToken)
    {
        SignalTransformationMetadata metadata = transformation.Metadata;
        writer.Append(metadata.ConfigurationSchemaIdentifier);
        writer.Append(metadata.ConfigurationSchemaVersion);
        writer.Append(metadata.ConfigurationIdentity);
        writer.Append(metadata.AlgorithmDescriptor.Id);
        writer.Append(metadata.AlgorithmImplementationVersion);
        writer.Append(metadata.OptionsSchemaVersion);
        writer.Append(metadata.OutputSchemaVersion);
        writer.Append(metadata.EffectiveOptions);
        writer.Append(metadata.EndpointAlignmentConvention);
        writer.Append(metadata.IsCausal);
        AppendNullableDouble(writer, metadata.TheoreticalGroupDelaySamples);
        writer.Append(metadata.NumericalUnit);
        writer.Append(transformation.TransformedSignal.EffectiveSignalIdentity.Value);
        writer.Append(transformation.ResidualSignal.EffectiveSignalIdentity.Value);
        writer.Append(metadata.ExecutionDiagnostics.Length);
        foreach (SignalTransformationDiagnostic diagnostic in metadata.ExecutionDiagnostics)
        {
            cancellationToken.ThrowIfCancellationRequested();
            writer.Append(diagnostic.Code);
            writer.Append(diagnostic.Severity.ToString());
        }

        AppendSeries(writer, transformation.TransformedSignal.Values, transformation.TransformedSignal.SourceMappings, cancellationToken);
        AppendSeries(writer, transformation.ResidualSignal.Values, transformation.ResidualSignal.SourceMappings, cancellationToken);
    }

    private static void AppendSeries(
        IdentityHasher writer,
        ImmutableArray<double> values,
        ImmutableArray<ObservationCoordinateMapping> mappings,
        CancellationToken cancellationToken)
    {
        if (values.Length != mappings.Length) throw new ArgumentException("Numerical values and source mappings must have equal lengths.");
        writer.Append(values.Length);
        for (int index = 0; index < values.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            writer.Append(values[index]);
            AppendMapping(writer, mappings[index]);
        }
    }

    private static void AppendOperation(
        IdentityHasher writer,
        DescriptiveMetricOperationResult operation,
        CancellationToken cancellationToken)
    {
        AppendNullableInt32(writer, operation.NumericContext.Seed);
        writer.Append(operation.NumericContext.AbsoluteTolerance);
        writer.Append(operation.NumericContext.RelativeTolerance);
        writer.Append(operation.NumericContext.MaximumWorkUnits);
        writer.Append(operation.NumericContext.MaximumMemoryMegabytes);
        writer.Append(operation.NumericContext.MaximumWallClockTime?.Ticks ?? long.MinValue);
        writer.Append(operation.NumericContext.MissingValuePolicy);
        writer.Append(operation.NumericContext.InfiniteValuePolicy);
        AppendDiagnostics(writer, operation.Diagnostics, cancellationToken);
        writer.Append(operation.Series is not null);
        if (operation.Series is not null) AppendSeriesResult(writer, operation.Series, cancellationToken);
        writer.Append(operation.Metrics.Length);
        foreach (DescriptiveMetricValue metric in operation.Metrics)
        {
            cancellationToken.ThrowIfCancellationRequested();
            writer.Append(metric.Identifier);
            writer.Append(metric.Version);
            writer.Append(metric.Status.ToString());
            AppendNullableDouble(writer, metric.Value);
            writer.Append(metric.SampleCount);
            writer.Append(metric.ExpectedSampleCount);
            writer.Append(metric.Denominator ?? int.MinValue);
            writer.Append(metric.NumericalUnit);
            writer.Append(metric.EffectiveSignalIdentity.Value);
            writer.Append(metric.ReasonCode ?? string.Empty);
            writer.Append(metric.OriginalCoordinateSupport.Length);
            foreach (ObservationCoordinateMapping mapping in metric.OriginalCoordinateSupport)
            {
                cancellationToken.ThrowIfCancellationRequested();
                AppendMapping(writer, mapping);
            }
            writer.Append(metric.ExpectedCoordinateSupport.Length);
            writer.Append(metric.ExpectedCoordinateSupportComplete);
            foreach (ObservationCoordinateMapping mapping in metric.ExpectedCoordinateSupport)
            {
                cancellationToken.ThrowIfCancellationRequested();
                AppendMapping(writer, mapping);
            }
            AppendDiagnostics(writer, metric.NumericalDiagnostics, cancellationToken);
            writer.Append(metric.SeriesResult is not null);
            if (metric.SeriesResult is not null)
            {
                AppendSeriesResult(writer, metric.SeriesResult, cancellationToken);
            }
        }
    }

    private static void AppendSeriesResult(
        IdentityHasher writer,
        DescriptiveSeriesResult series,
        CancellationToken cancellationToken)
    {
        writer.Append(series.MetricIdentifier);
        writer.Append(series.MetricVersion);
        writer.Append(series.Status.ToString());
        writer.Append(series.InputObservationCount);
        writer.Append(series.ExpectedOutputCount);
        writer.Append(series.RealizedOutputCount);
        writer.Append(series.DifferenceOrder);
        writer.Append(series.NumericalUnit);
        writer.Append(series.SignalDomainFamilyIdentifier);
        writer.Append(series.EffectiveSignalIdentity.Value);
        writer.Append(series.ExpectedCoordinateSupport.Length);
        writer.Append(series.ExpectedCoordinateSupportComplete);
        foreach (ObservationCoordinateMapping mapping in series.ExpectedCoordinateSupport)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AppendMapping(writer, mapping);
        }

        writer.Append(series.RealizedCoordinateSupport.Length);
        writer.Append(series.RealizedCoordinateSupportComplete);
        foreach (ObservationCoordinateMapping mapping in series.RealizedCoordinateSupport)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AppendMapping(writer, mapping);
        }

        AppendDiagnostics(writer, series.NumericalDiagnostics, cancellationToken);
        writer.Append(series.ReasonCode ?? string.Empty);
        writer.Append(series.Points.Length);
        foreach (DescriptiveSeriesPoint point in series.Points)
        {
            cancellationToken.ThrowIfCancellationRequested();
            writer.Append(point.LocalNumericalIndex);
            writer.Append(point.OriginalFittingEndpointCoordinate);
            writer.Append(point.NumericalEvaluationCoordinate);
            writer.Append(point.CausalAvailabilityCoordinate);
            writer.Append(point.Value);
            AppendMapping(writer, point.SourceMapping);
        }
    }

    private static void AppendDiagnostics(
        IdentityHasher writer,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics,
        CancellationToken cancellationToken)
    {
        writer.Append(diagnostics.Length);
        foreach (DescriptiveNumericalDiagnostic diagnostic in diagnostics)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AppendDiagnostic(writer, diagnostic);
        }
    }

    private static void AppendDiagnostic(IdentityHasher writer, DescriptiveNumericalDiagnostic diagnostic)
    {
        writer.Append(diagnostic.AlgorithmDescriptor.Id);
        writer.Append(diagnostic.AlgorithmDescriptor.Version.ToString());
        writer.Append(diagnostic.AlgorithmDescriptor.Capability.ToString());
        writer.Append(diagnostic.AlgorithmDescriptor.RequiredSamplingAssumption);
        writer.Append(diagnostic.AlgorithmDescriptor.OptionsSchemaVersion);
        writer.Append(diagnostic.AlgorithmDescriptor.OutputSchemaVersion);
        writer.Append(diagnostic.EffectiveOptions);
        writer.Append(diagnostic.WorkEstimateVersion ?? int.MinValue);
        writer.Append(diagnostic.EstimatedWorkUnits ?? long.MinValue);
        writer.Append(diagnostic.MemoryEstimateVersion ?? int.MinValue);
        writer.Append(diagnostic.EstimatedAdditionalMemoryBytes ?? long.MinValue);
        writer.Append(diagnostic.ErrorCode ?? string.Empty);
        writer.Append(diagnostic.Warnings.Length);
        foreach (DescriptiveMetricDiagnostic warning in diagnostic.Warnings) writer.Append(warning.Code);
    }

    private static void AppendMapping(IdentityHasher writer, ObservationCoordinateMapping mapping)
    {
        writer.Append(mapping.NumericalCoordinate);
        writer.Append(mapping.SourceRowNumber);
        writer.Append(mapping.OriginalSessionDate.DayNumber);
        writer.Append(mapping.DataAvailableAtUtc?.UtcTicks ?? long.MinValue);
        writer.Append(mapping.ProviderRevisionIdentifier ?? string.Empty);
        writer.Append(mapping.AvailabilityEvidence.ToString());
    }

    private static void AppendComparisonMetric(IdentityHasher writer, DescriptiveComparisonMetricResult metric)
    {
        writer.Append(metric.Identifier);
        writer.Append(metric.Version);
        writer.Append(metric.Status.ToString());
        AppendNullableDouble(writer, metric.Value);
        writer.Append(metric.ExpectedSupport);
        writer.Append(metric.RealizedSupport);
        writer.Append(metric.NumericalUnit);
        writer.Append(metric.ReasonCode ?? string.Empty);
        writer.Append(metric.Numerator ?? int.MinValue);
        writer.Append(metric.Denominator ?? int.MinValue);
        writer.Append(!metric.DirectionContingencyCounts.IsDefault);
        if (!metric.DirectionContingencyCounts.IsDefault)
        {
            foreach (int count in metric.DirectionContingencyCounts) writer.Append(count);
        }
        if (metric.DirectionPolicy is not null)
        {
            writer.Append(metric.DirectionPolicy.Identifier);
            writer.Append(metric.DirectionPolicy.Version);
            writer.Append(metric.DirectionPolicy.AbsoluteTolerance);
            writer.Append(metric.DirectionPolicy.RelativeTolerance);
        }
    }

    private static void AppendNullableDouble(IdentityHasher writer, double? value)
    {
        writer.Append(value.HasValue);
        if (value.HasValue) writer.Append(value.Value);
    }

    private static void AppendNullableInt32(IdentityHasher writer, int? value)
    {
        writer.Append(value.HasValue);
        if (value.HasValue) writer.Append(value.Value);
    }

    private sealed class IdentityHasher : IDisposable
    {
        private readonly IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        private readonly byte[] buffer = new byte[8];

        public void Append(string value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            AppendLength(bytes.Length);
            hash.AppendData(bytes);
        }

        public void Append(bool value)
        {
            buffer[0] = value ? (byte)1 : (byte)0;
            hash.AppendData(buffer.AsSpan(0, 1));
        }

        public void Append(int value)
        {
            BinaryPrimitives.WriteInt32LittleEndian(buffer, value);
            hash.AppendData(buffer.AsSpan(0, sizeof(int)));
        }

        public void Append(long value)
        {
            BinaryPrimitives.WriteInt64LittleEndian(buffer, value);
            hash.AppendData(buffer);
        }

        public void Append(double value)
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value), "Canonical identities reject nonfinite binary64 values.");
            double canonical = value == 0d ? 0d : value;
            Append(BitConverter.DoubleToInt64Bits(canonical));
        }

        public string Finish(string schema, int? count = null)
        {
            if (count.HasValue) Append(count.Value);
            string digest = Convert.ToHexStringLower(hash.GetHashAndReset());
            return schema + ":" + digest;
        }

        public void Dispose() => hash.Dispose();

        private void AppendLength(int length)
        {
            BinaryPrimitives.WriteInt32LittleEndian(buffer, length);
            hash.AppendData(buffer.AsSpan(0, sizeof(int)));
        }
    }
}
