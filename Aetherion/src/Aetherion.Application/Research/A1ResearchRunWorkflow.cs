using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text.Json;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Fixtures;
using Aetherion.Research.Configuration;

namespace Aetherion.Application.Research;

public sealed class A1ResearchRunWorkflow
{
    private readonly CsvMarketDataFixtureLoader fixtureLoader;
    private readonly A1ResearchExperimentRunner runner;

    public A1ResearchRunWorkflow(CsvMarketDataFixtureLoader? fixtureLoader = null, A1ResearchExperimentRunner? runner = null)
    {
        this.fixtureLoader = fixtureLoader ?? new CsvMarketDataFixtureLoader();
        this.runner = runner ?? new A1ResearchExperimentRunner();
    }

    public async Task<A1ResearchRunOutcome> RunAsync(string configurationPath, CancellationToken cancellationToken)
    {
        A1ResearchRunConfiguration configuration = await A1ResearchRunConfiguration.LoadAsync(configurationPath, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        MarketDataProvenance provenance = new(
            configuration.SourceId,
            now,
            configuration.AdjustmentPolicy,
            datasetId: configuration.DatasetId,
            providerAdjustmentDescription: configuration.ProviderAdjustmentDescription);
        UsEquityTradingCalendar calendar = new(configuration.Instrument.Exchange, configuration.ExceptionalClosures);
        if (!string.Equals(configuration.CalendarIdentifier, calendar.Exchange, StringComparison.OrdinalIgnoreCase))
        {
            throw new ResearchConfigurationException("calendar.identifier must match the exchange used by the configured US equity calendar.");
        }

        MarketDataSnapshot snapshot = await LoadSnapshotAsync(configuration.CsvPath, configuration, provenance, calendar, now, cancellationToken).ConfigureAwait(false);
        MarketDataSnapshot outcomeSnapshot = configuration.OutcomeCsvPath is null
            ? snapshot
            : await LoadSnapshotAsync(configuration.OutcomeCsvPath, configuration, provenance, calendar, now, cancellationToken).ConfigureAwait(false);
        WalkForwardModelDefinition[] models = configuration.Models
            .Select(model => new WalkForwardModelDefinition(
                A1ResearchRunConfiguration.CreateModel(model.Identity.ModelIdentifier, model.Identity.ModelVersion),
                model.Configuration))
            .ToArray();
        WalkForwardRequest walkForward = new(
            snapshot,
            configuration.WalkForward,
            models,
            calendar,
            configuration.CalendarIdentifier,
            configuration.CalendarVersion,
            configuration.RandomSeed);
        CanonicalJsonConfiguration calendarConfiguration = CreateCalendarConfiguration(configuration);
        A1ResearchExecutionStore store = new(configuration.StorageDirectory);
        return await runner.RunAsync(
            walkForward,
            outcomeSnapshot,
            configuration.EvaluationAsOfUtc,
            calendarConfiguration,
            configuration.SessionPolicyVersion,
            store,
            RuntimeInformation.FrameworkDescription,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<MarketDataSnapshot> LoadSnapshotAsync(
        string path,
        A1ResearchRunConfiguration configuration,
        MarketDataProvenance provenance,
        UsEquityTradingCalendar calendar,
        DateTimeOffset createdAtUtc,
        CancellationToken cancellationToken)
    {
        CsvFixtureLoadResult loadResult;
        try
        {
            await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            loadResult = await fixtureLoader.LoadAsync(
                stream,
                new CsvFixtureLoadOptions(
                    configuration.Instrument,
                    provenance,
                    calendar,
                    configuration.SnapshotId,
                    createdAtUtc,
                    configuration.DatasetVersion),
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new ResearchConfigurationException("The configured A1 CSV snapshot could not be opened or loaded.", exception);
        }

        if (!loadResult.Succeeded || loadResult.Snapshot is null)
        {
            throw new ResearchMarketDataException(loadResult.Validation.Diagnostics);
        }

        return loadResult.Snapshot;
    }

    private static CanonicalJsonConfiguration CreateCalendarConfiguration(A1ResearchRunConfiguration configuration)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("implementationIdentifier", "aetherion.marketdata.us-equity-calendar");
            writer.WriteString("implementationVersion", "1.0");
            writer.WriteStartArray("exceptionalClosures");
            foreach (DateOnly closure in configuration.ExceptionalClosures.Order())
            {
                writer.WriteStringValue(A1ResearchArtifactSerializer.Date(closure));
            }

            writer.WriteEndArray();
            writer.WriteString("sessionPolicyVersion", configuration.SessionPolicyVersion);
            writer.WriteString("calendarIdentifier", configuration.CalendarIdentifier);
            writer.WriteString("calendarVersion", configuration.CalendarVersion);
            writer.WriteEndObject();
        }

        return new CanonicalJsonConfiguration(System.Text.Encoding.UTF8.GetString(stream.ToArray()));
    }
}
