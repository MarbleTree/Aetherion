using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using Aetherion.Analysis.TensorSpace;
using Aetherion.Application.HistoricalData;
using Aetherion.Domain.Entities;
using Aetherion.MarketData.Historical;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;
using TensorSpace.Core.Execution;

namespace Aetherion.Application.Research.Historical;

public sealed class DescriptiveExperimentExecutionWorkflow
{
    private const int MaximumDiagnosticCodesPerConfiguration = 64;
    private readonly ObservationDomainPreparationWorkflow preparationWorkflow = new();
    private readonly INumericalDependencyEvidenceProvider dependencyEvidenceProvider;
    private readonly Action<string, CancellationToken>? cancellationCheckpoint;
    private readonly Func<string, DescriptiveExperimentOperationKind, SignalTransformationResult, NumericContext, CancellationToken, DescriptiveMetricOperationResult>? operationExecutor;
    private readonly Func<IReadOnlyList<double>, string, NumericContext, CancellationToken, DescriptiveScalarStatisticsResult>? aggregationStatisticsAnalyzer;
    private readonly Func<DescriptiveExperimentSpecification, bool>? supportedSpecificationValidator;

    public DescriptiveExperimentExecutionWorkflow()
        : this(new TensorSpaceNumericalDependencyEvidenceProvider(), null, null)
    {
    }

    internal DescriptiveExperimentExecutionWorkflow(
        INumericalDependencyEvidenceProvider dependencyEvidenceProvider,
        Action<string, CancellationToken>? cancellationCheckpoint = null,
        Func<string, DescriptiveExperimentOperationKind, SignalTransformationResult, NumericContext, CancellationToken, DescriptiveMetricOperationResult>? operationExecutor = null,
        Func<IReadOnlyList<double>, string, NumericContext, CancellationToken, DescriptiveScalarStatisticsResult>? aggregationStatisticsAnalyzer = null,
        Func<DescriptiveExperimentSpecification, bool>? supportedSpecificationValidator = null)
    {
        ArgumentNullException.ThrowIfNull(dependencyEvidenceProvider);
        this.dependencyEvidenceProvider = dependencyEvidenceProvider;
        this.cancellationCheckpoint = cancellationCheckpoint;
        this.operationExecutor = operationExecutor;
        this.aggregationStatisticsAnalyzer = aggregationStatisticsAnalyzer;
        this.supportedSpecificationValidator = supportedSpecificationValidator;
    }

