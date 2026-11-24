# A1.4 Forecast Evaluation

**Status:** Implemented as a deterministic, immutable, in-memory evaluation layer. Evaluation does not refit, select, tune, or invoke forecasting models. No evaluation artifact is persisted and no A1 experiment fingerprint is created.

## Architecture and identity

`Aetherion.Application.Research.ForecastEvaluationCoordinator` accepts a completed `WalkForwardResult`, an explicit outcome `MarketDataSnapshot`, and a non-default UTC `EvaluationAsOfUtc`. It resolves outcomes and assembles one evaluation input for every planned forecast, then calls the Research-owned `ForecastEvaluationCalculator`. Research owns immutable evaluation records, policy interpretation, calculations, aggregates, and matched-cohort comparisons. Domain, Analysis, TensorSpace, CLI, and persistence have no new evaluation responsibilities.

Each in-memory forecast evaluation identity carries instrument ID; model identifier, version, and optional implementation metadata; canonical model configuration; origin session and information cutoff; target session; and trading-session horizon. The walk-forward result retains the model configurations and exact positive origin adjusted close used at each origin. This is not a persisted A1 identity or experiment fingerprint. The A0 market-data content fingerprint is used only to compare snapshot contents.

## Snapshot compatibility and limitations

The supplied outcome snapshot must match the forecast snapshot's snapshot ID, instrument identity, adjustment policy, provenance source, dataset ID/version, and provider adjustment description. A different content fingerprint is accepted only with those checks and results in diagnostic `evaluation.snapshot.content_differs`. The explicitly supplied outcome values are used. A1.4 does not retain vintage data, reconstruct superseded prices, or prove that provider availability timestamps reflect what was historically knowable. Callers must inspect the diagnostic and source provenance; do not treat an A0 content fingerprint as an A1 experiment identity.

The outcome snapshot's adjusted close at the origin is never substituted for the saved forecast-origin price. The saved value is used for directional scoring, including when a compatible outcome snapshot contains a revised origin value. Target outcomes remain separate from the forecast ledger and are resolved only after model execution.

## Outcome resolution and target window

Effective availability is taken from bar-level provenance when present; otherwise the snapshot provenance applies. No timestamp is inferred from session date, market closing time, snapshot creation, retrieval time, file time, or the system clock. An outcome is scoreable only when its effective UTC availability is known and `OutcomeAvailableAtUtc <= EvaluationAsOfUtc`.

Outcome statuses are:

- `Available`: valid positive adjusted close and known availability at or before as-of.
- `Missing`: target session is absent from the outcome snapshot.
- `NotYetAvailable`: known availability is after as-of.
- `AvailabilityUnknown`: effective availability is unknown.
- `InvalidAdjustedClose`: available target has no valid positive adjusted close.
- `IncompatibleAdjustmentPolicy`: reserved explicit status for an incompatible target policy; compatible snapshots and the current `MarketDataSnapshot` contract normally prevent this per-bar mismatch.

Every forecast remains in the ledger. The evaluation specification's start/end target sessions are inclusive; out-of-window forecasts have `ExcludedFromEvaluationWindow` disposition and are not deleted. Failed/non-success forecasts and unavailable outcomes expose no scoreable observed price, absolute/squared error, or direction result. Outcome and forecast statuses remain separate dimensions, and stable diagnostic codes retain reasons.

`RetainAsUnscored` keeps unavailable in-window outcomes in the ledger and excludes them from numeric metrics. `RequireCompleteWindow` explicitly rejects metric calculation if any in-window outcome is unavailable; rows and coverage counts are still returned. Changing `EvaluationAsOfUtc` changes eligibility/metrics only, not forecasts.

## Metrics and numerical policy

Only metrics selected by the existing `ForecastEvaluationSpecification` are calculated.

