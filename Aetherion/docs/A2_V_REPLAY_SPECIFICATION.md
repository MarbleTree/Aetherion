# Aetherion A2-V — Historical Forecast Replay Specification

**Status: Architecture accepted; proposed for future A2-V.2 and not implemented.** Future behavior only; this design does not change A1.7.2 configuration, model, evaluator, artifact schema, or stored results. See [architecture](A2_V0_ARCHITECTURE.md), [conversion](A2_V_DATA_CONVERSION_SPECIFICATION.md), [chart](A2_V_CHART_SPECIFICATION.md), and [CLI](A2_V_CLI_SPECIFICATION.md). Accepted V0-R4 requires a calendar-based default replay origin when imported data is incomplete; the default must not simply assume that the last observation is the latest complete session.

## Purpose and limit

Replay runs an existing model at one historical forecast origin and compares its forecasts with the next five exchange-calendar sessions. It is an inspectable diagnostic view, not evidence of general forecasting superiority, statistical independence, profitability, or point-in-time executability. Use only a verified A1.7.1 import and existing A1.7.2 research/evaluation flow. Data must be locally supplied and authorized; the A1.8 SPY CSV remains outside Git and unavailable as an assumed fixture.

Initial price basis is the imported normalized adjusted close and its explicit `PriceAdjustmentPolicy`. Do not mix adjusted/raw close or infer provider methodology. The expected Yahoo-only mode is retrospective; strict mode succeeds only under existing A1 evidence/admission rules.

## Request contract

Use an additive Application request/read model wrapping existing identities and policies, not competing Domain forecast contracts.

| Request item | Rule |
|---|---|
| Import ID/fingerprint and artifact store | Required; resolve, verify, and admit through existing A1.7.1 store/adapter. CSV is not passed directly to model code. |
| Instrument and calendar ID/version | Must match imported data exactly; no silent calendar selection. |
| Origin | Default is the one-based N−5 completed, admitted session. Explicit origin is future-capable only when A1.7.2 can represent it and target sessions are within dataset coverage. |
| Models | Existing A1.7.2 v1 requires `baseline.naive`, `baseline.drift`, `tensorspace.harmonic`. Execute the fixed trio; model visibility filters the chart only. Do not weaken v1 for one-model execution. |
| Model configuration | Use existing canonical model identity/version/configuration and validation; no parameter tuning. |
| Training window | Existing A1 `TrainingWindowSpecification`; apply its expanding/rolling policy, minimums, lookback and missing-session behavior. Independent of chart range. |
| Forecast horizon | Default five trading sessions, horizon 1 through 5, all generated from one origin. Keep the next five exchange sessions distinct from five arbitrary following rows. |
| Price basis | Explicit normalized adjusted close with the imported adjustment policy. Reject unsupported/mismatched values. |
| Research mode | Explicit strict point-in-time or retrospective; use existing admission/evaluation guards, no automatic fallback. |
| Evaluation | Existing A1.4/A1.7.2 definitions for status, missing outcomes, direction ties, relative MAE and coverage; no UI-specific override. |
| Chart settings | View-only; never alters origin, training, forecast, evaluation, or research fingerprint. |

## Default origin and targets

`N` counts the ordered, completed, admitted observations usable under the selected canonical dataset and price-basis policy. Do not sort, repair, interpolate, or invent rows. For `N > 5`, origin is observation `N−5` (one-based), and the forecast-eligible prefix ends at the origin. In the complete 500-session example, origin is observation 495, prefix is 1–495, and intended outcomes are observations 496–500.

Resolve target dates from the declared calendar at horizons 1–5 after origin, and join actual observations by exact session date. Missing expected sessions remain missing/unscored; later rows never shift to fill a target. If imported final five observations do not equal those expected target dates, preserve the expected dates and outcomes/statuses. Calendar gaps, exceptional closures, unsupported calendar range, or insufficient sessions are explicit diagnostics, not silent compression. `N <= 5` fails with insufficient-data status. Existing model/window minimums still apply; do not silently shorten the requested training window.

