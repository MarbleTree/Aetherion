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

public enum WindowSensitivityExecutionCheckpoint
{
    BeforeImport = 0,
    AfterImport = 1,
    BeforeCandidateRevalidation = 2,
    BeforeCellRevalidation = 3,
    BeforeNumericalExecution = 4,
    BeforeCellExecution = 5,
    BeforeComparison = 6,
    BeforeAggregation = 7,
    BeforeIdentity = 8,
    BeforePublication = 9,
    BeforeRevalidationResourceCheck = 10,
}

public sealed class WindowSensitivityExecutionRequest
{
    public WindowSensitivityExecutionRequest(
        WindowSensitivityPreflightRequest authoritativePreflightRequest,
        WindowSensitivityPreflightResult preflight,
        WindowSensitivityExecutionResourcePolicy? effectiveExecutionPolicy = null)
    {
        ArgumentNullException.ThrowIfNull(authoritativePreflightRequest);
        ArgumentNullException.ThrowIfNull(preflight);
        if (!preflight.Succeeded || preflight.Specification is null || preflight.PreflightIdentity is null)
            throw new ArgumentException("Execution requires a completed application-controlled window-sensitivity preflight.", nameof(preflight));
        EffectiveExecutionPolicy = effectiveExecutionPolicy ?? WindowSensitivityExecutionResourcePolicy.Default;
        if (!EffectiveExecutionPolicy.IsNoGreaterThan(WindowSensitivityExecutionResourcePolicy.Default))
            throw new ArgumentException("Effective execution policy may only lower the fixed structural limits.", nameof(effectiveExecutionPolicy));
        AuthoritativePreflightRequest = authoritativePreflightRequest;
        Preflight = preflight;
    }

    public WindowSensitivityPreflightRequest AuthoritativePreflightRequest { get; }
    public WindowSensitivityPreflightResult Preflight { get; }
    public WindowSensitivityExecutionResourcePolicy EffectiveExecutionPolicy { get; }
}

public sealed class WindowSensitivityExecutionWorkflow
{
    private const string DiagnosticPrefix = "aetherion.a2.window_execution.";
    private static readonly ImmutableArray<string> ScalarMetricIdentifiers =
    [
        "aetherion.descriptive.signal.observation-count.v1",
        "aetherion.descriptive.signal.minimum.v1",
        "aetherion.descriptive.signal.maximum.v1",
        "aetherion.descriptive.signal.mean.v1",
        "aetherion.descriptive.signal.standard-deviation.population.v1",
        "aetherion.descriptive.signal.net-change.v1",
        "aetherion.descriptive.signal.mean-absolute-first-difference.v1",
        "aetherion.descriptive.signal.mean-absolute-second-difference.v1",
        "aetherion.descriptive.signal.rms-first-difference.v1",
        "aetherion.descriptive.signal.rms-second-difference.v1",
        "aetherion.descriptive.residual.mean.v1",
        "aetherion.descriptive.residual.mean-absolute.v1",
        "aetherion.descriptive.residual.rms.v1",
        "aetherion.descriptive.residual.maximum-absolute.v1",
    ];
    private static readonly ImmutableArray<string> C01MetricIdentifiers =
    [
        DescriptiveExperimentComparisonEngine.RoughnessRatioMetric,
        DescriptiveExperimentComparisonEngine.RoughnessReductionMetric,
        DescriptiveExperimentComparisonEngine.NetChangeDifferenceMetric,
        DescriptiveExperimentComparisonEngine.DirectionAgreementMetric,
    ];

    private readonly INumericalDependencyEvidenceProvider dependencyEvidenceProvider;
    private readonly IWindowSensitivityExecutionNumericalAdapter numericalAdapter;
    private readonly Action<WindowSensitivityExecutionCheckpoint, CancellationToken> checkpoint;
    private readonly ObservationDomainPreparationWorkflow preparationWorkflow = new();

    public WindowSensitivityExecutionWorkflow()
        : this(
            new TensorSpaceNumericalDependencyEvidenceProvider(),
            static (_, token) => token.ThrowIfCancellationRequested(),
            new TensorSpaceWindowSensitivityExecutionNumericalAdapter())
    {
    }

    internal WindowSensitivityExecutionWorkflow(
        INumericalDependencyEvidenceProvider dependencyEvidenceProvider,
        Action<WindowSensitivityExecutionCheckpoint, CancellationToken> checkpoint,
        IWindowSensitivityExecutionNumericalAdapter? numericalAdapter = null)
    {
        ArgumentNullException.ThrowIfNull(dependencyEvidenceProvider);
        ArgumentNullException.ThrowIfNull(checkpoint);
        this.dependencyEvidenceProvider = dependencyEvidenceProvider;
        this.checkpoint = checkpoint;
        this.numericalAdapter = numericalAdapter ?? new TensorSpaceWindowSensitivityExecutionNumericalAdapter();
    }

    public async Task<WindowSensitivityExecutionResult> ExecuteAsync(
        WindowSensitivityExecutionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            return await ExecuteCoreAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (OverflowException)
        {
            return WindowSensitivityExecutionResult.Failed(request.Preflight.Specification!, DiagnosticPrefix + "resource_arithmetic_overflow");
        }
        catch (WindowSensitivityResourceException exception)
        {
            return WindowSensitivityExecutionResult.Failed(request.Preflight.Specification!, DiagnosticPrefix + exception.Code);
        }
        catch (WindowSensitivitySupportIntegrityException exception)
        {
            return WindowSensitivityExecutionResult.Failed(request.Preflight.Specification!, DiagnosticPrefix + exception.Code);
        }
    }

