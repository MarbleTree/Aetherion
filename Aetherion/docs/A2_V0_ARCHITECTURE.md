# Aetherion A2-V.0 — Historical Replay Architecture

**Status: Proposed design, pending review.** Baseline repository: `fc33df737a396d641eb7414b7ee476ea2ac5b869` (`main`). This document designs a future replay-and-chart capability only; it creates no project, UI, package, algorithm, or schema in the current solution.

## Existing components and boundaries

The solution has `Aetherion.Domain`, `Aetherion.Analysis`, `Aetherion.Research`, `Aetherion.Application`, `Aetherion.MarketData`, and `Aetherion.Cli`, plus three test projects. All currently target `net10.0`; there is no desktop host or chart dependency.

| Existing component | Reuse in replay |
|---|---|
| `HistoricalDatasetArtifactStore` and `HistoricalResearchDatasetAdapter` | Load an imported dataset by import identity, verify stored artifact checksums and semantic normalization, and enforce instrument/calendar/adjusted-close/provenance admission. No raw CSV research shortcut. |
| `HistoricalResearchRunConfiguration`, `HistoricalResearchRunWorkflow`, `HistoricalResearchExecutor` | Declare one origin, five calendar-mapped horizons, the existing training-window policy and strict/retrospective mode; execute the installed model implementations with future outcomes excluded from each model request. |
| `HistoricalResearchArtifactStore` | Persist and later verify the run against its source import; reuse immutable A1.7.2 artifacts. |
| `HistoricalResearchForecastLedgerRow`, `HistoricalResearchEvaluationLedgerRow`, `HistoricalResearchReport` | Supply model identity/configuration, origin/training interval, forecasts, target dates, outcome status, errors, per-horizon metrics, coverage and warnings. |
| `ForecastEvaluationCoordinator` and `ForecastEvaluationCalculator` | Preserve A1.4 metric, missing-outcome, direction-tie, and relative-MAE policies; do not recalculate with UI-specific rules. |
| `MarketDataSnapshot`, `MarketBar`, `MarketDataProvenance`, imported calendar | Preserve normalized adjusted-close values, instrument, calendar, adjustment policy, nullable provenance, and explicit missing sessions. |
| TensorSpace harmonic model and adapter | Reuse via the existing Aetherion model path only. No numerical implementation or TensorSpace change in the host. |

The current project graph is `Application -> Domain, Research, MarketData`, `Research -> Domain, Analysis`, `Analysis -> Domain, TensorSpace.SignalProcessing`, `MarketData -> Domain`, and `CLI -> Application`. A desktop host should reference Application only. Application remains headless and presentation-neutral.

## Proposed project and responsibility map

```text
src/Aetherion.Desktop (new; WPF net10.0-windows or Avalonia net10.0, decision pending)
  -> Aetherion.Application

Aetherion.Application
  -> Domain, Research, MarketData
  -> Analysis only if the reviewed design puts a reusable SMA calculator there

Aetherion.Research -> Domain, Analysis
Aetherion.Analysis -> Domain, TensorSpace public package
Aetherion.MarketData -> Domain
Aetherion.Cli -> Application
```

No Desktop-to-Research, Desktop-to-MarketData, Desktop-to-TensorSpace, or reverse host reference. No new `Aetherion.Desktop` abstraction in Domain. The replay result is a plain immutable application read model suitable for WPF, Avalonia, web, API, tests, and future export. Chart controls and color/axis objects remain in the host.

A2-V.1 can place a small, deterministic trailing-SMA calculation in Analysis and add a direct Application-to-Analysis reference, provided review accepts that dependency. An alternative is an Application-local result projection; do not put SMA calculations in a view model or chart control. Current Aetherion and TensorSpace sources contain no named simple-moving-average API, so first check the published TensorSpace contract again before implementing; do not copy any existing TensorSpace algorithm.

## Replay data flow

1. **Request validation:** Resolve the import ID/fingerprint, instrument, calendar, declared research-availability mode, selected installed model identity/configuration, existing training-window specification, and required price basis. Reject identity mismatches and unsupported model/basis values.
2. **Dataset admission:** Use the verified historical-import reader and current adapter. Do not use a file path directly for forecasting, trust display-range truncation as input validation, or infer retrieval/availability timestamps.
3. **Default origin planning:** For `N` admitted bars with positive normalized adjusted close, choose the one-based observation at `N−5`; observations 1 through `N−5` are the origin-available prefix. With 500 bars, origin is observation 495, training-eligible prefix is 1–495, and observations 496–500 are the default five outcomes. In zero-based code the origin index is `N−6`, and `N` must exceed five.
4. **Calendar target planning:** Ask the admitted calendar for target sessions at horizons 1–5 after that origin. Match target values by exact session date. The last five dataset rows are the intended default outcomes only when they correspond to those expected sessions; a missing expected session remains missing and never shifts later observations into its place.
5. **Forecast execution:** Supply only origin-and-earlier observations permitted by the declared mode and training-window policy. Submit one immutable request per model with all five targets; no actual evaluation-period bars, future-derived feature, centered statistic, or updated state is provided. All five outputs share one origin; no forecast is updated after observing an earlier holdout outcome.
6. **Run verification:** Complete and persist the existing A1.7.2 workflow. Reload through `HistoricalResearchArtifactStore.GetAsync` so rendering uses verified import/run content, not an unverified transient response.
7. **Post-forecast projection:** After the research run has finished, join ledger predictions to actual values by model, origin, horizon, and exact target date. Preserve missing outcomes and statuses. Calculate trailing SMA series from the admitted adjusted-close observations for display only. Do not pass evaluation rows or post-origin SMA values back into the engine.
8. **Host rendering:** Return immutable observations, forecast/evaluation rows, metrics, provenance, and warnings. The host renders them; it does not fit, evaluate, repair, impute, or choose model parameters.

