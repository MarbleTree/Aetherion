# A1 Walk-Forward Execution Design

**Status:** A1.2 implements deterministic in-memory walk-forward execution, point-in-time training-window construction, and leakage-prevention tests. Outcome collection, scoring, persistence, and A1 fingerprinting remain unimplemented.

## Execution sequence

`Aetherion.Application.Research.WalkForwardCoordinator` creates the full origin/target schedule before invoking any model. The origin start and end must both be supported trading sessions. Origins advance by `OriginStrideTradingSessions` using `ITradingCalendar`; horizons are mapped by repeatedly requesting the next trading session. Weekends, holidays, and configured exceptional closures are therefore skipped, and unsupported calendar targets reject the run before model execution.

For each planned origin:

1. Require that the origin adjusted-close observation exists, has a supported adjustment policy, and has known effective source availability. Bar-level provenance takes precedence over snapshot provenance. The information cutoff is exactly that observation's `DataAvailableAtUtc`; retrieval/creation timestamps, session dates, market close times, and the current clock are never used as substitutes. An unavailable origin remains in the ledger with a reason and all model/horizon rows marked not invoked.
2. Select only observations for the snapshot instrument and calendar sessions at or before the origin whose adjusted close and adjustment policy are valid, whose effective availability is known, and whose availability is no later than the cutoff. The snapshot itself is never passed to a model.
3. Build the expected trading-session sequence with the configured calendar. An expanding window begins at the earliest adjusted-close observation eligible at this origin's cutoff, including history before the first evaluation origin. A rolling window includes exactly the configured number of trading sessions ending at the origin; missing bars do not extend it backward. Minimum history counts eligible observations, not scheduled sessions.
4. `RejectWindow` records an incomplete window and does not invoke models. `AllowGapsWithoutImputation` retains the missing-session schedule and passes only available observations. The drift model independently compares the supplied observations with the complete expected sequence and reports `InvalidInput` when any session is absent. No values are filled or interpolated.
5. Invoke each configured model sequentially in stable identity order with identical eligible observations, cutoff, origin, targets, training policy, and seed. A1.2's two baseline models accept only `{}` configuration; nonempty configurations are rejected before execution.
6. Validate every model result with `ForecastModelResult.ValidateFor`. Model exceptions and mismatched results become explicit per-horizon `ModelFailure` outcomes; other models and origins continue. Cancellation propagates as `OperationCanceledException`, and no completed ledger is returned.

The immutable `WalkForwardResult` is an in-memory, non-persisted ledger. It records snapshot ID, instrument, specification, calendar identity/version, stable model identities, every planned origin, each origin status/cutoff/diagnostic, and every model/horizon result including target and prediction when successful. It contains no future actual prices, outcomes, metrics, persistence schema, execution ID, or A1 fingerprint.

## Training-start and calendar semantics

The A1.0 `TrainingWindowSpecification` has no separate expanding-history start. A1.2 therefore uses the earliest adjusted-close observation that is point-in-time eligible for the current origin as the expanding start. This is an explicit fallback policy: it is not the first evaluation origin, and bars with unknown or later availability cannot move the start earlier. Rolling lookback counts calendar-derived trading sessions, including the origin; absent or unavailable sessions remain gaps or reject the window according to policy.

Every model request carries `TrainingSessionSequence` with the configured calendar identifier/version and every expected session in the selected window. The sequence may begin before the first supplied observation when the rolling window has missing leading sessions. The Research request accepts this representable gap, while historical drift still requires exact sequence/observation equality and returns `InvalidInput` for any missing session. Calendar identity/version are supplied with the `ITradingCalendar`; the current calendar interface does not expose a version property.

## Leakage evidence and limitations

Synthetic adversarial tests cover future-price mutation, target-price mutation, historical observations available after the cutoff, delayed historical revisions, model-input isolation, and fixed model configuration. Calendar/window tests cover weekends, the MLK holiday, an exceptional closure, one- and multi-session strides, expanding/rolling windows, strict/permissive gaps, insufficient history, missing origins, targets beyond available snapshot data, and supported calendar boundaries. Execution tests cover both baselines, ordering, deterministic reruns/culture, result validation, model exceptions, and cancellation.

A1.2 prevents look-ahead within the supplied snapshot and its supported effective-availability contracts. It does not reconstruct historical revisions: A0 snapshots hold one bar per session, not a complete vintage history. A late revision is excluded when its effective availability is after the cutoff, but the prior value cannot be recovered unless the source provides it separately. Remaining limitations include missing or inaccurate availability timestamps, incomplete corporate-action revision history, historical calendar exceptions absent from configured data, future multi-instrument survivorship bias, future hyperparameter-selection leakage, and differences between synthetic fixtures and provider data. No claim is made that timestamps alone prove source point-in-time correctness.

## Evaluation and inference (future work)

Only after forecasts are produced may a later milestone retrieve target adjusted closes and their actual availability timestamps. Outcomes must remain separate from forecasts; missing/not-yet-available outcomes must remain visible and unscored. Baseline comparisons must use matched origins, cutoffs, horizons, targets, and eligible training data. Hyperparameter/model selection must use pre-origin training/validation periods and never final holdout outcomes.

One-, two-, three-, or five-session forecasts can overlap across origins, so future evaluation errors will not be independent. Any confidence interval or significance method must model that dependence. A1.2 computes no accuracy metrics, significance tests, or other evaluation statistics.
