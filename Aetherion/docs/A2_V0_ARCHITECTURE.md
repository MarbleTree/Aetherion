# Aetherion A2-V.0 — Research Visualization and Market Data Integration Architecture

**Status: A2-V.0 architecture accepted.** A2-V is an offline, CLI-first, parallel workstream. The architecture and other [A2-V specifications](A2_V_ROADMAP.md#required-a2-v0-documents) define boundaries; A2-V.1 implementation is recorded in the conversion specification and does not add packages, schemas, datasets, or research results.

## Existing components and boundaries

The solution already has `Aetherion.Domain`, `Aetherion.Analysis`, `Aetherion.Research`, `Aetherion.Application`, `Aetherion.MarketData`, `Aetherion.Cli`, and three test projects. They target .NET 10. The application has no chart/desktop dependency.

| Existing component | A2-V responsibility |
|---|---|
| `CsvHistoricalMarketDataImporter`, A1.7.1 import workflow, dataset artifact store | Canonical CSV validation, import readiness, fingerprinting, artifact storage, and verified retrieval. Yahoo conversion must emit CSV and then use this path; it must not bypass or reimplement import validation. |
| Historical research dataset adapter and A1.7.2 configuration/workflow/executor | Verified import admission, declared mode, calendar/origin/target mapping, existing model execution, and A1.7.2 fixed-trio requirements. |
| A1.7.2 artifact store and forecast/evaluation ledgers/report | Immutable research artifacts, verification, exact forecast/outcome status and dates, coverage, metrics, warnings. |
| A1.4 evaluation coordinator/calculator | Existing signed/directional error, missing-outcome, tie, relative-MAE and coverage semantics. |
| `MarketDataSnapshot`, `MarketBar`, `MarketDataProvenance`, trading calendar | Canonical instrument, adjusted values, adjustment policy, provider/provenance, and session identities. |
| Existing Aetherion harmonic adapter and TensorSpace public package | Existing harmonic model only. No market data or chart dependency in TensorSpace and no copied numerical implementation. |
| Existing CLI command hosts and config/artifact conventions | Preserve `aetherion a1 data ...` and `aetherion a1 historical ...`; compose existing use cases and preserve explicit paths, validation, cancellation, and no-overwrite conventions. |

Existing dependency direction (confirmed by project references): `Application -> Domain, Research, MarketData`; `Research -> Domain, Analysis`; `Analysis -> Domain, TensorSpace.SignalProcessing`; `MarketData -> Domain`; `CLI -> Application`. TensorSpace never references Aetherion. No provider acquisition service or visualization library exists today.

## Proposed project map and dependency graph

Add only one production project when the chart milestone is accepted: `Aetherion.Visualization`. Keep source projects independently testable and chart-library-free except for this renderer.

```text
Aetherion.Cli -> Aetherion.Application -> Aetherion.Domain
									  -> Aetherion.Research -> Aetherion.Analysis -> Domain, TensorSpace public contracts
									  -> Aetherion.MarketData -> Domain
Aetherion.Cli -> Aetherion.Visualization -> Aetherion.Application (replay read model)
									  -> ScottPlot 5.x core (PNG only)
```

The visualization project consumes a presentation-neutral replay result and renders PNG; it may reference Application for that read model, but must not reference TensorSpace, Analysis, Research internals, or MarketData provider implementations. `Application` remains UI- and ScottPlot-independent. Conversion and historical replay use cases are composed in Application from the existing MarketData/Research abstractions. The CLI handles arguments/configuration/output publication and calls these use cases. Domain contracts stay provider-neutral and unchanged.

The graph has no cycles: Analysis and MarketData point inward to Domain; Research to Analysis/Domain; Application to Research/MarketData/Domain; CLI and Visualization are outer adapters. TensorSpace remains independent of Aetherion. No Aetherion.Visualization dependency is added to Domain, Analysis, Research, MarketData, or TensorSpace.

## End-to-end data flow

```text
Local Yahoo Chart JSON ──> Aetherion.MarketData converter ──> A1.7.1 CSV + conversion report
																	│
Existing CSV/import ID ────────────────────────────────────────────┘
																	v
													   Existing A1.7.1 importer/store
																	v
													  Verified A1.7.2 research run
																	v
													   Replay projection / indicators
														│                       │
											 Aetherion.Visualization      CSV/JSON artifacts
												 ScottPlot PNG            CLI + manifest
```

1. **Source boundary:** Accept a bounded local file/stream and explicit provider/format; no URL, network, download, authentication or credential handling. Hash exact source bytes before conversion.
2. **Conversion:** A small explicit provider/format registry selects Yahoo Chart JSON converter. Parse source metadata and aligned arrays, apply an explicit completed-session policy, and produce deterministic normalized CSV plus a versioned report. Do not forecast, persist a Domain snapshot, or implement another validation pipeline here.
3. **Canonical import:** Run generated CSV through the existing A1.7.1 `sourceFormat: csv` workflow and artifact store with a caller-reviewed import configuration. Existing importer owns financial row validation and fingerprint. Conversion does not make strict point-in-time data from Yahoo timestamps.
4. **Research:** Load/verify the import, use existing A1.7.2 config, calendar mapping, model implementations, evaluator, artifact store, and report. The initial workflow uses the fixed three-model run. Default horizon is five; one origin, targets 1–5, forecast generation before outcome join.
5. **Projection:** After run persistence and verification, create an additive A2-V replay read model. Join predictions to outcomes by exact origin/model/horizon/session; compute only chart-display trailing SMA-10/SMA-20. Indicators never become model features.
6. **Outputs:** ScottPlot creates headless PNG from the read model. CLI writes deterministic comparison/metrics CSV and replay JSON plus conversion report and manifest. A2-V manifest references hashes and immutable A1 import/run identifiers; A0/A1 schemas and fingerprints do not change.

## Conversion and data-contract boundary

`Aetherion.MarketData` should define only the minimal provider-independent conversion seam needed for offline conversion: declared provider/format descriptor, request, converter interface, result/report, and a small explicit registry. Do not add an acquisition interface until acquisition is in scope. Yahoo adapter handles one daily instrument and source-schema concerns. `Aetherion.Domain` remains the canonical financial representation; use A1.7.1 CSV as the interchange to the existing importer rather than introducing a competing internal model.

The existing importer requires `Date,Open,High,Low,Close,Volume`; `AdjustedClose`, `DataAvailableAtUtc`, and `ProviderRevisionId` are optional configured columns. A2-V normalized output adds `AdjustedClose` when available and preserves optional fields only with genuine source evidence. The expected Yahoo-only policy is unknown row availability and retrospective research. Do not infer retrieval/availability/revision from file times, conversion/import time, chart timestamps, or `regularMarketTime`. The terminal daily bar needs explicit completion input or explicit last-row exclusion; otherwise report ambiguity. See the [conversion specification](A2_V_DATA_CONVERSION_SPECIFICATION.md).

## Replay and research integrity

Use the existing normalized adjusted-close basis and explicit adjustment policy. For N admitted completed sessions, the default forecast origin is one-based observation N−5, with a five-session calendar-mapped horizon. Training gets only data available through origin; all five forecasts share that origin and are generated before actual evaluation values are joined. Do not compress missing exchange sessions. Fixed A1.7.2 v1 trio remains naive, drift, and harmonic. Existing training-window minimums, mode, strict/retrospective admission, model versions, evaluation metrics, and artifact readers remain authoritative.

Strict point-in-time and retrospective modes are not interchangeable. Yahoo adjusted historical prices without verified historical availability and revision evidence are retrospective; excluding future rows does not establish point-in-time validity. Keep unknown evidence unknown and make warnings prominent. A five-session replay is a diagnostic visualization, not a model-quality claim. See [replay](A2_V_REPLAY_SPECIFICATION.md) and [research-integrity test plan](A2_V_TEST_PLAN.md).

## Visualization boundary

Use the ScottPlot 5.x core package for static headless PNG rendering. The first chart shows actual adjusted close, forecast at horizons 1–5, trailing MA-10/MA-20, forecast origin, shaded evaluation window, readable trading dates, currency/basis, model/version/training window, research mode, and provenance warning. Default rendering: 1600×900, last 90 sessions; horizon 5; MA-10/20. Display range and indicator visibility never affect research inputs or fingerprints. PNG pixels may vary with platform/font/runtime; numerical CSV/JSON and forecast/research content remain deterministic. Package and native licensing/runtime requirements are tracked in [roadmap](A2_V_ROADMAP.md).

## A1/A2 compatibility and non-goals

- Do not alter A0/A1 canonical domain types, fingerprint algorithms, A1.7.1 import schema, A1.7.2 config/artifacts, model algorithms/parameters, metrics, fixtures or prior results; do not modify TensorSpace public contracts.
- Use separate A2-V versioned conversion/replay/output-manifest documents. Manifest binds original JSON SHA-256, converter/config/version, CSV SHA-256, A1 import ID/fingerprint, research run ID/fingerprint, output hashes, and render environment.
- Preserve A1.8 provenance limitations and data exclusion; do not commit actual Yahoo data or restricted derivatives.
- No market-data downloads/providers requiring network, desktop/web UI, database, new forecast/indicator algorithms beyond the specified trailing means, model tuning, or trading functionality.

## Decisions for architecture review

1. Accept the offline converter plus existing importer as the only conversion-to-research path, with terminal-bar completion requiring explicit user input or exclusion?
2. Accept ScottPlot `5.1.59` as the initial central pin subject to transitive/native license review and target-runtime validation?
3. Accept the fixed A1.7.2 three-model run while chart visibility selects models, rather than weakening v1 for one-model execution?
4. Accept normalized adjusted close as the sole initial replay basis and default retrospective mode for Yahoo-only data?
5. Accept a new `Aetherion.Visualization` project referencing the Application replay read model, with the CLI composing conversion/replay/export?

The A2-V.0 architecture was accepted for implementation with refinements V0-R1 through R3 recorded in the conversion specification and roadmap. Replay, rendering, and CLI milestones remain proposals and require their own review before implementation.
