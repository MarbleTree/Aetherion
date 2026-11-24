using System.Collections.Immutable;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.Application.Research;

internal static class PointInTimeIsolationValidator
{
    public static async Task<ValidationCheckResult> ValidateAsync(
        ValidationScenario scenario,
        WalkForwardResult original,
        WalkForwardCoordinator coordinator,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(coordinator);
        cancellationToken.ThrowIfCancellationRequested();

        WalkForwardOriginResult[] eligibleOrigins = original.Origins
            .Where(origin => origin.InformationCutoffUtc.HasValue && origin.OriginAdjustedClose.HasValue)
            .OrderBy(origin => origin.OriginSession)
            .ToArray();
        bool requiresDelayedAvailability = scenario.Parameters.ContainsKey("delayedTrainingObservationIndex");
        bool requiresUnknownAvailability = scenario.Parameters.ContainsKey("unknownAvailabilityIndex");
        HashSet<DateOnly> testedFutureOrigins = [];
        HashSet<DateOnly> testedDelayedOrigins = [];
        HashSet<DateOnly> testedUnknownOrigins = [];
        WalkForwardOriginResult[] originsWithoutCutoff = original.Origins
            .Where(origin => !origin.InformationCutoffUtc.HasValue || !origin.OriginAdjustedClose.HasValue)
            .ToArray();
        HashSet<DateOnly> skippedOrigins = originsWithoutCutoff.Select(origin => origin.OriginSession).ToHashSet();
        Dictionary<string, int> skippedReasons = new(StringComparer.Ordinal);
        foreach (WalkForwardOriginResult _ in originsWithoutCutoff)
        {
            AddSkip(skippedReasons, "originEligibility:no known information cutoff or origin adjusted close");
        }

        int comparisons = 0;
        int mismatches = 0;

        foreach (WalkForwardOriginResult origin in eligibleOrigins)
        {
            cancellationToken.ThrowIfCancellationRequested();
            MarketDataSnapshot snapshot = scenario.ForecastRequest.Snapshot;
            DateTimeOffset cutoff = origin.InformationCutoffUtc!.Value;

            ImmutableArray<MarketBar> futureBars = snapshot.Bars
                .Where(bar => bar.SessionDate > origin.OriginSession && bar.AdjustedClose.HasValue)
                .OrderBy(bar => bar.SessionDate)
                .ToImmutableArray();
            if (futureBars.IsEmpty)
            {
                skippedOrigins.Add(origin.OriginSession);
                AddSkip(skippedReasons, "futurePrice:no adjusted-close bar exists after origin");
            }
            else
            {
                MarketDataSnapshot mutated = MutateBars(snapshot, futureBars.Select(bar => bar.SessionDate).ToHashSet());
                (int compared, int changed) = await CompareMutationAsync(
                    scenario,
                    original,
                    origin,
                    mutated,
                    coordinator,
                    cancellationToken).ConfigureAwait(false);
                testedFutureOrigins.Add(origin.OriginSession);
                comparisons += compared;
                mismatches += changed;
            }

            if (requiresDelayedAvailability)
            {
                ImmutableArray<MarketBar> delayedBars = FindHistoricalAvailabilityCandidates(scenario, snapshot, origin, cutoff, availableAfterCutoff: true);
                if (delayedBars.IsEmpty)
                {
                    skippedOrigins.Add(origin.OriginSession);
                    AddSkip(skippedReasons, "delayedAvailability:no in-window historical bar has known availability after cutoff");
                }
                else
                {
                    MarketDataSnapshot mutated = MutateBars(snapshot, delayedBars.Select(bar => bar.SessionDate).ToHashSet());
                    (int compared, int changed) = await CompareMutationAsync(
                        scenario,
                        original,
                        origin,
                        mutated,
                        coordinator,
                        cancellationToken).ConfigureAwait(false);
                    testedDelayedOrigins.Add(origin.OriginSession);
                    comparisons += compared;
                    mismatches += changed;
                }
            }

            if (requiresUnknownAvailability)
            {
                ImmutableArray<MarketBar> unknownBars = FindHistoricalAvailabilityCandidates(scenario, snapshot, origin, cutoff, availableAfterCutoff: false);
                if (unknownBars.IsEmpty)
                {
                    skippedOrigins.Add(origin.OriginSession);
                    AddSkip(skippedReasons, "unknownAvailability:no in-window historical bar has unknown availability");
                }
                else
                {
                    MarketDataSnapshot mutated = MutateBars(snapshot, unknownBars.Select(bar => bar.SessionDate).ToHashSet());
                    (int compared, int changed) = await CompareMutationAsync(
                        scenario,
                        original,
                        origin,
                        mutated,
                        coordinator,
                        cancellationToken).ConfigureAwait(false);
                    testedUnknownOrigins.Add(origin.OriginSession);
                    comparisons += compared;
                    mismatches += changed;
                }
            }
        }

        bool futureCoverageComplete = eligibleOrigins.Length > 0 && testedFutureOrigins.Count == eligibleOrigins.Length;
        bool delayedCoverageComplete = !requiresDelayedAvailability || testedDelayedOrigins.Count > 0;
        bool unknownCoverageComplete = !requiresUnknownAvailability || testedUnknownOrigins.Count > 0;
        ValidationCheckStatus status = mismatches > 0
            ? ValidationCheckStatus.Failed
            : futureCoverageComplete && delayedCoverageComplete && unknownCoverageComplete
                ? ValidationCheckStatus.Passed
                : ValidationCheckStatus.Inconclusive;

        string delayedCoverage = requiresDelayedAvailability
            ? testedDelayedOrigins.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : "NotApplicable";
        string unknownCoverage = requiresUnknownAvailability
            ? testedUnknownOrigins.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : "NotApplicable";
        string skipSummary = skippedReasons.Count == 0
            ? "none"
            : string.Join(" | ", skippedReasons.OrderBy(item => item.Key, StringComparer.Ordinal)
                .Select(item => $"{item.Key} x{item.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}"));
        string detail = string.Join("; ",
            $"eligibleOrigins={eligibleOrigins.Length}",
            $"futurePriceMutationOrigins={testedFutureOrigins.Count}",
            $"futurePriceMutationOriginSessions={FormatSessions(testedFutureOrigins)}",
            $"delayedAvailabilityMutationOrigins={delayedCoverage}",
            $"delayedAvailabilityMutationOriginSessions={FormatSessions(testedDelayedOrigins)}",
            $"unknownAvailabilityMutationOrigins={unknownCoverage}",
            $"unknownAvailabilityMutationOriginSessions={FormatSessions(testedUnknownOrigins)}",
            $"originsSkipped={skippedOrigins.Count}",
            $"skipReasons={skipSummary}",
            $"modelHorizonForecastComparisons={comparisons}",
            $"mismatches={mismatches}");

        return new ValidationCheckResult("pointInTimeIsolation", status, detail);
    }

