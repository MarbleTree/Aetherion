using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Collections.Immutable;
using System.Buffers.Binary;
using System.Buffers;
using Aetherion.Analysis.Contracts;
using Aetherion.Research.Contracts;
using Aetherion.Research.Specifications;

namespace Aetherion.Research.Fingerprinting;

internal sealed record WindowSensitivityIdentityFieldTrace(
    string FieldPath,
    string DeclaredType,
    byte TypeDiscriminator,
    int ByteOffset,
    int PayloadLength,
    string EncodedBytesHex,
    string CanonicalValue);

internal sealed record WindowSensitivityIdentityTrace(
    string Identity,
    int EncodedLength,
    ImmutableArray<WindowSensitivityIdentityFieldTrace> Fields,
    bool FieldsTruncated);

internal sealed class IdentityTraceBuilder(
    int maximumFields,
    int maximumEncodedBytes,
    bool truncateWhenFull = false)
{
    private readonly ImmutableArray<WindowSensitivityIdentityFieldTrace>.Builder fields =
        ImmutableArray.CreateBuilder<WindowSensitivityIdentityFieldTrace>(Math.Min(maximumFields, 64));
    private int encodedLength;
    private bool fieldsTruncated;
    public int FieldCount => fields.Count;
    public bool FieldsTruncated => fieldsTruncated;

    public void EnsureCanRecord(string fieldPath, int payloadLength)
    {
        if (fieldsTruncated) return;
        if (fields.Count >= maximumFields)
        {
            if (truncateWhenFull) { fieldsTruncated = true; return; }
            throw new InvalidOperationException("Canonical identity diagnostic trace exceeded its field bound.");
        }
        if (checked(encodedLength + 1 + sizeof(int) + payloadLength) > maximumEncodedBytes)
        {
            if (truncateWhenFull) { fieldsTruncated = true; return; }
            throw new InvalidOperationException("Canonical identity diagnostic trace exceeded its byte bound.");
        }
        if (string.IsNullOrWhiteSpace(fieldPath))
            throw new InvalidOperationException("Canonical identity diagnostic trace requires a field path.");
    }

    public void Record(string fieldPath, string declaredType, byte discriminator, ReadOnlySpan<byte> payload, string canonicalValue)
    {
        EnsureCanRecord(fieldPath, payload.Length);
        if (fieldsTruncated) return;
        int nextLength = checked(encodedLength + 1 + sizeof(int) + payload.Length);

        byte[] encoded = new byte[1 + sizeof(int) + payload.Length];
        encoded[0] = discriminator;
        BinaryPrimitives.WriteInt32LittleEndian(encoded.AsSpan(1), payload.Length);
        payload.CopyTo(encoded.AsSpan(1 + sizeof(int)));
        fields.Add(new WindowSensitivityIdentityFieldTrace(
            fieldPath,
            declaredType,
            discriminator,
            encodedLength,
            payload.Length,
            Convert.ToHexStringLower(encoded),
            canonicalValue));
        encodedLength = nextLength;
    }

    public WindowSensitivityIdentityTrace Build(string identity) =>
        new(identity, encodedLength, fields.ToImmutable(), fieldsTruncated);
}

public static class WindowSensitivityExecutionIdentity
{
    public const string ExecutionPolicySchema = "aetherion.a2.window-sensitivity-execution-policy.v1";
    public const string NumericalResultSchema = "aetherion.a2.window-sensitivity-numerical-result.v1";
    public const string ResultContentSchema = "aetherion.a2.window-sensitivity-result-content.v1";
    public const string RealizedPopulationSchema = "aetherion.a2.window-sensitivity-realized-population.v1";

    public static string CalculateExecutionPolicyIdentity(
        WindowSensitivitySpecification specification,
        string preflightIdentity,
        WindowSensitivityExecutionResourcePolicy policy,
        NumericalDependencyEvidence dependencyEvidence,
        CancellationToken cancellationToken = default) =>
        CalculateExecutionPolicyIdentityCore(specification, preflightIdentity, policy, dependencyEvidence, null, cancellationToken);

    internal static WindowSensitivityIdentityTrace TraceExecutionPolicyIdentity(
        WindowSensitivitySpecification specification,
        string preflightIdentity,
        WindowSensitivityExecutionResourcePolicy policy,
        NumericalDependencyEvidence dependencyEvidence,
        CancellationToken cancellationToken = default)
    {
        IdentityTraceBuilder trace = new(128, 32_768);
        string identity = CalculateExecutionPolicyIdentityCore(specification, preflightIdentity, policy, dependencyEvidence, trace, cancellationToken);
        return trace.Build(identity);
    }

    internal static WindowSensitivityIdentityTrace TracePrimitiveContractFixture()
    {
        IdentityTraceBuilder trace = new(32, 4_096);
        using CanonicalIdentityWriter builder = new("aetherion.test.canonical-primitives.v1", CancellationToken.None, trace);
        builder.Append((string?)null, "nullableString");
        builder.Append(string.Empty, "emptyString");
        builder.Append((int?)null, "nullableInt32Null");
        builder.Append((int?)0, "nullableInt32Zero");
        builder.Append((double?)null, "nullableDoubleNull");
        builder.Append((double?)0d, "nullableDoubleZero");
        builder.Append(1, "int32One");
        builder.Append(1L, "int64One");
        builder.Append(true, "booleanTrue");
        builder.Append((Enum)WindowSensitivityExecutionLifecycleStatus.Completed, "lifecycleEnumZero");
        builder.Append(0, "integerZero");
        builder.Append("é", "nonAsciiString");
        builder.Append(DateOnly.MinValue, "dateOnlyMinimum");
        builder.Append(DateOnly.MaxValue, "dateOnlyMaximum");
        builder.Append(-0d, "negativeZeroDouble");
        return trace.Build(builder.Finish());
    }

    internal static WindowSensitivityIdentityTrace TraceStringPrimitive(string? value)
    {
        IdentityTraceBuilder trace = new(4, 4_096);
        using CanonicalIdentityWriter builder = new("aetherion.test.canonical-string.v1", CancellationToken.None, trace);
        builder.Append(value, "value");
        return trace.Build(builder.Finish());
    }

    internal static WindowSensitivityIdentityTrace TraceDoublePrimitive(double value)
    {
        IdentityTraceBuilder trace = new(4, 4_096);
        using CanonicalIdentityWriter builder = new("aetherion.test.canonical-double.v1", CancellationToken.None, trace);
        builder.Append(value, "value");
        return trace.Build(builder.Finish());
    }

