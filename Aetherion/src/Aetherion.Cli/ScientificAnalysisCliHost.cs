using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Aetherion.Analysis.Scientific;
using Aetherion.Visualization;

public static class ScientificAnalysisCliHost
{
    private const int MaximumConfigurationBytes = 16_777_216;
    private static readonly JsonSerializerOptions ConfigurationJsonOptions = CreateJsonOptions();
    private static readonly ScientificChartKind[] DefaultCharts = Enum.GetValues<ScientificChartKind>();

    public static async Task<int> RunAsync(string[] args, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        if (args.Length == 0 || args.Any(IsHelpArgument))
        {
            await WriteHelpAsync(output).ConfigureAwait(false);
            return 0;
        }

        try
        {
            string command = args[0].ToLowerInvariant();
            Dictionary<string, string> options = ParseOptions(args[1..]);
            return command switch
            {
                "demo" => await RunDemoAsync(options, output, cancellationToken).ConfigureAwait(false),
                "run" => await RunConfiguredAsync(options, output, cancellationToken).ConfigureAwait(false),
                _ => throw new ScientificCliArgumentException($"Unknown scientific command '{args[0]}'."),
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await output.WriteLineAsync("Scientific analysis canceled.").ConfigureAwait(false);
            return 130;
        }
        catch (ScientificCliArgumentException exception)
        {
            await output.WriteLineAsync($"Invalid scientific arguments: {exception.Message}").ConfigureAwait(false);
            return 2;
        }
        catch (JsonException exception)
        {
            await output.WriteLineAsync($"Invalid scientific configuration: {exception.Message}").ConfigureAwait(false);
            return 2;
        }
        catch (ArgumentException exception)
        {
            await output.WriteLineAsync($"Invalid scientific configuration: {exception.Message}").ConfigureAwait(false);
            return 2;
        }
        catch (IOException exception)
        {
            await output.WriteLineAsync($"Scientific output or input error: {exception.Message}").ConfigureAwait(false);
            return 4;
        }
        catch (Exception exception)
        {
            await output.WriteLineAsync($"Scientific analysis failed ({exception.GetType().Name}): {exception.Message}").ConfigureAwait(false);
            return 1;
        }
    }

    private static async Task<int> RunDemoAsync(
        IReadOnlyDictionary<string, string> options,
        TextWriter output,
        CancellationToken cancellationToken)
    {
        EnsureOptions(options, "--output-dir", "--charts", "--endpoint-length", "--max-components");
        string outputDirectory = RequireOutputDirectory(options);
        ScientificAnalysisInput input = CreateDemonstrationInput();
        ScientificAnalysisConfiguration[] configurations = CreateDemonstrationConfigurations();
        return await ExecuteAsync("fd55b-synthetic-demo", input, configurations, outputDirectory,
            options, output, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<int> RunConfiguredAsync(
        IReadOnlyDictionary<string, string> options,
        TextWriter output,
        CancellationToken cancellationToken)
    {
        EnsureOptions(options, "--config", "--output-dir", "--charts", "--endpoint-length", "--max-components");
        string configurationPath = Path.GetFullPath(Require(options, "--config"));
        byte[] bytes = await File.ReadAllBytesAsync(configurationPath, cancellationToken).ConfigureAwait(false);
        if (bytes.Length is 0 or > MaximumConfigurationBytes)
        {
            throw new ScientificCliArgumentException($"Configuration file size must be between 1 and {MaximumConfigurationBytes} bytes.");
        }

        ScientificCliConfiguration configuration = JsonSerializer.Deserialize<ScientificCliConfiguration>(bytes, ConfigurationJsonOptions)
            ?? throw new JsonException("Configuration must contain a JSON object.");
        if (configuration.SchemaId != "aetherion.scientific-analysis-config.v1" || configuration.SchemaVersion != 1)
        {
            throw new JsonException("schemaId must be 'aetherion.scientific-analysis-config.v1' and schemaVersion must be 1.");
        }

        if (configuration.Input is null || configuration.Configurations is null
            || configuration.Configurations.Length == 0 || configuration.Configurations.Any(item => item is null))
        {
            throw new JsonException("input and at least one non-null configurations entry are required.");
        }

        if (string.IsNullOrWhiteSpace(configuration.OutputDirectory))
        {
            throw new JsonException("outputDirectory must be a nonempty path.");
        }

        ScientificAnalysisInput input = CreateInput(configuration.Input);
        ScientificAnalysisConfiguration[] analyses = configuration.Configurations.Select(CreateAnalysisConfiguration).ToArray();
        if (analyses.Length == 0)
        {
            throw new JsonException("At least one analysis configuration is required.");
        }

        string outputDirectory = options.TryGetValue("--output-dir", out string? overrideDirectory)
            ? Path.GetFullPath(overrideDirectory)
            : ResolveRelativePath(Path.GetDirectoryName(configurationPath)!, configuration.OutputDirectory);
        string comparisonId = string.IsNullOrWhiteSpace(configuration.ComparisonId)
            ? Path.GetFileNameWithoutExtension(configurationPath)
            : configuration.ComparisonId;
        return await ExecuteAsync(comparisonId, input, analyses, outputDirectory,
            options, output, cancellationToken, CreateDateLabels(configuration.Input)).ConfigureAwait(false);
    }

    private static async Task<int> ExecuteAsync(
        string comparisonId,
        ScientificAnalysisInput input,
        IReadOnlyList<ScientificAnalysisConfiguration> configurations,
        string outputDirectory,
        IReadOnlyDictionary<string, string> cliOptions,
        TextWriter output,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<long, DateOnly>? dateLabels = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int endpointLength = ParsePositiveInt(cliOptions, "--endpoint-length", ScientificVisualizationOptions.DefaultEndpointDisplayLength);
        int maximumComponents = ParsePositiveInt(cliOptions, "--max-components", ScientificVisualizationOptions.DefaultMaximumVisibleComponents);
        ScientificChartKind[] charts = cliOptions.TryGetValue("--charts", out string? chartText)
            ? ParseCharts(chartText)
            : DefaultCharts;
        ScientificVisualizationOptions renderOptions = new(
            endpointDisplayLength: endpointLength,
            maximumVisibleComponents: maximumComponents,
            dateLabels: dateLabels);
        string root = Path.GetFullPath(outputDirectory);
        Directory.CreateDirectory(root);
        ScientificAnalysisEngine engine = new();
        ScientificComparisonResult comparison = engine.Compare(comparisonId, input, configurations, cancellationToken);
        ScientificAnalysisPngRenderer renderer = new();
        List<ScientificChartArtifact> artifacts = [];
        ScientificChartKind[] individualCharts = charts
            .Where(kind => kind != ScientificChartKind.ConfigurationComparison)
            .ToArray();
        for (int index = 0; index < comparison.Analyses.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ScientificAnalysisResult analysis = comparison.Analyses[index];
            ScientificAnalysisConfiguration configuration = configurations[index];
            string analysisDirectory = Path.Combine(root, $"{index + 1:D2}-{SafePathSegment(configuration.ConfigurationId)}");
            ScientificVisualizationResult rendered = renderer.RenderAnalysis(
                analysis, configuration, analysisDirectory, renderOptions, individualCharts);
            artifacts.AddRange(rendered.Charts);
            foreach (ScientificChartArtifact artifact in rendered.Charts)
            {
                await output.WriteLineAsync($"Chart: {artifact.OutputPath} [{artifact.AvailabilityStatus}]").ConfigureAwait(false);
            }
        }

        if (charts.Contains(ScientificChartKind.ConfigurationComparison))
        {
            string comparisonChart = Path.Combine(root, "configuration-comparison.png");
            ScientificChartArtifact artifact = renderer.RenderComparison(comparison, configurations, comparisonChart, renderOptions);
            artifacts.Add(artifact);
            await output.WriteLineAsync($"Chart: {artifact.OutputPath} [{artifact.AvailabilityStatus}]").ConfigureAwait(false);
        }

        ScientificAnalysisReportFiles reports = await ScientificAnalysisReportWriter.WriteAsync(
            comparison.Analyses, configurations, comparison, artifacts, root, cancellationToken).ConfigureAwait(false);
        await output.WriteLineAsync($"Analysis summary: {reports.JsonSummaryPath}").ConfigureAwait(false);
        if (reports.ComparisonMarkdownPath is not null)
        {
            await output.WriteLineAsync($"Comparison report: {reports.ComparisonMarkdownPath}").ConfigureAwait(false);
        }

        await output.WriteLineAsync("Scientific reconstruction fidelity is not forecasting accuracy.").ConfigureAwait(false);
        return 0;
    }

    private static ScientificAnalysisInput CreateInput(ScientificCliInput input)
    {
        if (input.Observations is null)
        {
            throw new JsonException("input.observations must be a non-null array.");
        }

        if (input.ObservationDates is not null && input.ObservationDates.Length != input.Observations.Length)
        {
            throw new JsonException("input.observationDates must be omitted or have one source label per observation.");
        }

        return new(input.SupportId, input.Observations, input.AbsoluteObservationOrigin, input.LocalSampleOrigin,
            input.SourceUnit, input.SignalUnit);
    }

    private static IReadOnlyDictionary<long, DateOnly> CreateDateLabels(ScientificCliInput input)
    {
        Dictionary<long, DateOnly> labels = [];
        if (input.ObservationDates is null)
        {
            return labels;
        }

        for (int index = 0; index < input.ObservationDates.Length; index++)
        {
            string? sourceLabel = input.ObservationDates[index];
            if (sourceLabel is null)
            {
                continue;
            }

            if (!DateOnly.TryParseExact(sourceLabel, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
            {
                throw new JsonException($"input.observationDates[{index}] must be null or an ISO yyyy-MM-dd date.");
            }

            labels.Add(checked(input.AbsoluteObservationOrigin + index), date);
        }

        return labels;
    }

    private static ScientificAnalysisConfiguration CreateAnalysisConfiguration(ScientificCliAnalysisConfiguration configuration)
    {
        if (configuration.ObservationWindow is null || configuration.Selection is null)
        {
            throw new JsonException($"Configuration '{configuration.ConfigurationId}' requires observationWindow and selection objects.");
        }

        ScientificSelectionConfiguration selection = configuration.Selection.Method switch
        {
            ScientificComponentSelection.Cs0 => ScientificSelectionConfiguration.Cs0(),
            ScientificComponentSelection.Cs1 => ScientificSelectionConfiguration.Cs1(configuration.Selection.TopK
                ?? throw new JsonException($"Configuration '{configuration.ConfigurationId}' CS1 selection requires topK.")),
            ScientificComponentSelection.Cs2 => ScientificSelectionConfiguration.Cs2(),
            ScientificComponentSelection.Cs3 => ScientificSelectionConfiguration.Cs3(configuration.Selection.CumulativeEnergyFraction
                ?? throw new JsonException($"Configuration '{configuration.ConfigurationId}' CS3 selection requires cumulativeEnergyFraction.")),
            _ => throw new JsonException($"Configuration '{configuration.ConfigurationId}' uses an unsupported component selection."),
        };
        return new(configuration.ConfigurationId,
            new ScientificObservationWindow(configuration.ObservationWindow.StartIndex, configuration.ObservationWindow.Count),
            configuration.Smoothing, configuration.RemovedComponent, configuration.SpectralWindow, selection,
            configuration.ReconstructionMethod, configuration.ReconstructionTarget);
    }

    private static ScientificAnalysisInput CreateDemonstrationInput()
    {
        const int observationCount = 64;
        const int warmupCount = 3;
        double[] observations = Enumerable.Range(0, observationCount + warmupCount)
            .Select(index =>
            {
                double sample = index - warmupCount;
                return 45 + (0.08 * sample)
                    + (1.7 * Math.Sin(2 * Math.PI * 5 * sample / observationCount))
                    + (0.9 * Math.Cos(2 * Math.PI * 11 * sample / observationCount))
                    + (0.35 * Math.Sin(2 * Math.PI * 19 * sample / observationCount));
            })
            .ToArray();
        return new("synthetic/fd55b-demo", observations, 10_000, 0, "USD/share", "USD/share");
    }

    private static ScientificAnalysisConfiguration[] CreateDemonstrationConfigurations()
    {
        ScientificObservationWindow window = new(3, 64);
        ScientificSelectionConfiguration selection = ScientificSelectionConfiguration.Cs1(2);
        return
        [
            new("identity-rm2", window, ScientificSmoothing.Identity, ScientificRemovedComponent.LinearTrend,
                ScientificSpectralWindow.Rectangular, selection, ScientificReconstructionMethod.Rm2,
                ScientificReconstructionTarget.TransformedSignal),
            new("ma2-rm2", window, ScientificSmoothing.TrailingMa2, ScientificRemovedComponent.LinearTrend,
                ScientificSpectralWindow.Rectangular, selection, ScientificReconstructionMethod.Rm2,
                ScientificReconstructionTarget.TransformedSignal),
            new("ma2-rm3", window, ScientificSmoothing.TrailingMa2, ScientificRemovedComponent.LinearTrend,
                ScientificSpectralWindow.Rectangular, selection, ScientificReconstructionMethod.Rm3,
                ScientificReconstructionTarget.TransformedSignal),
        ];
    }

    private static ScientificChartKind[] ParseCharts(string value)
    {
        string[] names = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (names.Length == 0)
        {
            throw new ScientificCliArgumentException("--charts must select at least one chart.");
        }

        List<ScientificChartKind> kinds = [];
        foreach (string name in names)
        {
            ScientificChartKind kind = name.ToLowerInvariant() switch
            {
                "signal" or "signalcomparison" => ScientificChartKind.SignalComparison,
                "frequency" or "frequencyspectrum" => ScientificChartKind.FrequencySpectrum,
                "waves" or "wavedecomposition" => ScientificChartKind.WaveDecomposition,
                "dynamics" or "dynamicfidelity" => ScientificChartKind.DynamicFidelity,
                "endpoint" or "endpointdetail" => ScientificChartKind.EndpointDetail,
                "comparison" or "configurationcomparison" => ScientificChartKind.ConfigurationComparison,
                _ => throw new ScientificCliArgumentException($"Unknown chart '{name}'."),
            };
            if (kinds.Contains(kind))
            {
                throw new ScientificCliArgumentException($"Chart '{name}' was selected more than once.");
            }

            kinds.Add(kind);
        }

        return kinds.ToArray();
    }

    private static Dictionary<string, string> ParseOptions(string[] args)
    {
        Dictionary<string, string> options = new(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < args.Length; index++)
        {
            string name = args[index];
            if (!name.StartsWith("--", StringComparison.Ordinal))
            {
                throw new ScientificCliArgumentException($"Unexpected argument '{name}'.");
            }

            if (!options.TryAdd(name, string.Empty))
            {
                throw new ScientificCliArgumentException($"Option '{name}' was supplied more than once.");
            }

            if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ScientificCliArgumentException($"Option '{name}' requires a value.");
            }

            options[name] = args[++index];
        }

        return options;
    }

    private static void EnsureOptions(IReadOnlyDictionary<string, string> options, params string[] allowed)
    {
        HashSet<string> allowedSet = new(allowed, StringComparer.OrdinalIgnoreCase);
        string? unexpected = options.Keys.FirstOrDefault(name => !allowedSet.Contains(name));
        if (unexpected is not null)
        {
            throw new ScientificCliArgumentException($"Option '{unexpected}' is not valid for this command.");
        }

        if (options.TryGetValue("--output-dir", out string? outputDirectory) && string.IsNullOrWhiteSpace(outputDirectory))
        {
            throw new ScientificCliArgumentException("--output-dir requires a nonempty value.");
        }
    }

    private static string RequireOutputDirectory(IReadOnlyDictionary<string, string> options) =>
        options.TryGetValue("--output-dir", out string? value) && !string.IsNullOrWhiteSpace(value)
            ? Path.GetFullPath(value)
            : throw new ScientificCliArgumentException("--output-dir is required.");

    private static string Require(IReadOnlyDictionary<string, string> options, string name) =>
        options.TryGetValue(name, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ScientificCliArgumentException($"{name} requires a nonempty value.");

    private static int ParsePositiveInt(IReadOnlyDictionary<string, string> options, string name, int defaultValue)
    {
        if (!options.TryGetValue(name, out string? value))
        {
            return defaultValue;
        }

        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) || parsed <= 0)
        {
            throw new ScientificCliArgumentException($"{name} must be a positive integer.");
        }

        return parsed;
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        JsonSerializerOptions options = new()
        {
            PropertyNameCaseInsensitive = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };
        options.Converters.Add(new JsonStringEnumConverter<ScientificSmoothing>(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter<ScientificRemovedComponent>(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter<ScientificSpectralWindow>(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter<ScientificComponentSelection>(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter<ScientificReconstructionMethod>(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter<ScientificReconstructionTarget>(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }

    private static string ResolveRelativePath(string baseDirectory, string path) =>
        Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(baseDirectory, path));

    private static string SafePathSegment(string value)
    {
        string safe = string.Concat(value.Select(character => char.IsLetterOrDigit(character) || character is '-' or '_' ? character : '-'));
        return string.IsNullOrWhiteSpace(safe) ? "analysis" : safe;
    }

    private static bool IsHelpArgument(string value) => value is "--help" or "-h" or "help";

    private static Task WriteHelpAsync(TextWriter output) => output.WriteLineAsync(
        """
        Aetherion scientific analysis

        Usage:
          aetherion scientific demo --output-dir <directory> [--charts signal,frequency,waves,dynamics,endpoint,comparison]
          aetherion scientific run --config <file> [--output-dir <directory>] [--charts <list>]
              [--endpoint-length <count>] [--max-components <count>]

        Charts: signal, frequency, waves, dynamics, endpoint, comparison. All are enabled by default.
        Analysis outputs are never overwritten. The synthetic demo uses 64 analysis observations and explicit top-K=2 configurations.
        See FD5_5_IMPLEMENTATION_PLAN.md for a JSON configuration example and exact runnable commands.
        """);

    private sealed class ScientificCliConfiguration
    {
        public required string SchemaId { get; init; }
        public required int SchemaVersion { get; init; }
        public required ScientificCliInput Input { get; init; }
        public required string OutputDirectory { get; init; }
        public string? ComparisonId { get; init; }
        public required ScientificCliAnalysisConfiguration[] Configurations { get; init; }
    }

    private sealed class ScientificCliInput
    {
        public required string SupportId { get; init; }
        public required double[] Observations { get; init; }
        public required long AbsoluteObservationOrigin { get; init; }
        public required int LocalSampleOrigin { get; init; }
        public required string SourceUnit { get; init; }
        public required string SignalUnit { get; init; }
        public string?[]? ObservationDates { get; init; }
    }

    private sealed class ScientificCliAnalysisConfiguration
    {
        public required string ConfigurationId { get; init; }
        public required ScientificCliObservationWindow ObservationWindow { get; init; }
        public required ScientificSmoothing Smoothing { get; init; }
        public required ScientificRemovedComponent RemovedComponent { get; init; }
        public required ScientificSpectralWindow SpectralWindow { get; init; }
        public required ScientificCliSelection Selection { get; init; }
        public required ScientificReconstructionMethod ReconstructionMethod { get; init; }
        public required ScientificReconstructionTarget ReconstructionTarget { get; init; }
    }

    private sealed class ScientificCliObservationWindow
    {
        public required int StartIndex { get; init; }
        public required int Count { get; init; }
    }

    private sealed class ScientificCliSelection
    {
        public required ScientificComponentSelection Method { get; init; }
        public int? TopK { get; init; }
        public double? CumulativeEnergyFraction { get; init; }
    }

    private sealed class ScientificCliArgumentException : Exception
    {
        public ScientificCliArgumentException(string message)
            : base(message)
        {
        }
    }
}
