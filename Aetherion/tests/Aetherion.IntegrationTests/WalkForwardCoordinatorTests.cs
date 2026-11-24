using System.Globalization;
using Aetherion.Application.Research;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.MarketData.Calendars;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Models;

namespace Aetherion.IntegrationTests;

public sealed class WalkForwardCoordinatorTests
{
    private static readonly Instrument Instrument = new("US:NYSE:TEST", "TEST", "NYSE", "USD");
    private static readonly DateTimeOffset RetrievedAtUtc = new(2025, 2, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly WalkForwardCoordinator Coordinator = new();

    [Fact]
    public async Task ExecuteAsync_RunsBothBaselinesInStableOrderAndPreservesEveryOriginAndHorizon()
    {
        MarketDataSnapshot snapshot = CreateSnapshot(
            "baseline-run",
            [
                Bar(new(2025, 1, 6), 100m),
                Bar(new(2025, 1, 7), 105m),
                Bar(new(2025, 1, 8), 110m),
                Bar(new(2025, 1, 9), 115m),
                Bar(new(2025, 1, 10), 120m)
            ]);
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 10), 1, [1, 2]),
            [Definition(new NaiveForecastModel()), Definition(new HistoricalDriftForecastModel())]);

        WalkForwardResult result = await Coordinator.ExecuteAsync(request, CancellationToken.None);

        Assert.False(result.IsPersisted);
        Assert.Equal("baseline-run", result.SnapshotId);
        Assert.Equal("test.nyse", result.CalendarIdentifier);
        Assert.Equal("test-calendar-v1", result.CalendarVersion);
        Assert.Equal(new[] { "baseline.drift", "baseline.naive" }, result.ModelIdentities.Select(identity => identity.ModelIdentifier));
        Assert.Equal(new[] { new DateOnly(2025, 1, 8), new DateOnly(2025, 1, 9), new DateOnly(2025, 1, 10) }, result.Origins.Select(origin => origin.OriginSession));
        Assert.All(result.Origins, origin =>
        {
            Assert.Equal(WalkForwardOriginStatus.Completed, origin.Status);
            Assert.Equal(2, origin.ModelResults.Length);
            Assert.Equal(new[] { 1, 2 }, origin.Targets.Select(target => target.Horizon.TradingDays));
            Assert.All(origin.ModelResults, modelResult =>
            {
                Assert.Equal(WalkForwardModelExecutionStatus.Completed, modelResult.ExecutionStatus);
                Assert.Equal(new[] { 1, 2 }, modelResult.Forecasts.Select(forecast => forecast.Horizon.TradingDays));
                Assert.All(modelResult.Forecasts, forecast => Assert.Equal(ForecastStatus.Success, forecast.Status));
            });
        });

        Assert.Equal(new DateOnly(2025, 1, 13), result.Origins[^1].Targets[0].TargetSession);
        Assert.Equal(new DateOnly(2025, 1, 14), result.Origins[^1].Targets[1].TargetSession);
        Assert.DoesNotContain(snapshot.Bars, bar => bar.SessionDate == new DateOnly(2025, 1, 13));
        Assert.DoesNotContain(snapshot.Bars, bar => bar.SessionDate == new DateOnly(2025, 1, 14));
    }

    [Fact]
    public async Task ExecuteAsync_UsesTradingSessionStrideAndMapsTargetsAcrossWeekendsAndHolidays()
    {
        UsEquityTradingCalendar calendar = new("NYSE");
        MarketDataSnapshot snapshot = CreateSnapshot(
            "calendar-crossings",
            [Bar(new(2024, 1, 11), 90m), Bar(new(2024, 1, 12), 100m), Bar(new(2024, 1, 16), 110m)]);
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(new(2024, 1, 12), new(2024, 1, 16), 1, [1]),
            [Definition(new NaiveForecastModel()), Definition(new HistoricalDriftForecastModel())],
            calendar);

        WalkForwardResult result = await Coordinator.ExecuteAsync(request, CancellationToken.None);

        Assert.Equal(new[] { new DateOnly(2024, 1, 12), new DateOnly(2024, 1, 16) }, result.Origins.Select(origin => origin.OriginSession));
        Assert.Equal(new DateOnly(2024, 1, 16), result.Origins[0].Targets[0].TargetSession);
        Assert.Equal(new DateOnly(2024, 1, 17), result.Origins[1].Targets[0].TargetSession);
        Assert.All(result.Origins[0].ModelResults, modelResult => Assert.Equal(ForecastStatus.Success, Assert.Single(modelResult.Forecasts).Status));
    }

    [Fact]
    public async Task ExecuteAsync_UsesExceptionalClosuresAndMultiSessionOriginStride()
    {
        UsEquityTradingCalendar calendar = new("NYSE", [new DateOnly(2025, 1, 13)]);
        MarketDataSnapshot snapshot = CreateSnapshot(
            "exceptional-closure",
            [
                Bar(new(2025, 1, 8), 100m),
                Bar(new(2025, 1, 10), 110m),
                Bar(new(2025, 1, 14), 120m),
                Bar(new(2025, 1, 15), 130m)
            ]);
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 15), 2, [1]),
            [Definition(new NaiveForecastModel())],
            calendar);

        WalkForwardResult result = await Coordinator.ExecuteAsync(request, CancellationToken.None);

        Assert.Equal(
            new[] { new DateOnly(2025, 1, 8), new DateOnly(2025, 1, 10), new DateOnly(2025, 1, 15) },
            result.Origins.Select(origin => origin.OriginSession));
        Assert.Equal(new DateOnly(2025, 1, 9), result.Origins[0].Targets[0].TargetSession);
        Assert.Equal(new DateOnly(2025, 1, 14), result.Origins[1].Targets[0].TargetSession);
        Assert.Equal(new DateOnly(2025, 1, 16), result.Origins[2].Targets[0].TargetSession);
    }

    [Fact]
    public async Task ExecuteAsync_ExpandingWindowIncludesHistoryBeforeFirstEvaluationOrigin()
    {
        MarketDataSnapshot snapshot = CreateSnapshot(
            "expanding-history",
            [Bar(new(2025, 1, 6), 100m), Bar(new(2025, 1, 7), 105m), Bar(new(2025, 1, 8), 110m)]);
        RecordingForecastModel model = new("test.recording");
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 8), 1, [1]),
            [Definition(model)]);

        await Coordinator.ExecuteAsync(request, CancellationToken.None);

        Assert.Equal(
            new[] { new DateOnly(2025, 1, 6), new DateOnly(2025, 1, 7), new DateOnly(2025, 1, 8) },
            Assert.Single(model.Requests).TrainingObservations.Select(observation => observation.Bar.SessionDate));
    }

    [Fact]
    public async Task ExecuteAsync_RollingWindowCountsTradingSessionsWithoutExtendingForMissingBars()
    {
        MarketDataSnapshot snapshot = CreateSnapshot(
            "rolling-gap",
            [
                Bar(new(2025, 1, 8), 100m),
                Bar(new(2025, 1, 9), 105m),
                Bar(new(2025, 1, 13), 110m)
            ]);
        RecordingForecastModel model = new("test.recording");
        TrainingWindowSpecification trainingWindow = new(
            TrainingWindowMode.Rolling,
            2,
            3,
            MissingSessionBehavior.RejectWindow);
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 13), new(2025, 1, 13), 1, [1], trainingWindow),
            [Definition(model)]);

        WalkForwardResult result = await Coordinator.ExecuteAsync(request, CancellationToken.None);

        WalkForwardOriginResult origin = Assert.Single(result.Origins);
        Assert.Equal(WalkForwardOriginStatus.TrainingWindowRejected, origin.Status);
        Assert.Empty(model.Requests);
        Assert.Equal(ForecastStatus.InvalidInput, Assert.Single(Assert.Single(origin.ModelResults).Forecasts).Status);
        Assert.Contains("2025-01-10", Assert.Single(origin.Diagnostics).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExecuteAsync_RollingWindowAtFirstSupportedSessionRetainsInsufficientHistory()
    {
        UsEquityTradingCalendar calendar = new("NYSE");
        DateOnly originSession = calendar.FirstSupportedTradingSession;
        RecordingForecastModel model = new("test.calendar-boundary");
        MarketDataSnapshot snapshot = CreateSnapshot("rolling-at-calendar-start", [Bar(originSession, 100m)]);
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(originSession, originSession, 1, [1], RollingWindow(1, 20)),
            [Definition(model)],
            calendar);

        WalkForwardOriginResult origin = Assert.Single((await Coordinator.ExecuteAsync(request, CancellationToken.None)).Origins);

        Assert.Equal(WalkForwardOriginStatus.InsufficientHistory, origin.Status);
        Assert.Equal(AvailabilityAt(originSession), origin.InformationCutoffUtc);
        Assert.Equal(calendar.NextTradingSession(originSession), Assert.Single(origin.Targets).TargetSession);
        Assert.Equal("walkforward.training_window.calendar_history_insufficient", Assert.Single(origin.Diagnostics).Code);
        Assert.Empty(model.Requests);
    }

    [Fact]
    public async Task ExecuteAsync_RollingWindowShortlyAfterCalendarStartRetainsSameFailure()
    {
        UsEquityTradingCalendar calendar = new("NYSE");
        DateOnly[] sessions = CreateCalendarSessions(calendar, 3);
        RecordingForecastModel model = new("test.calendar-near-start");
        MarketDataSnapshot snapshot = CreateSnapshot("rolling-near-calendar-start", sessions.Select((session, index) => Bar(session, 100m + index)));
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(sessions[2], sessions[2], 1, [1], RollingWindow(1, 5)),
            [Definition(model)],
            calendar);

        WalkForwardOriginResult origin = Assert.Single((await Coordinator.ExecuteAsync(request, CancellationToken.None)).Origins);

        Assert.Equal(WalkForwardOriginStatus.InsufficientHistory, origin.Status);
        Assert.Equal("walkforward.training_window.calendar_history_insufficient", Assert.Single(origin.Diagnostics).Code);
        Assert.Empty(model.Requests);
        Assert.Equal(ForecastStatus.InsufficientHistory, Assert.Single(Assert.Single(origin.ModelResults).Forecasts).Status);
    }

    [Fact]
    public async Task ExecuteAsync_FirstCompleteRollingWindowAtCalendarStartExecutesNormally()
    {
        UsEquityTradingCalendar calendar = new("NYSE");
        DateOnly[] sessions = CreateCalendarSessions(calendar, 2);
        RecordingForecastModel model = new("test.first-complete-window");
        MarketDataSnapshot snapshot = CreateSnapshot("first-complete-rolling-window", sessions.Select((session, index) => Bar(session, 100m + index)));
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(sessions[1], sessions[1], 1, [1], RollingWindow(2, 2)),
            [Definition(model)],
            calendar);

        WalkForwardOriginResult origin = Assert.Single((await Coordinator.ExecuteAsync(request, CancellationToken.None)).Origins);

        Assert.Equal(WalkForwardOriginStatus.Completed, origin.Status);
        Assert.Equal(ForecastStatus.Success, Assert.Single(Assert.Single(origin.ModelResults).Forecasts).Status);
        Assert.Equal(sessions, Assert.Single(model.Requests).TrainingObservations.Select(observation => observation.Bar.SessionDate));
    }

    [Fact]
    public async Task ExecuteAsync_RetainsEarlyCalendarFailuresAndContinuesAtFirstCompleteOrigin()
    {
        UsEquityTradingCalendar calendar = new("NYSE");
        DateOnly[] sessions = CreateCalendarSessions(calendar, 4);
        RecordingForecastModel model = new("test.calendar-history-progression");
        MarketDataSnapshot snapshot = CreateSnapshot("rolling-calendar-progression", sessions.Select((session, index) => Bar(session, 100m + index)));
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(sessions[0], sessions[3], 1, [1], RollingWindow(4, 4)),
            [Definition(model)],
            calendar);

        WalkForwardResult result = await Coordinator.ExecuteAsync(request, CancellationToken.None);

        Assert.Equal(sessions, result.Origins.Select(origin => origin.OriginSession));
        Assert.Equal(
            [WalkForwardOriginStatus.InsufficientHistory, WalkForwardOriginStatus.InsufficientHistory, WalkForwardOriginStatus.InsufficientHistory, WalkForwardOriginStatus.Completed],
            result.Origins.Select(origin => origin.Status));
        Assert.Equal(sessions, Assert.Single(model.Requests).TrainingObservations.Select(observation => observation.Bar.SessionDate));
    }

    [Fact]
    public async Task ExecuteAsync_DoesNotSilentlyShortenRollingWindowToAvailableCalendarHistory()
    {
        UsEquityTradingCalendar calendar = new("NYSE");
        DateOnly[] sessions = CreateCalendarSessions(calendar, 2);
        RecordingForecastModel model = new("test.no-short-window");
        MarketDataSnapshot snapshot = CreateSnapshot("no-short-rolling-window", sessions.Select((session, index) => Bar(session, 100m + index)));
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(sessions[1], sessions[1], 1, [1], RollingWindow(1, 3)),
            [Definition(model)],
            calendar);

        WalkForwardOriginResult origin = Assert.Single((await Coordinator.ExecuteAsync(request, CancellationToken.None)).Origins);

        Assert.Equal(WalkForwardOriginStatus.InsufficientHistory, origin.Status);
        Assert.Contains("lookback of 3 trading sessions", Assert.Single(origin.Diagnostics).Message, StringComparison.Ordinal);
        Assert.Empty(model.Requests);
        Assert.Equal(ForecastStatus.InsufficientHistory, Assert.Single(Assert.Single(origin.ModelResults).Forecasts).Status);
        Assert.Null(Assert.Single(Assert.Single(origin.ModelResults).Forecasts).PredictedAdjustedClose);
    }

    [Fact]
    public async Task ExecuteAsync_PreservesEveryModelAndHorizonForCalendarInsufficientHistory()
    {
        UsEquityTradingCalendar calendar = new("NYSE");
        DateOnly originSession = calendar.FirstSupportedTradingSession;
        RecordingForecastModel firstModel = new("test.z-model");
        RecordingForecastModel secondModel = new("test.a-model");
        MarketDataSnapshot snapshot = CreateSnapshot("all-calendar-history-outcomes", [Bar(originSession, 100m)]);
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(originSession, originSession, 1, [1, 2, 3], RollingWindow(1, 10)),
            [Definition(firstModel), Definition(secondModel)],
            calendar);

        WalkForwardOriginResult origin = Assert.Single((await Coordinator.ExecuteAsync(request, CancellationToken.None)).Origins);

        Assert.Equal(WalkForwardOriginStatus.InsufficientHistory, origin.Status);
        Assert.Equal(new[] { "test.a-model", "test.z-model" }, origin.ModelResults.Select(result => result.ModelIdentity.ModelIdentifier));
        Assert.All(origin.ModelResults, modelResult =>
        {
            Assert.Equal(WalkForwardModelExecutionStatus.NotInvoked, modelResult.ExecutionStatus);
            Assert.Equal(new[] { 1, 2, 3 }, modelResult.Forecasts.Select(forecast => forecast.Horizon.TradingDays));
            Assert.All(modelResult.Forecasts, forecast =>
            {
                Assert.Equal(ForecastStatus.InsufficientHistory, forecast.Status);
                Assert.Null(forecast.PredictedAdjustedClose);
                Assert.Contains(forecast.Diagnostics, diagnostic => diagnostic.Code == "walkforward.training_window.calendar_history_insufficient");
            });
        });

        Assert.Empty(firstModel.Requests);
        Assert.Empty(secondModel.Requests);
    }

    [Fact]
    public async Task ExecuteAsync_PermissiveGapsReachModelsWithoutImputation()
    {
        MarketDataSnapshot snapshot = CreateSnapshot(
            "permissive-gap",
            [Bar(new(2025, 1, 8), 100m), Bar(new(2025, 1, 10), 110m)]);
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(
                new(2025, 1, 10),
                new(2025, 1, 10),
                1,
                [1],
                new TrainingWindowSpecification(TrainingWindowMode.Expanding, 1, null, MissingSessionBehavior.AllowGapsWithoutImputation)),
            [Definition(new NaiveForecastModel()), Definition(new HistoricalDriftForecastModel())]);

        WalkForwardResult result = await Coordinator.ExecuteAsync(request, CancellationToken.None);

        WalkForwardOriginResult origin = Assert.Single(result.Origins);
        Assert.Equal(WalkForwardOriginStatus.Completed, origin.Status);
        Assert.Contains(origin.Diagnostics, diagnostic => diagnostic.Code == "walkforward.training_window.gaps_preserved");
        Assert.Equal(ForecastStatus.InvalidInput, origin.ModelResults.Single(model => model.ModelIdentity.ModelIdentifier == "baseline.drift").Forecasts[0].Status);
        Assert.Equal(ForecastStatus.Success, origin.ModelResults.Single(model => model.ModelIdentity.ModelIdentifier == "baseline.naive").Forecasts[0].Status);
    }

    [Fact]
    public async Task ExecuteAsync_InsufficientEligibleHistoryIsPreservedWithoutModelInvocation()
    {
        MarketDataSnapshot snapshot = CreateSnapshot(
            "insufficient-history",
            [
                Bar(new(2025, 1, 6), 100m, new DateTimeOffset(2025, 1, 9, 22, 0, 0, TimeSpan.Zero)),
                Bar(new(2025, 1, 8), 110m)
            ]);
        RecordingForecastModel model = new("test.recording");
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 8), 1, [1, 2],
                new TrainingWindowSpecification(TrainingWindowMode.Expanding, 2, null, MissingSessionBehavior.AllowGapsWithoutImputation)),
            [Definition(model)]);

        WalkForwardResult result = await Coordinator.ExecuteAsync(request, CancellationToken.None);

        WalkForwardOriginResult origin = Assert.Single(result.Origins);
        Assert.Equal(WalkForwardOriginStatus.InsufficientHistory, origin.Status);
        Assert.Empty(model.Requests);
        Assert.Equal(2, Assert.Single(origin.ModelResults).Forecasts.Length);
        Assert.All(origin.ModelResults[0].Forecasts, forecast => Assert.Equal(ForecastStatus.InsufficientHistory, forecast.Status));
    }

    [Fact]
    public async Task ExecuteAsync_MissingOriginObservationIsRecordedForEveryModelAndHorizon()
    {
        MarketDataSnapshot snapshot = CreateSnapshot(
            "missing-origin",
            [Bar(new(2025, 1, 7), 100m), Bar(new(2025, 1, 9), 110m)]);
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 8), 1, [1, 2]),
            [Definition(new NaiveForecastModel()), Definition(new HistoricalDriftForecastModel())]);

        WalkForwardResult result = await Coordinator.ExecuteAsync(request, CancellationToken.None);

        WalkForwardOriginResult origin = Assert.Single(result.Origins);
        Assert.Equal(WalkForwardOriginStatus.OriginUnavailable, origin.Status);
        Assert.Null(origin.InformationCutoffUtc);
        Assert.Equal(2, origin.ModelResults.Length);
        Assert.All(origin.ModelResults, modelResult =>
        {
            Assert.Equal(WalkForwardModelExecutionStatus.NotInvoked, modelResult.ExecutionStatus);
            Assert.Equal(2, modelResult.Forecasts.Length);
            Assert.All(modelResult.Forecasts, forecast => Assert.Equal(ForecastStatus.InvalidInput, forecast.Status));
        });
        Assert.Equal("walkforward.origin.observation_missing", Assert.Single(origin.Diagnostics).Code);
    }

    [Fact]
    public async Task ExecuteAsync_UsesExactOriginBarAvailabilityAndBarProvenanceOverridesSnapshot()
    {
        DateTimeOffset originAvailability = new(2025, 1, 8, 15, 43, 12, TimeSpan.Zero);
        MarketDataSnapshot snapshot = CreateSnapshot(
            "origin-cutoff",
            [Bar(new(2025, 1, 8), 110m, originAvailability)],
            snapshotAvailability: new DateTimeOffset(2025, 1, 8, 22, 0, 0, TimeSpan.Zero));
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 8), 1, [1]),
            [Definition(new NaiveForecastModel())]);

        WalkForwardResult result = await Coordinator.ExecuteAsync(request, CancellationToken.None);

        Assert.Equal(originAvailability, Assert.Single(result.Origins).InformationCutoffUtc);
    }

    [Fact]
    public async Task ExecuteAsync_UnknownBarAvailabilityDoesNotFallBackToSnapshotTimestamp()
    {
        MarketDataSnapshot snapshot = CreateSnapshot(
            "unknown-origin-availability",
            [UnknownAvailabilityBar(new(2025, 1, 8), 110m)],
            snapshotAvailability: new DateTimeOffset(2025, 1, 8, 22, 0, 0, TimeSpan.Zero));
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 8), 1, [1]),
            [Definition(new NaiveForecastModel())]);

        WalkForwardResult result = await Coordinator.ExecuteAsync(request, CancellationToken.None);

        WalkForwardOriginResult origin = Assert.Single(result.Origins);
        Assert.Equal(WalkForwardOriginStatus.OriginUnavailable, origin.Status);
        Assert.Null(origin.InformationCutoffUtc);
        Assert.Equal("walkforward.origin.availability_unknown", Assert.Single(origin.Diagnostics).Code);
    }

    [Fact]
    public async Task ExecuteAsync_OriginWithoutAdjustedCloseIsPreservedAsUnavailable()
    {
        MarketDataSnapshot snapshot = CreateSnapshot(
            "origin-without-adjusted-close",
            [BarWithoutAdjustedClose(new(2025, 1, 8), 110m)]);
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 8), 1, [1]),
            [Definition(new NaiveForecastModel())]);

        WalkForwardResult result = await Coordinator.ExecuteAsync(request, CancellationToken.None);

        WalkForwardOriginResult origin = Assert.Single(result.Origins);
        Assert.Equal(WalkForwardOriginStatus.OriginUnavailable, origin.Status);
        Assert.Null(origin.InformationCutoffUtc);
        Assert.Equal("walkforward.origin.adjusted_close_unavailable", Assert.Single(origin.Diagnostics).Code);
    }

    [Fact]
    public async Task ExecuteAsync_ExcludesHistoricalObservationsAvailableAfterOriginCutoff()
    {
        DateTimeOffset delayedAvailability = new(2025, 1, 9, 22, 0, 0, TimeSpan.Zero);
        MarketDataSnapshot snapshot = CreateSnapshot(
            "future-availability",
            [
                Bar(new(2025, 1, 6), 100m),
                Bar(new(2025, 1, 7), 1_000m, delayedAvailability),
                Bar(new(2025, 1, 8), 110m)
            ]);
        RecordingForecastModel model = new("test.recording");
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 8), 1, [1]),
            [Definition(model)]);

        await Coordinator.ExecuteAsync(request, CancellationToken.None);

        ForecastModelRequest modelRequest = Assert.Single(model.Requests);
        Assert.DoesNotContain(modelRequest.TrainingObservations, observation => observation.Bar.SessionDate == new DateOnly(2025, 1, 7));
        Assert.All(modelRequest.TrainingObservations, observation => Assert.True(observation.DataAvailableAtUtc <= modelRequest.OriginInformationCutoffUtc));
    }

    [Fact]
    public async Task ExecuteAsync_ExcludesHistoricalRowsWithoutAnAdjustedClose()
    {
        MarketDataSnapshot snapshot = CreateSnapshot(
            "missing-historical-adjusted-close",
            [
                Bar(new(2025, 1, 6), 100m),
                BarWithoutAdjustedClose(new(2025, 1, 7), 105m),
                Bar(new(2025, 1, 8), 110m)
            ]);
        RecordingForecastModel model = new("test.recording");
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 8), 1, [1]),
            [Definition(model)]);

        WalkForwardResult result = await Coordinator.ExecuteAsync(request, CancellationToken.None);

        ForecastModelRequest modelRequest = Assert.Single(model.Requests);
        Assert.DoesNotContain(modelRequest.TrainingObservations, observation => observation.Bar.SessionDate == new DateOnly(2025, 1, 7));
        Assert.Contains(Assert.Single(result.Origins).Diagnostics, diagnostic => diagnostic.Code == "walkforward.training_window.gaps_preserved");
    }

    [Fact]
    public async Task ExecuteAsync_DelayedHistoricalRevisionCannotChangeEarlierForecast()
    {
        MarketDataSnapshot original = CreateSnapshot(
            "revision-original",
            [Bar(new(2025, 1, 6), 100m), Bar(new(2025, 1, 7), 105m), Bar(new(2025, 1, 8), 110m)]);
        MarketDataSnapshot revised = CreateSnapshot(
            "revision-delayed",
            [
                Bar(new(2025, 1, 6), 100m),
                Bar(new(2025, 1, 7), 9_999m, new DateTimeOffset(2025, 1, 9, 22, 0, 0, TimeSpan.Zero), "revision-2"),
                Bar(new(2025, 1, 8), 110m)
            ]);
        WalkForwardSpecification specification = CreateSpecification(
            new(2025, 1, 8),
            new(2025, 1, 8),
            1,
            [1],
            new TrainingWindowSpecification(TrainingWindowMode.Expanding, 1, null, MissingSessionBehavior.AllowGapsWithoutImputation));

        WalkForwardResult originalResult = await Coordinator.ExecuteAsync(
            CreateRequest(original, specification, [Definition(new HistoricalDriftForecastModel())]),
            CancellationToken.None);
        WalkForwardResult revisedResult = await Coordinator.ExecuteAsync(
            CreateRequest(revised, specification, [Definition(new HistoricalDriftForecastModel())]),
            CancellationToken.None);

        Assert.Equal(ForecastStatus.Success, Assert.Single(Assert.Single(originalResult.Origins).ModelResults).Forecasts[0].Status);
        Assert.Equal(ForecastStatus.InvalidInput, Assert.Single(Assert.Single(revisedResult.Origins).ModelResults).Forecasts[0].Status);
        Assert.Null(Assert.Single(Assert.Single(revisedResult.Origins).ModelResults).Forecasts[0].PredictedAdjustedClose);
        Assert.Contains(Assert.Single(revisedResult.Origins).Diagnostics, diagnostic => diagnostic.Code == "walkforward.training_window.gaps_preserved");
    }

    [Fact]
    public async Task ExecuteAsync_FutureObservationsDoNotChangeEarlierForecasts()
    {
        MarketDataSnapshot original = CreateSnapshot(
            "future-prices-original",
            [
                Bar(new(2025, 1, 6), 100m),
                Bar(new(2025, 1, 7), 105m),
                Bar(new(2025, 1, 8), 110m),
                Bar(new(2025, 1, 9), 115m),
                Bar(new(2025, 1, 10), 120m)
            ]);
        MarketDataSnapshot mutated = CreateSnapshot(
            "future-prices-mutated",
            [
                Bar(new(2025, 1, 6), 100m),
                Bar(new(2025, 1, 7), 105m),
                Bar(new(2025, 1, 8), 110m),
                Bar(new(2025, 1, 9), 50_000m),
                Bar(new(2025, 1, 10), 1m)
            ]);
        WalkForwardSpecification specification = CreateSpecification(new(2025, 1, 8), new(2025, 1, 8), 1, [1, 2]);

        WalkForwardResult originalResult = await Coordinator.ExecuteAsync(
            CreateRequest(original, specification, [Definition(new NaiveForecastModel())]),
            CancellationToken.None);
        WalkForwardResult mutatedResult = await Coordinator.ExecuteAsync(
            CreateRequest(mutated, specification, [Definition(new NaiveForecastModel())]),
            CancellationToken.None);

        ForecastHorizonResult[] originalForecasts = Assert.Single(Assert.Single(originalResult.Origins).ModelResults).Forecasts.ToArray();
        ForecastHorizonResult[] mutatedForecasts = Assert.Single(Assert.Single(mutatedResult.Origins).ModelResults).Forecasts.ToArray();
        Assert.Equal(originalForecasts.Select(forecast => forecast.TargetSession), mutatedForecasts.Select(forecast => forecast.TargetSession));
        Assert.Equal(originalForecasts.Select(forecast => forecast.PredictedAdjustedClose), mutatedForecasts.Select(forecast => forecast.PredictedAdjustedClose));
        Assert.All(mutatedForecasts, forecast => Assert.Equal(110m, forecast.PredictedAdjustedClose));
    }

    [Fact]
    public async Task ExecuteAsync_ChangingActualPriceAtTargetDoesNotChangeEarlierForecast()
    {
        MarketDataSnapshot original = CreateSnapshot(
            "target-price-original",
            [Bar(new(2025, 1, 6), 100m), Bar(new(2025, 1, 7), 105m), Bar(new(2025, 1, 8), 110m), Bar(new(2025, 1, 9), 115m)]);
        MarketDataSnapshot mutated = CreateSnapshot(
            "target-price-mutated",
            [Bar(new(2025, 1, 6), 100m), Bar(new(2025, 1, 7), 105m), Bar(new(2025, 1, 8), 110m), Bar(new(2025, 1, 9), 50_000m)]);
        WalkForwardSpecification specification = CreateSpecification(new(2025, 1, 8), new(2025, 1, 8), 1, [1]);

        WalkForwardResult originalResult = await Coordinator.ExecuteAsync(
            CreateRequest(original, specification, [Definition(new NaiveForecastModel())]),
            CancellationToken.None);
        WalkForwardResult mutatedResult = await Coordinator.ExecuteAsync(
            CreateRequest(mutated, specification, [Definition(new NaiveForecastModel())]),
            CancellationToken.None);

        ForecastHorizonResult originalForecast = Assert.Single(Assert.Single(originalResult.Origins).ModelResults).Forecasts[0];
        ForecastHorizonResult mutatedForecast = Assert.Single(Assert.Single(mutatedResult.Origins).ModelResults).Forecasts[0];
        Assert.Equal(new DateOnly(2025, 1, 9), mutatedForecast.TargetSession);
        Assert.Equal(originalForecast.PredictedAdjustedClose, mutatedForecast.PredictedAdjustedClose);
        Assert.Equal(110m, mutatedForecast.PredictedAdjustedClose);
    }

    [Fact]
    public async Task ExecuteAsync_ProvidesOnlyPointInTimeTrainingDataAndKeepsConfigurationFixed()
    {
        MarketDataSnapshot snapshot = CreateSnapshot(
            "isolated-input",
            [
                Bar(new(2025, 1, 6), 100m),
                Bar(new(2025, 1, 7), 105m),
                Bar(new(2025, 1, 8), 110m),
                Bar(new(2025, 1, 9), 115m)
            ]);
        RecordingForecastModel model = new("test.recorder");
        RecordingForecastModel comparisonModel = new("test.comparison");
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 9), 1, [1]),
            [Definition(model), Definition(comparisonModel)],
            randomSeed: 42);

        await Coordinator.ExecuteAsync(request, CancellationToken.None);

        Assert.Equal(2, model.Requests.Count);
        Assert.Equal(model.Requests.Count, comparisonModel.Requests.Count);
        for (int requestIndex = 0; requestIndex < model.Requests.Count; requestIndex++)
        {
            ForecastModelRequest modelRequest = model.Requests[requestIndex];
            ForecastModelRequest comparisonRequest = comparisonModel.Requests[requestIndex];
            Assert.Equal(modelRequest.OriginSession, comparisonRequest.OriginSession);
            Assert.Equal(modelRequest.OriginInformationCutoffUtc, comparisonRequest.OriginInformationCutoffUtc);
            Assert.Equal(modelRequest.Targets.ToArray(), comparisonRequest.Targets.ToArray());
            Assert.Equal(
                modelRequest.TrainingObservations.Select(observation => (observation.Bar.SessionDate, observation.Bar.AdjustedClose, observation.DataAvailableAtUtc)),
                comparisonRequest.TrainingObservations.Select(observation => (observation.Bar.SessionDate, observation.Bar.AdjustedClose, observation.DataAvailableAtUtc)));
            Assert.All(modelRequest.TrainingObservations, observation =>
            {
                Assert.True(observation.Bar.SessionDate <= modelRequest.OriginSession);
                Assert.True(observation.DataAvailableAtUtc <= modelRequest.OriginInformationCutoffUtc);
            });
            Assert.Equal(modelRequest.OriginSession, modelRequest.TrainingObservations[^1].Bar.SessionDate);
            Assert.Equal("{}", modelRequest.ModelConfiguration.CanonicalJson);
            Assert.Equal((long?)42, modelRequest.RandomSeed);
            Assert.DoesNotContain(modelRequest.Targets, target => modelRequest.TrainingObservations.Any(
                observation => observation.Bar.SessionDate == target.TargetSession));
        }

        Assert.DoesNotContain(
            typeof(ForecastModelRequest).GetProperties(),
            property => property.Name.Contains("Outcome", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ExecuteAsync_RecordsModelExceptionsAndContinuesWithRemainingModelsAndOrigins()
    {
        MarketDataSnapshot snapshot = CreateSnapshot(
            "model-failure",
            [Bar(new(2025, 1, 8), 110m), Bar(new(2025, 1, 9), 115m)]);
        RecordingForecastModel succeedingModel = new("test.succeeds");
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 9), 1, [1, 2]),
            [Definition(succeedingModel), Definition(new ThrowingForecastModel())]);

        WalkForwardResult result = await Coordinator.ExecuteAsync(request, CancellationToken.None);

        Assert.Equal(new[] { "test.fails", "test.succeeds" }, result.ModelIdentities.Select(identity => identity.ModelIdentifier));
        Assert.Equal(2, succeedingModel.Requests.Count);
        Assert.All(result.Origins, origin =>
        {
            WalkForwardModelResult failed = origin.ModelResults[0];
            Assert.Equal(WalkForwardModelExecutionStatus.ModelFailure, failed.ExecutionStatus);
            Assert.Equal(2, failed.Forecasts.Length);
            Assert.All(failed.Forecasts, forecast => Assert.Equal(ForecastStatus.ModelFailure, forecast.Status));
            Assert.Equal(WalkForwardModelExecutionStatus.Completed, origin.ModelResults[1].ExecutionStatus);
        });
    }

    [Fact]
    public async Task ExecuteAsync_RejectsIncorrectModelIdentityAndMissingHorizonResults()
    {
        MarketDataSnapshot snapshot = CreateSnapshot("invalid-model-results", [Bar(new(2025, 1, 8), 110m)]);
        WalkForwardRequest identityRequest = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 8), 1, [1]),
            [Definition(new InvalidResultModel("test.identity", InvalidResultMode.WrongIdentity))]);
        WalkForwardRequest missingHorizonRequest = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 8), 1, [1, 2]),
            [Definition(new InvalidResultModel("test.missing", InvalidResultMode.MissingHorizon))]);

        WalkForwardResult identityResult = await Coordinator.ExecuteAsync(identityRequest, CancellationToken.None);
        WalkForwardResult missingHorizonResult = await Coordinator.ExecuteAsync(missingHorizonRequest, CancellationToken.None);

        Assert.Equal(WalkForwardModelExecutionStatus.ModelFailure, Assert.Single(Assert.Single(identityResult.Origins).ModelResults).ExecutionStatus);
        Assert.Equal("walkforward.model.result_invalid", Assert.Single(Assert.Single(identityResult.Origins).ModelResults).Diagnostics[0].Code);
        Assert.Equal(2, Assert.Single(Assert.Single(missingHorizonResult.Origins).ModelResults).Forecasts.Length);
        Assert.All(Assert.Single(Assert.Single(missingHorizonResult.Origins).ModelResults).Forecasts, forecast => Assert.Equal(ForecastStatus.ModelFailure, forecast.Status));
    }

    [Fact]
    public async Task ExecuteAsync_PropagatesCancellationBeforeAndDuringExecution()
    {
        MarketDataSnapshot snapshot = CreateSnapshot("cancellation", [Bar(new(2025, 1, 8), 110m)]);
        WalkForwardRequest regularRequest = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 8), 1, [1]),
            [Definition(new NaiveForecastModel())]);
        using CancellationTokenSource beforeExecution = new();
        beforeExecution.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Coordinator.ExecuteAsync(regularRequest, beforeExecution.Token));

        using CancellationTokenSource duringExecution = new();
        WalkForwardRequest cancellingRequest = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 8), 1, [1]),
            [Definition(new CancellingForecastModel(duringExecution))]);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Coordinator.ExecuteAsync(cancellingRequest, duringExecution.Token));
    }

    [Fact]
    public async Task ExecuteAsync_IsDeterministicAndCultureIndependent()
    {
        MarketDataSnapshot snapshot = CreateSnapshot(
            "determinism",
            [Bar(new(2025, 1, 6), 100m), Bar(new(2025, 1, 7), 105m), Bar(new(2025, 1, 8), 110m), Bar(new(2025, 1, 9), 115m)]);
        WalkForwardRequest request = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 8), new(2025, 1, 9), 1, [1, 3]),
            [Definition(new HistoricalDriftForecastModel()), Definition(new NaiveForecastModel())],
            randomSeed: 7);
        WalkForwardResult first = await Coordinator.ExecuteAsync(request, CancellationToken.None);
        WalkForwardResult repeated = await Coordinator.ExecuteAsync(request, CancellationToken.None);
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        WalkForwardResult localized;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            localized = await Coordinator.ExecuteAsync(request, CancellationToken.None);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }

        Assert.Equal(Project(first), Project(repeated));
        Assert.Equal(Project(first), Project(localized));
    }

    [Fact]
    public async Task ExecuteAsync_RejectsInvalidOriginCalendarAndUnsupportedCalendarRange()
    {
        MarketDataSnapshot snapshot = CreateSnapshot("invalid-calendar", [Bar(new(2025, 1, 8), 110m)]);
        WalkForwardRequest weekendRequest = CreateRequest(
            snapshot,
            CreateSpecification(new(2025, 1, 11), new(2025, 1, 13), 1, [1]),
            [Definition(new NaiveForecastModel())]);
        await Assert.ThrowsAsync<ArgumentException>(() => Coordinator.ExecuteAsync(weekendRequest, CancellationToken.None));

        UsEquityTradingCalendar calendar = new("NYSE");
        MarketDataSnapshot boundarySnapshot = CreateSnapshot("calendar-boundary", [Bar(new(1971, 1, 4), 100m)]);
        WalkForwardRequest supportedBoundary = CreateRequest(
            boundarySnapshot,
            CreateSpecification(new(1971, 1, 4), new(1971, 1, 4), 1, [1]),
            [Definition(new NaiveForecastModel())],
            calendar);
        WalkForwardResult boundaryResult = await Coordinator.ExecuteAsync(supportedBoundary, CancellationToken.None);
        Assert.Equal(new DateOnly(1971, 1, 5), Assert.Single(Assert.Single(boundaryResult.Origins).Targets).TargetSession);

        WalkForwardRequest unsupportedRequest = CreateRequest(
            snapshot,
            CreateSpecification(new(2201, 1, 4), new(2201, 1, 4), 1, [1], RollingWindow(1, 20)),
            [Definition(new NaiveForecastModel())],
            calendar);
        await Assert.ThrowsAsync<NotSupportedException>(() => Coordinator.ExecuteAsync(unsupportedRequest, CancellationToken.None));
    }

    [Fact]
    public void WalkForwardRequest_RejectsDuplicateModelsUnsupportedConfigurationAndInvalidCalendarIdentity()
    {
        MarketDataSnapshot snapshot = CreateSnapshot("invalid-request", [Bar(new(2025, 1, 8), 110m)]);
        WalkForwardSpecification specification = CreateSpecification(new(2025, 1, 8), new(2025, 1, 8), 1, [1]);
        RecordingForecastModel first = new("test.duplicate");
        RecordingForecastModel duplicate = new("test.duplicate");

        Assert.Throws<ArgumentException>(() => CreateRequest(snapshot, specification, [Definition(first), Definition(duplicate)]));
        Assert.Throws<ArgumentException>(() => CreateRequest(
            snapshot,
            specification,
            [new WalkForwardModelDefinition(first, new CanonicalJsonConfiguration("{\"parameter\":1}"))]));
        Assert.Throws<ArgumentException>(() => new WalkForwardRequest(
            snapshot,
            specification,
            [Definition(first)],
            new UsEquityTradingCalendar("NYSE"),
            "invalid calendar id",
            "1.0"));
    }

    private static WalkForwardRequest CreateRequest(
        MarketDataSnapshot snapshot,
        WalkForwardSpecification specification,
        IEnumerable<WalkForwardModelDefinition> models,
        UsEquityTradingCalendar? calendar = null,
        long? randomSeed = null) =>
        new(
            snapshot,
            specification,
            models,
            calendar ?? new UsEquityTradingCalendar("NYSE"),
            "test.nyse",
            "test-calendar-v1",
            randomSeed);

    private static TrainingWindowSpecification RollingWindow(int minimumObservationCount, int maximumLookbackTradingSessions) =>
        new(
            TrainingWindowMode.Rolling,
            minimumObservationCount,
            maximumLookbackTradingSessions,
            MissingSessionBehavior.AllowGapsWithoutImputation);

    private static DateOnly[] CreateCalendarSessions(UsEquityTradingCalendar calendar, int count)
    {
        DateOnly[] sessions = new DateOnly[count];
        sessions[0] = calendar.FirstSupportedTradingSession;
        for (int index = 1; index < sessions.Length; index++)
        {
            sessions[index] = calendar.NextTradingSession(sessions[index - 1]);
        }

        return sessions;
    }

    private static WalkForwardSpecification CreateSpecification(
        DateOnly originStart,
        DateOnly originEnd,
        int stride,
        int[] horizons,
        TrainingWindowSpecification? trainingWindow = null)
    {
        TrainingWindowSpecification effectiveTrainingWindow = trainingWindow
            ?? new TrainingWindowSpecification(TrainingWindowMode.Expanding, 1, null, MissingSessionBehavior.AllowGapsWithoutImputation);
        ForecastEvaluationSpecification evaluation = new(
            new DateOnly(2025, 1, 1),
            new DateOnly(2025, 12, 31),
            [ForecastMetric.MeanAbsoluteError],
            MissingOutcomePolicy.RetainAsUnscored,
            DirectionalAccuracyTiePolicy.CountAsIncorrect,
            RelativeMetricDenominatorPolicy.MarkUndefinedWhenNaiveMaeIsZero);
        return new WalkForwardSpecification(
            originStart,
            originEnd,
            stride,
            horizons.Select(horizon => new ForecastHorizon(horizon)),
            ForecastOriginCutoffPolicy.OriginAdjustedCloseAvailableAtUtc,
            effectiveTrainingWindow,
            evaluation);
    }

    private static WalkForwardModelDefinition Definition(IForecastModel model) =>
        new(model, CanonicalJsonConfiguration.Empty);

    private static MarketDataSnapshot CreateSnapshot(
        string snapshotId,
        IEnumerable<BarInput> inputs,
        DateTimeOffset? snapshotAvailability = null)
    {
        MarketDataProvenance snapshotProvenance = new(
            "synthetic",
            RetrievedAtUtc,
            PriceAdjustmentPolicy.Raw,
            snapshotAvailability,
            datasetId: "synthetic-dataset-v1");
        MarketBar[] bars = inputs
            .OrderBy(input => input.Session)
            .Select(input =>
            {
                MarketDataProvenance? provenance = input.IncludeBarProvenance
                    ? new MarketDataProvenance(
                        "synthetic",
                        RetrievedAtUtc,
                        PriceAdjustmentPolicy.Raw,
                        input.AvailableAtUtc,
                        datasetId: "synthetic-dataset-v1",
                        providerRevisionId: input.ProviderRevisionId)
                    : null;
                return new MarketBar(
                    Instrument,
                    input.Session,
                    input.Price,
                    input.Price,
                    input.Price,
                    input.Price,
                    input.AdjustedClose,
                    100m,
                    PriceAdjustmentPolicy.Raw,
                    provenance);
            })
            .ToArray();
        return new MarketDataSnapshot(
            snapshotId,
            Instrument,
            bars,
            snapshotProvenance,
            RetrievedAtUtc,
            "synthetic-dataset-v1");
    }

    private static BarInput Bar(DateOnly session, decimal price, DateTimeOffset? availableAtUtc = null, string? providerRevisionId = null) =>
        new(session, price, price, availableAtUtc ?? AvailabilityAt(session), true, providerRevisionId);

    private static BarInput UnknownAvailabilityBar(DateOnly session, decimal price) =>
        new(session, price, price, null, true, null);

    private static BarInput BarWithoutAdjustedClose(DateOnly session, decimal price) =>
        new(session, price, null, AvailabilityAt(session), true, null);

    private static DateTimeOffset AvailabilityAt(DateOnly session) =>
        new(session.Year, session.Month, session.Day, 22, 0, 0, TimeSpan.Zero);

    private static ForecastProjection[] Project(WalkForwardResult result) =>
        result.Origins
            .SelectMany(origin => origin.ModelResults.SelectMany(model => model.Forecasts.Select(forecast => new ForecastProjection(
                origin.OriginSession,
                origin.Status,
                origin.InformationCutoffUtc,
                model.ModelIdentity.ModelIdentifier,
                model.ExecutionStatus,
                forecast.Horizon.TradingDays,
                forecast.TargetSession,
                forecast.Status,
                forecast.PredictedAdjustedClose))))
            .ToArray();

    private sealed record BarInput(
        DateOnly Session,
        decimal Price,
        decimal? AdjustedClose,
        DateTimeOffset? AvailableAtUtc,
        bool IncludeBarProvenance,
        string? ProviderRevisionId);

    private sealed record ForecastProjection(
        DateOnly Origin,
        WalkForwardOriginStatus OriginStatus,
        DateTimeOffset? Cutoff,
        string ModelIdentifier,
        WalkForwardModelExecutionStatus ModelStatus,
        int Horizon,
        DateOnly Target,
        ForecastStatus ForecastStatus,
        decimal? Prediction);

    private sealed class RecordingForecastModel(string identifier) : IForecastModel
    {
        public ForecastModelIdentity Identity { get; } = new(identifier, "1.0");

        public List<ForecastModelRequest> Requests { get; } = [];

        public Task<ForecastModelResult> ForecastAsync(ForecastModelRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            decimal originPrice = request.TrainingObservations[^1].Bar.AdjustedClose!.Value;
            ForecastModelResult result = new(
                Identity,
                request.Instrument,
                request.OriginSession,
                request.OriginInformationCutoffUtc,
                request.Targets.Select(target => new ForecastHorizonResult(
                    target.Horizon,
                    target.TargetSession,
                    ForecastStatus.Success,
                    originPrice)));
            return Task.FromResult(result);
        }
    }

    private sealed class ThrowingForecastModel : IForecastModel
    {
        public ForecastModelIdentity Identity { get; } = new("test.fails", "1.0");

        public Task<ForecastModelResult> ForecastAsync(ForecastModelRequest request, CancellationToken cancellationToken) =>
            Task.FromException<ForecastModelResult>(new InvalidOperationException("synthetic failure"));
    }

    private enum InvalidResultMode
    {
        WrongIdentity,
        MissingHorizon,
    }

    private sealed class InvalidResultModel(string identifier, InvalidResultMode mode) : IForecastModel
    {
        public ForecastModelIdentity Identity { get; } = new(identifier, "1.0");

        public Task<ForecastModelResult> ForecastAsync(ForecastModelRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ForecastModelIdentity resultIdentity = mode == InvalidResultMode.WrongIdentity
                ? new ForecastModelIdentity("test.wrong-result", "1.0")
                : Identity;
            IEnumerable<ForecastTarget> targets = mode == InvalidResultMode.MissingHorizon
                ? request.Targets.Take(1)
                : request.Targets;
            ForecastModelResult result = new(
                resultIdentity,
                request.Instrument,
                request.OriginSession,
                request.OriginInformationCutoffUtc,
                targets.Select(target => new ForecastHorizonResult(
                    target.Horizon,
                    target.TargetSession,
                    ForecastStatus.Success,
                    request.TrainingObservations[^1].Bar.AdjustedClose!.Value)));
            return Task.FromResult(result);
        }
    }

    private sealed class CancellingForecastModel(CancellationTokenSource cancellation) : IForecastModel
    {
        public ForecastModelIdentity Identity { get; } = new("test.cancels", "1.0");

        public Task<ForecastModelResult> ForecastAsync(ForecastModelRequest request, CancellationToken cancellationToken)
        {
            cancellation.Cancel();
            return Task.FromCanceled<ForecastModelResult>(cancellationToken);
        }
    }
}