    private async Task<WindowSensitivityExecutionResult> ExecuteCoreAsync(
        WindowSensitivityExecutionRequest request,
        CancellationToken cancellationToken)
    {
        WindowSensitivityPreflightResult preflight = request.Preflight;
        WindowSensitivitySpecification specification = preflight.Specification!;
        WindowSensitivitySpecificationRequest specificationRequest = request.AuthoritativePreflightRequest.SpecificationRequest;
        WindowSensitivityExecutionResourcePolicy policy = request.EffectiveExecutionPolicy;
        Checkpoint(WindowSensitivityExecutionCheckpoint.BeforeImport, cancellationToken);
        if (!Path.IsPathFullyQualified(request.AuthoritativePreflightRequest.HistoricalDataStoreDirectory))
            return Failed(specification, "invalid_store_path");

        NumericalDependencyEvidence evidence;
        try
        {
            evidence = await dependencyEvidenceProvider.VerifyAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { throw; }
        catch (NumericalDependencyVerificationException exception)
        {
            return Failed(specification, "dependency_verification_failed." + exception.Code);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return Failed(specification, "dependency_verification_io_failure");
        }
        if (evidence.SourceCommit != specification.NumericalDependency.SourceCommit
            || evidence.CorePackageIdentity != specification.NumericalDependency.CorePackageIdentity
            || evidence.SignalProcessingPackageIdentity != specification.NumericalDependency.SignalProcessingPackageIdentity)
            return Failed(specification, "dependency_baseline_mismatch");

        HistoricalDatasetStoredImport imported;
        try
        {
            imported = await new HistoricalDatasetArtifactStore(request.AuthoritativePreflightRequest.HistoricalDataStoreDirectory)
                .GetAsync(specification.Source.HistoricalImportId, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) { throw; }
        catch (CorruptHistoricalDatasetArtifactException) { return Failed(specification, "verified_import_corrupt"); }
        catch (HistoricalDatasetArtifactStoreException) { return Failed(specification, "verified_import_unavailable"); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return Failed(specification, "verified_import_unavailable"); }

        Checkpoint(WindowSensitivityExecutionCheckpoint.AfterImport, cancellationToken);
        string? mismatch = WindowSensitivityPreflightWorkflow.FindSourceMismatch(imported, specificationRequest);
        if (mismatch is not null) return Failed(specification, "source_integrity." + mismatch);
        ObservationDomainPreparationRequest admissionRequest = WindowSensitivityPreflightWorkflow.CreateAdmissionRequest(
            request.AuthoritativePreflightRequest.HistoricalDataStoreDirectory,
            specificationRequest);
        ObservationDomainPreparationResult? admissionFailure = preparationWorkflow.TryCreateAdmittedDataset(
            imported,
            admissionRequest,
            cancellationToken,
            out HistoricalResearchDataset? dataset);
        if (admissionFailure is not null || dataset is null) return Failed(specification, "source_admission_revalidation_failed");

        ImmutableArray<WindowSensitivityScheduledOrigin> authoritativeSchedule;
        try
        {
            authoritativeSchedule = WindowSensitivityCandidateScheduler.Resolve(
                dataset.Calendar,
                specificationRequest.OriginSchedule,
                request.AuthoritativePreflightRequest.EffectiveResourcePolicy,
                cancellationToken);
        }
        catch (OperationCanceledException) { throw; }
        catch (WindowSensitivityResourceLimitException) { return Failed(specification, "authoritative_schedule_resource_limit"); }
        catch (Exception exception) when (exception is NotSupportedException or ArgumentOutOfRangeException) { return Failed(specification, "authoritative_schedule_unsupported"); }

        WindowSensitivitySpecification revalidatedSpecification;
        try
        {
            revalidatedSpecification = new WindowSensitivitySpecification(
                specificationRequest,
                authoritativeSchedule,
                request.AuthoritativePreflightRequest.EffectiveResourcePolicy);
        }
        catch (ArgumentException) { return Failed(specification, "authoritative_specification_invalid"); }
        if (revalidatedSpecification.SpecificationIdentity != specification.SpecificationIdentity
            || !authoritativeSchedule.SequenceEqual(preflight.Candidates.Select(candidate => candidate.Origin)))
            return Failed(specification, "authoritative_schedule_or_specification_mismatch");

        Checkpoint(WindowSensitivityExecutionCheckpoint.BeforeRevalidationResourceCheck, cancellationToken);
        WindowSensitivityPreflightResult rebuiltPreflight = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(request.AuthoritativePreflightRequest, cancellationToken)
            .ConfigureAwait(false);
        if (!rebuiltPreflight.Succeeded || rebuiltPreflight.Specification?.SpecificationIdentity != specification.SpecificationIdentity
            || rebuiltPreflight.PreflightIdentity != preflight.PreflightIdentity
            || rebuiltPreflight.Candidates.Length != preflight.Candidates.Length
            || rebuiltPreflight.ActualRetentionCounts?.ExpectedSupportOperandOccurrences != preflight.ActualRetentionCounts?.ExpectedSupportOperandOccurrences
            || rebuiltPreflight.ActualRetentionCounts?.TemporarySupportIndexOperandOccurrences != preflight.ActualRetentionCounts?.TemporarySupportIndexOperandOccurrences
            || rebuiltPreflight.ActualRetentionCounts?.PeakTemporarySupportIndexOperandEntries != preflight.ActualRetentionCounts?.PeakTemporarySupportIndexOperandEntries)
            return Failed(specification, "authoritative_preflight_evidence_mismatch");
        WindowSensitivityPreflightRetentionCounts authoritativePreflightCounts = rebuiltPreflight.ActualRetentionCounts!;
        if (!TryCalculateBounds(preflight, policy, authoritativePreflightCounts, 0, out _, out string? preflightResourceFailure))
            return Failed(specification, preflightResourceFailure!);

        List<ObservationDomainSeries?[]> preparedByCandidate = [];
        long reconstructedPreparationEntries = 0;
        string? revalidationFailure = RevalidateCandidates(
            request,
            imported,
            dataset,
            preparedByCandidate,
            ref reconstructedPreparationEntries,
            cancellationToken);
        if (revalidationFailure is not null) return Failed(specification, revalidationFailure);

        if (!TryCalculateBounds(preflight, policy, authoritativePreflightCounts, reconstructedPreparationEntries, out WindowSensitivityExecutionRetentionCounts expectedCounts, out string? resourceFailure))
            return Failed(specification, resourceFailure!);

        Checkpoint(WindowSensitivityExecutionCheckpoint.BeforeNumericalExecution, cancellationToken);
        NumericContext numericContext = specification.NumericSettings.CreateNumericContext(cancellationToken);
        ExecutionAccounting accounting = new();
        accounting.AuthoritativePreflightRevalidationEntries = authoritativePreflightCounts.TemporaryPreparationDecimalValueEntries;
        accounting.AuthoritativePreflightSupportIndexOperandOccurrences = authoritativePreflightCounts.TemporarySupportIndexOperandOccurrences;
        accounting.AuthoritativePreflightPeakSupportIndexOperandEntries = authoritativePreflightCounts.PeakTemporarySupportIndexOperandEntries;
        accounting.ReconstructedPreparationEntries = reconstructedPreparationEntries;
        List<WindowSensitivityNumericalOperationEvidence> numericalOperations = [];
        List<WindowSensitivityCandidateExecution> candidates = new(preflight.Candidates.Length);
        List<string> failures = [];
        for (int candidateIndex = 0; candidateIndex < preflight.Candidates.Length; candidateIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WindowSensitivityCandidatePreflight candidatePreflight = preflight.Candidates[candidateIndex];
            ObservationDomainSeries?[] prepared = preparedByCandidate[candidateIndex];
            List<WindowSensitivityCellExecution> cells = new(16);
            for (int configurationIndex = 0; configurationIndex < 16; configurationIndex++)
            {
                Checkpoint(WindowSensitivityExecutionCheckpoint.BeforeCellExecution, cancellationToken);
                WindowSensitivityConfigurationPreflight cellPreflight = candidatePreflight.Configurations[configurationIndex];
                if (cellPreflight.EligibilityStatus == WindowSensitivityEligibilityStatus.Excluded)
                {
                    cells.Add(new WindowSensitivityCellExecution(cellPreflight, WindowSensitivityCellExecutionStatus.NotAttemptedPreflightExcluded, null, null, null, null, null, null, []));
                    continue;
                }
                if (++accounting.ConfigurationAttempts > policy.MaximumConfigurationAttempts)
                    return FailedWithNumericalEvidence(specification, "configuration_attempt_limit", numericalOperations);
                ObservationDomainSeries? series = prepared[configurationIndex];
                if (series is null || !WindowSensitivityPreflightWorkflow.DirectSupportMatches(
                        cellPreflight.FittingSupport!, cellPreflight.Configuration.Window, series, cancellationToken))
                    return FailedWithNumericalEvidence(specification, "support_changed_after_preflight_revalidation", numericalOperations);

                WindowSensitivityCellExecution? execution = ExecuteCell(
                    cellPreflight,
                    series,
                    numericContext,
                    policy,
                    accounting,
                    candidatePreflight.Origin.ScheduleOrdinal,
                    configurationIndex,
                    numericalOperations,
                    cancellationToken);
                if (execution is null) return FailedWithNumericalEvidence(specification, "execution_resource_limit", numericalOperations);
                cells.Add(execution);
                if (execution.Status == WindowSensitivityCellExecutionStatus.Failed)
                    AddFailure(failures, "cell." + execution.Preflight.Configuration.WindowIdentifier + "-" + execution.Preflight.Configuration.ExperimentIdentifier + "." + execution.FailureCode, policy);
            }

            Dictionary<string, WindowSensitivityRealizedSupport> supports;
            try
            {
                supports = BuildRealizedSupports(candidatePreflight, cells, cancellationToken);
            }
            catch (WindowSensitivitySupportIntegrityException exception)
            {
                return FailedWithNumericalEvidence(specification, DiagnosticPrefix + exception.Code, numericalOperations);
            }

            List<WindowSensitivityPopulationExecution> populations = BuildPopulationExecution(candidatePreflight, cells);
            List<WindowSensitivityC01Comparison> c01 = BuildC01Comparisons(candidatePreflight, cells, supports, numericContext, accounting, failures, policy, numericalOperations, cancellationToken);
            List<WindowSensitivityC02Comparison> c02 = BuildC02Comparisons(candidatePreflight, cells, populations, failures, policy, cancellationToken);
            List<WindowSensitivityC03Comparison> c03 = BuildC03Comparisons(candidatePreflight, cells, supports, populations, numericContext, evidence, accounting, failures, policy, numericalOperations, cancellationToken);
            AddComparisonFailureReferences(c01, c02, c03, failures, policy);

            accounting.C01MatchedPoints = checked(accounting.C01MatchedPoints + supports.Values
                .Where(support => support.Expected.Role == WindowExpectedSupportRole.C01Pair)
                .Sum(support => (long)support.Points.Length));
            accounting.C03PairSpecificPoints = checked(accounting.C03PairSpecificPoints + supports.Values
                .Where(support => support.Expected.Role == WindowExpectedSupportRole.C03Pair)
                .Sum(support => (long)support.Points.Length));
            accounting.C03PrimaryPoints = checked(accounting.C03PrimaryPoints + c03.Where(comparison => comparison.Primary)
                .Sum(comparison => comparison.Domains.Sum(domain => (long)domain.Points.Length)));
            accounting.ComparisonRecords = checked(accounting.ComparisonRecords + c01.Count + c02.Count + c03.Count);
            accounting.ComparisonPoints = checked(accounting.ComparisonPoints + c01.Sum(comparison => comparison.Supports.Sum(support => (long)support.Points.Length))
                + c03.Sum(comparison => comparison.Domains.Sum(domain => (long)domain.Points.Length)));
            accounting.DiagnosticReferences = checked(accounting.DiagnosticReferences + cells.Sum(cell => (long)cell.DiagnosticCodes.Length));
            accounting.WarningReferences = checked(accounting.WarningReferences + cells.Sum(cell => (long)cell.WarningCodes.Length));
            if (accounting.ComparisonRecords > policy.MaximumComparisonRecords
                || accounting.ComparisonPoints > policy.MaximumComparisonPoints
                || accounting.C01MatchedPoints > policy.MaximumC01MatchedPoints
                || accounting.C03PairSpecificPoints > policy.MaximumC03PairSpecificPoints
                || accounting.C03PrimaryPoints > policy.MaximumC03PrimaryPoints
                || accounting.DiagnosticReferences + failures.Count > policy.MaximumDiagnosticReferences
                || accounting.WarningReferences > policy.MaximumWarningReferences)
                return FailedWithNumericalEvidence(specification, "retained_execution_evidence_limit", numericalOperations);

            candidates.Add(new WindowSensitivityCandidateExecution(
                candidatePreflight,
                cells,
                populations,
                candidatePreflight.ExpectedSupports.Select(expected => supports[expected.SupportKey]),
                c01,
                c02,
                c03));
            preparedByCandidate[candidateIndex] = [];
        }

        Checkpoint(WindowSensitivityExecutionCheckpoint.BeforeAggregation, cancellationToken);
        List<WindowSensitivityAggregateRecord> aggregates = BuildAggregates(
            candidates,
            numericContext,
            policy,
            accounting,
            numericalOperations,
            failures,
            cancellationToken);
        WindowSensitivityExecutionRetentionCounts actualCounts = accounting.ToCounts(candidates, aggregates, failures.Count, numericalOperations);
        if (aggregates.Count != 1_872 || accounting.AdapterInvocations > policy.MaximumAdapterInvocations
            || accounting.TensorSpaceOperationsReserved > policy.MaximumTensorSpaceOperations
            || accounting.C01MatchedRmsOperations > policy.MaximumC01MatchedRmsOperations
            || accounting.RetainedSeriesValues > policy.MaximumRetainedSeriesValues
            || accounting.AggregateOriginSlots > policy.MaximumAggregateOriginSlots
            || actualCounts.DiagnosticReferences > policy.MaximumDiagnosticReferences
            || actualCounts.WarningReferences > policy.MaximumWarningReferences
            || actualCounts.RetainedOriginalSeriesValues > policy.MaximumRetainedOriginalSeriesValues
            || actualCounts.FittingSnapshotDecimalValues > policy.MaximumFittingSnapshotDecimalValues
            || actualCounts.WarmupDecimalValues > policy.MaximumWarmupDecimalValues
            || actualCounts.RealizedSupportRecords > policy.MaximumRealizedSupportRecords
            || actualCounts.RealizedSupportPointRecords > policy.MaximumRealizedSupportPointRecords
            || actualCounts.RealizedSupportOperandOccurrences > policy.MaximumRealizedSupportOperandOccurrences
            || actualCounts.SourceMappingReferenceOccurrences > policy.MaximumSourceMappingReferenceOccurrences
            || actualCounts.MetricRecords > policy.MaximumMetricRecords
            || actualCounts.ComparisonMetricRecords > policy.MaximumComparisonMetricRecords
            || actualCounts.C02MetricRecords > policy.MaximumC02MetricRecords
            || actualCounts.C02ScalarValueOccurrences > policy.MaximumC02ScalarValueOccurrences
            || actualCounts.ScalarValueOccurrences > policy.MaximumScalarValueOccurrences
            || actualCounts.C03ComparisonOperandOccurrences > policy.MaximumC03ComparisonOperandOccurrences
            || actualCounts.C03PrimaryPairOperandOccurrences > policy.MaximumC03PrimaryPairOperandOccurrences
            || actualCounts.C03SupplementaryMeanRecords > policy.MaximumC03MeanRecords
            || actualCounts.C03PrimaryMeanRecords > policy.MaximumC03MeanRecords
            || actualCounts.LocalTransformationContextIdentityCalculations > policy.MaximumLocalTransformationContextIdentityCalculations
            || actualCounts.C01RmsScratchValueOccurrences > policy.MaximumC01RmsScratchValueOccurrences
            || actualCounts.PeakC01RmsScratchValues > policy.MaximumPeakC01RmsScratchValues
            || actualCounts.PeakC01RmsScratchEntries > policy.MaximumPeakC01RmsScratchEntries
            || actualCounts.PeakC01DirectionScratchEntries > policy.MaximumPeakC01DirectionScratchEntries
            || actualCounts.PeakC03MeanScratchValues > policy.MaximumPeakC03MeanScratchValues
            || actualCounts.PeakAggregateScratchEntries > policy.MaximumPeakAggregateScratchEntries
            || actualCounts.IdentityEncodingBufferBytes > policy.MaximumIdentityEncodingBufferBytes)
            return FailedWithNumericalEvidence(specification, "retained_execution_evidence_limit", numericalOperations);

        Checkpoint(WindowSensitivityExecutionCheckpoint.BeforeIdentity, cancellationToken);
        string policyIdentity = WindowSensitivityExecutionIdentity.CalculateExecutionPolicyIdentity(
            specification, preflight.PreflightIdentity!, policy, evidence, cancellationToken);
        string numericalIdentity = WindowSensitivityExecutionIdentity.CalculateNumericalResultIdentity(
            specification, preflight.PreflightIdentity!, candidates, aggregates, evidence, cancellationToken);
        WindowSensitivityExecutionLifecycleStatus lifecycle = failures.Count == 0
            ? WindowSensitivityExecutionLifecycleStatus.Completed
            : WindowSensitivityExecutionLifecycleStatus.CompletedWithFailures;
        string contentIdentity = WindowSensitivityExecutionIdentity.CalculateResultContentIdentity(
            numericalIdentity, lifecycle, candidates, aggregates, failures, cancellationToken, numericalOperations);
        actualCounts = actualCounts with { IdentityEncodingBufferBytes = policy.MaximumIdentityEncodingBufferBytes };
        Checkpoint(WindowSensitivityExecutionCheckpoint.BeforePublication, cancellationToken);
        return new WindowSensitivityExecutionResult(
            lifecycle,
            specification,
            preflight.PreflightIdentity!,
            candidates,
            aggregates,
            numericalOperations,
            expectedCounts,
            actualCounts,
            policyIdentity,
            numericalIdentity,
            contentIdentity,
            failures,
            evidence);
    }

    private string? RevalidateCandidates(
        WindowSensitivityExecutionRequest request,
        HistoricalDatasetStoredImport imported,
        HistoricalResearchDataset dataset,
        List<ObservationDomainSeries?[]> preparedByCandidate,
        ref long reconstructedEntries,
        CancellationToken cancellationToken)
    {
        WindowSensitivityPreflightResult preflight = request.Preflight;
        WindowSensitivitySpecification specification = preflight.Specification!;
        WindowSensitivitySpecificationRequest sourceRequest = request.AuthoritativePreflightRequest.SpecificationRequest;
        ImmutableArray<HistoricalDatasetObservation> sourceObservations = imported.Result.Observations;
        foreach (WindowSensitivityCandidatePreflight candidate in preflight.Candidates)
        {
            Checkpoint(WindowSensitivityExecutionCheckpoint.BeforeCandidateRevalidation, cancellationToken);
            int originIndex = DescriptiveExperimentPreflightWorkflow.FindObservationIndex(sourceObservations, candidate.Origin.SessionDate);
            DateTimeOffset? cutoff = null;
            string? candidateExclusion = null;
            if (originIndex < 0)
            {
                candidateExclusion = "aetherion.a2.window_preflight.candidate_observation_missing";
            }
            else if (specification.AdmissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime)
            {
                DateTimeOffset? availableAt = sourceObservations[originIndex].DataAvailableAtUtc;
                if (!availableAt.HasValue || availableAt.Value.Offset != TimeSpan.Zero)
                    candidateExclusion = "aetherion.a2.window_preflight.origin_cutoff_evidence_missing";
                else
                    cutoff = availableAt.Value;
            }
            if (candidate.InformationCutoffUtc != cutoff) return DiagnosticPrefix + "information_cutoff_changed";

            ObservationDomainSeries?[] preparedCells = new ObservationDomainSeries?[16];
            for (int index = 0; index < 16; index++)
            {
                Checkpoint(WindowSensitivityExecutionCheckpoint.BeforeCellRevalidation, cancellationToken);
                WindowSensitivityConfigurationPreflight cell = candidate.Configurations[index];
                if (candidateExclusion is not null)
                {
                    if (cell.ExclusionReasonCode != candidateExclusion || cell.PreparationStatusCode != "OriginUnavailable")
                        return DiagnosticPrefix + "candidate_exclusion_changed";
                    continue;
                }

                ObservationDomainPreparationRequest configRequest = WindowSensitivityPreflightWorkflow.CreateConfigurationRequest(
                    request.AuthoritativePreflightRequest.HistoricalDataStoreDirectory,
                    sourceRequest,
                    candidate.Origin.SessionDate,
                    cutoff,
                    cell.Configuration);
                ObservationDomainPreparationResult prepared = preparationWorkflow.PrepareAdmittedDatasetForPreflight(dataset, configRequest, cancellationToken);
                if (prepared.Series is ObservationDomainSeries candidateSeries)
                {
                    reconstructedEntries = checked(reconstructedEntries + candidateSeries.FittingValues.Length + candidateSeries.WarmupValues.Length);
                    if (reconstructedEntries > specification.ResourcePolicy.MaximumTemporaryPreparationMappingValueEntries
                        || reconstructedEntries > WindowSensitivityExecutionResourcePolicy.HardMaximumReconstructedPreparationEntries)
                        return DiagnosticPrefix + "reconstructed_preparation_limit";
                }

                if (cell.EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible)
                {
                    if (prepared.Status != ObservationDomainPreparationStatus.Ready || prepared.Series is null
                        || !WindowSensitivityPreflightWorkflow.DirectSupportMatches(cell.FittingSupport!, cell.Configuration.Window, prepared.Series, cancellationToken)
                        || !WarmupMatches(cell.WarmupSupport!, prepared.Series, cancellationToken))
                        return DiagnosticPrefix + "prepared_support_changed";
                    preparedCells[index] = prepared.Series;
                }
                else
                {
                    bool expandingMinimumNotMet = WindowSensitivityPreflightWorkflow.IsExpandingMinimumNotMet(
                        cell.Configuration,
                        prepared.Status,
                        prepared.EligibleObservationCount,
                        specification.ExpandingExperimentalMinimum);
                    string preparationStatus = expandingMinimumNotMet ? "ExpandingMinimumNotMet" : prepared.Status.ToString();
                    if (prepared.EligibleObservationCount != cell.AdmittedFittingObservationCount
                        || preparationStatus != cell.PreparationStatusCode
                        || MapExclusion(prepared.Status, cell.Configuration, prepared.EligibleObservationCount,
                            specification.ExpandingExperimentalMinimum) != cell.ExclusionReasonCode)
                        return DiagnosticPrefix + "cell_eligibility_changed";
                }
            }
            preparedByCandidate.Add(preparedCells);
        }
        return null;
    }

    private static bool WarmupMatches(WindowSensitivityWarmupSupport expected, ObservationDomainSeries actual, CancellationToken cancellationToken)
    {
        if (expected.Values.Length != actual.WarmupValues.Length || expected.Mappings.Length != actual.WarmupMappings.Length
            || WindowSensitivityIdentity.CalculateWarmupSupportIdentity(expected.FittingSupportIdentity, actual.WarmupValues, actual.WarmupMappings, cancellationToken) != expected.WarmupSupportIdentity)
            return false;
        for (int index = 0; index < expected.Values.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (expected.Values[index] != actual.WarmupValues[index] || expected.Mappings[index] != actual.WarmupMappings[index]) return false;
        }
        return true;
    }

    private static string? MapExclusion(
        ObservationDomainPreparationStatus status,
        WindowSensitivityConfiguration configuration,
        int? eligibleCount,
        int expandingExperimentalMinimum)
    {
        if (WindowSensitivityPreflightWorkflow.IsExpandingMinimumNotMet(
            configuration, status, eligibleCount, expandingExperimentalMinimum))
            return "aetherion.a2.window_preflight.expanding_minimum_not_met";
        return status switch
        {
            ObservationDomainPreparationStatus.OriginInvalid => "aetherion.a2.window_preflight.origin_invalid",
            ObservationDomainPreparationStatus.OriginUnavailable => "aetherion.a2.window_preflight.origin_unavailable_at_cutoff",
            ObservationDomainPreparationStatus.InsufficientHistory => "aetherion.a2.window_preflight.insufficient_fitting_history",
            ObservationDomainPreparationStatus.InsufficientWarmup => "aetherion.a2.window_preflight.insufficient_warmup_history",
            ObservationDomainPreparationStatus.MissingSessionsRejected => "aetherion.a2.window_preflight.gap_policy_exclusion",
            _ => null,
        };
    }

    private WindowSensitivityCellExecution? ExecuteCell(
        WindowSensitivityConfigurationPreflight preflight,
        ObservationDomainSeries series,
        NumericContext numericContext,
        WindowSensitivityExecutionResourcePolicy policy,
        ExecutionAccounting accounting,
        int candidateOrdinal,
        int configurationIndex,
        List<WindowSensitivityNumericalOperationEvidence> operationEvidence,
        CancellationToken cancellationToken)
    {
        List<string> diagnostics = [];
        List<string> warnings = [];
        try
        {
            int operationIndex = BeginOperation(
                accounting, policy, operationEvidence, candidateOrdinal, configurationIndex, "cell.transform",
                WindowSensitivityNumericalOperationKind.ConfigurationTransformation, 1);
            if (operationIndex < 0) return null;
            SignalTransformationAdapterResult transformed = numericalAdapter.Transform(
                series, preflight.Configuration.Transformation, numericContext, cancellationToken);
            CompleteOperation(operationEvidence, operationIndex, transformed.Succeeded, transformed.Diagnostics.Length,
                transformed.Diagnostics.Count(item => item.Severity == SignalTransformationDiagnosticSeverity.Warning));
            if (!transformed.Succeeded || transformed.Result is null)
            {
                diagnostics.AddRange(transformed.Diagnostics.Where(item => item.Severity != SignalTransformationDiagnosticSeverity.Warning).Select(item => item.Code));
                warnings.AddRange(transformed.Diagnostics.Where(item => item.Severity == SignalTransformationDiagnosticSeverity.Warning).Select(item => item.Code));
                AddNotAttemptedCellOperations(operationEvidence, candidateOrdinal, configurationIndex,
                    WindowSensitivityNumericalOperationKind.SignalMetrics,
                    WindowSensitivityNumericalOperationKind.ResidualMetrics,
                    WindowSensitivityNumericalOperationKind.FirstDifferenceMetrics,
                    WindowSensitivityNumericalOperationKind.SecondDifferenceMetrics);
                return FailedCell(preflight, "transformation." + transformed.Status.ToString().ToLowerInvariant(), diagnostics, warnings);
            }
            SignalTransformationResult result = transformed.Result;

            operationIndex = BeginOperation(accounting, policy, operationEvidence, candidateOrdinal, configurationIndex, "cell.signal-metrics",
                WindowSensitivityNumericalOperationKind.SignalMetrics, 1);
            if (operationIndex < 0) return null;
            DescriptiveMetricOperationResult signal = numericalAdapter.AnalyzeSignal(result, numericContext, cancellationToken);
            CompleteOperation(operationEvidence, operationIndex, signal.Succeeded,
                CountNumericalDiagnosticReferences(signal), CountNumericalWarningReferences(signal));
            if (!signal.Succeeded)
            {
                AddNotAttemptedCellOperations(operationEvidence, candidateOrdinal, configurationIndex,
                    WindowSensitivityNumericalOperationKind.ResidualMetrics,
                    WindowSensitivityNumericalOperationKind.FirstDifferenceMetrics,
                    WindowSensitivityNumericalOperationKind.SecondDifferenceMetrics);
                return FailedCell(preflight, "signal_metrics." + signal.ErrorCode, Diagnostics(signal), warnings);
            }

            operationIndex = BeginOperation(accounting, policy, operationEvidence, candidateOrdinal, configurationIndex, "cell.residual-metrics",
                WindowSensitivityNumericalOperationKind.ResidualMetrics, 2);
            if (operationIndex < 0) return null;
            DescriptiveMetricOperationResult residual = numericalAdapter.AnalyzeResiduals(result, numericContext, cancellationToken);
            CompleteOperation(operationEvidence, operationIndex, residual.Succeeded,
                CountNumericalDiagnosticReferences(residual), CountNumericalWarningReferences(residual));
            if (!residual.Succeeded)
            {
                AddNotAttemptedCellOperations(operationEvidence, candidateOrdinal, configurationIndex,
                    WindowSensitivityNumericalOperationKind.FirstDifferenceMetrics,
                    WindowSensitivityNumericalOperationKind.SecondDifferenceMetrics);
                return FailedCell(preflight, "residual_metrics." + residual.ErrorCode, Diagnostics(residual), warnings);
            }

            operationIndex = BeginOperation(accounting, policy, operationEvidence, candidateOrdinal, configurationIndex, "cell.first-differences",
                WindowSensitivityNumericalOperationKind.FirstDifferenceMetrics, 3);
            if (operationIndex < 0) return null;
            DescriptiveMetricOperationResult first = numericalAdapter.AnalyzeFirstDifferences(result, numericContext, cancellationToken);
            CompleteOperation(operationEvidence, operationIndex, first.Succeeded,
                CountNumericalDiagnosticReferences(first), CountNumericalWarningReferences(first));
            if (!first.Succeeded)
            {
                AddNotAttemptedCellOperations(operationEvidence, candidateOrdinal, configurationIndex,
                    WindowSensitivityNumericalOperationKind.SecondDifferenceMetrics);
                return FailedCell(preflight, "first_difference_metrics." + first.ErrorCode, Diagnostics(first), warnings);
            }

            operationIndex = BeginOperation(accounting, policy, operationEvidence, candidateOrdinal, configurationIndex, "cell.second-differences",
                WindowSensitivityNumericalOperationKind.SecondDifferenceMetrics, 3);
            if (operationIndex < 0) return null;
            DescriptiveMetricOperationResult second = numericalAdapter.AnalyzeSecondDifferences(result, numericContext, cancellationToken);
            CompleteOperation(operationEvidence, operationIndex, second.Succeeded,
                CountNumericalDiagnosticReferences(second), CountNumericalWarningReferences(second));
            if (!second.Succeeded) return FailedCell(preflight, "second_difference_metrics." + second.ErrorCode, Diagnostics(second), warnings);

            accounting.RetainedOriginalSeriesValues = checked(accounting.RetainedOriginalSeriesValues
                + result.OriginalSeries.FittingValues.Length + result.OriginalSeries.WarmupValues.Length);
            accounting.RetainedSeriesValues = checked(accounting.RetainedSeriesValues
                + result.TransformedSignal.Values.Length + result.ResidualSignal.Values.Length
                + first.Series!.Points.Length + second.Series!.Points.Length);
            if (accounting.RetainedSeriesValues > policy.MaximumRetainedSeriesValues) return null;
            diagnostics.AddRange(transformed.Diagnostics.Where(item => item.Severity != SignalTransformationDiagnosticSeverity.Warning).Select(item => item.Code));
            warnings.AddRange(transformed.Diagnostics.Where(item => item.Severity == SignalTransformationDiagnosticSeverity.Warning).Select(item => item.Code));
            return new WindowSensitivityCellExecution(preflight, WindowSensitivityCellExecutionStatus.Succeeded, result, signal, residual, first, second, null, diagnostics, warnings);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception exception) when (exception is ArithmeticException or InvalidOperationException or ArgumentException)
        {
            diagnostics.Add(DiagnosticPrefix + "adapter_exception");
            return FailedCell(preflight, "numerical_adapter_exception", diagnostics, warnings);
        }
    }

    private static WindowSensitivityCellExecution FailedCell(WindowSensitivityConfigurationPreflight preflight, string failureCode, IEnumerable<string> diagnostics, IEnumerable<string>? warnings = null) =>
        new(preflight, WindowSensitivityCellExecutionStatus.Failed, null, null, null, null, null,
            string.IsNullOrWhiteSpace(failureCode) ? "numerical_execution_failed" : failureCode,
            diagnostics, warnings);

    private static IEnumerable<string> Diagnostics(DescriptiveMetricOperationResult result) =>
        result.Diagnostics.Select(item => item.ErrorCode ?? item.AlgorithmDescriptor.Id).Distinct(StringComparer.Ordinal);

    private static int CountNumericalDiagnosticReferences(DescriptiveMetricOperationResult result) => checked(
        result.Diagnostics.Length
        + result.Metrics.Sum(metric => metric.NumericalDiagnostics.Length)
        + (result.Series?.NumericalDiagnostics.Length ?? 0));

    private static int CountNumericalWarningReferences(DescriptiveMetricOperationResult result) => checked(
        result.Diagnostics.Sum(diagnostic => diagnostic.Warnings.Length)
        + result.Metrics.Sum(metric => metric.NumericalDiagnostics.Sum(diagnostic => diagnostic.Warnings.Length))
        + (result.Series?.NumericalDiagnostics.Sum(diagnostic => diagnostic.Warnings.Length) ?? 0));

    private static int BeginOperation(
        ExecutionAccounting accounting,
        WindowSensitivityExecutionResourcePolicy policy,
        List<WindowSensitivityNumericalOperationEvidence> evidence,
        int candidateOrdinal,
        int? configurationIndex,
        string evidenceKey,
        WindowSensitivityNumericalOperationKind operation,
        int tensorSpaceReservations)
    {
        bool isC01Rms = operation is WindowSensitivityNumericalOperationKind.C01MatchedIdentityRms
            or WindowSensitivityNumericalOperationKind.C01MatchedAlternateRms;
        if (accounting.AdapterInvocations >= policy.MaximumAdapterInvocations
            || (isC01Rms && accounting.C01MatchedRmsOperations >= policy.MaximumC01MatchedRmsOperations)
            || tensorSpaceReservations < 0
            || accounting.TensorSpaceOperationsReserved > policy.MaximumTensorSpaceOperations - tensorSpaceReservations)
        {
            evidence.Add(new WindowSensitivityNumericalOperationEvidence(
                candidateOrdinal, configurationIndex, evidenceKey, operation,
                WindowSensitivityNumericalOperationStatus.NotAttempted, false, 0, null, 0, 0));
            return -1;
        }
        accounting.AdapterInvocations = checked(accounting.AdapterInvocations + 1);
        accounting.TensorSpaceOperationsReserved = checked(accounting.TensorSpaceOperationsReserved + tensorSpaceReservations);
        if (isC01Rms) accounting.C01MatchedRmsOperations = checked(accounting.C01MatchedRmsOperations + 1);
        int index = evidence.Count;
        evidence.Add(new WindowSensitivityNumericalOperationEvidence(
            candidateOrdinal, configurationIndex, evidenceKey, operation,
            WindowSensitivityNumericalOperationStatus.AttemptedFailed, true, tensorSpaceReservations, null, 0, 0));
        return index;
    }

    private static void CompleteOperation(
        List<WindowSensitivityNumericalOperationEvidence> evidence,
        int index,
        bool succeeded,
        int diagnosticReferences,
        int warningReferences)
    {
        WindowSensitivityNumericalOperationEvidence operation = evidence[index];
        evidence[index] = new WindowSensitivityNumericalOperationEvidence(
            operation.CandidateOrdinal,
            operation.ConfigurationIndex,
            operation.EvidenceKey,
            operation.Operation,
            succeeded ? WindowSensitivityNumericalOperationStatus.AttemptedSucceeded : WindowSensitivityNumericalOperationStatus.AttemptedFailed,
            true,
            operation.TensorSpaceOperationReservations,
            null,
            diagnosticReferences,
            warningReferences);
    }

    private static void AddNotAttemptedCellOperations(
        List<WindowSensitivityNumericalOperationEvidence> evidence,
        int candidateOrdinal,
        int configurationIndex,
        params WindowSensitivityNumericalOperationKind[] operations)
    {
        foreach (WindowSensitivityNumericalOperationKind operation in operations)
        {
            evidence.Add(new WindowSensitivityNumericalOperationEvidence(
                candidateOrdinal,
                configurationIndex,
                "cell." + operation.ToString(),
                operation,
                WindowSensitivityNumericalOperationStatus.NotAttempted,
                false,
                0,
                null,
                0,
                0));
        }
    }

    private static Dictionary<string, WindowSensitivityRealizedSupport> BuildRealizedSupports(
        WindowSensitivityCandidatePreflight candidate,
        IReadOnlyList<WindowSensitivityCellExecution> cells,
        CancellationToken cancellationToken)
    {
        Dictionary<string, WindowSensitivityRealizedSupport> supports = new(StringComparer.Ordinal);
        foreach (WindowExpectedComparisonSupport expected in candidate.ExpectedSupports)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WindowSensitivityRealizedSupportState state;
            string? reason = null;
            List<WindowSensitivityRealizedSupportPoint> realizedPoints = [];
            if (expected.ExpectedState == WindowExpectedSupportState.Unavailable)
            {
                state = WindowSensitivityRealizedSupportState.UnavailableDueToExpectedSupport;
                reason = "expected_support_unavailable";
            }
            else if (expected.ConfigurationIndexes.Any(index => cells[index].Status != WindowSensitivityCellExecutionStatus.Succeeded))
            {
                state = WindowSensitivityRealizedSupportState.UnavailableDueToConfigurationFailure;
                reason = "required_configuration_execution_failed";
            }
            else
            {
                foreach (WindowExpectedSupportPoint point in expected.OrderedKeys)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    List<WindowSensitivityRealizedOperand> operands = [];
                    List<WindowSensitivityRealizedConfigurationValue> evaluatedValues = [];
                    int offset = 0;
                    while (offset < point.OrderedOperands.Length)
                    {
                        int configurationIndex = point.OrderedOperands[offset].ConfigurationIndex;
                        List<WindowExpectedSupportOperand> configurationOperands = [];
                        while (offset < point.OrderedOperands.Length
                            && point.OrderedOperands[offset].ConfigurationIndex == configurationIndex)
                            configurationOperands.Add(point.OrderedOperands[offset++]);
                        WindowSensitivityCellExecution cell = cells[configurationIndex];
                        SignalTransformationResult transformation = cell.Transformation!;
                        TransformedObservationSeries signal = transformation.TransformedSignal;
                        foreach (WindowExpectedSupportOperand expectedOperand in configurationOperands)
                        {
                            int inputIndex = expectedOperand.TransformedValueOperandLocalIndex;
                            if (inputIndex < 0 || inputIndex >= signal.Values.Length
                                || signal.OriginalFittingRelativeCoordinates[inputIndex] != expectedOperand.FittingRelativeCoordinate
                                || signal.SourceMappings[inputIndex] != expectedOperand.SourceMapping)
                                throw new WindowSensitivitySupportIntegrityException("realized_operand_mapping_mismatch");
                            operands.Add(new WindowSensitivityRealizedOperand(expectedOperand, inputIndex, signal.Values[inputIndex]));
                        }

                        WindowExpectedSupportOperand endpointOperand = configurationOperands[^1];
                        double value = GetRealizedDomainValue(expected, endpointOperand, cell);
                        evaluatedValues.Add(new WindowSensitivityRealizedConfigurationValue(
                            configurationIndex, endpointOperand.ExpectedResultSeriesLocalIndex, value));
                    }
                    ValidateActualSupportKey(expected, point, candidate, cancellationToken);
                    realizedPoints.Add(new WindowSensitivityRealizedSupportPoint(point.AuthoritativeKey, operands, evaluatedValues));
                }
                if (realizedPoints.Count != expected.OrderedKeys.Length)
                    throw new WindowSensitivitySupportIntegrityException("expected_realized_support_count_mismatch");
                state = realizedPoints.Count == 0
                    ? WindowSensitivityRealizedSupportState.DefinedEmpty
                    : WindowSensitivityRealizedSupportState.Available;
            }
            ImmutableArray<WindowSensitivityRealizedSupportPoint> immutable = realizedPoints.ToImmutableArray();
            string identity = WindowSensitivityExecutionIdentity.CalculateRealizedSupportIdentity(expected, state, reason, immutable, cancellationToken);
            supports.Add(expected.SupportKey, new WindowSensitivityRealizedSupport(expected, state, immutable, reason, identity, cancellationToken));
        }
        return supports;
    }

