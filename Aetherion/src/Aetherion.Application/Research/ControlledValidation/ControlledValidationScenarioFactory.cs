using System.Collections.Immutable;
using System.Globalization;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.MarketData.Calendars;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Models;
using Aetherion.Research.Specifications;

namespace Aetherion.Application.Research;

public static class ControlledValidationScenarioFactory
{
    public static readonly ImmutableArray<string> DefaultScenarioIds =
    [
        "constant-price",
        "linear-trend",
        "harmonic-signal",
        "regime-change",
        "deterministic-noise",
        "missing-availability"
    ];

    public const string ScenarioVersion = "1.0";
    public const string CalendarIdentifier = "NYSE";
    public const string CalendarVersion = "1.0";
    public const string SessionPolicyVersion = "1.0";
    public const long NoiseSeed = 20240617;

    private const int SessionCount = 180;
    private const int OriginEndIndex = 120;
    private const int OriginStride = 5;
    private const int MinimumTrainingObservations = 60;
    private static readonly DateTimeOffset RetrievedAtUtc = new(2024, 12, 31, 23, 59, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset EvaluationAsOfUtc = new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly decimal[] HarmonicCycle =
    [
        0m, 0.309016994m, 0.587785252m, 0.809016994m, 0.951056516m,
        1m, 0.951056516m, 0.809016994m, 0.587785252m, 0.309016994m,
        0m, -0.309016994m, -0.587785252m, -0.809016994m, -0.951056516m,
        -1m, -0.951056516m, -0.809016994m, -0.587785252m, -0.309016994m
    ];

    public static ValidationScenario Create(string identifier, long? generatorSeed = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        string normalized = identifier.Trim().ToLowerInvariant();
        if (!DefaultScenarioIds.Contains(normalized, StringComparer.Ordinal))
        {
            throw new ArgumentException($"Unsupported validation scenario '{identifier}'.", nameof(identifier));
        }

        if (generatorSeed.HasValue && normalized != "deterministic-noise")
        {
            throw new ArgumentException("A generator seed can be overridden only for the deterministic-noise scenario.", nameof(generatorSeed));
        }

        long? seed = normalized == "deterministic-noise" ? generatorSeed ?? NoiseSeed : null;
        if (seed == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(generatorSeed), "The xorshift64star generator requires a nonzero seed.");
        }

        UsEquityTradingCalendar calendar = new(CalendarIdentifier);
        DateOnly[] sessions = CreateSessions(calendar, SessionCount);
        Instrument instrument = new("A1.6.SYNTHETIC", "A16S", CalendarIdentifier, "USD");
        decimal[] prices = CreatePrices(normalized, seed);
        ImmutableSortedDictionary<string, string> parameters = CreateParameters(normalized, seed);
        MarketDataProvenance snapshotProvenance = new(
            "aetherion.synthetic.controlled-validation",
            RetrievedAtUtc,
            PriceAdjustmentPolicy.Raw,
            datasetId: $"a1.6.{normalized}");
        MarketBar[] allBars = sessions.Select((session, index) => CreateBar(
            instrument,
            session,
            prices[index],
            normalized,
            index,
            sessions,
            snapshotProvenance)).ToArray();
        MarketBar[] forecastBars = normalized == "missing-availability"
            ? allBars.Where((_, index) => index is not 35 and not 36).ToArray()
            : allBars;
        MarketBar[] outcomeBars = normalized == "missing-availability"
            ? allBars.Where((_, index) => index != 95).Select((bar, index) =>
            {
                int originalIndex = index < 95 ? index : index + 1;
                return CreateOutcomeBar(instrument, sessions[originalIndex], prices[originalIndex], normalized, originalIndex, snapshotProvenance);
            }).ToArray()
            : allBars;
        MarketDataSnapshot forecastSnapshot = new(
            $"a1.6-{normalized}-snapshot",
            instrument,
            forecastBars,
            snapshotProvenance,
            RetrievedAtUtc,
            "controlled-validation-v1");
        MarketDataSnapshot outcomeSnapshot = new(
            forecastSnapshot.SnapshotId,
            instrument,
            outcomeBars,
            snapshotProvenance,
            RetrievedAtUtc,
            "controlled-validation-v1");

        bool isAvailabilityScenario = normalized == "missing-availability";
        int originStartIndex = isAvailabilityScenario ? 15 : 70;
        DateOnly originStart = sessions[originStartIndex];
        DateOnly originEnd = sessions[OriginEndIndex];
        DateOnly evaluationStart = calendar.AddTradingSessions(originStart, 1);
        DateOnly evaluationEnd = calendar.AddTradingSessions(originEnd, 10);
        ForecastEvaluationSpecification evaluation = new(
            evaluationStart,
            evaluationEnd,
            [
                ForecastMetric.MeanAbsoluteError,
                ForecastMetric.RootMeanSquaredError,
                ForecastMetric.DirectionalAccuracy,
                ForecastMetric.RelativeMaeVsNaive
            ],
            MissingOutcomePolicy.RetainAsUnscored,
            DirectionalAccuracyTiePolicy.ExcludeFromDenominator,
            RelativeMetricDenominatorPolicy.MarkUndefinedWhenNaiveMaeIsZero);
        TrainingWindowSpecification trainingWindow = isAvailabilityScenario
            ? new TrainingWindowSpecification(
                TrainingWindowMode.Rolling,
                MinimumTrainingObservations,
                maximumLookbackTradingSessions: 80,
                MissingSessionBehavior.AllowGapsWithoutImputation)
            : new TrainingWindowSpecification(
                TrainingWindowMode.Expanding,
                MinimumTrainingObservations,
                maximumLookbackTradingSessions: null,
                MissingSessionBehavior.RejectWindow);
        WalkForwardSpecification walkForward = new(
            originStart,
            originEnd,
            OriginStride,
            [new ForecastHorizon(1), new ForecastHorizon(5), new ForecastHorizon(10)],
            ForecastOriginCutoffPolicy.OriginAdjustedCloseAvailableAtUtc,
            trainingWindow,
            evaluation);
        CanonicalJsonConfiguration harmonicConfiguration = TensorSpaceHarmonicForecastConfiguration.Default.ToCanonicalConfiguration();
        WalkForwardModelDefinition[] models =
        [
            new(new NaiveForecastModel(), CanonicalJsonConfiguration.Empty),
            new(new HistoricalDriftForecastModel(), CanonicalJsonConfiguration.Empty),
            new(new TensorSpaceHarmonicForecastModel(), harmonicConfiguration)
        ];
        WalkForwardRequest request = new(
            forecastSnapshot,
            walkForward,
            models,
            calendar,
            CalendarIdentifier,
            CalendarVersion,
            seed);

        DateOnly regimeStart = normalized == "regime-change" ? sessions[90] : default;
        return new ValidationScenario(
            normalized,
            ScenarioVersion,
            GetPurpose(normalized),
            parameters,
            seed,
            request,
            outcomeSnapshot,
            regimeStart,
            normalized is "constant-price" or "linear-trend");
    }

