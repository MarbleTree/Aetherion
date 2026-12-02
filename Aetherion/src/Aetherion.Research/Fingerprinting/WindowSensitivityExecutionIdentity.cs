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

public static class WindowSensitivityExecutionIdentity
{
    public const string ExecutionPolicySchema = "aetherion.a2.window-sensitivity-execution-policy.v1";
    public const string NumericalResultSchema = "aetherion.a2.window-sensitivity-numerical-result.v1";
    public const string ResultContentSchema = "aetherion.a2.window-sensitivity-result-content.v1";

    public static string CalculateExecutionPolicyIdentity(
        WindowSensitivitySpecification specification,
        string preflightIdentity,
        WindowSensitivityExecutionResourcePolicy policy,
        NumericalDependencyEvidence dependencyEvidence,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentException.ThrowIfNullOrWhiteSpace(preflightIdentity);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(dependencyEvidence);
        using CanonicalIdentityWriter builder = new(ExecutionPolicySchema, cancellationToken);
        Append(builder, specification.SpecificationIdentity);
        Append(builder, preflightIdentity);
        Append(builder, specification.NumericSettings.AbsoluteTolerance);
        Append(builder, specification.NumericSettings.RelativeTolerance);
        Append(builder, specification.NumericSettings.RandomSeed);
        Append(builder, specification.NumericSettings.MissingValuePolicyIdentifier);
        Append(builder, specification.NumericSettings.InfiniteValuePolicyIdentifier);
        Append(builder, specification.NumericSettings.MaximumWorkUnits);
        Append(builder, specification.NumericSettings.MaximumMemoryBytes);
        Append(builder, specification.NumericSettings.EffectiveMaximumMemoryBytes);
        Append(builder, specification.NumericSettings.MaximumExecutionMilliseconds);
        AppendDependencyEvidence(builder, dependencyEvidence);
        Append(builder, policy.MaximumConfigurationAttempts);
        Append(builder, policy.MaximumAdapterInvocations);
        Append(builder, policy.MaximumTensorSpaceOperations);
        Append(builder, policy.MaximumRetainedSeriesValues);
        Append(builder, policy.MaximumReconstructedPreparationEntries);
        Append(builder, policy.MaximumComparisonRecords);
        Append(builder, policy.MaximumComparisonPoints);
        Append(builder, policy.MaximumC01MatchedPoints);
        Append(builder, policy.MaximumC03PairSpecificPoints);
        Append(builder, policy.MaximumC03PrimaryPoints);
        Append(builder, policy.MaximumAggregateRecords);
        Append(builder, policy.MaximumAggregateOriginSlots);
        Append(builder, policy.MaximumDiagnosticReferences);
        Append(builder, policy.MaximumWarningReferences);
        Append(builder, policy.MaximumAuthoritativePreflightRevalidationEntries);
        Append(builder, policy.MaximumFittingSnapshotDecimalValues);
        Append(builder, policy.MaximumWarmupDecimalValues);
        Append(builder, policy.MaximumRetainedOriginalSeriesValues);
        Append(builder, policy.MaximumRealizedSupportRecords);
        Append(builder, policy.MaximumRealizedSupportPointRecords);
        Append(builder, policy.MaximumRealizedSupportOperandOccurrences);
        Append(builder, policy.MaximumSourceMappingReferenceOccurrences);
        Append(builder, policy.MaximumMetricRecords);
        Append(builder, policy.MaximumComparisonMetricRecords);
        Append(builder, policy.MaximumC02MetricRecords);
        Append(builder, policy.MaximumC02ScalarValueOccurrences);
        Append(builder, policy.MaximumScalarValueOccurrences);
        Append(builder, policy.MaximumC03ComparisonOperandOccurrences);
        Append(builder, policy.MaximumC03PrimaryPairOperandOccurrences);
        Append(builder, policy.MaximumC03MeanRecords);
        Append(builder, policy.MaximumC01MatchedRmsOperations);
        Append(builder, policy.MaximumLocalTransformationContextIdentityCalculations);
        Append(builder, policy.MaximumC01RmsScratchValueOccurrences);
        Append(builder, policy.MaximumPeakTemporarySupportIndexOperandEntries);
        Append(builder, policy.MaximumPeakC01RmsScratchValues);
        Append(builder, policy.MaximumPeakC01RmsScratchEntries);
        Append(builder, policy.MaximumPeakC01DirectionScratchEntries);
        Append(builder, policy.MaximumPeakC03MeanScratchValues);
        Append(builder, policy.MaximumPeakAggregateScratchEntries);
        Append(builder, policy.MaximumIdentityEncodingBufferBytes);
        Append(builder, "sequential-window-major-candidate-major-v1");
        return builder.Finish();
    }

