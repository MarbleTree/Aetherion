# Aetherion A2-V — Historical Forecast Replay Specification

**Status: A2-V.2 R1 and A2-V.3 R2/R3 are accepted; R3 was source-reviewed and all five demonstrations visually inspected by the project architect. A2-V.4 implementation is complete and awaiting external review.** Historical replay remains an additive Application workflow and renderer-independent DTO. It reuses verified A1.7.1 imports, A1.7.2 model execution, evaluation, reports, and immutable artifacts without changing A1 schemas, fingerprints, model algorithms, or parameters. Replay schema v4 adds per-observation source/availability metadata and explicit missing-session reasons for visualization; it does not change A1 research semantics. R3 changes only rendered labels, layout, availability summary, and visual origin connectors. See [observation-domain design](A2_OBSERVATION_DOMAIN_DESIGN.md), [architecture](A2_V0_ARCHITECTURE.md), [conversion](A2_V_DATA_CONVERSION_SPECIFICATION.md), [chart](A2_V_CHART_SPECIFICATION.md), and [CLI](A2_V_CLI_SPECIFICATION.md).

## Purpose and limit

Replay runs an existing model at one historical forecast origin and compares its forecasts with the next five exchange-calendar sessions. It is an inspectable diagnostic view, not evidence of general forecasting superiority, statistical independence, profitability, or point-in-time executability. Use only a verified A1.7.1 import and existing A1.7.2 research/evaluation flow. Data must be locally supplied and authorized; the A1.8 SPY CSV remains outside Git and unavailable as an assumed fixture.

Initial price basis is the imported normalized adjusted close and its explicit `PriceAdjustmentPolicy`. Do not mix adjusted/raw close or infer provider methodology. The expected Yahoo-only mode is retrospective; strict mode succeeds only under existing A1 evidence/admission rules.

## Request contract

Use an additive Application request/read model wrapping existing identities and policies, not competing Domain forecast contracts.

| Request item | Rule |
|---|---|
| Import ID/fingerprint and artifact store | Required; resolve, verify, and admit through existing A1.7.1 store/adapter. CSV is not passed directly to model code. |
| Instrument and calendar ID/version | Must match imported data exactly; no silent calendar selection. |
| Origin | Default is the fifth configured-calendar session before the final admitted observation (one-based N−5 for complete data). Explicit origin must be an admitted calendar session with normalized adjusted close, and all five targets must fit within imported history. |
| Models | Existing A1.7.2 v1 requires `baseline.naive`, `baseline.drift`, `tensorspace.harmonic`. Execute the fixed trio; model visibility filters the chart only. Do not weaken v1 for one-model execution. |
| Model configuration | Use existing canonical model identity/version/configuration and validation; no parameter tuning. |
| Training window | Existing A1 `TrainingWindowSpecification`; apply its expanding/rolling policy, minimums, lookback and missing-session behavior. Independent of chart range. |
| Forecast horizon | Default five trading sessions, horizon 1 through 5, all generated from one origin. Keep the next five exchange sessions distinct from five arbitrary following rows. |
| Price basis | Explicit normalized adjusted close with the imported adjustment policy. Reject unsupported/mismatched values. |
| Research mode | Explicit strict point-in-time or retrospective; use existing admission/evaluation guards, no automatic fallback. |
| Evaluation | Existing A1.4/A1.7.2 definitions for status, missing outcomes, direction ties, relative MAE and coverage; no UI-specific override. |
| Chart settings | View-only; historical overview uses up to 90 eligible observations, forecast detail up to 10; never alters origin, training, forecast, evaluation, or A1 research fingerprint. |

## Default origin and targets

The default finds the final admitted observation, then walks backward five scheduled sessions using the imported exchange calendar. For complete data with `N > 5`, this is observation `N−5` (one-based); in a complete 500-session dataset, the origin is observation 495 and the five targets are observations 496–500. The forecast-eligible prefix ends at the origin. Do not sort, repair, interpolate, or invent rows.

Resolve exactly five target dates from the same declared calendar at horizons 1–5 after origin, and join actual observations by exact session date. Missing expected sessions remain missing/unscored; later rows never shift to fill a target. If a target is outside imported historical coverage, reject the replay rather than use later data. An unavailable explicit origin, a non-session date, unsupported calendar range, or insufficient history produces an actionable failure. Missing observations in an otherwise covered target window remain explicit. Exceptional closures are honored by the configured calendar. `N <= 5` fails with insufficient-data status. Existing model/window minimums apply; do not silently shorten the requested training window.