    private static DateOnly[] CreateSessions(UsEquityTradingCalendar calendar, int count)
    {
        DateOnly[] sessions = new DateOnly[count];
        DateOnly current = new(2024, 1, 2);
        for (int index = 0; index < count; index++)
        {
            while (!calendar.IsTradingSession(current))
            {
                current = current.AddDays(1);
            }

            sessions[index] = current;
            current = calendar.NextTradingSession(current);
        }

        return sessions;
    }

    private static decimal[] CreatePrices(string scenarioId, long? seed)
    {
        decimal[] prices = new decimal[SessionCount];
        ulong noiseState = unchecked((ulong)(seed ?? NoiseSeed));
        for (int index = 0; index < prices.Length; index++)
        {
            prices[index] = scenarioId switch
            {
                "constant-price" => 100m,
                "linear-trend" => 100m + (0.1m * index),
                "harmonic-signal" => 100m + (0.02m * index) + (3m * HarmonicCycle[index % HarmonicCycle.Length]),
                "regime-change" => index < 90 ? 100m + (0.08m * index) : 107.2m - (0.1m * (index - 90)),
                "deterministic-noise" => CreateNoisePrice(prices, index, ref noiseState),
                "missing-availability" => 100m + (0.03m * index) + (0.4m * HarmonicCycle[index % HarmonicCycle.Length]),
                _ => throw new ArgumentOutOfRangeException(nameof(scenarioId))
            };

            prices[index] = decimal.Round(prices[index], 8, MidpointRounding.ToEven);
            if (prices[index] <= 0m)
            {
                throw new InvalidOperationException("Synthetic validation prices must remain positive.");
            }
        }

        return prices;
    }

    private static decimal CreateNoisePrice(decimal[] prices, int index, ref ulong state)
    {
        if (index == 0)
        {
            return 100m;
        }

        long sample = (long)(NextNoise(ref state) % 2001UL) - 1000L;
        return prices[index - 1] + 0.02m + (sample / 10000m);
    }

    private static ulong NextNoise(ref ulong state)
    {
        state ^= state >> 12;
        state ^= state << 25;
        state ^= state >> 27;
        return unchecked(state * 2685821657736338717UL);
    }

    private static MarketBar CreateBar(
        Instrument instrument,
        DateOnly session,
        decimal price,
        string scenarioId,
        int index,
        DateOnly[] sessions,
        MarketDataProvenance snapshotProvenance)
    {
        DateTimeOffset? availableAtUtc = scenarioId == "missing-availability" && index == 85
            ? AtClose(sessions[95])
            : scenarioId == "missing-availability" && index == 100
                ? null
                : AtClose(session);
        MarketDataProvenance barProvenance = new(
            snapshotProvenance.SourceId,
            snapshotProvenance.RequireRetrievedAtUtc(),
            PriceAdjustmentPolicy.Raw,
            availableAtUtc,
            snapshotProvenance.DatasetId,
            $"{scenarioId}-revision-v1");
        return new MarketBar(instrument, session, price, price, price, price, price, 1_000m, PriceAdjustmentPolicy.Raw, barProvenance);
    }