    private static double GetRealizedDomainValue(
        WindowExpectedComparisonSupport support,
        WindowExpectedSupportOperand expected,
        WindowSensitivityCellExecution cell)
    {
        int resultIndex = expected.ExpectedResultSeriesLocalIndex;
        SignalTransformationResult transformation = cell.Transformation!;
        return support.Domain switch
        {
            WindowSupportDomain.Levels => GetSeriesValue(transformation.TransformedSignal.Values, resultIndex),
            WindowSupportDomain.EndpointAlignedResiduals => GetSeriesValue(transformation.ResidualSignal.Values, resultIndex),
            WindowSupportDomain.FirstDifferences => GetDifferenceValue(cell.FirstDifferenceMetrics!.Series!, resultIndex, expected),
            WindowSupportDomain.SecondDifferences => GetDifferenceValue(cell.SecondDifferenceMetrics!.Series!, resultIndex, expected),
            _ => throw new ArgumentOutOfRangeException(nameof(support)),
        };
    }

    private static double GetSeriesValue(ImmutableArray<double> values, int index) =>
        index >= 0 && index < values.Length ? values[index] : throw new WindowSensitivitySupportIntegrityException("realized_result_index_out_of_range");

    private static double GetDifferenceValue(DescriptiveSeriesResult series, int index, WindowExpectedSupportOperand expected)
    {
        if (index < 0 || index >= series.Points.Length) throw new WindowSensitivitySupportIntegrityException("realized_difference_index_out_of_range");
        DescriptiveSeriesPoint point = series.Points[index];
        if (point.LocalNumericalIndex != index
            || point.OriginalFittingEndpointCoordinate != expected.ExpectedAvailabilityCoordinate
            || point.NumericalEvaluationCoordinate != (double)expected.ExpectedNumericalEvaluationCoordinate
            || point.CausalAvailabilityCoordinate != expected.ExpectedAvailabilityCoordinate
            || point.SourceMapping != expected.SourceMapping)
            throw new WindowSensitivitySupportIntegrityException("realized_difference_coordinate_mismatch");
        return point.Value;
    }

    private static void ValidateActualSupportKey(
        WindowExpectedComparisonSupport support,
        WindowExpectedSupportPoint point,
        WindowSensitivityCandidatePreflight candidate,
        CancellationToken cancellationToken)
    {
        WindowExpectedSupportDefinition definition = WindowExpectedSupportKeys.GetDefinition(support.SupportKey);
        int width = support.Domain switch
        {
            WindowSupportDomain.Levels or WindowSupportDomain.EndpointAlignedResiduals => 1,
            WindowSupportDomain.FirstDifferences => 2,
            WindowSupportDomain.SecondDifferences => 3,
            _ => throw new ArgumentOutOfRangeException(nameof(support)),
        };
        ImmutableArray<string>? expectedEndpointIds = null;
        int offset = 0;
        foreach (int configIndex in definition.ConfigurationIndexes)
        {
            ImmutableArray<string>.Builder ids = ImmutableArray.CreateBuilder<string>(width);
            for (int operandIndex = 0; operandIndex < width; operandIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                WindowExpectedSupportOperand operand = point.OrderedOperands[offset++];
                if (operand.ConfigurationIndex != configIndex) throw new WindowSensitivitySupportIntegrityException("expected_operand_order_mismatch");
                WindowSensitivityFittingSupportSnapshot snapshot = candidate.Configurations[configIndex].FittingSupport!;
                ids.Add(WindowSensitivityIdentity.CalculateSourceEndpointIdentity(snapshot.Metadata, operand.SourceMapping));
            }
            ImmutableArray<string> current = ids.ToImmutable();
            if (expectedEndpointIds is null) expectedEndpointIds = current;
            else if (!expectedEndpointIds.Value.SequenceEqual(current, StringComparer.Ordinal))
                throw new WindowSensitivitySupportIntegrityException("authoritative_endpoint_stencil_mismatch");
        }
        string actualKey = WindowSensitivityIdentity.CalculateSourceStencilIdentity(support.Domain, expectedEndpointIds!.Value);
        if (actualKey != point.AuthoritativeKey) throw new WindowSensitivitySupportIntegrityException("authoritative_key_mismatch");
    }

    private static List<WindowSensitivityPopulationExecution> BuildPopulationExecution(
        WindowSensitivityCandidatePreflight candidate,
        IReadOnlyList<WindowSensitivityCellExecution> cells)
    {
        List<WindowSensitivityPopulationExecution> populations = new(57);
        for (int index = 0; index < candidate.Populations.Length; index++)
        {
            WindowPopulationEligibility eligibility = candidate.Populations[index];
            WindowSensitivityPopulationExecutionState state;
            if (!eligibility.Eligible) state = WindowSensitivityPopulationExecutionState.Ineligible;
            else
            {
                int[] requiredCells = PopulationCellIndexes(eligibility.PopulationKey);
                state = requiredCells.All(cellIndex => cells[cellIndex].Status == WindowSensitivityCellExecutionStatus.Succeeded)
                    ? WindowSensitivityPopulationExecutionState.Succeeded
                    : WindowSensitivityPopulationExecutionState.Failed;
            }
            populations.Add(new WindowSensitivityPopulationExecution(eligibility, state));
        }
        return populations;
    }

    private static int[] PopulationCellIndexes(string key)
    {
        if (key == "P-MATRIX16-REALIZED") return Enumerable.Range(0, 16).ToArray();
        string[] parts = key.Split('-');
        if (parts.Length == 4 && parts[0] == "P" && parts[1] == "IND") return [WindowIndex(parts[2]) * 4 + TransformationIndex(parts[3])];
        if (parts.Length == 4 && parts[0] == "P" && parts[1] == "C01" && parts[3] == "FOURWAY") return Enumerable.Range(WindowIndex(parts[2]) * 4, 4).ToArray();
        if (parts.Length == 5 && parts[0] == "P" && parts[1] == "C01") return [WindowIndex(parts[2]) * 4, WindowIndex(parts[2]) * 4 + TransformationIndex(parts[4])];
        if (parts.Length == 5 && parts[0] == "P" && parts[1] is "C02" or "C03") return [WindowIndex(parts[2]) * 4 + TransformationIndex(parts[4]), 4 + TransformationIndex(parts[4])];
        throw new ArgumentException("Unknown fixed window-sensitivity population key.", nameof(key));
    }