The most recent Yahoo daily observation requires the explicit completion rule in the conversion specification (user-supplied last-completed-session date or explicit terminal-row exclusion). Completion does not establish historical availability.

## Leakage boundary and order

1. Load and verify the import using `HistoricalDatasetArtifactStore.GetAsync`, then apply `HistoricalResearchDatasetAdapter` admission and resolve calendar, origin, and five targets.
2. Build an in-memory A1.7.2 run configuration for this one origin and pass the already-adapted dataset to the existing research workflow. The configuration-plus-dataset workflow overload is internal; it reloads and verifies the configured import, re-adapts it under the supplied mode/admission policy, checks import identity, instrument, calendar, provenance and bars against the supplied dataset, and rejects mismatches before artifact publication. The public configuration-file workflow remains supported.
3. Generate the complete forecast ledger before joining any actual outcomes. All three models and all five horizons share the origin; training, normalization, fitting, and forecasting use only existing mode/window admission rules and data available through that origin. Held-out actuals and post-origin indicators are not model inputs.
4. The retrospective executor joins actuals only after all forecasts are recorded. Strict execution continues through the existing walk-forward/evaluation path. Existing A1.4 missing, tie, relative-MAE, and coverage policies remain authoritative.
5. Persist the existing A1.7.2 run, reload/verify it with the existing artifact reader, and project the verified ledgers/report into the replay DTO. Preserve missing outcomes, model statuses, diagnostics, and provenance limitations.
6. Expose the requested display history as up to 90 eligible observations through origin, up to 19 preceding eligible observations for MA-20 warm-up, and five evaluation sessions. Expand the scheduled range backward as needed to find the requested observations; stop at available history and never synthesize values. Keep the requested display boundary, warm-up start, actual first eligible observation, expected schedule, and missing-session reasons distinct. Replay schema v4 carries ordered scheduled historical dates, per-observation source/retrieval/availability/revision identity, strict research cutoff eligibility, and missing-session reason metadata. This display context is independent of model training; chart-only indicators do not become model inputs, and target actuals are display-only.

The v4 observation-domain change is additive and limited to the A2-V replay read model. It does not relax A1's calendar-based training-window missing-session policy or alter existing A1 model coordinates, configurations, fingerprints, or results. The replay-to-chart adapter builds a separate contiguous array of eligible observations with dates and source metadata held in a parallel mapping.
7. Keep chart settings outside the A1 research fingerprint. A2-V.3 owns rendering; A2-V.4 owns CLI composition/publication.

The A1.7.2 retrospective executor may operate over a dataset container; tests must prove future actuals are excluded from model requests. If only held-out values change while origin-available data/configuration remain constant, prediction content/status must remain identical while corresponding actuals/errors may change. Source/import/research fingerprints may change and should not be asserted equal.

## Replay result and evaluation

The immutable replay projection includes:

- Verified A1 import and research-run IDs/fingerprints, source/conversion references and hashes, instrument/calendar identity/version, provider and provenance/readiness metadata.
- Price basis and adjustment policy; origin date/value; requested training-window policy, expected scheduled session count, available eligible observation count, actual model training interval/count, origin eligibility, model execution status, and model ID/version/configuration. Actual training data are populated only for invoked models; unavailable/rejected requests have no claimed actual training interval/count.
- Horizons 1–5 with exact calendar target date, prediction value/status/diagnostic, actual value/status, signed error `predicted − actual`, absolute error and percentage error only when defined (`100 × signed error / actual`). Undefined values remain null with a reason.
- Renderer-independent eligible historical observations with contiguous observation indices, exact original dates, source-observation identity, data-availability/retrieval/revision metadata, price basis, research cutoff and eligibility; plus the exact scheduled historical/target sessions and missing-session reason list. The chart defaults to 90 observations (overview) or ten (detail) plus five fixed evaluation targets, and replay provides up to 19 preceding eligible observations for MA-20 warm-up. MA-10/20 use checked decimal arithmetic over valid observations; values map back to their dates and remain chart-only.
- Existing A1.7.2 per-model/per-horizon metrics, coverage, failures, missing outcome reasons, and methodological/provenance warnings.

