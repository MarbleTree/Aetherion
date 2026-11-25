# Aetherion A2-V.0 — Research Visualization and Market Data Integration Architecture

**Status: A2-V.0 architecture through A2-V.4 R1 accepted at baseline `74b213d0c109775503c6a1259e584c82e3e2af2b`; the project architect reviewed and accepted the corrected SPY charts.** A2-V is an offline, CLI-first workstream. Its chart adapter separates continuous eligible observations from calendar/missing-session metadata; A1 schemas/fingerprints and prior research results remain unchanged.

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

Existing dependency direction (confirmed by project references): `Application -> Domain, Research, MarketData`; `Research -> Domain, Analysis`; `Analysis -> Domain, TensorSpace.SignalProcessing`; `MarketData -> Domain`; `CLI -> Application, MarketData, Visualization`; `Visualization -> Application`. The CLI is the outer composition boundary and keeps ScottPlot out of Application. TensorSpace never references Aetherion. No provider acquisition service exists.

## Proposed project map and dependency graph

`Aetherion.Visualization` is the renderer adapter and references Application's replay read model plus ScottPlot 5 core. Keep Domain, MarketData, Research, Analysis, TensorSpace, and Application free of ScottPlot and its native dependencies.

```text
Aetherion.Cli -> Aetherion.Application -> Aetherion.Domain
									  -> Aetherion.Research -> Aetherion.Analysis -> Domain, TensorSpace public contracts
									  -> Aetherion.MarketData -> Domain
Aetherion.Cli -> Aetherion.Visualization -> Aetherion.Application (replay read model)
									  -> ScottPlot 5.x core (PNG only)
```

The visualization project consumes a presentation-neutral replay result and renders PNG; it may reference Application for that read model, but must not reference TensorSpace, Analysis, Research internals, or MarketData provider implementations. `Application` remains UI- and ScottPlot-independent. Existing import and replay workflows remain in Application; the CLI composition boundary coordinates input conversion/import/replay with visualization, exports, and publication. Domain contracts stay provider-neutral and unchanged.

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
4. **Research:** Load/verify the import, adapt with existing admission rules, construct an in-memory single-origin A1.7.2 configuration, and reuse its calendar, model implementations, evaluator, artifact store, and report. The fixed three-model forecast ledger is generated before outcome join; strict execution retains the existing point-in-time path.
5. **Projection:** Persist and reload/verify the existing A1 run, then project its report and ledgers into additive replay DTO v4. The DTO keeps exact scheduled dates and missing-session reasons separately from eligible source observations and their date/provenance map. Actual held-out prices remain display-only; indicators never become model features. This is a read-model change only; A1 artifacts remain unchanged.
6. **Visualization:** Renderer-independent builder adapts only valid eligible observations into a contiguous decimal sequence with exact original dates/source identity. MA-10/20 use complete observation-index windows; missing scheduled sessions remain separate quality metadata. Historical overview (90 observations) and forecast detail (10 observations) consume the same five scheduled targets and forecasts. ScottPlot converts values to double only when plotting and writes a staged headless PNG with an external legend and vertical evaluation band. Render output carries image hash, effective display config, package/runtime/font information, and diagnostics.
7. **Outputs:** A2-V.4 CLI writes deterministic comparison/metrics CSV, replay JSON, optional conversion report, both accepted chart views, effective configuration records, and manifest. Its manifest references hashes and immutable A1 import/run identifiers; A0/A1 schemas and fingerprints do not change.

## Conversion and data-contract boundary

`Aetherion.MarketData` should define only the minimal provider-independent conversion seam needed for offline conversion: declared provider/format descriptor, request, converter interface, result/report, and a small explicit registry. Do not add an acquisition interface until acquisition is in scope. Yahoo adapter handles one daily instrument and source-schema concerns. `Aetherion.Domain` remains the canonical financial representation; use A1.7.1 CSV as the interchange to the existing importer rather than introducing a competing internal model.

