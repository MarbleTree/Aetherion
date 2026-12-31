using Aetherion.Application;
using Aetherion.Application.Contracts;
using Aetherion.Application.Research;
using Aetherion.Application.Storage;
using Aetherion.Domain.Entities;
using Aetherion.Domain.Research;
using Aetherion.Research;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;

using CancellationTokenSource cancellationSource = new();
ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellationSource.Cancel();
};
Console.CancelKeyPress += cancelHandler;
try
{
    return await AetherionCliHost.RunAsync(args, Console.Out, cancellationSource.Token);
}
finally
{
    Console.CancelKeyPress -= cancelHandler;
}

public static class AetherionCliHost
{
    public static async Task<int> RunAsync(string[] args, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);

        if (args.Length == 1 && IsHelpArgument(args[0]))
        {
            await WriteHelpAsync(output).ConfigureAwait(false);
            return 0;
        }

        if (args.Length > 0 && string.Equals(args[0], "a1", StringComparison.OrdinalIgnoreCase))
        {
            return await A1ResearchCliHost.RunAsync(args[1..], output, cancellationToken).ConfigureAwait(false);
        }

        if (args.Length > 0 && string.Equals(args[0], "scientific", StringComparison.OrdinalIgnoreCase))
        {
            return await ScientificAnalysisCliHost.RunAsync(args[1..], output, cancellationToken).ConfigureAwait(false);
        }

        if (args.Length > 0 && string.Equals(args[0], "research", StringComparison.OrdinalIgnoreCase))
        {
            return await RunResearchCommandAsync(args[1..], output, cancellationToken).ConfigureAwait(false);
        }

        bool runRequested = args.Length == 0
            || (args.Length == 1 && string.Equals(args[0], "run", StringComparison.OrdinalIgnoreCase));
        if (!runRequested)
        {
            string message = args.Length > 0 && !string.Equals(args[0], "run", StringComparison.OrdinalIgnoreCase)
                ? $"Unknown command '{args[0]}'."
                : "Unsupported arguments. Use --help for usage.";
            await output.WriteLineAsync(message).ConfigureAwait(false);
            await WriteHelpAsync(output).ConfigureAwait(false);
            return 1;
        }

