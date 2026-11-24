using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Aetherion.Application.Research;
using Aetherion.Application.Research.Historical;

public static class A1ResearchCliHost
{
    public static async Task<int> RunAsync(string[] args, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        if (args.Length > 0 && string.Equals(args[0], "data", StringComparison.OrdinalIgnoreCase))
        {
            return await A1HistoricalDataCliHost.RunAsync(args[1..], output, cancellationToken).ConfigureAwait(false);
        }

        if (args.Length > 0 && string.Equals(args[0], "historical", StringComparison.OrdinalIgnoreCase))
        {
            return await A1HistoricalResearchCliHost.RunAsync(args[1..], output, cancellationToken).ConfigureAwait(false);
        }

        if (args.Length == 0 || args.Any(IsHelp))
        {
            await WriteHelpAsync(output).ConfigureAwait(false);
            return 0;
        }

        try
        {
            string command = args[0].ToLowerInvariant();
            Dictionary<string, string?> options = ParseOptions(args[1..]);
            switch (command)
            {
                case "run":
                {
                    EnsureOptions(options, ["--config"]);
                    A1ResearchRunOutcome outcome = await new A1ResearchRunWorkflow()
                        .RunAsync(Require(options, "--config"), cancellationToken)
                        .ConfigureAwait(false);
                    await output.WriteLineAsync("A1 research execution completed.").ConfigureAwait(false);
                    await output.WriteLineAsync($"Execution ID: {outcome.Execution.ExecutionId}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Experiment fingerprint: {outcome.Specification.Fingerprint.Value}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Status: {outcome.Execution.Status}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Forecast rows: {outcome.Forecasts.Origins.Sum(origin => origin.ModelResults.Sum(model => model.Forecasts.Length))}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Evaluation rows: {outcome.Evaluation.Records.Length}").ConfigureAwait(false);
                    await output.WriteLineAsync($"Artifacts: {outcome.Execution.ArtifactReference}").ConfigureAwait(false);
                    return 0;
                }
                case "validate":
                {
                    ImmutableArray<string>? scenarioIds;
                    string outputDirectory;
                    if (options.ContainsKey("--config"))
                    {
                        EnsureOptions(options, ["--config"]);
                        (scenarioIds, outputDirectory) = ReadValidationConfiguration(FullPath(Require(options, "--config")));
                    }
                    else
                    {
                        EnsureOptions(options, ["--output-dir"], "--scenario");
                        scenarioIds = options.TryGetValue("--scenario", out string? selected)
                            ? selected!.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToImmutableArray()
                            : null;
                        if (options.ContainsKey("--scenario") && scenarioIds!.Value.IsEmpty)
                        {
                            throw new A1CliArgumentException("--scenario must contain one or more comma-separated scenario identifiers.");
                        }

                        outputDirectory = FullPath(Require(options, "--output-dir"));
                    }

                    ControlledValidationSpecification specification = new(scenarioIds);
                    ValidationReport report = await new ControlledValidationRunner()
                        .RunAsync(specification, outputDirectory, cancellationToken)
                        .ConfigureAwait(false);
                    await WriteValidationSummaryAsync(output, report, Path.Combine(outputDirectory, "validation-report.json")).ConfigureAwait(false);
                    return report.Succeeded ? 0 : 1;
                }

                case "list":
                {
                    EnsureOptions(options, ["--store"]);
                    ImmutableArray<A1ResearchExecutionRecord> records = await new A1ResearchExecutionStore(FullPath(Require(options, "--store")))
                        .ListAsync(cancellationToken).ConfigureAwait(false);
                    await output.WriteLineAsync($"A1 executions: {records.Length}").ConfigureAwait(false);
                    foreach (A1ResearchExecutionRecord record in records)
                    {
                        await output.WriteLineAsync(
                            $"{record.ExecutionId}  {record.ExperimentFingerprint.Value}  {record.Status}  {record.InstrumentId}  models={string.Join(';', record.ModelIdentities.Select(ShortModel))}  origins={record.OriginStartSession:yyyy-MM-dd}..{record.OriginEndSession:yyyy-MM-dd}  asof={FormatResearchTimestamp(record.EvaluationAsOfUtc)}")
                            .ConfigureAwait(false);
                    }

                    return 0;
                }
                case "inspect":
                {
                    EnsureOptions(options, ["--execution", "--store"]);
                    A1ResearchExecutionStore store = new(FullPath(Require(options, "--store")));
                    A1ResearchExecutionRecord record = await store.GetAsync(Require(options, "--execution"), cancellationToken).ConfigureAwait(false);
                    await WriteRecordAsync(output, record).ConfigureAwait(false);
                    if (record.Status == A1ResearchExecutionStatus.Completed)
                    {
                        A1StoredResearchArtifacts artifacts = await store.GetArtifactsAsync(record, cancellationToken).ConfigureAwait(false);
                        using JsonDocument specificationDocument = JsonDocument.Parse(artifacts.Artifacts["specification.json"]);
                        using JsonDocument forecasts = JsonDocument.Parse(artifacts.Artifacts["forecasts.json"]);
                        using JsonDocument evaluation = JsonDocument.Parse(artifacts.Artifacts["evaluation.json"]);
                        using JsonDocument metrics = JsonDocument.Parse(artifacts.Artifacts["metrics.json"]);
                        JsonElement specification = specificationDocument.RootElement.GetProperty("specification");
                        JsonElement forecastRows = forecasts.RootElement.GetProperty("rows");
                        JsonElement evaluationRows = evaluation.RootElement.GetProperty("rows");
                        await output.WriteLineAsync($"Market snapshot: {specification.GetProperty("marketDataFingerprint").GetString()} source={specification.GetProperty("sourceId").GetString()} dataset={S(specification, "datasetId")} version={specification.GetProperty("datasetVersion").GetString()}").ConfigureAwait(false);
                        await output.WriteLineAsync($"Outcome snapshot: {specification.GetProperty("outcomeSnapshotFingerprint").GetString()} source={specification.GetProperty("outcomeSourceId").GetString()} dataset={S(specification, "outcomeDatasetId")} version={specification.GetProperty("outcomeDatasetVersion").GetString()}").ConfigureAwait(false);
                        await output.WriteLineAsync($"Calendar: {specification.GetProperty("calendarIdentifier").GetString()} version={specification.GetProperty("calendarVersion").GetString()} sessionPolicy={specification.GetProperty("sessionPolicyVersion").GetString()}").ConfigureAwait(false);
                        await output.WriteLineAsync($"Evaluation policy: {specification.GetProperty("evaluationPolicy").GetRawText()}").ConfigureAwait(false);
                        await output.WriteLineAsync($"Canonical specification JSON: {specification.GetRawText()}").ConfigureAwait(false);
                        await output.WriteLineAsync($"Forecast success rows: {Count(forecastRows, "forecastStatus", "Success")}").ConfigureAwait(false);
                        await output.WriteLineAsync($"Forecast failed rows: {forecastRows.GetArrayLength() - Count(forecastRows, "forecastStatus", "Success")}").ConfigureAwait(false);
                        await output.WriteLineAsync($"Evaluation rows: {evaluationRows.GetArrayLength()}").ConfigureAwait(false);
                        await output.WriteLineAsync($"Evaluation status: {evaluation.RootElement.GetProperty("evaluationStatus").GetString()}").ConfigureAwait(false);
                        foreach (JsonElement row in forecastRows.EnumerateArray())
                        {
                            foreach (JsonElement diagnostic in row.GetProperty("diagnostics").EnumerateArray())
                            {
                                await output.WriteLineAsync($"Forecast diagnostic {diagnostic.GetProperty("code").GetString()}: {diagnostic.GetProperty("message").GetString()}").ConfigureAwait(false);
                            }
                        }

                        foreach (JsonElement diagnostic in evaluation.RootElement.GetProperty("diagnostics").EnumerateArray())
                        {
                            await output.WriteLineAsync($"Evaluation diagnostic {diagnostic.GetProperty("code").GetString()}: {diagnostic.GetProperty("message").GetString()}").ConfigureAwait(false);
                        }

                        foreach (JsonElement group in metrics.RootElement.GetProperty("groups").EnumerateArray())
                        {
                            string model = ModelName(group.GetProperty("modelIdentity"));
                            int horizon = group.GetProperty("horizonTradingSessions").GetInt32();
                            foreach (JsonElement metric in group.GetProperty("metrics").EnumerateArray())
                            {
                                string? value = metric.GetProperty("value").ValueKind == JsonValueKind.Null
                                    ? "unavailable"
                                    : metric.GetProperty("value").GetRawText();
                                await output.WriteLineAsync($"Metric {model} h={horizon} {metric.GetProperty("metric").GetString()}: {metric.GetProperty("status").GetString()} {value}").ConfigureAwait(false);
                            }
                        }

                        using JsonDocument manifest = JsonDocument.Parse(artifacts.Manifest);
                        foreach (JsonElement artifact in manifest.RootElement.GetProperty("artifactInventory").EnumerateArray())
                        {
                            await output.WriteLineAsync($"Artifact: {artifact.GetProperty("name").GetString()} schema={artifact.GetProperty("schemaId").GetString()} v{artifact.GetProperty("schemaVersion").GetInt32()} sha256={artifact.GetProperty("sha256").GetString()}").ConfigureAwait(false);
                        }

                        foreach (JsonElement limitation in manifest.RootElement.GetProperty("knownLimitations").EnumerateArray())
                        {
                            await output.WriteLineAsync($"Reproducibility limitation: {limitation.GetString()}").ConfigureAwait(false);
                        }
                    }

                    return 0;
                }
                case "export":
                {
                    EnsureOptions(options, ["--execution", "--store", "--format", "--output"], "--overwrite");
                    string storeDirectory = FullPath(Require(options, "--store"));
                    A1ResearchExecutionStore store = new(storeDirectory);
                    A1ResearchExecutionRecord record = await store.GetAsync(Require(options, "--execution"), cancellationToken).ConfigureAwait(false);
                    A1StoredResearchArtifacts artifacts = await store.GetArtifactsAsync(record, cancellationToken).ConfigureAwait(false);
                    string format = Require(options, "--format").ToLowerInvariant();
                    byte[] content = format switch
                    {
                        "json" => ResearchContentJson(artifacts),
                        "forecasts-csv" => ForecastCsv(artifacts.Artifacts["forecasts.json"]),
                        "evaluation-csv" => EvaluationCsv(artifacts.Artifacts["evaluation.json"]),
                        "metrics-csv" => MetricsCsv(artifacts.Artifacts["metrics.json"]),
                        _ => throw new A1CliArgumentException("--format must be json, forecasts-csv, evaluation-csv, or metrics-csv.")
                    };
                    string path = FullPath(Require(options, "--output"));
                    await PublishExportAsync(path, content, options.ContainsKey("--overwrite"), storeDirectory, cancellationToken).ConfigureAwait(false);
                    await output.WriteLineAsync($"Export written: {path}").ConfigureAwait(false);
                    return 0;
                }
                case "compare":
                {
                    EnsureOptions(options, ["--left", "--right", "--store"]);
                    A1ResearchExecutionStore store = new(FullPath(Require(options, "--store")));
                    A1ResearchExecutionRecord left = await store.GetAsync(Require(options, "--left"), cancellationToken).ConfigureAwait(false);
                    A1ResearchExecutionRecord right = await store.GetAsync(Require(options, "--right"), cancellationToken).ConfigureAwait(false);
                    A1StoredResearchArtifacts leftArtifacts = await store.GetArtifactsAsync(left, cancellationToken).ConfigureAwait(false);
                    A1StoredResearchArtifacts rightArtifacts = await store.GetArtifactsAsync(right, cancellationToken).ConfigureAwait(false);
                    await CompareAsync(output, leftArtifacts, rightArtifacts).ConfigureAwait(false);
                    return 0;
                }
                default:
                    throw new A1CliArgumentException($"Unknown A1 command '{args[0]}'.");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await output.WriteLineAsync("A1 research operation canceled.").ConfigureAwait(false);
            return 130;
        }
        catch (ResearchConfigurationException exception)
        {
            await output.WriteLineAsync($"Invalid A1 configuration: {exception.Message}").ConfigureAwait(false);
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
        catch (A1ResearchExecutionFailedException exception)
        {
            await output.WriteLineAsync($"A1 execution {exception.ExecutionId} failed: {exception.InnerException?.Message ?? exception.Message}").ConfigureAwait(false);
            return 1;
        }
        catch (A1ResearchPersistenceException exception)
        {
            await output.WriteLineAsync($"A1 persistence failed for {exception.ExecutionId}: {exception.Message}").ConfigureAwait(false);
            return 4;
        }
        catch (A1CliArgumentException exception)
        {
            await output.WriteLineAsync($"Invalid A1 arguments: {exception.Message}").ConfigureAwait(false);
            await WriteHelpAsync(output).ConfigureAwait(false);
            return 2;
        }
        catch (A1ResearchExecutionNotFoundException exception)
        {
            await output.WriteLineAsync(exception.Message).ConfigureAwait(false);
            return 4;
        }
        catch (A1ResearchStoreException exception)
        {
            await output.WriteLineAsync($"A1 storage/artifact error: {exception.Message}").ConfigureAwait(false);
            return 4;
        }
        catch (ArgumentException exception)
        {
            await output.WriteLineAsync($"Invalid A1 input: {exception.Message}").ConfigureAwait(false);
            return 2;
        }
        catch (IOException exception)
        {
            await output.WriteLineAsync($"A1 I/O error: {exception.Message}").ConfigureAwait(false);
            return 4;
        }
    }

    private static async Task WriteRecordAsync(TextWriter output, A1ResearchExecutionRecord record)
    {
        await output.WriteLineAsync($"Execution ID: {record.ExecutionId}").ConfigureAwait(false);
        await output.WriteLineAsync($"Experiment fingerprint: {record.ExperimentFingerprint.Value}").ConfigureAwait(false);
        await output.WriteLineAsync($"Status: {record.Status}").ConfigureAwait(false);
        await output.WriteLineAsync($"Instrument: {record.InstrumentId}").ConfigureAwait(false);
        await output.WriteLineAsync($"Models: {string.Join(", ", record.ModelIdentities.Select(ShortModel))}").ConfigureAwait(false);
        await output.WriteLineAsync($"Origins: {record.OriginStartSession:yyyy-MM-dd} through {record.OriginEndSession:yyyy-MM-dd}").ConfigureAwait(false);
        await output.WriteLineAsync($"Evaluation as-of UTC: {FormatResearchTimestamp(record.EvaluationAsOfUtc)}").ConfigureAwait(false);
        await output.WriteLineAsync($"Created UTC: {FormatResearchTimestamp(record.CreatedAtUtc)}").ConfigureAwait(false);
        await output.WriteLineAsync($"Started UTC: {FormatTimestamp(record.StartedAtUtc)}").ConfigureAwait(false);
        await output.WriteLineAsync($"Completed UTC: {FormatTimestamp(record.CompletedAtUtc)}").ConfigureAwait(false);
        if (record.ArtifactReference is not null) await output.WriteLineAsync($"Artifacts: {record.ArtifactReference}").ConfigureAwait(false);
        if (record.Failure is not null) await output.WriteLineAsync($"Failure: {record.Failure}").ConfigureAwait(false);
        foreach (string warning in record.Warnings) await output.WriteLineAsync($"Warning: {warning}").ConfigureAwait(false);
    }

    private static async Task WriteValidationSummaryAsync(TextWriter output, ValidationReport report, string reportPath)
    {
        await output.WriteLineAsync("Aetherion A1 Controlled Validation").ConfigureAwait(false);
        foreach (ValidationScenarioResult scenario in report.Scenarios)
        {
            int totalRows = scenario.ModelResults.Sum(result => result.ForecastRowCount);
            int commonRows = scenario.ModelResults.Sum(result => result.CommonCohortCount);
            string coverage = totalRows == 0 ? "unavailable" : $"{(100d * commonRows / totalRows).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)}%";
            string checks = scenario.Checks.All(check => check.Status is ValidationCheckStatus.Passed or ValidationCheckStatus.NotApplicable)
                ? "Passed"
                : scenario.Checks.Any(check => check.Status == ValidationCheckStatus.Failed) ? "Failed" : "Inconclusive";
            await output.WriteLineAsync($"Scenario: {scenario.ScenarioIdentifier} v{scenario.ScenarioVersion}").ConfigureAwait(false);
            await output.WriteLineAsync("Models: Naive, Drift, Harmonic").ConfigureAwait(false);
            await output.WriteLineAsync($"Horizons: {string.Join(", ", scenario.ForecastHorizons)}").ConfigureAwait(false);
            await output.WriteLineAsync($"Methodology checks: {checks}").ConfigureAwait(false);
            await output.WriteLineAsync($"Common-cohort coverage: {coverage}").ConfigureAwait(false);
            foreach (ValidationModelHorizonResult result in scenario.ModelResults.Where(item => item.ModelIdentifier is "baseline.naive" or "tensorspace.harmonic"))
            {
                string model = result.ModelIdentifier == "baseline.naive" ? "Naive" : "Harmonic";
                string value = result.CommonCohortMae.Value?.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
                    ?? result.CommonCohortMae.Status;
                await output.WriteLineAsync($"{model} common-cohort MAE (h={result.HorizonTradingSessions}): {value}").ConfigureAwait(false);
            }
        }

        await output.WriteLineAsync($"Report: {reportPath}").ConfigureAwait(false);
    }

    private static async Task CompareAsync(TextWriter output, A1StoredResearchArtifacts left, A1StoredResearchArtifacts right)
    {
        using JsonDocument leftSpecDoc = JsonDocument.Parse(left.Artifacts["specification.json"]);
        using JsonDocument rightSpecDoc = JsonDocument.Parse(right.Artifacts["specification.json"]);
        using JsonDocument leftMetricsDoc = JsonDocument.Parse(left.Artifacts["metrics.json"]);
        using JsonDocument rightMetricsDoc = JsonDocument.Parse(right.Artifacts["metrics.json"]);
        JsonElement leftSpec = leftSpecDoc.RootElement.GetProperty("specification");
        JsonElement rightSpec = rightSpecDoc.RootElement.GetProperty("specification");
        await output.WriteLineAsync($"Left: {left.Execution.ExecutionId} {left.Execution.ExperimentFingerprint.Value}").ConfigureAwait(false);
        await output.WriteLineAsync($"Right: {right.Execution.ExecutionId} {right.Execution.ExperimentFingerprint.Value}").ConfigureAwait(false);
        await output.WriteLineAsync($"Instruments: {leftSpec.GetProperty("instrumentId").GetString()} | {rightSpec.GetProperty("instrumentId").GetString()}").ConfigureAwait(false);
        await output.WriteLineAsync($"Models: {ModelSet(leftSpec)} | {ModelSet(rightSpec)}").ConfigureAwait(false);
        await output.WriteLineAsync($"Evaluation-as-of UTC: {leftSpec.GetProperty("evaluationAsOfUtc").GetString()} | {rightSpec.GetProperty("evaluationAsOfUtc").GetString()}").ConfigureAwait(false);
        await output.WriteLineAsync($"Evaluation windows: {Window(leftSpec)} | {Window(rightSpec)}").ConfigureAwait(false);
        bool compatible = Compatible(leftSpec, rightSpec);
        await output.WriteLineAsync(compatible
            ? "Cohort compatibility: comparable under matching input snapshots, as-of, policies, origin windows, and horizons; differences are descriptive only."
            : "WARNING: incompatible outcome/input cohorts or evaluation policies; metric differences are descriptive and must not be presented as fair model-performance comparisons.").ConfigureAwait(false);
        Dictionary<string, string> leftValues = MetricValues(leftMetricsDoc.RootElement);
        Dictionary<string, string> rightValues = MetricValues(rightMetricsDoc.RootElement);
        foreach (string key in leftValues.Keys.Union(rightValues.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            leftValues.TryGetValue(key, out string? leftValue);
            rightValues.TryGetValue(key, out string? rightValue);
            await output.WriteLineAsync($"{key}: left={leftValue ?? "missing"}; right={rightValue ?? "missing"}").ConfigureAwait(false);
        }
    }

    private static bool Compatible(JsonElement left, JsonElement right) =>
        Equal(left, right, "instrumentId")
        && Equal(left, right, "marketDataFingerprint")
        && Equal(left, right, "adjustmentPolicy")
        && Equal(left, right, "sourceId")
        && Equal(left, right, "datasetId")
        && Equal(left, right, "datasetVersion")
        && Equal(left, right, "outcomeSnapshotFingerprint")
        && Equal(left, right, "outcomeSourceId")
        && Equal(left, right, "outcomeDatasetId")
        && Equal(left, right, "outcomeDatasetVersion")
        && Equal(left, right, "outcomeAdjustmentMetadata")
        && Equal(left, right, "calendarIdentifier")
        && Equal(left, right, "calendarVersion")
        && Equal(left, right, "calendarConfiguration")
        && Equal(left, right, "sessionPolicyVersion")
        && Equal(left, right, "algorithmIdentities")
        && Equal(left, right, "evaluationAsOfUtc")
        && Equal(left.GetProperty("evaluationPolicy"), right.GetProperty("evaluationPolicy"))
        && Equal(left.GetProperty("walkForward"), right.GetProperty("walkForward"));

    private static bool Equal(JsonElement left, JsonElement right, string property) =>
        string.Equals(left.GetProperty(property).GetRawText(), right.GetProperty(property).GetRawText(), StringComparison.Ordinal);

    private static bool Equal(JsonElement left, JsonElement right) =>
        string.Equals(left.GetRawText(), right.GetRawText(), StringComparison.Ordinal);

    private static string ModelSet(JsonElement specification) => string.Join(",", specification.GetProperty("models").EnumerateArray()
        .Select(model => $"{model.GetProperty("modelIdentifier").GetString()}/{model.GetProperty("modelVersion").GetString()}"));

    private static string Window(JsonElement specification)
    {
        JsonElement evaluation = specification.GetProperty("evaluationPolicy");
        return $"{evaluation.GetProperty("targetWindowStartSession").GetString()}..{evaluation.GetProperty("targetWindowEndSession").GetString()}";
    }

    private static Dictionary<string, string> MetricValues(JsonElement root)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        foreach (JsonElement group in root.GetProperty("groups").EnumerateArray())
        {
            string identity = $"{ModelName(group.GetProperty("modelIdentity"))}/h{group.GetProperty("horizonTradingSessions").GetInt32()}";
            JsonElement coverage = group.GetProperty("coverage");
            foreach (JsonProperty count in coverage.EnumerateObject())
            {
                values[$"{identity}/coverage/{count.Name}"] = count.Value.GetRawText();
            }

            JsonElement matched = group.GetProperty("matchedNaiveComparison");
            foreach (JsonProperty count in matched.EnumerateObject())
            {
                values[$"{identity}/matched-cohort/{count.Name}"] = count.Value.GetRawText();
            }

            foreach (JsonElement metric in group.GetProperty("metrics").EnumerateArray())
            {
                string key = $"{identity}/{metric.GetProperty("metric").GetString()}";
                string value = metric.GetProperty("value").ValueKind == JsonValueKind.Null
                    ? metric.GetProperty("status").GetString() ?? "unavailable"
                    : $"{metric.GetProperty("status").GetString()}:{metric.GetProperty("value").GetRawText()}";
                values[key] = value;
            }
        }

        return values;
    }

    private static byte[] ResearchContentJson(A1StoredResearchArtifacts stored)
    {
        using JsonDocument specification = JsonDocument.Parse(stored.Artifacts["specification.json"]);
        using JsonDocument forecasts = JsonDocument.Parse(stored.Artifacts["forecasts.json"]);
        using JsonDocument evaluation = JsonDocument.Parse(stored.Artifacts["evaluation.json"]);
        using JsonDocument metrics = JsonDocument.Parse(stored.Artifacts["metrics.json"]);
        return WriteJson(
        writer =>
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", 1);
            writer.WriteString("exportType", "a1-research-content");
            writer.WriteString("experimentFingerprint", stored.Execution.ExperimentFingerprint.Value);
            writer.WritePropertyName("specification");
            specification.RootElement.GetProperty("specification").WriteTo(writer);
            writer.WritePropertyName("forecasts");
            forecasts.RootElement.GetProperty("rows").WriteTo(writer);
            writer.WritePropertyName("evaluation");
            evaluation.RootElement.GetProperty("rows").WriteTo(writer);
            writer.WritePropertyName("metrics");
            metrics.RootElement.GetProperty("groups").WriteTo(writer);
            writer.WriteEndObject();
        });
    }

    private static byte[] ForecastCsv(byte[] content)
    {
        using JsonDocument document = JsonDocument.Parse(content);
        StringBuilder csv = new();
        Row(csv, ["modelIdentifier", "modelVersion", "instrumentId", "originSession", "originCutoffUtc", "originAdjustedClose", "horizonTradingSessions", "targetSession", "originStatus", "modelExecutionStatus", "forecastStatus", "predictedAdjustedClose", "diagnostics"]);
        foreach (JsonElement row in document.RootElement.GetProperty("rows").EnumerateArray())
        {
            JsonElement model = row.GetProperty("modelIdentity");
            Row(csv, [
                S(model, "modelIdentifier"), S(model, "modelVersion"), S(row, "instrumentId"), S(row, "originSession"), S(row, "originCutoffUtc"), S(row, "originAdjustedClose"),
                S(row, "horizonTradingSessions"), S(row, "targetSession"), S(row, "originStatus"), S(row, "modelExecutionStatus"), S(row, "forecastStatus"),
                S(row, "predictedAdjustedClose"), row.GetProperty("diagnostics").GetRawText()]);
        }

        return new UTF8Encoding(false).GetBytes(csv.ToString());
    }

    private static byte[] EvaluationCsv(byte[] content)
    {
        using JsonDocument document = JsonDocument.Parse(content);
        StringBuilder csv = new();
        Row(csv, ["modelIdentifier", "modelVersion", "instrumentId", "originSession", "originCutoffUtc", "targetSession", "horizonTradingSessions", "forecastStatus", "predictedAdjustedClose", "outcomeStatus", "actualAdjustedClose", "outcomeAvailableAtUtc", "evaluationDisposition", "absoluteError", "squaredError", "predictedDirection", "actualDirection", "directionallyCorrect", "diagnostics"]);
        foreach (JsonElement row in document.RootElement.GetProperty("rows").EnumerateArray())
        {
            JsonElement model = row.GetProperty("modelIdentity");
            Row(csv, [S(model, "modelIdentifier"), S(model, "modelVersion"), S(row, "instrumentId"), S(row, "originSession"), S(row, "originCutoffUtc"), S(row, "targetSession"),
                S(row, "horizonTradingSessions"), S(row, "forecastStatus"), S(row, "predictedAdjustedClose"), S(row, "outcomeStatus"), S(row, "actualAdjustedClose"),
                S(row, "outcomeAvailableAtUtc"), S(row, "evaluationDisposition"), S(row, "absoluteError"), S(row, "squaredError"), S(row, "predictedDirection"),
                S(row, "actualDirection"), S(row, "directionallyCorrect"), row.GetProperty("diagnostics").GetRawText()]);
        }

        return new UTF8Encoding(false).GetBytes(csv.ToString());
    }

    private static byte[] MetricsCsv(byte[] content)
    {
        using JsonDocument document = JsonDocument.Parse(content);
        StringBuilder csv = new();
        Row(csv, ["instrumentId", "modelIdentifier", "modelVersion", "horizonTradingSessions", "metric", "status", "value", "exactPriceValue", "numerator", "denominator", "totalPlannedForecastRows", "successfulForecastRows", "failedForecastRows", "scoreableRows", "matchedNaiveComparisonRows"]);
        foreach (JsonElement group in document.RootElement.GetProperty("groups").EnumerateArray())
        {
            JsonElement identity = group.GetProperty("modelIdentity");
            JsonElement coverage = group.GetProperty("coverage");
            foreach (JsonElement metric in group.GetProperty("metrics").EnumerateArray())
            {
                Row(csv, [S(group, "instrumentId"), S(identity, "modelIdentifier"), S(identity, "modelVersion"), S(group, "horizonTradingSessions"), S(metric, "metric"), S(metric, "status"),
                    S(metric, "value"), S(metric, "exactPriceValue"), S(metric, "numerator"), S(metric, "denominator"), S(coverage, "totalPlannedForecastRows"),
                    S(coverage, "successfulForecastRows"), S(coverage, "failedForecastRows"), S(coverage, "scoreableRows"), S(coverage, "matchedNaiveComparisonRows")]);
            }
        }

        return new UTF8Encoding(false).GetBytes(csv.ToString());
    }

    private static string S(JsonElement parent, string name)
    {
        JsonElement value = parent.GetProperty(name);
        return value.ValueKind switch
        {
            JsonValueKind.Null => string.Empty,
            JsonValueKind.String => value.GetString() ?? string.Empty,
            _ => value.GetRawText()
        };
    }

    private static void Row(StringBuilder output, IEnumerable<string> values)
    {
        bool first = true;
        foreach (string value in values)
        {
            if (!first) output.Append(',');
            first = false;
            if (value.IndexOfAny([',', '"', '\r', '\n']) >= 0)
            {
                output.Append('"').Append(value.Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"');
            }
            else output.Append(value);
        }

        output.Append("\r\n");
    }

    private static async Task PublishExportAsync(string path, byte[] content, bool overwrite, string storeDirectory, CancellationToken cancellationToken)
    {
        string relative = Path.GetRelativePath(Path.GetFullPath(storeDirectory), path);
        if (relative == "." || (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith($"..{Path.DirectorySeparatorChar}", OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)))
        {
            throw new A1CliArgumentException("Export output cannot be placed inside the A1 storage directory.");
        }

        string directory = Path.GetDirectoryName(path) ?? throw new A1CliArgumentException("--output must be a file path.");
        Directory.CreateDirectory(directory);
        if (!overwrite && File.Exists(path)) throw new A1CliArgumentException("Export already exists; pass --overwrite to replace it.");
        string temporary = Path.Combine(directory, $".{Guid.NewGuid():N}.tmp");
        try
        {
            await using (FileStream stream = new(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, path, overwrite);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static int Count(JsonElement array, string name, string expected) => array.EnumerateArray().Count(row => row.GetProperty(name).GetString() == expected);

    private static string ModelName(JsonElement model) => $"{model.GetProperty("modelIdentifier").GetString()}/{model.GetProperty("modelVersion").GetString()}";

    private static string ShortModel(string identity) => identity.Split('|')[0];

    private static string FormatTimestamp(DateTimeOffset? value) => value.HasValue ? FormatResearchTimestamp(value.Value) : "null";

    private static string FormatResearchTimestamp(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", System.Globalization.CultureInfo.InvariantCulture);

    private static byte[] WriteJson(Action<Utf8JsonWriter> write)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true }))
        {
            write(writer);
        }

        return stream.ToArray();
    }

    private static string FullPath(string value)
    {
        try { return Path.GetFullPath(value); }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
        {
            throw new A1CliArgumentException("A supplied path is invalid.", exception);
        }
    }

    private static (ImmutableArray<string>? ScenarioIds, string OutputDirectory) ReadValidationConfiguration(string path)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(File.ReadAllBytes(path));
        }
        catch (JsonException exception)
        {
            throw new A1CliArgumentException($"Validation config is not valid JSON: {exception.Message}", exception);
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new A1CliArgumentException("Validation config must be a JSON object.");
            }

            HashSet<string> properties = new(StringComparer.Ordinal);
            foreach (JsonProperty property in root.EnumerateObject())
            {
                if (!properties.Add(property.Name)) throw new A1CliArgumentException($"Validation config contains duplicate property '{property.Name}'.");
                if (property.Name is not ("schemaVersion" or "scenarioIds" or "outputDirectory"))
                {
                    throw new A1CliArgumentException($"Validation config contains unsupported property '{property.Name}'.");
                }
            }

            if (!root.TryGetProperty("schemaVersion", out JsonElement version)
                || !version.TryGetInt32(out int parsedVersion)
                || parsedVersion != 1)
            {
                throw new A1CliArgumentException("Validation config schemaVersion must be 1.");
            }

            if (!root.TryGetProperty("outputDirectory", out JsonElement outputElement)
                || outputElement.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(outputElement.GetString()))
            {
                throw new A1CliArgumentException("Validation config requires a nonempty outputDirectory.");
            }

            ImmutableArray<string>? scenarioIds = null;
            if (root.TryGetProperty("scenarioIds", out JsonElement scenariosElement))
            {
                if (scenariosElement.ValueKind != JsonValueKind.Array
                    || scenariosElement.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString())))
                {
                    throw new A1CliArgumentException("Validation config scenarioIds must be an array of nonempty strings.");
                }

