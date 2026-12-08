using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Aetherion.Application.Research.Historical;
using Aetherion.Research.Contracts;

namespace Aetherion.ScientificValidation;

internal static class LongHistoryPilotExecutionRunner
{
    private static readonly JsonSerializerOptions ReportJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public static async Task RunAsync(
        string sourceBundleDirectory,
        string workRoot,
        string outputDirectory,
        string fixtureId,
        string variantId) => await RunCoreAsync(
            sourceBundleDirectory, workRoot, outputDirectory, fixtureId, variantId, cp1Compatibility: true).ConfigureAwait(false);

    public static async Task RunExperimentAsync(
        string sourceBundleDirectory,
        string workRoot,
        string outputDirectory,
        string fixtureId,
        string variantId) => await RunCoreAsync(
            sourceBundleDirectory, workRoot, outputDirectory, fixtureId, variantId, cp1Compatibility: false).ConfigureAwait(false);

    private static async Task RunCoreAsync(
        string sourceBundleDirectory,
        string workRoot,
        string outputDirectory,
        string fixtureId,
        string variantId,
        bool cp1Compatibility)
    {
        if (cp1Compatibility
            && !((fixtureId == "L01" && variantId == "baseline")
                || (fixtureId == "L07" && variantId == "compressed-d180")
                || (fixtureId == "L12" && variantId == "delayed-d249")))
        {
            throw new ArgumentOutOfRangeException(nameof(fixtureId), "The CP1 compatibility entry point accepts only its three frozen pilot pairs.");
        }

        string output = Path.GetFullPath(outputDirectory);
        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
            throw new IOException("Pilot output directory must be new or empty.");
        Directory.CreateDirectory(output);
        string partsDirectory = Path.Combine(output, "parts");
        string reportPath = Path.Combine(output, "production-run.v1.json");

        LongHistoryPreflightValidationRunner.PilotInputs inputs = await LongHistoryPreflightValidationRunner
            .PrepareExperimentAsync(sourceBundleDirectory, workRoot, fixtureId, variantId).ConfigureAwait(false);
        int[] sourceOrdinals = Enumerable.Range(0, 22).Select(index => 62 + 21 * index)
            .Append(511)
            .ToArray();
        object fixtureEvidence = new
        {
            id = inputs.FixtureId,
            variant = inputs.VariantId,
            description = cp1Compatibility
                ? "Architect-authorized bounded A2.1.2.2a.3.2 CP1 pilot."
                : "Frozen A2.1.2.2a.3.2 CP2 complete logical experiment.",
            scheduledOrdinals = sourceOrdinals,
            sourceCsvSha256 = inputs.SourceSha256,
            sourceCsvFile = inputs.CsvFile,
            sourceObservationCount = inputs.ObservationCount,
            maximumExpandedSegmentBytes = 128 * 1024 * 1024,
            maximumCompressedSegmentBytes = 32 * 1024 * 1024,
            fullStudyExecuted = false,
        };

        long allocatedBefore = GC.GetTotalAllocatedBytes(true);
        long workingSetBefore = GetWorkingSetBytes();
        Stopwatch executionTimer = Stopwatch.StartNew();
        WindowSensitivityExecutionResult execution = await new WindowSensitivityExecutionWorkflow()
            .ExecuteAsync(new WindowSensitivityExecutionRequest(
                new WindowSensitivityPreflightRequest(
                    Path.Combine(Path.GetFullPath(workRoot), fixtureId, variantId, "historical-store"),
                    inputs.SpecificationRequest),
                inputs.Preflight))
            .ConfigureAwait(false);
        executionTimer.Stop();
        long allocatedAfterExecution = GC.GetTotalAllocatedBytes(false);
        long workingSetAfterExecution = GetWorkingSetBytes();
        if (execution.Status != WindowSensitivityExecutionLifecycleStatus.Completed
            || execution.Candidates.Length != 23
            || execution.Aggregates.Length != 1_872
            || execution.PreflightIdentity != inputs.Preflight.PreflightIdentity
            || execution.ExecutionPolicyIdentity is null
            || execution.NumericalResultIdentity is null
            || execution.ResultContentIdentity is null
            || execution.DependencyEvidence is null)
        {
            throw new InvalidOperationException(
                $"{fixtureId}/{variantId}: pilot execution did not produce the complete accepted logical experiment; "
                + $"status={execution.Status}; failures={string.Join(';', execution.FailureCodes)}.");
        }

        int eligibleCells = execution.Candidates.Sum(candidate => candidate.Preflight.Configurations.Count(
            cell => cell.EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible));
        int successfulCells = execution.Candidates.Sum(candidate => candidate.Configurations.Count(
            cell => cell.Status == WindowSensitivityCellExecutionStatus.Succeeded));
        int failedCells = execution.Candidates.Sum(candidate => candidate.Configurations.Count(
            cell => cell.Status == WindowSensitivityCellExecutionStatus.Failed));
        if (eligibleCells != inputs.ExpectedEligibleCells
            || (cp1Compatibility && (failedCells != 0
                || execution.ActualRetentionCounts.AttemptedConfigurations != eligibleCells)))
        {
            throw new InvalidDataException(
                $"{fixtureId}/{variantId}: realized eligibility/outcomes differ from the frozen experiment contract; "
                + $"eligible={eligibleCells}; successful={successfulCells}; failed={failedCells}.");
        }

        Stopwatch exportTimer = Stopwatch.StartNew();
        await WindowSensitivityValidationRunner.WriteSegmentedPartsAsync(
            partsDirectory,
            fixtureEvidence,
            inputs.SourceEvidence,
            inputs.SpecificationRequest,
            inputs.Preflight,
            execution).ConfigureAwait(false);
        exportTimer.Stop();
        long allocatedAfterExport = GC.GetTotalAllocatedBytes(false);
        long workingSetAfterExport = GetWorkingSetBytes();

        FileInfo[] partFiles = Directory.GetFiles(partsDirectory, "*", SearchOption.AllDirectories)
            .Select(path => new FileInfo(path))
            .ToArray();
        object report = new
        {
            schema = cp1Compatibility
                ? "aetherion.a2.long-history-cp1-production-run.v1"
                : "aetherion.a2.long-history-cp2-production-run.v1",
            schemaVersion = 1,
            fixtureId = inputs.FixtureId,
            variantId = inputs.VariantId,
            sourceCsvSha256 = inputs.SourceSha256,
            importId = inputs.ImportId,
            datasetFingerprint = inputs.DatasetFingerprint,
            observationCount = inputs.ObservationCount,
            specificationIdentity = inputs.Preflight.Specification!.SpecificationIdentity,
            preflightIdentity = inputs.Preflight.PreflightIdentity,
            executionPolicyIdentity = execution.ExecutionPolicyIdentity,
            numericalResultIdentity = execution.NumericalResultIdentity,
            resultContentIdentity = execution.ResultContentIdentity,
            scheduledOriginCount = execution.Candidates.Length,
            eligibleConfigurationCount = eligibleCells,
            successfulConfigurationCount = successfulCells,
            failedConfigurationCount = failedCells,
            attemptedConfigurationCount = execution.ActualRetentionCounts.AttemptedConfigurations,
            configurationSlots = checked(execution.Candidates.Length * 16),
            aggregateCount = execution.Aggregates.Length,
            aggregateOriginAssociationCount = checked(execution.Aggregates.Length * execution.Candidates.Length),
            numericalOperationEvidenceCount = execution.NumericalOperations.Length,
            adapterInvocations = execution.ActualRetentionCounts.AdapterInvocations,
            tensorSpaceReservations = execution.ActualRetentionCounts.TensorSpaceOperationsReserved,
            observedTensorSpaceOperationAttempts = execution.ActualRetentionCounts.TensorSpaceOperationAttemptsObserved,
            expectedRetentionCounts = execution.ExpectedRetentionCounts,
            actualRetentionCounts = execution.ActualRetentionCounts,
            dependencyEvidence = new
            {
                execution.DependencyEvidence.CorePackageIdentity,
                execution.DependencyEvidence.CorePackageArchiveSha256,
                execution.DependencyEvidence.CoreResolvedPackageSha256,
                execution.DependencyEvidence.SignalProcessingPackageIdentity,
                execution.DependencyEvidence.SignalProcessingPackageArchiveSha256,
                execution.DependencyEvidence.SignalProcessingResolvedPackageSha256,
                coreAssembly = new { execution.DependencyEvidence.CoreAssembly.AssemblyIdentity, execution.DependencyEvidence.CoreAssembly.Sha256 },
                signalProcessingAssembly = new { execution.DependencyEvidence.SignalProcessingAssembly.AssemblyIdentity, execution.DependencyEvidence.SignalProcessingAssembly.Sha256 },
                execution.DependencyEvidence.SourceCommit,
                execution.DependencyEvidence.RuntimeDescription,
                execution.DependencyEvidence.ProcessArchitecture,
                execution.DependencyEvidence.OperatingSystemArchitecture,
            },
            timingsMilliseconds = new
            {
                sourceImport = inputs.ImportMilliseconds,
                authoritativePreflight = inputs.PreflightMilliseconds,
                numericalExecution = executionTimer.Elapsed.TotalMilliseconds,
                directSegmentedExport = exportTimer.Elapsed.TotalMilliseconds,
            },
            processMeasurements = new
            {
                workingSetBeforeExecutionBytes = workingSetBefore,
                workingSetAfterExecutionBytes = workingSetAfterExecution,
                workingSetAfterExportBytes = workingSetAfterExport,
                managedAllocationDeltaThroughExecutionBytes = allocatedAfterExecution - allocatedBefore,
                managedAllocationDeltaThroughExportBytes = allocatedAfterExport - allocatedBefore,
            },
            partsInventory = partFiles.OrderBy(file => Path.GetRelativePath(partsDirectory, file.FullName), StringComparer.Ordinal)
                .Select(file => new
                {
                    path = Path.GetRelativePath(partsDirectory, file.FullName).Replace(Path.DirectorySeparatorChar, '/'),
                    bytes = file.Length,
                }).ToArray(),
            partsExpandedBytes = partFiles.Sum(file => file.Length),
            completeStudyExecuted = false,
        };
        await File.WriteAllBytesAsync(reportPath, JsonSerializer.SerializeToUtf8Bytes(report, ReportJsonOptions)).ConfigureAwait(false);

        Console.WriteLine(
            $"{fixtureId}/{variantId}: eligible={eligibleCells}; successful={successfulCells}; attempted={execution.ActualRetentionCounts.AttemptedConfigurations}; "
            + $"aggregates={execution.Aggregates.Length}; specification={inputs.Preflight.Specification.SpecificationIdentity}; "
            + $"preflight={execution.PreflightIdentity}; numerical={execution.NumericalResultIdentity}; resultContent={execution.ResultContentIdentity}; "
            + $"runReport={reportPath}");
    }

    private static long GetWorkingSetBytes()
    {
        using Process process = Process.GetCurrentProcess();
        return process.WorkingSet64;
    }
}