    internal static bool OriginForecastsEqual(
        WalkForwardResult leftResult,
        WalkForwardResult rightResult,
        WalkForwardOriginResult left,
        WalkForwardOriginResult right,
        out int forecastComparisons,
        out int mismatches)
    {
        forecastComparisons = left.ModelResults.Sum(model => model.Forecasts.Length);
        mismatches = 0;
        bool equal = left.OriginSession == right.OriginSession
            && left.Status == right.Status
            && left.InformationCutoffUtc == right.InformationCutoffUtc
            && left.OriginAdjustedClose == right.OriginAdjustedClose
            && DiagnosticCodesEqual(left.Diagnostics, right.Diagnostics)
            && ModelConfigurationsEqual(leftResult.ModelConfigurations, rightResult.ModelConfigurations)
            && left.ModelResults.Length == right.ModelResults.Length;

        int modelCount = Math.Min(left.ModelResults.Length, right.ModelResults.Length);
        for (int modelIndex = 0; modelIndex < modelCount; modelIndex++)
        {
            WalkForwardModelResult leftModel = left.ModelResults[modelIndex];
            WalkForwardModelResult rightModel = right.ModelResults[modelIndex];
            bool modelEqual = leftModel.ModelIdentity.Equals(rightModel.ModelIdentity)
                && leftModel.ExecutionStatus == rightModel.ExecutionStatus
                && DiagnosticCodesEqual(leftModel.Diagnostics, rightModel.Diagnostics)
                && leftModel.Forecasts.Length == rightModel.Forecasts.Length;
            equal &= modelEqual;
            if (!modelEqual) mismatches++;

            int forecastCount = Math.Min(leftModel.Forecasts.Length, rightModel.Forecasts.Length);
            for (int forecastIndex = 0; forecastIndex < forecastCount; forecastIndex++)
            {
                ForecastHorizonResult leftForecast = leftModel.Forecasts[forecastIndex];
                ForecastHorizonResult rightForecast = rightModel.Forecasts[forecastIndex];
                bool forecastEqual = leftForecast.Horizon == rightForecast.Horizon
                    && leftForecast.TargetSession == rightForecast.TargetSession
                    && leftForecast.Status == rightForecast.Status
                    && leftForecast.PredictedAdjustedClose == rightForecast.PredictedAdjustedClose
                    && DiagnosticCodesEqual(leftForecast.Diagnostics, rightForecast.Diagnostics);
                equal &= forecastEqual;
                if (!forecastEqual) mismatches++;
            }
        }

        if (left.Targets.Length != right.Targets.Length
            || !left.Targets.SequenceEqual(right.Targets))
        {
            equal = false;
            mismatches++;
        }

        if (!ModelConfigurationsEqual(leftResult.ModelConfigurations, rightResult.ModelConfigurations))
        {
            mismatches++;
        }

        if (left.OriginSession != right.OriginSession
            || left.Status != right.Status
            || left.InformationCutoffUtc != right.InformationCutoffUtc
            || left.OriginAdjustedClose != right.OriginAdjustedClose
            || !DiagnosticCodesEqual(left.Diagnostics, right.Diagnostics))
        {
            mismatches++;
        }

        if (!equal && mismatches == 0)
        {
            mismatches = 1;
        }

        return equal;
    }