Report each horizon separately using stored A1.7.2 evaluation results. Preserve A1.4 directional accuracy/tie and relative-MAE denominator policies; compare models on matched eligible observations and disclose incomplete coverage. Do not silently pool horizons or rank unequal cohorts. A single origin produces at most one target per horizon, so metrics are highly sample-limited and descriptive.

The additive `HistoricalForecastReplayContent` DTO uses replay schema `aetherion.a2-v.historical-forecast-replay.v4`. This v4 additive adjustment supplies exact calendar schedule and missing-session reasons separately from the continuous eligible observation sequence, and preserves each observation's source identity and availability metadata. Operational research run ID and execution timestamps remain separated from deterministic replay content. The A2-V replay-request fingerprint includes effective canonical model configurations and implementation metadata read from the verified A1.7.2 specification. The v4 fingerprint namespace is separate from all A0/A1 fingerprints; display settings remain outside the A1 research fingerprint. The DTO is not a persisted A1 artifact and does not add fields to or rewrite A1.7.2 v1 artifacts.

## Provenance, failure, and reproducibility

- Strict mode runs only if existing strict admission and cutoff rules pass. Missing retrieval/availability timestamps are never filled from source observation, file, conversion, import, or run time.
- Retrospective mode is explicitly declared. Preserve null availability/retrieval, show a prominent warning, and state that excluding later observations does not prove what a real-time observer knew.
- Yahoo historical adjusted prices without verified historical availability and revision evidence remain retrospective. No mode authenticates source claims, adjustment vintages, survivorship, or completeness.
- Corrupt/unavailable artifacts, identity/calendar/basis mismatch, missing required adjusted values, invalid target mapping, insufficient history, and model/render failures must be surfaced explicitly; never return a success-shaped empty chart.
- For identical research inputs and software/configuration, numerical/research content must be deterministic under existing A1 semantics. Run IDs/timestamps may differ. Rendering-environment differences may affect PNG bytes; chart configuration is recorded separately.
- Resource bounds are enforced before allocating provider, canonical CSV, and configuration files; bounded streaming reads reject inputs that grow beyond the configured converter/importer limit. Replay itself uses the verified A1.7.1 import path.
- A2-V.3 stages renderer output, rejects overwrite, cleans failed/cancelled stages, and leaves immutable A1 artifacts unchanged. A2-V.4 preserves this guarantee when it composes and publishes a complete output bundle.

## A2-V.4 integrated input and publication contract

The CLI accepts exactly one replay input mode: (1) an existing verified import, which is reused without reimport; (2) a local canonical CSV plus explicit import metadata, which runs through the existing importer; or (3) a local provider file plus provider/format/version, conversion mapping/calendar/completion policy, and import metadata. Yahoo Chart JSON is the only registered provider format. Conversion/import consistency is checked before import; contradictory instrument, exchange, calendar, timezone, currency, adjustment, volume, availability, retrieval-evidence, or checksum metadata fails explicitly. Unknown adjustment or availability semantics are never promoted to verified values.

Provider and CSV inputs are imported via the existing A1 workflow. The pipeline then uses the existing historical replay workflow as the mode-specific admission authority; retrospective readiness is not incorrectly equated with strict point-in-time `ForecastingCompatible`. Strict mode is never downgraded. If replay/render/publication fails after a valid import or research run has persisted, those immutable A1 artifacts remain intact while the staging bundle is removed.

Each successful run publishes a unique instrument/run directory containing the exact source canonical CSV bytes (provider CSV bytes are never regenerated), both accepted PNG views, deterministic comparison and metrics CSVs, accepted replay-v4 JSON, applicable conversion/import references, submitted/effective configuration records, and `aetherion.a2v.output-manifest.v1`. The manifest inventories relative artifact paths, byte sizes, and SHA-256 values and distinguishes operational execution metadata from deterministic research content. PNG checksums are recorded but are not expected to match across rendering environments. Conversion-only mode creates only the canonical CSV, conversion report, and configuration record; it does not import or forecast.

## Non-goals

No new forecasting or frequency algorithm, model tuning, data acquisition, synthetic market history, desktop/web UI, database, trading recommendation, A2 experiment, or change to A1 results/contracts is in scope.