    private static int WindowIndex(string id) => id switch { "W01" => 0, "W02" => 1, "W03" => 2, "W04" => 3, _ => throw new ArgumentException("Unknown window identifier.", nameof(id)) };
    private static int TransformationIndex(string id) => id switch { "E01" => 0, "E02" => 1, "E03" => 2, "E04" => 3, _ => throw new ArgumentException("Unknown transformation identifier.", nameof(id)) };

    private List<WindowSensitivityC01Comparison> BuildC01Comparisons(
        WindowSensitivityCandidatePreflight candidate,
        IReadOnlyList<WindowSensitivityCellExecution> cells,
        IReadOnlyDictionary<string, WindowSensitivityRealizedSupport> supports,
        NumericContext numericContext,
        ExecutionAccounting accounting,
        List<string> failures,
        WindowSensitivityExecutionResourcePolicy policy,
        List<WindowSensitivityNumericalOperationEvidence> operationEvidence,
        CancellationToken cancellationToken)
    {
        List<WindowSensitivityC01Comparison> results = new(12);
        for (int windowIndex = 0; windowIndex < 4; windowIndex++)
        for (int transformationIndex = 1; transformationIndex < 4; transformationIndex++)
        {
            Checkpoint(WindowSensitivityExecutionCheckpoint.BeforeComparison, cancellationToken);
            int leftIndex = windowIndex * 4;
            int rightIndex = leftIndex + transformationIndex;
            string window = WindowSensitivityWindowDefinition.FixedPolicies[windowIndex].Identifier;
            string transform = "E" + (transformationIndex + 1).ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
            string populationKey = $"P-C01-{window}-E01-{transform}";
            string baseKey = $"C01-{window}-E01-{transform}-";
            WindowSensitivityRealizedSupport levels = supports[baseKey + "levels"];
            WindowSensitivityRealizedSupport residuals = supports[baseKey + "residuals"];
            WindowSensitivityRealizedSupport firstDifferences = supports[baseKey + "first-differences"];
            List<WindowSensitivityComparisonMetric> metrics = new(4);
            metrics.AddRange(CalculateC01Roughness(
                candidate.Origin.ScheduleOrdinal, cells[leftIndex], cells[rightIndex], firstDifferences, numericContext, accounting, policy, operationEvidence, failures, cancellationToken));
            metrics.Add(CalculateC01NetChange(cells[leftIndex], cells[rightIndex], levels));
            metrics.Add(CalculateC01Direction(cells[leftIndex], cells[rightIndex], firstDifferences, cancellationToken));
            results.Add(new WindowSensitivityC01Comparison(populationKey, window, transform, [levels, residuals, firstDifferences], metrics));
        }
        return results;
    }

