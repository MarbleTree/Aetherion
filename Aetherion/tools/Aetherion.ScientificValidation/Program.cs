using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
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
using Aetherion.Research.Specifications;

namespace Aetherion.ScientificValidation;

internal static class Program
{
    private static readonly DateOnly FirstSession = new(2023, 1, 3);
    private static readonly DateOnly ExceptionalClosure = new(2023, 4, 3);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(), new ImmutableArrayJsonConverterFactory() },
    };

    private static async Task<int> Main(string[] args)
    {
        try
        {
            if (args.Length == 3 && args[0] == "study")
            {
                await RunStudyAsync(args[1], args[2]).ConfigureAwait(false);
                return 0;
            }

            if (args.Length == 4 && args[0] == "resource")
            {
                int candidates = int.Parse(args[1], CultureInfo.InvariantCulture);
                await RunResourceProfileAsync(candidates, args[2], args[3]).ConfigureAwait(false);
                return 0;
            }

            if (args.Length == 3 && args[0] == "identity")
            {
                await RunIdentityFixtureAsync(args[1], args[2]).ConfigureAwait(false);
                return 0;
            }

            if (args.Length == 3 && args[0] == "window-sensitivity")
            {
                await WindowSensitivityValidationRunner.RunAsync(args[1], args[2]).ConfigureAwait(false);
                return 0;
            }

            if (args.Length == 4 && args[0] == "window-sensitivity-direct-export")
            {
                await WindowSensitivityValidationRunner.RunDirectExportValidationAsync(args[1], args[2], args[3]).ConfigureAwait(false);
                return 0;
            }

            if (args.Length == 4 && args[0] == "long-history-preflight")
            {
                await LongHistoryPreflightValidationRunner.RunAsync(args[1], args[2], args[3]).ConfigureAwait(false);
                return 0;
            }

            if (args.Length == 6 && args[0] == "long-history-pilot")
            {
                await LongHistoryPilotExecutionRunner.RunAsync(args[1], args[2], args[3], args[4], args[5]).ConfigureAwait(false);
                return 0;
            }

            if (args.Length == 6 && args[0] == "long-history-experiment")
            {
                await LongHistoryPilotExecutionRunner.RunExperimentAsync(args[1], args[2], args[3], args[4], args[5]).ConfigureAwait(false);
                return 0;
            }

            if (args.Length == 3 && args[0] == "long-history-source-verify")
            {
                await LongHistoryPreflightValidationRunner.VerifySourcesAsync(args[1], args[2]).ConfigureAwait(false);
                return 0;
            }

            Console.Error.WriteLine("Usage: study <work-root> <output.json> | resource <candidate-count> <work-root> <output.json> | identity <work-root> <output.json> | window-sensitivity <work-root> <output-directory> | window-sensitivity-direct-export <work-root> <monolithic-output-directory> <parts-directory> | long-history-source-verify <source-bundle> <work-root> | long-history-preflight <source-bundle> <work-root> <output-directory> | long-history-pilot <source-bundle> <work-root> <output-directory> <fixture-id> <variant-id> | long-history-experiment <source-bundle> <work-root> <output-directory> <fixture-id> <variant-id>");
            return 2;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static async Task RunStudyAsync(string workRoot, string outputPath)
    {
        Directory.CreateDirectory(workRoot);
        UsEquityTradingCalendar calendar = new("NYSE", [ExceptionalClosure]);
        DateOnly[] sessions = GenerateSessions(calendar, 190);
        ImmutableArray<object>.Builder fixtureResults = ImmutableArray.CreateBuilder<object>();
        foreach (string fixtureId in Enumerable.Range(1, 13).Select(index => $"S{index:00}"))
        {
            SyntheticFixture fixture = CreateFixture(fixtureId, 190);
            string root = Path.Combine(workRoot, fixtureId);
            ImportedFixture imported = await ImportAsync(root, fixture, sessions, includeAvailability: true).ConfigureAwait(false);
            DescriptiveExperimentOriginSchedule schedule = new(sessions[129], sessions[189], 10);
            DescriptiveExperimentSpecification specification = CreateSpecification(imported.StoredImport, schedule, DescriptiveExperimentAdmissionMode.StrictPointInTime);
            DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
                .PrepareAsync(new DescriptiveExperimentPreflightRequest(imported.StorePath, specification))
                .ConfigureAwait(false);
            Require(preflight.Succeeded, $"{fixtureId} strict preflight failed: {string.Join(';', preflight.DiagnosticCodes)}");
            DescriptiveExperimentExecutionResult result = await new DescriptiveExperimentExecutionWorkflow()
                .ExecuteAsync(new DescriptiveExperimentExecutionRequest(preflight))
                .ConfigureAwait(false);
            Require(result.Status == ExperimentExecutionLifecycleStatus.Completed, $"{fixtureId} execution status {result.Status}: {string.Join(';', result.FailureCodes)}");
            Require(result.Candidates.Length == 7, $"{fixtureId} candidate count was {result.Candidates.Length}.");
            Require(result.Coverage.PrimaryRealizedOriginCount == 7, $"{fixtureId} did not retain all seven primary origins.");
            ImmutableArray<PreparationEvidence> preparationEvidence = await CollectPreparationEvidenceAsync(imported, specification, result).ConfigureAwait(false);
            fixtureResults.Add(ProjectStudyFixture(fixtureId, fixture, sessions, result, preparationEvidence));
            Console.WriteLine($"{fixtureId}: candidates={result.Coverage.ScheduledCandidateCount}; eligible={result.Coverage.CommonCohortEligibleCount}; attempts={result.Coverage.AttemptedConfigurationCount}; primary={result.Coverage.PrimaryRealizedOriginCount}; comparisons={result.Coverage.PrimaryComparisonCount + result.Coverage.SupplementaryComparisonCount}; status={result.Status}");
        }

        SyntheticFixture retrospectiveFixture = CreateFixture("S02", 190);
        string retrospectiveRoot = Path.Combine(workRoot, "retrospective");
        ImportedFixture retrospectiveImport = await ImportAsync(retrospectiveRoot, retrospectiveFixture, sessions, includeAvailability: false).ConfigureAwait(false);
        DescriptiveExperimentSpecification retrospectiveSpecification = CreateSpecification(
            retrospectiveImport.StoredImport,
            new DescriptiveExperimentOriginSchedule(sessions[189], sessions[189], 1),
            DescriptiveExperimentAdmissionMode.Retrospective);
        DescriptiveExperimentPreflightResult retrospectivePreflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(retrospectiveImport.StorePath, retrospectiveSpecification))
            .ConfigureAwait(false);
        Require(retrospectivePreflight.Succeeded, "Retrospective preflight did not succeed.");
        DescriptiveExperimentExecutionResult retrospectiveResult = await new DescriptiveExperimentExecutionWorkflow()
            .ExecuteAsync(new DescriptiveExperimentExecutionRequest(retrospectivePreflight))
            .ConfigureAwait(false);
        Require(retrospectiveResult.Status == ExperimentExecutionLifecycleStatus.Completed, "Retrospective execution did not complete.");
        ImmutableArray<PreparationEvidence> retrospectivePreparationEvidence = await CollectPreparationEvidenceAsync(
            retrospectiveImport,
            retrospectiveSpecification,
            retrospectiveResult).ConfigureAwait(false);

        object output = new
        {
            protocol = "aetherion.a2.synthetic-experiment.v1",
            sourceCommit = "36dcf423f6e9ce558917830f5d7f2de2857f45a9",
            tensorSpaceSourceCommit = NumericalDependencyBaseline.AcceptedTensorSpaceT5SourceCommit,
            calendarIdentifier = HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
            calendarVersion = HistoricalImportCalendarResolver.UsEquityCalendarVersion,
            exceptionalClosure = ExceptionalClosure.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            fixtures = fixtureResults.ToImmutable(),
            retrospective = new
            {
                status = retrospectiveResult.Status.ToString(),
                candidateCount = retrospectiveResult.Coverage.ScheduledCandidateCount,
                primaryOrigins = retrospectiveResult.Coverage.PrimaryRealizedOriginCount,
                attemptedConfigurations = retrospectiveResult.Coverage.AttemptedConfigurationCount,
                cutoff = retrospectiveResult.Candidates.Single().Preflight.InformationCutoffUtc,
                sourceAvailabilityPolicy = retrospectiveImport.StoredImport.Result.Specification.AvailabilityPolicy.ToString(),
                primaryComparisonCount = retrospectiveResult.Coverage.PrimaryComparisonCount,
                supplementaryComparisonCount = retrospectiveResult.Coverage.SupplementaryComparisonCount,
                aggregateCount = retrospectiveResult.Aggregates.Length,
                execution = ProjectStudyFixture(
                    "S02",
                    retrospectiveFixture,
                    sessions,
                    retrospectiveResult,
                    retrospectivePreparationEvidence),
                configurationStatuses = retrospectiveResult.Candidates.Single().Configurations
                    .Select(configuration => new { configuration.Preflight.ExperimentIdentifier, status = configuration.Status.ToString() })
                    .ToArray(),
            },
        };
        await WriteJsonAsync(outputPath, output).ConfigureAwait(false);
    }

    private static async Task RunIdentityFixtureAsync(string workRoot, string outputPath)
    {
        Directory.CreateDirectory(workRoot);
        UsEquityTradingCalendar calendar = new("NYSE", [ExceptionalClosure]);
        DateOnly[] sessions = GenerateSessions(calendar, 190);
        SyntheticFixture fixture = CreateFixture("S02", sessions.Length);
        ImportedFixture imported = await ImportAsync(
            Path.Combine(workRoot, Guid.NewGuid().ToString("N")),
            fixture,
            sessions,
            includeAvailability: true,
            canonicalImportId: "import-00000000000000000000000000000000").ConfigureAwait(false);
        DescriptiveExperimentSpecification specification = CreateSpecification(
            imported.StoredImport,
            new DescriptiveExperimentOriginSchedule(sessions[^1], sessions[^1], 1),
            DescriptiveExperimentAdmissionMode.StrictPointInTime);
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(imported.StorePath, specification))
            .ConfigureAwait(false);
        Require(preflight.Succeeded, $"Populated identity preflight failed: {string.Join(';', preflight.DiagnosticCodes)}");
        Require(preflight.Cohort!.CommonCohortEligibleCount == 1, "Populated identity fixture did not produce one complete common-cohort origin.");
        DescriptiveExperimentExecutionResult result = await new DescriptiveExperimentExecutionWorkflow()
            .ExecuteAsync(new DescriptiveExperimentExecutionRequest(preflight))
            .ConfigureAwait(false);
        Require(result.Status == ExperimentExecutionLifecycleStatus.Completed, $"Populated identity execution status {result.Status}: {string.Join(';', result.FailureCodes)}");
        Require(result.Coverage.PrimaryRealizedOriginCount == 1, "Populated identity fixture did not retain one complete realized origin.");
        await WriteJsonAsync(outputPath, new
        {
            schema = "aetherion.a2.populated-identity-fixture.v1",
            fixture = new
            {
                id = fixture.Identifier,
                sourceValues = fixture.Values.Select(value => value.ToString("0.000000", CultureInfo.InvariantCulture)).ToArray(),
                sourceDates = sessions.Select(date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToArray(),
            },
            specification,
            cohort = preflight.Cohort,
            limits = DescriptiveExperimentExecutionResourcePolicy.Default,
            result,
        }).ConfigureAwait(false);
    }

    private static async Task RunResourceProfileAsync(int candidateCount, string workRoot, string outputPath)
    {
        if (candidateCount is not (10 or 50 or 100 or 250 or 500))
        {
            throw new ArgumentOutOfRangeException(nameof(candidateCount), "The frozen profile must be P01-P05.");
        }

        Directory.CreateDirectory(workRoot);
        UsEquityTradingCalendar calendar = new("NYSE", [ExceptionalClosure]);
        DateOnly[] sessions = GenerateSessions(calendar, 630);
        List<object> repetitions = [];
        SyntheticFixture fixture = CreateFixture("PROFILE", 630);
        using Process process = Process.GetCurrentProcess();
        await using ProcessMemorySampler sampler = new(process);
        await RunMeasuredRepetitionAsync("warmup", candidateCount, workRoot, fixture, sessions, measured: false, repetitions).ConfigureAwait(false);
        for (int repetition = 1; repetition <= 3; repetition++)
        {
            await RunMeasuredRepetitionAsync($"R{repetition}", candidateCount, workRoot, fixture, sessions, measured: true, repetitions).ConfigureAwait(false);
        }

        await sampler.StopAsync().ConfigureAwait(false);
        object output = new
        {
            profile = $"P{candidateCount switch { 10 => "01", 50 => "02", 100 => "03", 250 => "04", _ => "05" }}",
            candidateOrigins = candidateCount,
            maximumConfigurationAttempts = checked(candidateCount * 4),
            processPeakWorkingSetBytes = sampler.PeakWorkingSetBytes,
            repetitions,
        };
        await WriteJsonAsync(outputPath, output).ConfigureAwait(false);
    }

    private static async Task RunMeasuredRepetitionAsync(
        string label,
        int candidateCount,
        string workRoot,
        SyntheticFixture fixture,
        DateOnly[] sessions,
        bool measured,
        List<object> results)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        long totalAllocatedStart = GC.GetTotalAllocatedBytes(true);
        Stopwatch total = Stopwatch.StartNew();
        Stopwatch importTimer = Stopwatch.StartNew();
        Stopwatch preflightTimer = new();
        Stopwatch executionTimer = new();
        long importAllocated;
        long preflightAllocated = 0;
        long executionAllocated = 0;
        long heapBeforeExecution = 0;
        long heapAfterExecution = 0;
        ImportedFixture imported = await ImportAsync(
            Path.Combine(workRoot, label),
            fixture,
            sessions,
            includeAvailability: true).ConfigureAwait(false);
        importTimer.Stop();
        importAllocated = GC.GetTotalAllocatedBytes(true) - totalAllocatedStart;
        int lastCandidateIndex = checked(128 + candidateCount);
        DescriptiveExperimentSpecification specification = CreateSpecification(
            imported.StoredImport,
            new DescriptiveExperimentOriginSchedule(sessions[129], sessions[lastCandidateIndex], 1),
            DescriptiveExperimentAdmissionMode.StrictPointInTime);

        preflightTimer.Start();
        DescriptiveExperimentPreflightResult preflight = await new DescriptiveExperimentPreflightWorkflow()
            .PrepareAsync(new DescriptiveExperimentPreflightRequest(imported.StorePath, specification))
            .ConfigureAwait(false);
        preflightTimer.Stop();
        Require(preflight.Succeeded, $"Resource profile preflight failed: {string.Join(';', preflight.DiagnosticCodes)}");
        preflightAllocated = GC.GetTotalAllocatedBytes(true) - totalAllocatedStart - importAllocated;
        heapBeforeExecution = GC.GetTotalMemory(true);

        long executionAllocatedStart = GC.GetTotalAllocatedBytes(true);
        executionTimer.Start();
        DescriptiveExperimentExecutionResult result = await new DescriptiveExperimentExecutionWorkflow()
            .ExecuteAsync(new DescriptiveExperimentExecutionRequest(preflight))
            .ConfigureAwait(false);
        executionTimer.Stop();
        heapAfterExecution = GC.GetTotalMemory(true);
        executionAllocated = GC.GetTotalAllocatedBytes(true) - executionAllocatedStart;
        total.Stop();
        Require(result.Status == ExperimentExecutionLifecycleStatus.Completed, $"Resource profile execution status {result.Status}: {string.Join(';', result.FailureCodes)}");
        Require(result.Coverage.ScheduledCandidateCount == candidateCount, "Candidate count differs from the frozen profile.");
        Require(result.Coverage.AttemptedConfigurationCount == checked(candidateCount * 4), "Not all four configurations were attempted for each candidate.");

        if (measured)
        {
            int numericalValues = result.Candidates.SelectMany(candidate => candidate.Configurations).Sum(configuration =>
                configuration.Transformation is null ? 0 : checked(
                    configuration.Transformation.TransformedSignal.Values.Length
                    + configuration.Transformation.ResidualSignal.Values.Length
                    + configuration.Operations.Where(operation => operation.Result.Series is not null)
                        .Sum(operation => operation.Result.Series!.Points.Length)));
            int coordinateReferences = CountCoordinateReferences(result);
            int diagnosticCount = CountDiagnostics(result);
            int warningReferences = CountWarnings(result);
            results.Add(new
            {
                repetition = label,
                importPreparationMilliseconds = importTimer.Elapsed.TotalMilliseconds,
                preflightMilliseconds = preflightTimer.Elapsed.TotalMilliseconds,
                executionMilliseconds = executionTimer.Elapsed.TotalMilliseconds,
                totalMilliseconds = total.Elapsed.TotalMilliseconds,
                managedAllocatedBytes = GC.GetTotalAllocatedBytes(true) - totalAllocatedStart,
                importPreparationAllocatedBytes = importAllocated,
                preflightAllocatedBytes = preflightAllocated,
                executionAllocatedBytes = executionAllocated,
                managedHeapBeforeExecutionBytes = heapBeforeExecution,
                managedHeapAfterExecutionBytes = heapAfterExecution,
                retainedHeapDeltaEstimateBytes = heapAfterExecution - heapBeforeExecution,
                candidateOrigins = result.Coverage.ScheduledCandidateCount,
                eligibleConfigurations = result.Coverage.Configurations.Sum(item => item.EligibleOriginCount),
                attemptedConfigurations = result.Coverage.AttemptedConfigurationCount,
                successfulConfigurations = result.Coverage.Configurations.Sum(item => item.SuccessfulOriginCount),
                retainedSeriesValueCount = numericalValues,
                coordinateReferenceOccurrences = coordinateReferences,
                diagnosticReferenceOccurrences = diagnosticCount,
                diagnosticWarningReferenceOccurrences = warningReferences,
                aggregateCount = result.Aggregates.Length,
                primaryComparisonCount = result.Coverage.PrimaryComparisonCount,
                supplementaryComparisonCount = result.Coverage.SupplementaryComparisonCount,
            });
        }
    }

    private static object ProjectStudyFixture(
        string fixtureId,
        SyntheticFixture fixture,
        DateOnly[] sessions,
        DescriptiveExperimentExecutionResult result,
        ImmutableArray<PreparationEvidence> preparationEvidence)
    {
        return new
        {
            id = fixtureId,
            values = fixture.Values.Select(value => value.ToString("0.000000", CultureInfo.InvariantCulture)).ToArray(),
            sourceDates = sessions.Select(date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToArray(),
            sourceRows = Enumerable.Range(2, sessions.Length).ToArray(),
            status = result.Status.ToString(),
            coverage = new
            {
                result.Coverage.ScheduledCandidateCount,
                result.Coverage.CommonCohortEligibleCount,
                result.Coverage.PrimaryRealizedOriginCount,
                result.Coverage.AttemptedConfigurationCount,
                result.Coverage.PrimaryComparisonCount,
                result.Coverage.SupplementaryComparisonCount,
                configurations = result.Coverage.Configurations,
            },
            identities = new
            {
                executionPolicy = result.ExecutionPolicyIdentity?.Value,
                numericalResult = result.NumericalResultIdentity?.Value,
                resultContent = result.ResultContentIdentity?.Value,
            },
            dependency = new
            {
                result.DependencyEvidence!.SourceCommit,
                result.DependencyEvidence.SourceEvidenceProvenance,
                result.DependencyEvidence.BuildTimeSourceWorkingTreeClean,
                result.DependencyEvidence.CorePackageIdentity,
                result.DependencyEvidence.CorePackageArchiveSha256,
                result.DependencyEvidence.CoreResolvedPackageSha256,
                coreAssemblyIdentity = result.DependencyEvidence.CoreAssembly.AssemblyIdentity,
                coreAssemblySha256 = result.DependencyEvidence.CoreAssembly.Sha256,
                result.DependencyEvidence.SignalProcessingPackageIdentity,
                result.DependencyEvidence.SignalProcessingPackageArchiveSha256,
                result.DependencyEvidence.SignalProcessingResolvedPackageSha256,
                signalAssemblyIdentity = result.DependencyEvidence.SignalProcessingAssembly.AssemblyIdentity,
                signalAssemblySha256 = result.DependencyEvidence.SignalProcessingAssembly.Sha256,
                result.DependencyEvidence.RuntimeDescription,
                result.DependencyEvidence.ProcessArchitecture,
                result.DependencyEvidence.OperatingSystemArchitecture,
            },
            candidates = result.Candidates.Select(candidate =>
            {
                DescriptiveExperimentFittingSupport support = candidate.Preflight.FittingSupport!;
                return new
                {
                    candidate.Preflight.CandidateOrdinal,
                    origin = candidate.Preflight.ScheduledOriginDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    cutoff = candidate.Preflight.InformationCutoffUtc?.ToString("O", CultureInfo.InvariantCulture),
                    candidate.Preflight.CommonCohortMember,
                    fittingSupportIdentity = candidate.Preflight.FittingSupportIdentity,
                    fittingSupportMetadata = ProjectMetadata(support.Metadata),
                    prospectiveTargets = support.ProspectiveTargets.Select(target => new
                    {
                        target.Horizon,
                        target.NumericalCoordinate,
                        targetSession = target.TargetSession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    }).ToArray(),
                    fittingValues = support.OriginalAdjustedCloseValues.Select(value => (double)value).ToArray(),
                    fittingDecimalValues = support.OriginalAdjustedCloseValues.Select(value => value.ToString("0.000000", CultureInfo.InvariantCulture)).ToArray(),
                    fittingMappings = support.OriginalCoordinateMappings.Select(ProjectMapping).ToArray(),
                    configurations = candidate.Configurations.Select(configuration =>
                    {
                        var transformation = configuration.Transformation;
                        PreparationEvidence prepared = preparationEvidence.Single(item =>
                            item.CandidateOrdinal == candidate.Preflight.CandidateOrdinal
                            && item.ExperimentIdentifier == configuration.Preflight.ExperimentIdentifier);
                        return new
                        {
                            configuration.Preflight.ExperimentIdentifier,
                            status = configuration.Status.ToString(),
                            eligibilityStatus = configuration.Preflight.EligibilityStatus.ToString(),
                            requiredFittingObservationCount = configuration.Preflight.RequiredFittingObservationCount,
                            requiredWarmupObservationCount = configuration.Preflight.RequiredWarmupObservationCount,
                            warmupSupportIdentity = configuration.Preflight.WarmupSupportIdentity,
                            warmupMetadata = prepared.Metadata,
                            warmupValues = prepared.WarmupValues,
                            warmupMappings = prepared.WarmupMappings,
                            metrics = configuration.Metrics.Select(metric => new
                            {
                                metric.Identifier,
                                status = metric.Status.ToString(),
                                metric.Value,
                                metric.SampleCount,
                                metric.RealizedSampleCount,
                                metric.ExpectedSampleCount,
                                metric.Denominator,
                                metric.NumericalUnit,
                                reasonCode = metric.ReasonCode,
                                metric.ExpectedCoordinateSupportComplete,
                                expectedSupportCoordinates = metric.ExpectedCoordinateSupport.Select(mapping => mapping.NumericalCoordinate).ToArray(),
                                realizedSupportCoordinates = metric.OriginalCoordinateSupport.Select(mapping => mapping.NumericalCoordinate).ToArray(),
                                seriesResult = metric.SeriesResult is null ? null : new
                                {
                                    status = metric.SeriesResult.Status.ToString(),
                                    metric.SeriesResult.InputObservationCount,
                                    metric.SeriesResult.DifferenceOrder,
                                    metric.SeriesResult.ExpectedOutputCount,
                                    metric.SeriesResult.RealizedOutputCount,
                                    reasonCode = metric.SeriesResult.ReasonCode,
                                    expectedSupportCoordinates = metric.SeriesResult.ExpectedCoordinateSupport.Select(mapping => mapping.NumericalCoordinate).ToArray(),
                                    realizedSupportCoordinates = metric.SeriesResult.RealizedCoordinateSupport.Select(mapping => mapping.NumericalCoordinate).ToArray(),
                                },
                            }).ToArray(),
                            transformed = transformation?.TransformedSignal.Values.ToArray(),
                            residuals = transformation?.ResidualSignal.Values.ToArray(),
                            transformedMappings = transformation?.TransformedSignal.SourceMappings.Select(ProjectMapping).ToArray(),
                            residualMappings = transformation?.ResidualSignal.SourceMappings.Select(ProjectMapping).ToArray(),
                            operations = configuration.Operations.Select(operation => new
                            {
                                operation = operation.Operation.ToString(),
                                series = operation.Result.Series?.Points.Select(point => new
                                {
                                    point.LocalNumericalIndex,
                                    point.OriginalFittingEndpointCoordinate,
                                    point.NumericalEvaluationCoordinate,
                                    point.CausalAvailabilityCoordinate,
                                    point.Value,
                                    mapping = ProjectMapping(point.SourceMapping),
                                }).ToArray(),
                            }).ToArray(),
                        };
                    }).ToArray(),
                };
            }).ToArray(),
            comparisons = result.Comparisons.Select(comparison => new
            {
                population = comparison.Population.ToString(),
                comparison.CandidateOrdinal,
                origin = comparison.OriginSession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                cutoff = comparison.InformationCutoffUtc?.ToString("O", CultureInfo.InvariantCulture),
                comparison.FittingSupportIdentity,
                comparison.OriginExperimentIdentifier,
                comparison.TransformedExperimentIdentifier,
                supports = comparison.Supports.Select(support => new
                {
                    domain = support.Domain.ToString(),
                    support.ExpectedCount,
                    support.RealizedCount,
                    support.NumericalUnit,
                    coordinates = support.Coordinates.Select(coordinate => new
                    {
                        coordinate.OriginalEndpointCoordinate,
                        coordinate.ReferenceLocalNumericalIndex,
                        coordinate.TransformedLocalNumericalIndex,
                        coordinate.ReferenceEvaluationCoordinate,
                        coordinate.TransformedEvaluationCoordinate,
                        coordinate.ReferenceCausalAvailabilityCoordinate,
                        coordinate.TransformedCausalAvailabilityCoordinate,
                        reference = ProjectMapping(coordinate.Reference),
                        transformed = ProjectMapping(coordinate.Transformed),
                    }).ToArray(),
                }).ToArray(),
                metrics = comparison.Metrics.Select(metric => new
                {
                    metric.Identifier,
                    status = metric.Status.ToString(),
                    metric.Value,
                    metric.ExpectedSupport,
                    metric.RealizedSupport,
                    metric.NumericalUnit,
                    reasonCode = metric.ReasonCode,
                    metric.Numerator,
                    metric.Denominator,
                    directionContingencyCounts = metric.DirectionContingencyCounts.IsDefault
                        ? null
                        : metric.DirectionContingencyCounts.ToArray(),
                    directionPolicy = metric.DirectionPolicy?.Identifier,
                }).ToArray(),
            }).ToArray(),
            aggregates = result.Aggregates.Select(aggregate => new
            {
                aggregate.PopulationIdentifier,
                aggregate.MetricIdentifier,
                aggregate.NumericalUnit,
                aggregate.ExpectedOriginCount,
                aggregate.EligibleOriginCount,
                aggregate.AttemptedOriginCount,
                aggregate.SuccessfulOriginCount,
                aggregate.PreflightExcludedOriginCount,
                aggregate.EligibleNotAttemptedOriginCount,
                aggregate.AttemptedFailedOriginCount,
                aggregate.DefinedMetricCount,
                aggregate.UndefinedMetricCount,
                aggregate.SuccessfulUnavailableMetricCount,
                aggregate.CoverageNumerator,
                aggregate.CoverageDenominator,
                summaryStatus = aggregate.SummaryStatus.ToString(),
                aggregate.SummaryFailureCode,
                aggregate.Mean,
                aggregate.Minimum,
                aggregate.Maximum,
            }).ToArray(),
        };
    }

    private static async Task<ImmutableArray<PreparationEvidence>> CollectPreparationEvidenceAsync(
        ImportedFixture imported,
        DescriptiveExperimentSpecification specification,
        DescriptiveExperimentExecutionResult result)
    {
        ImmutableArray<PreparationEvidence>.Builder evidence = ImmutableArray.CreateBuilder<PreparationEvidence>();
        HistoricalResearchMode researchMode = specification.AdmissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime
            ? HistoricalResearchMode.StrictPointInTime
            : HistoricalResearchMode.Retrospective;
        ObservationDomainPreparationWorkflow workflow = new();
        foreach (DescriptiveExperimentCandidateExecution candidate in result.Candidates)
        {
            foreach (DescriptiveExperimentConfigurationExecution configuration in candidate.Configurations)
            {
                ObservationDomainPreparationResult prepared = await workflow.PrepareAsync(
                    new ObservationDomainPreparationRequest(
                        imported.StorePath,
                        imported.StoredImport.ImportId,
                        imported.StoredImport.Result.Specification.Instrument.InstrumentId,
                        specification.CalendarIdentifier,
                        specification.CalendarVersion,
                        researchMode,
                        candidate.Preflight.ScheduledOriginDate,
                        candidate.Preflight.InformationCutoffUtc,
                        ObservationWindowPolicy.RollingObservationCount,
                        DescriptiveExperimentSpecification.FittingObservationCount,
                        configuration.Preflight.RequiredWarmupObservationCount,
                        ObservationGapPolicy.CompressEligibleObservations,
                        AcceptQualityWarnings: true))
                    .ConfigureAwait(false);
                Require(prepared.Succeeded && prepared.Series is not null,
                    $"Preparation evidence failed for candidate {candidate.Preflight.CandidateOrdinal}, {configuration.Preflight.ExperimentIdentifier}: {string.Join(';', prepared.Diagnostics.Select(item => item.Code))}");
                ObservationDomainSeries series = prepared.Series!;
                DescriptiveExperimentFittingSupport fittingSupport = candidate.Preflight.FittingSupport!;
                Require(series.FittingValues.SequenceEqual(fittingSupport.OriginalAdjustedCloseValues), "Preparation evidence fitting values differ from retained preflight support.");
                Require(series.FittingMappings.SequenceEqual(fittingSupport.OriginalCoordinateMappings), "Preparation evidence fitting mappings differ from retained preflight support.");
                Require(series.ProspectiveTargets.SequenceEqual(fittingSupport.ProspectiveTargets), "Preparation evidence prospective targets differ from retained preflight support.");
                evidence.Add(new PreparationEvidence(
                    candidate.Preflight.CandidateOrdinal,
                    configuration.Preflight.ExperimentIdentifier,
                    ProjectMetadata(series.Metadata),
                    series.WarmupValues.Select(value => value.ToString("0.000000", CultureInfo.InvariantCulture)).ToArray(),
                    series.WarmupMappings.Select(ProjectMapping).ToArray()));
            }
        }

        return evidence.ToImmutable();
    }

    private static object ProjectMetadata(ObservationDomainSeriesMetadata metadata) => new
    {
        importId = metadata.HistoricalImportId,
        importFingerprint = metadata.HistoricalImportFingerprint,
        sourceSha256 = metadata.SourceSha256,
        instrumentId = metadata.Instrument.InstrumentId,
        symbol = metadata.Instrument.Symbol,
        exchange = metadata.Instrument.Exchange,
        currency = metadata.Currency,
        assetType = metadata.Instrument.AssetType.ToString(),
        priceBasis = metadata.PriceBasis,
        sourceIdentifier = metadata.SourceIdentifier,
        datasetIdentifier = metadata.DatasetIdentifier,
        providerRevisionIdentifier = metadata.ProviderRevisionIdentifier,
        sourceRetrievedAtUtc = metadata.SourceRetrievedAtUtc?.ToString("O", CultureInfo.InvariantCulture),
        declaredMarket = metadata.DeclaredMarket,
        declaredTimeZoneId = metadata.DeclaredTimeZoneId,
        availabilityPolicyIdentifier = metadata.AvailabilityPolicyIdentifier,
        calendarIdentifier = metadata.CalendarIdentifier,
        calendarVersion = metadata.CalendarVersion,
        exceptionalCalendarClosures = metadata.ExceptionalCalendarClosures.Select(date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToArray(),
        priceAdjustmentPolicy = metadata.PriceAdjustmentPolicy.ToString(),
        providerAdjustmentMethodology = metadata.ProviderAdjustmentMethodology,
        metadata.HistoricalEvidenceIndependentlyVerified,
        admissionMode = metadata.AdmissionMode.ToString(),
        originSession = metadata.OriginSession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        informationCutoffUtc = metadata.InformationCutoffUtc?.ToString("O", CultureInfo.InvariantCulture),
        windowPolicy = metadata.WindowPolicy.ToString(),
        metadata.RequestedFittingObservationCount,
        metadata.EffectiveFittingObservationCount,
        fittingStartSession = metadata.FittingStartSession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        fittingEndSession = metadata.FittingEndSession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        metadata.RequestedWarmupObservationCount,
        warmupStartSession = metadata.WarmupStartSession?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        warmupEndSession = metadata.WarmupEndSession?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        gapPolicy = metadata.GapPolicy.ToString(),
    };

    private static object ProjectMapping(ObservationCoordinateMapping mapping) => new
    {
        mapping.NumericalCoordinate,
        mapping.SourceRowNumber,
        sessionDate = mapping.OriginalSessionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        availableAtUtc = mapping.DataAvailableAtUtc?.ToString("O", CultureInfo.InvariantCulture),
        mapping.ProviderRevisionIdentifier,
        availabilityEvidence = mapping.AvailabilityEvidence.ToString(),
    };

    private static int CountCoordinateReferences(DescriptiveExperimentExecutionResult result)
    {
        int count = 0;
        foreach (DescriptiveExperimentCandidateExecution candidate in result.Candidates)
        {
            if (candidate.Preflight.FittingSupport is not null)
            {
                count = checked(count + candidate.Preflight.FittingSupport.OriginalCoordinateMappings.Length);
            }

            foreach (DescriptiveExperimentConfigurationExecution configuration in candidate.Configurations)
            {
                if (configuration.Transformation is not null)
                {
                    count = checked(count + configuration.Transformation.TransformedSignal.SourceMappings.Length);
                    count = checked(count + configuration.Transformation.ResidualSignal.SourceMappings.Length);
                }

                foreach (DescriptiveMetricValue metric in configuration.Metrics)
                {
                    count = checked(count + metric.OriginalCoordinateSupport.Length + metric.ExpectedCoordinateSupport.Length);
                    if (metric.SeriesResult is not null)
                    {
                        count = checked(count
                            + metric.SeriesResult.ExpectedCoordinateSupport.Length
                            + metric.SeriesResult.RealizedCoordinateSupport.Length
                            + metric.SeriesResult.Points.Length);
                    }
                }

                foreach (DescriptiveExperimentOperationExecution operation in configuration.Operations)
                {
                    if (operation.Result.Series is not null)
                    {
                        count = checked(count + operation.Result.Series.Points.Length);
                    }
                }
            }
        }

        foreach (PairedComparisonResult comparison in result.Comparisons)
        {
            foreach (MatchedComparisonSupport support in comparison.Supports)
            {
                count = checked(count + support.Coordinates.Length * 2);
            }
        }

        return count;
    }

    private static int CountDiagnostics(DescriptiveExperimentExecutionResult result) =>
        checked(result.Candidates
            .SelectMany(candidate => candidate.Configurations)
            .Sum(configuration => checked(configuration.TransformationDiagnostics.Length
                + configuration.Operations.Sum(operation => checked(
                    operation.Result.Diagnostics.Length
                    + (operation.Result.Series?.NumericalDiagnostics.Length ?? 0)
                    + operation.Result.Metrics.Sum(metric => checked(
                        metric.NumericalDiagnostics.Length
                        + (metric.SeriesResult?.NumericalDiagnostics.Length ?? 0)))))))
            + result.Aggregates.Sum(aggregate => aggregate.NumericalDiagnostics.Length));

    private static int CountWarnings(DescriptiveExperimentExecutionResult result)
    {
        int count = 0;
        foreach (DescriptiveExperimentConfigurationExecution configuration in result.Candidates.SelectMany(candidate => candidate.Configurations))
        {
            foreach (DescriptiveExperimentOperationExecution operation in configuration.Operations)
            {
                count = checked(count + CountDiagnosticWarnings(operation.Result.Diagnostics));
                if (operation.Result.Series is not null)
                {
                    count = checked(count + CountDiagnosticWarnings(operation.Result.Series.NumericalDiagnostics));
                }

                foreach (DescriptiveMetricValue metric in operation.Result.Metrics)
                {
                    count = checked(count + CountDiagnosticWarnings(metric.NumericalDiagnostics));
                    if (metric.SeriesResult is not null)
                    {
                        count = checked(count + CountDiagnosticWarnings(metric.SeriesResult.NumericalDiagnostics));
                    }
                }
            }
        }

        foreach (DescriptiveMetricAggregate aggregate in result.Aggregates)
        {
            count = checked(count + CountDiagnosticWarnings(aggregate.NumericalDiagnostics));
        }

        return count;
    }

    private static int CountDiagnosticWarnings(IEnumerable<DescriptiveNumericalDiagnostic> diagnostics)
    {
        int count = 0;
        foreach (DescriptiveNumericalDiagnostic diagnostic in diagnostics)
        {
            count = checked(count + diagnostic.Warnings.Length);
        }

        return count;
    }

    private static async Task<ImportedFixture> ImportAsync(
        string root,
        SyntheticFixture fixture,
        DateOnly[] sessions,
        bool includeAvailability,
        string? canonicalImportId = null)
    {
        Directory.CreateDirectory(root);
        string sourcePath = Path.Combine(root, "synthetic.csv");
        string configurationPath = Path.Combine(root, "import.json");
        string storePath = Path.Combine(root, "historical-store");
        StringBuilder csv = new();
        csv.Append(includeAvailability
            ? "Date,Open,High,Low,Close,AdjustedClose,Volume,DataAvailableAtUtc,ProviderRevisionId\n"
            : "Date,Open,High,Low,Close,AdjustedClose,Volume\n");
        for (int index = 0; index < sessions.Length; index++)
        {
            decimal price = fixture.Values[index];
            string value = price.ToString("0.000000", CultureInfo.InvariantCulture);
            csv.Append(sessions[index].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                .Append(',').Append(value)
                .Append(',').Append((price + 1m).ToString("0.000000", CultureInfo.InvariantCulture))
                .Append(',').Append((price - 1m).ToString("0.000000", CultureInfo.InvariantCulture))
                .Append(',').Append(value)
                .Append(',').Append(value)
                .Append(",1000");
            if (includeAvailability)
            {
                csv.Append(',').Append(sessions[index].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                    .Append("T22:00:00Z,synthetic-rev-v1-")
                    .Append(index.ToString(CultureInfo.InvariantCulture));
            }

            csv.Append('\n');
        }

        await File.WriteAllTextAsync(sourcePath, csv.ToString(), new UTF8Encoding(false)).ConfigureAwait(false);
        string instrumentId = $"US:NYSE:SYNTH-{fixture.Identifier}";
        object importConfiguration = new
        {
            schemaId = HistoricalDatasetImportConfigurationLoader.SchemaIdentifier,
            schemaVersion = 1,
            sourceCsvPath = Path.GetFileName(sourcePath),
            storageDirectory = "historical-store",
            specification = new
            {
                datasetIdentifier = $"a2-1.2.1d-{fixture.Identifier.ToLowerInvariant()}-v1",
                instrument = new { instrumentId, symbol = $"SYNTH-{fixture.Identifier}", exchange = "NYSE", currency = "USD", assetType = "Equity" },
                sourceIdentifier = $"synthetic-only:a2.1.2.1d:{fixture.Identifier}:v1",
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
                availabilityPolicy = includeAvailability ? "ExplicitPerObservation" : "UnknownHistoricalAvailability",
                calendarIdentifier = HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
                calendarVersion = HistoricalImportCalendarResolver.UsEquityCalendarVersion,
                missingSessionPolicy = "RejectImport",
                duplicateSessionPolicy = "RejectImport",
                invalidRowPolicy = "RejectImport",
                importAdjustedCloseColumn = true,
                importAvailabilityColumn = includeAvailability,
                importProviderRevisionColumn = includeAvailability,
                closeEqualsAdjustedCloseDeclared = false,
                exceptionalCalendarClosures = new[] { ExceptionalClosure.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
                importSchemaVersion = 1,
            },
        };
        await File.WriteAllTextAsync(configurationPath, JsonSerializer.Serialize(importConfiguration), new UTF8Encoding(false)).ConfigureAwait(false);
        HistoricalDatasetImportOutcome outcome = await new HistoricalDatasetImportWorkflow()
            .ImportAsync(configurationPath, CancellationToken.None)
            .ConfigureAwait(false);
        HistoricalDatasetStoredImport stored = await new HistoricalDatasetArtifactStore(storePath)
            .GetAsync(outcome.StoredImport.ImportId, CancellationToken.None)
            .ConfigureAwait(false);
        if (canonicalImportId is not null)
        {
            byte[] verifiedSource = await File.ReadAllBytesAsync(sourcePath).ConfigureAwait(false);
            HistoricalDatasetArtifactStore artifactStore = new(storePath);
            await artifactStore.SaveAsync(
                canonicalImportId,
                new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero),
                verifiedSource,
                stored.Result,
                CancellationToken.None).ConfigureAwait(false);
            stored = await artifactStore.GetAsync(canonicalImportId, CancellationToken.None).ConfigureAwait(false);
        }

        Require(stored.ImportId == (canonicalImportId ?? outcome.StoredImport.ImportId), "The imported artifact failed verified reload.");
        Require(stored.Result.Succeeded, "The imported source failed its accepted validation policy.");
        return new ImportedFixture(storePath, stored);
    }

    private static DescriptiveExperimentSpecification CreateSpecification(
        HistoricalDatasetStoredImport imported,
        DescriptiveExperimentOriginSchedule schedule,
        DescriptiveExperimentAdmissionMode mode)
    {
        HistoricalDatasetImportSpecification source = imported.Result.Specification;
        return new DescriptiveExperimentSpecification(
            new DescriptiveExperimentSourceReference(
                imported.ImportId,
                imported.Result.ResearchFingerprint.Value,
                imported.Result.SourceSha256,
                source.Instrument,
                source.SourceIdentifier!,
                source.DatasetIdentifier,
                Aetherion.Analysis.Contracts.ObservationDomainSeriesMetadata.PriceBasisIdentifier,
                source.PriceAdjustmentPolicy,
                source.ProviderAdjustmentMethodology,
                source.AvailabilityPolicy.ToString(),
                imported.Result.ReadinessAssessment.HistoricalEvidenceIndependentlyVerified,
                source.ProviderRevisionIdentifier,
                source.SourceRetrievedAtUtc),
            mode,
            mode == DescriptiveExperimentAdmissionMode.StrictPointInTime
                ? DescriptiveExperimentSpecification.StrictOriginCutoffPolicyIdentifier
                : DescriptiveExperimentSpecification.RetrospectiveNullCutoffPolicyIdentifier,
            source.CalendarIdentifier,
            source.CalendarVersion,
            source.ExceptionalCalendarClosures,
            ObservationGapPolicy.CompressEligibleObservations,
            true,
            schedule,
            DescriptiveExperimentResourcePolicy.Default,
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

    private static SyntheticFixture CreateFixture(string id, int count)
    {
        decimal[] values = new decimal[count];
        uint state = id switch
        {
            "S11" => 0xD1D1D1D1u,
            "S12" => 0x1D0A11CEu,
            "S13" => 0xA21D1D1Du,
            _ => 1u,
        };
        for (int index = 0; index < count; index++)
        {
            decimal value = id switch
            {
                "S01" => 100m,
                "S02" => 100m + (0.25m * index),
                "S03" => 180m - (0.25m * index),
                "S04" => 120m + (index % 2 == 0 ? 2m : -2m),
                "S05" => 120m + RoundSix(4d * Math.Sin((2d * Math.PI * index) / 20d)),
                "S06" => 130m + RoundSix((3d * Math.Sin((2d * Math.PI * index) / 18d)) + (2d * Math.Cos((2d * Math.PI * index) / 7d))),
                "S07" => 130m + (index == 150 ? 40m : index == 160 ? -30m : 0m),
                "S08" => 120m + (index >= 150 ? 8m : 0m),
                "S09" => 110m + (0.25m * Math.Min(index, 150)) - (0.25m * Math.Max(index - 150, 0)),
                "S10" => 120m + (0.10m * index) + RoundSix(2d * Math.Sin((2d * Math.PI * index) / 16d)),
                "S11" => 125m + RoundSix(3d * Math.Sin((2d * Math.PI * index) / 20d)) + NextCents(ref state, 2001, 1000),
                "S12" => 110m + (0.08m * index) + RoundSix(3d * Math.Sin((2d * Math.PI * index) / 18d)) + NextCents(ref state, 2001, 1000) + (index == 150 ? 12m : index == 163 ? -8m : 0m),
                "S13" => 140m + NextCents(ref state, 601, 300),
                "PROFILE" => 150m + (0.03m * index) + RoundSix(1.5d * Math.Sin((2d * Math.PI * index) / 23d)) + NextCents(ref state, 2001, 1000),
                _ => throw new ArgumentOutOfRangeException(nameof(id)),
            };
            if (value <= 0m) throw new InvalidOperationException($"{id} generated a nonpositive source value at index {index}.");
            values[index] = value;
        }

        return new SyntheticFixture(id, values.ToImmutableArray());
    }

    private static decimal RoundSix(double value) => decimal.Round((decimal)value, 6, MidpointRounding.ToEven);

    private static decimal NextCents(ref uint state, uint range, int center)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        int cents = (int)(state % range) - center;
        return cents / 100m;
    }

    private static DateOnly[] GenerateSessions(UsEquityTradingCalendar calendar, int count)
    {
        List<DateOnly> dates = [FirstSession];
        for (int index = 1; index < count; index++) dates.Add(calendar.NextTradingSession(dates[^1]));
        return [.. dates];
    }

    private static async Task WriteJsonAsync(string path, object value)
    {
        string fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await using FileStream stream = File.Create(fullPath);
        await JsonSerializer.SerializeAsync(stream, value, JsonOptions).ConfigureAwait(false);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed record SyntheticFixture(string Identifier, ImmutableArray<decimal> Values);
    private sealed record ImportedFixture(string StorePath, HistoricalDatasetStoredImport StoredImport);
    private sealed record PreparationEvidence(
        int CandidateOrdinal,
        string ExperimentIdentifier,
        object Metadata,
        string[] WarmupValues,
        object[] WarmupMappings);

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
            throw new NotSupportedException("The scientific validation fixture serializer is write-only.");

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

    private sealed class ProcessMemorySampler : IAsyncDisposable
    {
        private readonly Process process;
        private readonly CancellationTokenSource cancellation = new();
        private readonly Task samplingTask;
        private long peakWorkingSetBytes;

        public ProcessMemorySampler(Process process)
        {
            this.process = process;
            samplingTask = SampleAsync();
        }

        public long PeakWorkingSetBytes => Interlocked.Read(ref peakWorkingSetBytes);

        public async Task StopAsync()
        {
            await cancellation.CancelAsync().ConfigureAwait(false);
            try
            {
                await samplingTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (!cancellation.IsCancellationRequested) await StopAsync().ConfigureAwait(false);
            cancellation.Dispose();
        }

        private async Task SampleAsync()
        {
            while (true)
            {
                process.Refresh();
                long current = process.WorkingSet64;
                long observed = Interlocked.Read(ref peakWorkingSetBytes);
                while (current > observed)
                {
                    long prior = Interlocked.CompareExchange(ref peakWorkingSetBytes, current, observed);
                    if (prior == observed) break;
                    observed = prior;
                }

                await Task.Delay(10, cancellation.Token).ConfigureAwait(false);
            }
        }
    }
}
