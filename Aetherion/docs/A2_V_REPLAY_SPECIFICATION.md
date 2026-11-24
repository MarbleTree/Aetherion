# Aetherion A2-V — Historical Forecast Replay Specification

**Status: Proposed; pending architecture review.** This is a future behavior contract. It does not change A1.7.2 configuration, model, or artifact schemas.

## Purpose and limits

A replay gives a user an inspectable historical forecast at one origin, then compares it with the next five calendar-mapped sessions. It reuses existing Aetherion model and evaluation paths. One replay is illustrative and cannot establish general forecast superiority, statistical independence, profitability, or point-in-time executability.

The default basis is the imported normalized adjusted close used by existing A1 models. The selected import's provider adjustment semantics and warnings are shown with every replay. The A1.8 SPY dataset is not a repository fixture; rights are unconfirmed, so replay data must be supplied locally under the user's authorization.

## Request

The application-level request should identify these existing values without introducing parallel Domain contracts:

| Field | Rule |
|---|---|
| Historical import ID and expected import research fingerprint | Required; loaded and verified by the existing import artifact store. No raw CSV path is a forecast input. |
| Instrument identifier and calendar identifier/version | Required and must exactly match the admitted import. Calendar targets come from that import; no silent default calendar. |
| Forecast origin | Optional. Omitted means the one-based N−5 admitted observation. An explicit origin is allowed only if its five target sessions exist in the declared calendar and are within the dataset's evaluation coverage. |
| Displayed model identity/version/configuration | Required and must match an installed A1 model and its canonical versioned configuration. The initial visible choices are the existing naive 1.0, drift 1.0, and harmonic model/configuration. |
| Training window | Required existing `TrainingWindowSpecification`; independent of chart display range. Existing minimum count, rolling/expanding mode, lookback, and missing-session behavior apply. |
| Forecast horizons | Fixed to trading-session horizons `[1, 2, 3, 4, 5]` for the default replay; not an arbitrary list in v1. |
| Price basis | Required and explicit. Initial supported value: normalized adjusted close with the imported `PriceAdjustmentPolicy`. Reject mismatches; do not silently substitute raw close. |
| Research availability mode | Required explicit `StrictPointInTime` or `Retrospective`. No automatic fallback. Existing policy and provenance guards remain authoritative. |
| Evaluation policies | Existing A1.4/A1.7.2 policies and tie/missing-outcome behavior; not UI-selectable overrides in the first version. |
| Chart display range | Optional view-only range; cannot affect origin, training, forecasts, or evaluation. |

A1.7.2 schema-v1 currently requires exactly the three installed model definitions. Therefore `DisplayedModel` identifies which verified outputs to graph, not a promise that the stored run executes only that model. A request outside the fixed supported model set is rejected. This constraint must be shown in UI/help text and reviewed before implementation.

## Default N−5 semantics

`N` is the count of admitted ordered bars with a positive normalized adjusted-close value. No row is sorted, repaired, interpolated, or invented by replay. For `N > 5`:

- Origin is admitted observation number `N−5` (one-based).
- Training-eligible history consists of observations 1 through `N−5`, subject to the existing calendar, availability mode, training-window policy, and model minimum.
- The five forecast targets are calendar sessions at horizons 1 through 5 after that origin.
- In a complete 500-session dataset, the origin is observation 495, eligible history is observations 1–495, and held-out actuals are observations 496–500.

For `N <= 5`, no origin exists and the request fails with an explicit insufficient-data diagnostic. If the five expected exchange sessions do not exactly correspond to the final five dataset observations because of a missing session or a calendar mismatch, retain each expected target identity and mark its actual outcome missing; never shift the origin or substitute the next observed row. The calendar's exceptional closures and supported-history limitations remain visible.

A shorter rolling window may use less than the full eligible prefix, but it may never include an observation after the origin. A longer chart range changes no training window. Insufficient history or rejected gaps remain explicit model/origin failures.

## Leakage boundary and execution order