    private static string CalculateExecutionPolicyIdentityCore(
        WindowSensitivitySpecification specification,
        string preflightIdentity,
        WindowSensitivityExecutionResourcePolicy policy,
        NumericalDependencyEvidence dependencyEvidence,
        IdentityTraceBuilder? trace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentException.ThrowIfNullOrWhiteSpace(preflightIdentity);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(dependencyEvidence);
        using CanonicalIdentityWriter builder = new(ExecutionPolicySchema, cancellationToken, trace);
        Append(builder, specification.SpecificationIdentity, "specification.SpecificationIdentity");
        Append(builder, preflightIdentity, "preflightIdentity");
        Append(builder, specification.NumericSettings.AbsoluteTolerance, "numericSettings.AbsoluteTolerance");
        Append(builder, specification.NumericSettings.RelativeTolerance, "numericSettings.RelativeTolerance");
        Append(builder, specification.NumericSettings.RandomSeed, "numericSettings.RandomSeed");
        Append(builder, specification.NumericSettings.MissingValuePolicyIdentifier, "numericSettings.MissingValuePolicyIdentifier");
        Append(builder, specification.NumericSettings.InfiniteValuePolicyIdentifier, "numericSettings.InfiniteValuePolicyIdentifier");
        Append(builder, specification.NumericSettings.MaximumWorkUnits, "numericSettings.MaximumWorkUnits");
        Append(builder, specification.NumericSettings.MaximumMemoryBytes, "numericSettings.MaximumMemoryBytes");
        Append(builder, specification.NumericSettings.EffectiveMaximumMemoryBytes, "numericSettings.EffectiveMaximumMemoryBytes");
        Append(builder, specification.NumericSettings.MaximumExecutionMilliseconds, "numericSettings.MaximumExecutionMilliseconds");
        AppendDependencyEvidence(builder, dependencyEvidence, "dependencyEvidence");
        Append(builder, policy.MaximumConfigurationAttempts, "resourcePolicy.MaximumConfigurationAttempts");
        Append(builder, policy.MaximumAdapterInvocations, "resourcePolicy.MaximumAdapterInvocations");
        Append(builder, policy.MaximumTensorSpaceOperations, "resourcePolicy.MaximumTensorSpaceOperations");
        Append(builder, policy.MaximumRetainedSeriesValues, "resourcePolicy.MaximumRetainedSeriesValues");
        Append(builder, policy.MaximumReconstructedPreparationEntries, "resourcePolicy.MaximumReconstructedPreparationEntries");
        Append(builder, policy.MaximumComparisonRecords, "resourcePolicy.MaximumComparisonRecords");
        Append(builder, policy.MaximumComparisonPoints, "resourcePolicy.MaximumComparisonPoints");
        Append(builder, policy.MaximumC01MatchedPoints, "resourcePolicy.MaximumC01MatchedPoints");
        Append(builder, policy.MaximumC03PairSpecificPoints, "resourcePolicy.MaximumC03PairSpecificPoints");
        Append(builder, policy.MaximumC03PrimaryPoints, "resourcePolicy.MaximumC03PrimaryPoints");
        Append(builder, policy.MaximumAggregateRecords, "resourcePolicy.MaximumAggregateRecords");
        Append(builder, policy.MaximumAggregateOriginSlots, "resourcePolicy.MaximumAggregateOriginSlots");
        Append(builder, policy.MaximumDiagnosticReferences, "resourcePolicy.MaximumDiagnosticReferences");
        Append(builder, policy.MaximumWarningReferences, "resourcePolicy.MaximumWarningReferences");
        Append(builder, policy.MaximumAuthoritativePreflightRevalidationEntries, "resourcePolicy.MaximumAuthoritativePreflightRevalidationEntries");
        Append(builder, policy.MaximumFittingSnapshotDecimalValues, "resourcePolicy.MaximumFittingSnapshotDecimalValues");
        Append(builder, policy.MaximumWarmupDecimalValues, "resourcePolicy.MaximumWarmupDecimalValues");
        Append(builder, policy.MaximumRetainedOriginalSeriesValues, "resourcePolicy.MaximumRetainedOriginalSeriesValues");
        Append(builder, policy.MaximumRealizedSupportRecords, "resourcePolicy.MaximumRealizedSupportRecords");
        Append(builder, policy.MaximumRealizedSupportPointRecords, "resourcePolicy.MaximumRealizedSupportPointRecords");
        Append(builder, policy.MaximumRealizedSupportOperandOccurrences, "resourcePolicy.MaximumRealizedSupportOperandOccurrences");
        Append(builder, policy.MaximumSourceMappingReferenceOccurrences, "resourcePolicy.MaximumSourceMappingReferenceOccurrences");
        Append(builder, policy.MaximumMetricRecords, "resourcePolicy.MaximumMetricRecords");
        Append(builder, policy.MaximumComparisonMetricRecords, "resourcePolicy.MaximumComparisonMetricRecords");
        Append(builder, policy.MaximumC02MetricRecords, "resourcePolicy.MaximumC02MetricRecords");
        Append(builder, policy.MaximumC02ScalarValueOccurrences, "resourcePolicy.MaximumC02ScalarValueOccurrences");
        Append(builder, policy.MaximumScalarValueOccurrences, "resourcePolicy.MaximumScalarValueOccurrences");
        Append(builder, policy.MaximumC03ComparisonOperandOccurrences, "resourcePolicy.MaximumC03ComparisonOperandOccurrences");
        Append(builder, policy.MaximumC03PrimaryPairOperandOccurrences, "resourcePolicy.MaximumC03PrimaryPairOperandOccurrences");
        Append(builder, policy.MaximumC03MeanRecords, "resourcePolicy.MaximumC03MeanRecords");
        Append(builder, policy.MaximumC01MatchedRmsOperations, "resourcePolicy.MaximumC01MatchedRmsOperations");
        Append(builder, policy.MaximumLocalTransformationContextIdentityCalculations, "resourcePolicy.MaximumLocalTransformationContextIdentityCalculations");
        Append(builder, policy.MaximumC01RmsScratchValueOccurrences, "resourcePolicy.MaximumC01RmsScratchValueOccurrences");
        Append(builder, policy.MaximumPeakTemporarySupportIndexOperandEntries, "resourcePolicy.MaximumPeakTemporarySupportIndexOperandEntries");
        Append(builder, policy.MaximumPeakC01RmsScratchValues, "resourcePolicy.MaximumPeakC01RmsScratchValues");
        Append(builder, policy.MaximumPeakC01RmsScratchEntries, "resourcePolicy.MaximumPeakC01RmsScratchEntries");
        Append(builder, policy.MaximumPeakC01DirectionScratchEntries, "resourcePolicy.MaximumPeakC01DirectionScratchEntries");
        Append(builder, policy.MaximumPeakC03MeanScratchValues, "resourcePolicy.MaximumPeakC03MeanScratchValues");
        Append(builder, policy.MaximumPeakAggregateScratchEntries, "resourcePolicy.MaximumPeakAggregateScratchEntries");
        Append(builder, policy.MaximumIdentityEncodingBufferBytes, "resourcePolicy.MaximumIdentityEncodingBufferBytes");
        Append(builder, "sequential-candidate-major-window-major-transformation-major-v1", "executionOrderingIdentifier");
        return builder.Finish();
    }