    private IEnumerable<WindowSensitivityComparisonMetric> CalculateC01Roughness(
        int candidateOrdinal,
        WindowSensitivityCellExecution identity,
        WindowSensitivityCellExecution transformed,
        WindowSensitivityRealizedSupport support,
        NumericContext numericContext,
        ExecutionAccounting accounting,
        WindowSensitivityExecutionResourcePolicy policy,
        List<WindowSensitivityNumericalOperationEvidence> operationEvidence,
        List<string> failures,
        CancellationToken cancellationToken)
    {
        int expected = support.Expected.OrderedKeys.Length;
        int realized = support.Points.Length;
        string unit = identity.Transformation?.TransformedSignal.NumericalUnit ?? transformed.Transformation?.TransformedSignal.NumericalUnit ?? "ratio";
        if (support.State is WindowSensitivityRealizedSupportState.UnavailableDueToExpectedSupport or WindowSensitivityRealizedSupportState.UnavailableDueToConfigurationFailure)
        {
            yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessRatioMetric, WindowSensitivityMetricState.Unavailable, null, expected, 0, "ratio", support.UnavailableReasonCode);
            yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessReductionMetric, WindowSensitivityMetricState.Unavailable, null, expected, 0, "ratio", support.UnavailableReasonCode);
            yield break;
        }
        if (realized == 0)
        {
            yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessRatioMetric, WindowSensitivityMetricState.MathematicallyUndefined, null, expected, 0, "ratio", "undefined.empty-matched-support");
            yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessReductionMetric, WindowSensitivityMetricState.MathematicallyUndefined, null, expected, 0, "ratio", "undefined.empty-matched-support");
            yield break;
        }

        cancellationToken.ThrowIfCancellationRequested();
        double referenceRms;
        int configIndex = Array.IndexOf(WindowSensitivityConfiguration.FixedMatrix.ToArray(), identity.Preflight.Configuration);
        int transformedIndex = Array.IndexOf(WindowSensitivityConfiguration.FixedMatrix.ToArray(), transformed.Preflight.Configuration);
        if (support.Points.Length > policy.MaximumPeakC01RmsScratchValues)
        {
            yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessRatioMetric, WindowSensitivityMetricState.CalculationFailure, null, expected, realized, "ratio", "c01_scratch_limit");
            yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessReductionMetric, WindowSensitivityMetricState.CalculationFailure, null, expected, realized, "ratio", "c01_scratch_limit");
            yield break;
        }
        double[] values = SelectMatchedRmsValues(support, configIndex, identity, accounting, policy, cancellationToken);
        accounting.C01RmsScratchValueOccurrences = checked(accounting.C01RmsScratchValueOccurrences + values.Length);
        accounting.PeakC01RmsScratchValues = Math.Max(accounting.PeakC01RmsScratchValues, values.Length);
        int operationIndex = BeginOperation(accounting, policy, operationEvidence, candidateOrdinal, configIndex,
            "c01." + support.Expected.SupportKey + ".identity-rms", WindowSensitivityNumericalOperationKind.C01MatchedIdentityRms, 1);
        if (operationIndex < 0)
        {
            yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessRatioMetric, WindowSensitivityMetricState.CalculationFailure, null, expected, realized, "ratio", "rms_adapter_invocation_limit");
            yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessReductionMetric, WindowSensitivityMetricState.CalculationFailure, null, expected, realized, "ratio", "rms_adapter_invocation_limit");
            yield break;
        }
        DescriptiveScalarRmsResult rmsOperation = numericalAdapter.AnalyzeRmsPopulation(values, unit, numericContext, cancellationToken);
        CompleteOperation(operationEvidence, operationIndex, rmsOperation.Succeeded, rmsOperation.Diagnostics.Length,
            rmsOperation.Diagnostics.Sum(diagnostic => diagnostic.Warnings.Length));
        accounting.NumericalDiagnosticReferences = checked(accounting.NumericalDiagnosticReferences + rmsOperation.Diagnostics.Length);
        accounting.NumericalWarningReferences = checked(accounting.NumericalWarningReferences + rmsOperation.Diagnostics.Sum(diagnostic => diagnostic.Warnings.Length));
        if (!rmsOperation.Succeeded || !rmsOperation.RootMeanSquare.HasValue)
        {
            string reason = rmsOperation.ErrorCode ?? "matched_identity_rms_failed";
            AddFailure(failures, "c01." + identity.Preflight.Configuration.WindowIdentifier + "." + reason, policy);
            yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessRatioMetric, WindowSensitivityMetricState.CalculationFailure, null, expected, realized, "ratio", reason, numericContext: rmsOperation.NumericContext, diagnostics: rmsOperation.Diagnostics);
            yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessReductionMetric, WindowSensitivityMetricState.CalculationFailure, null, expected, realized, "ratio", reason, numericContext: rmsOperation.NumericContext, diagnostics: rmsOperation.Diagnostics);
            yield break;
        }
        referenceRms = rmsOperation.RootMeanSquare.Value;
        if (referenceRms == 0d)
        {
            yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessRatioMetric, WindowSensitivityMetricState.MathematicallyUndefined, null, expected, realized, "ratio", "undefined.zero-denominator");
            yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessReductionMetric, WindowSensitivityMetricState.MathematicallyUndefined, null, expected, realized, "ratio", "undefined.zero-denominator");
            yield break;
        }

        DescriptiveMetricValue? transformedMetric = FindMetric(transformed, "aetherion.descriptive.signal.rms-first-difference.v1");
        double transformedRms;
        EffectiveDescriptiveNumericContext? transformedContext;
        ImmutableArray<DescriptiveNumericalDiagnostic> transformedDiagnostics;
        bool canReuseFullSeriesRms = transformedMetric?.Status == DescriptiveMetricStatus.Available
            && transformedMetric.Value.HasValue
            && transformed.FirstDifferenceMetrics?.NumericContext is not null
            && transformed.FirstDifferenceMetrics.NumericContext == rmsOperation.NumericContext
            && MatchedSupportIsFullSeries(support, transformedIndex, transformed, accounting, policy);
        if (canReuseFullSeriesRms)
        {
            transformedRms = transformedMetric!.Value!.Value;
            transformedContext = transformed.FirstDifferenceMetrics!.NumericContext;
            transformedDiagnostics = transformed.FirstDifferenceMetrics.Diagnostics;
        }
        else
        {
            double[] transformedValues = SelectMatchedRmsValues(support, transformedIndex, transformed, accounting, policy, cancellationToken);
            accounting.C01RmsScratchValueOccurrences = checked(accounting.C01RmsScratchValueOccurrences + transformedValues.Length);
            accounting.PeakC01RmsScratchValues = Math.Max(accounting.PeakC01RmsScratchValues, transformedValues.Length);
            int alternateOperationIndex = BeginOperation(accounting, policy, operationEvidence, candidateOrdinal, transformedIndex,
                "c01." + support.Expected.SupportKey + ".alternate-rms", WindowSensitivityNumericalOperationKind.C01MatchedAlternateRms, 1);
            if (alternateOperationIndex < 0)
            {
                yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessRatioMetric, WindowSensitivityMetricState.CalculationFailure, null, expected, realized, "ratio", "rms_adapter_invocation_limit");
                yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessReductionMetric, WindowSensitivityMetricState.CalculationFailure, null, expected, realized, "ratio", "rms_adapter_invocation_limit");
                yield break;
            }
            DescriptiveScalarRmsResult alternateOperation = numericalAdapter.AnalyzeRmsPopulation(
                transformedValues, transformed.Transformation!.TransformedSignal.NumericalUnit, numericContext, cancellationToken);
            CompleteOperation(operationEvidence, alternateOperationIndex, alternateOperation.Succeeded,
                alternateOperation.Diagnostics.Length, alternateOperation.Diagnostics.Sum(diagnostic => diagnostic.Warnings.Length));
            accounting.NumericalDiagnosticReferences = checked(accounting.NumericalDiagnosticReferences + alternateOperation.Diagnostics.Length);
            accounting.NumericalWarningReferences = checked(accounting.NumericalWarningReferences + alternateOperation.Diagnostics.Sum(diagnostic => diagnostic.Warnings.Length));
            if (!alternateOperation.Succeeded || !alternateOperation.RootMeanSquare.HasValue)
            {
                string reason = alternateOperation.ErrorCode ?? "matched_alternate_rms_failed";
                yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessRatioMetric, WindowSensitivityMetricState.CalculationFailure, null, expected, realized, "ratio", reason,
                    numericContext: alternateOperation.NumericContext, diagnostics: alternateOperation.Diagnostics);
                yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessReductionMetric, WindowSensitivityMetricState.CalculationFailure, null, expected, realized, "ratio", reason,
                    numericContext: alternateOperation.NumericContext, diagnostics: alternateOperation.Diagnostics);
                yield break;
            }
            transformedRms = alternateOperation.RootMeanSquare.Value;
            transformedContext = alternateOperation.NumericContext;
            transformedDiagnostics = alternateOperation.Diagnostics;
        }

        double ratio = transformedRms / referenceRms;
        if (!double.IsFinite(ratio))
        {
            yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessRatioMetric, WindowSensitivityMetricState.CalculationFailure, null, expected, realized, "ratio", "roughness_ratio_nonfinite");
            yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessReductionMetric, WindowSensitivityMetricState.CalculationFailure, null, expected, realized, "ratio", "roughness_ratio_nonfinite");
            yield break;
        }
        double reduction = 1d - ratio;
        yield return Metric(DescriptiveExperimentComparisonEngine.RoughnessRatioMetric, WindowSensitivityMetricState.Available, ratio, expected, realized, "ratio", null,
            numericContext: transformedContext ?? rmsOperation.NumericContext,
            diagnostics: rmsOperation.Diagnostics.AddRange(transformedDiagnostics));
        yield return double.IsFinite(reduction)
            ? Metric(DescriptiveExperimentComparisonEngine.RoughnessReductionMetric, WindowSensitivityMetricState.Available, reduction, expected, realized, "ratio", null,
                numericContext: transformedContext ?? rmsOperation.NumericContext,
                diagnostics: rmsOperation.Diagnostics.AddRange(transformedDiagnostics))
            : Metric(DescriptiveExperimentComparisonEngine.RoughnessReductionMetric, WindowSensitivityMetricState.CalculationFailure, null, expected, realized, "ratio", "roughness_reduction_nonfinite");
    }

    private static bool MatchedSupportIsFullSeries(
        WindowSensitivityRealizedSupport support,
        int configurationIndex,
        WindowSensitivityCellExecution cell,
        ExecutionAccounting accounting,
        WindowSensitivityExecutionResourcePolicy policy)
    {
        ImmutableArray<DescriptiveSeriesPoint> fullSeries = cell.FirstDifferenceMetrics?.Series?.Points ?? [];
        if (fullSeries.Length != support.Points.Length) return false;
        if (fullSeries.Length > policy.MaximumPeakC01DirectionScratchEntries) return false;
        bool[] matchedIndexes = new bool[fullSeries.Length];
        accounting.PeakC01DirectionScratchEntries = Math.Max(accounting.PeakC01DirectionScratchEntries, matchedIndexes.Length);
        foreach (WindowSensitivityRealizedSupportPoint matchedPoint in support.Points)
        {
            WindowSensitivityRealizedConfigurationValue? evaluated = matchedPoint.EvaluatedValues
                .SingleOrDefault(value => value.ConfigurationIndex == configurationIndex);
            if (evaluated is null
                || evaluated.ResultSeriesLocalIndex < 0 || evaluated.ResultSeriesLocalIndex >= fullSeries.Length
                || matchedIndexes[evaluated.ResultSeriesLocalIndex]
                || BitConverter.DoubleToInt64Bits(evaluated.Value) != BitConverter.DoubleToInt64Bits(fullSeries[evaluated.ResultSeriesLocalIndex].Value))
                return false;
            matchedIndexes[evaluated.ResultSeriesLocalIndex] = true;
        }
        return matchedIndexes.All(value => value);
    }

    private static double[] SelectMatchedRmsValues(
        WindowSensitivityRealizedSupport support,
        int configurationIndex,
        WindowSensitivityCellExecution cell,
        ExecutionAccounting accounting,
        WindowSensitivityExecutionResourcePolicy policy,
        CancellationToken cancellationToken)
    {
        int pointCount = support.Points.Length;
        long scratchEntries = checked(2L * pointCount);
        if (pointCount > policy.MaximumPeakC01RmsScratchValues
            || scratchEntries > policy.MaximumPeakC01RmsScratchEntries)
            throw new WindowSensitivityResourceException("c01_rms_scratch_limit");
        int[] localIndexes = new int[pointCount];
        double[] values = new double[pointCount];
        for (int index = 0; index < pointCount; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WindowSensitivityRealizedConfigurationValue evaluated = support.Points[index].EvaluatedValues
                .Single(value => value.ConfigurationIndex == configurationIndex);
            if (evaluated.ResultSeriesLocalIndex < 0
                || evaluated.ResultSeriesLocalIndex >= cell.FirstDifferenceMetrics!.Series!.Points.Length)
                throw new WindowSensitivitySupportIntegrityException("c01_rms_local_index_out_of_range");
            localIndexes[index] = evaluated.ResultSeriesLocalIndex;
            values[index] = evaluated.Value;
        }
        Array.Sort(localIndexes, values);
        for (int index = 1; index < localIndexes.Length; index++)
            if (localIndexes[index] == localIndexes[index - 1])
                throw new WindowSensitivitySupportIntegrityException("c01_rms_duplicate_local_index");
        accounting.PeakC01RmsScratchEntries = Math.Max(accounting.PeakC01RmsScratchEntries, scratchEntries);
        return values;
    }

    private static WindowSensitivityComparisonMetric CalculateC01NetChange(
        WindowSensitivityCellExecution identity,
        WindowSensitivityCellExecution transformed,
        WindowSensitivityRealizedSupport support)
    {
        int expected = support.Expected.OrderedKeys.Length;
        if (support.State is WindowSensitivityRealizedSupportState.UnavailableDueToExpectedSupport or WindowSensitivityRealizedSupportState.UnavailableDueToConfigurationFailure)
            return Metric(DescriptiveExperimentComparisonEngine.NetChangeDifferenceMetric, WindowSensitivityMetricState.Unavailable, null, expected, 0, "price", support.UnavailableReasonCode);
        if (support.Points.Length < 2)
            return Metric(DescriptiveExperimentComparisonEngine.NetChangeDifferenceMetric, WindowSensitivityMetricState.MathematicallyUndefined, null, expected, support.Points.Length, "price", "undefined.insufficient-common-level-endpoints");
        int leftIndex = Array.IndexOf(WindowSensitivityConfiguration.FixedMatrix.ToArray(), identity.Preflight.Configuration);
        int rightIndex = Array.IndexOf(WindowSensitivityConfiguration.FixedMatrix.ToArray(), transformed.Preflight.Configuration);
        WindowSensitivityRealizedSupportPoint first = support.Points.OrderBy(point => point.Operands[0].Expected.SourceMapping.OriginalSessionDate).First();
        WindowSensitivityRealizedSupportPoint last = support.Points.OrderBy(point => point.Operands[0].Expected.SourceMapping.OriginalSessionDate).Last();
        double leftChange = last.ValueFor(leftIndex) - first.ValueFor(leftIndex);
        double rightChange = last.ValueFor(rightIndex) - first.ValueFor(rightIndex);
        double difference = rightChange - leftChange;
        return double.IsFinite(leftChange) && double.IsFinite(rightChange) && double.IsFinite(difference)
            ? Metric(DescriptiveExperimentComparisonEngine.NetChangeDifferenceMetric, WindowSensitivityMetricState.Available, difference, expected, support.Points.Length, identity.Transformation!.TransformedSignal.NumericalUnit, null)
            : Metric(DescriptiveExperimentComparisonEngine.NetChangeDifferenceMetric, WindowSensitivityMetricState.CalculationFailure, null, expected, support.Points.Length, identity.Transformation!.TransformedSignal.NumericalUnit, "net_change_difference_nonfinite");
    }

    private static WindowSensitivityComparisonMetric CalculateC01Direction(
        WindowSensitivityCellExecution identity,
        WindowSensitivityCellExecution transformed,
        WindowSensitivityRealizedSupport support,
        CancellationToken cancellationToken)
    {
        int expected = support.Expected.OrderedKeys.Length;
        if (support.State is WindowSensitivityRealizedSupportState.UnavailableDueToExpectedSupport or WindowSensitivityRealizedSupportState.UnavailableDueToConfigurationFailure)
            return Metric(DescriptiveExperimentComparisonEngine.DirectionAgreementMetric, WindowSensitivityMetricState.Unavailable, null, expected, 0, "agreement", support.UnavailableReasonCode);
        if (support.Points.IsEmpty)
            return Metric(DescriptiveExperimentComparisonEngine.DirectionAgreementMetric, WindowSensitivityMetricState.MathematicallyUndefined, null, expected, 0, "agreement", "undefined.no-valid-matched-pairs", numerator: 0, denominator: 0, contingency: [0, 0, 0, 0, 0, 0, 0, 0, 0]);

        int leftIndex = Array.IndexOf(WindowSensitivityConfiguration.FixedMatrix.ToArray(), identity.Preflight.Configuration);
        int rightIndex = Array.IndexOf(WindowSensitivityConfiguration.FixedMatrix.ToArray(), transformed.Preflight.Configuration);
        Dictionary<int, double> leftLevels = identity.Transformation!.TransformedSignal.OriginalFittingRelativeCoordinates
            .Select((coordinate, index) => (coordinate, identity.Transformation.TransformedSignal.Values[index]))
            .ToDictionary(item => item.coordinate, item => item.Item2);
        Dictionary<int, double> rightLevels = transformed.Transformation!.TransformedSignal.OriginalFittingRelativeCoordinates
            .Select((coordinate, index) => (coordinate, transformed.Transformation.TransformedSignal.Values[index]))
            .ToDictionary(item => item.coordinate, item => item.Item2);
        int[] counts = new int[9];
        int numerator = 0;
        foreach (WindowSensitivityRealizedSupportPoint point in support.Points)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WindowSensitivityRealizedOperand[] leftStencil = point.Operands.Where(operand => operand.Expected.ConfigurationIndex == leftIndex).ToArray();
            WindowSensitivityRealizedOperand[] rightStencil = point.Operands.Where(operand => operand.Expected.ConfigurationIndex == rightIndex).ToArray();
            if (leftStencil.Length != 2 || rightStencil.Length != 2) throw new WindowSensitivitySupportIntegrityException("direction_stencil_invalid");
            int leftPrevious = leftStencil[0].Expected.FittingRelativeCoordinate;
            int leftEndpoint = leftStencil[1].Expected.FittingRelativeCoordinate;
            int rightPrevious = rightStencil[0].Expected.FittingRelativeCoordinate;
            int rightEndpoint = rightStencil[1].Expected.FittingRelativeCoordinate;
            if (leftEndpoint != leftPrevious + 1 || rightEndpoint != rightPrevious + 1
                || !leftLevels.TryGetValue(leftPrevious, out double leftStart) || !leftLevels.TryGetValue(leftEndpoint, out double leftEnd)
                || !rightLevels.TryGetValue(rightPrevious, out double rightStart) || !rightLevels.TryGetValue(rightEndpoint, out double rightEnd))
                throw new WindowSensitivitySupportIntegrityException("direction_level_endpoint_unavailable");
            double leftDelta = point.ValueFor(leftIndex);
            double rightDelta = point.ValueFor(rightIndex);
            if (!DescriptiveExperimentComparisonEngine.TryClassify(leftDelta, leftStart, leftEnd, DirectionClassificationPolicy.Initial, out DirectionClass leftClass)
                || !DescriptiveExperimentComparisonEngine.TryClassify(rightDelta, rightStart, rightEnd, DirectionClassificationPolicy.Initial, out DirectionClass rightClass))
                return Metric(DescriptiveExperimentComparisonEngine.DirectionAgreementMetric, WindowSensitivityMetricState.CalculationFailure, null, expected, numerator, "agreement", "direction_intermediate_nonfinite", numerator, numerator, counts.ToImmutableArray());
            int cell = DescriptiveExperimentComparisonEngine.DirectionContingencyCellIndex(leftClass, rightClass);
            counts[cell] = checked(counts[cell] + 1);
            if (leftClass == rightClass) numerator = checked(numerator + 1);
        }
        return Metric(DescriptiveExperimentComparisonEngine.DirectionAgreementMetric, WindowSensitivityMetricState.Available,
            (double)numerator / support.Points.Length, expected, support.Points.Length, "agreement", null,
            numerator, support.Points.Length, counts.ToImmutableArray());
    }

    private static List<WindowSensitivityC02Comparison> BuildC02Comparisons(
        WindowSensitivityCandidatePreflight candidate,
        IReadOnlyList<WindowSensitivityCellExecution> cells,
        IReadOnlyList<WindowSensitivityPopulationExecution> populations,
        List<string> failures,
        WindowSensitivityExecutionResourcePolicy policy,
        CancellationToken cancellationToken)
    {
        List<WindowSensitivityC02Comparison> results = new(12);
        foreach (int alternateWindow in new[] { 0, 2, 3 })
        for (int transform = 0; transform < 4; transform++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int leftIndex = alternateWindow * 4 + transform;
            int referenceIndex = 4 + transform;
            WindowSensitivityCellExecution left = cells[referenceIndex];
            WindowSensitivityCellExecution right = cells[leftIndex];
            List<WindowSensitivityFullWindowMetric> metrics = new(14);
            foreach (string identifier in ScalarMetricIdentifiers)
            {
                DescriptiveMetricValue? referenceMetric = FindMetric(left, identifier);
                DescriptiveMetricValue? comparisonMetric = FindMetric(right, identifier);
                (WindowSensitivityMetricState refState, double? refValue, string? refReason) = GetCellMetricState(left, referenceMetric);
                (WindowSensitivityMetricState cmpState, double? cmpValue, string? cmpReason) = GetCellMetricState(right, comparisonMetric);
                WindowSensitivityMetricState differenceState;
                double? difference = null;
                string? differenceReason = null;
                if (refState == WindowSensitivityMetricState.Available && cmpState == WindowSensitivityMetricState.Available)
                {
                    if (referenceMetric!.NumericalUnit != comparisonMetric!.NumericalUnit)
                        throw new WindowSensitivitySupportIntegrityException("c02_metric_unit_mismatch");
                    try
                    {
                        difference = WindowSensitivityC03Point.CheckedSubtract(cmpValue!.Value, refValue!.Value);
                        differenceState = WindowSensitivityMetricState.Available;
                    }
                    catch (ArithmeticException)
                    {
                        differenceState = WindowSensitivityMetricState.CalculationFailure;
                        differenceReason = "signed_difference_nonfinite";
                        AddFailure(failures, "c02." + identifier + ".signed_difference_nonfinite", policy);
                    }
                }
                else
                {
                    differenceState = refState == WindowSensitivityMetricState.CalculationFailure || cmpState == WindowSensitivityMetricState.CalculationFailure
                        ? WindowSensitivityMetricState.CalculationFailure
                        : refState == WindowSensitivityMetricState.Unavailable || cmpState == WindowSensitivityMetricState.Unavailable
                            ? WindowSensitivityMetricState.Unavailable
                            : WindowSensitivityMetricState.MathematicallyUndefined;
                    differenceReason = refReason ?? cmpReason ?? "comparison_operand_unavailable";
                }
                metrics.Add(new WindowSensitivityFullWindowMetric(
                    identifier,
                    referenceMetric?.NumericalUnit ?? comparisonMetric?.NumericalUnit ?? "unitless",
                    refState,
                    refValue,
                    refReason,
                    cmpState,
                    cmpValue,
                    cmpReason,
                    differenceState,
                    difference,
                    differenceReason));
            }
            string window = WindowSensitivityWindowDefinition.FixedPolicies[alternateWindow].Identifier;
            string transformation = "E" + (transform + 1).ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
            string populationKey = $"P-C02-{window}-W02-{transformation}";
            WindowSensitivityConfigurationPreflight referencePreflight = candidate.Configurations[referenceIndex];
            WindowSensitivityConfigurationPreflight comparisonPreflight = candidate.Configurations[leftIndex];
            results.Add(new WindowSensitivityC02Comparison(
                populationKey,
                window,
                transformation,
                referencePreflight.FittingSupport?.FittingSupportIdentity,
                comparisonPreflight.FittingSupport?.FittingSupportIdentity,
                left.Transformation?.TransformedSignal.Count ?? 0,
                right.Transformation?.TransformedSignal.Count ?? 0,
                referencePreflight.FittingSupport?.Metadata.FittingStartSession,
                comparisonPreflight.FittingSupport?.Metadata.FittingStartSession,
                metrics));
        }
        return results;
    }

    private static (WindowSensitivityMetricState State, double? Value, string? Reason) GetCellMetricState(
        WindowSensitivityCellExecution cell,
        DescriptiveMetricValue? metric)
    {
        if (!cell.Succeeded) return (WindowSensitivityMetricState.Unavailable, null, cell.FailureCode ?? "cell_not_successful");
        if (metric is null) return (WindowSensitivityMetricState.Unavailable, null, "metric_not_retained");
        return metric.Status switch
        {
            DescriptiveMetricStatus.Available when metric.Value.HasValue => (WindowSensitivityMetricState.Available, metric.Value.Value, null),
            DescriptiveMetricStatus.MathematicallyUndefined => (WindowSensitivityMetricState.MathematicallyUndefined, null, metric.ReasonCode ?? "undefined"),
            DescriptiveMetricStatus.NumericalExecutionFailure => (WindowSensitivityMetricState.CalculationFailure, null, metric.ReasonCode ?? "numerical_failure"),
            _ => (WindowSensitivityMetricState.Unavailable, null, "metric_unavailable"),
        };
    }

    private List<WindowSensitivityC03Comparison> BuildC03Comparisons(
        WindowSensitivityCandidatePreflight candidate,
        IReadOnlyList<WindowSensitivityCellExecution> cells,
        IReadOnlyDictionary<string, WindowSensitivityRealizedSupport> supports,
        IReadOnlyList<WindowSensitivityPopulationExecution> populations,
        NumericContext numericContext,
        NumericalDependencyEvidence dependencyEvidence,
        ExecutionAccounting accounting,
        List<string> failures,
        WindowSensitivityExecutionResourcePolicy policy,
        List<WindowSensitivityNumericalOperationEvidence> operationEvidence,
        CancellationToken cancellationToken)
    {
        List<WindowSensitivityC03Comparison> results = new(24);
        foreach (int alternateWindow in new[] { 0, 2, 3 })
        for (int transform = 0; transform < 4; transform++)
        {
            string window = WindowSensitivityWindowDefinition.FixedPolicies[alternateWindow].Identifier;
            string transformation = "E" + (transform + 1).ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
            int leftIndex = alternateWindow * 4 + transform;
            int rightIndex = 4 + transform;
            string pairPopulation = $"P-C03-{window}-W02-{transformation}";
            string pairPrefix = $"C03-{window}-W02-{transformation}-";
            List<WindowSensitivityC03DomainSummary> pairDomains = new(4);
            List<WindowSensitivityC03DomainSummary> primaryDomains = new(4);
            foreach (WindowSupportDomain domain in Enum.GetValues<WindowSupportDomain>())
            {
                cancellationToken.ThrowIfCancellationRequested();
                string suffix = DomainKey(domain);
                WindowSensitivityRealizedSupport pairSupport = supports[pairPrefix + suffix];
                WindowSensitivityC03DomainSummary pairSummary = CreateC03DomainSummary(
                    candidate.Origin.ScheduleOrdinal, pairSupport, leftIndex, rightIndex, cells, numericContext, dependencyEvidence, accounting, policy, operationEvidence, failures, cancellationToken);
                pairDomains.Add(pairSummary);

                WindowSensitivityRealizedSupport all16Support = supports["ALL16-" + suffix];
                WindowSensitivityC03DomainSummary primarySummary = CreateC03DomainSummary(
                    candidate.Origin.ScheduleOrdinal, all16Support, leftIndex, rightIndex, cells, numericContext, dependencyEvidence, accounting, policy, operationEvidence, failures, cancellationToken);
                primaryDomains.Add(primarySummary);
            }
            results.Add(new WindowSensitivityC03Comparison(pairPopulation, window, transformation, false, pairDomains));
            results.Add(new WindowSensitivityC03Comparison("P-MATRIX16-REALIZED", window, transformation, true, primaryDomains));
        }
        return results;
    }

    private WindowSensitivityC03DomainSummary CreateC03DomainSummary(
        int candidateOrdinal,
        WindowSensitivityRealizedSupport support,
        int leftIndex,
        int rightIndex,
        IReadOnlyList<WindowSensitivityCellExecution> cells,
        NumericContext numericContext,
        NumericalDependencyEvidence dependencyEvidence,
        ExecutionAccounting accounting,
        WindowSensitivityExecutionResourcePolicy policy,
        List<WindowSensitivityNumericalOperationEvidence> operationEvidence,
        List<string> failures,
        CancellationToken cancellationToken)
    {
        WindowSensitivityMetricState state;
        string? reason = null;
        List<WindowSensitivityC03Point> points = [];
        double? mean = null;
        WindowSensitivityScalarStatisticsOutcome? statistics = null;
        if (support.State == WindowSensitivityRealizedSupportState.UnavailableDueToExpectedSupport)
        {
            state = WindowSensitivityMetricState.Unavailable;
            reason = support.UnavailableReasonCode;
        }
        else if (support.State == WindowSensitivityRealizedSupportState.UnavailableDueToConfigurationFailure)
        {
            state = WindowSensitivityMetricState.Unavailable;
            reason = support.UnavailableReasonCode;
        }
        else if (support.Points.IsEmpty)
        {
            state = WindowSensitivityMetricState.MathematicallyUndefined;
            reason = "undefined.empty-common-support";
        }
        else
        {
            try
            {
                foreach (WindowSensitivityRealizedSupportPoint supportPoint in support.Points)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ImmutableArray<WindowSensitivityComparisonOperand>.Builder operands = ImmutableArray.CreateBuilder<WindowSensitivityComparisonOperand>(12);
                    foreach (int configurationIndex in new[] { leftIndex, rightIndex })
                    foreach (WindowSensitivityRealizedOperand operand in supportPoint.Operands.Where(operand => operand.Expected.ConfigurationIndex == configurationIndex))
                    {
                        WindowExpectedSupportOperand expected = operand.Expected;
                        operands.Add(new WindowSensitivityComparisonOperand(
                            expected.ConfigurationIndex,
                            expected.ExpectedResultSeriesLocalIndex,
                            expected.TransformedValueOperandLocalIndex,
                            expected.FittingRelativeCoordinate,
                            (double)expected.ExpectedNumericalEvaluationCoordinate,
                            expected.ExpectedAvailabilityCoordinate,
                            expected.SourceMapping,
                            operand.Value));
                    }
                    string?[] leftContexts = GetOutputContextIdentities(supportPoint, leftIndex, cells, dependencyEvidence, accounting, policy, cancellationToken);
                    string?[] rightContexts = GetOutputContextIdentities(supportPoint, rightIndex, cells, dependencyEvidence, accounting, policy, cancellationToken);
                    WindowSensitivityPredicateState contextMatch = leftContexts.Any(identity => identity is null)
                        || rightContexts.Any(identity => identity is null)
                            ? WindowSensitivityPredicateState.Unestablished
                            : leftContexts.SequenceEqual(rightContexts, StringComparer.Ordinal)
                                ? WindowSensitivityPredicateState.EstablishedTrue
                                : WindowSensitivityPredicateState.EstablishedFalse;
                    double leftValue = supportPoint.ValueFor(leftIndex);
                    double rightValue = supportPoint.ValueFor(rightIndex);
                    points.Add(new WindowSensitivityC03Point(
                        supportPoint.AuthoritativeKey,
                        support,
                        operands,
                        leftIndex,
                        rightIndex,
                        leftValue,
                        rightValue,
                        leftContexts,
                        rightContexts,
                        ClassifyNumericalAgreement(leftValue, rightValue, contextMatch, numericContext)));
                    accounting.C03ComparisonOperandOccurrences = checked(accounting.C03ComparisonOperandOccurrences + operands.Count);
                    if (support.Expected.Role == WindowExpectedSupportRole.Complete16Matrix)
                        accounting.C03PrimaryPairOperandOccurrences = checked(accounting.C03PrimaryPairOperandOccurrences + operands.Count);
                }
            }
            catch (ArithmeticException)
            {
                points.Clear();
                state = WindowSensitivityMetricState.CalculationFailure;
                reason = "pointwise_signed_difference_nonfinite";
                AddFailure(failures, "c03." + support.Expected.SupportKey + "." + reason, policy);
                return new WindowSensitivityC03DomainSummary(
                    support,
                    Metric("aetherion.descriptive.window-sensitivity.common-coordinate.mean-signed-difference.v1", state, null,
                        support.Expected.OrderedKeys.Length, 0, Unit(cells, leftIndex), reason),
                    points);
            }

            if (points.Count > policy.MaximumPeakC03MeanScratchValues)
            {
                state = WindowSensitivityMetricState.CalculationFailure;
                reason = "c03_mean_scratch_limit";
            }
            else
            {
                double[] differences = points.Select(point => point.SignedDifference).ToArray();
                accounting.PeakC03MeanScratchValues = Math.Max(accounting.PeakC03MeanScratchValues, differences.Length);
                WindowSensitivityNumericalOperationKind operationKind = support.Expected.Role == WindowExpectedSupportRole.Complete16Matrix
                    ? WindowSensitivityNumericalOperationKind.C03PrimaryMean
                    : WindowSensitivityNumericalOperationKind.C03SupplementaryMean;
                int operationIndex = BeginOperation(accounting, policy, operationEvidence, candidateOrdinal, null,
                    "c03." + support.Expected.SupportKey + "." + leftIndex.ToString(System.Globalization.CultureInfo.InvariantCulture) + "." + rightIndex.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".mean",
                    operationKind, 1);
                if (operationIndex < 0)
                {
                    state = WindowSensitivityMetricState.CalculationFailure;
                    reason = "adapter_invocation_limit";
                }
                else
                {
                statistics = numericalAdapter.AnalyzeScalarPopulation(
                    operationKind,
                    differences,
                    Unit(cells, leftIndex),
                    numericContext,
                    cancellationToken);
                CompleteOperation(operationEvidence, operationIndex, statistics.Succeeded,
                    statistics.Diagnostics.Length, statistics.Diagnostics.Sum(diagnostic => diagnostic.Warnings.Length));
                accounting.NumericalDiagnosticReferences = checked(accounting.NumericalDiagnosticReferences + statistics.Diagnostics.Length);
                accounting.NumericalWarningReferences = checked(accounting.NumericalWarningReferences + statistics.Diagnostics.Sum(diagnostic => diagnostic.Warnings.Length));
                if (statistics.Succeeded && statistics.Mean.HasValue)
                {
                    mean = statistics.Mean.Value;
                    state = WindowSensitivityMetricState.Available;
                }
                else
                {
                    state = WindowSensitivityMetricState.CalculationFailure;
                    reason = statistics.ErrorCode ?? "c03_mean_failed";
                    AddFailure(failures, "c03." + support.Expected.SupportKey + "." + reason, policy);
                }
                }
            }
        }

        WindowSensitivityComparisonMetric metric = Metric(
            "aetherion.descriptive.window-sensitivity.common-coordinate.mean-signed-difference.v1",
            state,
            mean,
            support.Expected.OrderedKeys.Length,
            points.Count,
            Unit(cells, leftIndex),
            reason,
            numericContext: statistics?.NumericContext,
            diagnostics: statistics?.Diagnostics ?? []);
        return new WindowSensitivityC03DomainSummary(support, metric, points);
    }

    private static string?[] GetOutputContextIdentities(
        WindowSensitivityRealizedSupportPoint supportPoint,
        int configurationIndex,
        IReadOnlyList<WindowSensitivityCellExecution> cells,
        NumericalDependencyEvidence dependencyEvidence,
        ExecutionAccounting accounting,
        WindowSensitivityExecutionResourcePolicy policy,
        CancellationToken cancellationToken)
    {
        WindowSensitivityCellExecution cell = cells[configurationIndex];
        WindowSensitivityConfiguration configuration = cell.Preflight.Configuration;
        WindowSensitivityFittingSupportSnapshot? fitting = cell.Preflight.FittingSupport;
        WindowSensitivityWarmupSupport? warmup = cell.Preflight.WarmupSupport;
        EffectiveDescriptiveNumericContext? numericContext = cell.SignalMetrics?.NumericContext;
        if (fitting is null || warmup is null || numericContext is null)
            return [null];

        int inputCount = configuration.Transformation.Method == SignalTransformationMethod.Identity
            ? 1
            : configuration.Transformation.WindowSize!.Value;
        List<string?> identities = [];
        foreach (WindowSensitivityRealizedOperand operand in supportPoint.Operands)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (operand.Expected.ConfigurationIndex != configurationIndex) continue;
            int lastCoordinate = operand.Expected.FittingRelativeCoordinate;
            int firstCoordinate = lastCoordinate - inputCount + 1;
            if (firstCoordinate < -warmup.Values.Length || lastCoordinate >= fitting.FittingValues.Length)
            {
                identities.Add(null);
                continue;
            }
            IEnumerable<double> inputValues = RequiredInputValues(fitting, warmup, firstCoordinate, inputCount, cancellationToken);
            accounting.LocalTransformationContextIdentityCalculations = checked(accounting.LocalTransformationContextIdentityCalculations + 1);
            if (accounting.LocalTransformationContextIdentityCalculations > policy.MaximumLocalTransformationContextIdentityCalculations)
                throw new WindowSensitivityResourceException("local_transformation_context_identity_limit");
            identities.Add(WindowSensitivityExecutionIdentity.CalculateLocalTransformationContextIdentity(
                configuration.Transformation.ConfigurationIdentity,
                configuration.Transformation.EffectiveOptions,
                cell.Transformation!.TransformedSignal.NumericalUnit,
                numericContext,
                dependencyEvidence,
                inputValues,
                inputCount,
                cancellationToken));
        }
        return identities.Count == 0 ? [null] : identities.ToArray();
    }

    private static IEnumerable<double> RequiredInputValues(
        WindowSensitivityFittingSupportSnapshot fitting,
        WindowSensitivityWarmupSupport warmup,
        int firstCoordinate,
        int count,
        CancellationToken cancellationToken)
    {
        for (int offset = 0; offset < count; offset++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int coordinate = firstCoordinate + offset;
            decimal sourceValue = coordinate < 0
                ? warmup.Values[coordinate + warmup.Values.Length]
                : fitting.FittingValues[coordinate];
            yield return (double)sourceValue;
        }
    }

    private static WindowSensitivityPredicateState ClassifyNumericalAgreement(
        double left,
        double right,
        WindowSensitivityPredicateState localContextMatch,
        NumericContext numericContext)
    {
        if (localContextMatch == WindowSensitivityPredicateState.EstablishedTrue)
            return BitConverter.DoubleToInt64Bits(left) == BitConverter.DoubleToInt64Bits(right)
                ? WindowSensitivityPredicateState.EstablishedTrue
                : WindowSensitivityPredicateState.EstablishedFalse;

        double difference = Math.Abs(left - right);
        double tolerance = numericContext.AbsoluteTolerance
            + numericContext.RelativeTolerance * Math.Max(Math.Abs(left), Math.Abs(right));
        return double.IsFinite(difference) && double.IsFinite(tolerance) && difference <= tolerance
            ? WindowSensitivityPredicateState.EstablishedTrue
            : WindowSensitivityPredicateState.EstablishedFalse;
    }

    private List<WindowSensitivityAggregateRecord> BuildAggregates(
        IReadOnlyList<WindowSensitivityCandidateExecution> candidates,
        NumericContext numericContext,
        WindowSensitivityExecutionResourcePolicy policy,
        ExecutionAccounting accounting,
        List<WindowSensitivityNumericalOperationEvidence> operationEvidence,
        List<string> failures,
        CancellationToken cancellationToken)
    {
        List<WindowSensitivityAggregateRecord> rows = new(1_872);
        for (int role = 0; role < 3; role++)
        for (int configIndex = 0; configIndex < 16; configIndex++)
        foreach (string metric in ScalarMetricIdentifiers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int windowIndex = configIndex / 4;
            string populationKey = role switch
            {
                0 => WindowSensitivityPopulationKeys.FixedKeys[configIndex],
                1 => WindowSensitivityPopulationKeys.FixedKeys[16 + windowIndex],
                _ => WindowSensitivityPopulationKeys.FixedKeys[56],
            };
            rows.Add(BuildAggregate(
                $"cell.{role}.{configIndex}.{metric}", populationKey, metric, WindowSensitivityAggregateValueRole.CellMetric,
                candidates, candidate => GetCellAggregateValue(candidate, populationKey, configIndex, metric),
                numericContext, policy, accounting, operationEvidence, failures, cancellationToken));
        }

        for (int windowIndex = 0; windowIndex < 4; windowIndex++)
        for (int transform = 1; transform < 4; transform++)
        foreach (string metric in C01MetricIdentifiers)
        foreach (string populationKey in new[]
        {
            WindowSensitivityPopulationKeys.FixedKeys[16 + windowIndex],
            WindowSensitivityPopulationKeys.FixedKeys[20 + windowIndex * 3 + transform - 1],
        })
        {
            int comparisonIndex = windowIndex * 3 + transform - 1;
            rows.Add(BuildAggregate(
                $"c01.{comparisonIndex}.{populationKey}.{metric}", populationKey, metric, WindowSensitivityAggregateValueRole.C01Metric,
                candidates, candidate => GetC01AggregateValue(candidate, comparisonIndex, populationKey, metric),
                numericContext, policy, accounting, operationEvidence, failures, cancellationToken));
        }

        int groupIndex = 0;
        foreach (int windowIndex in new[] { 0, 2, 3 })
        for (int transform = 0; transform < 4; transform++)
        {
            string window = WindowSensitivityWindowDefinition.FixedPolicies[windowIndex].Identifier;
            string transformation = "E" + (transform + 1).ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
            string pairPopulation = $"P-C02-{window}-W02-{transformation}";
            foreach (string populationKey in new[] { pairPopulation, "P-MATRIX16-REALIZED" })
            foreach (string metric in ScalarMetricIdentifiers)
            foreach (WindowSensitivityAggregateValueRole valueRole in new[]
            {
                WindowSensitivityAggregateValueRole.C02Reference,
                WindowSensitivityAggregateValueRole.C02Comparison,
                WindowSensitivityAggregateValueRole.C02SignedDifference,
            })
            {
                rows.Add(BuildAggregate(
                    $"c02.{populationKey}.{groupIndex}.{metric}.{valueRole}", populationKey, metric, valueRole,
                    candidates,
                    candidate => GetC02AggregateValue(candidate, groupIndex, metric, valueRole),
                    numericContext, policy, accounting, operationEvidence, failures, cancellationToken));
            }
            groupIndex++;
        }

        groupIndex = 0;
        foreach (int _ in new[] { 0, 2, 3 })
        for (int transform = 0; transform < 4; transform++)
        {
            foreach (string populationKey in new[]
            {
                WindowSensitivityPopulationKeys.FixedKeys[44 + groupIndex],
                "P-MATRIX16-REALIZED",
            })
            foreach (WindowSupportDomain domain in Enum.GetValues<WindowSupportDomain>())
            {
                int c03Index = groupIndex * 2 + (populationKey == "P-MATRIX16-REALIZED" ? 1 : 0);
                rows.Add(BuildAggregate(
                    $"c03.{populationKey}.{groupIndex}.{domain}", populationKey,
                    "aetherion.descriptive.window-sensitivity.common-coordinate.mean-signed-difference.v1",
                    WindowSensitivityAggregateValueRole.C03MeanDifference,
                    candidates,
                    candidate => GetC03AggregateValue(candidate, c03Index, domain),
                    numericContext, policy, accounting, operationEvidence, failures, cancellationToken));
            }
            groupIndex++;
        }

        return rows;
    }

    private WindowSensitivityAggregateRecord BuildAggregate(
        string key,
        string populationKey,
        string metricIdentifier,
        WindowSensitivityAggregateValueRole role,
        IReadOnlyList<WindowSensitivityCandidateExecution> candidates,
        Func<WindowSensitivityCandidateExecution, (WindowSensitivityMetricState State, double? Value, string? Reason)> valueSelector,
        NumericContext numericContext,
        WindowSensitivityExecutionResourcePolicy policy,
        ExecutionAccounting accounting,
        List<WindowSensitivityNumericalOperationEvidence> operationEvidence,
        List<string> failures,
        CancellationToken cancellationToken)
    {
        List<WindowSensitivityAggregateOriginValue> values = new(candidates.Count);
        int eligible = 0;
        int attempted = 0;
        int successful = 0;
        List<double> defined = [];
        string unit = ResolveAggregateUnit(candidates, populationKey, metricIdentifier, role) ?? "unitless";
        foreach (WindowSensitivityCandidateExecution candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WindowSensitivityPopulationExecution population = candidate.Populations.Single(item => item.Eligibility.PopulationKey == populationKey);
            bool memberEligible = population.Eligibility.Eligible;
            bool memberAttempted = memberEligible;
            bool memberSucceeded = population.State == WindowSensitivityPopulationExecutionState.Succeeded;
            if (memberEligible) eligible++;
            if (memberAttempted) attempted++;
            if (memberSucceeded) successful++;
            (WindowSensitivityMetricState state, double? value, string? reason) = valueSelector(candidate);
            if (!memberEligible) { state = WindowSensitivityMetricState.Unavailable; value = null; reason = "population_ineligible"; }
            else if (!memberSucceeded) { state = WindowSensitivityMetricState.Unavailable; value = null; reason = "population_execution_failed"; }
            if (value.HasValue) defined.Add(value.Value);
            values.Add(new WindowSensitivityAggregateOriginValue(candidate.Preflight.Origin.ScheduleOrdinal, state, value, reason));
        }

        AggregateSummaryStatus summaryStatus;
        double? mean = null;
        double? minimum = null;
        double? maximum = null;
        string? summaryFailureCode = null;
        EffectiveDescriptiveNumericContext? effectiveContext = null;
        ImmutableArray<DescriptiveNumericalDiagnostic> summaryDiagnostics = [];
        int operationIndex = -1;
        if (defined.Count == 0)
        {
            summaryStatus = AggregateSummaryStatus.NoDefinedValues;
        }
        else if (defined.Count > policy.MaximumPeakAggregateScratchEntries)
        {
            summaryStatus = AggregateSummaryStatus.CalculationFailure;
            summaryFailureCode = "aggregate_scratch_limit";
            AddFailure(failures, "aggregate." + key + "." + summaryFailureCode, policy);
        }
        else if ((operationIndex = BeginOperation(accounting, policy, operationEvidence, -1, null,
            "aggregate." + key, WindowSensitivityNumericalOperationKind.AggregateStatistics, 1)) < 0)
        {
            summaryStatus = AggregateSummaryStatus.CalculationFailure;
            summaryFailureCode = "aggregate_adapter_invocation_limit";
            AddFailure(failures, "aggregate." + key + "." + summaryFailureCode, policy);
        }
        else
        {
            accounting.PeakAggregateScratchEntries = Math.Max(accounting.PeakAggregateScratchEntries, defined.Count);
            WindowSensitivityScalarStatisticsOutcome summary = numericalAdapter.AnalyzeScalarPopulation(
                WindowSensitivityNumericalOperationKind.AggregateStatistics,
                defined,
                unit,
                numericContext,
                cancellationToken);
            CompleteOperation(operationEvidence, operationIndex, summary.Succeeded,
                summary.Diagnostics.Length, summary.Diagnostics.Sum(diagnostic => diagnostic.Warnings.Length));
            accounting.NumericalDiagnosticReferences = checked(accounting.NumericalDiagnosticReferences + summary.Diagnostics.Length);
            accounting.NumericalWarningReferences = checked(accounting.NumericalWarningReferences + summary.Diagnostics.Sum(diagnostic => diagnostic.Warnings.Length));
            effectiveContext = summary.NumericContext;
            summaryDiagnostics = summary.Diagnostics;
            if (summary.Succeeded && summary.Mean.HasValue && summary.Minimum.HasValue && summary.Maximum.HasValue)
            {
                summaryStatus = AggregateSummaryStatus.Available;
                mean = summary.Mean.Value;
                minimum = summary.Minimum.Value;
                maximum = summary.Maximum.Value;
            }
            else
            {
                summaryStatus = AggregateSummaryStatus.CalculationFailure;
                summaryFailureCode = summary.ErrorCode ?? "aggregate_statistics_failed";
                AddFailure(failures, "aggregate." + key + "." + summaryFailureCode, policy);
            }
        }
        accounting.AggregateOriginSlots = checked(accounting.AggregateOriginSlots + candidates.Count);
        if (accounting.AggregateOriginSlots > policy.MaximumAggregateOriginSlots) throw new WindowSensitivityResourceException("aggregate_origin_slot_limit");
        accounting.AggregateRecords++;
        return new WindowSensitivityAggregateRecord(
            key, populationKey, metricIdentifier, role, unit, candidates.Count, eligible, attempted, successful, values,
            summaryStatus, mean, minimum, maximum, summaryFailureCode, effectiveContext, summaryDiagnostics);
    }

    private static (WindowSensitivityMetricState State, double? Value, string? Reason) GetCellAggregateValue(
        WindowSensitivityCandidateExecution candidate,
        string populationKey,
        int configurationIndex,
        string metricIdentifier)
    {
        WindowSensitivityCellExecution cell = candidate.Configurations[configurationIndex];
        return GetCellMetricState(cell, FindMetric(cell, metricIdentifier));
    }

    private static (WindowSensitivityMetricState State, double? Value, string? Reason) GetC01AggregateValue(
        WindowSensitivityCandidateExecution candidate,
        int comparisonIndex,
        string populationKey,
        string metricIdentifier)
    {
        WindowSensitivityC01Comparison comparison = candidate.C01Comparisons[comparisonIndex];
        WindowSensitivityComparisonMetric metric = comparison.Metrics.Single(item => item.Identifier == metricIdentifier);
        return (metric.State, metric.Value, metric.ReasonCode);
    }

    private static (WindowSensitivityMetricState State, double? Value, string? Reason) GetC02AggregateValue(
        WindowSensitivityCandidateExecution candidate,
        int comparisonIndex,
        string metricIdentifier,
        WindowSensitivityAggregateValueRole role)
    {
        WindowSensitivityFullWindowMetric metric = candidate.C02Comparisons[comparisonIndex].Metrics.Single(item => item.MetricIdentifier == metricIdentifier);
        return role switch
        {
            WindowSensitivityAggregateValueRole.C02Reference => (metric.ReferenceState, metric.ReferenceValue, metric.ReferenceReason),
            WindowSensitivityAggregateValueRole.C02Comparison => (metric.ComparisonState, metric.ComparisonValue, metric.ComparisonReason),
            _ => (metric.DifferenceState, metric.SignedDifference, metric.DifferenceReason),
        };
    }

    private static (WindowSensitivityMetricState State, double? Value, string? Reason) GetC03AggregateValue(
        WindowSensitivityCandidateExecution candidate,
        int comparisonIndex,
        WindowSupportDomain domain)
    {
        WindowSensitivityC03DomainSummary summary = candidate.C03Comparisons[comparisonIndex].Domains.Single(item => item.Domain == domain);
        return (summary.Metric.State, summary.Metric.Value, summary.Metric.ReasonCode);
    }

    private static string? ResolveAggregateUnit(
        IReadOnlyList<WindowSensitivityCandidateExecution> candidates,
        string populationKey,
        string metricIdentifier,
        WindowSensitivityAggregateValueRole role)
    {
        foreach (WindowSensitivityCandidateExecution candidate in candidates)
        {
            foreach (WindowSensitivityCellExecution cell in candidate.Configurations)
            {
                DescriptiveMetricValue? metric = FindMetric(cell, metricIdentifier);
                if (metric is not null) return metric.NumericalUnit;
            }
            WindowSensitivityComparisonMetric? comparisonMetric = candidate.C01Comparisons.SelectMany(item => item.Metrics).FirstOrDefault(item => item.Identifier == metricIdentifier);
            if (comparisonMetric is not null) return comparisonMetric.Unit;
            WindowSensitivityC03DomainSummary? c03 = candidate.C03Comparisons.SelectMany(item => item.Domains).FirstOrDefault(item => item.Metric.Identifier == metricIdentifier);
            if (c03 is not null) return c03.Metric.Unit;
        }
        return role switch
        {
            WindowSensitivityAggregateValueRole.C01Metric when metricIdentifier.Contains("roughness", StringComparison.Ordinal) => "ratio",
            WindowSensitivityAggregateValueRole.C01Metric when metricIdentifier.Contains("direction", StringComparison.Ordinal) => "agreement",
            _ => null,
        };
    }

    private static DescriptiveMetricValue? FindMetric(WindowSensitivityCellExecution cell, string identifier) =>
        cell.Succeeded ? cell.ScalarMetrics.FirstOrDefault(metric => metric.Identifier == identifier) : null;

    private static WindowSensitivityComparisonMetric Metric(
        string id,
        WindowSensitivityMetricState state,
        double? value,
        int expected,
        int realized,
        string unit,
        string? reason,
        int? numerator = null,
        int? denominator = null,
        ImmutableArray<int> contingency = default,
        EffectiveDescriptiveNumericContext? numericContext = null,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics = default) =>
        new(id, state, value, expected, realized, unit, reason, numerator, denominator, contingency, numericContext, diagnostics);

    private static string Unit(IReadOnlyList<WindowSensitivityCellExecution> cells, int index) =>
        cells[index].Transformation?.TransformedSignal.NumericalUnit
        ?? cells[index].Preflight.FittingSupport?.Metadata.NumericalUnit
        ?? "unitless";

    private static string DomainKey(WindowSupportDomain domain) => domain switch
    {
        WindowSupportDomain.Levels => "levels",
        WindowSupportDomain.EndpointAlignedResiduals => "residuals",
        WindowSupportDomain.FirstDifferences => "first-differences",
        WindowSupportDomain.SecondDifferences => "second-differences",
        _ => throw new ArgumentOutOfRangeException(nameof(domain)),
    };

    private bool TryCalculateBounds(
        WindowSensitivityPreflightResult preflight,
        WindowSensitivityExecutionResourcePolicy policy,
        WindowSensitivityPreflightRetentionCounts authoritativePreflightCounts,
        long reconstructedEntries,
        out WindowSensitivityExecutionRetentionCounts expected,
        out string? failure)
    {
        int candidateCount = preflight.Candidates.Length;
        long eligibleCells = preflight.Candidates.Sum(candidate => candidate.Configurations.LongCount(cell => cell.EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible));
        long c01Rms = 0;
        long c01AlternateRms = 0;
        long c03Means = 0;
        long c01Points = 0;
        long c03PairPoints = 0;
        long c03PrimaryPoints = 0;
        foreach (WindowSensitivityCandidatePreflight candidate in preflight.Candidates)
        {
            c01Points = checked(c01Points + candidate.ExpectedSupports.Where(support => support.Role == WindowExpectedSupportRole.C01Pair).Sum(support => (long)support.OrderedKeys.Length));
            c03PairPoints = checked(c03PairPoints + candidate.ExpectedSupports.Where(support => support.Role == WindowExpectedSupportRole.C03Pair).Sum(support => (long)support.OrderedKeys.Length));
            long all16Points = candidate.ExpectedSupports.Where(support => support.Role == WindowExpectedSupportRole.Complete16Matrix).Sum(support => (long)support.OrderedKeys.Length);
            c03PrimaryPoints = checked(c03PrimaryPoints + all16Points * 12);
            foreach (WindowExpectedComparisonSupport support in candidate.ExpectedSupports)
            {
                if (support.ExpectedState == WindowExpectedSupportState.Available && support.OrderedKeys.Length > 0)
                {
                    if (support.Role == WindowExpectedSupportRole.C03Pair) c03Means++;
                    else if (support.Role == WindowExpectedSupportRole.Complete16Matrix) c03Means = checked(c03Means + 12);
                    if (support.Role == WindowExpectedSupportRole.C01Pair && support.Domain == WindowSupportDomain.FirstDifferences)
                    {
                        c01Rms++;
                        if (RequiresAlternateMatchedRms(candidate, support)) c01AlternateRms++;
                    }
                }
            }
        }
        long aggregateOps = CountPotentialAggregateOperations(preflight);
        long c01MatchedRmsUpper = checked(c01Rms + c01AlternateRms);
        long adapterUpper = checked(eligibleCells * 5 + c01MatchedRmsUpper + c03Means + aggregateOps);
        long tensorSpaceUpper = checked(eligibleCells * 10 + c01MatchedRmsUpper + c03Means + aggregateOps);
        long seriesValues = 0;
        long principalSeriesValues = 0;
        long aggregateSlots = checked((long)candidateCount * WindowSensitivityExecutionResourcePolicy.HardMaximumAggregateRecords);
        foreach (WindowSensitivityCandidatePreflight candidate in preflight.Candidates)
        foreach (WindowSensitivityConfigurationPreflight cell in candidate.Configurations)
            if (cell.EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible)
            {
                principalSeriesValues = checked(principalSeriesValues + cell.ExpectedOutputLength);
                seriesValues = checked(seriesValues + (4L * cell.ExpectedOutputLength) - 3L);
            }
        long comparisonRecords = checked((long)candidateCount * 48);
        long comparisonPoints = checked(c01Points + c03PairPoints + c03PrimaryPoints);
        expected = new WindowSensitivityExecutionRetentionCounts(
            candidateCount, checked((long)candidateCount * 16), eligibleCells, adapterUpper, tensorSpaceUpper,
            c01MatchedRmsUpper,
            reconstructedEntries, seriesValues, comparisonRecords, comparisonPoints, c01Points,
            c03PairPoints, c03PrimaryPoints, WindowSensitivityExecutionResourcePolicy.HardMaximumAggregateRecords,
            aggregateSlots, policy.MaximumDiagnosticReferences)
        {
            WarningReferences = policy.MaximumWarningReferences,
            AuthoritativePreflightRevalidationEntries = policy.MaximumAuthoritativePreflightRevalidationEntries,
            FittingSnapshotDecimalValues = policy.MaximumFittingSnapshotDecimalValues,
            WarmupDecimalValues = policy.MaximumWarmupDecimalValues,
            AuthoritativePreflightSupportIndexOperandOccurrences = WindowSensitivitySupportAccounting.AcceptedCombinedSupportOperandLimit,
            AuthoritativePreflightPeakSupportIndexOperandEntries = policy.MaximumPeakTemporarySupportIndexOperandEntries,
            RetainedOriginalSeriesValues = policy.MaximumRetainedOriginalSeriesValues,
            RealizedSupportRecords = policy.MaximumRealizedSupportRecords,
            RealizedSupportPointRecords = policy.MaximumRealizedSupportPointRecords,
            RealizedSupportOperandOccurrences = policy.MaximumRealizedSupportOperandOccurrences,
            SourceMappingReferenceOccurrences = policy.MaximumSourceMappingReferenceOccurrences,
            MetricRecords = policy.MaximumMetricRecords,
            ComparisonMetricRecords = policy.MaximumComparisonMetricRecords,
            C02MetricRecords = policy.MaximumC02MetricRecords,
            C02ScalarValueOccurrences = policy.MaximumC02ScalarValueOccurrences,
            ScalarValueOccurrences = policy.MaximumScalarValueOccurrences,
            C03ComparisonOperandOccurrences = policy.MaximumC03ComparisonOperandOccurrences,
            C03PrimaryPairOperandOccurrences = policy.MaximumC03PrimaryPairOperandOccurrences,
            C03SupplementaryMeanRecords = checked((long)candidateCount * 48),
            C03PrimaryMeanRecords = checked((long)candidateCount * 48),
            LocalTransformationContextIdentityCalculations = policy.MaximumLocalTransformationContextIdentityCalculations,
            C01RmsScratchValueOccurrences = policy.MaximumC01RmsScratchValueOccurrences,
            PrincipalSeriesValues = principalSeriesValues,
            NumericalDiagnosticReferences = policy.MaximumDiagnosticReferences,
            NumericalWarningReferences = policy.MaximumWarningReferences,
            PeakTemporarySupportIndexOperandEntries = policy.MaximumPeakTemporarySupportIndexOperandEntries,
            PeakC01RmsScratchValues = policy.MaximumPeakC01RmsScratchValues,
            PeakC01RmsScratchEntries = policy.MaximumPeakC01RmsScratchEntries,
            PeakC01DirectionScratchEntries = policy.MaximumPeakC01DirectionScratchEntries,
            PeakC03MeanScratchValues = policy.MaximumPeakC03MeanScratchValues,
            PeakAggregateScratchEntries = policy.MaximumPeakAggregateScratchEntries,
            IdentityEncodingBufferBytes = policy.MaximumIdentityEncodingBufferBytes,
        };
        if (authoritativePreflightCounts.TemporaryPreparationDecimalValueEntries > policy.MaximumAuthoritativePreflightRevalidationEntries
            || authoritativePreflightCounts.TemporarySupportIndexOperandOccurrences + authoritativePreflightCounts.ExpectedSupportOperandOccurrences
                > WindowSensitivitySupportAccounting.AcceptedCombinedSupportOperandLimit
            || authoritativePreflightCounts.PeakTemporarySupportIndexOperandEntries > policy.MaximumPeakTemporarySupportIndexOperandEntries)
            failure = "authoritative_revalidation_resource_limit";
        else if (eligibleCells > policy.MaximumConfigurationAttempts) failure = "configuration_attempt_limit";
        else if (adapterUpper > policy.MaximumAdapterInvocations) failure = "adapter_invocation_limit";
        else if (tensorSpaceUpper > policy.MaximumTensorSpaceOperations) failure = "tensorspace_operation_limit";
        else if (c01MatchedRmsUpper > policy.MaximumC01MatchedRmsOperations) failure = "c01_matched_rms_operation_limit";
        else if (reconstructedEntries > policy.MaximumReconstructedPreparationEntries) failure = "reconstructed_preparation_limit";
        else if (seriesValues > policy.MaximumRetainedSeriesValues) failure = "retained_series_value_limit";
        else if (comparisonRecords > policy.MaximumComparisonRecords) failure = "comparison_record_limit";
        else if (comparisonPoints > policy.MaximumComparisonPoints) failure = "comparison_point_limit";
        else if (c01Points > policy.MaximumC01MatchedPoints) failure = "c01_point_limit";
        else if (c03PairPoints > policy.MaximumC03PairSpecificPoints) failure = "c03_pair_point_limit";
        else if (c03PrimaryPoints > policy.MaximumC03PrimaryPoints) failure = "c03_primary_point_limit";
        else if (aggregateSlots > policy.MaximumAggregateOriginSlots) failure = "aggregate_origin_slot_limit";
        else if (WindowSensitivityExecutionResourcePolicy.HardMaximumAggregateRecords > policy.MaximumAggregateRecords) failure = "aggregate_record_limit";
        else if (aggregateOps > policy.MaximumAdapterInvocations) failure = "aggregate_adapter_limit";
        else failure = null;
        return failure is null;
    }

    private static long CountPotentialAggregateOperations(WindowSensitivityPreflightResult preflight)
    {
        HashSet<string> rows = new(StringComparer.Ordinal);
        foreach (WindowSensitivityCandidatePreflight candidate in preflight.Candidates)
        {
            bool Potential(string key) => candidate.Populations.Single(population => population.PopulationKey == key).Eligible;
            for (int config = 0; config < 16; config++)
            {
                int window = config / 4;
                foreach (string pop in new[] { WindowSensitivityPopulationKeys.FixedKeys[config], WindowSensitivityPopulationKeys.FixedKeys[16 + window], WindowSensitivityPopulationKeys.FixedKeys[56] })
                    if (Potential(pop)) foreach (string metric in ScalarMetricIdentifiers) rows.Add("cell|" + pop + "|" + config + "|" + metric);
            }
            for (int window = 0; window < 4; window++)
            for (int transform = 1; transform < 4; transform++)
            {
                string fourway = WindowSensitivityPopulationKeys.FixedKeys[16 + window];
                string pair = WindowSensitivityPopulationKeys.FixedKeys[20 + window * 3 + transform - 1];
                int comparisonIndex = window * 3 + transform - 1;
                foreach (string pop in new[] { fourway, pair })
                    if (Potential(pop)) foreach (string metric in C01MetricIdentifiers) rows.Add("c01|" + comparisonIndex + "|" + pop + "|" + metric);
            }
            int groupIndex = 0;
            foreach (int window in new[] { 0, 2, 3 })
            for (int transform = 0; transform < 4; transform++)
            {
                string windowId = WindowSensitivityWindowDefinition.FixedPolicies[window].Identifier;
                string transformation = "E" + (transform + 1).ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
                string pair = $"P-C02-{windowId}-W02-{transformation}";
                foreach (string pop in new[] { pair, WindowSensitivityPopulationKeys.FixedKeys[56] })
                    if (Potential(pop)) foreach (string metric in ScalarMetricIdentifiers)
                    foreach (WindowSensitivityAggregateValueRole role in new[] { WindowSensitivityAggregateValueRole.C02Reference, WindowSensitivityAggregateValueRole.C02Comparison, WindowSensitivityAggregateValueRole.C02SignedDifference })
                        rows.Add("c02|" + groupIndex + "|" + pop + "|" + metric + "|" + role);
                groupIndex++;
            }
            groupIndex = 0;
            foreach (int window in new[] { 0, 2, 3 })
            for (int transform = 0; transform < 4; transform++)
            {
                string windowId = WindowSensitivityWindowDefinition.FixedPolicies[window].Identifier;
                string transformation = "E" + (transform + 1).ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
                string pair = $"P-C03-{windowId}-W02-{transformation}";
                string c03SupportPrefix = $"C03-{windowId}-W02-{transformation}-";
                foreach (WindowSupportDomain domain in Enum.GetValues<WindowSupportDomain>())
                {
                    bool pairHasSupport = candidate.ExpectedSupports.Any(support => support.SupportKey == c03SupportPrefix + DomainKey(domain)
                        && support.ExpectedState == WindowExpectedSupportState.Available && !support.OrderedKeys.IsEmpty);
                    bool all16HasSupport = candidate.ExpectedSupports.Any(support => support.SupportKey == "ALL16-" + DomainKey(domain)
                        && support.ExpectedState == WindowExpectedSupportState.Available && !support.OrderedKeys.IsEmpty);
                    if (pairHasSupport && Potential(pair)) rows.Add("c03|" + groupIndex + "|" + pair + "|" + domain);
                    if (all16HasSupport && Potential(WindowSensitivityPopulationKeys.FixedKeys[56])) rows.Add("c03|" + groupIndex + "|P-MATRIX16-REALIZED|" + domain);
                }
                groupIndex++;
            }
        }
        return rows.Count;
    }

    private static bool RequiresAlternateMatchedRms(
        WindowSensitivityCandidatePreflight candidate,
        WindowExpectedComparisonSupport support)
    {
        int alternateIndex = support.ConfigurationIndexes[^1];
        int fullSeriesLength = candidate.Configurations[alternateIndex].ExpectedOutputLength - 1;
        if (fullSeriesLength < 0 || support.OrderedKeys.Length != fullSeriesLength) return true;
        bool[] matchedIndexes = new bool[fullSeriesLength];
        foreach (WindowExpectedSupportPoint point in support.OrderedKeys)
        {
            int? resultIndex = null;
            foreach (WindowExpectedSupportOperand operand in point.OrderedOperands)
                if (operand.ConfigurationIndex == alternateIndex)
                    resultIndex = operand.ExpectedResultSeriesLocalIndex;
            if (!resultIndex.HasValue || resultIndex.Value < 0 || resultIndex.Value >= fullSeriesLength
                || matchedIndexes[resultIndex.Value]) return true;
            matchedIndexes[resultIndex.Value] = true;
        }
        return matchedIndexes.Any(matched => !matched);
    }

    private static WindowSensitivityExecutionResult Failed(WindowSensitivitySpecification specification, string code) =>
        WindowSensitivityExecutionResult.Failed(specification, DiagnosticPrefix + code);

    private static WindowSensitivityExecutionResult FailedWithNumericalEvidence(
        WindowSensitivitySpecification specification,
        string code,
        IReadOnlyCollection<WindowSensitivityNumericalOperationEvidence> operations)
    {
        long adapterInvocations = operations.LongCount(operation => operation.AdapterInvoked);
        long tensorSpaceReservations = operations.Sum(operation => (long)operation.TensorSpaceOperationReservations);
        long c01MatchedRmsOperations = operations.LongCount(operation => operation.AdapterInvoked
            && operation.Operation is WindowSensitivityNumericalOperationKind.C01MatchedIdentityRms
                or WindowSensitivityNumericalOperationKind.C01MatchedAlternateRms);
        WindowSensitivityExecutionRetentionCounts actualCounts = new(
            0, 0, 0, adapterInvocations, tensorSpaceReservations, c01MatchedRmsOperations, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        return WindowSensitivityExecutionResult.Failed(
            specification,
            DiagnosticPrefix + code,
            operations,
            actualCounts);
    }

    private void Checkpoint(WindowSensitivityExecutionCheckpoint point, CancellationToken token)
    {
        checkpoint(point, token);
        token.ThrowIfCancellationRequested();
    }

    private static void AddFailure(List<string> failures, string code, WindowSensitivityExecutionResourcePolicy policy)
    {
        if (failures.Contains(code, StringComparer.Ordinal)) return;
        if (failures.Count >= policy.MaximumDiagnosticReferences) throw new WindowSensitivityResourceException("failure_reference_limit");
        failures.Add(code);
    }

    private static void AddComparisonFailureReferences(
        IEnumerable<WindowSensitivityC01Comparison> c01,
        IEnumerable<WindowSensitivityC02Comparison> c02,
        IEnumerable<WindowSensitivityC03Comparison> c03,
        List<string> failures,
        WindowSensitivityExecutionResourcePolicy policy)
    {
        foreach (WindowSensitivityC01Comparison comparison in c01)
        foreach (WindowSensitivityComparisonMetric metric in comparison.Metrics)
            if (metric.State == WindowSensitivityMetricState.CalculationFailure)
                AddFailure(failures, $"c01.{comparison.PopulationKey}.{metric.Identifier}.{metric.ReasonCode}", policy);

        foreach (WindowSensitivityC02Comparison comparison in c02)
        foreach (WindowSensitivityFullWindowMetric metric in comparison.Metrics)
        {
            if (metric.ReferenceState == WindowSensitivityMetricState.CalculationFailure)
                AddFailure(failures, $"c02.{comparison.PopulationKey}.{metric.MetricIdentifier}.reference.{metric.ReferenceReason}", policy);
            if (metric.ComparisonState == WindowSensitivityMetricState.CalculationFailure)
                AddFailure(failures, $"c02.{comparison.PopulationKey}.{metric.MetricIdentifier}.comparison.{metric.ComparisonReason}", policy);
            if (metric.DifferenceState == WindowSensitivityMetricState.CalculationFailure)
                AddFailure(failures, $"c02.{comparison.PopulationKey}.{metric.MetricIdentifier}.difference.{metric.DifferenceReason}", policy);
        }

        foreach (WindowSensitivityC03Comparison comparison in c03)
        foreach (WindowSensitivityC03DomainSummary domain in comparison.Domains)
            if (domain.Metric.State == WindowSensitivityMetricState.CalculationFailure)
                AddFailure(failures, $"c03.{comparison.PopulationKey}.{domain.Domain}.{domain.Metric.ReasonCode}", policy);
    }

    private static string Unit(IReadOnlyList<WindowSensitivityCellExecution> cells, int index, bool _ = false) => Unit(cells, index);

    private sealed class ExecutionAccounting
    {
        public long ConfigurationAttempts;
        public long AdapterInvocations;
        public long TensorSpaceOperationsReserved;
        public long C01MatchedRmsOperations;
        public long ReconstructedPreparationEntries;
        public long RetainedSeriesValues;
        public long RetainedOriginalSeriesValues;
        public long ComparisonRecords;
        public long ComparisonPoints;
        public long C01MatchedPoints;
        public long C01RmsScratchValueOccurrences;
        public long C03PairSpecificPoints;
        public long C03PrimaryPoints;
        public long C03ComparisonOperandOccurrences;
        public long C03PrimaryPairOperandOccurrences;
        public long PeakC01RmsScratchValues;
        public long PeakC01RmsScratchEntries;
        public long PeakC01DirectionScratchEntries;
        public long PeakC03MeanScratchValues;
        public long PeakAggregateScratchEntries;
        public long NumericalDiagnosticReferences;
        public long NumericalWarningReferences;
        public long AggregateRecords;
        public long AggregateOriginSlots;
        public long DiagnosticReferences;
        public long WarningReferences;
        public long AuthoritativePreflightRevalidationEntries;
        public long AuthoritativePreflightSupportIndexOperandOccurrences;
        public long AuthoritativePreflightPeakSupportIndexOperandEntries;
        public long LocalTransformationContextIdentityCalculations;

        public WindowSensitivityExecutionRetentionCounts ToCounts(
            IReadOnlyList<WindowSensitivityCandidateExecution> candidates,
            IReadOnlyList<WindowSensitivityAggregateRecord> aggregates,
            int failures,
            IReadOnlyCollection<WindowSensitivityNumericalOperationEvidence> operations)
        {
            WindowSensitivityCellExecution[] cells = candidates.SelectMany(candidate => candidate.Configurations).ToArray();
            WindowSensitivityRealizedSupport[] supports = candidates.SelectMany(candidate => candidate.RealizedSupports).ToArray();
            WindowSensitivityNumericalOperationEvidence[] operationArray = operations.ToArray();
            WindowSensitivityFullWindowMetric[] c02Metrics = candidates.SelectMany(candidate => candidate.C02Comparisons)
                .SelectMany(comparison => comparison.Metrics).ToArray();
            long metricRecords = cells.Sum(cell => (long)(cell.SignalMetrics?.Metrics.Length ?? 0)
                    + (cell.ResidualMetrics?.Metrics.Length ?? 0)
                    + (cell.FirstDifferenceMetrics?.Metrics.Length ?? 0)
                    + (cell.SecondDifferenceMetrics?.Metrics.Length ?? 0))
                + candidates.Sum(candidate => candidate.C01Comparisons.Sum(comparison => (long)comparison.Metrics.Length)
                    + candidate.C02Comparisons.Sum(comparison => (long)comparison.Metrics.Length)
                    + candidate.C03Comparisons.Sum(comparison => (long)comparison.Domains.Length));
            long comparisonMetricRecords = candidates.Sum(candidate => candidate.C01Comparisons.Sum(comparison => (long)comparison.Metrics.Length)
                + candidate.C02Comparisons.Sum(comparison => (long)comparison.Metrics.Length)
                + candidate.C03Comparisons.Sum(comparison => (long)comparison.Domains.Length));
            long realizedSupportOperandOccurrences = supports.Sum(support => support.Points.Sum(point => (long)point.Operands.Length));
            long sourceMappings = cells.Where(cell => cell.Succeeded).Sum(cell =>
                (long)cell.Transformation!.TransformedSignal.SourceMappings.Length
                + cell.Transformation.ResidualSignal.SourceMappings.Length
                + cell.Transformation.OriginalSeries.FittingMappings.Length
                + cell.Transformation.OriginalSeries.WarmupMappings.Length
                + cell.FirstDifferenceMetrics!.Series!.Points.Length
                + cell.SecondDifferenceMetrics!.Series!.Points.Length
                + new[] { cell.SignalMetrics, cell.ResidualMetrics, cell.FirstDifferenceMetrics, cell.SecondDifferenceMetrics }
                    .Where(operation => operation is not null)
                    .Sum(operation => operation!.Metrics.Sum(metric =>
                        (long)metric.OriginalCoordinateSupport.Length
                        + metric.ExpectedCoordinateSupport.Length
                        + (metric.SeriesResult?.Points.Length ?? 0))))
                + candidates.Sum(candidate => candidate.Preflight.ExpectedSupports.Sum(support => support.OrderedKeys.Sum(point => (long)point.OrderedOperands.Length)))
                + candidates.Sum(candidate => candidate.C03Comparisons.Sum(comparison => comparison.Domains.Sum(domain =>
                    domain.Points.Sum(point => (long)point.OrderedOperands.Length))));
            long principalSeriesValues = cells.Where(cell => cell.Succeeded)
                .Sum(cell => (long)cell.Transformation!.TransformedSignal.Values.Length);
            long c02ScalarValueOccurrences = c02Metrics.Sum(metric =>
                (metric.ReferenceValue.HasValue ? 1L : 0L)
                + (metric.ComparisonValue.HasValue ? 1L : 0L)
                + (metric.SignedDifference.HasValue ? 1L : 0L));
            long scalarValueOccurrences = cells.Sum(cell => (long)(cell.SignalMetrics?.Metrics.Count(metric => metric.Value.HasValue) ?? 0)
                    + (cell.ResidualMetrics?.Metrics.Count(metric => metric.Value.HasValue) ?? 0)
                    + (cell.FirstDifferenceMetrics?.Metrics.Count(metric => metric.Value.HasValue) ?? 0)
                    + (cell.SecondDifferenceMetrics?.Metrics.Count(metric => metric.Value.HasValue) ?? 0))
                + candidates.Sum(candidate => candidate.C01Comparisons.Sum(comparison => (long)comparison.Metrics.Count(metric => metric.Value.HasValue))
                    + candidate.C03Comparisons.Sum(comparison => comparison.Domains.Sum(domain => 1L + (long)domain.Points.Length * 3)))
                + c02ScalarValueOccurrences
                + aggregates.Sum(aggregate => (long)aggregate.OriginValues.Count(value => value.Value.HasValue)
                    + (aggregate.Mean.HasValue ? 1L : 0L)
                    + (aggregate.Minimum.HasValue ? 1L : 0L)
                    + (aggregate.Maximum.HasValue ? 1L : 0L));
            long fittingSnapshotValues = candidates.Sum(candidate => candidate.Preflight.Configurations
                .Select(cell => cell.FittingSupport)
                .Where(snapshot => snapshot is not null)
                .DistinctBy(snapshot => snapshot!.FittingSupportIdentity, StringComparer.Ordinal)
                .Sum(snapshot => (long)snapshot!.FittingValues.Length));
            long warmupSnapshotValues = candidates.Sum(candidate => candidate.Preflight.Configurations
                .Select(cell => cell.WarmupSupport)
                .Where(snapshot => snapshot is not null)
                .DistinctBy(snapshot => snapshot!.WarmupSupportIdentity, StringComparer.Ordinal)
                .Sum(snapshot => (long)snapshot!.Values.Length));
            long diagnostics = operationArray.Sum(operation => (long)operation.DiagnosticReferenceOccurrences);
            long warnings = operationArray.Sum(operation => (long)operation.WarningReferenceOccurrences);
            return new WindowSensitivityExecutionRetentionCounts(
                candidates.Count, checked((long)candidates.Count * 16), ConfigurationAttempts, AdapterInvocations, TensorSpaceOperationsReserved, C01MatchedRmsOperations,
                ReconstructedPreparationEntries, RetainedSeriesValues, ComparisonRecords, ComparisonPoints, C01MatchedPoints,
                C03PairSpecificPoints, C03PrimaryPoints, aggregates.Count, AggregateOriginSlots, DiagnosticReferences + failures + diagnostics)
            {
                WarningReferences = WarningReferences + warnings,
                AuthoritativePreflightRevalidationEntries = AuthoritativePreflightRevalidationEntries,
                AuthoritativePreflightSupportIndexOperandOccurrences = AuthoritativePreflightSupportIndexOperandOccurrences,
                AuthoritativePreflightPeakSupportIndexOperandEntries = AuthoritativePreflightPeakSupportIndexOperandEntries,
                FittingSnapshotDecimalValues = fittingSnapshotValues,
                WarmupDecimalValues = warmupSnapshotValues,
                RetainedOriginalSeriesValues = RetainedOriginalSeriesValues,
                PrincipalSeriesValues = principalSeriesValues,
                RealizedSupportRecords = supports.Length,
                RealizedSupportPointRecords = supports.Sum(support => (long)support.Points.Length),
                RealizedSupportOperandOccurrences = realizedSupportOperandOccurrences,
                SourceMappingReferenceOccurrences = sourceMappings,
                MetricRecords = metricRecords,
                ComparisonMetricRecords = comparisonMetricRecords,
                C02MetricRecords = c02Metrics.Length,
                C02ScalarValueOccurrences = c02ScalarValueOccurrences,
                ScalarValueOccurrences = scalarValueOccurrences,
                C03ComparisonOperandOccurrences = C03ComparisonOperandOccurrences,
                C03PrimaryPairOperandOccurrences = C03PrimaryPairOperandOccurrences,
                C03SupplementaryMeanRecords = operationArray.LongCount(operation => operation.Operation == WindowSensitivityNumericalOperationKind.C03SupplementaryMean && operation.AdapterInvoked),
                C03PrimaryMeanRecords = operationArray.LongCount(operation => operation.Operation == WindowSensitivityNumericalOperationKind.C03PrimaryMean && operation.AdapterInvoked),
                LocalTransformationContextIdentityCalculations = LocalTransformationContextIdentityCalculations,
                C01RmsScratchValueOccurrences = C01RmsScratchValueOccurrences,
                NumericalDiagnosticReferences = diagnostics,
                NumericalWarningReferences = warnings,
                PeakTemporarySupportIndexOperandEntries = AuthoritativePreflightPeakSupportIndexOperandEntries,
                PeakC01RmsScratchValues = PeakC01RmsScratchValues,
                PeakC01RmsScratchEntries = PeakC01RmsScratchEntries,
                PeakC01DirectionScratchEntries = PeakC01DirectionScratchEntries,
                PeakC03MeanScratchValues = PeakC03MeanScratchValues,
                PeakAggregateScratchEntries = PeakAggregateScratchEntries,
            };
        }
    }
}

internal sealed class WindowSensitivitySupportIntegrityException(string code) : Exception(code)
{
    public string Code { get; } = code;
}

internal sealed class WindowSensitivityResourceException(string code) : Exception(code)
{
    public string Code { get; } = code;
}
