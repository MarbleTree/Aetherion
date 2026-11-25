using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Aetherion.Application.HistoricalData;
using Aetherion.Application.Research.Historical;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Conversion;
using Aetherion.MarketData.Historical;
using Aetherion.Visualization;

internal sealed record A2VReplayPackageResult(
    string InstrumentIdentifier,
    string Symbol,
    A2VReplayInputMode InputMode,
    string? ProviderId,
    int SourceObservationCount,
    int AdmittedObservationCount,
    DateOnly FirstAdmittedSession,
    DateOnly LastAdmittedSession,
    DateOnly ForecastOrigin,
    IReadOnlyList<DateOnly> TargetDates,
    HistoricalResearchMode ResearchMode,
    string TrainingWindowPolicy,
    string HistoricalImportId,
    string HistoricalResearchRunId,
    int TotalForecastCount,
    int SuccessfulForecastCount,
    int FailedForecastCount,
    int AvailableOutcomeCount,
    HistoricalResearchDiagnostic? PrimaryTrainingRejectionDiagnostic,
    string OutputDirectory,
    string OverviewPngPath,
    string DetailPngPath,
    string ManifestPath,
    string ManifestSha256,
    IReadOnlyList<A2VOutputArtifact> Artifacts);

internal sealed record A2VOutputArtifact(string Path, string Role, long SizeBytes, string Sha256);

internal sealed record A2VPipelineTestHooks(
    Func<string>? ExecutionIdFactory = null,
    Action<string>? AfterStagingCreated = null,
    Action<ForecastReplayChartData>? BeforeRendering = null,
    Action? BeforeManifestConstruction = null,
    Action<string>? BeforeArtifactVerification = null,
    Action<string>? BeforePublication = null,
    Func<string, Exception?>? StagingCleanupFailure = null);

internal sealed class A2VResearchPipelineOrchestrator
{
    private const string ManifestSchemaId = "aetherion.a2v.output-manifest.v1";
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private static readonly UTF8Encoding Utf8WithoutBom = new(false);
    private readonly A2VPipelineTestHooks? testHooks;

    internal A2VResearchPipelineOrchestrator(A2VPipelineTestHooks? testHooks = null)
    {
        this.testHooks = testHooks;
    }