    public static string CalculateRealizedPopulationIdentity(
        string expectedPopulationIdentity,
        string populationKey,
        bool expectedEligible,
        WindowSensitivityPopulationExecutionState state,
        CancellationToken cancellationToken = default) =>
        CalculateRealizedPopulationIdentityCore(expectedPopulationIdentity, populationKey, expectedEligible, state, null, cancellationToken);

    internal static WindowSensitivityIdentityTrace TraceRealizedPopulationIdentity(
        string expectedPopulationIdentity,
        string populationKey,
        bool expectedEligible,
        WindowSensitivityPopulationExecutionState state,
        CancellationToken cancellationToken = default)
    {
        IdentityTraceBuilder trace = new(8, 4_096);
        string identity = CalculateRealizedPopulationIdentityCore(
            expectedPopulationIdentity, populationKey, expectedEligible, state, trace, cancellationToken);
        return trace.Build(identity);
    }

    private static string CalculateRealizedPopulationIdentityCore(
        string expectedPopulationIdentity,
        string populationKey,
        bool expectedEligible,
        WindowSensitivityPopulationExecutionState state,
        IdentityTraceBuilder? trace,
        CancellationToken cancellationToken)
    {
        expectedPopulationIdentity = DescriptiveExperimentSourceReference.RequireVersionedIdentity(
            expectedPopulationIdentity,
            WindowSensitivityIdentity.PopulationSchemaIdentifier,
            nameof(expectedPopulationIdentity));
        ArgumentException.ThrowIfNullOrWhiteSpace(populationKey);
        if (!Enum.IsDefined(state)
            || (expectedEligible ? state == WindowSensitivityPopulationExecutionState.Ineligible : state != WindowSensitivityPopulationExecutionState.Ineligible))
            throw new ArgumentException("Realized population state contradicts expected eligibility.", nameof(state));
        using CanonicalIdentityWriter builder = new(RealizedPopulationSchema, cancellationToken, trace);
        Append(builder, expectedPopulationIdentity, "expectedPopulationIdentity");
        Append(builder, populationKey, "populationKey");
        Append(builder, expectedEligible, "expectedEligible");
        Append(builder, state, "membershipState");
        Append(builder, state == WindowSensitivityPopulationExecutionState.Succeeded, "realizedMember");
        return builder.Finish();
    }

    public static string CalculateNumericalResultIdentity(
        WindowSensitivitySpecification specification,
        string preflightIdentity,
        IReadOnlyList<WindowSensitivityCandidateExecution> candidates,
        IReadOnlyList<WindowSensitivityAggregateRecord> aggregates,
        NumericalDependencyEvidence dependencyEvidence,
        CancellationToken cancellationToken = default) =>
        CalculateNumericalResultIdentityCore(specification, preflightIdentity, candidates, aggregates, dependencyEvidence, null, cancellationToken);

    internal static WindowSensitivityIdentityTrace TraceNumericalResultIdentity(
        WindowSensitivitySpecification specification,
        string preflightIdentity,
        IReadOnlyList<WindowSensitivityCandidateExecution> candidates,
        IReadOnlyList<WindowSensitivityAggregateRecord> aggregates,
        NumericalDependencyEvidence dependencyEvidence,
        CancellationToken cancellationToken = default)
    {
        IdentityTraceBuilder trace = new(2_048, 256 * 1024, truncateWhenFull: true);
        string identity = CalculateNumericalResultIdentityCore(specification, preflightIdentity, candidates, aggregates, dependencyEvidence, trace, cancellationToken);
        return trace.Build(identity);
    }