    public static string CalculateNumericalResultIdentity(
        WindowSensitivitySpecification specification,
        string preflightIdentity,
        IReadOnlyList<WindowSensitivityCandidateExecution> candidates,
        IReadOnlyList<WindowSensitivityAggregateRecord> aggregates,
        NumericalDependencyEvidence dependencyEvidence,
        CancellationToken cancellationToken = default)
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
        using CanonicalIdentityWriter builder = new(NumericalResultSchema, cancellationToken);
        Append(builder, specification.SpecificationIdentity);
        Append(builder, preflightIdentity);
        AppendDependencyEvidence(builder, dependencyEvidence);
        Append(builder, candidates.Count);
        foreach (WindowSensitivityCandidateExecution candidate in candidates)
        {
            Append(builder, candidate.Preflight.Origin.ScheduleOrdinal);
            Append(builder, candidate.Preflight.Origin.SessionDate);
            Append(builder, candidate.Configurations.Length);
            foreach (WindowSensitivityCellExecution cell in candidate.Configurations)
            {
                Append(builder, cell.Status);
                Append(builder, cell.FailureCode);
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
                    AppendDiagnostics(builder, metric.NumericalDiagnostics);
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
        Append(builder, aggregates.Count);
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
        Append(builder, numericContext.MaximumWorkUnits);
        Append(builder, numericContext.MaximumMemoryMegabytes);
        Append(builder, numericContext.MaximumWallClockTime.HasValue);
        if (numericContext.MaximumWallClockTime.HasValue) Append(builder, numericContext.MaximumWallClockTime.Value.Ticks);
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

    private static void AppendDependencyEvidence(CanonicalIdentityWriter builder, NumericalDependencyEvidence evidence)
    {
        Append(builder, evidence.SourceCommit);
        Append(builder, evidence.SourceEvidenceProvenance);
        Append(builder, evidence.BuildTimeSourceWorkingTreeClean);
        Append(builder, evidence.CorePackageIdentity);
        Append(builder, evidence.CorePackageArchiveSha256);
        Append(builder, evidence.CoreResolvedPackageSha256);
        Append(builder, evidence.SignalProcessingPackageIdentity);
        Append(builder, evidence.SignalProcessingPackageArchiveSha256);
        Append(builder, evidence.SignalProcessingResolvedPackageSha256);
        Append(builder, evidence.CoreAssembly.AssemblyIdentity);
        Append(builder, evidence.CoreAssembly.Sha256);
        Append(builder, evidence.SignalProcessingAssembly.AssemblyIdentity);
        Append(builder, evidence.SignalProcessingAssembly.Sha256);
        Append(builder, evidence.RuntimeDescription);
        Append(builder, evidence.ProcessArchitecture);
        Append(builder, evidence.OperatingSystemArchitecture);
    }

    public static string CalculateResultContentIdentity(
        string numericalResultIdentity,
        WindowSensitivityExecutionLifecycleStatus lifecycleStatus,
        IReadOnlyList<WindowSensitivityCandidateExecution> candidates,
        IReadOnlyList<WindowSensitivityAggregateRecord> aggregates,
        IReadOnlyList<string> failureCodes,
        CancellationToken cancellationToken = default,
        IReadOnlyList<WindowSensitivityNumericalOperationEvidence>? operationEvidence = null)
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
        using CanonicalIdentityWriter builder = new(ResultContentSchema, cancellationToken);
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
        CancellationToken cancellationToken = default)
    {
        using CanonicalIdentityWriter builder = new("aetherion.a2.window-realized-support.v1", cancellationToken);
        Append(builder, expected.ExpectedSupportIdentity);
        Append(builder, state);
        Append(builder, reason);
        Append(builder, points.Length);
        foreach (WindowSensitivityRealizedSupportPoint point in points)
        {
            Append(builder, point.AuthoritativeKey);
            Append(builder, point.Operands.Length);
            foreach (WindowSensitivityRealizedOperand operand in point.Operands)
            {
                Append(builder, operand.Expected.ConfigurationIndex);
                Append(builder, operand.LocalIndex);
                Append(builder, operand.Value);
            }
            Append(builder, point.EvaluatedValues.Length);
            foreach (WindowSensitivityRealizedConfigurationValue value in point.EvaluatedValues)
            {
                Append(builder, value.ConfigurationIndex);
                Append(builder, value.ResultSeriesLocalIndex);
                Append(builder, value.Value);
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
        AppendDiagnostics(builder, metric.NumericalDiagnostics);
    }

    private static void AppendNumericContext(CanonicalIdentityWriter builder, EffectiveDescriptiveNumericContext? context)
    {
        Append(builder, context is not null);
        if (context is null) return;
        Append(builder, context.Seed);
        Append(builder, context.AbsoluteTolerance);
        Append(builder, context.RelativeTolerance);
        Append(builder, context.MaximumWorkUnits);
        Append(builder, context.MaximumMemoryMegabytes);
        Append(builder, context.MaximumWallClockTime.HasValue);
        if (context.MaximumWallClockTime.HasValue) Append(builder, context.MaximumWallClockTime.Value.Ticks);
        Append(builder, context.MissingValuePolicy);
        Append(builder, context.InfiniteValuePolicy);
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
    private static void Append(CanonicalIdentityWriter builder, int? value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, int value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, long value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, bool value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, double? value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, double value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, DateOnly value) => builder.Append(value);
    private static void Append(CanonicalIdentityWriter builder, Enum value) => builder.Append(value);

    private sealed class CanonicalIdentityWriter : IDisposable
    {
        private static readonly UTF8Encoding StrictUtf8 = new(false, true);
        private readonly IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        private readonly byte[] buffer = ArrayPool<byte>.Shared.Rent(4_096);
        private readonly CancellationToken cancellationToken;
        private readonly string schema;
        private bool finished;

        public CanonicalIdentityWriter(string schema, CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(schema);
            this.schema = schema;
            this.cancellationToken = cancellationToken;
            Append(schema);
        }

        public void Append(string? value)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (value is null)
            {
                WriteHeader(0, 0);
                return;
            }
            int byteCount = StrictUtf8.GetByteCount(value);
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

        public void Append(int? value)
        {
            if (value.HasValue) Append(value.Value);
            else WriteHeader(0, 0);
        }

        public void Append(int value)
        {
            Span<byte> bytes = stackalloc byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
            WriteField(2, bytes);
        }

        public void Append(long value)
        {
            Span<byte> bytes = stackalloc byte[sizeof(long)];
            BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
            WriteField(3, bytes);
        }

        public void Append(bool value)
        {
            Span<byte> bytes = stackalloc byte[1];
            bytes[0] = value ? (byte)1 : (byte)0;
            WriteField(4, bytes);
        }

        public void Append(double? value)
        {
            if (value.HasValue) Append(value.Value);
            else WriteHeader(0, 0);
        }

        public void Append(double value)
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value), "Identity numeric fields must be finite.");
            Span<byte> bytes = stackalloc byte[sizeof(long)];
            BinaryPrimitives.WriteInt64LittleEndian(bytes, BitConverter.DoubleToInt64Bits(value == 0d ? 0d : value));
            WriteField(5, bytes);
        }

        public void Append(DateOnly value)
        {
            Span<byte> bytes = stackalloc byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, value.DayNumber);
            WriteField(7, bytes);
        }

        public void Append(Enum value)
        {
            Span<byte> bytes = stackalloc byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, Convert.ToInt32(value, CultureInfo.InvariantCulture));
            WriteField(6, bytes);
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

        private void WriteField(byte type, ReadOnlySpan<byte> value)
        {
            WriteHeader(type, value.Length);
            hash.AppendData(value);
        }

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
