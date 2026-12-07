using System.Collections.Immutable;
using System.IO.Compression;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Aetherion.Analysis.Contracts;
using Aetherion.Application.HistoricalData;
using Aetherion.Application.Research.Historical;
using Aetherion.Domain.Entities;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Historical;
using Aetherion.MarketData.Validation;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;
using TensorSpace.Core.Execution;

namespace Aetherion.ScientificValidation;

internal static class WindowSensitivityValidationRunner
{
    private static readonly DateOnly FirstSession = new(2022, 1, 3);
    private static readonly DateOnly ExceptionalClosure = new(2023, 4, 3);
    private const int SourceObservationCount = 280;
    private const int MaximumFixtureBytes = 128 * 1024 * 1024;
    private const int MaximumCompressedFixtureBytes = 32 * 1024 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(), new ImmutableArrayJsonConverterFactory(), new ExactDoubleJsonConverter() },
    };

    public static async Task RunAsync(string workRoot, string outputDirectory)
    {
        string fullWorkRoot = Path.GetFullPath(workRoot);
        string fullOutputDirectory = Path.GetFullPath(outputDirectory);
        Directory.CreateDirectory(fullWorkRoot);
        Directory.CreateDirectory(fullOutputDirectory);

        FixtureRun[] runs =
        [
            new("F01", [62], null, null, "Early partial eligibility at the first W01 identity threshold."),
            new("F02", [255], null, null, "Complete 16-cell matrix at 256 observations."),
            new("F03", [255, 276], null, null, "Two origins with different rolling and expanding fitting supports."),
            new("F04", [255], null, null, "Recoverable transformation failure after successful earlier numerical operations.", true),
            new("F04-late", [255], null, null, "Recoverable residual-metrics failure after successful transformation and signal metrics.", false, true),
            new("F05-compressed", [276], 180, null, "Compressed missing-session source mapping and local transformation context."),
            new("F05-delayed", [251, 272], null, (249, new DateTimeOffset(2023, 1, 3, 23, 0, 0, TimeSpan.Zero)), "Strict delayed availability at the exact origin cutoff."),
        ];

        foreach (FixtureRun run in runs)
        {
            await ExportRunAsync(run, fullWorkRoot, fullOutputDirectory).ConfigureAwait(false);
        }
    }

    public static async Task RunDirectExportValidationAsync(string workRoot, string outputDirectory, string partsDirectory)
    {
        string fullWorkRoot = Path.GetFullPath(workRoot);
        string fullOutputDirectory = Path.GetFullPath(outputDirectory);
        string fullPartsDirectory = Path.GetFullPath(partsDirectory);
        Directory.CreateDirectory(fullWorkRoot);
        Directory.CreateDirectory(fullOutputDirectory);
        Directory.CreateDirectory(fullPartsDirectory);

        FixtureRun[] runs =
        [
            new("F02", [255], null, null, "Complete 16-cell matrix at 256 observations."),
            new("F03", [255, 276], null, null, "Two origins with different rolling and expanding fitting supports."),
            new("F04-late", [255], null, null, "Recoverable residual-metrics failure after successful transformation and signal metrics.", false, true),
            new("F05-delayed", [251, 272], null, (249, new DateTimeOffset(2023, 1, 3, 23, 0, 0, TimeSpan.Zero)), "Strict delayed availability at the exact origin cutoff."),
        ];

        foreach (FixtureRun run in runs)
        {
            await ExportRunAsync(
                run,
                fullWorkRoot,
                fullOutputDirectory,
                Path.Combine(fullPartsDirectory, run.Identifier)).ConfigureAwait(false);
        }
    }

    private static async Task ExportRunAsync(FixtureRun run, string workRoot, string outputDirectory, string? directPartsDirectory = null)
    {
        UsEquityTradingCalendar calendar = new("NYSE", [ExceptionalClosure]);
        DateOnly[] sessions = GenerateSessions(calendar, SourceObservationCount);
        string root = Path.Combine(workRoot, run.Identifier);
        string sourcePath = Path.Combine(root, "synthetic.csv");
        string importConfigurationPath = Path.Combine(root, "import.json");
        string storePath = Path.Combine(root, "historical-store");
        Directory.CreateDirectory(root);
        string csv = CreateCsv(sessions, run.OmittedOrdinal, run.AvailabilityOverride);
        byte[] sourceBytes = new UTF8Encoding(false).GetBytes(csv);
        await File.WriteAllBytesAsync(sourcePath, sourceBytes).ConfigureAwait(false);
        await File.WriteAllTextAsync(importConfigurationPath, CreateImportConfiguration(run, includeMissingSessionWarning: run.OmittedOrdinal.HasValue), new UTF8Encoding(false)).ConfigureAwait(false);

        HistoricalDatasetImportOutcome outcome = await new HistoricalDatasetImportWorkflow()
            .ImportAsync(importConfigurationPath, CancellationToken.None)
            .ConfigureAwait(false);
        string canonicalImportId = run.Identifier switch
        {
            "F01" => "import-00000000000000000000000000000001",
            "F02" => "import-00000000000000000000000000000002",
            "F03" => "import-00000000000000000000000000000003",
            "F04" => "import-00000000000000000000000000000006",
            "F04-late" => "import-00000000000000000000000000000007",
            "F05-compressed" => "import-00000000000000000000000000000004",
            "F05-delayed" => "import-00000000000000000000000000000005",
            _ => throw new InvalidOperationException("Unknown CF1 fixture identifier."),
        };
        HistoricalDatasetArtifactStore artifactStore = new(storePath);
        await artifactStore.SaveAsync(
            canonicalImportId,
            new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero),
            sourceBytes,
            outcome.StoredImport.Result,
            CancellationToken.None).ConfigureAwait(false);
        HistoricalDatasetStoredImport imported = await artifactStore.GetAsync(canonicalImportId, CancellationToken.None).ConfigureAwait(false);
        if (!imported.Result.Succeeded)
            throw new InvalidOperationException($"{run.Identifier}: imported evidence did not pass the source validation policy.");

        WindowSensitivityOriginScheduleRequest schedule = new(
            sessions[run.Ordinals[0]],
            sessions[run.Ordinals[^1]],
            run.Ordinals.Length == 1 ? 1 : run.Ordinals[1] - run.Ordinals[0],
            sessions[run.Ordinals[^1]],
            includeTerminalScheduledOrigin: true);
        WindowSensitivitySpecificationRequest specificationRequest = CreateSpecification(imported, schedule);
        WindowSensitivityPreflightRequest preflightRequest = new(storePath, specificationRequest);
        WindowSensitivityPreflightResult preflight = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(preflightRequest)
            .ConfigureAwait(false);
        if (!preflight.Succeeded)
            throw new InvalidOperationException($"{run.Identifier}: preflight failed: {string.Join(';', preflight.DiagnosticCodes)}");
        if (!preflight.Candidates.Select(candidate => candidate.Origin.ScheduleOrdinal).SequenceEqual(Enumerable.Range(0, run.Ordinals.Length)))
            throw new InvalidOperationException($"{run.Identifier}: authoritative schedule differs from the declared fixture ordinals.");

        if (run.Identifier == "F02")
        {
            const string correctedW01Identity = "aetherion.a2.window-fitting-support.v1:9a6fe407447d471ea51b24f05b2f38d23dc62b40643271b2d2ef0c1ea67b9348";
            WindowSensitivityConfigurationPreflight cell = preflight.Candidates[0].Configurations[0];
            WindowSensitivityFittingSupportSnapshot snapshot = cell.FittingSupport!;
            WindowSensitivityWarmupSupport warmup = cell.WarmupSupport!;
            ObservationDomainSeries series = new(
                snapshot.FittingValues,
                snapshot.FittingMappings,
                warmup.Values,
                warmup.Mappings,
                snapshot.ProspectiveTargets,
                [],
                [],
                snapshot.Metadata);
            string payload = WindowSensitivityIdentity.TraceFittingSupportCanonicalJson(cell.Configuration.Window, series);
            byte[] payloadBytes = new UTF8Encoding(false, true).GetBytes(payload);
            if (payloadBytes.Length > 65_536)
                throw new InvalidOperationException("F02 W01 fitting-support canonical diagnostic exceeded 65,536 bytes.");
            if (snapshot.FittingSupportIdentity != correctedW01Identity)
                throw new InvalidOperationException($"F02 W01 fitting-support digest did not match the independent known answer: {snapshot.FittingSupportIdentity}.");
            using (JsonDocument payloadDocument = JsonDocument.Parse(payloadBytes))
            {
                string[] rootProperties = payloadDocument.RootElement.EnumerateObject().Select(property => property.Name).ToArray();
                if (!rootProperties.SequenceEqual(["schema", "window", "metadata", "fitting", "targets"], StringComparer.Ordinal)
                    || payloadDocument.RootElement.GetProperty("metadata").TryGetProperty("fitting", out _)
                    || payloadDocument.RootElement.GetProperty("metadata").TryGetProperty("targets", out _))
                {
                    throw new InvalidOperationException("F02 W01 fitting-support canonical JSON has an unexpected root structure or field order.");
                }
            }
            await File.WriteAllBytesAsync(
                Path.Combine(outputDirectory, $"{run.Identifier}-W01-fitting-support-production-canonical.raw"),
                payloadBytes).ConfigureAwait(false);
        }

        bool injectFailure = run.InjectRecoverableFailure || run.InjectRecoverableLateFailure;
        WindowSensitivityExecutionWorkflow executionWorkflow = injectFailure
            ? new WindowSensitivityExecutionWorkflow(
                new TensorSpaceNumericalDependencyEvidenceProvider(),
                static (_, cancellationToken) => cancellationToken.ThrowIfCancellationRequested(),
                new RecoverableTransformationFailureAdapter(run.InjectRecoverableLateFailure))
            : new WindowSensitivityExecutionWorkflow();
        WindowSensitivityExecutionResult execution = await executionWorkflow
            .ExecuteAsync(new WindowSensitivityExecutionRequest(preflightRequest, preflight))
            .ConfigureAwait(false);
        if (execution.Status == WindowSensitivityExecutionLifecycleStatus.Failed
            || (injectFailure && execution.Status != WindowSensitivityExecutionLifecycleStatus.CompletedWithFailures)
            || (!injectFailure && execution.Status != WindowSensitivityExecutionLifecycleStatus.Completed))
            throw new InvalidOperationException($"{run.Identifier}: unexpected execution status {execution.Status}: {string.Join(';', execution.FailureCodes)}");

        object fixtureEvidence = new
        {
            id = run.Identifier,
            description = run.Description,
            scheduledOrdinals = run.Ordinals,
            omittedScheduledOrdinal = run.OmittedOrdinal,
            delayedAvailability = run.AvailabilityOverride is { } delayed
                ? new { scheduledOrdinal = delayed.Ordinal, availableAtUtc = delayed.AvailableAtUtc.ToString("O", CultureInfo.InvariantCulture) }
                : null,
            sourceCsvSha256 = Convert.ToHexStringLower(SHA256.HashData(sourceBytes)),
            maximumExportBytes = MaximumFixtureBytes,
            maximumCompressedExportBytes = MaximumCompressedFixtureBytes,
            productionExecutionUsed = true,
            fullStudyExecuted = false,
        };

        object sourceEvidence = new
        {
            importId = imported.ImportId,
            importedAtUtc = imported.ImportedAtUtc,
            sourceFingerprint = imported.Result.ResearchFingerprint.Value,
            sourceChecksumSha256 = imported.Result.SourceSha256,
            calendarIdentifier = imported.Result.Specification.CalendarIdentifier,
            calendarVersion = imported.Result.Specification.CalendarVersion,
            exceptionalClosures = imported.Result.Specification.ExceptionalCalendarClosures,
            availabilityPolicy = imported.Result.Specification.AvailabilityPolicy,
            observationCount = imported.Result.Observations.Length,
            observations = imported.Result.Observations.Select(observation => new
            {
                observation.SourceRowNumber,
                sessionDate = observation.SessionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                open = observation.Open.ToString("G29", CultureInfo.InvariantCulture),
                high = observation.High.ToString("G29", CultureInfo.InvariantCulture),
                low = observation.Low.ToString("G29", CultureInfo.InvariantCulture),
                close = observation.Close.ToString("G29", CultureInfo.InvariantCulture),
                adjustedClose = observation.NormalizedAdjustedClose?.ToString("G29", CultureInfo.InvariantCulture),
                volume = observation.Volume.ToString("G29", CultureInfo.InvariantCulture),
                availableAtUtc = observation.DataAvailableAtUtc?.ToString("O", CultureInfo.InvariantCulture),
                providerRevisionId = observation.ProviderRevisionId,
            }).ToArray(),
            scheduledSessions = sessions.Select((date, ordinal) => new { ordinal, sessionDate = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) }).ToArray(),
        };
        object preflightEvidence = ProjectPreflight(preflight);
        object executionEvidence = ProjectExecution(execution, preflight.Specification!, run.Identifier == "F02");
        object evidence = new
        {
            schema = "aetherion.a2.window-sensitivity-semantic-evidence.v1",
            schemaVersion = 1,
            fixture = fixtureEvidence,
            source = sourceEvidence,
            specificationRequest,
            preflight = preflightEvidence,
            execution = executionEvidence,
        };

        if (directPartsDirectory is not null)
        {
            await WriteSegmentedPartsAsync(
                directPartsDirectory,
                fixtureEvidence,
                sourceEvidence,
                specificationRequest,
                preflight,
                execution,
                includeNumericalIdentityTrace: run.Identifier == "F02").ConfigureAwait(false);
        }

        string outputPath = Path.Combine(outputDirectory, run.Identifier + ".json.gz");
        await using MemoryStream bounded = new();
        await JsonSerializer.SerializeAsync(bounded, evidence, JsonOptions).ConfigureAwait(false);
        if (bounded.Length > MaximumFixtureBytes)
            throw new InvalidOperationException($"{run.Identifier}: evidence exceeds the {MaximumFixtureBytes}-byte validation bound.");
        bounded.Position = 0;
        await using MemoryStream compressed = new();
        await using (GZipStream gzip = new(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            await bounded.CopyToAsync(gzip).ConfigureAwait(false);
        }
        if (compressed.Length > MaximumCompressedFixtureBytes)
            throw new InvalidOperationException($"{run.Identifier}: compressed evidence exceeds the {MaximumCompressedFixtureBytes}-byte validation bound.");
        compressed.Position = 0;
        await using FileStream output = File.Create(outputPath);
        await compressed.CopyToAsync(output).ConfigureAwait(false);
        Console.WriteLine($"{run.Identifier}: candidates={execution.Candidates.Length}; eligibleCells={execution.Candidates.Sum(candidate => candidate.Configurations.Count(cell => cell.Preflight.EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible))}; successfulCells={execution.Candidates.Sum(candidate => candidate.Configurations.Count(cell => cell.Succeeded))}; aggregates={execution.Aggregates.Length}; rawBytes={bounded.Length}; compressedBytes={compressed.Length}; numerical={execution.NumericalResultIdentity}");
    }

    private static WindowSensitivitySpecificationRequest CreateSpecification(
        HistoricalDatasetStoredImport imported,
        WindowSensitivityOriginScheduleRequest schedule)
    {
        HistoricalDatasetImportSpecification source = imported.Result.Specification;
        return new WindowSensitivitySpecificationRequest(
            new DescriptiveExperimentSourceReference(
                imported.ImportId,
                imported.Result.ResearchFingerprint.Value,
                imported.Result.SourceSha256,
                source.Instrument,
                source.SourceIdentifier!,
                source.DatasetIdentifier,
                ObservationDomainSeriesMetadata.PriceBasisIdentifier,
                source.PriceAdjustmentPolicy,
                source.ProviderAdjustmentMethodology,
                source.AvailabilityPolicy.ToString(),
                imported.Result.ReadinessAssessment.HistoricalEvidenceIndependentlyVerified,
                source.ProviderRevisionIdentifier,
                source.SourceRetrievedAtUtc),
            DescriptiveExperimentAdmissionMode.StrictPointInTime,
            DescriptiveExperimentSpecification.StrictOriginCutoffPolicyIdentifier,
            source.CalendarIdentifier,
            source.CalendarVersion,
            source.ExceptionalCalendarClosures,
            ObservationGapPolicy.CompressEligibleObservations,
            true,
            schedule,
            new WindowSensitivityResourcePolicy(),
            new DescriptiveExperimentNumericSettings(
                17,
                1e-10,
                1e-8,
                DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
                DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier,
                10_000_000,
                100_000_000,
                30_000));
    }

    internal static object ProjectPreflight(WindowSensitivityPreflightResult result)
    {
        Dictionary<string, object?> evidence = ProjectPreflightCommon(result);
        evidence.Add("candidates", result.Candidates.Select(ProjectPreflightCandidate).ToArray());
        return evidence;
    }

    internal static Dictionary<string, object?> ProjectPreflightCommon(WindowSensitivityPreflightResult result) => new()
    {
        ["status"] = result.Status,
        ["preflightIdentity"] = result.PreflightIdentity,
        ["specification"] = result.Specification is null ? null : ProjectPreflightSpecification(result.Specification),
        ["expectedRetentionCounts"] = result.ExpectedRetentionCounts,
        ["actualRetentionCounts"] = result.ActualRetentionCounts,
        ["diagnosticCodes"] = result.DiagnosticCodes,
    };

    internal static object ProjectPreflightSpecification(WindowSensitivitySpecification specification) => new
    {
        specificationIdentity = specification.SpecificationIdentity,
        source = specification.Source,
        admissionMode = specification.AdmissionMode,
        cutoffPolicy = specification.OriginCutoffPolicyIdentifier,
        gapPolicy = specification.MissingSessionPolicy,
        numericSettings = specification.NumericSettings,
        resourcePolicy = specification.ResourcePolicy,
        matrix = specification.Configurations,
        candidateSchedule = specification.CandidateSchedule,
    };

    internal static object ProjectPreflightCandidate(WindowSensitivityCandidatePreflight candidate) => new
    {
        origin = candidate.Origin,
        informationCutoffUtc = candidate.InformationCutoffUtc,
        exclusionReasonCodes = candidate.ExclusionReasonCodes,
        configurations = candidate.Configurations.Select(cell => new
        {
            cell.Configuration,
            cell.EligibilityStatus,
            cell.PreparationStatusCode,
            cell.ExclusionReasonCode,
            cell.AdmittedFittingObservationCount,
            cell.ExpectedOutputLength,
            cell.ExpectedOmittedPrefix,
            cell.DiagnosticCodes,
            cell.WarningCodes,
            cell.DiagnosticCodesTruncated,
            cell.WarningCodesTruncated,
            fittingSupport = cell.FittingSupport is null ? null : new
            {
                cell.FittingSupport.WindowIdentifier,
                cell.FittingSupport.Policy,
                cell.FittingSupport.RequestedFittingCount,
                cell.FittingSupport.AdmittedFittingCount,
                cell.FittingSupport.FittingSupportIdentity,
                metadata = cell.FittingSupport.Metadata,
                fittingValues = cell.FittingSupport.FittingValues.Select(value => value.ToString("G29", CultureInfo.InvariantCulture)).ToArray(),
                fittingMappings = cell.FittingSupport.FittingMappings.Select(ProjectMapping).ToArray(),
                targets = cell.FittingSupport.ProspectiveTargets,
            },
            warmupSupport = cell.WarmupSupport is null ? null : new
            {
                cell.WarmupSupport.FittingSupportIdentity,
                cell.WarmupSupport.WarmupSupportIdentity,
                values = cell.WarmupSupport.Values.Select(value => value.ToString("G29", CultureInfo.InvariantCulture)).ToArray(),
                mappings = cell.WarmupSupport.Mappings.Select(ProjectMapping).ToArray(),
            },
        }).ToArray(),
        populations = candidate.Populations.Select(population => new
        {
            population.PopulationKey,
            population.PopulationIdentity,
            population.Eligible,
            population.RealizedState,
        }).ToArray(),
        expectedSupports = candidate.ExpectedSupports.Select(ProjectExpectedSupport).ToArray(),
    };

    private static object ProjectExpectedSupport(WindowExpectedComparisonSupport support) => new
    {
        support.SupportKey,
        support.Role,
        support.Domain,
        support.ConfigurationIndexes,
        support.ExpectedState,
        support.UnavailableReasonCode,
        support.ExpectedSupportIdentity,
        orderedKeys = support.OrderedKeys.Select(key => new
        {
            key.AuthoritativeKey,
            orderedOperands = key.OrderedOperands.Select(operand => new
            {
                operand.ConfigurationIndex,
                operand.ExpectedResultSeriesLocalIndex,
                operand.TransformedValueOperandLocalIndex,
                operand.FittingRelativeCoordinate,
                expectedNumericalEvaluationCoordinate = operand.ExpectedNumericalEvaluationCoordinate.ToString("G29", CultureInfo.InvariantCulture),
                operand.ExpectedAvailabilityCoordinate,
                sourceMapping = ProjectMapping(operand.SourceMapping),
            }).ToArray(),
        }).ToArray(),
    };

    internal static object ProjectExecution(
        WindowSensitivityExecutionResult result,
        WindowSensitivitySpecification specification,
        bool includeNumericalIdentityTrace)
    {
        Dictionary<string, object?> evidence = ProjectExecutionCommon(result, specification, includeNumericalIdentityTrace);
        evidence.Add("candidates", result.Candidates.Select(ProjectExecutionCandidate).ToArray());
        evidence.Add("aggregates", result.Aggregates.Select(ProjectExecutionAggregate).ToArray());
        return evidence;
    }

    internal static Dictionary<string, object?> ProjectExecutionCommon(
        WindowSensitivityExecutionResult result,
        WindowSensitivitySpecification specification,
        bool includeNumericalIdentityTrace) => new()
    {
        ["status"] = result.Status,
        ["preflightIdentity"] = result.PreflightIdentity,
        ["executionPolicyIdentity"] = result.ExecutionPolicyIdentity,
        ["numericalResultIdentity"] = result.NumericalResultIdentity,
        ["resultContentIdentity"] = result.ResultContentIdentity,
        ["numericalIdentityTrace"] = includeNumericalIdentityTrace
            ? ProjectIdentityTrace(WindowSensitivityExecutionIdentity.TraceNumericalResultIdentity(
                specification, result.PreflightIdentity!, result.Candidates, result.Aggregates, result.DependencyEvidence!))
            : null,
        ["resultContentIdentityTrace"] = includeNumericalIdentityTrace
            ? ProjectIdentityTrace(WindowSensitivityExecutionIdentity.TraceResultContentIdentity(
                result.NumericalResultIdentity!, result.Status, result.Candidates, result.Aggregates,
                result.FailureCodes, operationEvidence: result.NumericalOperations))
            : null,
        ["effectiveExecutionResourcePolicy"] = WindowSensitivityExecutionResourcePolicy.Default,
        ["failureCodes"] = result.FailureCodes,
        ["dependencyEvidence"] = result.DependencyEvidence is null ? null : new
        {
            result.DependencyEvidence.SourceCommit,
            result.DependencyEvidence.SourceEvidenceProvenance,
            result.DependencyEvidence.BuildTimeSourceWorkingTreeClean,
            result.DependencyEvidence.CorePackageIdentity,
            result.DependencyEvidence.CorePackageArchiveSha256,
            result.DependencyEvidence.CoreResolvedPackageSha256,
            result.DependencyEvidence.SignalProcessingPackageIdentity,
            result.DependencyEvidence.SignalProcessingPackageArchiveSha256,
            result.DependencyEvidence.SignalProcessingResolvedPackageSha256,
            coreAssembly = new { result.DependencyEvidence.CoreAssembly.AssemblyIdentity, result.DependencyEvidence.CoreAssembly.Sha256 },
            signalProcessingAssembly = new { result.DependencyEvidence.SignalProcessingAssembly.AssemblyIdentity, result.DependencyEvidence.SignalProcessingAssembly.Sha256 },
            result.DependencyEvidence.RuntimeDescription,
            result.DependencyEvidence.ProcessArchitecture,
            result.DependencyEvidence.OperatingSystemArchitecture,
        },
        ["expectedRetentionCounts"] = result.ExpectedRetentionCounts,
        ["actualRetentionCounts"] = result.ActualRetentionCounts,
        ["numericalOperations"] = result.NumericalOperations,
    };

    internal static object ProjectExecutionCandidate(WindowSensitivityCandidateExecution candidate) => new
    {
        origin = candidate.Preflight.Origin,
        informationCutoffUtc = candidate.Preflight.InformationCutoffUtc,
        populations = candidate.Populations.Select(population => new
        {
            population.Eligibility.PopulationKey,
            population.Eligibility.PopulationIdentity,
            population.Eligibility.Eligible,
            population.State,
            population.RealizedMember,
            population.RealizedPopulationIdentity,
        }).ToArray(),
        configurations = candidate.Configurations.Select((cell, configurationIndex) => new
        {
            configurationIndex,
            cell.Preflight.Configuration.WindowIdentifier,
            cell.Preflight.Configuration.ExperimentIdentifier,
            cell.Preflight.CombinedConfigurationIdentity,
            cell.Status,
            cell.FailureCode,
            cell.DiagnosticCodes,
            cell.WarningCodes,
            transformation = cell.Transformation is null ? null : new
            {
                metadata = cell.Transformation.Metadata,
                transformedSignal = ProjectSeries(cell.Transformation.TransformedSignal),
                residualSignal = ProjectSeries(cell.Transformation.ResidualSignal),
                omittedFittingPrefixCoordinates = cell.Transformation.OmittedFittingPrefixCoordinates,
                omittedFittingPrefixMappings = cell.Transformation.OmittedFittingPrefixMappings.Select(ProjectMapping).ToArray(),
            },
            operations = new[]
            {
                ProjectMetricOperation(cell.SignalMetrics),
                ProjectMetricOperation(cell.ResidualMetrics),
                ProjectMetricOperation(cell.FirstDifferenceMetrics),
                ProjectMetricOperation(cell.SecondDifferenceMetrics),
            },
        }).ToArray(),
        realizedSupports = candidate.RealizedSupports.Select(support => new
        {
            expectedSupportKey = support.Expected.SupportKey,
            expectedRole = support.Expected.Role,
            expectedDomain = support.Expected.Domain,
            expectedConfigurationIndexes = support.Expected.ConfigurationIndexes,
            expectedState = support.Expected.ExpectedState,
            expectedUnavailableReasonCode = support.Expected.UnavailableReasonCode,
            expectedSupportIdentity = support.Expected.ExpectedSupportIdentity,
            support.State,
            support.UnavailableReasonCode,
            support.Identity,
            points = support.Points.Select(point => new
            {
                point.AuthoritativeKey,
                operands = point.Operands.Select(operand => new { operand.Expected.ConfigurationIndex, operand.LocalIndex, operand.Value }).ToArray(),
                evaluatedValues = point.EvaluatedValues,
            }).ToArray(),
        }).ToArray(),
        c01Comparisons = candidate.C01Comparisons.Select(comparison => new
        {
            comparison.PopulationKey,
            comparison.WindowIdentifier,
            comparison.TransformedIdentifier,
            metrics = comparison.Metrics.Select(ProjectComparisonMetric).ToArray(),
            supports = comparison.Supports.Select(support => new
            {
                support.Expected.SupportKey,
                support.Expected.Role,
                support.Expected.Domain,
                support.Expected.ExpectedSupportIdentity,
                support.State,
                support.Identity,
            }).ToArray(),
        }).ToArray(),
        c02Comparisons = candidate.C02Comparisons.Select(comparison => new
        {
            comparison.PopulationKey,
            comparison.AlternateWindow,
            comparison.Transformation,
            comparison.ReferenceFittingSupportIdentity,
            comparison.ComparisonFittingSupportIdentity,
            comparison.ReferenceOutputLength,
            comparison.ComparisonOutputLength,
            comparison.ReferenceFittingStart,
            comparison.ComparisonFittingStart,
            metrics = comparison.Metrics,
        }).ToArray(),
        c03Comparisons = candidate.C03Comparisons.Select(comparison => new
        {
            comparison.PopulationKey,
            comparison.AlternateWindow,
            comparison.Transformation,
            comparison.Primary,
            domains = comparison.Domains.Select(domain => new
            {
                domain.Domain,
                domain.ExpectedIdentity,
                domain.RealizedIdentity,
                domain.ExpectedCount,
                metric = ProjectComparisonMetric(domain.Metric),
                points = domain.Points.Select(point => new
                {
                    point.AuthoritativeKey,
                    point.LeftConfigurationIndex,
                    point.RightConfigurationIndex,
                    point.LeftValue,
                    point.RightValue,
                    point.SignedDifference,
                    point.LeftOutputContextIdentities,
                    point.RightOutputContextIdentities,
                    point.AuthoritativeEndpointMatch,
                    point.CompleteOrderedStencilMatch,
                    point.LocalTransformationContextMatch,
                    point.NumericalAgreement,
                    point.UnexpectedExactAgreementViolation,
                    orderedOperands = point.OrderedOperands.Select(operand => new
                    {
                        operand.ConfigurationIndex,
                        operand.ResultSeriesLocalIndex,
                        operand.TransformedOperandLocalIndex,
                        operand.FittingRelativeCoordinate,
                        operand.EvaluationCoordinate,
                        operand.AvailabilityCoordinate,
                        sourceMapping = ProjectMapping(operand.SourceMapping),
                        operand.TransformedOperandValue,
                    }).ToArray(),
                }).ToArray(),
            }).ToArray(),
        }).ToArray(),
    };

    private static object ProjectExecutionAggregate(WindowSensitivityAggregateRecord aggregate) => new
    {
        aggregate.AggregateKey,
        aggregate.PopulationKey,
        aggregate.MetricIdentifier,
        aggregate.ValueRole,
        aggregate.Unit,
        aggregate.ExpectedOrigins,
        aggregate.EligibleOrigins,
        aggregate.AttemptedOrigins,
        aggregate.SuccessfulOrigins,
        aggregate.FailedOrigins,
        aggregate.ExcludedOrigins,
        aggregate.NotAttemptedOrigins,
        aggregate.DefinedOrigins,
        aggregate.UndefinedOrigins,
        aggregate.UnavailableOrigins,
        aggregate.CoverageNumerator,
        aggregate.CoverageDenominator,
        aggregate.Coverage,
        aggregate.SummaryStatus,
        aggregate.Mean,
        aggregate.Minimum,
        aggregate.Maximum,
        aggregate.SummaryFailureCode,
        aggregate.OriginValues,
        aggregate.NumericContext,
        aggregate.NumericalDiagnostics,
    };

    private static object ProjectIdentityTrace(WindowSensitivityIdentityTrace trace) => new
    {
        trace.Identity,
        trace.EncodedLength,
        trace.FieldsTruncated,
        fields = trace.Fields.Select(field => new
        {
            field.DeclaredType,
            field.TypeDiscriminator,
            field.PayloadLength,
            field.EncodedBytesHex,
        }).ToArray(),
    };

    private static object? ProjectMetricOperation(DescriptiveMetricOperationResult? operation) => operation is null ? null : new
    {
        operation.Succeeded,
        operation.ErrorCode,
        operation.NumericContext,
        operation.Diagnostics,
        metrics = operation.Metrics.Select(metric => new
        {
            metric.Identifier,
            metric.Version,
            metric.Status,
            metric.Value,
            metric.SampleCount,
            metric.ExpectedSampleCount,
            metric.Denominator,
            metric.NumericalUnit,
            metric.SignalDomainFamilyIdentifier,
            metric.EffectiveSignalIdentity,
            metric.ReasonCode,
            hasSeries = metric.SeriesResult is not null,
            metric.NumericalDiagnostics,
        }).ToArray(),
        series = operation.Series is null ? null : ProjectDescriptiveSeries(operation.Series),
    };

    private static object ProjectSeries(TransformedObservationSeries series) => new
    {
        series.EffectiveSignalIdentity,
        series.NumericalUnit,
        series.LocalNumericalIndices,
        series.OriginalFittingRelativeCoordinates,
        values = series.Values,
        sourceMappings = series.SourceMappings.Select(ProjectMapping).ToArray(),
    };

    private static object ProjectDescriptiveSeries(DescriptiveSeriesResult series) => new
    {
        series.MetricIdentifier,
        series.MetricVersion,
        series.Status,
        series.InputObservationCount,
        series.ExpectedOutputCount,
        series.RealizedOutputCount,
        series.NumericalUnit,
        series.SignalDomainFamilyIdentifier,
        series.EffectiveSignalIdentity,
        series.DifferenceOrder,
        series.ReasonCode,
        series.NumericalDiagnostics,
        points = series.Points.Select(point => new
        {
            point.LocalNumericalIndex,
            point.OriginalFittingEndpointCoordinate,
            point.NumericalEvaluationCoordinate,
            point.CausalAvailabilityCoordinate,
            point.Value,
            sourceMapping = ProjectMapping(point.SourceMapping),
        }).ToArray(),
    };

    private static object ProjectComparisonMetric(WindowSensitivityComparisonMetric metric) => new
    {
        metric.Identifier,
        metric.State,
        metric.Value,
        metric.ExpectedCount,
        metric.RealizedCount,
        metric.Unit,
        metric.ReasonCode,
        metric.Numerator,
        metric.Denominator,
        metric.DirectionContingencyCounts,
        metric.NumericContext,
        metric.NumericalDiagnostics,
    };

    internal static object ProjectMapping(ObservationCoordinateMapping mapping) => new
    {
        mapping.NumericalCoordinate,
        mapping.SourceRowNumber,
        sessionDate = mapping.OriginalSessionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        availableAtUtc = mapping.DataAvailableAtUtc?.ToString("O", CultureInfo.InvariantCulture),
        mapping.ProviderRevisionIdentifier,
        mapping.AvailabilityEvidence,
    };

    internal static async Task WriteSegmentedPartsAsync(
        string outputDirectory,
        object fixture,
        object source,
        object specificationRequest,
        WindowSensitivityPreflightResult preflight,
        WindowSensitivityExecutionResult execution,
        bool includeNumericalIdentityTrace = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(specificationRequest);
        ArgumentNullException.ThrowIfNull(preflight);
        ArgumentNullException.ThrowIfNull(execution);
        if (preflight.Status != WindowSensitivityPreflightLifecycleStatus.Completed
            || execution.Status is not (WindowSensitivityExecutionLifecycleStatus.Completed or WindowSensitivityExecutionLifecycleStatus.CompletedWithFailures)
            || preflight.Candidates.Length != execution.Candidates.Length
            || execution.Aggregates.Length != 1_872
            || execution.Candidates.Where((candidate, index) => !ReferenceEquals(candidate.Preflight, preflight.Candidates[index])).Any())
        {
            throw new InvalidDataException("Direct segmented export requires a completed logical experiment with complete ordered candidate and aggregate evidence.");
        }

        string destination = Path.GetFullPath(outputDirectory);
        if (Directory.Exists(destination) || File.Exists(destination))
            throw new IOException("Direct segmented parts destination already exists.");
        string parent = Path.GetDirectoryName(destination)
            ?? throw new IOException("Direct segmented parts destination has no parent directory.");
        Directory.CreateDirectory(parent);
        string staging = Path.Combine(parent, "." + Path.GetFileName(destination) + ".partial-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
        try
        {
            string originsDirectory = Path.Combine(staging, "origin-pairs");
            Directory.CreateDirectory(originsDirectory);
            object common = new
            {
                schema = "aetherion.a2.window-sensitivity-semantic-evidence.v1",
                schemaVersion = 1,
                fixture,
                source,
                specificationRequest,
                preflight = ProjectPreflightCommon(preflight),
                execution = ProjectExecutionCommon(execution, preflight.Specification!, includeNumericalIdentityTrace),
            };
            await WriteBoundedPartAsync(Path.Combine(staging, "common.json"), common).ConfigureAwait(false);

            for (int index = 0; index < preflight.Candidates.Length; index++)
            {
                WindowSensitivityCandidatePreflight expected = preflight.Candidates[index];
                WindowSensitivityCandidateExecution actual = execution.Candidates[index];
                object pair = new
                {
                    scheduleOrdinal = expected.Origin.ScheduleOrdinal,
                    preflightCandidate = ProjectPreflightCandidate(expected),
                    executionCandidate = ProjectExecutionCandidate(actual),
                };
                await WriteBoundedPartAsync(
                    Path.Combine(originsDirectory, index.ToString("D4", CultureInfo.InvariantCulture) + ".json"),
                    pair).ConfigureAwait(false);
            }

            object aggregates = new
            {
                aggregates = execution.Aggregates.Select(ProjectExecutionAggregate).ToArray(),
            };
            await WriteBoundedPartAsync(Path.Combine(staging, "aggregates.json"), aggregates).ConfigureAwait(false);
            Directory.Move(staging, destination);
        }
        finally
        {
            if (Directory.Exists(staging))
                Directory.Delete(staging, recursive: true);
        }
    }

    private static async Task WriteBoundedPartAsync(string path, object value)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(value, JsonOptions);
        if (bytes.Length > MaximumFixtureBytes)
            throw new InvalidDataException($"Direct segmented part exceeds the {MaximumFixtureBytes}-byte expanded evidence limit: {Path.GetFileName(path)}.");
        await File.WriteAllBytesAsync(path, bytes).ConfigureAwait(false);
    }

    private static string CreateImportConfiguration(FixtureRun run, bool includeMissingSessionWarning)
    {
        string name = run.Identifier.ToLowerInvariant();
        object configuration = new
        {
            schemaId = HistoricalDatasetImportConfigurationLoader.SchemaIdentifier,
            schemaVersion = 1,
            sourceCsvPath = "synthetic.csv",
            storageDirectory = "historical-store",
            specification = new
            {
                datasetIdentifier = "a2-1.2.2a.3.0-" + name + "-v1",
                instrument = new { instrumentId = "US:NYSE:CF1", symbol = "CF1", exchange = "NYSE", currency = "USD", assetType = "Equity" },
                sourceIdentifier = "synthetic-only:a2.1.2.2a.3.0:" + name + ":v1",
                sourceFormat = "csv",
                sourceFormatVersion = "1",
                sourceFilename = "synthetic.csv",
                declaredMarket = "NYSE",
                declaredTimeZoneId = "America/New_York",
                priceAdjustmentPolicy = "SplitAdjusted",
                volumeAdjustmentPolicy = "Raw",
                providerRevisionIdentifier = (string?)null,
                providerAdjustmentMethodology = (string?)null,
                providerVolumeAdjustmentMethodology = (string?)null,
                sourceRetrievedAtUtc = "2026-01-01T00:00:00Z",
                availabilityPolicy = "ExplicitPerObservation",
                calendarIdentifier = HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
                calendarVersion = HistoricalImportCalendarResolver.UsEquityCalendarVersion,
                missingSessionPolicy = includeMissingSessionWarning ? "Warn" : "RejectImport",
                duplicateSessionPolicy = "RejectImport",
                invalidRowPolicy = "RejectImport",
                importAdjustedCloseColumn = true,
                importAvailabilityColumn = true,
                importProviderRevisionColumn = true,
                closeEqualsAdjustedCloseDeclared = false,
                exceptionalCalendarClosures = new[] { ExceptionalClosure.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
                importSchemaVersion = 1,
            },
        };
        return JsonSerializer.Serialize(configuration);
    }

    private static string CreateCsv(DateOnly[] sessions, int? omittedOrdinal, (int Ordinal, DateTimeOffset AvailableAtUtc)? availabilityOverride)
    {
        StringBuilder csv = new();
        csv.AppendLine("Date,Open,High,Low,Close,AdjustedClose,Volume,DataAvailableAtUtc,ProviderRevisionId");
        for (int ordinal = 0; ordinal < sessions.Length; ordinal++)
        {
            if (ordinal == omittedOrdinal) continue;
            decimal price = 120m + (ordinal * 0.17m) + ((((ordinal * 17) % 11) - 5) * 0.13m);
            string value = price.ToString("0.000000", CultureInfo.InvariantCulture);
            DateTimeOffset availableAt = availabilityOverride is { } delayed && delayed.Ordinal == ordinal
                ? delayed.AvailableAtUtc
                : new DateTimeOffset(sessions[ordinal].ToDateTime(new TimeOnly(22, 0)), TimeSpan.Zero);
            csv.Append(sessions[ordinal].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                .Append(',').Append(value)
                .Append(',').Append((price + 1m).ToString("0.000000", CultureInfo.InvariantCulture))
                .Append(',').Append((price - 1m).ToString("0.000000", CultureInfo.InvariantCulture))
                .Append(',').Append(value)
                .Append(',').Append(value)
                .Append(",1000,")
                .Append(availableAt.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture))
                .Append(",aetherion.synthetic.cf1.v1:")
                .Append(ordinal.ToString("D4", CultureInfo.InvariantCulture))
                .Append('\n');
        }
        return csv.ToString();
    }

    private static DateOnly[] GenerateSessions(UsEquityTradingCalendar calendar, int count)
    {
        List<DateOnly> dates = [FirstSession];
        for (int index = 1; index < count; index++) dates.Add(calendar.NextTradingSession(dates[^1]));
        return [.. dates];
    }

    private sealed record FixtureRun(
        string Identifier,
        int[] Ordinals,
        int? OmittedOrdinal,
        (int Ordinal, DateTimeOffset AvailableAtUtc)? AvailabilityOverride,
        string Description,
        bool InjectRecoverableFailure = false,
        bool InjectRecoverableLateFailure = false);

    private sealed class RecoverableTransformationFailureAdapter(bool injectLateFailure) : IWindowSensitivityExecutionNumericalAdapter
    {
        private readonly TensorSpaceWindowSensitivityExecutionNumericalAdapter inner = new();
        private bool failureInjected;

        public SignalTransformationAdapterResult Transform(
            ObservationDomainSeries series,
            SignalTransformationConfiguration configuration,
            NumericContext numericContext,
            CancellationToken cancellationToken)
        {
            if (!injectLateFailure
                && !failureInjected
                && configuration.Method == SignalTransformationMethod.TrailingSimpleMovingAverage
                && configuration.WindowSize == 2)
            {
                failureInjected = true;
                return SignalTransformationAdapterResult.Failure(
                    SignalTransformationStatus.NumericalFailure,
                    new SignalTransformationDiagnostic(
                        "cf1_controlled_recoverable_transformation_failure",
                        "Bounded CF1 fixture failure injected after an earlier successful cell.",
                        SignalTransformationDiagnosticSeverity.Error));
            }
            return inner.Transform(series, configuration, numericContext, cancellationToken);
        }

        public DescriptiveMetricOperationResult AnalyzeSignal(SignalTransformationResult transformation, NumericContext numericContext, CancellationToken cancellationToken) =>
            inner.AnalyzeSignal(transformation, numericContext, cancellationToken);

        public DescriptiveMetricOperationResult AnalyzeResiduals(SignalTransformationResult transformation, NumericContext numericContext, CancellationToken cancellationToken) =>
            injectLateFailure && !failureInjected
                ? CreateLateFailure(transformation, numericContext)
                : inner.AnalyzeResiduals(transformation, numericContext, cancellationToken);

        private DescriptiveMetricOperationResult CreateLateFailure(SignalTransformationResult transformation, NumericContext numericContext)
        {
            failureInjected = true;
            return new DescriptiveMetricOperationResult(
                false,
                transformation,
                ImmutableArray<DescriptiveMetricValue>.Empty,
                null,
                ImmutableArray<DescriptiveNumericalDiagnostic>.Empty,
                EffectiveDescriptiveNumericContext.From(numericContext),
                "cf1_controlled_recoverable_descriptive_failure",
                "Bounded CF1 fixture residual-metrics failure injected after successful signal metrics.");
        }

        public DescriptiveMetricOperationResult AnalyzeFirstDifferences(SignalTransformationResult transformation, NumericContext numericContext, CancellationToken cancellationToken) =>
            inner.AnalyzeFirstDifferences(transformation, numericContext, cancellationToken);

        public DescriptiveMetricOperationResult AnalyzeSecondDifferences(SignalTransformationResult transformation, NumericContext numericContext, CancellationToken cancellationToken) =>
            inner.AnalyzeSecondDifferences(transformation, numericContext, cancellationToken);

        public DescriptiveScalarRmsResult AnalyzeRmsPopulation(double[] values, string numericalUnit, NumericContext numericContext, CancellationToken cancellationToken) =>
            inner.AnalyzeRmsPopulation(values, numericalUnit, numericContext, cancellationToken);

        public WindowSensitivityScalarStatisticsOutcome AnalyzeScalarPopulation(
            WindowSensitivityNumericalOperationKind operation,
            IReadOnlyList<double> values,
            string numericalUnit,
            NumericContext numericContext,
            CancellationToken cancellationToken) =>
            inner.AnalyzeScalarPopulation(operation, values, numericalUnit, numericContext, cancellationToken);
    }

    private sealed class ExactDoubleJsonConverter : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            throw new NotSupportedException("CF1 evidence is write-only.");

        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteString("value", value.ToString("R", CultureInfo.InvariantCulture));
            writer.WriteString("bits", BitConverter.DoubleToInt64Bits(value).ToString("X16", CultureInfo.InvariantCulture));
            writer.WriteEndObject();
        }
    }

    private sealed class ImmutableArrayJsonConverterFactory : JsonConverterFactory
    {
        public override bool CanConvert(Type typeToConvert) =>
            typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(ImmutableArray<>);

        public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
            (JsonConverter)Activator.CreateInstance(typeof(ImmutableArrayJsonConverter<>).MakeGenericType(typeToConvert.GetGenericArguments()))!;
    }

    private sealed class ImmutableArrayJsonConverter<T> : JsonConverter<ImmutableArray<T>>
    {
        public override ImmutableArray<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            throw new NotSupportedException("CF1 evidence is write-only.");

        public override void Write(Utf8JsonWriter writer, ImmutableArray<T> value, JsonSerializerOptions options)
        {
            if (value.IsDefault)
            {
                writer.WriteNullValue();
                return;
            }
            JsonSerializer.Serialize(writer, value.AsSpan().ToArray(), options);
        }
    }
}