    private static string CalculateNumericalResultIdentityCore(
        WindowSensitivitySpecification specification,
        string preflightIdentity,
        IReadOnlyList<WindowSensitivityCandidateExecution> candidates,
        IReadOnlyList<WindowSensitivityAggregateRecord> aggregates,
        NumericalDependencyEvidence dependencyEvidence,
        IdentityTraceBuilder? trace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentException.ThrowIfNullOrWhiteSpace(preflightIdentity);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(aggregates);
        ArgumentNullException.ThrowIfNull(dependencyEvidence);
        if (candidates.Count > WindowSensitivityResourcePolicy.HardMaximumCandidateOrigins)
            throw new ArgumentOutOfRangeException(nameof(candidates));
        if (aggregates.Count > WindowSensitivityExecutionResourcePolicy.HardMaximumAggregateRecords)
            throw new ArgumentOutOfRangeException(nameof(aggregates));
        using CanonicalIdentityWriter builder = new(NumericalResultSchema, cancellationToken, trace);
        Append(builder, specification.NumericSettings.RandomSeed, "numericSettings.RandomSeed");
        Append(builder, specification.NumericSettings.AbsoluteTolerance, "numericSettings.AbsoluteTolerance");
        Append(builder, specification.NumericSettings.RelativeTolerance, "numericSettings.RelativeTolerance");
        Append(builder, specification.NumericSettings.MissingValuePolicyIdentifier, "numericSettings.MissingValuePolicyIdentifier");
        Append(builder, specification.NumericSettings.InfiniteValuePolicyIdentifier, "numericSettings.InfiniteValuePolicyIdentifier");
        AppendDependencyEvidence(builder, dependencyEvidence, "dependencyEvidence");
        Append(builder, candidates.Count, "candidates.Count");
        foreach (WindowSensitivityCandidateExecution candidate in candidates)
        {
            Append(builder, candidate.Preflight.Origin.ScheduleOrdinal);
            Append(builder, candidate.Preflight.Origin.SessionDate);
            Append(builder, candidate.Configurations.Length);
            foreach (WindowSensitivityCellExecution cell in candidate.Configurations)
            {
                if (cell.Transformation is not null)
                {
                    Append(builder, cell.Preflight.FittingSupport?.FittingSupportIdentity);
                    Append(builder, cell.Preflight.WarmupSupport?.WarmupSupportIdentity);
                    Append(builder, cell.Transformation.TransformedSignal.EffectiveSignalIdentity.Value);
                    Append(builder, cell.Transformation.TransformedSignal.NumericalUnit);
                    AppendSeries(builder, cell.Transformation.TransformedSignal);
                    AppendSeries(builder, cell.Transformation.ResidualSignal);
                    Append(builder, cell.DifferenceSeries.Length);
                    foreach (DescriptiveSeriesResult series in cell.DifferenceSeries)
                    {
                        Append(builder, series.MetricIdentifier);
                        Append(builder, series.Points.Length);
                        foreach (DescriptiveSeriesPoint point in series.Points)
                        {
                            Append(builder, point.LocalNumericalIndex);
                            Append(builder, point.OriginalFittingEndpointCoordinate);
                            Append(builder, point.NumericalEvaluationCoordinate);
                            Append(builder, point.CausalAvailabilityCoordinate);
                            AppendMapping(builder, point.SourceMapping);
                            Append(builder, point.Value);
                        }
                    }
                }
                Append(builder, cell.ScalarMetrics.Length);
                foreach (DescriptiveMetricValue metric in cell.ScalarMetrics)
                {
                    Append(builder, metric.Identifier);
                    Append(builder, metric.Version);
                    Append(builder, metric.Status);
                    Append(builder, metric.Value);
                    Append(builder, metric.NumericalUnit);
                    Append(builder, metric.SignalDomainFamilyIdentifier);
                    Append(builder, metric.EffectiveSignalIdentity.Value);
                    Append(builder, metric.ReasonCode);
                    Append(builder, metric.SampleCount);
                    Append(builder, metric.ExpectedSampleCount);
                    Append(builder, metric.Denominator);
                    AppendNumericalDiagnosticSemantics(builder, metric.NumericalDiagnostics);
                }
            }
            Append(builder, candidate.RealizedSupports.Length);
            foreach (WindowSensitivityRealizedSupport support in candidate.RealizedSupports)
            {
                Append(builder, support.Identity);
                Append(builder, support.State);
                Append(builder, support.Points.Length);
                foreach (WindowSensitivityRealizedSupportPoint point in support.Points)
                {
                    Append(builder, point.AuthoritativeKey);
                    Append(builder, point.Operands.Length);
                    foreach (WindowSensitivityRealizedOperand operand in point.Operands) Append(builder, operand.Value);
                    Append(builder, point.EvaluatedValues.Length);
                    foreach (WindowSensitivityRealizedConfigurationValue value in point.EvaluatedValues)
                    {
                        Append(builder, value.ConfigurationIndex);
                        Append(builder, value.ResultSeriesLocalIndex);
                        Append(builder, value.Value);
                    }
                }
            }
            Append(builder, candidate.C01Comparisons.Length);
            foreach (WindowSensitivityC01Comparison comparison in candidate.C01Comparisons)
            {
                Append(builder, comparison.PopulationKey);
                Append(builder, comparison.Metrics.Length);
                foreach (WindowSensitivityComparisonMetric metric in comparison.Metrics) AppendMetric(builder, metric);
            }
            Append(builder, candidate.C02Comparisons.Length);
            foreach (WindowSensitivityC02Comparison comparison in candidate.C02Comparisons)
            {
                Append(builder, comparison.PopulationKey);
                Append(builder, comparison.Metrics.Length);
                foreach (WindowSensitivityFullWindowMetric metric in comparison.Metrics)
                {
                    Append(builder, metric.MetricIdentifier);
                    Append(builder, metric.Unit);
                    Append(builder, metric.ReferenceValue);
                    Append(builder, metric.ReferenceReason);
                    Append(builder, metric.ComparisonValue);
                    Append(builder, metric.ComparisonReason);
                    Append(builder, metric.SignedDifference);
                    Append(builder, metric.DifferenceReason);
                    Append(builder, metric.ReferenceState);
                    Append(builder, metric.ComparisonState);
                    Append(builder, metric.DifferenceState);
                }
            }
            Append(builder, candidate.C03Comparisons.Length);
            foreach (WindowSensitivityC03Comparison comparison in candidate.C03Comparisons)
            {
                Append(builder, comparison.PopulationKey);
                Append(builder, comparison.Domains.Length);
                foreach (WindowSensitivityC03DomainSummary domain in comparison.Domains)
                {
                    Append(builder, domain.ExpectedIdentity);
                    Append(builder, domain.RealizedIdentity);
                    AppendMetric(builder, domain.Metric);
                    Append(builder, domain.Points.Length);
                    foreach (WindowSensitivityC03Point point in domain.Points)
                    {
                        Append(builder, point.AuthoritativeKey);
                        Append(builder, point.SupportEvidence.Expected.ExpectedSupportIdentity);
                        Append(builder, point.SupportEvidence.Identity);
                        Append(builder, point.LeftValue);
                        Append(builder, point.RightValue);
                        Append(builder, point.SignedDifference);
                            Append(builder, point.AuthoritativeEndpointMatch);
                            Append(builder, point.CompleteOrderedStencilMatch);
                            Append(builder, point.LocalTransformationContextMatch);
                            Append(builder, point.NumericalAgreement);
                            Append(builder, point.UnexpectedExactAgreementViolation);
                            Append(builder, point.LeftOutputContextIdentities.Length);
                            foreach (string? contextIdentity in point.LeftOutputContextIdentities) Append(builder, contextIdentity);
                            Append(builder, point.RightOutputContextIdentities.Length);
                            foreach (string? contextIdentity in point.RightOutputContextIdentities) Append(builder, contextIdentity);
                            Append(builder, point.OrderedOperands.Length);
                        foreach (WindowSensitivityComparisonOperand operand in point.OrderedOperands)
                        {
                            Append(builder, operand.ConfigurationIndex);
                            Append(builder, operand.ResultSeriesLocalIndex);
                            Append(builder, operand.TransformedOperandLocalIndex);
                            Append(builder, operand.FittingRelativeCoordinate);
                            Append(builder, operand.EvaluationCoordinate);
                            Append(builder, operand.AvailabilityCoordinate);
                            Append(builder, operand.SourceMapping.SourceRowNumber);
                            Append(builder, operand.SourceMapping.OriginalSessionDate);
                            Append(builder, operand.SourceMapping.DataAvailableAtUtc?.ToString("O", CultureInfo.InvariantCulture));
                            Append(builder, operand.SourceMapping.ProviderRevisionIdentifier);
                            Append(builder, operand.SourceMapping.AvailabilityEvidence);
                            Append(builder, operand.TransformedOperandValue);
                        }
                    }
                }
            }
        }
        Append(builder, aggregates.Count, "aggregates.Count");
        foreach (WindowSensitivityAggregateRecord aggregate in aggregates)
        {
            Append(builder, aggregate.AggregateKey);
            Append(builder, aggregate.PopulationKey);
            Append(builder, aggregate.MetricIdentifier);
            Append(builder, aggregate.ValueRole);
            Append(builder, aggregate.Unit);
            Append(builder, aggregate.ExpectedOrigins);
            Append(builder, aggregate.EligibleOrigins);
            Append(builder, aggregate.AttemptedOrigins);
            Append(builder, aggregate.SuccessfulOrigins);
            Append(builder, aggregate.FailedOrigins);
            Append(builder, aggregate.ExcludedOrigins);
            Append(builder, aggregate.NotAttemptedOrigins);
            Append(builder, aggregate.CoverageNumerator);
            Append(builder, aggregate.CoverageDenominator);
            Append(builder, aggregate.Coverage);
            Append(builder, aggregate.SummaryStatus);
            Append(builder, aggregate.Mean);
            Append(builder, aggregate.Minimum);
            Append(builder, aggregate.Maximum);
            Append(builder, aggregate.OriginValues.Length);
            foreach (WindowSensitivityAggregateOriginValue origin in aggregate.OriginValues)
            {
                Append(builder, origin.CandidateOrdinal);
                Append(builder, origin.State);
                Append(builder, origin.Value);
                Append(builder, origin.ReasonCode);
            }
        }
        return builder.Finish();
    }

