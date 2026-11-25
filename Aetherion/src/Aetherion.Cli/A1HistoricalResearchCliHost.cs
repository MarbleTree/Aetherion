using System.Collections.Immutable;
using System.Globalization;
using Aetherion.Application.Research.Historical;

public static class A1HistoricalResearchCliHost
{
    public static Task<int> RunAsync(string[] args, TextWriter output, CancellationToken cancellationToken) =>
        RunAsync(args, output, cancellationToken, null);

    internal static async Task<int> RunAsync(
        string[] args,
        TextWriter output,
        CancellationToken cancellationToken,
        A2VResearchPipelineOrchestrator? pipelineOrchestrator)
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
                case "replay":
                {
                    EnsureOptions(options, ["--config"]);
                    A2VReplayConfiguration configuration = await A2VConfigurationLoader
                        .LoadReplayAsync(Require(options, "--config"), cancellationToken)
                        .ConfigureAwait(false);
                    A2VReplayPackageResult result = await (pipelineOrchestrator ?? new A2VResearchPipelineOrchestrator())
                        .ExecuteAsync(configuration, cancellationToken)
                        .ConfigureAwait(false);
                    await WriteReplaySummaryAsync(output, result).ConfigureAwait(false);
                    return 0;
                }
                case "run":
                {
                    EnsureOptions(options, ["--config"]);
                    HistoricalResearchRunOutcome outcome = await new HistoricalResearchRunWorkflow()
                        .RunAsync(Require(options, "--config"), cancellationToken)
                        .ConfigureAwait(false);
                    await output.WriteLineAsync($"Historical research run completed: {outcome.RunId}").ConfigureAwait(false);
                    await WriteReportAsync(output, outcome.Execution.Report).ConfigureAwait(false);
                    return 0;
                }
                case "inspect":
                {
                    EnsureOptions(options, ["--run", "--store", "--historical-data-store"]);
                    HistoricalResearchStoredRun run = await new HistoricalResearchArtifactStore(
                        FullPath(Require(options, "--store")),
                        FullPath(Require(options, "--historical-data-store")))
                        .GetAsync(Require(options, "--run"), cancellationToken)
                        .ConfigureAwait(false);
                    await output.WriteLineAsync($"Historical research run: {run.Manifest.RunId}").ConfigureAwait(false);
                    await WriteReportAsync(output, run.Report).ConfigureAwait(false);
                    await output.WriteLineAsync($"Forecast ledger rows: {run.ForecastLedger.Length}; evaluation ledger rows: {run.EvaluationLedger.Length}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Execution manifest import ID: {run.Manifest.HistoricalImportId}; executed at {run.Manifest.ExecutedAtUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)}").ConfigureAwait(false);
                    return 0;
                }
                case "list":
                {
                    EnsureOptions(options, ["--store", "--historical-data-store"]);
                    ImmutableArray<HistoricalResearchRunSummary> runs = await new HistoricalResearchArtifactStore(
                        FullPath(Require(options, "--store")),
                        FullPath(Require(options, "--historical-data-store")))
                        .ListAsync(cancellationToken)
                        .ConfigureAwait(false);
                    await output.WriteLineAsync($"Historical research runs: {runs.Length}").ConfigureAwait(false);
                    foreach (HistoricalResearchRunSummary run in runs)
                    {
                        await output.WriteLineAsync(
                            $"{run.RunId} mode={run.ResearchMode} instrument={run.Symbol} import={run.HistoricalImportId} evaluation={run.EvaluationStartSession:yyyy-MM-dd}..{run.EvaluationEndSession:yyyy-MM-dd} fingerprint={run.ResearchFingerprint}")
                            .ConfigureAwait(false);
                    }

                    return 0;
                }
                case "export":
                {
                    EnsureOptions(options, ["--run", "--store", "--historical-data-store", "--output"], "--overwrite");
                    HistoricalResearchArtifactStore store = new(
                        FullPath(Require(options, "--store")),
                        FullPath(Require(options, "--historical-data-store")));
                    HistoricalResearchStoredRun run = await store.GetAsync(Require(options, "--run"), cancellationToken).ConfigureAwait(false);
                    string path = FullPath(Require(options, "--output"));
                    await PublishExportAsync(path, HistoricalResearchArtifactStore.Export(run), options.ContainsKey("--overwrite"), cancellationToken).ConfigureAwait(false);
                    await output.WriteLineAsync($"Historical research export written: {path}").ConfigureAwait(false);
                    return 0;
                }
                default:
                    throw new HistoricalResearchCliArgumentException($"Unknown historical research command '{args[0]}'.");
            }
        }
        catch (OperationCanceledException exception) when (cancellationToken.IsCancellationRequested)
        {
            await output.WriteLineAsync($"Historical research operation canceled. {FormatPipelineFailure(exception)}").ConfigureAwait(false);
            return 130;
        }
        catch (HistoricalResearchCliArgumentException exception)
        {
            await output.WriteLineAsync($"Invalid historical research arguments: {exception.Message}").ConfigureAwait(false);
            await WriteHelpAsync(output).ConfigureAwait(false);
            return 2;
        }
        catch (HistoricalResearchConfigurationException exception)
        {
            await output.WriteLineAsync($"Invalid historical research configuration: {exception.Message}").ConfigureAwait(false);
            return 2;
        }
        catch (A2VConfigurationException exception)
        {
            await output.WriteLineAsync($"Invalid A2-V replay configuration: {exception.Message}").ConfigureAwait(false);
            return 2;
        }
        catch (A2VConversionException exception)
        {
            await output.WriteLineAsync($"Provider conversion failed: {exception.Message}").ConfigureAwait(false);
            return 3;
        }
        catch (A2VPipelineStageException exception)
        {
            await output.WriteLineAsync(FormatPipelineFailure(exception)).ConfigureAwait(false);
            return exception.Stage is "input" or "conversion" or "consistency" or "import" or "admission" or "replay" ? 3 : 4;
        }
        catch (Exception exception) when (exception is HistoricalResearchAdmissionException
            or HistoricalResearchArtifactStoreException
            or HistoricalResearchArtifactSchemaException
            or CorruptHistoricalResearchArtifactException)
        {
            await output.WriteLineAsync($"Historical research error: {exception.Message}").ConfigureAwait(false);
            return 4;
        }

        catch (IOException exception)
        {
            await output.WriteLineAsync($"Historical research I/O error: {FormatPipelineFailure(exception)}").ConfigureAwait(false);
            return 4;
        }
        catch (NotSupportedException exception)
        {
            await output.WriteLineAsync($"Unsupported historical research configuration: {exception.Message}").ConfigureAwait(false);
            return 2;
        }
        catch (UnauthorizedAccessException exception)
        {
            await output.WriteLineAsync($"Historical research access error: {exception.Message}").ConfigureAwait(false);
            return 4;
        }
        catch (ArgumentException exception)
        {
            await output.WriteLineAsync($"Invalid historical research input: {exception.Message}").ConfigureAwait(false);
            return 2;
        }
    }

    private static string FormatPipelineFailure(Exception exception)
    {
        string message = exception.Message;
        return exception.Data["A2V.StagingCleanupFailure"] is string cleanupFailure
            ? $"{message} Staging cleanup also failed: {cleanupFailure}"
            : message;
    }

    private static async Task WriteReplaySummaryAsync(TextWriter output, A2VReplayPackageResult result)
    {
        await output.WriteLineAsync("Integrated historical replay package generated.").ConfigureAwait(false);
        await output.WriteLineAsync($"Instrument: {result.Symbol} ({result.InstrumentIdentifier})").ConfigureAwait(false);
        await output.WriteLineAsync($"Input mode: {result.InputMode}{(result.ProviderId is null ? string.Empty : $"; provider={result.ProviderId}")}").ConfigureAwait(false);
        await output.WriteLineAsync($"Observations: source={result.SourceObservationCount}; admitted={result.AdmittedObservationCount}; range={result.FirstAdmittedSession:yyyy-MM-dd}..{result.LastAdmittedSession:yyyy-MM-dd}").ConfigureAwait(false);
        await output.WriteLineAsync($"Forecast origin: {result.ForecastOrigin:yyyy-MM-dd}").ConfigureAwait(false);
        await output.WriteLineAsync($"Target dates: {string.Join(", ", result.TargetDates.Select(date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)))}").ConfigureAwait(false);
        await output.WriteLineAsync($"Research mode: {result.ResearchMode}; training: {result.TrainingWindowPolicy}").ConfigureAwait(false);
        if (result.ResearchMode == Aetherion.Application.Research.Historical.HistoricalResearchMode.Retrospective)
        {
            await output.WriteLineAsync("WARNING: Retrospective research; historical availability is not verified point-in-time.").ConfigureAwait(false);
        }

        await output.WriteLineAsync($"Historical import: {result.HistoricalImportId}").ConfigureAwait(false);
        await output.WriteLineAsync($"Historical research run: {result.HistoricalResearchRunId}").ConfigureAwait(false);
        await output.WriteLineAsync($"Prediction counts: successful={result.SuccessfulForecastCount}; failed={result.FailedForecastCount}; total={result.TotalForecastCount}").ConfigureAwait(false);
        await output.WriteLineAsync($"Actual outcomes: available={result.AvailableOutcomeCount}/5").ConfigureAwait(false);
        if (result.TotalForecastCount > 0 && result.SuccessfulForecastCount == 0)
        {
            await output.WriteLineAsync("FORECASTS UNAVAILABLE: no model produced a prediction; this package contains diagnostic results, not a successful forecast.").ConfigureAwait(false);
            if (result.PrimaryTrainingRejectionDiagnostic is { } diagnostic)
            {
                await output.WriteLineAsync($"Primary training rejection: {diagnostic.Code}: {diagnostic.Message}").ConfigureAwait(false);
            }
        }

        await output.WriteLineAsync($"Output directory: {result.OutputDirectory}").ConfigureAwait(false);
        await output.WriteLineAsync($"Historical overview PNG: {result.OverviewPngPath}").ConfigureAwait(false);
        await output.WriteLineAsync($"Forecast detail PNG: {result.DetailPngPath}").ConfigureAwait(false);
        await output.WriteLineAsync($"Manifest: {result.ManifestPath} (SHA-256 {result.ManifestSha256})").ConfigureAwait(false);
    }

    private static async Task WriteReportAsync(TextWriter output, HistoricalResearchReport report)
    {
        HistoricalResearchExperimentSummary experiment = report.Experiment;
        await output.WriteLineAsync($"RESEARCH MODE: {experiment.ResearchMode.ToString().ToUpperInvariant()}").ConfigureAwait(false);
        await output.WriteLineAsync($"Instrument: {report.Dataset.Symbol} ({report.Dataset.InstrumentIdentifier}); import={report.Dataset.HistoricalImportId}").ConfigureAwait(false);
        await output.WriteLineAsync($"Source retrieval time: {(report.Dataset.SourceRetrievedAtUtc?.ToString("O", CultureInfo.InvariantCulture) ?? "UNKNOWN")}").ConfigureAwait(false);
        await output.WriteLineAsync($"Research fingerprint: {report.ResearchFingerprint}").ConfigureAwait(false);
        await output.WriteLineAsync($"Readiness: {report.Dataset.ReadinessStatus}; availability metadata complete={report.Dataset.AvailabilityMetadataComplete}; independent historical verification={report.Dataset.HistoricalEvidenceIndependentlyVerified}").ConfigureAwait(false);
        await output.WriteLineAsync($"Cutoff enforcement performed={experiment.CutoffEnforcementPerformed}; availability metadata supplied={experiment.AvailabilityMetadataSupplied}; evaluation as-of policy={experiment.EvaluationAsOfPolicy}").ConfigureAwait(false);
        await output.WriteLineAsync($"Evaluation targets: {experiment.EvaluationStartSession:yyyy-MM-dd}..{experiment.EvaluationEndSession:yyyy-MM-dd}; horizons={string.Join(',', experiment.Horizons)}").ConfigureAwait(false);
        await output.WriteLineAsync("Model coverage and metrics:").ConfigureAwait(false);
        foreach (HistoricalResearchModelHorizonResult result in report.ModelResults)
        {
            await output.WriteLineAsync(
                $"  {result.ModelIdentifier} v{result.ModelVersion} h={result.HorizonTradingSessions}: eligible={result.EligibleOriginCount}, attempted={result.ForecastAttemptCount}, success={result.SuccessfulForecastCount}, scoreable={result.ScoreableForecastCount}, missingOutcome={result.MissingOutcomeCount}, modelFailure={result.ModelFailureCount}, otherFailure={result.OtherForecastFailureCount}")
                .ConfigureAwait(false);
            foreach (HistoricalResearchMetric metric in result.Metrics)
            {
                string value = metric.Value.HasValue
                    ? metric.Value.Value.ToString("R", CultureInfo.InvariantCulture)
                    : metric.ExactPriceValue?.ToString(CultureInfo.InvariantCulture) ?? "undefined";
                await output.WriteLineAsync($"    {metric.Metric}: {metric.Status} {value}").ConfigureAwait(false);
            }
        }

        await output.WriteLineAsync("Matched three-model cohort (same origins and targets):").ConfigureAwait(false);
        foreach (HistoricalResearchMatchedCohortResult cohort in report.MatchedCohorts)
        {
            await output.WriteLineAsync($"  h={cohort.HorizonTradingSessions}: common={cohort.CommonScoreableOriginTargetCount}{(cohort.ComparisonStatus is null ? string.Empty : $"; {cohort.ComparisonStatus}")}").ConfigureAwait(false);
            foreach (HistoricalResearchMatchedModelResult model in cohort.Models)
            {
                await output.WriteLineAsync($"    {model.ModelIdentifier}: matched MAE={Format(model.MeanAbsoluteError)}, RMSE={Format(model.RootMeanSquaredError)}, directional accuracy={Format(model.DirectionalAccuracy)}, relative MAE vs naive={Format(model.RelativeMaeVsNaive)}").ConfigureAwait(false);
            }
        }

        await output.WriteLineAsync("Methodological limitations:").ConfigureAwait(false);
        foreach (string limitation in report.MethodologicalLimitations)
        {
            await output.WriteLineAsync($"  - {limitation}").ConfigureAwait(false);
        }

        await output.WriteLineAsync("Forecast accuracy is not a trading recommendation or evidence of investment profitability.").ConfigureAwait(false);
    }

    private static string Format(HistoricalResearchMetric metric) => metric.Value.HasValue
        ? $"{metric.Status} {metric.Value.Value.ToString("R", CultureInfo.InvariantCulture)}"
        : $"{metric.Status} (undefined)";

    private static async Task PublishExportAsync(string path, byte[] content, bool overwrite, CancellationToken cancellationToken)
    {
        string? directory = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory))
        {
            throw new HistoricalResearchCliArgumentException("Export output path must include a directory.");
        }

        Directory.CreateDirectory(directory);
        if (!overwrite && (File.Exists(path) || Directory.Exists(path)))
        {
            throw new IOException("Export destination already exists; pass --overwrite to replace it.");
        }

        string temporary = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllBytesAsync(temporary, content, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, path, overwrite);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    private static Dictionary<string, string?> ParseOptions(string[] args)
    {
        Dictionary<string, string?> options = new(StringComparer.Ordinal);
        for (int index = 0; index < args.Length; index++)
        {
            string key = args[index];
            if (!key.StartsWith("--", StringComparison.Ordinal) || !options.TryAdd(key, null))
            {
                throw new HistoricalResearchCliArgumentException($"Unexpected or duplicate option '{key}'.");
            }

            if (key == "--overwrite")
            {
                continue;
            }

            if (++index >= args.Length || args[index].StartsWith("--", StringComparison.Ordinal))
            {
                throw new HistoricalResearchCliArgumentException($"Option '{key}' requires a value.");
            }

            options[key] = args[index];
        }

        return options;
    }

    private static void EnsureOptions(Dictionary<string, string?> options, string[] required, params string[] optional)
    {
        HashSet<string> allowed = new(required, StringComparer.Ordinal);
        allowed.UnionWith(optional);
        string? unexpected = options.Keys.FirstOrDefault(key => !allowed.Contains(key));
        if (unexpected is not null)
        {
            throw new HistoricalResearchCliArgumentException($"Unsupported option '{unexpected}'.");
        }

        string? missing = required.FirstOrDefault(key => !options.ContainsKey(key));
        if (missing is not null)
        {
            throw new HistoricalResearchCliArgumentException($"Required option '{missing}' is missing.");
        }
    }

    private static string Require(IReadOnlyDictionary<string, string?> options, string key) =>
        options.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new HistoricalResearchCliArgumentException($"Option '{key}' requires a nonempty value.");

    private static string FullPath(string path) => Path.GetFullPath(path);

    private static bool IsHelp(string value) => value is "--help" or "-h" or "help";

    private static Task WriteHelpAsync(TextWriter output) => output.WriteLineAsync(
        """
        Aetherion historical research commands

        Usage:
          aetherion a1 historical replay --config <file>
          aetherion a1 historical run --config <file>
          aetherion a1 historical inspect --run <id> --store <directory> --historical-data-store <directory>
          aetherion a1 historical list --store <directory> --historical-data-store <directory>
          aetherion a1 historical export --run <id> --store <directory> --historical-data-store <directory> --output <path> [--overwrite]

        Historical research uses verified local imports; strict point-in-time and retrospective modes are distinct.
        Replay produces both chart views, numerical exports, and a checksummed manifest from one verified replay.
        """);

    private sealed class HistoricalResearchCliArgumentException(string message) : Exception(message);
}