                scenarioIds = scenariosElement.EnumerateArray().Select(item => item.GetString()!).ToImmutableArray();
                if (scenarioIds.Value.IsEmpty) throw new A1CliArgumentException("Validation config scenarioIds cannot be empty when specified.");
            }

            string configDirectory = Path.GetDirectoryName(path)!;
            string outputDirectory = FullPath(Path.Combine(configDirectory, outputElement.GetString()!));
            return (scenarioIds, outputDirectory);
        }
    }

    private static Dictionary<string, string?> ParseOptions(string[] args)
    {
        Dictionary<string, string?> options = new(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < args.Length; index++)
        {
            string name = args[index];
            if (!name.StartsWith("--", StringComparison.Ordinal) || !options.TryAdd(name, null))
            {
                throw new A1CliArgumentException($"Unexpected or repeated option '{name}'.");
            }

            if (name == "--overwrite") continue;
            if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new A1CliArgumentException($"Option '{name}' requires a value.");
            }

            options[name] = args[++index];
        }

        return options;
    }

    private static void EnsureOptions(IReadOnlyDictionary<string, string?> options, string[] required, params string[] optional)
    {
        HashSet<string> allowed = new(required, StringComparer.OrdinalIgnoreCase);
        allowed.UnionWith(optional);
        if (options.Keys.Any(key => !allowed.Contains(key))) throw new A1CliArgumentException("One or more options are not valid for this command.");
        foreach (string key in required)
        {
            if (!options.ContainsKey(key)) throw new A1CliArgumentException($"Option '{key}' is required.");
        }
    }

    private static string Require(IReadOnlyDictionary<string, string?> options, string key) =>
        options.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new A1CliArgumentException($"Option '{key}' requires a nonempty value.");

    private static bool IsHelp(string value) => value is "--help" or "-h" or "help";

    private static Task WriteHelpAsync(TextWriter output) => output.WriteLineAsync(
        """
        Aetherion A1 research commands

        Usage:
          aetherion a1 run --config <file>
          aetherion a1 validate --config <file>
          aetherion a1 validate --output-dir <directory> [--scenario <id>[,<id>...]]
          aetherion a1 list --store <directory>
          aetherion a1 inspect --execution <id> --store <directory>
          aetherion a1 export --execution <id> --store <directory> --format json|forecasts-csv|evaluation-csv|metrics-csv --output <path> [--overwrite]
          aetherion a1 compare --left <id> --right <id> --store <directory>
          aetherion a1 historical run --config <file>
          aetherion a1 historical inspect --run <id> --store <directory>
          aetherion a1 historical list --store <directory>
          aetherion a1 historical export --run <id> --store <directory> --output <path> [--overwrite]
          aetherion a1 data import --config <file>
          aetherion a1 data inspect --import-id <id> --store <directory>
          aetherion a1 data list --store <directory>
          aetherion a1 data export --import-id <id> --store <directory> --output <path> [--overwrite]

        Research inputs are local CSV snapshots; historical-data imports are offline and provider-neutral.
        Validation uses deterministic synthetic snapshots; without a scenario selection, all six A1.6 scenarios run.
        """);

    private sealed class A1CliArgumentException(string message, Exception? innerException = null) : Exception(message, innerException);
}