        try
        {
            var runner = new ResearchExperimentRunner();
            var applicationService = new AetherionApplicationService(runner);
            var instrument = new Instrument("SPY.US", "SPY", "NYSEARCA", "USD");
            var bars = new[]
            {
                new MarketBar(instrument, new DateOnly(2026, 1, 5), 600m, 606m, 598m, 604m, 604m, 79_412_321),
                new MarketBar(instrument, new DateOnly(2026, 1, 6), 604m, 607m, 602m, 606m, 606m, 72_110_002),
            };

            var command = new RunResearchExperimentCommand(
                new ResearchExperimentRequest(
                    "a0-foundation-smoke",
                    instrument,
                    bars,
                    new[] { new ForecastHorizon(1), new ForecastHorizon(2), new ForecastHorizon(5) }));

            RunResearchExperimentResult result = await applicationService
                .RunExperimentAsync(command, cancellationToken)
                .ConfigureAwait(false);

            await output.WriteLineAsync("Aetherion A0.0 baseline scaffold completed; this is not a validated forecasting model.").ConfigureAwait(false);
            await output.WriteLineAsync($"Experiment: {result.ExperimentResult.ExperimentName}").ConfigureAwait(false);
            await output.WriteLineAsync($"Origin date: {result.ExperimentResult.OriginDate:yyyy-MM-dd}").ConfigureAwait(false);
            await output.WriteLineAsync($"Forecast count: {result.ExperimentResult.Forecasts.Count}").ConfigureAwait(false);
            await output.WriteLineAsync("Use --help to view available commands.").ConfigureAwait(false);

            return 0;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await output.WriteLineAsync("Operation canceled.").ConfigureAwait(false);
            return 130;
        }
    }

    private static async Task<int> RunResearchCommandAsync(string[] args, TextWriter output, CancellationToken cancellationToken)
    {
        if (args.Length == 0 || args.Any(IsHelpArgument))
        {
            await WriteResearchHelpAsync(output).ConfigureAwait(false);
            return 0;
        }

        string subcommand = args[0].ToLowerInvariant();
        try
        {
            Dictionary<string, string?> options = ParseOptions(args[1..]);
            switch (subcommand)
            {
                case "run":
                {
                    EnsureOptions(options, ["--config"]);
                    string configurationPath = RequireValue(options, "--config");
                    ResearchRunOutcome outcome = await new ResearchRunWorkflow()
                        .RunAsync(configurationPath, cancellationToken)
                        .ConfigureAwait(false);
                    await output.WriteLineAsync("Research scaffold execution completed.").ConfigureAwait(false);
                    await output.WriteLineAsync($"Execution ID: {outcome.ExecutionRecord.ExecutionId}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Status: {outcome.ExecutionRecord.Status}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Specification fingerprint: {outcome.ExecutionRecord.SpecificationFingerprint.Value}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Snapshot fingerprint: {outcome.ExecutionRecord.Manifest.SnapshotContentFingerprint.Value}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Result artifact: {outcome.ResultArtifact.ArtifactReference}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Forecast rows: {outcome.ResultArtifact.Forecasts.Length}").ConfigureAwait(false);
                    return 0;
                }
                case "inspect":
                {
                    EnsureOptions(options, ["--execution", "--store"]);
                    ExperimentExecutionId executionId = ParseExecutionId(RequireValue(options, "--execution"));
                    string storeDirectory = ResolveStoreDirectory(RequireValue(options, "--store"));
                    ExperimentExecutionRecord record = await new JsonFileExperimentExecutionStore(storeDirectory)
                        .GetAsync(executionId, cancellationToken)
                        .ConfigureAwait(false);
                    await WriteExecutionAsync(output, record).ConfigureAwait(false);
                    return 0;
                }
                case "list":
                {
                    EnsureOptions(options, ["--specification", "--store"]);
                    ExperimentSpecificationFingerprint fingerprint;
                    try
                    {
                        fingerprint = new ExperimentSpecificationFingerprint(RequireValue(options, "--specification"));
                    }
                    catch (ArgumentException exception)
                    {
                        throw new ResearchCliArgumentException("--specification must be a version 1 SHA-256 fingerprint.", exception);
                    }

                    string storeDirectory = ResolveStoreDirectory(RequireValue(options, "--store"));
                    IReadOnlyList<ExperimentExecutionRecord> records = await new JsonFileExperimentExecutionStore(storeDirectory)
                        .ListBySpecificationFingerprintAsync(fingerprint, cancellationToken)
                        .ConfigureAwait(false);
                    await output.WriteLineAsync($"Executions: {records.Count}").ConfigureAwait(false);
                    foreach (ExperimentExecutionRecord record in records)
                    {
                        await output.WriteLineAsync(
                            $"{record.ExecutionId}  {record.Status}  started={FormatTimestamp(record.StartedAtUtc)}  completed={FormatTimestamp(record.CompletedAtUtc)}  revision={record.Revision}")
                            .ConfigureAwait(false);
                    }

                    return 0;
                }
                case "export":
                {
                    EnsureOptions(options, ["--execution", "--store", "--format", "--output"], "--overwrite", "--audit");
                    ExperimentExecutionId executionId = ParseExecutionId(RequireValue(options, "--execution"));
                    string storeDirectory = ResolveStoreDirectory(RequireValue(options, "--store"));
                    string formatValue = RequireValue(options, "--format");
                    if (!Enum.TryParse(formatValue, ignoreCase: true, out ResearchExportFormat format)
                        || !Enum.IsDefined(format))
                    {
                        throw new ResearchCliArgumentException("--format must be 'json' or 'csv'.");
                    }

                    bool audit = options.ContainsKey("--audit");
                    if (audit && format != ResearchExportFormat.Json)
                    {
                        throw new ResearchCliArgumentException("--audit is supported only with --format json.");
                    }

                    string exportPath = RequireValue(options, "--output");
                    bool overwrite = options.ContainsKey("--overwrite");
                    ResearchExportService exporter = new(storeDirectory);
                    if (audit)
                    {
                        await exporter.ExportAuditJsonAsync(executionId, exportPath, overwrite, cancellationToken).ConfigureAwait(false);
                    }
                    else
                    {
                        await exporter.ExportContentAsync(executionId, format, exportPath, overwrite, cancellationToken).ConfigureAwait(false);
                    }

                    await output.WriteLineAsync("Export written successfully.").ConfigureAwait(false);
                    return 0;
                }
                default:
                    throw new ResearchCliArgumentException($"Unknown research command '{args[0]}'. Use 'research --help' for usage.");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await output.WriteLineAsync("Operation canceled.").ConfigureAwait(false);
            return 130;
        }
        catch (ResearchCliArgumentException exception)
        {
            await output.WriteLineAsync($"Invalid arguments: {exception.Message}").ConfigureAwait(false);
            await WriteResearchHelpAsync(output).ConfigureAwait(false);
            return 2;
        }
        catch (UnsupportedResearchConfigurationSchemaException exception)
        {
            await output.WriteLineAsync($"Invalid configuration: {exception.Message}").ConfigureAwait(false);
            return 2;
        }
        catch (ResearchConfigurationException exception)
        {
            await output.WriteLineAsync($"Invalid configuration: {exception.Message}").ConfigureAwait(false);
            return 2;
        }
        catch (ResearchMarketDataException exception)
        {
            await output.WriteLineAsync(exception.Message).ConfigureAwait(false);
            foreach (var diagnostic in exception.Diagnostics)
            {
                await output.WriteLineAsync($"{diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}").ConfigureAwait(false);
            }

            return 3;
        }
        catch (ExperimentExecutionNotFoundException exception)
        {
            await output.WriteLineAsync(exception.Message).ConfigureAwait(false);
            return 4;
        }
        catch (ResearchExecutionPersistenceException exception)
        {
            IEnumerable<Exception> details = exception.InnerException is AggregateException aggregate
                ? aggregate.Flatten().InnerExceptions
                : exception.InnerException is { } inner
                    ? [inner]
                    : [];
            string detail = string.Join("; ", details.Select(error => $"{error.GetType().Name}: {error.Message}"));
            await output.WriteLineAsync(
                $"Execution persistence failed for {exception.ExecutionId}: {exception.Message} {detail}")
                .ConfigureAwait(false);
            return 4;
        }
        catch (ResearchExecutionStorageException exception)
        {
            await output.WriteLineAsync(
                $"Storage error during execution {exception.ExecutionId}: {exception.InnerException?.Message ?? exception.Message}")
                .ConfigureAwait(false);
            return 4;
        }
        catch (ResearchExecutionFailedException exception)
        {
            await output.WriteLineAsync($"Execution {exception.ExecutionId} failed: {exception.InnerException?.Message ?? exception.Message}").ConfigureAwait(false);
            return 1;
        }
        catch (ResearchExportException exception)
        {
            await output.WriteLineAsync($"Export failed: {exception.Message}").ConfigureAwait(false);
            return 4;
        }
        catch (ResearchResultArtifactException exception)
        {
            await output.WriteLineAsync($"Result artifact error: {exception.Message}").ConfigureAwait(false);
            return 4;
        }
        catch (IOException exception)
        {
            await output.WriteLineAsync($"Storage error: {exception.Message}").ConfigureAwait(false);
            return 4;
        }
        catch (ArgumentException exception)
        {
            await output.WriteLineAsync($"Invalid arguments or configuration: {exception.Message}").ConfigureAwait(false);
            return 2;
        }
        catch (Exception exception)
        {
            await output.WriteLineAsync($"Execution failed ({exception.GetType().Name}): {exception.Message}").ConfigureAwait(false);
            return 1;
        }
    }

    private static Dictionary<string, string?> ParseOptions(string[] args)
    {
        Dictionary<string, string?> options = new(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < args.Length; index++)
        {
            string name = args[index];
            if (!name.StartsWith("--", StringComparison.Ordinal))
            {
                throw new ResearchCliArgumentException($"Unexpected argument '{name}'.");
            }

            if (!options.TryAdd(name, null))
            {
                throw new ResearchCliArgumentException($"Option '{name}' was supplied more than once.");
            }

            if (name is "--overwrite" or "--audit")
            {
                continue;
            }

            if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ResearchCliArgumentException($"Option '{name}' requires a value.");
            }

            options[name] = args[++index];
        }

        return options;
    }

    private static void EnsureOptions(
        IReadOnlyDictionary<string, string?> options,
        string[] required,
        params string[] optional)
    {
        HashSet<string> allowed = new(required, StringComparer.OrdinalIgnoreCase);
        allowed.UnionWith(optional);
        foreach (string key in options.Keys)
        {
            if (!allowed.Contains(key))
            {
                throw new ResearchCliArgumentException($"Option '{key}' is not valid for this command.");
            }
        }

        foreach (string name in required)
        {
            if (!options.ContainsKey(name))
            {
                throw new ResearchCliArgumentException($"Option '{name}' is required.");
            }
        }
    }

    private static string RequireValue(IReadOnlyDictionary<string, string?> options, string name)
    {
        return options.TryGetValue(name, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ResearchCliArgumentException($"Option '{name}' requires a nonempty value.");
    }

    private static string ResolveStoreDirectory(string value)
    {
        try
        {
            return Path.GetFullPath(value);
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
        {
            throw new ResearchCliArgumentException("--store is not a valid directory path.", exception);
        }
    }

    private static ExperimentExecutionId ParseExecutionId(string value)
    {
        try
        {
            return ExperimentExecutionId.Parse(value);
        }
        catch (FormatException exception)
        {
            throw new ResearchCliArgumentException("--execution must be a 32-character execution ID.", exception);
        }
    }

    private static string FormatTimestamp(DateTimeOffset? timestamp) => timestamp is { } value
        ? ResearchCanonicalFormat.FormatTimestamp(value)
        : "null";

    private static async Task WriteExecutionAsync(TextWriter output, ExperimentExecutionRecord record)
    {
        await output.WriteLineAsync($"Execution ID: {record.ExecutionId}").ConfigureAwait(false);
        await output.WriteLineAsync($"Specification fingerprint: {record.SpecificationFingerprint.Value}").ConfigureAwait(false);
        await output.WriteLineAsync($"Snapshot fingerprint: {record.Manifest.SnapshotContentFingerprint.Value}").ConfigureAwait(false);
        await output.WriteLineAsync($"Status: {record.Status}").ConfigureAwait(false);
        await output.WriteLineAsync($"Model: {record.Manifest.ModelIdentifier} {record.Manifest.ModelVersion}").ConfigureAwait(false);
        await output.WriteLineAsync($"Created: {ResearchCanonicalFormat.FormatTimestamp(record.Manifest.CreatedAtUtc)}").ConfigureAwait(false);
        await output.WriteLineAsync($"Started: {FormatTimestamp(record.StartedAtUtc)}").ConfigureAwait(false);
        await output.WriteLineAsync($"Completed: {FormatTimestamp(record.CompletedAtUtc)}").ConfigureAwait(false);
        await output.WriteLineAsync($"Aetherion version: {record.Manifest.AetherionVersion}").ConfigureAwait(false);
        await output.WriteLineAsync($"TensorSpace: {record.Manifest.TensorSpacePackageName} {record.Manifest.TensorSpacePackageVersion}").ConfigureAwait(false);
        await output.WriteLineAsync($"Revision: {record.Revision}").ConfigureAwait(false);
        foreach (string warning in record.Warnings)
        {
            await output.WriteLineAsync($"Warning: {warning}").ConfigureAwait(false);
        }

        if (record.FailureInformation is not null)
        {
            await output.WriteLineAsync($"Failure: {record.FailureInformation.Code}: {record.FailureInformation.Message}").ConfigureAwait(false);
        }

        foreach (string reference in record.ArtifactReferences)
        {
            await output.WriteLineAsync($"Artifact: {reference}").ConfigureAwait(false);
        }
    }

    private static bool IsHelpArgument(string argument)
    {
        return string.Equals(argument, "--help", StringComparison.OrdinalIgnoreCase)
            || string.Equals(argument, "-h", StringComparison.OrdinalIgnoreCase)
            || string.Equals(argument, "help", StringComparison.OrdinalIgnoreCase);
    }

    private static Task WriteHelpAsync(TextWriter output)
    {
        return output.WriteLineAsync(
            """
            Aetherion CLI (A0.4)

            Usage:
              aetherion --help
              aetherion run
              aetherion scientific --help
              aetherion scientific demo --output-dir <directory>
              aetherion scientific run --config <file>
              aetherion research --help
              aetherion research run --config <file>
              aetherion research inspect --execution <id> --store <directory>
              aetherion research list --specification <fingerprint> --store <directory>
              aetherion research export --execution <id> --store <directory> --format json|csv --output <path> [--overwrite]

            Commands:
              run             Execute the baseline deterministic research scaffold.
              scientific     Analyze finite observations and render compatible scientific visualizations.
              research run    Run an offline fixture-based research execution.

            Notes:
              The A0 scaffold is not a validated forecasting model. No network access is used.
            """);
    }

    private static Task WriteResearchHelpAsync(TextWriter output)
    {
        return output.WriteLineAsync(
            """
            Aetherion research commands

            Usage:
              aetherion research run --config <file>
              aetherion research inspect --execution <id> --store <directory>
              aetherion research list --specification <fingerprint> --store <directory>
              aetherion research export --execution <id> --store <directory> --format json|csv --output <path> [--overwrite]
              aetherion research export --execution <id> --store <directory> --format json --audit --output <path> [--overwrite]

            Exit codes:
              0 success; 1 execution failure; 2 invalid arguments/configuration;
              3 market-data validation failure; 4 storage/export failure; 130 canceled.

            Inspect, list, and export require the storage directory used by 'research run'.
            """);
    }

    private sealed class ResearchCliArgumentException : Exception
    {
        public ResearchCliArgumentException(string message, Exception? innerException = null)
            : base(message, innerException)
        {
        }
    }
}