    public async Task<A2VReplayPackageResult> ExecuteAsync(
        A2VReplayConfiguration configuration,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        cancellationToken.ThrowIfCancellationRequested();

        string? instrumentId = configuration.ImportMetadata?.Instrument.InstrumentId;
        string? symbol = configuration.ImportMetadata?.Instrument.Symbol;
        if (configuration.InputMode == A2VReplayInputMode.ExistingImport)
        {
            HistoricalDatasetStoredImport existing = await new HistoricalDatasetArtifactStore(configuration.HistoricalDataStore)
                .GetAsync(configuration.HistoricalImportId!, cancellationToken)
                .ConfigureAwait(false);
            instrumentId = existing.Result.Specification.Instrument.InstrumentId;
            symbol = existing.Result.Specification.Instrument.Symbol;
        }

        if (string.IsNullOrWhiteSpace(instrumentId) || string.IsNullOrWhiteSpace(symbol))
        {
            throw new A2VPipelineStageException("configuration", "Effective instrument identity could not be resolved.");
        }

        string safeName = A2VOutputNames.SanitizeInstrumentName(symbol);
        string instrumentDirectory = Path.Combine(configuration.OutputDirectory, safeName);
        Directory.CreateDirectory(instrumentDirectory);
        string executionId = testHooks?.ExecutionIdFactory?.Invoke() ?? $"replay-{Guid.NewGuid():N}";
        string stagingDirectory = Path.Combine(instrumentDirectory, $".{executionId}.staging");
        string finalDirectory = Path.Combine(instrumentDirectory, executionId);
        if (Directory.Exists(finalDirectory) || File.Exists(finalDirectory))
        {
            throw new IOException("Unique replay output directory unexpectedly already exists.");
        }

        Directory.CreateDirectory(stagingDirectory);
        try
        {
            testHooks?.AfterStagingCreated?.Invoke(stagingDirectory);
            A2VPipelineContext context = await ResolveAndImportAsync(configuration, stagingDirectory, safeName, cancellationToken)
                .ConfigureAwait(false);
            HistoricalDatasetStoredImport verifiedImport = await new HistoricalDatasetArtifactStore(configuration.HistoricalDataStore)
                .GetAsync(context.ImportId, cancellationToken)
                .ConfigureAwait(false);
            EnsureImportReadiness(verifiedImport, configuration);

            HistoricalDatasetImportSpecification importSpecification = verifiedImport.Result.Specification;
            HistoricalForecastReplayRequest replayRequest = new(
                configuration.HistoricalDataStore,
                context.ImportId,
                configuration.ResearchStore,
                importSpecification.Instrument.InstrumentId,
                importSpecification.CalendarIdentifier,
                importSpecification.CalendarVersion,
                configuration.ForecastOriginSession,
                configuration.TrainingWindow,
                configuration.ResearchMode,
                configuration.EvaluationAsOfUtc,
                configuration.DirectionalAccuracyTiePolicy,
                configuration.AcceptQualityWarnings,
                Math.Max(configuration.HistoricalOverviewObservationCount, configuration.ForecastDetailObservationCount));

            HistoricalForecastReplayResult replay;
            try
            {
                replay = await new HistoricalForecastReplayWorkflow().ReplayAsync(replayRequest, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is HistoricalForecastReplayException or HistoricalResearchAdmissionException)
            {
                throw new A2VPipelineStageException("replay", exception.Message, exception);
            }

            cancellationToken.ThrowIfCancellationRequested();
            int requestedChartHistory = Math.Max(configuration.HistoricalOverviewObservationCount, configuration.ForecastDetailObservationCount);
            int availableChartHistory = replay.Content.DisplayContext.HistoricalDisplayObservationCount;
            if (availableChartHistory < requestedChartHistory)
            {
                throw new A2VPipelineStageException(
                    "render",
                    $"Configured charts require {requestedChartHistory} eligible historical observations, but only {availableChartHistory} are available before the forecast origin.");
            }

            string marketCsvName = $"{safeName}_market_data.csv";
            string replayJsonName = $"{safeName}_forecast_replay.json";
            string comparisonCsvName = $"{safeName}_forecast_comparison.csv";
            string metricsCsvName = $"{safeName}_forecast_metrics.csv";
            await WriteNewFileAsync(Path.Combine(stagingDirectory, replayJsonName), SerializeReplay(replay.Content), cancellationToken).ConfigureAwait(false);
            await WriteNewFileAsync(Path.Combine(stagingDirectory, comparisonCsvName), SerializeComparisonCsv(replay.Content), cancellationToken).ConfigureAwait(false);
            await WriteNewFileAsync(Path.Combine(stagingDirectory, metricsCsvName), SerializeMetricsCsv(replay.Content), cancellationToken).ConfigureAwait(false);

            string configurationDirectory = Path.Combine(stagingDirectory, "config");
            Directory.CreateDirectory(configurationDirectory);
            await WriteNewFileAsync(Path.Combine(configurationDirectory, "replay-config.json"), configuration.ConfigurationBytes, cancellationToken).ConfigureAwait(false);
            if (context.EffectiveImportConfiguration is not null)
            {
                string importConfigPath = Path.Combine(configurationDirectory, "import-config.json");
                if (!File.Exists(importConfigPath))
                {
                    await WriteNewFileAsync(importConfigPath, context.EffectiveImportConfiguration, cancellationToken).ConfigureAwait(false);
                }
                else if (!string.Equals(Hash(await File.ReadAllBytesAsync(importConfigPath, cancellationToken).ConfigureAwait(false)), Hash(context.EffectiveImportConfiguration), StringComparison.Ordinal))
                {
                    throw new A2VPipelineStageException("manifest", "Persisted effective import configuration differs from the configuration used to import the CSV.");
                }
            }

            if (context.ConversionConfiguration is not null)
            {
                await WriteNewFileAsync(Path.Combine(configurationDirectory, "conversion-config.json"), context.ConversionConfiguration, cancellationToken).ConfigureAwait(false);
            }

            if (context.ImportReference is not null)
            {
                await WriteNewFileAsync(Path.Combine(configurationDirectory, "import-reference.json"), context.ImportReference, cancellationToken).ConfigureAwait(false);
            }

            byte[] effectiveReplayConfiguration = SerializeEffectiveReplayConfiguration(configuration, importSpecification, context, replay.Content);
            await WriteNewFileAsync(Path.Combine(configurationDirectory, "effective-replay-config.json"), effectiveReplayConfiguration, cancellationToken).ConfigureAwait(false);

            ForecastReplayChartDataBuilder chartBuilder = new();
            ScottPlotForecastReplayRenderer renderer = new();
            ForecastReplayChartData overviewData = chartBuilder.Build(replay, new ForecastReplayChartOptions(
                configuration.ChartWidth,
                configuration.ChartHeight,
                view: ForecastReplayChartView.HistoricalOverview,
                historicalDisplayObservationCount: configuration.HistoricalOverviewObservationCount), cancellationToken);
            ForecastReplayChartData detailData = chartBuilder.Build(replay, new ForecastReplayChartOptions(
                configuration.ChartWidth,
                configuration.ChartHeight,
                view: ForecastReplayChartView.ForecastDetail,
                historicalDisplayObservationCount: configuration.ForecastDetailObservationCount), cancellationToken);
            string overviewName = $"{safeName}_historical_overview.png";
            string detailName = $"{safeName}_forecast_detail.png";
            ForecastReplayChartRenderResult overview;
            ForecastReplayChartRenderResult detail;
            try
            {
                testHooks?.BeforeRendering?.Invoke(overviewData);
                overview = renderer.Render(overviewData, Path.Combine(stagingDirectory, overviewName), cancellationToken);
                testHooks?.BeforeRendering?.Invoke(detailData);
                detail = renderer.Render(detailData, Path.Combine(stagingDirectory, detailName), cancellationToken);
            }
            catch (Exception exception) when (exception is IOException or ArgumentException or InvalidOperationException)
            {
                throw new A2VPipelineStageException("render", exception.Message, exception);
            }

            if (!string.Equals(overviewData.ReplayRequestFingerprint, detailData.ReplayRequestFingerprint, StringComparison.Ordinal)
                || !string.Equals(overviewData.HistoricalResearchFingerprint, detailData.HistoricalResearchFingerprint, StringComparison.Ordinal)
                || !ForecastPointsMatch(overviewData, detailData))
            {
                throw new A2VPipelineStageException("render", "The overview and detail views do not preserve identical forecast results.");
            }

            if (context.ConversionReportBytes is not null)
            {
                await WriteNewFileAsync(Path.Combine(stagingDirectory, $"{safeName}_conversion_report.json"), context.ConversionReportBytes, cancellationToken).ConfigureAwait(false);
            }

            Dictionary<string, string> manifestInputs = new(StringComparer.Ordinal)
            {
                ["sourceSha256"] = context.SourceSha256,
                ["canonicalCsvSha256"] = Hash(context.CanonicalCsvBytes),
                ["conversionReportSha256"] = context.ConversionReportBytes is null ? "unavailable" : Hash(context.ConversionReportBytes),
                ["importConfigurationSha256"] = context.EffectiveImportConfiguration is null ? "unavailable" : Hash(context.EffectiveImportConfiguration),
                ["importReferenceSha256"] = context.ImportReference is null ? "unavailable" : Hash(context.ImportReference),
                ["replayConfigurationSha256"] = Hash(configuration.ConfigurationBytes),
                ["effectiveReplayConfigurationSha256"] = Hash(effectiveReplayConfiguration)
            };

            ImmutableArray<A2VOutputArtifact> artifacts = await BuildArtifactInventoryAsync(stagingDirectory, safeName, cancellationToken)
                .ConfigureAwait(false);
            HistoricalForecastReplayContent content = replay.Content;
            DateTimeOffset executedAtUtc = DateTimeOffset.UtcNow;
            testHooks?.BeforeManifestConstruction?.Invoke();
            A2VOutputManifest manifest = CreateManifest(
                executionId,
                executedAtUtc,
                configuration,
                context,
                verifiedImport,
                replay,
                importSpecification,
                overview,
                detail,
                manifestInputs,
                artifacts);
            byte[] manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifest, JsonOptions);
            string manifestName = $"{safeName}_manifest.json";
            string stagedManifestPath = Path.Combine(stagingDirectory, manifestName);
            await WriteNewFileAsync(stagedManifestPath, manifestBytes, cancellationToken).ConfigureAwait(false);
            testHooks?.BeforeArtifactVerification?.Invoke(stagingDirectory);
            await VerifyArtifactInventoryAsync(stagingDirectory, artifacts, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            testHooks?.BeforePublication?.Invoke(stagingDirectory);
            Directory.Move(stagingDirectory, finalDirectory);

            string finalManifestPath = Path.Combine(finalDirectory, manifestName);
            ImmutableArray<A2VOutputArtifact> finalArtifacts = artifacts.Select(item => item with
            {
                Path = Path.Combine(finalDirectory, item.Path.Replace('/', Path.DirectorySeparatorChar))
            }).ToImmutableArray();
            int successfulForecasts = content.Targets.SelectMany(target => target.Forecasts)
                .Count(forecast => forecast.ForecastStatus == Aetherion.Research.Contracts.ForecastStatus.Success);
            int totalForecasts = content.Targets.Sum(target => target.Forecasts.Length);
            int availableOutcomes = content.Targets.Count(target => target.ActualAdjustedClose.HasValue);
            HistoricalResearchDiagnostic? primaryTrainingDiagnostic = successfulForecasts == 0
                && !content.TrainingWindow.Diagnostics.IsDefaultOrEmpty
                ? content.TrainingWindow.Diagnostics.FirstOrDefault(
                    diagnostic => diagnostic.Code == "historical.research.training_window.incomplete")
                    ?? content.TrainingWindow.Diagnostics[0]
                : null;
            return new A2VReplayPackageResult(
                importSpecification.Instrument.InstrumentId,
                importSpecification.Instrument.Symbol,
                configuration.InputMode,
                context.ProviderId,
                context.SourceObservationCount,
                verifiedImport.Result.Observations.Length,
                verifiedImport.Result.Observations[0].SessionDate,
                verifiedImport.Result.Observations[^1].SessionDate,
                content.ForecastOrigin,
                content.ScheduledTargetDates,
                configuration.ResearchMode,
                FormatTrainingWindow(configuration.TrainingWindow),
                context.ImportId,
                replay.OperationalMetadata.HistoricalResearchRunId,
                totalForecasts,
                successfulForecasts,
                totalForecasts - successfulForecasts,
                availableOutcomes,
                primaryTrainingDiagnostic,
                finalDirectory,
                Path.Combine(finalDirectory, overviewName),
                Path.Combine(finalDirectory, detailName),
                finalManifestPath,
                Hash(manifestBytes),
                finalArtifacts);
        }
        catch (Exception exception)
        {
            if (Directory.Exists(stagingDirectory))
            {
                try
                {
                    Exception? injectedCleanupFailure = testHooks?.StagingCleanupFailure?.Invoke(stagingDirectory);
                    if (injectedCleanupFailure is not null)
                    {
                        throw injectedCleanupFailure;
                    }

                    Directory.Delete(stagingDirectory, recursive: true);
                }
                catch (Exception cleanupException) when (cleanupException is IOException or UnauthorizedAccessException)
                {
                    exception.Data["A2V.StagingCleanupFailure"] = cleanupException.Message;
                }
            }

            throw;
        }
    }

    private static async Task<A2VPipelineContext> ResolveAndImportAsync(
        A2VReplayConfiguration configuration,
        string stagingDirectory,
        string safeName,
        CancellationToken cancellationToken)
    {
        string csvName = $"{safeName}_market_data.csv";
        string csvPath = Path.Combine(stagingDirectory, csvName);
        string? providerId = null;
        string sourceFormatId = string.Empty;
        string sourceFormatVersion = string.Empty;
        string sourceFilename = string.Empty;
        string? sourceIdentifier = null;
        DateTimeOffset? sourceRetrievedAtUtc = null;
        string? retrievalEvidenceDescription = null;
        int sourceObservationCount = 0;
        string sourceSha256;
        byte[] csvBytes;
        byte[]? reportBytes = null;
        byte[]? conversionConfigBytes = null;
        byte[]? importConfigBytes = null;
        byte[]? importReferenceBytes = null;
        string importId;

        if (configuration.InputMode == A2VReplayInputMode.ExistingImport)
        {
            HistoricalDatasetArtifactStore store = new(configuration.HistoricalDataStore);
            HistoricalDatasetStoredImport imported = await store.GetAsync(configuration.HistoricalImportId!, cancellationToken).ConfigureAwait(false);
            csvBytes = await store.GetVerifiedSourceCsvAsync(configuration.HistoricalImportId!, cancellationToken).ConfigureAwait(false);
            sourceSha256 = imported.Result.SourceSha256;
            if (!string.Equals(Hash(csvBytes), sourceSha256, StringComparison.Ordinal))
            {
                throw new A2VPipelineStageException("input", "Verified import source CSV does not match the stored source checksum.");
            }

            sourceObservationCount = imported.Result.QualityReport.TotalInputRows;
            sourceFormatId = imported.Result.Specification.SourceFormat;
            sourceFormatVersion = imported.Result.Specification.SourceFormatVersion;
            sourceFilename = imported.Result.Specification.SourceFilename;
            sourceIdentifier = imported.Result.Specification.SourceIdentifier;
            sourceRetrievedAtUtc = imported.Result.Specification.SourceRetrievedAtUtc;
            importId = imported.ImportId;
            importReferenceBytes = JsonSerializer.SerializeToUtf8Bytes(new
            {
                schemaId = "aetherion.a2v.existing-import-reference.v1",
                historicalDataStore = configuration.HistoricalDataStore,
                historicalImportId = imported.ImportId,
                importFingerprint = imported.Result.ResearchFingerprint.Value,
                sourceCsvSha256 = imported.Result.SourceSha256
            }, JsonOptions);
        }
        else if (configuration.InputMode == A2VReplayInputMode.CanonicalCsv)
        {
            csvBytes = await A2VConfigurationLoader.ReadBoundedFileAsync(
                configuration.CanonicalCsvPath!,
                CsvHistoricalMarketDataImporter.MaximumSourceBytes,
                cancellationToken).ConfigureAwait(false);
            sourceSha256 = Hash(csvBytes);
            sourceFormatId = "csv";
            sourceFormatVersion = configuration.ImportMetadata!.SourceFormatVersion!;
            sourceFilename = Path.GetFileName(configuration.CanonicalCsvPath!);
            sourceIdentifier = configuration.ImportMetadata.SourceIdentifier;
            sourceRetrievedAtUtc = configuration.ImportMetadata.SourceRetrievedAtUtc;
            await WriteNewFileAsync(csvPath, csvBytes, cancellationToken).ConfigureAwait(false);
            HistoricalDatasetImportSpecification specification = CreateImportSpecification(
                configuration.ImportMetadata!,
                csvName,
                configuration.ImportMetadata!.SourceIdentifier ?? "local-csv",
                configuration.ImportMetadata.SourceFormatVersion ?? "1");
            importConfigBytes = SerializeImportConfiguration(csvName, stagingDirectory, configuration.HistoricalDataStore, specification);
            importId = await ImportThroughExistingWorkflowAsync(stagingDirectory, importConfigBytes, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            byte[] sourceBytes = await A2VConfigurationLoader.ReadBoundedFileAsync(
                configuration.ProviderSourcePath!,
                CsvHistoricalMarketDataImporter.MaximumSourceBytes,
                cancellationToken).ConfigureAwait(false);
            MarketDataConverterRegistry registry = A2VConversionCliService.CreateRegistry();
            IMarketDataConverter converter = registry.GetConverter(configuration.ProviderId!, configuration.FormatId!);
            MarketDataFormatDescriptor descriptor = converter.Descriptor.Formats.Single(item =>
                string.Equals(item.FormatId, configuration.FormatId!.Trim(), StringComparison.OrdinalIgnoreCase));
            if (!string.Equals(descriptor.FormatVersion, configuration.FormatVersion, StringComparison.Ordinal))
            {
                throw new A2VConfigurationException($"Unsupported {configuration.ProviderId}/{configuration.FormatId} format version '{configuration.FormatVersion}'.");
            }

            MarketDataConversionRequest request = new(
                configuration.ProviderId!,
                configuration.FormatId!,
                Path.GetFileName(configuration.ProviderSourcePath!),
                sourceBytes,
                configuration.InstrumentMapping!,
                configuration.ConversionCalendarIdentifier!,
                configuration.ConversionCalendarVersion!,
                configuration.CompletionPolicy!,
                configuration.SourceRetrievedAtUtc,
                configuration.SourceRetrievalEvidenceDescription);
            MarketDataConversionResult converted = converter.Convert(request, cancellationToken);
            if (!converted.Succeeded)
            {
                string diagnostics = string.Join(Environment.NewLine, converted.Report.Diagnostics.Select(item => $"{item.Severity} {item.Code}: {item.Message}"));
                throw new A2VConversionException(converted.FailureCode ?? "conversion.failed", converted.FailureMessage ?? "Conversion failed.", diagnostics);
            }

            sourceSha256 = converted.Report.SourceSha256
                ?? throw new InvalidOperationException("Successful conversion has no source checksum.");
            if (!string.Equals(Hash(sourceBytes), sourceSha256, StringComparison.Ordinal))
            {
                throw new A2VPipelineStageException("conversion", "Conversion source checksum does not match exact admitted bytes.");
            }

            csvBytes = converted.CsvContent.ToArray();
            if (!string.Equals(Hash(csvBytes), converted.Report.ConvertedCsvSha256, StringComparison.Ordinal))
            {
                throw new A2VPipelineStageException("conversion", "Conversion report CSV checksum does not match generated bytes.");
            }

            sourceObservationCount = converted.Report.SourceTimestampCount;
            providerId = converted.Report.ProviderId;
            sourceFormatId = converted.Report.SourceFormatId;
            sourceFormatVersion = converted.Report.SourceFormatVersion;
            sourceFilename = converted.Report.SourceFilename;
            sourceIdentifier = converted.Report.ProviderId;
            sourceRetrievedAtUtc = converted.Report.SourceRetrievedAtUtc;
            retrievalEvidenceDescription = converted.Report.SourceRetrievalEvidenceDescription;
            reportBytes = MarketDataConversionReportSerializer.Serialize(converted.Report);
            conversionConfigBytes = SerializeConversionConfiguration(configuration);
            VerifyConversionImportConsistency(configuration, converted.Report);
            await WriteNewFileAsync(csvPath, csvBytes, cancellationToken).ConfigureAwait(false);
            HistoricalDatasetImportSpecification specification = CreateImportSpecification(
                configuration.ImportMetadata!,
                csvName,
                converted.Report.ProviderId,
                converted.Report.CsvSchemaIdentifier,
                converted.Report.SourceRetrievedAtUtc,
                converted.Report.PriceAdjustmentPolicy,
                converted.Report.ProviderAdjustmentMethodology,
                converted.Report.AvailabilityPolicy,
                converted.Report.VolumeAdjustmentPolicy,
                converted.Report.InstrumentMapping.Exchange,
                converted.Report.InstrumentMapping.EffectiveTimeZoneId);
            importConfigBytes = SerializeImportConfiguration(csvName, stagingDirectory, configuration.HistoricalDataStore, specification);
            importId = await ImportThroughExistingWorkflowAsync(stagingDirectory, importConfigBytes, cancellationToken).ConfigureAwait(false);
        }

        if (!File.Exists(csvPath))
        {
            await WriteNewFileAsync(csvPath, csvBytes, cancellationToken).ConfigureAwait(false);
        }
        else if (!string.Equals(Hash(await File.ReadAllBytesAsync(csvPath, cancellationToken).ConfigureAwait(false)), Hash(csvBytes), StringComparison.Ordinal))
        {
            throw new A2VPipelineStageException("input", "Staged canonical CSV changed during import.");
        }

        if (importConfigBytes is not null)
        {
            string configDirectory = Path.Combine(stagingDirectory, "config");
            Directory.CreateDirectory(configDirectory);
            importConfigBytes = SerializeImportConfiguration(csvName, stagingDirectory, configuration.HistoricalDataStore,
                await ReadImportSpecificationAsync(configuration.HistoricalDataStore, importId, cancellationToken).ConfigureAwait(false));
        }

        HistoricalDatasetStoredImport verifiedImport = await new HistoricalDatasetArtifactStore(configuration.HistoricalDataStore)
            .GetAsync(importId, cancellationToken)
            .ConfigureAwait(false);
        string canonicalCsvSha256 = Hash(csvBytes);
        if (!string.Equals(verifiedImport.Result.SourceSha256, canonicalCsvSha256, StringComparison.Ordinal))
        {
            throw new A2VPipelineStageException("consistency", "Verified historical import source checksum does not match the exact canonical CSV bytes used by the pipeline.");
        }

        if (configuration.InputMode != A2VReplayInputMode.ProviderSource)
        {
            sourceObservationCount = verifiedImport.Result.QualityReport.TotalInputRows;
        }

        return new A2VPipelineContext(
            importId,
            csvBytes,
            sourceSha256,
            sourceObservationCount,
            providerId,
            sourceFormatId,
            sourceFormatVersion,
            sourceFilename,
            sourceIdentifier,
            sourceRetrievedAtUtc,
            retrievalEvidenceDescription,
            reportBytes,
            conversionConfigBytes,
            importConfigBytes,
            importReferenceBytes);
    }

    private static async Task<string> ImportThroughExistingWorkflowAsync(string stagingDirectory, byte[] importConfiguration, CancellationToken cancellationToken)
    {
        string configDirectory = Path.Combine(stagingDirectory, "config");
        Directory.CreateDirectory(configDirectory);
        string configPath = Path.Combine(configDirectory, "import-config.json");
        await WriteNewFileAsync(configPath, importConfiguration, cancellationToken).ConfigureAwait(false);
        try
        {
            HistoricalDatasetImportOutcome outcome = await new HistoricalDatasetImportWorkflow()
                .ImportAsync(configPath, cancellationToken)
                .ConfigureAwait(false);
            if (!outcome.StoredImport.Result.Succeeded)
            {
                string reason = string.Join("; ", outcome.StoredImport.Result.ReadinessAssessment.Reasons);
                throw new A2VPipelineStageException("import", $"Historical import was rejected: {reason}");
            }

            return outcome.StoredImport.ImportId;
        }
        catch (A2VPipelineStageException)
        {
            throw;
        }
        catch (Exception exception) when (exception is HistoricalImportConfigurationException or HistoricalDatasetArtifactStoreException or IOException or ArgumentException or NotSupportedException)
        {
            throw new A2VPipelineStageException("import", exception.Message, exception);
        }
    }

    private static async Task<HistoricalDatasetImportSpecification> ReadImportSpecificationAsync(
        string storeDirectory,
        string importId,
        CancellationToken cancellationToken)
    {
        HistoricalDatasetStoredImport stored = await new HistoricalDatasetArtifactStore(storeDirectory)
            .GetAsync(importId, cancellationToken)
            .ConfigureAwait(false);
        return stored.Result.Specification;
    }

    private static void EnsureImportReadiness(HistoricalDatasetStoredImport imported, A2VReplayConfiguration configuration)
    {
        if (!imported.Result.Succeeded)
        {
            throw new A2VPipelineStageException("import", "Verified historical import is not successful.");
        }

        if (imported.Result.QualityReport.WarningCount > 0 && !configuration.AcceptQualityWarnings)
        {
            throw new A2VPipelineStageException("admission", "Historical import has quality warnings; set acceptQualityWarnings explicitly to continue.");
        }
    }

    private static HistoricalDatasetImportSpecification CreateImportSpecification(
        A2VImportMetadata metadata,
        string sourceFilename,
        string sourceIdentifier,
        string sourceFormatVersion,
        DateTimeOffset? sourceRetrievedAtUtc = null,
        PriceAdjustmentPolicy? priceAdjustmentPolicy = null,
        string? providerAdjustmentMethodology = null,
        HistoricalAvailabilityPolicy? availabilityPolicy = null,
        HistoricalVolumeAdjustmentPolicy? volumeAdjustmentPolicy = null,
        string? declaredMarket = null,
        string? declaredTimeZoneId = null)
    {
        return new HistoricalDatasetImportSpecification(
            metadata.DatasetIdentifier,
            metadata.Instrument,
            sourceIdentifier,
            "csv",
            sourceFormatVersion,
            sourceFilename,
            declaredMarket ?? metadata.DeclaredMarket,
            declaredTimeZoneId ?? metadata.DeclaredTimeZoneId,
            priceAdjustmentPolicy ?? metadata.PriceAdjustmentPolicy,
            volumeAdjustmentPolicy ?? metadata.VolumeAdjustmentPolicy,
            metadata.ProviderRevisionIdentifier,
            providerAdjustmentMethodology ?? metadata.ProviderAdjustmentMethodology,
            metadata.ProviderVolumeAdjustmentMethodology,
            sourceRetrievedAtUtc ?? metadata.SourceRetrievedAtUtc,
            availabilityPolicy ?? metadata.AvailabilityPolicy,
            metadata.CalendarIdentifier,
            metadata.CalendarVersion,
            metadata.MissingSessionPolicy,
            metadata.DuplicateSessionPolicy,
            metadata.InvalidRowPolicy,
            metadata.ImportAdjustedCloseColumn,
            metadata.ImportAvailabilityColumn,
            metadata.ImportProviderRevisionColumn,
            metadata.CloseEqualsAdjustedCloseDeclared,
            metadata.ExceptionalCalendarClosures);
    }

    private static void VerifyConversionImportConsistency(A2VReplayConfiguration configuration, MarketDataConversionReport report)
    {
        A2VImportMetadata metadata = configuration.ImportMetadata!;
        MarketDataInstrumentMapping mapping = configuration.InstrumentMapping!;
        string? effectiveTimeZone = report.InstrumentMapping.EffectiveTimeZoneId;
        if (!string.Equals(report.InstrumentMapping.InstrumentId, metadata.Instrument.InstrumentId, StringComparison.Ordinal)
            || !string.Equals(report.InstrumentMapping.Symbol, metadata.Instrument.Symbol, StringComparison.Ordinal)
            || !string.Equals(report.InstrumentMapping.Exchange, metadata.Instrument.Exchange, StringComparison.Ordinal)
            || !string.Equals(report.InstrumentMapping.Currency, metadata.Instrument.Currency, StringComparison.Ordinal)
            || !string.Equals(mapping.Instrument.InstrumentId, metadata.Instrument.InstrumentId, StringComparison.Ordinal)
            || !string.Equals(mapping.Instrument.Symbol, metadata.Instrument.Symbol, StringComparison.Ordinal)
            || !string.Equals(mapping.Instrument.Exchange, metadata.Instrument.Exchange, StringComparison.Ordinal)
            || !string.Equals(mapping.Instrument.Currency, metadata.Instrument.Currency, StringComparison.Ordinal)
            || mapping.Instrument.AssetType != metadata.Instrument.AssetType
            || !string.Equals(metadata.DeclaredMarket, report.InstrumentMapping.Exchange, StringComparison.Ordinal)
            || !string.Equals(report.CalendarIdentifier, metadata.CalendarIdentifier, StringComparison.Ordinal)
            || !string.Equals(report.CalendarVersion, metadata.CalendarVersion, StringComparison.Ordinal)
            || !string.Equals(configuration.ConversionCalendarIdentifier, metadata.CalendarIdentifier, StringComparison.Ordinal)
            || !string.Equals(configuration.ConversionCalendarVersion, metadata.CalendarVersion, StringComparison.Ordinal)
            || !string.Equals(effectiveTimeZone, metadata.DeclaredTimeZoneId, StringComparison.Ordinal)
            || report.PriceAdjustmentPolicy != metadata.PriceAdjustmentPolicy
            || report.VolumeAdjustmentPolicy != metadata.VolumeAdjustmentPolicy
            || report.AvailabilityPolicy != metadata.AvailabilityPolicy
            || report.SourceRetrievedAtUtc != metadata.SourceRetrievedAtUtc
            || !string.Equals(report.SourceRetrievalEvidenceDescription, configuration.SourceRetrievalEvidenceDescription, StringComparison.Ordinal)
            || metadata.ProviderAdjustmentMethodology is not null
                && !string.Equals(report.ProviderAdjustmentMethodology, metadata.ProviderAdjustmentMethodology, StringComparison.Ordinal)
            || metadata.SourceFormatVersion is not null
                && !string.Equals(report.CsvSchemaIdentifier, metadata.SourceFormatVersion, StringComparison.Ordinal)
            || !metadata.ImportAdjustedCloseColumn
            || metadata.ProviderRevisionIdentifier is not null
            || metadata.ProviderVolumeAdjustmentMethodology is not null
            || metadata.CloseEqualsAdjustedCloseDeclared
            || metadata.ImportAvailabilityColumn
            || metadata.ImportProviderRevisionColumn
            || metadata.SourceIdentifier is not null && !string.Equals(metadata.SourceIdentifier, report.ProviderId, StringComparison.Ordinal))
        {
            throw new A2VPipelineStageException(
                "consistency",
                "Conversion request/report and effective import metadata disagree on instrument, exchange, calendar, timezone, adjustment, availability, retrieval evidence, or revision semantics.");
        }

        if (!string.Equals(report.SourceFormatId, configuration.FormatId, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(report.SourceFormatVersion, configuration.FormatVersion, StringComparison.Ordinal))
        {
            throw new A2VPipelineStageException("consistency", "Conversion report source format does not match the replay configuration.");
        }
    }

    private static byte[] SerializeImportConfiguration(
        string csvName,
        string stagingDirectory,
        string storageDirectory,
        HistoricalDatasetImportSpecification specification)
    {
        string configDirectory = Path.Combine(stagingDirectory, "config");
        string sourcePath = Path.GetRelativePath(configDirectory, Path.Combine(stagingDirectory, csvName));
        object importConfiguration = new
        {
            schemaId = HistoricalDatasetImportConfigurationLoader.SchemaIdentifier,
            schemaVersion = 1,
            sourceCsvPath = sourcePath,
            storageDirectory,
            specification = new
            {
                datasetIdentifier = specification.DatasetIdentifier,
                instrument = new
                {
                    instrumentId = specification.Instrument.InstrumentId,
                    symbol = specification.Instrument.Symbol,
                    exchange = specification.Instrument.Exchange,
                    currency = specification.Instrument.Currency,
                    assetType = specification.Instrument.AssetType.ToString()
                },
                sourceIdentifier = specification.SourceIdentifier,
                sourceFormat = specification.SourceFormat,
                sourceFormatVersion = specification.SourceFormatVersion,
                sourceFilename = specification.SourceFilename,
                declaredMarket = specification.DeclaredMarket,
                declaredTimeZoneId = specification.DeclaredTimeZoneId,
                priceAdjustmentPolicy = specification.PriceAdjustmentPolicy.ToString(),
                volumeAdjustmentPolicy = specification.VolumeAdjustmentPolicy.ToString(),
                providerRevisionIdentifier = specification.ProviderRevisionIdentifier,
                providerAdjustmentMethodology = specification.ProviderAdjustmentMethodology,
                providerVolumeAdjustmentMethodology = specification.ProviderVolumeAdjustmentMethodology,
                sourceRetrievedAtUtc = FormatUtc(specification.SourceRetrievedAtUtc),
                availabilityPolicy = specification.AvailabilityPolicy.ToString(),
                calendarIdentifier = specification.CalendarIdentifier,
                calendarVersion = specification.CalendarVersion,
                missingSessionPolicy = specification.MissingSessionPolicy.ToString(),
                duplicateSessionPolicy = specification.DuplicateSessionPolicy.ToString(),
                invalidRowPolicy = specification.InvalidRowPolicy.ToString(),
                importAdjustedCloseColumn = specification.ImportAdjustedCloseColumn,
                importAvailabilityColumn = specification.ImportAvailabilityColumn,
                importProviderRevisionColumn = specification.ImportProviderRevisionColumn,
                closeEqualsAdjustedCloseDeclared = specification.CloseEqualsAdjustedCloseDeclared,
                exceptionalCalendarClosures = specification.ExceptionalCalendarClosures.Select(date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToArray(),
                importSchemaVersion = specification.ImportSchemaVersion
            }
        };
        return JsonSerializer.SerializeToUtf8Bytes(importConfiguration, JsonOptions);
    }

    private static byte[] SerializeConversionConfiguration(A2VReplayConfiguration configuration) =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaId = "aetherion.marketdata.conversion-config.v1",
            schemaVersion = 1,
            sourceFile = configuration.ProviderSourcePath,
            outputDirectory = "..",
            providerId = configuration.ProviderId,
            formatId = configuration.FormatId,
            formatVersion = configuration.FormatVersion,
            instrumentMapping = new
            {
                sourceInstrumentIdentifier = configuration.InstrumentMapping!.SourceInstrumentIdentifier,
                instrument = new
                {
                    instrumentId = configuration.InstrumentMapping.Instrument.InstrumentId,
                    symbol = configuration.InstrumentMapping.Instrument.Symbol,
                    exchange = configuration.InstrumentMapping.Instrument.Exchange,
                    currency = configuration.InstrumentMapping.Instrument.Currency,
                    assetType = configuration.InstrumentMapping.Instrument.AssetType.ToString()
                },
                exchangeNameMappings = configuration.InstrumentMapping.ExchangeNameMappings,
                timeZoneMappings = configuration.InstrumentMapping.TimeZoneMappings
            },
            calendar = new { identifier = configuration.ConversionCalendarIdentifier, version = configuration.ConversionCalendarVersion },
            completionPolicy = new
            {
                kind = configuration.CompletionPolicy!.Kind == MarketDataCompletionPolicyKind.LastCompletedSessionDate
                    ? "lastCompletedSessionDate"
                    : "excludeLastObservation",
                lastCompletedSessionDate = configuration.CompletionPolicy.LastCompletedSessionDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            },
            sourceRetrievedAtUtc = FormatUtc(configuration.SourceRetrievedAtUtc),
            sourceRetrievalEvidenceDescription = configuration.SourceRetrievalEvidenceDescription
        }, JsonOptions);

    private static byte[] SerializeEffectiveReplayConfiguration(
        A2VReplayConfiguration configuration,
        HistoricalDatasetImportSpecification importSpecification,
        A2VPipelineContext context,
        HistoricalForecastReplayContent replay)
    {
        object effectiveInput = configuration.InputMode switch
        {
            A2VReplayInputMode.ProviderSource => new
            {
                mode = configuration.InputMode.ToString(),
                sourcePath = configuration.ProviderSourcePath,
                sourceSha256 = context.SourceSha256,
                providerId = configuration.ProviderId,
                formatId = configuration.FormatId,
                formatVersion = configuration.FormatVersion,
                conversionCalendarIdentifier = configuration.ConversionCalendarIdentifier,
                conversionCalendarVersion = configuration.ConversionCalendarVersion,
                lastCompletedSessionDate = configuration.CompletionPolicy?.LastCompletedSessionDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                sourceRetrievedAtUtc = FormatUtc(configuration.SourceRetrievedAtUtc),
                sourceRetrievalEvidenceDescription = configuration.SourceRetrievalEvidenceDescription
            },
            A2VReplayInputMode.CanonicalCsv => new
            {
                mode = configuration.InputMode.ToString(),
                sourcePath = configuration.CanonicalCsvPath,
                sourceSha256 = context.SourceSha256,
                providerId = (string?)null,
                formatId = "csv",
                formatVersion = configuration.ImportMetadata!.SourceFormatVersion,
                conversionCalendarIdentifier = (string?)null,
                conversionCalendarVersion = (string?)null,
                lastCompletedSessionDate = (string?)null,
                sourceRetrievedAtUtc = FormatUtc(configuration.ImportMetadata.SourceRetrievedAtUtc),
                sourceRetrievalEvidenceDescription = (string?)null
            },
            _ => new
            {
                mode = configuration.InputMode.ToString(),
                sourcePath = (string?)null,
                sourceSha256 = context.SourceSha256,
                providerId = (string?)null,
                formatId = importSpecification.SourceFormat,
                formatVersion = importSpecification.SourceFormatVersion,
                conversionCalendarIdentifier = (string?)null,
                conversionCalendarVersion = (string?)null,
                lastCompletedSessionDate = (string?)null,
                sourceRetrievedAtUtc = FormatUtc(importSpecification.SourceRetrievedAtUtc),
                sourceRetrievalEvidenceDescription = (string?)null,
                historicalImportId = context.ImportId
            }
        };

        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaId = "aetherion.a2v.effective-replay-config.v1",
            schemaVersion = 1,
            inputMode = configuration.InputMode.ToString(),
            input = effectiveInput,
            stores = new
            {
                historicalDataStore = configuration.HistoricalDataStore,
                researchStore = configuration.ResearchStore,
                outputDirectory = configuration.OutputDirectory
            },
            historicalImportId = context.ImportId,
            instrument = new
            {
                importSpecification.Instrument.InstrumentId,
                importSpecification.Instrument.Symbol,
                importSpecification.Instrument.Exchange,
                importSpecification.Instrument.Currency,
                assetType = importSpecification.Instrument.AssetType.ToString()
            },
            calendar = new { importSpecification.CalendarIdentifier, importSpecification.CalendarVersion },
            provenance = new
            {
                importSpecification.SourceIdentifier,
                importSpecification.SourceFormat,
                importSpecification.SourceFormatVersion,
                importSpecification.DeclaredMarket,
                importSpecification.DeclaredTimeZoneId,
                priceAdjustmentPolicy = importSpecification.PriceAdjustmentPolicy.ToString(),
                volumeAdjustmentPolicy = importSpecification.VolumeAdjustmentPolicy.ToString(),
                importSpecification.ProviderAdjustmentMethodology,
                importSpecification.ProviderVolumeAdjustmentMethodology,
                sourceRetrievedAtUtc = FormatUtc(importSpecification.SourceRetrievedAtUtc),
                availabilityPolicy = importSpecification.AvailabilityPolicy.ToString()
            },
            researchMode = configuration.ResearchMode.ToString(),
            evaluation = new
            {
                directionalAccuracyTiePolicy = configuration.DirectionalAccuracyTiePolicy.ToString(),
                evaluationAsOfUtc = FormatUtc(configuration.EvaluationAsOfUtc),
                configuration.AcceptQualityWarnings,
                scope = "Single-origin diagnostic evaluation; not statistically validated model performance."
            },
            models = replay.Reproducibility.Models.Select(model => new
            {
                model.ModelIdentifier,
                model.ModelVersion,
                model.ImplementationMetadata,
                model.CanonicalConfiguration
            }).ToArray(),
            trainingWindow = new
            {
                mode = configuration.TrainingWindow.Mode.ToString(),
                configuration.TrainingWindow.MinimumObservationCount,
                configuration.TrainingWindow.MaximumLookbackTradingSessions,
                missingSessionBehavior = configuration.TrainingWindow.MissingSessionBehavior.ToString()
            },
            requestedOriginSession = configuration.ForecastOriginSession?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            resolvedOriginSession = replay.ForecastOrigin.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            targetDates = replay.ScheduledTargetDates.Select(date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToArray(),
            chart = new
            {
                configuration.ChartWidth,
                configuration.ChartHeight,
                configuration.HistoricalOverviewObservationCount,
                configuration.ForecastDetailObservationCount
            }
        }, JsonOptions);
    }

    private static byte[] SerializeReplay(HistoricalForecastReplayContent replay) => JsonSerializer.SerializeToUtf8Bytes(replay, JsonOptions);

    private static byte[] SerializeComparisonCsv(HistoricalForecastReplayContent content)
    {
        StringBuilder csv = new("instrument,priceBasis,currency,forecastOrigin,targetDate,horizon,modelId,modelVersion,predictedPrice,actualPrice,signedError,absoluteError,percentageError,forecastStatus,outcomeStatus,evaluationStatus\n");
        foreach (HistoricalForecastReplayTarget target in content.Targets.OrderBy(item => item.TargetDate))
        {
            foreach (HistoricalForecastReplayForecast forecast in target.Forecasts
                .OrderBy(item => item.HorizonTradingSessions)
                .ThenBy(item => item.ModelIdentifier, StringComparer.Ordinal))
            {
                AppendCsvRow(csv,
                    content.Instrument.InstrumentId,
                    content.PriceBasis.ToString(),
                    content.Instrument.Currency,
                    Date(forecast.OriginDate),
                    Date(forecast.TargetDate),
                    forecast.HorizonTradingSessions.ToString(CultureInfo.InvariantCulture),
                    forecast.ModelIdentifier,
                    forecast.ModelVersion,
                    Decimal(forecast.PredictedAdjustedClose),
                    Decimal(target.ActualAdjustedClose),
                    Decimal(forecast.SignedForecastError),
                    Decimal(forecast.AbsoluteError),
                    Decimal(forecast.PercentageError),
                    forecast.ForecastStatus.ToString(),
                    target.ActualStatus.ToString(),
                    forecast.EvaluationStatus.ToString());
            }
        }

        return Utf8WithoutBom.GetBytes(csv.ToString());
    }

    private static byte[] SerializeMetricsCsv(HistoricalForecastReplayContent content)
    {
        StringBuilder csv = new("instrument,priceBasis,currency,forecastOrigin,horizon,modelId,modelVersion,eligibleOrigins,forecastAttempts,successfulForecasts,scoreableForecasts,missingOutcomes,modelFailures,otherFailures,metric,status,value,exactPriceValue,numerator,denominator,undefinedReason\n");
        foreach (HistoricalResearchModelHorizonResult result in content.ModelHorizonMetrics
            .OrderBy(item => item.HorizonTradingSessions)
            .ThenBy(item => item.ModelIdentifier, StringComparer.Ordinal))
        {
            foreach (HistoricalResearchMetric metric in result.Metrics.OrderBy(item => item.Metric))
            {
                string? undefinedReason = result.UndefinedReasons.FirstOrDefault(reason =>
                    reason.StartsWith($"{metric.Metric}: ", StringComparison.Ordinal));
                AppendCsvRow(csv,
                    content.Instrument.InstrumentId,
                    content.PriceBasis.ToString(),
                    content.Instrument.Currency,
                    Date(content.ForecastOrigin),
                    result.HorizonTradingSessions.ToString(CultureInfo.InvariantCulture),
                    result.ModelIdentifier,
                    result.ModelVersion,
                    result.EligibleOriginCount.ToString(CultureInfo.InvariantCulture),
                    result.ForecastAttemptCount.ToString(CultureInfo.InvariantCulture),
                    result.SuccessfulForecastCount.ToString(CultureInfo.InvariantCulture),
                    result.ScoreableForecastCount.ToString(CultureInfo.InvariantCulture),
                    result.MissingOutcomeCount.ToString(CultureInfo.InvariantCulture),
                    result.ModelFailureCount.ToString(CultureInfo.InvariantCulture),
                    result.OtherForecastFailureCount.ToString(CultureInfo.InvariantCulture),
                    metric.Metric.ToString(),
                    metric.Status.ToString(),
                    Double(metric.Value),
                    Decimal(metric.ExactPriceValue),
                    metric.Numerator?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    metric.Denominator.ToString(CultureInfo.InvariantCulture),
                    undefinedReason is null ? string.Empty : undefinedReason[(undefinedReason.IndexOf(": ", StringComparison.Ordinal) + 2)..]);
            }
        }

        return Utf8WithoutBom.GetBytes(csv.ToString());
    }

    private static A2VOutputManifest CreateManifest(
        string executionId,
        DateTimeOffset executedAtUtc,
        A2VReplayConfiguration configuration,
        A2VPipelineContext context,
        HistoricalDatasetStoredImport imported,
        HistoricalForecastReplayResult replay,
        HistoricalDatasetImportSpecification importSpecification,
        ForecastReplayChartRenderResult overview,
        ForecastReplayChartRenderResult detail,
        IReadOnlyDictionary<string, string> configurationChecksums,
        ImmutableArray<A2VOutputArtifact> artifacts)
    {
        HistoricalForecastReplayContent content = replay.Content;
        return new A2VOutputManifest(
            ManifestSchemaId,
            1,
            executionId,
            executedAtUtc,
            configuration.InputMode.ToString(),
            new(importSpecification.Instrument.InstrumentId, importSpecification.Instrument.Symbol, importSpecification.Instrument.Exchange, importSpecification.Instrument.Currency),
            new(
                context.ProviderId,
                context.SourceFormatId,
                context.SourceFormatVersion,
                context.SourceFilename,
                context.SourceSha256,
                context.SourceIdentifier,
                context.SourceRetrievedAtUtc,
                context.RetrievalEvidenceDescription,
                importSpecification.AvailabilityPolicy.ToString(),
                imported.Result.ReadinessAssessment.AvailabilityMetadataComplete),
            context.ConversionReportBytes is null ? null : new($"{A2VOutputNames.SanitizeInstrumentName(importSpecification.Instrument.Symbol)}_conversion_report.json", Hash(context.ConversionReportBytes), "aetherion.marketdata.conversion-report.v1"),
            Hash(context.CanonicalCsvBytes),
            new(imported.ImportId, imported.Result.ResearchFingerprint.Value),
            new(replay.OperationalMetadata.HistoricalResearchRunId, replay.Content.Reproducibility.HistoricalResearchFingerprint),
            new(content.SchemaIdentifier, content.SchemaVersion, content.ReplayRequestFingerprint, content.ForecastOrigin,
                content.ScheduledTargetDates, content.ResearchMode.ToString(), content.PriceBasis.ToString(), content.PriceAdjustmentPolicy.ToString(),
                importSpecification.CalendarIdentifier, importSpecification.CalendarVersion, importSpecification.DeclaredTimeZoneId,
                "Single-origin diagnostic evaluation; not statistically validated model performance."),
            new(
                configurationChecksums["replayConfigurationSha256"],
                configurationChecksums["importConfigurationSha256"],
                context.ConversionConfiguration is null ? null : Hash(context.ConversionConfiguration),
                context.ImportReference is null ? null : Hash(context.ImportReference),
                configurationChecksums["effectiveReplayConfigurationSha256"]),
            content.Reproducibility.Models.Select(model => new A2VManifestModel(model.ModelIdentifier, model.ModelVersion)).ToImmutableArray(),
            new(configuration.TrainingWindow.Mode.ToString(), configuration.TrainingWindow.MinimumObservationCount,
                configuration.TrainingWindow.MaximumLookbackTradingSessions, configuration.TrainingWindow.MissingSessionBehavior.ToString()),
            new(configuration.ChartWidth, configuration.ChartHeight, configuration.HistoricalOverviewObservationCount,
                configuration.ForecastDetailObservationCount, overview.ScottPlotVersion,
                overview.OperatingSystem, overview.RuntimeFramework, overview.RuntimeIdentifier, overview.FontRenderConfiguration),
            new(overview.PngSha256, detail.PngSha256),
            artifacts);
    }

    private static async Task<ImmutableArray<A2VOutputArtifact>> BuildArtifactInventoryAsync(
        string stagingDirectory,
        string safeName,
        CancellationToken cancellationToken)
    {
        ImmutableArray<A2VOutputArtifact>.Builder artifacts = ImmutableArray.CreateBuilder<A2VOutputArtifact>();
        foreach (string path in Directory.EnumerateFiles(stagingDirectory, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            string relative = Path.GetRelativePath(stagingDirectory, path).Replace(Path.DirectorySeparatorChar, '/');
            byte[] bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            artifacts.Add(new A2VOutputArtifact(relative, GetArtifactRole(relative, safeName), bytes.LongLength, Hash(bytes)));
        }

        return artifacts.ToImmutable();
    }

    private static async Task VerifyArtifactInventoryAsync(
        string stagingDirectory,
        ImmutableArray<A2VOutputArtifact> artifacts,
        CancellationToken cancellationToken)
    {
        foreach (A2VOutputArtifact artifact in artifacts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string path = Path.GetFullPath(Path.Combine(stagingDirectory, artifact.Path.Replace('/', Path.DirectorySeparatorChar)));
            string relative = Path.GetRelativePath(stagingDirectory, path);
            if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                throw new A2VPipelineStageException("manifest", "Output artifact path escapes the staging directory.");
            }

            FileInfo file = new(path);
            if (!file.Exists || file.Length != artifact.SizeBytes)
            {
                throw new A2VPipelineStageException("manifest", $"Output artifact '{artifact.Path}' size changed before publication.");
            }

            byte[] bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            if (!string.Equals(Hash(bytes), artifact.Sha256, StringComparison.Ordinal))
            {
                throw new A2VPipelineStageException("manifest", $"Output artifact '{artifact.Path}' checksum changed before publication.");
            }
        }
    }

    private static string GetArtifactRole(string relativePath, string safeName)
    {
        string file = Path.GetFileName(relativePath);
        if (relativePath.StartsWith("config/", StringComparison.Ordinal)) return "effective-configuration";
        if (file == $"{safeName}_market_data.csv") return "canonical-market-data-csv";
        if (file == $"{safeName}_conversion_report.json") return "market-data-conversion-report";
        if (file == $"{safeName}_historical_overview.png") return "historical-overview-chart";
        if (file == $"{safeName}_forecast_detail.png") return "forecast-detail-chart";
        if (file == $"{safeName}_forecast_comparison.csv") return "forecast-comparison";
        if (file == $"{safeName}_forecast_metrics.csv") return "forecast-metrics";
        if (file == $"{safeName}_forecast_replay.json") return "historical-forecast-replay-v4";
        return "unclassified-output";
    }

    private static void AppendCsvRow(StringBuilder csv, params string[] cells)
    {
        for (int index = 0; index < cells.Length; index++)
        {
            if (index > 0) csv.Append(',');
            string value = cells[index] ?? string.Empty;
            if (value.IndexOfAny([',', '"', '\r', '\n']) >= 0)
            {
                csv.Append('"').Append(value.Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"');
            }
            else
            {
                csv.Append(value);
            }
        }

        csv.Append('\n');
    }

    private static string Date(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Decimal(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    private static string Double(double? value) => value?.ToString("R", CultureInfo.InvariantCulture) ?? string.Empty;

    private static string? FormatUtc(DateTimeOffset? value) => value?.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture);

    private static string FormatTrainingWindow(Aetherion.Research.Contracts.TrainingWindowSpecification window) =>
        window.Mode == Aetherion.Research.Contracts.TrainingWindowMode.Expanding
            ? $"Expanding (minimum {window.MinimumObservationCount}; {window.MissingSessionBehavior})"
            : $"Rolling (minimum {window.MinimumObservationCount}; maximum {window.MaximumLookbackTradingSessions}; {window.MissingSessionBehavior})";

    private static bool IsForecastSeries(ForecastReplayChartSeries series) => series.Kind is
        ForecastReplayChartSeriesKind.NaiveForecast or
        ForecastReplayChartSeriesKind.HistoricalDriftForecast or
        ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast;

    private static bool ForecastPointsMatch(ForecastReplayChartData left, ForecastReplayChartData right)
    {
        var leftPoints = left.Series
            .Where(IsForecastSeries)
            .SelectMany(series => series.Points.Select(point => (series.Kind, point.SessionOrdinal, point.SessionDate, point.Value, point.Status)))
            .OrderBy(item => item.Kind)
            .ThenBy(item => item.SessionOrdinal)
            .ToArray();
        var rightPoints = right.Series
            .Where(IsForecastSeries)
            .SelectMany(series => series.Points.Select(point => (series.Kind, point.SessionOrdinal, point.SessionDate, point.Value, point.Status)))
            .OrderBy(item => item.Kind)
            .ThenBy(item => item.SessionOrdinal)
            .ToArray();
        return leftPoints.SequenceEqual(rightPoints);
    }

    private static string Hash(ReadOnlySpan<byte> content) => Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();

    private static Task WriteNewFileAsync(string path, byte[] content, CancellationToken cancellationToken) => WriteNewFileAsync(path, (ReadOnlyMemory<byte>)content, cancellationToken);

    private static async Task WriteNewFileAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        await using FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.WriteThrough);
        await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        JsonSerializerOptions options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }

    private sealed record A2VPipelineContext(
        string ImportId,
        byte[] CanonicalCsvBytes,
        string SourceSha256,
        int SourceObservationCount,
        string? ProviderId,
        string SourceFormatId,
        string SourceFormatVersion,
        string SourceFilename,
        string? SourceIdentifier,
        DateTimeOffset? SourceRetrievedAtUtc,
        string? RetrievalEvidenceDescription,
        byte[]? ConversionReportBytes,
        byte[]? ConversionConfiguration,
        byte[]? EffectiveImportConfiguration,
        byte[]? ImportReference);
}

internal static class A2VOutputNames
{
    public static string SanitizeInstrumentName(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        StringBuilder sanitized = new(Math.Min(value.Length, 64));
        foreach (char character in value.Trim())
        {
            if (sanitized.Length == 64) break;
            sanitized.Append(char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.' ? character : '_');
        }

        string name = sanitized.ToString().Trim('.', '_', '-');
        if (name.Length == 0 || name is "." or "..")
        {
            throw new A2VConfigurationException("Instrument identity cannot be sanitized into a safe output name.");
        }

        string deviceName = name.Split('.')[0];
        if (deviceName.Equals("CON", StringComparison.OrdinalIgnoreCase)
            || deviceName.Equals("PRN", StringComparison.OrdinalIgnoreCase)
            || deviceName.Equals("AUX", StringComparison.OrdinalIgnoreCase)
            || deviceName.Equals("NUL", StringComparison.OrdinalIgnoreCase)
            || deviceName.Length == 4
                && (deviceName.StartsWith("COM", StringComparison.OrdinalIgnoreCase)
                    || deviceName.StartsWith("LPT", StringComparison.OrdinalIgnoreCase))
                && deviceName[3] is >= '1' and <= '9')
        {
            name = $"_{name}";
        }

        return name;
    }
}

internal sealed class A2VPipelineStageException(string stage, string message, Exception? innerException = null)
    : IOException($"Pipeline stage '{stage}' failed: {message}", innerException)
{
    public string Stage { get; } = stage;
}

internal sealed record A2VOutputManifest(
    string SchemaId,
    int SchemaVersion,
    string ExecutionId,
    DateTimeOffset ExecutedAtUtc,
    string InputMode,
    A2VManifestInstrument Instrument,
    A2VManifestSource Source,
    A2VManifestConversion? ConversionReport,
    string CanonicalCsvSha256,
    A2VManifestHistoricalImport HistoricalImport,
    A2VManifestResearchRun HistoricalResearchRun,
    A2VManifestReplay Replay,
    A2VManifestConfigurationChecksums ConfigurationChecksums,
    System.Collections.Immutable.ImmutableArray<A2VManifestModel> Models,
    A2VManifestTrainingWindow TrainingWindow,
    A2VManifestRendering Rendering,
    A2VManifestChartChecksums Charts,
    System.Collections.Immutable.ImmutableArray<A2VOutputArtifact> Artifacts);

internal sealed record A2VManifestInstrument(string InstrumentId, string Symbol, string Exchange, string Currency);
internal sealed record A2VManifestSource(
    string? ProviderId,
    string FormatId,
    string FormatVersion,
    string SourceFilename,
    string Sha256,
    string? SourceIdentifier,
    DateTimeOffset? SourceRetrievedAtUtc,
    string? RetrievalEvidenceDescription,
    string AvailabilityPolicy,
    bool AvailabilityMetadataComplete);
internal sealed record A2VManifestConversion(string FileName, string Sha256, string SchemaId);
internal sealed record A2VManifestHistoricalImport(string ImportId, string Fingerprint);
internal sealed record A2VManifestResearchRun(string RunId, string Fingerprint);
internal sealed record A2VManifestReplay(
    string SchemaId,
    int SchemaVersion,
    string Fingerprint,
    DateOnly Origin,
    System.Collections.Immutable.ImmutableArray<DateOnly> Targets,
    string ResearchMode,
    string PriceBasis,
    string AdjustmentSemantics,
    string CalendarIdentifier,
    string CalendarVersion,
    string? ExchangeTimeZone,
    string EvaluationScope);
internal sealed record A2VManifestConfigurationChecksums(
    string ReplayConfigSha256,
    string? ImportConfigSha256,
    string? ConversionConfigSha256,
    string? ImportReferenceSha256,
    string EffectiveReplayConfigSha256);
internal sealed record A2VManifestModel(string Identifier, string Version);
internal sealed record A2VManifestTrainingWindow(string Mode, int MinimumObservations, int? MaximumLookbackTradingSessions, string MissingSessionBehavior);
internal sealed record A2VManifestRendering(int Width, int Height, int HistoricalOverviewObservations, int ForecastDetailObservations, string RendererVersion, string OperatingSystem, string RuntimeFramework, string RuntimeIdentifier, string FontConfiguration);
internal sealed record A2VManifestChartChecksums(string HistoricalOverviewSha256, string ForecastDetailSha256);