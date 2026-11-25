using System.Collections.Immutable;
using Aetherion.Application.HistoricalData;
using Aetherion.MarketData.Historical;

public static class A1HistoricalDataCliHost
{
    public static async Task<int> RunAsync(string[] args, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        if (args.Length == 0 || args.Any(IsHelp))
        {
            await WriteHelpAsync(output).ConfigureAwait(false);
            return 0;
        }

        try
        {
            Dictionary<string, string?> options = ParseOptions(args[1..]);
            switch (args[0].ToLowerInvariant())
            {
                case "convert":
                {
                    EnsureOptions(options, ["--config"]);
                    A2VConversionCommandResult conversion = await new A2VConversionCliService()
                        .ConvertAsync(Require(options, "--config"), cancellationToken)
                        .ConfigureAwait(false);
                    await output.WriteLineAsync("Offline market-data conversion completed.").ConfigureAwait(false);
                    await output.WriteLineAsync($"Provider/format: {conversion.ProviderId}/{conversion.FormatId}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Source observations: {conversion.SourceObservationCount}; admitted: {conversion.AdmittedObservationCount}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Source SHA-256: {conversion.SourceSha256}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Canonical CSV: {conversion.CsvPath} ({conversion.CsvSha256})").ConfigureAwait(false);
                    await output.WriteLineAsync($"Conversion report: {conversion.ReportPath}").ConfigureAwait(false);
                    return 0;
                }
                case "import":
                {
                    EnsureOptions(options, ["--config"]);
                    HistoricalDatasetImportOutcome outcome = await new HistoricalDatasetImportWorkflow()
                        .ImportAsync(Require(options, "--config"), cancellationToken)
                        .ConfigureAwait(false);
                    HistoricalDatasetStoredImport stored = outcome.StoredImport;
                    HistoricalDataQualityReport quality = stored.Result.QualityReport;
                    await output.WriteLineAsync($"Historical data import: {stored.ImportId}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Import result: {(stored.Result.Succeeded ? "succeeded" : "rejected")}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Dataset: {stored.Result.Specification.DatasetIdentifier}").ConfigureAwait(false);
                    await WriteReadinessSummaryAsync(output, stored.Result.ReadinessAssessment).ConfigureAwait(false);
                    await output.WriteLineAsync($"Source SHA-256: {stored.Result.SourceSha256}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Research fingerprint: {stored.Result.ResearchFingerprint.Value}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Rows: accepted={quality.AcceptedRows} rejected={quality.RejectedRows} total={quality.TotalInputRows}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Quality: warnings={quality.WarningCount} errors={quality.ErrorCount} missingSessions={quality.MissingTradingSessions}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Artifacts: historical-data/imports/{stored.ImportId}").ConfigureAwait(false);
                    return stored.Result.Succeeded ? 0 : 1;
                }
                case "inspect":
                {
                    EnsureOptions(options, ["--import-id", "--store"]);
                    HistoricalDatasetStoredImport stored = await new HistoricalDatasetArtifactStore(FullPath(Require(options, "--store")))
                        .GetAsync(Require(options, "--import-id"), cancellationToken)
                        .ConfigureAwait(false);
                    await WriteInspectionAsync(output, stored).ConfigureAwait(false);
                    return stored.Result.Succeeded ? 0 : 1;
                }
                case "list":
                {
                    EnsureOptions(options, ["--store"]);
                    ImmutableArray<HistoricalDatasetStoredImport> imports = await new HistoricalDatasetArtifactStore(FullPath(Require(options, "--store")))
                        .ListAsync(cancellationToken)
                        .ConfigureAwait(false);
                    await output.WriteLineAsync($"Historical data imports: {imports.Length}").ConfigureAwait(false);
                    foreach (HistoricalDatasetStoredImport item in imports)
                    {
                        await output.WriteLineAsync(
                            $"{item.ImportId}  {item.Result.Specification.DatasetIdentifier}  {item.Result.ReadinessAssessment.Status}  {item.Result.Specification.Instrument.InstrumentId}  rows={item.Result.QualityReport.AcceptedRows}/{item.Result.QualityReport.TotalInputRows}  {item.Result.ResearchFingerprint.Value}")
                            .ConfigureAwait(false);
                    }

                    return 0;
                }
                case "export":
                {
                    EnsureOptions(options, ["--import-id", "--store", "--output"], "--overwrite");
                    await new HistoricalDatasetArtifactStore(FullPath(Require(options, "--store")))
                        .ExportNormalizedAsync(
                            Require(options, "--import-id"),
                            FullPath(Require(options, "--output")),
                            options.ContainsKey("--overwrite"),
                            cancellationToken)
                        .ConfigureAwait(false);
                    await output.WriteLineAsync($"Normalized dataset exported: {FullPath(Require(options, "--output"))}").ConfigureAwait(false);
                    return 0;
                }
                default:
                    throw new A1HistoricalDataCliArgumentException($"Unknown A1 data command '{args[0]}'.");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await output.WriteLineAsync("A1 historical-data operation canceled.").ConfigureAwait(false);
            return 130;
        }
        catch (HistoricalImportConfigurationException exception)
        {
            await output.WriteLineAsync($"Invalid historical-import configuration: {exception.Message}").ConfigureAwait(false);
            return 2;
        }
        catch (A2VConfigurationException exception)
        {
            await output.WriteLineAsync($"Invalid A2-V conversion configuration: {exception.Message}").ConfigureAwait(false);
            return 2;
        }
        catch (A2VConversionException exception)
        {
            await output.WriteLineAsync($"Market-data conversion failed: {exception.Message}").ConfigureAwait(false);
            return 3;
        }
        catch (HistoricalDatasetArtifactStoreException exception)
        {
            await output.WriteLineAsync($"Historical-data artifact error: {exception.Message}").ConfigureAwait(false);
            return 4;
        }
        catch (A1HistoricalDataCliArgumentException exception)
        {
            await output.WriteLineAsync($"Invalid A1 data arguments: {exception.Message}").ConfigureAwait(false);
            await WriteHelpAsync(output).ConfigureAwait(false);
            return 2;
        }
        catch (ArgumentException exception)
        {
            await output.WriteLineAsync($"Invalid historical-data input: {exception.Message}").ConfigureAwait(false);
            return 2;
        }
        catch (NotSupportedException exception)
        {
            await output.WriteLineAsync($"Unsupported historical-data policy: {exception.Message}").ConfigureAwait(false);
            return 2;
        }
        catch (IOException exception)
        {
            await output.WriteLineAsync($"Historical-data I/O error: {exception.Message}").ConfigureAwait(false);
            return 4;
        }
        catch (UnauthorizedAccessException exception)
        {
            await output.WriteLineAsync($"Historical-data access error: {exception.Message}").ConfigureAwait(false);
            return 4;
        }
    }

    private static async Task WriteInspectionAsync(TextWriter output, HistoricalDatasetStoredImport stored)
    {
        HistoricalDatasetImportResult result = stored.Result;
        HistoricalDatasetImportSpecification specification = result.Specification;
        HistoricalDataQualityReport quality = result.QualityReport;
        HistoricalResearchReadinessAssessment readiness = result.ReadinessAssessment;
        await output.WriteLineAsync($"Import ID: {stored.ImportId}").ConfigureAwait(false);
        await output.WriteLineAsync($"Imported UTC: {stored.ImportedAtUtc:O}").ConfigureAwait(false);
        await output.WriteLineAsync($"Dataset: {specification.DatasetIdentifier}").ConfigureAwait(false);
        await output.WriteLineAsync($"Instrument: {specification.Instrument.InstrumentId} ({specification.Instrument.Symbol}) {specification.Instrument.Exchange}/{specification.Instrument.Currency}").ConfigureAwait(false);
        await output.WriteLineAsync($"Source: {specification.SourceIdentifier ?? "unknown"} format={specification.SourceFormat}/{specification.SourceFormatVersion} file={specification.SourceFilename}").ConfigureAwait(false);
        await output.WriteLineAsync($"Source retrieval UTC: {(specification.SourceRetrievedAtUtc?.ToString("O") ?? "unknown")}; historical availability: {specification.AvailabilityPolicy}").ConfigureAwait(false);
        await output.WriteLineAsync($"Adjustment: {specification.PriceAdjustmentPolicy}; volume adjustment: {specification.VolumeAdjustmentPolicy}; methodology={specification.ProviderAdjustmentMethodology ?? "unknown"}").ConfigureAwait(false);
        await output.WriteLineAsync($"Calendar: {specification.CalendarIdentifier}/{specification.CalendarVersion}; exceptional closures={specification.ExceptionalCalendarClosures.Length}").ConfigureAwait(false);
        await output.WriteLineAsync($"Source SHA-256: {result.SourceSha256}").ConfigureAwait(false);
        await output.WriteLineAsync($"Research fingerprint: {result.ResearchFingerprint.Value}").ConfigureAwait(false);
        await output.WriteLineAsync($"Normalization algorithm: {stored.NormalizationAlgorithmId}").ConfigureAwait(false);
        foreach (HistoricalArtifactChecksum checksum in stored.ArtifactChecksums)
        {
            await output.WriteLineAsync($"Artifact SHA-256 ({checksum.Name}): {checksum.Sha256}").ConfigureAwait(false);
        }

        await output.WriteLineAsync($"Rows: total={quality.TotalInputRows}, accepted={quality.AcceptedRows}, rejected={quality.RejectedRows}, duplicates={quality.DuplicateSessionRows}").ConfigureAwait(false);
        await output.WriteLineAsync($"Sessions: missing={quality.MissingTradingSessions}, nontrading={quality.NonTradingDates}, range={quality.EarliestSession:yyyy-MM-dd}..{quality.LatestSession:yyyy-MM-dd}").ConfigureAwait(false);
        await output.WriteLineAsync($"Prices/provenance: invalidPrices={quality.InvalidPrices}, invalidOHLC={quality.InvalidOhlcRelationships}, invalidVolume={quality.InvalidVolumes}, missingAdjustedClose={quality.MissingAdjustedCloseValues}, unknownAvailability={quality.UnknownAvailabilityRows}, providerRevisions={quality.ProviderRevisionRows}/{quality.AcceptedRows}").ConfigureAwait(false);
        await output.WriteLineAsync($"Quality: warnings={quality.WarningCount}, errors={quality.ErrorCount}").ConfigureAwait(false);
        await WriteReadinessSummaryAsync(output, readiness).ConfigureAwait(false);
        foreach (string reason in readiness.Reasons)
        {
            await output.WriteLineAsync($"Readiness reason: {reason}").ConfigureAwait(false);
        }

        foreach (Aetherion.MarketData.Validation.MarketDataDiagnostic diagnostic in quality.Diagnostics)
        {
            string location = diagnostic.SessionDate?.ToString("yyyy-MM-dd") ?? "unknown session";
            if (diagnostic.RowNumber.HasValue)
            {
                location += $" row {diagnostic.RowNumber.Value}";
            }

            await output.WriteLineAsync($"{diagnostic.Severity} {diagnostic.Code} ({location}): {diagnostic.Message}").ConfigureAwait(false);
        }
    }

    private static async Task WriteReadinessSummaryAsync(TextWriter output, HistoricalResearchReadinessAssessment readiness)
    {
        await output.WriteLineAsync($"Data quality and readiness: {readiness.Status}").ConfigureAwait(false);
        await output.WriteLineAsync($"Research compatibility: retrospective={readiness.RetrospectiveResearchCompatible}; forecastInput={readiness.ForecastingCompatible}").ConfigureAwait(false);
        await output.WriteLineAsync($"Evidence: availabilityMetadataComplete={readiness.AvailabilityMetadataComplete}; revisionMetadataComplete={readiness.RevisionMetadataComplete}; historicalEvidenceIndependentlyVerified={readiness.HistoricalEvidenceIndependentlyVerified}").ConfigureAwait(false);
    }

    private static Dictionary<string, string?> ParseOptions(string[] args)
    {
        Dictionary<string, string?> options = new(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < args.Length; index++)
        {
            string name = args[index];
            if (!name.StartsWith("--", StringComparison.Ordinal) || !options.TryAdd(name, null))
            {
                throw new A1HistoricalDataCliArgumentException($"Unexpected or repeated option '{name}'.");
            }

            if (name == "--overwrite")
            {
                continue;
            }

            if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new A1HistoricalDataCliArgumentException($"Option '{name}' requires a value.");
            }

            options[name] = args[++index];
        }

        return options;
    }