- **MAE:** arithmetic mean of the materialized cohort's absolute predicted-minus-observed adjusted-close errors. The authoritative `ForecastMetricResult.Value` is a compensated `double` mean of the original decimal errors; each decimal-to-double conversion is finite and the final mean is rounded according to IEEE 754 binary64. Neumaier-style compensation reduces loss when cohort errors have different magnitudes. Exact zero is determined only by checking that every original decimal error equals `0m`, never from the rounded mean. A positive decimal error remains representable in `double` even when its cohort mean is below the smallest positive `decimal` (for example, errors `0m` and `1e-28m` produce a positive mean of `5e-29` in `Value`).
- **RMSE:** square root of the mean squared absolute error. Each decimal error is converted to finite `double`; a scaled sum-of-squares algorithm is used before the square root to reduce intermediate overflow/underflow. A non-finite result is an explicit numerical failure, never a successful NaN/infinity. The conversion means RMSE has `double` precision rather than exact decimal precision.
- **Directional accuracy:** predicted and observed changes are each measured against the same saved origin adjusted close and classified as down (-1), flat (0), or up (+1). The configured tie behavior is applied exactly: `CountAsIncorrect` treats any flat comparison as incorrect; `CountAsCorrectOnlyWhenBothFlat` counts equal directions including both-flat; `ExcludeFromDenominator` excludes rows where either direction is flat. Numerator and denominator are both reported.
- **Relative MAE versus naive:** for each model, intersect scoreable forecast keys with actual `baseline.naive` rows matching instrument, origin, origin cutoff, target, and horizon. Calculate both MAEs on that exact cohort, then divide model matched-cohort MAE by naive matched-cohort MAE. No naive forecast is synthesized. The value is descriptive, not statistical proof of superiority.

`ExactPriceValue` remains the optional decimal view and is never populated by converting the authoritative double back to decimal. It is present only when the decimal online-mean steps can be verified exact; it is null if decimal division rounds or underflows, even when the authoritative `Value` is a valid finite positive result. The decimal matched-MAE fields on `ForecastBaselineComparison` follow the same rule and may be null while a valid relative-MAE ratio is reported. This avoids claiming an exact decimal MAE that the decimal representation cannot hold.

An empty metric cohort is `UndefinedEmptyCohort` with denominator zero, not zero error. A non-empty all-zero cohort has MAE exactly zero. A zero naive denominator is classified from the underlying matched errors: it is `UndefinedZeroNaiveMae` or rejects evaluation as selected by the existing denominator policy only when every naive error is exactly zero. A positive but decimal-unrepresentable naive MAE uses its finite positive double mean and does not trigger the zero policy. A positive cohort mean that cannot be represented as finite positive double, or a non-finite ratio, is an explicit `NumericalFailure`; division by zero, epsilon substitution, and clamping are not used. If a naive forecast group is absent, comparison is explicitly `UnavailableNaiveBaseline`. Diagnostics and record ordering are culture-independent and deterministic.

## Aggregation and coverage

Aggregates are grouped by evaluation-window identity, instrument, full model identity/configuration, and horizon. Every aggregate reports total planned rows, successful and failed forecasts, available/missing/not-yet-available/unknown/invalid outcomes, scoreable rows, out-of-window rows, directionally scoreable rows, and matched naive rows. Baseline comparisons also expose model and naive scoreable counts, matched rows, model/naive forecast failures excluded from matching, other unmatched rows, and each side's matched MAE. Full coverage accompanies conditional matched performance, so a small successful subset cannot obscure failures.

## Reproducibility and interpretation limits

Identical completed walk-forward results, compatible outcome snapshot, as-of timestamp, evaluation policy, and supported runtime/numerical implementation produce equivalent ordered records, counts, aggregates, and stable diagnostics. No current time, random source, network, filesystem ordering, locale-dependent parsing, or scheduling affects evaluation. Floating-point RMSE/relative-MAE values are reproducible under the supported implementation but are not promised bitwise-identical across all runtimes/platforms.

Forecast horizons can overlap across origins, so errors are dependent. A1.4 does not compute confidence intervals, significance tests, bootstrap estimates, investment returns, model rankings, or trading results. It must not be used to refit, select, or tune a model against final holdout outcomes. Provider revision history and the truthfulness of availability timestamps remain external limitations.
