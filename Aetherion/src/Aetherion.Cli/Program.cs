using Aetherion.Application;
using Aetherion.Application.Contracts;
using Aetherion.Domain.Entities;
using Aetherion.Domain.Research;
using Aetherion.Research;
using Aetherion.Research.Contracts;

return await AetherionCliHost.RunAsync(args, Console.Out, CancellationToken.None);

public static class AetherionCliHost
{
    public static async Task<int> RunAsync(string[] args, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);

        if (args.Any(arg => string.Equals(arg, "--help", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(arg, "-h", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(arg, "help", StringComparison.OrdinalIgnoreCase)))
        {
            await WriteHelpAsync(output).ConfigureAwait(false);
            return 0;
        }

        if (args.Length > 0 && !string.Equals(args[0], "run", StringComparison.OrdinalIgnoreCase))
        {
            await output.WriteLineAsync($"Unknown command '{args[0]}'.").ConfigureAwait(false);
            await WriteHelpAsync(output).ConfigureAwait(false);
            return 1;
        }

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

        await output.WriteLineAsync("Aetherion A0.0 baseline experiment completed.").ConfigureAwait(false);
        await output.WriteLineAsync($"Experiment: {result.ExperimentResult.ExperimentName}").ConfigureAwait(false);
        await output.WriteLineAsync($"Origin date: {result.ExperimentResult.OriginDate:yyyy-MM-dd}").ConfigureAwait(false);
        await output.WriteLineAsync($"Forecast count: {result.ExperimentResult.Forecasts.Count}").ConfigureAwait(false);
        await output.WriteLineAsync("Use --help to view available commands.").ConfigureAwait(false);

        return 0;
    }

    private static Task WriteHelpAsync(TextWriter output)
    {
        return output.WriteLineAsync(
            """
            Aetherion CLI (A0.0)

            Usage:
              aetherion --help
              aetherion run

            Commands:
              run     Execute the baseline deterministic research scaffold.

            Notes:
              Forecasting models and external market-data providers are intentionally out of scope for A0.0.
            """);
    }
}