    private static async Task<(int Compared, int Mismatches)> CompareMutationAsync(
        ValidationScenario scenario,
        WalkForwardResult original,
        WalkForwardOriginResult origin,
        MarketDataSnapshot mutatedSnapshot,
        WalkForwardCoordinator coordinator,
        CancellationToken cancellationToken)
    {
        if (MarketDataSnapshotFingerprinter.Compute(scenario.ForecastRequest.Snapshot)
            == MarketDataSnapshotFingerprinter.Compute(mutatedSnapshot))
        {
            throw new InvalidOperationException("Point-in-time mutation did not change the market-data snapshot.");
        }

        WalkForwardRequest originalRequest = scenario.ForecastRequest;
        WalkForwardRequest mutatedRequest = new(
            mutatedSnapshot,
            originalRequest.Specification,
            originalRequest.Models,
            originalRequest.TradingCalendar,
            originalRequest.CalendarIdentifier,
            originalRequest.CalendarVersion,
            originalRequest.RandomSeed);
        WalkForwardResult mutated = await coordinator.ExecuteAsync(mutatedRequest, cancellationToken).ConfigureAwait(false);
        WalkForwardOriginResult? mutatedOrigin = mutated.Origins.SingleOrDefault(candidate => candidate.OriginSession == origin.OriginSession);
        if (mutatedOrigin is null)
        {
            return (original.Origins.Single(candidate => candidate.OriginSession == origin.OriginSession).ModelResults.Sum(model => model.Forecasts.Length), 1);
        }

        _ = OriginForecastsEqual(original, mutated, origin, mutatedOrigin, out int compared, out int mismatches);
        return (compared, mismatches);
    }