    public async Task<DescriptiveExperimentExecutionResult> ExecuteAsync(
        DescriptiveExperimentExecutionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        DescriptiveExperimentPreflightResult preflight = request.Preflight;
        DescriptiveExperimentCohort cohort = preflight.Cohort!;
        DescriptiveExperimentSpecification specification = preflight.Specification;
        CheckCancellation(cancellationToken, "before-validation");
        if (!(supportedSpecificationValidator ?? ValidateSupportedSpecification)(specification))
        {
            return FailedBeforeExecution(cohort, request.EffectiveExecutionLimits, "unsupported_experiment_policy", cancellationToken);
        }

        if (!TryCalculateResourceBounds(cohort, request.EffectiveExecutionLimits, out string? resourceError))
        {
            return FailedBeforeExecution(cohort, request.EffectiveExecutionLimits, resourceError!, cancellationToken);
        }

        CheckCancellation(cancellationToken, "before-dependency-verification");
        NumericalDependencyEvidence evidence;
        try
        {
            evidence = await dependencyEvidenceProvider.VerifyAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (NumericalDependencyVerificationException exception)
        {
            return FailedBeforeExecution(cohort, request.EffectiveExecutionLimits, "dependency_verification." + exception.Code, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return FailedBeforeExecution(cohort, request.EffectiveExecutionLimits, "dependency_verification.unavailable", cancellationToken);
        }

        CheckCancellation(cancellationToken, "after-dependency-verification");
        if (!string.Equals(evidence.SourceCommit, specification.NumericalDependency.SourceCommit, StringComparison.Ordinal)
            || !string.Equals(evidence.CorePackageIdentity, specification.NumericalDependency.CorePackageIdentity, StringComparison.Ordinal)
            || !string.Equals(evidence.SignalProcessingPackageIdentity, specification.NumericalDependency.SignalProcessingPackageIdentity, StringComparison.Ordinal))
        {
            return FailedBeforeExecution(cohort, request.EffectiveExecutionLimits, "dependency_verification.baseline_mismatch", cancellationToken, evidence);
        }

        CheckCancellation(cancellationToken, "before-source-admission");
        DescriptiveExperimentPreflightExecutionContext? executionContext = preflight.ExecutionContext;
        if (executionContext is null)
        {
            return FailedBeforeExecution(cohort, request.EffectiveExecutionLimits, "authoritative_preflight_context_unavailable", cancellationToken, evidence);
        }

        HistoricalDatasetStoredImport imported = executionContext.Imported;
        string? sourceMismatch = DescriptiveExperimentPreflightWorkflow.FindSourceReferenceMismatch(imported, specification);
        if (sourceMismatch is not null)
        {
            return FailedBeforeExecution(cohort, request.EffectiveExecutionLimits, "source_integrity." + sourceMismatch, cancellationToken, evidence);
        }

        ObservationDomainPreparationRequest admissionRequest = DescriptiveExperimentPreflightWorkflow.CreateAdmissionRequest(
            executionContext.HistoricalDataStoreDirectory,
            specification);
        ObservationDomainPreparationResult? admissionFailure = preparationWorkflow.TryCreateAdmittedDataset(
            imported,
            admissionRequest,
            cancellationToken,
            out HistoricalResearchDataset? authoritativeDataset);
        CheckCancellation(cancellationToken, "after-source-admission");
        if (admissionFailure is not null || authoritativeDataset is null)
        {
            return FailedBeforeExecution(cohort, request.EffectiveExecutionLimits, "source_admission_revalidation_failed", cancellationToken, evidence);
        }

        List<DateOnly> authoritativeDates;
        try
        {
            authoritativeDates = DescriptiveExperimentPreflightWorkflow.EnumerateCandidateDates(
                authoritativeDataset.Calendar,
                specification.OriginSchedule,
                cohort.EffectiveResourcePolicy,
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (DescriptiveExperimentPreflightWorkflow.DescriptiveExperimentResourceLimitException)
        {
            return FailedBeforeExecution(cohort, request.EffectiveExecutionLimits, "authoritative_schedule_resource_limit", cancellationToken, evidence);
        }
        catch (Exception exception) when (exception is NotSupportedException or ArgumentOutOfRangeException)
        {
            return FailedBeforeExecution(cohort, request.EffectiveExecutionLimits, "authoritative_schedule_unsupported", cancellationToken, evidence);
        }

        CheckCancellation(cancellationToken, "during-cohort-validation");
        if (!authoritativeDates.SequenceEqual(cohort.CandidateOrigins.Select(candidate => candidate.ScheduledOriginDate)))
        {
            return FailedBeforeExecution(cohort, request.EffectiveExecutionLimits, "authoritative_schedule_mismatch", cancellationToken, evidence);
        }

        try
        {
            DescriptiveExperimentCohort validatedCohort = DescriptiveExperimentCohort.Create(
                specification,
                cohort.EffectiveResourcePolicy,
                authoritativeDates,
                cohort.CandidateOrigins,
                cancellationToken);
            if (!string.Equals(validatedCohort.CohortIdentity, cohort.CohortIdentity, StringComparison.Ordinal))
            {
                return FailedBeforeExecution(cohort, request.EffectiveExecutionLimits, "cohort_identity_mismatch", cancellationToken, evidence);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (ArgumentException)
        {
            return FailedBeforeExecution(cohort, request.EffectiveExecutionLimits, "cohort_contract_revalidation_failed", cancellationToken, evidence);
        }

        string? supportFailure = ValidateAllReconstructedSupport(
            executionContext,
            authoritativeDataset,
            admissionRequest,
            specification,
            cohort,
            cancellationToken);
        if (supportFailure is not null)
        {
            return FailedBeforeExecution(cohort, request.EffectiveExecutionLimits, supportFailure, cancellationToken, evidence);
        }

        CheckCancellation(cancellationToken, "after-cohort-validation");
        NumericContext numericContext = specification.NumericSettings.CreateNumericContext(cancellationToken);
        List<DescriptiveExperimentCandidateExecution> executionRecords = [];
        List<string> failureCodes = [];
        int adapterInvocationCount = 0;
        int retainedDiagnosticCount = 0;
        long retainedDiagnosticWarningReferenceCount = 0;
        for (int candidateIndex = 0; candidateIndex < cohort.CandidateOrigins.Length; candidateIndex++)
        {
            CheckCancellation(cancellationToken, "between-origins");
            DescriptiveExperimentCandidateOrigin candidate = cohort.CandidateOrigins[candidateIndex];
            List<DescriptiveExperimentConfigurationExecution> configurationRecords = [];
            for (int configurationIndex = 0; configurationIndex < candidate.Configurations.Length; configurationIndex++)
            {
                CheckCancellation(cancellationToken, "between-configurations");
                DescriptiveExperimentConfigurationPreflight configPreflight = candidate.Configurations[configurationIndex];
                if (configPreflight.EligibilityStatus == DescriptiveExperimentEligibilityStatus.Excluded)
                {
                    configurationRecords.Add(new DescriptiveExperimentConfigurationExecution(
                        configPreflight,
                        ConfigurationExecutionStatus.NotAttemptedPreflightExcluded,
                        null,
                        [],
                        []));
                    continue;
                }

                ObservationDomainPreparationRequest configurationRequest = DescriptiveExperimentPreflightWorkflow.CreateConfigurationRequest(
                    executionContext.HistoricalDataStoreDirectory,
                    specification,
                    admissionRequest,
                    candidate.ScheduledOriginDate,
                    candidate.InformationCutoffUtc,
                    specification.Configurations[configurationIndex]);
                ObservationDomainPreparationResult prepared = preparationWorkflow.PrepareAdmittedDatasetForPreflight(
                    authoritativeDataset,
                    configurationRequest,
                    cancellationToken);
                CheckCancellation(cancellationToken, "after-input-reconstruction");
                if (prepared.Status != ObservationDomainPreparationStatus.Ready || prepared.Series is null
                    || !ReconstructedSupportMatches(candidate, configPreflight, prepared.Series, cancellationToken))
                {
                    string code = prepared.Status == ObservationDomainPreparationStatus.Ready
                        ? "fitting_support_reconstruction_mismatch"
                        : "fitting_input_reconstruction_failed";
                    configurationRecords.Add(new DescriptiveExperimentConfigurationExecution(
                        configPreflight,
                        ConfigurationExecutionStatus.Failed,
                        null,
                        [],
                        [code]));
                    failureCodes.Add("source_integrity." + code);
                    AppendStoppedConfigurations(configurationRecords, candidate, configurationIndex + 1);
                    executionRecords.Add(new DescriptiveExperimentCandidateExecution(candidate, configurationRecords));
                    AppendStoppedCandidates(executionRecords, cohort, candidateIndex + 1);
                    ExecutionCoverage stoppedCoverage = BuildCoverage(cohort, executionRecords, [], 0);
                    return FailedAfterExecution(
                        cohort,
                        executionRecords,
                        [],
                        [],
                        stoppedCoverage,
                        request.EffectiveExecutionLimits,
                        evidence,
                        failureCodes,
                        cancellationToken);
                }

                adapterInvocationCount = checked(adapterInvocationCount + 1);
                CheckCancellation(cancellationToken, "before-transformation");
                SignalTransformationAdapterResult transformed = TensorSpaceSignalTransformationAdapter.Transform(
                    prepared.Series,
                    specification.Configurations[configurationIndex].Transformation,
                    numericContext,
                    cancellationToken);
                CheckCancellation(cancellationToken, "after-transformation");
                if (!transformed.Succeeded || transformed.Result is null)
                {
                    string failureCode = "transformation." + transformed.Status.ToString().ToLowerInvariant();
                    ImmutableArray<SignalTransformationDiagnostic> transformationDiagnostics = BoundTransformationDiagnostics(transformed.Diagnostics);
                    ImmutableArray<string> diagnostics = BoundDiagnosticCodes(transformed.Diagnostics.Select(diagnostic => diagnostic.Code));
                    if (checked(retainedDiagnosticCount + transformationDiagnostics.Length) > request.EffectiveExecutionLimits.MaximumRetainedDiagnosticRecords)
                    {
                        transformationDiagnostics = [];
                        diagnostics = ["transformation_diagnostic_resource_limit_exceeded"];
                        failureCode = "transformation_diagnostic_resource_limit_exceeded";
                    }
                    else
                    {
                        retainedDiagnosticCount = checked(retainedDiagnosticCount + transformationDiagnostics.Length);
                    }

                    configurationRecords.Add(new DescriptiveExperimentConfigurationExecution(
                        configPreflight,
                        ConfigurationExecutionStatus.Failed,
                        null,
                        [],
                        diagnostics.IsEmpty ? [failureCode] : diagnostics,
                        transformationDiagnostics));
                    failureCodes.Add("configuration." + configPreflight.ExperimentIdentifier + "." + failureCode);
                    continue;
                }

                SignalTransformationResult transformation = transformed.Result;
                string? transformationDiagnosticLimitFailure = ValidateTransformationDiagnostics(
                    transformation,
                    request.EffectiveExecutionLimits,
                    ref retainedDiagnosticCount);
                if (transformationDiagnosticLimitFailure is not null)
                {
                    ImmutableArray<SignalTransformationDiagnostic> boundedDiagnostics = BoundTransformationDiagnostics(
                        transformation.Metadata.ExecutionDiagnostics);
                    if (checked(retainedDiagnosticCount + boundedDiagnostics.Length) > request.EffectiveExecutionLimits.MaximumRetainedDiagnosticRecords)
                    {
                        boundedDiagnostics = [];
                        transformationDiagnosticLimitFailure = "transformation_diagnostic_resource_limit_exceeded";
                    }
                    else
                    {
                        retainedDiagnosticCount = checked(retainedDiagnosticCount + boundedDiagnostics.Length);
                    }

                    configurationRecords.Add(new DescriptiveExperimentConfigurationExecution(
                        configPreflight,
                        ConfigurationExecutionStatus.Failed,
                        null,
                        [],
                        [transformationDiagnosticLimitFailure],
                        boundedDiagnostics));
                    failureCodes.Add("configuration." + configPreflight.ExperimentIdentifier + "." + transformationDiagnosticLimitFailure);
                    continue;
                }

                if (transformation.TransformedSignal.Count != 126 || transformation.ResidualSignal.Count != 126)
                {
                    configurationRecords.Add(new DescriptiveExperimentConfigurationExecution(
                        configPreflight,
                        ConfigurationExecutionStatus.Failed,
                        transformation,
                        [],
                        ["transformation.output_support_mismatch"]));
                    failureCodes.Add("numerical_integrity.transformation_output_support_mismatch");
                    AppendStoppedConfigurations(configurationRecords, candidate, configurationIndex + 1);
                    executionRecords.Add(new DescriptiveExperimentCandidateExecution(candidate, configurationRecords));
                    AppendStoppedCandidates(executionRecords, cohort, candidateIndex + 1);
                    ExecutionCoverage failedCoverage = BuildCoverage(cohort, executionRecords, [], 0);
                    return FailedAfterExecution(
                        cohort,
                        executionRecords,
                        [],
                        [],
                        failedCoverage,
                        request.EffectiveExecutionLimits,
                        evidence,
                        failureCodes,
                        cancellationToken);
                }

                List<DescriptiveExperimentOperationExecution> operationRecords = [];
                string? operationFailure = null;
                foreach (DescriptiveExperimentOperationKind operationKind in Enum.GetValues<DescriptiveExperimentOperationKind>())
                {
                    CheckCancellation(cancellationToken, "between-numerical-operations");
                    adapterInvocationCount = checked(adapterInvocationCount + 1);
                    DescriptiveMetricOperationResult operationResult = operationExecutor is null
                        ? ExecuteOperation(operationKind, transformation, numericContext, cancellationToken)
                        : operationExecutor(configPreflight.ExperimentIdentifier, operationKind, transformation, numericContext, cancellationToken);
                    CheckCancellation(cancellationToken, "after-numerical-operation");
                    string? diagnosticLimitFailure = ValidateOperationDiagnostics(
                        operationResult,
                        request.EffectiveExecutionLimits,
                        ref retainedDiagnosticCount,
                        ref retainedDiagnosticWarningReferenceCount);
                    if (diagnosticLimitFailure is not null)
                    {
                        operationFailure = diagnosticLimitFailure;
                        break;
                    }

                    operationRecords.Add(new DescriptiveExperimentOperationExecution(operationKind, operationResult));
                    if (!operationResult.Succeeded)
                    {
                        operationFailure = "numerical." + operationKind.ToString().ToLowerInvariant() + "." + (operationResult.ErrorCode ?? "failed");
                        break;
                    }
                }

                bool configurationSucceeded = operationFailure is null && operationRecords.Count == 4;
                string[] configurationDiagnostics = configurationSucceeded ? [] : [operationFailure ?? "numerical.operation_sequence_incomplete"];
                configurationRecords.Add(new DescriptiveExperimentConfigurationExecution(
                    configPreflight,
                    configurationSucceeded ? ConfigurationExecutionStatus.Succeeded : ConfigurationExecutionStatus.Failed,
                    transformation,
                    operationRecords,
                    configurationDiagnostics));
                if (!configurationSucceeded)
                {
                    failureCodes.Add("configuration." + configPreflight.ExperimentIdentifier + "." + configurationDiagnostics[0]);
                }
            }

            executionRecords.Add(new DescriptiveExperimentCandidateExecution(candidate, configurationRecords));
        }

        CheckCancellation(cancellationToken, "before-comparison");
        List<PairedComparisonResult> comparisons = [];
        try
        {
            BuildComparisons(cohort, executionRecords, specification.DirectionClassificationPolicy, comparisons, cancellationToken);
        }
        catch (ComparisonSupportIntegrityException exception)
        {
            failureCodes.Add("comparison_integrity." + exception.Code);
            ExecutionCoverage failedCoverage = BuildCoverage(cohort, executionRecords, comparisons, 0);
            return FailedAfterExecution(
                cohort,
                executionRecords,
                comparisons,
                [],
                failedCoverage,
                request.EffectiveExecutionLimits,
                evidence,
                failureCodes,
                cancellationToken);
        }

        CheckCancellation(cancellationToken, "before-aggregation");
        DescriptiveExperimentAggregationBuildResult aggregation = DescriptiveExperimentAggregation.Build(
            cohort,
            executionRecords,
            comparisons,
            numericContext,
            request.EffectiveExecutionLimits,
            cancellationToken,
            cancellationCheckpoint,
            aggregationStatisticsAnalyzer);
        CheckCancellation(cancellationToken, "after-aggregation");
        adapterInvocationCount = checked(adapterInvocationCount + aggregation.StatisticsOperationCount);
        retainedDiagnosticCount = checked(retainedDiagnosticCount + aggregation.DiagnosticReferenceCount);
        retainedDiagnosticWarningReferenceCount = checked(
            retainedDiagnosticWarningReferenceCount + aggregation.DiagnosticWarningReferenceCount);
        failureCodes.AddRange(aggregation.FailureCodes);
        ImmutableArray<DescriptiveMetricAggregate> aggregates = aggregation.Aggregates;
        bool comparisonFailure = comparisons.Any(comparison => comparison.Metrics.Any(metric => metric.Status == ComparisonMetricStatus.CalculationFailure));
        if (comparisonFailure) failureCodes.Add("comparison_metric_calculation_failure");
        ExperimentExecutionLifecycleStatus lifecycle = failureCodes.Count == 0
            ? ExperimentExecutionLifecycleStatus.Completed
            : ExperimentExecutionLifecycleStatus.CompletedWithFailures;
        ExecutionCoverage coverage = BuildCoverage(cohort, executionRecords, comparisons, CountPrimaryRealizedOrigins(cohort, executionRecords));
        if (adapterInvocationCount > request.EffectiveExecutionLimits.MaximumNumericalAdapterInvocations)
        {
            failureCodes.Add("execution_adapter_invocation_limit_exceeded");
            lifecycle = ExperimentExecutionLifecycleStatus.Failed;
        }

        CheckCancellation(cancellationToken, "before-identity-generation");
        ExperimentExecutionPolicyIdentity executionPolicyIdentity = DescriptiveExperimentExecutionIdentity.CalculateExecutionPolicyIdentity(
            specification,
            cohort,
            request.EffectiveExecutionLimits,
            cancellationToken);
        NumericalResultIdentity numericalResultIdentity = DescriptiveExperimentExecutionIdentity.CalculateNumericalResultIdentity(
            specification,
            executionRecords,
            aggregates,
            evidence,
            cancellationToken);
        ResultContentIdentity resultContentIdentity = DescriptiveExperimentExecutionIdentity.CalculateResultContentIdentity(
            lifecycle,
            cohort,
            executionRecords,
            comparisons,
            aggregates,
            coverage,
            executionPolicyIdentity,
            numericalResultIdentity,
            failureCodes,
            cancellationToken);
        CheckCancellation(cancellationToken, "before-final-publication");
        return new DescriptiveExperimentExecutionResult(
            lifecycle,
            cohort,
            executionRecords,
            comparisons,
            aggregates,
            coverage,
            evidence,
            executionPolicyIdentity,
            numericalResultIdentity,
            resultContentIdentity,
            failureCodes,
            Guid.NewGuid());
    }

    private string? ValidateAllReconstructedSupport(
        DescriptiveExperimentPreflightExecutionContext context,
        HistoricalResearchDataset dataset,
        ObservationDomainPreparationRequest admissionRequest,
        DescriptiveExperimentSpecification specification,
        DescriptiveExperimentCohort cohort,
        CancellationToken cancellationToken)
    {
        ImmutableArray<HistoricalDatasetObservation> sourceObservations = context.Imported.Result.Observations;
        foreach (DescriptiveExperimentCandidateOrigin candidate in cohort.CandidateOrigins)
        {
            CheckCancellation(cancellationToken, "during-cohort-validation");
            int originIndex = DescriptiveExperimentPreflightWorkflow.FindObservationIndex(sourceObservations, candidate.ScheduledOriginDate);
            if (originIndex < 0)
            {
                if (!IsFullyExcludedFor(candidate, "origin_observation_missing")) return "cohort_origin_disposition_mismatch";
                continue;
            }

            HistoricalDatasetObservation origin = sourceObservations[originIndex];
            DateTimeOffset? expectedCutoff = null;
            if (specification.AdmissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime)
            {
                if (!origin.DataAvailableAtUtc.HasValue || origin.DataAvailableAtUtc.Value.Offset != TimeSpan.Zero)
                {
                    if (!IsFullyExcludedFor(candidate, "origin_cutoff_evidence_missing")) return "cohort_cutoff_disposition_mismatch";
                    continue;
                }

                expectedCutoff = origin.DataAvailableAtUtc.Value;
            }

            if (candidate.InformationCutoffUtc != expectedCutoff) return "cohort_information_cutoff_mismatch";
            List<ObservationDomainSeries> eligibleSeries = [];
            List<string> fittingIdentities = [];
            foreach (DescriptiveExperimentConfiguration configuration in specification.Configurations)
            {
                CheckCancellation(cancellationToken, "during-cohort-validation");
                int index = Array.IndexOf(DescriptiveExperimentConfiguration.FixedMatrix.ToArray(), configuration);
                DescriptiveExperimentConfigurationPreflight record = candidate.Configurations[index];
                ObservationDomainPreparationRequest configurationRequest = DescriptiveExperimentPreflightWorkflow.CreateConfigurationRequest(
                    context.HistoricalDataStoreDirectory,
                    specification,
                    admissionRequest,
                    candidate.ScheduledOriginDate,
                    expectedCutoff,
                    configuration);
                ObservationDomainPreparationResult prepared = preparationWorkflow.PrepareAdmittedDatasetForPreflight(
                    dataset,
                    configurationRequest,
                    cancellationToken);
                if (prepared.Status == ObservationDomainPreparationStatus.Ready && prepared.Series is not null)
                {
                    if (record.EligibilityStatus != DescriptiveExperimentEligibilityStatus.Eligible) return "cohort_eligibility_mismatch";
                    string fittingIdentity = DescriptiveExperimentSupportFingerprinter.CalculateFittingSupportIdentity(prepared.Series, cancellationToken);
                    string warmupIdentity = DescriptiveExperimentSupportFingerprinter.CalculateWarmupSupportIdentity(prepared.Series, cancellationToken);
                    (ImmutableArray<string> Codes, bool Truncated) diagnostics = DescriptiveExperimentPreflightWorkflow.SummarizeDiagnosticCodes(
                        prepared.Series.Diagnostics.Select(diagnostic => diagnostic.Code));
                    if (record.PreparationStatusCode != "Ready"
                        || record.FittingSupportIdentity != fittingIdentity
                        || record.WarmupSupportIdentity != warmupIdentity
                        || !record.DiagnosticCodes.SequenceEqual(diagnostics.Codes)
                        || record.DiagnosticCodesTruncated != diagnostics.Truncated)
                    {
                        return "cohort_support_identity_mismatch";
                    }

                    eligibleSeries.Add(prepared.Series);
                    fittingIdentities.Add(fittingIdentity);
                }
                else
                {
                    if (record.EligibilityStatus != DescriptiveExperimentEligibilityStatus.Excluded
                        || !DescriptiveExperimentPreflightWorkflow.IsCandidateExclusion(prepared.Status)
                        || record.PreparationStatusCode != prepared.Status.ToString()
                        || record.ExclusionReasonCode != DescriptiveExperimentPreflightWorkflow.MapCandidateReason(prepared.Status))
                    {
                        return "cohort_configuration_eligibility_mismatch";
                    }

                    (ImmutableArray<string> Codes, bool Truncated) diagnostics = DescriptiveExperimentPreflightWorkflow.SummarizeDiagnosticCodes(
                        prepared.Diagnostics.Select(diagnostic => diagnostic.Code));
                    if (!record.DiagnosticCodes.SequenceEqual(diagnostics.Codes)
                        || record.DiagnosticCodesTruncated != diagnostics.Truncated)
                    {
                        return "cohort_configuration_diagnostic_mismatch";
                    }

                    string? expectedFittingIdentity = eligibleSeries.Count == 0
                        ? null
                        : DescriptiveExperimentSupportFingerprinter.CalculateFittingSupportIdentity(eligibleSeries[0], cancellationToken);
                    if (record.FittingSupportIdentity != expectedFittingIdentity || record.WarmupSupportIdentity is not null)
                    {
                        return "cohort_excluded_support_mismatch";
                    }
                }
            }

            if (!DescriptiveExperimentPreflightWorkflow.ValidateFittingSupportIntegrity(fittingIdentities, eligibleSeries, cancellationToken))
            {
                return "fitting_support_integrity_failure";
            }

            bool expectedCommonMember = eligibleSeries.Count == DescriptiveExperimentResourcePolicy.FixedConfigurationCount;
            if (candidate.CommonCohortMember != expectedCommonMember
                || candidate.FittingSupportIdentity != (eligibleSeries.Count == 0
                    ? null
                    : fittingIdentities[0]))
            {
                return "cohort_common_membership_mismatch";
            }

            if (candidate.FittingSupport is not null)
            {
                ObservationDomainSeries first = eligibleSeries[0];
                if (!first.FittingValues.SequenceEqual(candidate.FittingSupport.OriginalAdjustedCloseValues)
                    || !first.FittingMappings.SequenceEqual(candidate.FittingSupport.OriginalCoordinateMappings)
                    || !first.ProspectiveTargets.SequenceEqual(candidate.FittingSupport.ProspectiveTargets))
                {
                    return "fitting_support_snapshot_mismatch";
                }
            }
            else if (eligibleSeries.Count != 0)
            {
                return "fitting_support_snapshot_missing";
            }
        }

        return null;
    }

    private static bool ReconstructedSupportMatches(
        DescriptiveExperimentCandidateOrigin candidate,
        DescriptiveExperimentConfigurationPreflight preflight,
        ObservationDomainSeries series,
        CancellationToken cancellationToken)
    {
        string fittingIdentity = DescriptiveExperimentSupportFingerprinter.CalculateFittingSupportIdentity(series, cancellationToken);
        string warmupIdentity = DescriptiveExperimentSupportFingerprinter.CalculateWarmupSupportIdentity(series, cancellationToken);
        if (fittingIdentity != preflight.FittingSupportIdentity || warmupIdentity != preflight.WarmupSupportIdentity)
        {
            return false;
        }

        DescriptiveExperimentFittingSupport? snapshot = candidate.FittingSupport;
        return snapshot is not null
            && fittingIdentity == snapshot.FittingSupportIdentity
            && series.FittingValues.SequenceEqual(snapshot.OriginalAdjustedCloseValues)
            && series.FittingMappings.SequenceEqual(snapshot.OriginalCoordinateMappings)
            && series.ProspectiveTargets.SequenceEqual(snapshot.ProspectiveTargets);
    }

    private static bool IsFullyExcludedFor(DescriptiveExperimentCandidateOrigin candidate, string reason) =>
        !candidate.CommonCohortMember
        && candidate.FittingSupport is null
        && candidate.Configurations.All(configuration =>
            configuration.EligibilityStatus == DescriptiveExperimentEligibilityStatus.Excluded
            && configuration.PreparationStatusCode == "OriginUnavailable"
            && configuration.ExclusionReasonCode == "aetherion.a2.preflight." + reason);

    private static bool ValidateSupportedSpecification(DescriptiveExperimentSpecification specification) =>
        specification.CohortPolicyIdentifier == DescriptiveExperimentSpecification.CommonCohortPolicyIdentifier
        && specification.CohortPolicyVersion == 1
        && specification.DeterministicResultPolicyIdentifier == DescriptiveExperimentSpecification.DefaultDeterministicResultPolicyIdentifier
        && specification.DeterministicResultPolicyVersion == 1
        && specification.DirectionClassificationPolicy.Identifier == DirectionClassificationPolicy.InitialIdentifier
        && specification.DirectionClassificationPolicy.Version == DirectionClassificationPolicy.InitialVersion
        && specification.NumericalDependency.SourceCommit == NumericalDependencyBaseline.AcceptedTensorSpaceT5SourceCommit
        && specification.NumericalDependency.CorePackageIdentity == "TensorSpace.Core/1.0.0"
        && specification.NumericalDependency.SignalProcessingPackageIdentity == "TensorSpace.SignalProcessing/1.0.0";

    private static DescriptiveMetricOperationResult ExecuteOperation(
        DescriptiveExperimentOperationKind operationKind,
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken) => operationKind switch
    {
        DescriptiveExperimentOperationKind.AnalyzeSignal => TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal(transformation, numericContext, cancellationToken),
        DescriptiveExperimentOperationKind.AnalyzeFirstDifferences => TensorSpaceDescriptiveMetricAdapter.AnalyzeFirstDifferences(transformation, numericContext, cancellationToken),
        DescriptiveExperimentOperationKind.AnalyzeSecondDifferences => TensorSpaceDescriptiveMetricAdapter.AnalyzeSecondDifferences(transformation, numericContext, cancellationToken),
        DescriptiveExperimentOperationKind.AnalyzeResiduals => TensorSpaceDescriptiveMetricAdapter.AnalyzeResiduals(transformation, numericContext, cancellationToken),
        _ => throw new InvalidOperationException("The fixed descriptive operation is unsupported."),
    };

    private static bool TryCalculateResourceBounds(
        DescriptiveExperimentCohort cohort,
        DescriptiveExperimentExecutionResourcePolicy limits,
        out string? failureCode)
    {
        failureCode = null;
        long configurationAttempts = cohort.CandidateOrigins.Sum(candidate =>
            (long)candidate.Configurations.Count(configuration => configuration.EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible));
        long aggregateStatisticsOperations = configurationAttempts == 0
            ? 0
            : DescriptiveExperimentExecutionResourcePolicy.HardMaximumAggregateStatisticsOperations;
        long adapterInvocations = checked(
            configurationAttempts * DescriptiveExperimentExecutionResourcePolicy.AdapterInvocationsPerConfiguration
            + aggregateStatisticsOperations);
        long retainedValues = checked(configurationAttempts * DescriptiveExperimentExecutionResourcePolicy.PrincipalSeriesValuesPerConfiguration);
        long comparisonRecords = checked((long)cohort.CandidateCount * DescriptiveExperimentExecutionResourcePolicy.MaximumComparisonsPerCandidate);
        long coordinateMappings = checked(
            configurationAttempts * DescriptiveExperimentExecutionResourcePolicy.RetainedCoordinateMappingsPerConfiguration
            + comparisonRecords * DescriptiveExperimentExecutionResourcePolicy.RetainedCoordinateMappingsPerComparison
            + (long)cohort.CandidateCount * DescriptiveExperimentExecutionResourcePolicy.RetainedFittingCoordinateMappingsPerCandidate);
        long metricRecords = checked(
            configurationAttempts * DescriptiveExperimentExecutionResourcePolicy.MetricRecordsPerConfiguration
            + comparisonRecords * DescriptiveExperimentExecutionResourcePolicy.MetricRecordsPerComparison);
        long matchedCoordinatePairs = checked(comparisonRecords * DescriptiveExperimentExecutionResourcePolicy.MatchedCoordinatePairsPerComparison);
        long diagnosticRecords = checked(
            configurationAttempts
            * DescriptiveExperimentExecutionResourcePolicy.AdapterInvocationsWithDiagnosticsPerConfiguration
            * DescriptiveExperimentExecutionResourcePolicy.MaximumDiagnosticsPerAdapterInvocation
            + aggregateStatisticsOperations * DescriptiveExperimentExecutionResourcePolicy.MaximumDiagnosticsPerAdapterInvocation);
        long diagnosticSummaryReferences = configurationAttempts == 0
            ? 0
            : checked(
                configurationAttempts * (MaximumDiagnosticCodesPerConfiguration + 1L)
                + DescriptiveExperimentExecutionResourcePolicy.HardMaximumRetainedAggregates
                + MaximumDiagnosticCodesPerConfiguration);
        long diagnosticWarningReferences = checked(
            diagnosticRecords * limits.MaximumWarningsPerDiagnostic);
        if (configurationAttempts > limits.MaximumConfigurationAttempts
            || adapterInvocations > limits.MaximumNumericalAdapterInvocations
            || retainedValues > limits.MaximumRetainedNumericalSeriesValues
            || coordinateMappings > limits.MaximumRetainedCoordinateMappings
            || metricRecords > limits.MaximumRetainedMetricRecords
            || comparisonRecords > limits.MaximumRetainedComparisonRecords
            || matchedCoordinatePairs > limits.MaximumRetainedMatchedCoordinatePairs
            || diagnosticRecords > limits.MaximumRetainedDiagnosticRecords
            || diagnosticSummaryReferences > limits.MaximumRetainedDiagnosticSummaryReferences
            || diagnosticWarningReferences > limits.MaximumRetainedDiagnosticWarningReferences
            || limits.MaximumRetainedAggregates < 80)
        {
            failureCode = "execution_resource_limit_exceeded";
            return false;
        }

        return true;
    }

    private static string? ValidateTransformationDiagnostics(
        SignalTransformationResult transformation,
        DescriptiveExperimentExecutionResourcePolicy limits,
        ref int retainedDiagnosticCount)
    {
        int diagnosticCount = transformation.Metadata.ExecutionDiagnostics.Length;
        if (diagnosticCount > DescriptiveExperimentExecutionResourcePolicy.MaximumDiagnosticsPerAdapterInvocation
            || checked(retainedDiagnosticCount + diagnosticCount) > limits.MaximumRetainedDiagnosticRecords)
        {
            return "transformation_diagnostic_resource_limit_exceeded";
        }

        retainedDiagnosticCount = checked(retainedDiagnosticCount + diagnosticCount);
        return null;
    }

    private static string? ValidateOperationDiagnostics(
        DescriptiveMetricOperationResult result,
        DescriptiveExperimentExecutionResourcePolicy limits,
        ref int retainedDiagnosticCount,
        ref long retainedDiagnosticWarningReferenceCount)
    {
        int diagnosticCount = 0;
        long warningReferenceCount = 0;
        foreach (DescriptiveNumericalDiagnostic diagnostic in result.Diagnostics.Concat(result.Metrics.SelectMany(metric => metric.NumericalDiagnostics)))
        {
            diagnosticCount = checked(diagnosticCount + 1);
            if (diagnostic.Warnings.Length > limits.MaximumWarningsPerDiagnostic)
            {
                return "numerical_diagnostic_resource_limit_exceeded";
            }

            warningReferenceCount = checked(warningReferenceCount + diagnostic.Warnings.Length);
        }

        if (diagnosticCount > DescriptiveExperimentExecutionResourcePolicy.MaximumDiagnosticsPerAdapterInvocation
            || checked(retainedDiagnosticCount + diagnosticCount) > limits.MaximumRetainedDiagnosticRecords
            || checked(retainedDiagnosticWarningReferenceCount + warningReferenceCount) > limits.MaximumRetainedDiagnosticWarningReferences)
        {
            return "numerical_diagnostic_resource_limit_exceeded";
        }

        retainedDiagnosticCount = checked(retainedDiagnosticCount + diagnosticCount);
        retainedDiagnosticWarningReferenceCount = checked(retainedDiagnosticWarningReferenceCount + warningReferenceCount);
        return null;
    }

    private static ImmutableArray<string> BoundDiagnosticCodes(IEnumerable<string> codes)
    {
        ImmutableArray<string>.Builder result = ImmutableArray.CreateBuilder<string>();
        foreach (string code in codes)
        {
            if (result.Count == MaximumDiagnosticCodesPerConfiguration - 1)
            {
                result.Add("transformation.diagnostics_truncated");
                break;
            }

            if (!result.Contains(code)) result.Add(code);
        }

        return result.ToImmutable();
    }

    private static ImmutableArray<SignalTransformationDiagnostic> BoundTransformationDiagnostics(
        IEnumerable<SignalTransformationDiagnostic> diagnostics)
    {
        ImmutableArray<SignalTransformationDiagnostic>.Builder result = ImmutableArray.CreateBuilder<SignalTransformationDiagnostic>();
        foreach (SignalTransformationDiagnostic diagnostic in diagnostics)
        {
            if (result.Count == MaximumDiagnosticCodesPerConfiguration - 1)
            {
                result.Add(new SignalTransformationDiagnostic(
                    "aetherion.execution.transformation-diagnostics-truncated",
                    "Additional transformation diagnostics were omitted by the configured record bound.",
                    SignalTransformationDiagnosticSeverity.Warning));
                break;
            }

            result.Add(diagnostic);
        }

        return result.ToImmutable();
    }

    private static void BuildComparisons(
        DescriptiveExperimentCohort cohort,
        IReadOnlyList<DescriptiveExperimentCandidateExecution> candidates,
        DirectionClassificationPolicy directionPolicy,
        List<PairedComparisonResult> comparisons,
        CancellationToken cancellationToken)
    {
        foreach (DescriptiveExperimentCandidateExecution candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (candidate.Preflight.CommonCohortMember && candidate.Configurations.All(configuration => configuration.Succeeded))
            {
                AddComparisonSet(candidate, DescriptiveComparisonPopulation.PrimaryRealizedCohort, directionPolicy, comparisons, cancellationToken);
            }
        }

        foreach (DescriptiveExperimentCandidateExecution candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DescriptiveExperimentConfigurationExecution reference = candidate.Configurations[0];
            if (!reference.Succeeded) continue;
            for (int index = 1; index < candidate.Configurations.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                DescriptiveExperimentConfigurationExecution transformed = candidate.Configurations[index];
                if (transformed.Preflight.EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible && transformed.Succeeded)
                {
                    comparisons.Add(DescriptiveExperimentComparisonEngine.Compare(
                        DescriptiveComparisonPopulation.SupplementaryPairwise,
                        candidate.Preflight,
                        reference,
                        transformed,
                        directionPolicy,
                        cancellationToken));
                }
            }
        }
    }

    private static void AddComparisonSet(
        DescriptiveExperimentCandidateExecution candidate,
        DescriptiveComparisonPopulation population,
        DirectionClassificationPolicy directionPolicy,
        List<PairedComparisonResult> comparisons,
        CancellationToken cancellationToken)
    {
        for (int index = 1; index < candidate.Configurations.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            comparisons.Add(DescriptiveExperimentComparisonEngine.Compare(
                population,
                candidate.Preflight,
                candidate.Configurations[0],
                candidate.Configurations[index],
                directionPolicy,
                cancellationToken));
        }
    }

    private static ExecutionCoverage BuildCoverage(
        DescriptiveExperimentCohort cohort,
        IReadOnlyList<DescriptiveExperimentCandidateExecution> candidates,
        IReadOnlyList<PairedComparisonResult> comparisons,
        int primaryRealizedOriginCount)
    {
        ImmutableArray<ConfigurationExecutionCoverage> configurationCoverage = DescriptiveExperimentConfiguration.FixedMatrix
            .Select((configuration, index) => new ConfigurationExecutionCoverage(
                configuration.ExperimentIdentifier,
                cohort.CandidateCount,
                cohort.CandidateOrigins.Count(candidate => candidate.Configurations[index].EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible),
                candidates.Sum(candidate => candidate.Configurations[index].Status is ConfigurationExecutionStatus.Succeeded or ConfigurationExecutionStatus.Failed ? 1 : 0),
                candidates.Sum(candidate => candidate.Configurations[index].Status == ConfigurationExecutionStatus.Succeeded ? 1 : 0),
                candidates.Sum(candidate => candidate.Configurations[index].Status == ConfigurationExecutionStatus.Failed ? 1 : 0),
                cohort.CandidateOrigins.Count(candidate => candidate.Configurations[index].EligibilityStatus == DescriptiveExperimentEligibilityStatus.Excluded)))
            .ToImmutableArray();
        int attempted = configurationCoverage.Sum(item => item.AttemptedOriginCount);
        return new ExecutionCoverage(
            cohort.CandidateCount,
            cohort.CommonCohortEligibleCount,
            primaryRealizedOriginCount,
            attempted,
            configurationCoverage,
            comparisons.Count(comparison => comparison.Population == DescriptiveComparisonPopulation.PrimaryRealizedCohort),
            comparisons.Count(comparison => comparison.Population == DescriptiveComparisonPopulation.SupplementaryPairwise));
    }

    private static int CountPrimaryRealizedOrigins(
        DescriptiveExperimentCohort cohort,
        IReadOnlyList<DescriptiveExperimentCandidateExecution> candidates) => candidates.Count(candidate =>
        candidate.Preflight.CommonCohortMember && candidate.Configurations.All(configuration => configuration.Succeeded));

    private static DescriptiveExperimentExecutionResult FailedBeforeExecution(
        DescriptiveExperimentCohort cohort,
        DescriptiveExperimentExecutionResourcePolicy limits,
        string failureCode,
        CancellationToken cancellationToken,
        NumericalDependencyEvidence? evidence = null)
    {
        List<DescriptiveExperimentCandidateExecution> candidates = CreateUnattemptedCandidates(cohort, failureCode);
        ExecutionCoverage coverage = BuildCoverage(cohort, candidates, [], 0);
        return new DescriptiveExperimentExecutionResult(
            ExperimentExecutionLifecycleStatus.Failed,
            cohort,
            candidates,
            [],
            [],
            coverage,
            evidence,
            null,
            null,
            null,
            [failureCode],
            Guid.NewGuid());
    }

    private static DescriptiveExperimentExecutionResult FailedAfterExecution(
        DescriptiveExperimentCohort cohort,
        IReadOnlyList<DescriptiveExperimentCandidateExecution> candidates,
        IEnumerable<PairedComparisonResult> comparisons,
        IEnumerable<DescriptiveMetricAggregate> aggregates,
        ExecutionCoverage coverage,
        DescriptiveExperimentExecutionResourcePolicy limits,
        NumericalDependencyEvidence evidence,
        IEnumerable<string> failureCodes,
        CancellationToken cancellationToken)
    {
        List<string> codes = failureCodes.Distinct(StringComparer.Ordinal).ToList();
        if (codes.Count == 0) codes.Add("execution_failed");
        return new DescriptiveExperimentExecutionResult(
            ExperimentExecutionLifecycleStatus.Failed,
            cohort,
            candidates,
            comparisons,
            aggregates,
            coverage,
            evidence,
            null,
            null,
            null,
            codes,
            Guid.NewGuid());
    }

    private static List<DescriptiveExperimentCandidateExecution> CreateUnattemptedCandidates(
        DescriptiveExperimentCohort cohort,
        string failureCode)
    {
        List<DescriptiveExperimentCandidateExecution> candidates = new(cohort.CandidateCount);
        foreach (DescriptiveExperimentCandidateOrigin candidate in cohort.CandidateOrigins)
        {
            List<DescriptiveExperimentConfigurationExecution> configurations = [];
            foreach (DescriptiveExperimentConfigurationPreflight preflight in candidate.Configurations)
            {
                configurations.Add(new DescriptiveExperimentConfigurationExecution(
                    preflight,
                    preflight.EligibilityStatus == DescriptiveExperimentEligibilityStatus.Excluded
                        ? ConfigurationExecutionStatus.NotAttemptedPreflightExcluded
                        : ConfigurationExecutionStatus.NotAttemptedExecutionStopped,
                    null,
                    [],
                    preflight.EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible ? [failureCode] : []));
            }

            candidates.Add(new DescriptiveExperimentCandidateExecution(candidate, configurations));
        }

        return candidates;
    }

    private static void AppendStoppedConfigurations(
        List<DescriptiveExperimentConfigurationExecution> current,
        DescriptiveExperimentCandidateOrigin candidate,
        int startIndex)
    {
        for (int index = startIndex; index < candidate.Configurations.Length; index++)
        {
            DescriptiveExperimentConfigurationPreflight preflight = candidate.Configurations[index];
            current.Add(new DescriptiveExperimentConfigurationExecution(
                preflight,
                preflight.EligibilityStatus == DescriptiveExperimentEligibilityStatus.Excluded
                    ? ConfigurationExecutionStatus.NotAttemptedPreflightExcluded
                    : ConfigurationExecutionStatus.NotAttemptedExecutionStopped,
                null,
                [],
                []));
        }
    }

    private static void AppendStoppedCandidates(
        List<DescriptiveExperimentCandidateExecution> current,
        DescriptiveExperimentCohort cohort,
        int startIndex)
    {
        for (int index = startIndex; index < cohort.CandidateOrigins.Length; index++)
        {
            DescriptiveExperimentCandidateOrigin candidate = cohort.CandidateOrigins[index];
            List<DescriptiveExperimentConfigurationExecution> configurations = [];
            foreach (DescriptiveExperimentConfigurationPreflight preflight in candidate.Configurations)
            {
                configurations.Add(new DescriptiveExperimentConfigurationExecution(
                    preflight,
                    preflight.EligibilityStatus == DescriptiveExperimentEligibilityStatus.Excluded
                        ? ConfigurationExecutionStatus.NotAttemptedPreflightExcluded
                        : ConfigurationExecutionStatus.NotAttemptedExecutionStopped,
                    null,
                    [],
                    []));
            }

            current.Add(new DescriptiveExperimentCandidateExecution(candidate, configurations));
        }
    }

    private void CheckCancellation(CancellationToken cancellationToken, string checkpoint)
    {
        cancellationCheckpoint?.Invoke(checkpoint, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
    }
}