    private static void EnsureOptions(IReadOnlyDictionary<string, string?> options, string[] required, params string[] optional)
    {
        HashSet<string> allowed = new(required, StringComparer.OrdinalIgnoreCase);
        allowed.UnionWith(optional);
        if (options.Keys.Any(key => !allowed.Contains(key)))
        {
            throw new A1HistoricalDataCliArgumentException("One or more options are not valid for this command.");
        }

        foreach (string key in required)
        {
            if (!options.ContainsKey(key))
            {
                throw new A1HistoricalDataCliArgumentException($"Option '{key}' is required.");
            }
        }
    }

    private static string Require(IReadOnlyDictionary<string, string?> options, string key) =>
        options.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new A1HistoricalDataCliArgumentException($"Option '{key}' requires a nonempty value.");

    private static string FullPath(string value) => Path.GetFullPath(value);

    private static bool IsHelp(string value) => value is "--help" or "-h" or "help";

    private static Task WriteHelpAsync(TextWriter output) => output.WriteLineAsync(
        """
        Aetherion A1 historical-data commands

        Usage:
          aetherion a1 data convert --config <file>
          aetherion a1 data import --config <file>
          aetherion a1 data inspect --import-id <id> --store <directory>
          aetherion a1 data list --store <directory>
          aetherion a1 data export --import-id <id> --store <directory> --output <path> [--overwrite]

        Conversion accepts bounded local provider files only; no network access is performed.
        Imports use local UTF-8 CSV files only. Retrieval timestamps are not historical availability evidence.
        Export writes the verified normalized dataset; it does not run forecasts.
        """);

    private sealed class A1HistoricalDataCliArgumentException(string message) : Exception(message);
}