    private static ImmutableArray<MarketBar> FindHistoricalAvailabilityCandidates(
        ValidationScenario scenario,
        MarketDataSnapshot snapshot,
        WalkForwardOriginResult origin,
        DateTimeOffset cutoff,
        bool availableAfterCutoff)
    {
        DateOnly firstTrainingSession = scenario.ForecastRequest.Specification.TrainingWindow.Mode == TrainingWindowMode.Rolling
            ? scenario.ForecastRequest.TradingCalendar.AddTradingSessions(
                origin.OriginSession,
                -(scenario.ForecastRequest.Specification.TrainingWindow.MaximumLookbackTradingSessions!.Value - 1))
            : snapshot.Bars[0].SessionDate;
        return snapshot.Bars.Where(bar =>
        {
            if (!bar.AdjustedClose.HasValue
                || bar.SessionDate < firstTrainingSession
                || bar.SessionDate >= origin.OriginSession)
            {
                return false;
            }

            MarketDataProvenance provenance = bar.Provenance ?? snapshot.Provenance;
            return availableAfterCutoff
                ? provenance.DataAvailableAtUtc is DateTimeOffset availableAt && availableAt > cutoff
                : !provenance.DataAvailableAtUtc.HasValue;
        }).OrderBy(bar => bar.SessionDate).ToImmutableArray();
    }

    private static MarketDataSnapshot MutateBars(MarketDataSnapshot snapshot, HashSet<DateOnly> sessions)
    {
        int changed = 0;
        MarketBar[] bars = snapshot.Bars.Select(bar =>
        {
            if (!sessions.Contains(bar.SessionDate) || !bar.AdjustedClose.HasValue)
            {
                return bar;
            }

            decimal price = checked(bar.AdjustedClose.Value * 2m);
            if (price == bar.AdjustedClose.Value)
            {
                return bar;
            }

            changed++;
            return new MarketBar(
                bar.Instrument,
                bar.SessionDate,
                price,
                price,
                price,
                price,
                price,
                bar.Volume,
                bar.AdjustmentPolicy,
                bar.Provenance);
        }).ToArray();
        if (changed == 0)
        {
            throw new InvalidOperationException("Point-in-time mutation selected no price values to change.");
        }

        return new MarketDataSnapshot(
            snapshot.SnapshotId,
            snapshot.Instrument,
            bars,
            snapshot.Provenance,
            snapshot.CreatedAtUtc,
            snapshot.DatasetVersion);
    }

    private static bool ModelConfigurationsEqual(
        ImmutableArray<WalkForwardModelConfiguration> left,
        ImmutableArray<WalkForwardModelConfiguration> right) =>
        left.Length == right.Length && left.Zip(right).All(pair =>
            pair.First.ModelIdentity.Equals(pair.Second.ModelIdentity)
            && string.Equals(pair.First.Configuration.CanonicalJson, pair.Second.Configuration.CanonicalJson, StringComparison.Ordinal));

    private static bool DiagnosticCodesEqual(
        ImmutableArray<ForecastDiagnostic> left,
        ImmutableArray<ForecastDiagnostic> right) =>
        left.Select(diagnostic => diagnostic.Code).SequenceEqual(
            right.Select(diagnostic => diagnostic.Code),
            StringComparer.Ordinal);

    private static void AddSkip(Dictionary<string, int> skippedReasons, string reason)
    {
        skippedReasons.TryGetValue(reason, out int count);
        skippedReasons[reason] = count + 1;
    }

    private static string FormatSessions(IEnumerable<DateOnly> sessions) =>
        string.Join(',', sessions.Order().Select(session => session.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)));
}