    internal static string CalculateLocalTransformationContextIdentity(
        string transformationConfigurationIdentity,
        string effectiveOptions,
        string numericalUnit,
        EffectiveDescriptiveNumericContext numericContext,
        NumericalDependencyEvidence dependencyEvidence,
        IEnumerable<double> requiredInputValues,
        int requiredInputCount,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(transformationConfigurationIdentity);
        ArgumentException.ThrowIfNullOrWhiteSpace(effectiveOptions);
        ArgumentException.ThrowIfNullOrWhiteSpace(numericalUnit);
        ArgumentNullException.ThrowIfNull(numericContext);
        ArgumentNullException.ThrowIfNull(dependencyEvidence);
        ArgumentNullException.ThrowIfNull(requiredInputValues);
        if (requiredInputCount < 1 || requiredInputCount > 5)
            throw new ArgumentOutOfRangeException(nameof(requiredInputCount));

        using CanonicalIdentityWriter builder = new("aetherion.a2.window-local-transformation-context.v1", cancellationToken);
        Append(builder, transformationConfigurationIdentity);
        Append(builder, effectiveOptions);
        Append(builder, numericalUnit);
        Append(builder, numericContext.Seed);
        Append(builder, numericContext.AbsoluteTolerance);
        Append(builder, numericContext.RelativeTolerance);
        Append(builder, numericContext.MissingValuePolicy);
        Append(builder, numericContext.InfiniteValuePolicy);
        AppendDependencyEvidence(builder, dependencyEvidence);
        Append(builder, requiredInputCount);
        int consumed = 0;
        foreach (double value in requiredInputValues)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(requiredInputValues));
            if (consumed >= requiredInputCount) throw new ArgumentException("Transformation context contains excess input values.", nameof(requiredInputValues));
            Append(builder, BitConverter.DoubleToInt64Bits(value));
            consumed++;
        }
        if (consumed != requiredInputCount) throw new ArgumentException("Transformation context input count disagrees with its declaration.", nameof(requiredInputValues));
        return builder.Finish();
    }

    private static void AppendDependencyEvidence(CanonicalIdentityWriter builder, NumericalDependencyEvidence evidence, string? fieldPrefix = null)
    {
        Append(builder, evidence.SourceCommit, Path("SourceCommit"));
        Append(builder, evidence.SourceEvidenceProvenance, Path("SourceEvidenceProvenance"));
        Append(builder, evidence.BuildTimeSourceWorkingTreeClean, Path("BuildTimeSourceWorkingTreeClean"));
        Append(builder, evidence.CorePackageIdentity, Path("CorePackageIdentity"));
        Append(builder, evidence.CorePackageArchiveSha256, Path("CorePackageArchiveSha256"));
        Append(builder, evidence.CoreResolvedPackageSha256, Path("CoreResolvedPackageSha256"));
        Append(builder, evidence.SignalProcessingPackageIdentity, Path("SignalProcessingPackageIdentity"));
        Append(builder, evidence.SignalProcessingPackageArchiveSha256, Path("SignalProcessingPackageArchiveSha256"));
        Append(builder, evidence.SignalProcessingResolvedPackageSha256, Path("SignalProcessingResolvedPackageSha256"));
        Append(builder, evidence.CoreAssembly.AssemblyIdentity, Path("CoreAssembly.AssemblyIdentity"));
        Append(builder, evidence.CoreAssembly.Sha256, Path("CoreAssembly.Sha256"));
        Append(builder, evidence.SignalProcessingAssembly.AssemblyIdentity, Path("SignalProcessingAssembly.AssemblyIdentity"));
        Append(builder, evidence.SignalProcessingAssembly.Sha256, Path("SignalProcessingAssembly.Sha256"));
        Append(builder, evidence.RuntimeDescription, Path("RuntimeDescription"));
        Append(builder, evidence.ProcessArchitecture, Path("ProcessArchitecture"));
        Append(builder, evidence.OperatingSystemArchitecture, Path("OperatingSystemArchitecture"));

        string? Path(string field) => fieldPrefix is null ? null : fieldPrefix + "." + field;
    }

    public static string CalculateResultContentIdentity(
        string numericalResultIdentity,
        WindowSensitivityExecutionLifecycleStatus lifecycleStatus,
        IReadOnlyList<WindowSensitivityCandidateExecution> candidates,
        IReadOnlyList<WindowSensitivityAggregateRecord> aggregates,
        IReadOnlyList<string> failureCodes,
        CancellationToken cancellationToken = default,
        IReadOnlyList<WindowSensitivityNumericalOperationEvidence>? operationEvidence = null)
        => CalculateResultContentIdentityCore(
            numericalResultIdentity, lifecycleStatus, candidates, aggregates, failureCodes, cancellationToken, operationEvidence, null);

    internal static WindowSensitivityIdentityTrace TraceResultContentIdentity(
        string numericalResultIdentity,
        WindowSensitivityExecutionLifecycleStatus lifecycleStatus,
        IReadOnlyList<WindowSensitivityCandidateExecution> candidates,
        IReadOnlyList<WindowSensitivityAggregateRecord> aggregates,
        IReadOnlyList<string> failureCodes,
        CancellationToken cancellationToken = default,
        IReadOnlyList<WindowSensitivityNumericalOperationEvidence>? operationEvidence = null)
    {
        IdentityTraceBuilder trace = new(2_048, 256 * 1024, truncateWhenFull: true);
        string identity = CalculateResultContentIdentityCore(
            numericalResultIdentity, lifecycleStatus, candidates, aggregates, failureCodes, cancellationToken, operationEvidence, trace);
        return trace.Build(identity);
    }

    private static string CalculateResultContentIdentityCore(
        string numericalResultIdentity,
        WindowSensitivityExecutionLifecycleStatus lifecycleStatus,
        IReadOnlyList<WindowSensitivityCandidateExecution> candidates,
        IReadOnlyList<WindowSensitivityAggregateRecord> aggregates,
        IReadOnlyList<string> failureCodes,
        CancellationToken cancellationToken,
        IReadOnlyList<WindowSensitivityNumericalOperationEvidence>? operationEvidence,
        IdentityTraceBuilder? trace)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(numericalResultIdentity);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(aggregates);
        ArgumentNullException.ThrowIfNull(failureCodes);
        operationEvidence ??= [];
        if (candidates.Count > WindowSensitivityResourcePolicy.HardMaximumCandidateOrigins)
            throw new ArgumentOutOfRangeException(nameof(candidates));
        if (aggregates.Count > WindowSensitivityExecutionResourcePolicy.HardMaximumAggregateRecords)
            throw new ArgumentOutOfRangeException(nameof(aggregates));
        if (failureCodes.Count > WindowSensitivityExecutionResourcePolicy.HardMaximumDiagnosticReferences)
            throw new ArgumentOutOfRangeException(nameof(failureCodes));
        using CanonicalIdentityWriter builder = new(ResultContentSchema, cancellationToken, trace);
        Append(builder, numericalResultIdentity);
        Append(builder, lifecycleStatus);
        Append(builder, candidates.Count);
        foreach (WindowSensitivityCandidateExecution candidate in candidates)
        {
            Append(builder, candidate.RealizedSupports.Length);
            foreach (WindowSensitivityRealizedSupport support in candidate.RealizedSupports)
            {
                Append(builder, support.Expected.ExpectedSupportIdentity);
                Append(builder, support.Expected.ExpectedState);
                Append(builder, support.Expected.OrderedKeys.Length);
                Append(builder, support.Identity);
                Append(builder, support.State);
                Append(builder, support.Points.Length);
                Append(builder, support.UnavailableReasonCode);
            }
            Append(builder, candidate.Populations.Length);
            foreach (WindowSensitivityPopulationExecution population in candidate.Populations)
            {
                Append(builder, population.Eligibility.PopulationKey);
                Append(builder, population.State);
                Append(builder, population.Eligibility.Eligible);
                Append(builder, population.RealizedPopulationIdentity);
            }
            Append(builder, candidate.Configurations.Length);
            foreach (WindowSensitivityCellExecution cell in candidate.Configurations)
            {
                Append(builder, cell.Preflight.Configuration.CombinedConfigurationIdentity);
                Append(builder, cell.Status);
                Append(builder, cell.FailureCode);
                Append(builder, cell.DiagnosticCodes.Length);
                foreach (string diagnostic in cell.DiagnosticCodes) Append(builder, diagnostic);
                Append(builder, cell.WarningCodes.Length);
                foreach (string warning in cell.WarningCodes) Append(builder, warning);
                Append(builder, cell.ScalarMetrics.Length);
                foreach (DescriptiveMetricValue metric in cell.ScalarMetrics)
                    AppendDiagnostics(builder, metric.NumericalDiagnostics);
            }
            Append(builder, candidate.C01Comparisons.Length);
            foreach (WindowSensitivityC01Comparison comparison in candidate.C01Comparisons)
            {
                Append(builder, comparison.Metrics.Length);
                foreach (WindowSensitivityComparisonMetric metric in comparison.Metrics)
                {
                    AppendNumericContextContent(builder, metric.NumericContext);
                    AppendDiagnostics(builder, metric.NumericalDiagnostics);
                }
            }
            Append(builder, candidate.C03Comparisons.Length);
            foreach (WindowSensitivityC03Comparison comparison in candidate.C03Comparisons)
            {
                Append(builder, comparison.Domains.Length);
                foreach (WindowSensitivityC03DomainSummary domain in comparison.Domains)
                {
                    AppendNumericContextContent(builder, domain.Metric.NumericContext);
                    AppendDiagnostics(builder, domain.Metric.NumericalDiagnostics);
                }
            }
        }
        Append(builder, aggregates.Count);
        foreach (WindowSensitivityAggregateRecord aggregate in aggregates)
        {
            Append(builder, aggregate.AggregateKey);
            Append(builder, aggregate.ExpectedOrigins);
            Append(builder, aggregate.EligibleOrigins);
            Append(builder, aggregate.AttemptedOrigins);
            Append(builder, aggregate.SuccessfulOrigins);
            Append(builder, aggregate.DefinedOrigins);
            Append(builder, aggregate.UndefinedOrigins);
            Append(builder, aggregate.UnavailableOrigins);
            Append(builder, aggregate.SummaryStatus);
            Append(builder, aggregate.SummaryFailureCode);
            AppendDiagnostics(builder, aggregate.NumericalDiagnostics);
        }
        Append(builder, failureCodes.Count);
        foreach (string failure in failureCodes) Append(builder, failure);
        Append(builder, operationEvidence.Count);
        foreach (WindowSensitivityNumericalOperationEvidence operation in operationEvidence)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Append(builder, operation.CandidateOrdinal);
            Append(builder, operation.ConfigurationIndex);
            Append(builder, operation.EvidenceKey);
            Append(builder, operation.Operation);
            Append(builder, operation.Status);
            Append(builder, operation.AdapterInvoked);
            Append(builder, operation.TensorSpaceOperationReservations);
            Append(builder, operation.TensorSpaceOperationAttemptsObserved);
            Append(builder, operation.DiagnosticReferenceOccurrences);
            Append(builder, operation.WarningReferenceOccurrences);
        }
        return builder.Finish();
    }

    private static void AppendSeries(CanonicalIdentityWriter builder, TransformedObservationSeries series)
    {
        Append(builder, series.Count);
        Append(builder, series.EffectiveSignalIdentity.Value);
        Append(builder, series.NumericalUnit);
        for (int index = 0; index < series.Count; index++)
        {
            Append(builder, series.OriginalFittingRelativeCoordinates[index]);
            AppendMapping(builder, series.SourceMappings[index]);
            Append(builder, series.Values[index]);
        }
    }

    private static void AppendMapping(CanonicalIdentityWriter builder, ObservationCoordinateMapping mapping)
    {
        Append(builder, mapping.SourceRowNumber);
        Append(builder, mapping.OriginalSessionDate);
        Append(builder, mapping.DataAvailableAtUtc?.ToString("O", CultureInfo.InvariantCulture));
        Append(builder, mapping.ProviderRevisionIdentifier);
        Append(builder, mapping.AvailabilityEvidence);
    }
    internal static string CalculateRealizedSupportIdentity(
        WindowExpectedComparisonSupport expected,
        WindowSensitivityRealizedSupportState state,
        string? reason,
        ImmutableArray<WindowSensitivityRealizedSupportPoint> points,
        CancellationToken cancellationToken = default) =>
        CalculateRealizedSupportIdentityCore(expected, state, reason, points, null, cancellationToken);

    internal static WindowSensitivityIdentityTrace TraceRealizedSupportIdentity(
        WindowExpectedComparisonSupport expected,
        WindowSensitivityRealizedSupportState state,
        string? reason,
        ImmutableArray<WindowSensitivityRealizedSupportPoint> points,
        CancellationToken cancellationToken = default)
    {
        IdentityTraceBuilder trace = new(128, 32_768);
        string identity = CalculateRealizedSupportIdentityCore(expected, state, reason, points, trace, cancellationToken);
        return trace.Build(identity);
    }

    private static string CalculateRealizedSupportIdentityCore(
        WindowExpectedComparisonSupport expected,
        WindowSensitivityRealizedSupportState state,
        string? reason,
        ImmutableArray<WindowSensitivityRealizedSupportPoint> points,
        IdentityTraceBuilder? trace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(expected);
        if (!Enum.IsDefined(state) || points.IsDefault) throw new ArgumentException("Realized support identity inputs must be initialized.");
        using CanonicalIdentityWriter builder = new("aetherion.a2.window-realized-support.v1", cancellationToken, trace);
        Append(builder, expected.ExpectedSupportIdentity, "expectedSupportIdentity");
        Append(builder, state, "state");
        Append(builder, reason, "unavailableReasonCode");
        Append(builder, points.Length, "points.Count");
        for (int pointIndex = 0; pointIndex < points.Length; pointIndex++)
        {
            WindowSensitivityRealizedSupportPoint point = points[pointIndex];
            Append(builder, point.AuthoritativeKey, $"points[{pointIndex}].authoritativeKey");
            Append(builder, point.Operands.Length, $"points[{pointIndex}].operands.Count");
            for (int operandIndex = 0; operandIndex < point.Operands.Length; operandIndex++)
            {
                WindowSensitivityRealizedOperand operand = point.Operands[operandIndex];
                Append(builder, operand.Expected.ConfigurationIndex, $"points[{pointIndex}].operands[{operandIndex}].configurationIndex");
                Append(builder, operand.LocalIndex, $"points[{pointIndex}].operands[{operandIndex}].localIndex");
                Append(builder, operand.Value, $"points[{pointIndex}].operands[{operandIndex}].value");
            }
            Append(builder, point.EvaluatedValues.Length, $"points[{pointIndex}].evaluatedValues.Count");
            for (int valueIndex = 0; valueIndex < point.EvaluatedValues.Length; valueIndex++)
            {
                WindowSensitivityRealizedConfigurationValue value = point.EvaluatedValues[valueIndex];
                Append(builder, value.ConfigurationIndex, $"points[{pointIndex}].evaluatedValues[{valueIndex}].configurationIndex");
                Append(builder, value.ResultSeriesLocalIndex, $"points[{pointIndex}].evaluatedValues[{valueIndex}].resultSeriesLocalIndex");
                Append(builder, value.Value, $"points[{pointIndex}].evaluatedValues[{valueIndex}].value");
            }
        }
        return builder.Finish();
    }

    private static void AppendMetric(CanonicalIdentityWriter builder, WindowSensitivityComparisonMetric metric)
    {
        Append(builder, metric.Identifier);
        Append(builder, metric.State);
        Append(builder, metric.Value);
        Append(builder, metric.ExpectedCount);
        Append(builder, metric.RealizedCount);
        Append(builder, metric.Unit);
        Append(builder, metric.ReasonCode);
        Append(builder, metric.Numerator);
        Append(builder, metric.Denominator);
        Append(builder, metric.DirectionContingencyCounts.Length);
        foreach (int count in metric.DirectionContingencyCounts) Append(builder, count);
        AppendNumericContext(builder, metric.NumericContext);
        AppendNumericalDiagnosticSemantics(builder, metric.NumericalDiagnostics);
    }

    private static void AppendNumericContext(CanonicalIdentityWriter builder, EffectiveDescriptiveNumericContext? context)
    {
        Append(builder, context is not null);
        if (context is null) return;
        Append(builder, context.Seed);
        Append(builder, context.AbsoluteTolerance);
        Append(builder, context.RelativeTolerance);
        Append(builder, context.MissingValuePolicy);
        Append(builder, context.InfiniteValuePolicy);
    }

    private static void AppendNumericContextContent(CanonicalIdentityWriter builder, EffectiveDescriptiveNumericContext? context)
    {
        AppendNumericContext(builder, context);
        Append(builder, context?.MaximumWorkUnits ?? 0L);
        Append(builder, context?.MaximumMemoryMegabytes ?? 0);
        Append(builder, context?.MaximumWallClockTime.HasValue ?? false);
        if (context?.MaximumWallClockTime is TimeSpan maximumWallClockTime) Append(builder, maximumWallClockTime.Ticks);
    }

    private static void AppendNumericalDiagnosticSemantics(
        CanonicalIdentityWriter builder,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics)
    {
        Append(builder, diagnostics.Length);
        foreach (DescriptiveNumericalDiagnostic diagnostic in diagnostics)
        {
            Append(builder, diagnostic.AlgorithmDescriptor.Id);
            Append(builder, diagnostic.AlgorithmDescriptor.Version.ToString());
            Append(builder, diagnostic.EffectiveOptions);
        }
    }

    private static void AppendDiagnostics(CanonicalIdentityWriter builder, ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics)
    {
        Append(builder, diagnostics.Length);
        foreach (DescriptiveNumericalDiagnostic diagnostic in diagnostics)
        {
            Append(builder, diagnostic.AlgorithmDescriptor.Id);
            Append(builder, diagnostic.AlgorithmDescriptor.Version.ToString());
            Append(builder, diagnostic.EffectiveOptions);
            Append(builder, diagnostic.WorkEstimateVersion);
            Append(builder, diagnostic.EstimatedWorkUnits);
            Append(builder, diagnostic.MemoryEstimateVersion);
            Append(builder, diagnostic.EstimatedAdditionalMemoryBytes);
            Append(builder, diagnostic.ErrorCode);
            Append(builder, diagnostic.ErrorMessage);
            Append(builder, diagnostic.Warnings.Length);
            foreach (DescriptiveMetricDiagnostic warning in diagnostic.Warnings)
            {
                Append(builder, warning.Code);
                Append(builder, warning.Message);
            }
        }
    }

    private static void Append(CanonicalIdentityWriter builder, string? value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, string? value, string? fieldPath) => builder.Append(value, fieldPath);
    private static void Append(CanonicalIdentityWriter builder, int? value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, int? value, string? fieldPath) => builder.Append(value, fieldPath);
    private static void Append(CanonicalIdentityWriter builder, int value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, int value, string? fieldPath) => builder.Append(value, fieldPath);
    private static void Append(CanonicalIdentityWriter builder, long value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, long value, string? fieldPath) => builder.Append(value, fieldPath);
    private static void Append(CanonicalIdentityWriter builder, bool value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, bool value, string? fieldPath) => builder.Append(value, fieldPath);
    private static void Append(CanonicalIdentityWriter builder, double? value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, double? value, string? fieldPath) => builder.Append(value, fieldPath);
    private static void Append(CanonicalIdentityWriter builder, double value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, double value, string? fieldPath) => builder.Append(value, fieldPath);
    private static void Append(CanonicalIdentityWriter builder, DateOnly value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, Enum value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, Enum value, string? fieldPath) => builder.Append(value, fieldPath);

    private sealed class CanonicalIdentityWriter : IDisposable
    {
        private static readonly UTF8Encoding StrictUtf8 = new(false, true);
        private readonly IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        private readonly byte[] buffer = ArrayPool<byte>.Shared.Rent(4_096);
        private readonly CancellationToken cancellationToken;
        private readonly string schema;
        private readonly IdentityTraceBuilder? trace;
        private int unnamedTraceFieldCount;
        private bool finished;

        public CanonicalIdentityWriter(string schema, CancellationToken cancellationToken, IdentityTraceBuilder? trace = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(schema);
            this.schema = schema;
            this.cancellationToken = cancellationToken;
            this.trace = trace;
            Append(schema, "$schema");
        }

        public void Append(string? value) => Append(value, null);

        public void Append(string? value, string? fieldPath)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (value is null)
            {
                WriteNull("System.String", fieldPath);
                return;
            }
            int byteCount = StrictUtf8.GetByteCount(value);
            string path = ResolvePath(fieldPath);
            if (trace is not null)
            {
                trace.EnsureCanRecord(path, byteCount);
                byte[] payload = StrictUtf8.GetBytes(value);
                WriteField(1, payload, "System.String", path, value);
                return;
            }
            WriteHeader(1, byteCount);
            Encoder encoder = StrictUtf8.GetEncoder();
            int offset = 0;
            bool completed;
            do
            {
                cancellationToken.ThrowIfCancellationRequested();
                encoder.Convert(value.AsSpan(offset), buffer, true, out int charsUsed, out int bytesUsed, out completed);
                hash.AppendData(buffer.AsSpan(0, bytesUsed));
                offset += charsUsed;
                if (!completed && charsUsed == 0 && bytesUsed == 0)
                    throw new InvalidOperationException("Canonical identity encoder made no progress.");
            } while (!completed);
        }

        public void Append(int? value) => Append(value, null);

        public void Append(int? value, string? fieldPath)
        {
            if (value.HasValue) AppendInt32(value.Value, "System.Nullable<System.Int32>", fieldPath);
            else WriteNull("System.Nullable<System.Int32>", fieldPath);
        }

        public void Append(int value) => Append(value, null);

        public void Append(int value, string? fieldPath) => AppendInt32(value, "System.Int32", fieldPath);

        private void AppendInt32(int value, string declaredType, string? fieldPath)
        {
            Span<byte> bytes = stackalloc byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
            WriteField(2, bytes, declaredType, fieldPath, value.ToString(CultureInfo.InvariantCulture));
        }

        public void Append(long value) => Append(value, null);

        public void Append(long value, string? fieldPath)
        {
            Span<byte> bytes = stackalloc byte[sizeof(long)];
            BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
            WriteField(3, bytes, "System.Int64", fieldPath, value.ToString(CultureInfo.InvariantCulture));
        }

        public void Append(bool value) => Append(value, null);

        public void Append(bool value, string? fieldPath)
        {
            Span<byte> bytes = stackalloc byte[1];
            bytes[0] = value ? (byte)1 : (byte)0;
            WriteField(4, bytes, "System.Boolean", fieldPath, value ? "true" : "false");
        }

        public void Append(double? value) => Append(value, null);

        public void Append(double? value, string? fieldPath)
        {
            if (value.HasValue) AppendDouble(value.Value, "System.Nullable<System.Double>", fieldPath);
            else WriteNull("System.Nullable<System.Double>", fieldPath);
        }

        public void Append(double value) => Append(value, null);

        public void Append(double value, string? fieldPath) => AppendDouble(value, "System.Double", fieldPath);

        private void AppendDouble(double value, string declaredType, string? fieldPath)
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value), "Identity numeric fields must be finite.");
            double canonicalValue = value == 0d ? 0d : value;
            Span<byte> bytes = stackalloc byte[sizeof(long)];
            BinaryPrimitives.WriteInt64LittleEndian(bytes, BitConverter.DoubleToInt64Bits(canonicalValue));
            WriteField(5, bytes, declaredType, fieldPath, canonicalValue.ToString("R", CultureInfo.InvariantCulture));
        }

        public void Append(DateOnly value)
            => Append(value, null);

        public void Append(DateOnly value, string? fieldPath)
        {
            Span<byte> bytes = stackalloc byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, value.DayNumber);
            WriteField(7, bytes, "System.DateOnly", fieldPath, value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        public void Append(Enum value)
            => Append(value, null);

        public void Append(Enum value, string? fieldPath)
        {
            Span<byte> bytes = stackalloc byte[sizeof(int)];
            int numericValue = Convert.ToInt32(value, CultureInfo.InvariantCulture);
            BinaryPrimitives.WriteInt32LittleEndian(bytes, numericValue);
            string? typeName = value.GetType().FullName;
            WriteField(6, bytes, typeName ?? value.GetType().Name, fieldPath, value + " (" + numericValue.ToString(CultureInfo.InvariantCulture) + ")");
        }

        public string Finish()
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (finished) throw new InvalidOperationException("Canonical identity is already finalized.");
            finished = true;
            return schema + ":" + Convert.ToHexStringLower(hash.GetHashAndReset());
        }

        public void Dispose()
        {
            hash.Dispose();
            ArrayPool<byte>.Shared.Return(buffer);
        }

        private void WriteNull(string declaredType, string? fieldPath)
        {
            string path = ResolvePath(fieldPath);
            trace?.Record(path, declaredType, 0, ReadOnlySpan<byte>.Empty, "null");
            WriteHeader(0, 0);
        }

        private void WriteField(byte type, ReadOnlySpan<byte> value, string declaredType, string? fieldPath, string canonicalValue)
        {
            string path = ResolvePath(fieldPath);
            trace?.Record(path, declaredType, type, value, canonicalValue);
            WriteHeader(type, value.Length);
            hash.AppendData(value);
        }

        private string ResolvePath(string? fieldPath) =>
            trace is null ? string.Empty : fieldPath ?? "$field[" + unnamedTraceFieldCount++.ToString(CultureInfo.InvariantCulture) + "]";

        private void WriteHeader(byte type, int length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Span<byte> header = stackalloc byte[1 + sizeof(int)];
            header[0] = type;
            BinaryPrimitives.WriteInt32LittleEndian(header[1..], length);
            hash.AppendData(header);
        }
    }
}