The most recent Yahoo daily observation requires the explicit completion rule in the conversion specification (user-supplied last-completed-session date or explicit terminal-row exclusion). Completion does not establish historical availability.

## Leakage boundary and order

1. Verify/import the complete source through A1.7.1 and resolve the selected calendar, completed-session set, origin, and target dates.
2. Construct existing A1.7.2 request/configuration and invoke the existing workflow/executor. Each model receives only observations allowed through the origin by training-window and availability rules, plus targets/configuration; it never receives held-out actuals or post-origin-derived features.
3. Generate all five forecasts from that origin. Do not update model state with an evaluation-period actual or retune/normalize/select windows using held-out values.
4. Persist the existing research run, then reload/verify it with the existing A1.7.2 artifact reader.
5. Only after prediction and artifact verification, join forecast and outcomes by exact instrument/model/origin/horizon/target-date identity. Preserve missing outcomes and statuses.
6. Compute SMA-10/20 for display only, from the consistent adjusted-close history; a post-origin value is retrospective and never a model input.
7. Build the A2-V read model/chart/exports. Do not include chart visibility or viewport settings in the A1 research fingerprint.

The A1.7.2 retrospective executor may operate over a dataset container; tests must prove future actuals are excluded from model requests. If only held-out values change while origin-available data/configuration remain constant, prediction content/status must remain identical while corresponding actuals/errors may change. Source/import/research fingerprints may change and should not be asserted equal.

## Replay result and evaluation

The immutable replay projection includes:

- Verified A1 import and research-run IDs/fingerprints, source/conversion references and hashes, instrument/calendar identity/version, provider and provenance/readiness metadata.
- Price basis and adjustment policy; origin date/value; actual eligible training interval/count and training-window policy; model ID/version/configuration.
- Horizons 1–5 with exact calendar target date, prediction value/status/diagnostic, actual value/status, signed error `predicted − actual`, absolute error and percentage error only when defined (`100 × signed error / actual`). Undefined values remain null with a reason.
- Chart-only SMA-10 and SMA-20 values; unavailable/gap-crossing values are null.
- Existing A1.7.2 per-model/per-horizon metrics, coverage, failures, missing outcome reasons, and methodological/provenance warnings.

Report each horizon separately using stored A1.7.2 evaluation results. Preserve A1.4 directional accuracy/tie and relative-MAE denominator policies; compare models on matched eligible observations and disclose incomplete coverage. Do not silently pool horizons or rank unequal cohorts. A single origin produces at most one target per horizon, so metrics are highly sample-limited and descriptive.

This is an additive projection, not an A1 artifact. If JSON persistence is approved, use a versioned A2-V envelope referring to immutable A1 artifacts; do not add fields to or rewrite A1.7.2 v1 artifacts.

## Provenance, failure, and reproducibility

- Strict mode runs only if existing strict admission and cutoff rules pass. Missing retrieval/availability timestamps are never filled from source observation, file, conversion, import, or run time.
- Retrospective mode is explicitly declared. Preserve null availability/retrieval, show a prominent warning, and state that excluding later observations does not prove what a real-time observer knew.
- Yahoo historical adjusted prices without verified historical availability and revision evidence remain retrospective. No mode authenticates source claims, adjustment vintages, survivorship, or completeness.
- Corrupt/unavailable artifacts, identity/calendar/basis mismatch, missing required adjusted values, invalid target mapping, insufficient history, and model/render failures must be surfaced explicitly; never return a success-shaped empty chart.
- For identical research inputs and software/configuration, numerical/research content must be deterministic under existing A1 semantics. Run IDs/timestamps may differ. Rendering-environment differences may affect PNG bytes; chart configuration is recorded separately.

## Non-goals

No new forecasting or frequency algorithm, model tuning, data acquisition, synthetic market history, desktop/web UI, database, trading recommendation, A2 experiment, or change to A1 results/contracts is in scope.