    private static MarketBar CreateOutcomeBar(
        Instrument instrument,
        DateOnly session,
        decimal price,
        string scenarioId,
        int index,
        MarketDataProvenance snapshotProvenance)
    {
        DateTimeOffset? availableAtUtc = scenarioId == "missing-availability" && index == 90
            ? new DateTimeOffset(2025, 1, 2, 22, 0, 0, TimeSpan.Zero)
            : scenarioId == "missing-availability" && index == 91
                ? null
                : AtClose(session);
        MarketDataProvenance barProvenance = new(
            snapshotProvenance.SourceId,
            snapshotProvenance.RequireRetrievedAtUtc(),
            PriceAdjustmentPolicy.Raw,
            availableAtUtc,
            snapshotProvenance.DatasetId,
            $"{scenarioId}-revision-v1");
        return new MarketBar(instrument, session, price, price, price, price, price, 1_000m, PriceAdjustmentPolicy.Raw, barProvenance);
    }

    private static DateTimeOffset AtClose(DateOnly session) =>
        new(session.Year, session.Month, session.Day, 22, 0, 0, TimeSpan.Zero);

    private static ImmutableSortedDictionary<string, string> CreateParameters(string scenarioId, long? seed)
    {
        ImmutableSortedDictionary<string, string>.Builder parameters = ImmutableSortedDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        parameters.Add("sessionCount", SessionCount.ToString(CultureInfo.InvariantCulture));
        parameters.Add("originStartIndex", (scenarioId == "missing-availability" ? 15 : 70).ToString(CultureInfo.InvariantCulture));
        parameters.Add("originEndIndex", OriginEndIndex.ToString(CultureInfo.InvariantCulture));
        parameters.Add("originStrideTradingSessions", OriginStride.ToString(CultureInfo.InvariantCulture));
        parameters.Add("horizons", "1,5,10");

        switch (scenarioId)
        {
            case "constant-price":
                parameters.Add("adjustedClose", "100");
                break;
            case "linear-trend":
                parameters.Add("intercept", "100");
                parameters.Add("slopePerSession", "0.1");
                break;
            case "harmonic-signal":
                parameters.Add("level", "100");
                parameters.Add("trendPerSession", "0.02");
                parameters.Add("amplitude", "3");
                parameters.Add("frequencyCyclesPerSession", "0.05");
                parameters.Add("cycleTable", "harmonic-20-sample-v1");
                break;
            case "regime-change":
                parameters.Add("regimeChangeIndex", "90");
                parameters.Add("preChangeSlopePerSession", "0.08");
                parameters.Add("postChangeSlopePerSession", "-0.1");
                break;
            case "deterministic-noise":
                parameters.Add("generator", "xorshift64star-v1");
                parameters.Add("initialPrice", "100");
                parameters.Add("driftPerSession", "0.02");
                parameters.Add("noiseRange", "-0.1..0.1");
                parameters.Add("seed", seed!.Value.ToString(CultureInfo.InvariantCulture));
                break;
            case "missing-availability":
                parameters.Add("missingMarketSessions", "35,36");
                parameters.Add("delayedTrainingObservationIndex", "85");
                parameters.Add("unknownAvailabilityIndex", "100");
                parameters.Add("missingOutcomeIndex", "95");
                parameters.Add("delayedOutcomeIndex", "90");
                parameters.Add("unknownOutcomeIndex", "91");
                parameters.Add("trainingWindow", "rolling-80-minimum-60");
                parameters.Add("missingSessionBehavior", "allowGapsWithoutImputation");
                break;
        }

        return parameters.ToImmutable();
    }

    private static string GetPurpose(string scenarioId) => scenarioId switch
    {
        "constant-price" => "Check exact naive and drift behavior when the adjusted-close series is constant, and measure harmonic output without assuming its shape.",
        "linear-trend" => "Check analytical naive and historical-drift expectations at horizons 1, 5, and 10 on a deterministic linear path.",
        "harmonic-signal" => "Measure the fixed-frequency harmonic model on a positive signal with a known trend and 0.05-cycle/session component, without evaluation-period tuning.",
        "regime-change" => "Measure matched forecast behavior across a predetermined trend reversal beginning at the declared session.",
        "deterministic-noise" => "Check reproducible seeded synthetic noise and matched comparisons without assuming any model wins.",
        "missing-availability" => "Exercise missing sessions, delayed and unknown training availability, unavailable outcomes, early insufficient history, and rolling-window boundaries without imputation.",
        _ => throw new ArgumentOutOfRangeException(nameof(scenarioId))
    };
}