The existing importer requires `Date,Open,High,Low,Close,Volume`; `AdjustedClose`, `DataAvailableAtUtc`, and `ProviderRevisionId` are optional configured columns. A2-V normalized output adds `AdjustedClose` when available and preserves optional fields only with genuine source evidence. The expected Yahoo-only policy is unknown row availability and retrospective research. Do not infer retrieval/availability/revision from file times, conversion/import time, chart timestamps, or `regularMarketTime`. The terminal daily bar needs explicit completion input or explicit last-row exclusion; otherwise report ambiguity. See the [conversion specification](A2_V_DATA_CONVERSION_SPECIFICATION.md).

## Replay and research integrity

The default forecast origin is five configured-calendar sessions before the final admitted observation (equivalent to one-based observation N−5 for complete data), with exactly five scheduled target dates. Training gets only data admitted through the origin; all five forecasts share that origin and are generated before retrospective actual evaluation values are joined. Do not compress missing exchange sessions or replace target dates. Fixed A1.7.2 v1 trio remains naive, drift, and harmonic. Existing training-window minimums/policies, strict/retrospective admission, model versions, evaluation metrics, and artifact readers remain authoritative.

Strict point-in-time and retrospective modes are not interchangeable. Yahoo adjusted historical prices without verified historical availability and revision evidence are retrospective; excluding future rows does not establish point-in-time validity. Keep unknown evidence unknown and make warnings prominent. A five-session replay is a diagnostic visualization, not a model-quality claim. See [replay](A2_V_REPLAY_SPECIFICATION.md) and [research-integrity test plan](A2_V_TEST_PLAN.md).

## Visualization boundary

ScottPlot 5.1.59 core renders headless PNG on the verified Windows x64/.NET 10 environment. The chart shows actual normalized adjusted close, exactly five scheduled forecast targets per visible model, observation-index MA-10/20, origin marker, vertical evaluation band, exact date mappings, currency/basis, model/version/training policy, research mode, and provenance limitations. Defaults are 1600×900, 90 eligible observations for overview, ten for detail, five evaluation sessions, and MA-10/20 in overview. Up to 19 preceding eligible observations are provided for MA-20 warm-up. Missing calendar dates are not numerical slots and are retained as quality metadata. Options do not affect forecasts or A1 research fingerprints. PNG bytes may vary with OS/font/runtime. Only Windows has been runtime-tested; other RID requirements and license/notice obligations are documented in the [chart specification](A2_V_CHART_SPECIFICATION.md).

## A1/A2 compatibility and non-goals

- Do not alter A0/A1 canonical domain types, fingerprint algorithms, A1.7.1 import schema, A1.7.2 config/artifacts, model algorithms/parameters, metrics, fixtures or prior results; do not modify TensorSpace public contracts.
- Use separate A2-V versioned conversion/replay/output-manifest documents. Manifest binds original JSON SHA-256, converter/config/version, CSV SHA-256, A1 import ID/fingerprint, research run ID/fingerprint, output hashes, and render environment.
- Preserve A1.8 provenance limitations and data exclusion; do not commit actual Yahoo data or restricted derivatives.
- No market-data downloads/providers requiring network, desktop/web UI, database, new forecast/indicator algorithms beyond the specified trailing means, model tuning, or trading functionality.

## Accepted architecture decisions

1. Use the offline converter plus existing importer as the only conversion-to-research path; terminal-bar completion requires explicit user input or exclusion.
2. Use ScottPlot `5.1.59` as the central dependency after transitive/native license review and target-runtime validation.
3. Keep the fixed A1.7.2 three-model run; chart visibility selects already-produced models rather than weakening v1 for one-model execution.
4. Use normalized adjusted close as the sole initial replay basis and retrospective mode for Yahoo-only data without verified point-in-time evidence.
5. Keep `Aetherion.Visualization` as an outer adapter referencing the Application replay read model; the CLI composes conversion/replay/export and rendering.

The A2-V.0 architecture through A2-V.4 R1 are accepted. A2-V.4 adds offline CLI composition and a verified output bundle; bounded file reads and conversion report/CSV/import-configuration consistency are implemented at this boundary. A2-V.5 is a proposed comparative-visualization milestone and is not authorized by acceptance of A2-V.4; await the A2 design/architecture review before implementation.
