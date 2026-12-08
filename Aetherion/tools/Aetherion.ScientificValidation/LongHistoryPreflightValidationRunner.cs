using System.Globalization;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO.Compression;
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
using Aetherion.Research.Specifications;

namespace Aetherion.ScientificValidation;

internal static class LongHistoryPreflightValidationRunner
{
    private static readonly DateOnly FirstSession = new(2022, 1, 3);
    private static readonly DateOnly ExceptionalClosure = new(2023, 4, 3);
    private const int ScheduledSessionCount = 517;
    private const int SourceHistoryCount = 512;
    private const int MaximumExpandedBytes = 128 * 1024 * 1024;
    private const int MaximumCompressedBytes = 32 * 1024 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(), new ExactDoubleJsonConverter() },
    };

    public static async Task VerifySourcesAsync(string sourceBundleDirectory, string workRoot)
    {
        string bundle = Path.GetFullPath(sourceBundleDirectory);
        string work = Path.GetFullPath(workRoot);
        Directory.CreateDirectory(work);
        string[] dates = await File.ReadAllLinesAsync(Path.Combine(bundle, "long_history_session_dates.txt")).ConfigureAwait(false);
        DateOnly[] sessions = ResolveSessions();
        if (dates.Length != ScheduledSessionCount
            || !dates.SequenceEqual(sessions.Select(date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), StringComparer.Ordinal))
        {
            throw new InvalidDataException("Frozen date list differs from the production us-equity/1.0 calendar reconstruction.");
        }

        using JsonDocument manifest = JsonDocument.Parse(await File.ReadAllBytesAsync(
            Path.Combine(bundle, "long_history_source_manifest.v1.json")).ConfigureAwait(false));
        JsonElement sources = manifest.RootElement.GetProperty("sources");
        if (sources.GetArrayLength() != 45)
            throw new InvalidDataException("The frozen source manifest must contain exactly 45 fixture/variant entries.");

        int verified = 0;
        foreach (JsonElement sourceEntry in sources.EnumerateArray())
        {
            string fixtureId = sourceEntry.GetProperty("fixtureId").GetString()
                ?? throw new InvalidDataException("Fixture ID is missing.");
            string variantId = sourceEntry.GetProperty("variantId").GetString()
                ?? throw new InvalidDataException("Variant ID is missing.");
            string csvFile = sourceEntry.GetProperty("csvFile").GetString()
                ?? throw new InvalidDataException("CSV filename is missing.");
            byte[] sourceBytes = await File.ReadAllBytesAsync(Path.Combine(bundle, csvFile)).ConfigureAwait(false);
            string sourceSha256 = Convert.ToHexStringLower(SHA256.HashData(sourceBytes));
            if (sourceSha256 != sourceEntry.GetProperty("csvSha256").GetString()
                || sourceBytes.Length != sourceEntry.GetProperty("csvBytes").GetInt32())
            {
                throw new InvalidDataException($"{fixtureId}/{variantId}: frozen source bytes or digest differ from the manifest.");
            }

            string fixtureWork = Path.Combine(work, fixtureId, variantId);
            Directory.CreateDirectory(fixtureWork);
            await File.WriteAllBytesAsync(Path.Combine(fixtureWork, "source.csv"), sourceBytes).ConfigureAwait(false);
            string configurationPath = Path.Combine(fixtureWork, "import.json");
            await File.WriteAllTextAsync(configurationPath,
                CreateImportConfiguration(fixtureId, variantId, includeMissingSessionWarning: variantId == "compressed-d180"),
                new UTF8Encoding(false)).ConfigureAwait(false);
            HistoricalDatasetImportOutcome importOutcome = await new HistoricalDatasetImportWorkflow()
                .ImportAsync(configurationPath, CancellationToken.None)
                .ConfigureAwait(false);
            HistoricalDatasetImportResult imported = importOutcome.StoredImport.Result;
            if (!imported.Succeeded)
                throw new InvalidOperationException($"{fixtureId}/{variantId}: authoritative import rejected source.");
            VerifyImportedFixtureValues(fixtureId, imported.Observations, sessions);

            int expectedCount = variantId == "compressed-d180" ? SourceHistoryCount - 1 : SourceHistoryCount;
            if (imported.Observations.Length != expectedCount)
                throw new InvalidDataException($"{fixtureId}/{variantId}: imported observation count differs from the frozen source contract.");
            foreach (HistoricalDatasetObservation observation in imported.Observations)
            {
                int ordinal = Array.IndexOf(sessions, observation.SessionDate);
                int expectedRow = variantId == "compressed-d180"
                    ? ordinal < 180 ? ordinal + 2 : ordinal + 1
                    : ordinal + 2;
                DateTimeOffset expectedAvailability = variantId == "delayed-d249" && ordinal == 249
                    ? new DateTimeOffset(2023, 1, 3, 23, 0, 0, TimeSpan.Zero)
                    : new DateTimeOffset(observation.SessionDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).AddHours(22);
                if (observation.SourceRowNumber != expectedRow
                    || observation.DataAvailableAtUtc != expectedAvailability
                    || observation.DataAvailableAtUtc?.Offset != TimeSpan.Zero
                    || observation.ProviderRevisionId != $"aetherion.synthetic.long-window.v1:{ordinal:D4}")
                {
                    throw new InvalidDataException($"{fixtureId}/{variantId}: imported row, availability, or revision evidence differs at scheduled ordinal {ordinal}.");
                }
            }

            verified++;
            Console.WriteLine($"{fixtureId}/{variantId}: imported {imported.Observations.Length} source rows; formula, row mapping, availability, and revision evidence verified.");
        }

        Console.WriteLine($"Independent .NET source/import verification passed for {verified} frozen variants; no numerical study executed.");
    }

    internal static async Task<PilotInputs> PreparePilotAsync(
        string sourceBundleDirectory,
        string workRoot,
        string fixtureId,
        string variantId)
    {
        if ((fixtureId, variantId) is not (("L01", "baseline") or ("L07", "compressed-d180") or ("L12", "delayed-d249")))
            throw new ArgumentOutOfRangeException(nameof(fixtureId), "The CP1 compatibility entry point accepts only its three frozen pilot pairs.");

        return await PrepareExperimentAsync(sourceBundleDirectory, workRoot, fixtureId, variantId).ConfigureAwait(false);
    }

    internal static async Task<PilotInputs> PrepareExperimentAsync(
        string sourceBundleDirectory,
        string workRoot,
        string fixtureId,
        string variantId)
    {
        if (fixtureId.Length != 3 || fixtureId[0] != 'L'
            || !int.TryParse(fixtureId.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int fixtureNumber)
            || fixtureNumber is < 1 or > 15)
        {
            throw new ArgumentOutOfRangeException(nameof(fixtureId), "Fixture identifier must be one of the frozen L01-L15 IDs.");
        }

        if (variantId is not ("baseline" or "compressed-d180" or "delayed-d249"))
            throw new ArgumentOutOfRangeException(nameof(variantId), "Variant identifier must exactly match a frozen long-history variant.");

        string bundle = Path.GetFullPath(sourceBundleDirectory);
        string work = Path.GetFullPath(workRoot);
        Directory.CreateDirectory(work);
        DateOnly[] sessions = ResolveSessions();
        byte[] dateBytes = await File.ReadAllBytesAsync(Path.Combine(bundle, "long_history_session_dates.txt")).ConfigureAwait(false);
        string canonicalDates = string.Join('\n', sessions.Select(date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))) + "\n";
        if (!dateBytes.AsSpan().SequenceEqual(Encoding.ASCII.GetBytes(canonicalDates))
            || Convert.ToHexStringLower(SHA256.HashData(dateBytes)) != "9bc40a62507b6cccd2afbcf47d6018ab847da653c43a2be2eef9fb9ea37463e6")
        {
            throw new InvalidDataException("Pilot source bundle differs from the accepted frozen calendar bytes or digest.");
        }

        using JsonDocument sourceManifest = JsonDocument.Parse(await File.ReadAllBytesAsync(
            Path.Combine(bundle, "long_history_source_manifest.v1.json")).ConfigureAwait(false));
        using JsonDocument frozenManifest = JsonDocument.Parse(await File.ReadAllBytesAsync(
            Path.Combine(bundle, "long_history_frozen_fixture_manifest.v1.json")).ConfigureAwait(false));
        JsonElement sourceEntry = sourceManifest.RootElement.GetProperty("sources").EnumerateArray()
            .Single(entry => entry.GetProperty("fixtureId").GetString() == fixtureId
                && entry.GetProperty("variantId").GetString() == variantId);
        JsonElement frozenEntry = frozenManifest.RootElement.GetProperty("sources").EnumerateArray()
            .Single(entry => entry.GetProperty("fixtureId").GetString() == fixtureId
                && entry.GetProperty("variantId").GetString() == variantId);
        int expectedEligibleCells = frozenEntry.GetProperty("candidates").EnumerateArray()
            .Sum(candidate => candidate.GetProperty("eligibleConfigurations").GetArrayLength());
        string csvFile = sourceEntry.GetProperty("csvFile").GetString()
            ?? throw new InvalidDataException("Frozen source filename is missing.");
        if (frozenEntry.GetProperty("csvFile").GetString() != csvFile)
            throw new InvalidDataException("Frozen source and source-generator manifests name different CSV files.");
        byte[] sourceBytes = await File.ReadAllBytesAsync(Path.Combine(bundle, csvFile)).ConfigureAwait(false);
        string sourceSha256 = Convert.ToHexStringLower(SHA256.HashData(sourceBytes));
        if (sourceSha256 != sourceEntry.GetProperty("csvSha256").GetString()
            || sourceSha256 != frozenEntry.GetProperty("sourceCsvSha256").GetString()
            || sourceBytes.Length != sourceEntry.GetProperty("csvBytes").GetInt32()
            || sourceBytes.Length != frozenEntry.GetProperty("csvBytes").GetInt32())
        {
            throw new InvalidDataException($"{fixtureId}/{variantId}: frozen source bytes differ from both accepted manifests.");
        }

        string fixtureWork = Path.Combine(work, fixtureId, variantId);
        Directory.CreateDirectory(fixtureWork);
        string localSourcePath = Path.Combine(fixtureWork, "source.csv");
        await File.WriteAllBytesAsync(localSourcePath, sourceBytes).ConfigureAwait(false);
        string importConfigurationPath = Path.Combine(fixtureWork, "import.json");
        await File.WriteAllTextAsync(
            importConfigurationPath,
            CreateImportConfiguration(fixtureId, variantId, includeMissingSessionWarning: variantId == "compressed-d180"),
            new UTF8Encoding(false)).ConfigureAwait(false);

        Stopwatch importTimer = Stopwatch.StartNew();
        HistoricalDatasetImportOutcome importOutcome = await new HistoricalDatasetImportWorkflow()
            .ImportAsync(importConfigurationPath, CancellationToken.None)
            .ConfigureAwait(false);
        importTimer.Stop();
        HistoricalDatasetImportResult importedResult = importOutcome.StoredImport.Result;
        if (!importedResult.Succeeded)
            throw new InvalidOperationException($"{fixtureId}/{variantId}: frozen source import failed authoritative validation.");
        VerifyImportedFixtureValues(fixtureId, importedResult.Observations, sessions);

        int expectedObservationCount = variantId == "compressed-d180" ? SourceHistoryCount - 1 : SourceHistoryCount;
        if (importedResult.Observations.Length != expectedObservationCount
            || expectedObservationCount != frozenEntry.GetProperty("observationCount").GetInt32())
        {
            throw new InvalidDataException($"{fixtureId}/{variantId}: observation count differs from the frozen source contract.");
        }
        foreach (HistoricalDatasetObservation observation in importedResult.Observations)
        {
            int ordinal = Array.IndexOf(sessions, observation.SessionDate);
            int expectedRow = variantId == "compressed-d180"
                ? ordinal < 180 ? ordinal + 2 : ordinal + 1
                : ordinal + 2;
            DateTimeOffset expectedAvailability = variantId == "delayed-d249" && ordinal == 249
                ? new DateTimeOffset(2023, 1, 3, 23, 0, 0, TimeSpan.Zero)
                : new DateTimeOffset(observation.SessionDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).AddHours(22);
            if (observation.SourceRowNumber != expectedRow
                || observation.DataAvailableAtUtc != expectedAvailability
                || observation.DataAvailableAtUtc?.Offset != TimeSpan.Zero
                || observation.ProviderRevisionId != $"aetherion.synthetic.long-window.v1:{ordinal:D4}")
            {
                throw new InvalidDataException($"{fixtureId}/{variantId}: authoritative imported mapping differs at scheduled ordinal {ordinal}.");
            }
        }

        byte[] importIdDigest = SHA256.HashData(Encoding.UTF8.GetBytes(fixtureId + ":" + variantId));
        string importId = "import-" + Convert.ToHexStringLower(importIdDigest.AsSpan(0, 16));
        HistoricalDatasetArtifactStore artifactStore = new(Path.Combine(fixtureWork, "historical-store"));
        await artifactStore.SaveAsync(
            importId,
            new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero),
            sourceBytes,
            importedResult,
            CancellationToken.None).ConfigureAwait(false);
        HistoricalDatasetStoredImport imported = await artifactStore.GetAsync(importId, CancellationToken.None).ConfigureAwait(false);
        string datasetFingerprint = imported.Result.ResearchFingerprint.Value;
        if (importId != frozenEntry.GetProperty("importId").GetString()
            || datasetFingerprint != frozenEntry.GetProperty("datasetFingerprint").GetString()
            || imported.Result.SourceSha256 != sourceSha256)
        {
            throw new InvalidDataException($"{fixtureId}/{variantId}: authoritative import identity differs from the frozen manifest.");
        }

        WindowSensitivityOriginScheduleRequest schedule = new(
            sessions[62],
            sessions[SourceHistoryCount - 1],
            21,
            sessions[SourceHistoryCount - 1],
            includeTerminalScheduledOrigin: true);
        WindowSensitivitySpecificationRequest specificationRequest = CreateSpecification(imported, schedule);
        Stopwatch preflightTimer = Stopwatch.StartNew();
        WindowSensitivityPreflightResult preflight = await new WindowSensitivityPreflightWorkflow()
            .PrepareAsync(new WindowSensitivityPreflightRequest(Path.Combine(fixtureWork, "historical-store"), specificationRequest))
            .ConfigureAwait(false);
        preflightTimer.Stop();
        if (!preflight.Succeeded || preflight.Specification is null || preflight.PreflightIdentity is null)
            throw new InvalidOperationException($"{fixtureId}/{variantId}: authoritative pilot preflight failed: {string.Join(';', preflight.DiagnosticCodes)}");
        int[] expectedOrdinals = Enumerable.Range(0, 22).Select(index => 62 + 21 * index)
            .Append(SourceHistoryCount - 1)
            .ToArray();
        int eligibleCells = preflight.Candidates.Sum(candidate => candidate.Configurations.Count(
            cell => cell.EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible));
        int[] frozenCandidateOrdinals = frozenEntry.GetProperty("candidates").EnumerateArray()
            .Select(candidate => candidate.GetProperty("scheduledOrdinal").GetInt32())
            .ToArray();
        if (preflight.Candidates.Length != expectedOrdinals.Length
            || !preflight.Candidates.Select(candidate => Array.FindIndex(sessions, date => date == candidate.Origin.SessionDate))
                .SequenceEqual(expectedOrdinals)
            || !frozenCandidateOrdinals.SequenceEqual(expectedOrdinals)
            || eligibleCells != expectedEligibleCells
            || preflight.Specification.SpecificationIdentity != frozenEntry.GetProperty("specificationIdentity").GetString()
            || preflight.PreflightIdentity != frozenEntry.GetProperty("preflightIdentity").GetString())
        {
            throw new InvalidDataException($"{fixtureId}/{variantId}: reconstructed schedule, eligibility or preflight identity differs from frozen evidence.");
        }

        return new PilotInputs(
            fixtureId,
            variantId,
            csvFile,
            sourceSha256,
            importId,
            datasetFingerprint,
            expectedObservationCount,
            expectedEligibleCells,
            importTimer.Elapsed.TotalMilliseconds,
            preflightTimer.Elapsed.TotalMilliseconds,
            sessions,
            imported,
            specificationRequest,
            preflight,
            ProjectSource(imported));
    }

    public static async Task RunAsync(string sourceBundleDirectory, string workRoot, string outputDirectory)
    {
        string bundle = Path.GetFullPath(sourceBundleDirectory);
        string work = Path.GetFullPath(workRoot);
        string output = Path.GetFullPath(outputDirectory);
        Directory.CreateDirectory(work);
        Directory.CreateDirectory(output);

        string[] dates = await File.ReadAllLinesAsync(Path.Combine(bundle, "long_history_session_dates.txt")).ConfigureAwait(false);
        DateOnly[] sessions = ResolveSessions();
        if (dates.Length != ScheduledSessionCount
            || !dates.SequenceEqual(sessions.Select(date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), StringComparer.Ordinal))
        {
            throw new InvalidDataException("Frozen date list differs from the production us-equity/1.0 calendar reconstruction.");
        }

        using JsonDocument manifest = JsonDocument.Parse(await File.ReadAllBytesAsync(
            Path.Combine(bundle, "long_history_source_manifest.v1.json")).ConfigureAwait(false));
        JsonElement sources = manifest.RootElement.GetProperty("sources");
        if (sources.GetArrayLength() != 45)
            throw new InvalidDataException("The frozen source manifest must contain exactly 45 fixture/variant entries.");

        int completed = 0;
        foreach (JsonElement sourceEntry in sources.EnumerateArray())
        {
            string fixtureId = sourceEntry.GetProperty("fixtureId").GetString()
                ?? throw new InvalidDataException("Fixture ID is missing.");
            string variantId = sourceEntry.GetProperty("variantId").GetString()
                ?? throw new InvalidDataException("Variant ID is missing.");
            string csvFile = sourceEntry.GetProperty("csvFile").GetString()
                ?? throw new InvalidDataException("CSV filename is missing.");
            string sourcePath = Path.Combine(bundle, csvFile);
            byte[] sourceBytes = await File.ReadAllBytesAsync(sourcePath).ConfigureAwait(false);
            string sourceSha256 = Convert.ToHexStringLower(SHA256.HashData(sourceBytes));
            if (sourceSha256 != sourceEntry.GetProperty("csvSha256").GetString()
                || sourceBytes.Length != sourceEntry.GetProperty("csvBytes").GetInt32())
            {
                throw new InvalidDataException($"{fixtureId}/{variantId}: frozen source bytes or digest differ from the manifest.");
            }

            string fixtureWork = Path.Combine(work, fixtureId, variantId);
            Directory.CreateDirectory(fixtureWork);
            string localSourcePath = Path.Combine(fixtureWork, "source.csv");
            await File.WriteAllBytesAsync(localSourcePath, sourceBytes).ConfigureAwait(false);
            string importConfigurationPath = Path.Combine(fixtureWork, "import.json");
            bool compressed = variantId == "compressed-d180";
            await File.WriteAllTextAsync(
                importConfigurationPath,
                CreateImportConfiguration(fixtureId, variantId, includeMissingSessionWarning: compressed),
                new UTF8Encoding(false)).ConfigureAwait(false);

            HistoricalDatasetImportOutcome importOutcome = await new HistoricalDatasetImportWorkflow()
                .ImportAsync(importConfigurationPath, CancellationToken.None)
                .ConfigureAwait(false);
            VerifyImportedFixtureValues(fixtureId, importOutcome.StoredImport.Result.Observations, sessions);
            byte[] importIdDigest = SHA256.HashData(Encoding.UTF8.GetBytes(fixtureId + ":" + variantId));
            string importId = "import-" + Convert.ToHexStringLower(importIdDigest.AsSpan(0, 16));
            HistoricalDatasetArtifactStore artifactStore = new(Path.Combine(fixtureWork, "historical-store"));
            await artifactStore.SaveAsync(
                importId,
                new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero),
                sourceBytes,
                importOutcome.StoredImport.Result,
                CancellationToken.None).ConfigureAwait(false);
            HistoricalDatasetStoredImport imported = await artifactStore.GetAsync(importId, CancellationToken.None).ConfigureAwait(false);
            if (!imported.Result.Succeeded)
                throw new InvalidOperationException($"{fixtureId}/{variantId}: authoritative import rejected source.");

            WindowSensitivityOriginScheduleRequest schedule = new(
                sessions[62],
                sessions[SourceHistoryCount - 1],
                21,
                sessions[SourceHistoryCount - 1],
                includeTerminalScheduledOrigin: true);
            WindowSensitivitySpecificationRequest specificationRequest = CreateSpecification(imported, schedule);
            WindowSensitivityPreflightResult preflight = await new WindowSensitivityPreflightWorkflow()
                .PrepareAsync(new WindowSensitivityPreflightRequest(Path.Combine(fixtureWork, "historical-store"), specificationRequest))
                .ConfigureAwait(false);

            int[] sourceOriginOrdinals = Enumerable.Range(0, 22).Select(index => 62 + 21 * index)
                .Append(SourceHistoryCount - 1)
                .ToArray();
            string evidenceDirectory = Path.Combine(output, $"{fixtureId}-{variantId}");
            Directory.CreateDirectory(evidenceDirectory);
            List<object> segmentInventory = [];
            List<string> segmentOrder = [];
            int maximumSegmentExpandedBytes = 0;
            if (preflight.Status == WindowSensitivityPreflightLifecycleStatus.Completed)
            {
                if (preflight.Candidates.Length != sourceOriginOrdinals.Length)
                    throw new InvalidDataException($"{fixtureId}/{variantId}: candidate schedule length differs from the frozen inventory.");
                for (int candidateIndex = 0; candidateIndex < preflight.Candidates.Length; candidateIndex++)
                {
                    WindowSensitivityCandidatePreflight candidate = preflight.Candidates[candidateIndex];
                    int sourceOrdinal = Array.FindIndex(sessions, date => date == candidate.Origin.SessionDate);
                    if (sourceOrdinal < 0 || sourceOrdinal != sourceOriginOrdinals[candidateIndex])
                        throw new InvalidDataException($"{fixtureId}/{variantId}: candidate {candidateIndex} maps to an unexpected scheduled ordinal.");
                    string segmentFile = $"origin-{candidateIndex:D2}.json.gz";
                    object segment = new
                    {
                        schema = "aetherion.a2.long-history-preflight-origin-segment.v1",
                        schemaVersion = 1,
                        segmentIndex = candidateIndex,
                        sourceScheduledOrdinal = sourceOrdinal,
                        candidate = WindowSensitivityValidationRunner.ProjectPreflightCandidate(candidate),
                    };
                    byte[] segmentExpanded = JsonSerializer.SerializeToUtf8Bytes(segment, JsonOptions);
                    if (segmentExpanded.Length > MaximumExpandedBytes)
                        throw new InvalidOperationException($"{fixtureId}/{variantId}/{segmentFile}: origin evidence exceeds {MaximumExpandedBytes} expanded bytes.");
                    byte[] segmentCompressed = Compress(segmentExpanded);
                    if (segmentCompressed.Length > MaximumCompressedBytes)
                        throw new InvalidOperationException($"{fixtureId}/{variantId}/{segmentFile}: origin evidence exceeds {MaximumCompressedBytes} compressed bytes.");
                    await File.WriteAllBytesAsync(Path.Combine(evidenceDirectory, segmentFile), segmentCompressed).ConfigureAwait(false);
                    segmentOrder.Add(segmentFile);
                    maximumSegmentExpandedBytes = Math.Max(maximumSegmentExpandedBytes, segmentExpanded.Length);
                    segmentInventory.Add(new
                    {
                        segmentIndex = candidateIndex,
                        sourceScheduledOrdinal = sourceOrdinal,
                        candidateScheduleOrdinal = candidate.Origin.ScheduleOrdinal,
                        sessionDate = candidate.Origin.SessionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        file = segmentFile,
                        expandedBytes = segmentExpanded.Length,
                        compressedBytes = segmentCompressed.Length,
                        sha256 = Convert.ToHexStringLower(SHA256.HashData(segmentExpanded)),
                    });
                }
            }

            if (preflight.Status != WindowSensitivityPreflightLifecycleStatus.Completed)
            {
                object rejectedManifest = new
                {
                    schema = "aetherion.a2.long-history-preflight-manifest.v1",
                    schemaVersion = 1,
                    fixture = ProjectFixture(fixtureId, variantId, sourceSha256, sourceOriginOrdinals, compressed),
                    source = ProjectSource(imported),
                    specificationRequest,
                    preflight = new
                    {
                        status = preflight.Status,
                        diagnosticCodes = preflight.DiagnosticCodes,
                        specification = preflight.Specification is null
                            ? null
                            : WindowSensitivityValidationRunner.ProjectPreflightSpecification(preflight.Specification),
                    },
                    segmentInventory,
                    expectedExperimentInventory = ExpectedInventory(sourceOriginOrdinals.Length),
                };
                byte[] rejectedBytes = JsonSerializer.SerializeToUtf8Bytes(rejectedManifest, JsonOptions);
                await File.WriteAllBytesAsync(Path.Combine(evidenceDirectory, "manifest.json"), rejectedBytes).ConfigureAwait(false);
                throw new InvalidOperationException(
                    $"{fixtureId}/{variantId}: authoritative preflight stopped with {preflight.Status}; "
                    + $"diagnostics={string.Join(';', preflight.DiagnosticCodes)}; evidence={evidenceDirectory}");
            }

            WindowSensitivitySpecification specification = preflight.Specification
                ?? throw new InvalidDataException($"{fixtureId}/{variantId}: completed preflight omitted the resolved specification.");
            string preflightIdentity = preflight.PreflightIdentity
                ?? throw new InvalidDataException($"{fixtureId}/{variantId}: completed preflight omitted its identity.");
            WindowSensitivityPreflightRetentionCounts retentionCounts = preflight.ActualRetentionCounts
                ?? throw new InvalidDataException($"{fixtureId}/{variantId}: completed preflight omitted actual resource accounting.");
            WindowSensitivityPreflightRetentionCounts expectedCounts = preflight.ExpectedRetentionCounts
                ?? throw new InvalidDataException($"{fixtureId}/{variantId}: completed preflight omitted expected resource accounting.");
            int eligibleCells = preflight.Candidates.Sum(candidate => candidate.Configurations.Count(
                cell => cell.EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible));
            if (preflight.Candidates.Length != 23
                || !preflight.Candidates.Select(candidate => candidate.Origin.SessionDate)
                    .SequenceEqual(sourceOriginOrdinals.Select(ordinal => sessions[ordinal]))
                || string.IsNullOrWhiteSpace(specification.SpecificationIdentity))
            {
                throw new InvalidDataException($"{fixtureId}/{variantId}: candidate schedule or preflight identity is incomplete.");
            }

            object manifestEvidence = new
            {
                schema = "aetherion.a2.long-history-preflight-manifest.v1",
                schemaVersion = 1,
                fixture = ProjectFixture(fixtureId, variantId, sourceSha256, sourceOriginOrdinals, compressed),
                source = ProjectSource(imported),
                specificationRequest,
                preflight = new
                {
                    status = preflight.Status,
                    specificationIdentity = specification.SpecificationIdentity,
                    preflightIdentity,
                    specification = WindowSensitivityValidationRunner.ProjectPreflightSpecification(specification),
                    expectedRetentionCounts = expectedCounts,
                    actualRetentionCounts = retentionCounts,
                    diagnosticCodes = preflight.DiagnosticCodes,
                },
                candidateOrder = "scheduled-date-then-scheduled-ordinal-v1",
                segmentOrder,
                segmentInventory,
                expectedExperimentInventory = ExpectedInventory(sourceOriginOrdinals.Length),
            };
            byte[] manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifestEvidence, JsonOptions);
            if (manifestBytes.Length > MaximumExpandedBytes)
                throw new InvalidOperationException($"{fixtureId}/{variantId}: preflight manifest exceeds {MaximumExpandedBytes} expanded bytes.");
            string manifestPath = Path.Combine(evidenceDirectory, "manifest.json");
            await File.WriteAllBytesAsync(manifestPath, manifestBytes).ConfigureAwait(false);
            await File.WriteAllTextAsync(
                Path.Combine(evidenceDirectory, "manifest.sha256"),
                Convert.ToHexStringLower(SHA256.HashData(manifestBytes)) + "\n",
                Encoding.ASCII).ConfigureAwait(false);

            completed++;
            Console.WriteLine(
                $"{fixtureId}/{variantId}: candidates={preflight.Candidates.Length}; eligibleCells={eligibleCells}; "
                + $"specification={specification.SpecificationIdentity}; preflight={preflightIdentity}; "
                + $"expectedSupportOperands={retentionCounts.ExpectedSupportOperandOccurrences}; "
                + $"temporarySupportOperands={retentionCounts.TemporarySupportIndexOperandOccurrences}; "
                + $"originSegments={segmentInventory.Count}; manifestBytes={manifestBytes.Length}; "
                + $"maxSegmentExpandedBytes={maximumSegmentExpandedBytes}");
        }

        Console.WriteLine($"Authoritative preflight completed for {completed} standard/variant requests; numerical execution was not invoked.");
    }

    internal sealed record PilotInputs(
        string FixtureId,
        string VariantId,
        string CsvFile,
        string SourceSha256,
        string ImportId,
        string DatasetFingerprint,
        int ObservationCount,
        int ExpectedEligibleCells,
        double ImportMilliseconds,
        double PreflightMilliseconds,
        DateOnly[] Sessions,
        HistoricalDatasetStoredImport Imported,
        WindowSensitivitySpecificationRequest SpecificationRequest,
        WindowSensitivityPreflightResult Preflight,
        object SourceEvidence);

    private static object ProjectFixture(
        string fixtureId,
        string variantId,
        string sourceSha256,
        int[] sourceOriginOrdinals,
        bool compressed) => new
    {
        id = fixtureId,
        variant = variantId,
        csvSha256 = sourceSha256,
        scheduledOrdinals = sourceOriginOrdinals,
        sourceHistoryOrdinalRange = new[] { 0, SourceHistoryCount - 1 },
        prospectiveTargetOrdinalRange = new[] { SourceHistoryCount, ScheduledSessionCount - 1 },
        omittedScheduledOrdinal = compressed ? 180 : (int?)null,
        delayedAvailability = variantId == "delayed-d249"
            ? new { scheduledOrdinal = 249, availableAtUtc = "2023-01-03T23:00:00Z" }
            : null,
    };

    private static object ExpectedInventory(int candidateCount) => new
    {
        candidateCount,
        configurationsPerCandidate = 16,
        expectedSupportsPerCandidate = 88,
        populationsPerCandidate = 57,
        experimentWideAggregateCount = 1_872,
    };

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

    private static object ProjectSource(HistoricalDatasetStoredImport imported)
    {
        HistoricalDatasetImportSpecification specification = imported.Result.Specification;
        return new
        {
            importId = imported.ImportId,
            sourceFingerprint = imported.Result.ResearchFingerprint.Value,
            sourceChecksumSha256 = imported.Result.SourceSha256,
            calendarIdentifier = imported.Result.Specification.CalendarIdentifier,
            calendarVersion = imported.Result.Specification.CalendarVersion,
            exceptionalClosures = imported.Result.Specification.ExceptionalCalendarClosures,
            availabilityPolicy = imported.Result.Specification.AvailabilityPolicy.ToString(),
            observationCount = imported.Result.Observations.Length,
            observations = imported.Result.Observations.Select(observation => new
            {
                observation.SourceRowNumber,
                sessionDate = observation.SessionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                close = observation.Close.ToString("G29", CultureInfo.InvariantCulture),
                adjustedClose = observation.NormalizedAdjustedClose?.ToString("G29", CultureInfo.InvariantCulture),
                availableAtUtc = observation.DataAvailableAtUtc?.ToString("O", CultureInfo.InvariantCulture),
                providerRevisionId = observation.ProviderRevisionId,
            }).ToArray(),
            scheduledSessions = ResolveSessions().Select((date, ordinal) => new
            {
                ordinal,
                sessionDate = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            }).ToArray(),
            instrument = specification.Instrument,
        };
    }

    private static string CreateImportConfiguration(string fixtureId, string variantId, bool includeMissingSessionWarning)
    {
        string name = (fixtureId + "-" + variantId).ToLowerInvariant();
        object configuration = new
        {
            schemaId = HistoricalDatasetImportConfigurationLoader.SchemaIdentifier,
            schemaVersion = 1,
            sourceCsvPath = "source.csv",
            storageDirectory = "historical-store",
            specification = new
            {
                datasetIdentifier = "a2-1.2.2a.3.1-" + name + "-v1",
                instrument = new { instrumentId = "US:NYSE:LHSTUDY", symbol = "LHSTUDY", exchange = "NYSE", currency = "USD", assetType = "Equity" },
                sourceIdentifier = "synthetic-only:a2.1.2.2a.3.1:" + name + ":v1",
                sourceFormat = "csv",
                sourceFormatVersion = "1",
                sourceFilename = "source.csv",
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

    private static DateOnly[] ResolveSessions()
    {
        UsEquityTradingCalendar calendar = new("NYSE", [ExceptionalClosure]);
        DateOnly[] dates = new DateOnly[ScheduledSessionCount];
        dates[0] = FirstSession;
        for (int ordinal = 1; ordinal < dates.Length; ordinal++)
            dates[ordinal] = calendar.NextTradingSession(dates[ordinal - 1]);
        return dates;
    }

    private static void VerifyImportedFixtureValues(
        string fixtureId,
        ImmutableArray<HistoricalDatasetObservation> observations,
        DateOnly[] sessions)
    {
        foreach (HistoricalDatasetObservation observation in observations)
        {
            int ordinal = Array.IndexOf(sessions, observation.SessionDate);
            if (ordinal is < 0 or >= SourceHistoryCount)
                throw new InvalidDataException($"{fixtureId}: imported observation is outside the frozen source-history boundary.");
            decimal expected = GenerateLongHistoryValue(fixtureId, ordinal);
            if (observation.Close != expected || observation.NormalizedAdjustedClose != expected)
                throw new InvalidDataException($"{fixtureId}: imported value at scheduled ordinal {ordinal} differs from the independent binary64/decimal formula oracle.");
        }
    }

    private static decimal GenerateLongHistoryValue(string fixtureId, int ordinal)
    {
        uint state = fixtureId switch
        {
            "L11" => 0xD1D1D1D1u,
            "L12" => 0x1D0A11CEu,
            "L13" => 0xA21D1D1Du,
            _ => 1u,
        };
        decimal irregular = 0m;
        if (fixtureId is "L11" or "L12" or "L13")
        {
            uint modulus = fixtureId == "L13" ? 601u : 2001u;
            int center = fixtureId == "L13" ? 300 : 1000;
            for (int index = 0; index <= ordinal; index++)
                irregular = NextCents(ref state, modulus, center);
        }

        return fixtureId switch
        {
            "L01" => 100m,
            "L02" => 100m + (0.25m * ordinal),
            "L03" => 180m - (0.25m * ordinal),
            "L04" => 120m + (ordinal % 2 == 0 ? 2m : -2m),
            "L05" => 120m + RoundSix(4d * Math.Sin((2d * Math.PI * ordinal) / 20d)),
            "L06" => 130m + RoundSix((3d * Math.Sin((2d * Math.PI * ordinal) / 18d)) + (2d * Math.Cos((2d * Math.PI * ordinal) / 7d))),
            "L07" => 130m + (ordinal == 150 ? 40m : ordinal == 160 ? -30m : ordinal == 320 ? 25m : 0m),
            "L08" => 120m + (ordinal >= 150 ? 8m : 0m),
            "L09" => 110m + (0.25m * Math.Min(ordinal, 150)) - (0.25m * Math.Max(ordinal - 150, 0)),
            "L10" => 120m + (0.10m * ordinal) + RoundSix(2d * Math.Sin((2d * Math.PI * ordinal) / 16d)),
            "L11" => 125m + RoundSix(3d * Math.Sin((2d * Math.PI * ordinal) / 20d)) + irregular,
            "L12" => 110m + (0.08m * ordinal) + RoundSix(3d * Math.Sin((2d * Math.PI * ordinal) / 18d))
                + irregular + (ordinal == 150 ? 12m : ordinal == 163 ? -8m : 0m),
            "L13" => 140m + irregular,
            "L14" => 120m + (0.05m * ordinal) + (ordinal >= 210 ? 6m : 0m),
            "L15" => 130m + (ordinal == 80 ? 30m : ordinal == 300 ? -20m : 0m),
            _ => throw new InvalidDataException($"Unsupported long-history fixture: {fixtureId}."),
        };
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

    private static byte[] Compress(byte[] expanded)
    {
        using MemoryStream compressed = new();
        using (GZipStream gzip = new(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
            gzip.Write(expanded);
        return compressed.ToArray();
    }

    private sealed class ExactDoubleJsonConverter : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            throw new NotSupportedException("Preflight validation evidence is write-only.");

        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteString("value", value.ToString("R", CultureInfo.InvariantCulture));
            writer.WriteString("bits", BitConverter.DoubleToInt64Bits(value).ToString("X16", CultureInfo.InvariantCulture));
            writer.WriteEndObject();
        }
    }
}