1. Verify and admit the complete historical import, but do not hand evaluation-period outcomes to forecast model requests.
2. Determine origin, eligible training observations, and target dates from the import and calendar before model execution.
3. For each installed model, invoke existing Aetherion execution with one origin and all five targets. Model requests include only origin-eligible training observations, origin value, model configuration, and calendar target identities; they exclude future actual prices and any full-dataset derived feature.
4. Generate all five horizon predictions from that same origin. Do not update/re-fit after seeing a held-out actual. No training-window selection, normalization, model-parameter selection, frequency search, or feature calculation may inspect holdout values.
5. Finish and persist the research run. Reload it using existing artifact verification.
6. Only then join forecast ledger rows to evaluation ledger outcomes and verified bars by exact `(instrument, model, origin, horizon, target session)` identity. Compute chart indicators separately for display.

A test that changes only held-out prices must observe identical predictions for unchanged training data/configuration but changed evaluation values/errors where outcomes exist. Import and research fingerprints are expected to change when source data changes; the test must compare prediction content, not assert a false unchanged dataset fingerprint.

## Result contract

Return a presentation-neutral immutable replay view containing:

- Import ID, dataset research fingerprint/source checksum, research run ID/fingerprint, instrument, calendar identity/version, adjustment policy, source/provider identity, and provenance/readiness metadata.
- Selected display model ID/version/canonical configuration and a note if the underlying A1.7.2 fixed-trio run also executed the other models.
- Forecast origin date and value, eligible training interval/count, configured training-window policy, horizon-to-calendar target dates, and the five predictions with status/diagnostics.
- Five target outcomes by exact date, with actual value and `RetrospectiveValue` / available / missing disposition as provided by existing mode/evaluation contracts.
- Per-target signed error `predicted − actual`, absolute error, and percentage error `100 × (predicted − actual) / actual` only when actual is defined and positive. Undefined values remain null with a reason; do not substitute zero.
- Trailing SMA-10 and SMA-20 display series; insufficient/gap-crossing values are null.
- Existing A1.7.2 report's per-horizon MAE, RMSE, directional accuracy, coverage, undefined reasons, and warnings. Do not silently pool different horizons into a replacement A1.4 metric. Any future across-horizon roll-up must be labeled separately as a descriptive five-target aggregate and reviewed.
- Retrospective/provenance and methodology warnings; reproducibility data including immutable import/run references, research fingerprint, model configuration, and exact source basis.

This view is a derived projection, not a new A1 artifact. Its display range, zoom state, visible-series toggles, and tooltips are not part of the research fingerprint. If export is approved later, use a separate versioned replay-view envelope that references the verified A1 artifacts; do not rewrite or extend A1.7.2 v1.

## Evaluation and error display

Use established A1.4 metric definitions and stored A1.7.2 evaluation results. Report each horizon separately because each horizon has its own target and matched evaluation cohort. A single origin produces at most one observation per horizon; metrics are descriptive and highly sample-limited. Directional accuracy uses the existing origin-relative definition and configured tie policy. Missing actuals remain in coverage and are unscored under the existing missing-outcome policy. Relative MAE uses the existing naive baseline/zero-denominator policy and is not inferred from a missing baseline.

The comparison table contains session date, horizon, predicted adjusted close, actual adjusted close, signed error, absolute error, and percentage error when defined. Do not present a single 5-point cross-horizon metric as an A1 model-by-horizon metric.

## Provenance and reproducibility

- Strict mode may execute only when the import satisfies existing strict admission and cutoff rules. Never fill absent availability or retrieval timestamps from operational import/run time.
- Retrospective mode is explicitly declared; preserve null source retrieval and historical availability values. Show a prominent retrospective warning and state that a date-filtered historical replay does not establish what a real-time observer knew.
- Neither mode authenticates provider claims or historical adjustment vintages. Later revisions, corporate-action adjustments, survivorship, and calendar coverage limitations remain disclosed.
- Artifact corruption, unavailable imports, instrument/calendar mismatches, unsupported price basis, missing adjusted close, invalid target mapping, and model failure are surfaced rather than converted into a success-shaped empty chart.
- Repeated runs with identical research-relevant content should preserve the existing deterministic forecast/evaluation/report content and research fingerprint. Operational run IDs/timestamps may differ. Do not alter A0/A1 fingerprint algorithms to encode chart state.

## Non-goals

No new model or forecasting algorithm, frequency tuning, future-data-dependent feature, provider/download path, synthetic substitute for market history, UI dependency, database, trading recommendation, A2 experiment, or revision to A1 results is part of this specification.