The service should make the order visible in its API: produce/verify forecasts first, then construct the outcome-enriched replay view. The existing model request is already separated from target outcomes. The A1.7.2 retrospective executor has access to a dataset container, so tests must verify that only the training prefix reaches the model and that changing target prices changes outcomes but not forecasts.

## Compatibility with A1 and A2

- Do not modify the A1.7.2 schema-v1 configuration/specification, A0/A1 canonical fingerprints, artifact package, model implementation, evaluation policies, stored results, or test vectors.
- The current A1.7.2 configuration and artifact validator require exactly `baseline.naive`, `baseline.drift`, and `tensorspace.harmonic`. A replay request can choose which installed model to display, but its A1.7.2 run must execute the fixed trio. A request for an unsupported or arbitrary single model must fail clearly; do not pretend v1 supports one-model execution.
- Keep an A2-V replay view in memory in the first version. If export/persistence is later approved, define a separate versioned A2-V sidecar that references the verified A1.7.2 run and import; do not add fields to A1 artifacts.
- Replay/display range, zoom, SMA visibility, and selected visible model are presentation state, not research inputs. They must not alter A1 research fingerprints or training data.
- The A1.8 SPY results remain the recorded retrospective results. Do not rerun or reinterpret them as a new independent test; the former CSV is outside Git and its rights remain unconfirmed.

## Request and result boundary

The request should wrap, not clone, existing identities and policies: import ID/fingerprint; expected instrument and calendar identity/version; optional origin (default N−5); displayed model identifier/version and its canonical configuration; existing training-window configuration; horizon set fixed to 1–5; `NormalizedAdjustedClose` basis and import adjustment policy; and explicit strict or retrospective mode with existing evaluation policy. It must not include a chart-library type, arbitrary algorithm code, provider credentials, or an instruction to fabricate missing sessions.

The result contains the verified run/import references; instrument/calendar/price-basis identity; origin and training interval/count; five forecast points and exact target dates; actual value/status and per-horizon error; trailing SMA-10/SMA-20 points with unavailable values represented as null; per-horizon A1.4 metrics and coverage; model/dataset provenance; run/research fingerprints; and methodological warnings. A new DTO is additive Application read-model content, not a new Domain forecast contract.

## Price, availability, and failure policy

Use the existing normalized `MarketBar.AdjustedClose` and its `PriceAdjustmentPolicy` consistently for chart history, SMA, forecasts, origin anchor, and actuals. Label it in the UI (for example, `Adjusted close — ProviderDefined`) rather than calling it generic closing price. A request for raw close is unsupported for the initial replay unless the existing model contract can forecast that exact basis; do not silently transform values or mix bases.

Strict mode uses only A1.2 cutoff behavior and requires its current availability conditions. Retrospective mode is an explicit choice and may preserve unknown availability; render a prominent warning and do not claim historical point-in-time validity. Never use snapshot creation time, import time, or operational execution time as source retrieval/availability. Missing target bars are retained as unscored/missing according to A1.4, not fabricated. Insufficient origin history, calendar failure, model failure, or corrupt artifacts are surfaced as errors/statuses using existing repository conventions.

## Desktop alternatives and source review

No final UI or chart dependency is selected. WPF is already the documented initial host direction and requires a Windows-specific TFM. Avalonia 12 supports .NET 10 and is cross-platform, but expands packaging and test scope. ScottPlot 5, LiveCharts2, and OxyPlot are viable chart candidates with differing interactivity and platform surfaces; see [A2-V roadmap](A2_V_ROADMAP.md) for the time-bounded .NET/License/package comparison and official sources. The library comparison is not a performance result: test date axes, dashed forecast line, origin marker, held-out shading, tooltips, accessibility, export, and pan/zoom with a small platform prototype before choosing.

Any selected dependency must be pinned centrally, its full transitive/native license inventory checked, and notices included in redistribution. Do not add a chart reference to Application, Research, Analysis, Domain, or tests that do not exercise host rendering.

## Deferred decisions

- WPF/Windows-only versus Avalonia/cross-platform desktop.
- Chart library and license/transitive-license inventory.
- Whether fixed-trio execution is acceptable when the replay displays one selected model, or a separately versioned isolated replay path is needed later.
- Whether SMA belongs in Analysis with an additional direct Application reference or in an application projection service.
- Whether the first release supports only adjusted close (recommended) or any additional model-compatible basis.
- Whether replay-view export deserves its own sidecar schema and which provenance fields it must freeze.

These questions are gates, not permission to change A1 or begin A2-V.1.
