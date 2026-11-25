# Aetherion A2-V — CLI and Research Artifact Specification

**Status: Architecture accepted; proposed for A2-V.4 and not implemented.** Preserve the existing `aetherion a1 ...` command family, strict JSON configuration, cancellation/error conventions, config-relative paths, explicit store paths, and no-overwrite behavior. A2-V.1 exposes a conversion API only and adds no CLI command.

## Command design

The current CLI routes `aetherion a1 data ...` to offline historical import commands and `aetherion a1 historical ...` to immutable historical research run commands. Extend these families rather than adding a desktop/web host or a second executable.

### Conversion only

```powershell
aetherion a1 data convert --config .\SPY-conversion.json
```

This parses the user-supplied Yahoo JSON locally and writes normalized A1.7.1-compatible CSV and `conversion-report.json`. It does not import, forecast, contact Yahoo, or use credentials. Users can inspect the output, then run the unchanged `aetherion a1 data import --config <A1-import-config>` workflow.

### Existing imported dataset replay

```powershell
aetherion a1 historical replay --config .\SPY-replay.json
```

The replay configuration may identify an already verified A1.7.1 import ID or a local normalized CSV to import through the existing importer. A raw Yahoo JSON source may also be selected for the integrated offline pipeline below. It declares research mode, one origin/holdout policy, training/evaluation settings, chart, output directory, and explicit provenance choices.

### Integrated JSON-to-results pipeline

```powershell
aetherion a1 historical replay --config .\SPY-yahoo-replay.json
```

The integrated workflow performs conversion, A1.7.1 import/admission, one-origin A1.7.2 forecast/evaluation, verified run reload, PNG rendering, and CSV/JSON export in-process by composing Application and MarketData services. It must not spawn a child CLI process or bypass the A1 importer/artifact store. Existing `a1 data import`, `a1 historical run|inspect|list|export` commands remain usable and behavior-compatible.

An integrated config is a small versioned A2-V replay envelope that references existing A1 import/research fields and policies; it must not redefine canonical domain or forecast contracts. Generated A1 v1 import/research configuration artifacts may be retained in the output bundle for audit. If application workflows need object-based entry points, add only narrow additive orchestration APIs after review; do not change A1 v1 schema/fingerprint semantics.

## Configuration

Use strict UTF-8 JSON with duplicate/unknown-property rejection, an explicit schema ID/version, a maximum config size/depth aligned with repository patterns, and paths resolved relative to the config file. Proposed identifiers:

- `aetherion.marketdata.conversion-config.v1` for `data convert`.
- `aetherion.a2v.replay-config.v1` for integrated replay.
- `aetherion.marketdata.conversion-report.v1` for conversion report output.
- `aetherion.a2v.forecast-replay.v1` for replay JSON output.
- `aetherion.a2v.output-manifest.v1` for the additive output bundle manifest.

A conversion config includes provider ID (`yahoo-finance`), input format (`yahoo-chart-json`), input path, output CSV/report paths, instrument mapping, exchange-timezone mapping if required, `lastCompletedSessionDate` or explicit `excludeLastObservation`, optional independently evidenced `sourceRetrievedAtUtc`, and any documented provenance overrides. No `download`, URL, auth, or credential field is accepted.

A replay config includes exactly one of: existing A1 import ID/store; normalized CSV plus existing import metadata; or a conversion source/config. It also declares import-store/research-store/output-root paths, instrument/calendar identity and exceptional closures, research mode, existing model/horizon/training/evaluation policy, origin policy/default, and chart settings. Source retrieval time remains null unless the user supplies a supported independent value. `lastCompletedSessionDate` is not availability evidence. The default horizon set is 1–5. The initial renderer supports the current three installed models; A1.7.2 v1 requires all three in the run, while `visibleModels` only selects which already-produced lines to show.

Do not invent or silently default financial facts. Unknown metadata stays unknown; invalid strict-mode configuration fails. Model parameters remain the installed canonical configs unless the existing approved config explicitly permits otherwise; no tuning is done by replay.

## Workflow and output layout

For integrated Yahoo input:

1. Read and hash bounded source bytes; convert offline and publish CSV/report without overwriting existing files.
2. Construct/use the existing A1 import v1 config and run `HistoricalDatasetImportWorkflow`; verify readiness and stop if replay admission fails. Persist import only through `HistoricalDatasetArtifactStore`.
3. Determine N−5 origin and calendar targets; construct/use the existing A1.7.2 historical config with the explicit retrospective/strict policy and existing fixed trio; execute and persist using `HistoricalResearchRunWorkflow`/`HistoricalResearchArtifactStore`.
4. Reload/verify the import and research run, then build replay data and compute chart-only SMA series. Join outcomes only after forecasting completes.
5. Render PNG through `Aetherion.Visualization`/ScottPlot and export deterministic numerical CSV/JSON. Write a new manifest with checksums and references to existing import/run IDs and fingerprints.

Suggested output structure (all paths local and outside Git when data rights require):

```text
results/SPY/<new-run-id>/
  SPY_market_data.csv
  SPY_conversion_report.json
  SPY_forecast_replay.png
  SPY_forecast_comparison.csv
  SPY_forecast_metrics.csv
  SPY_forecast_replay.json
  SPY_manifest.json
  config/
	import-config.json
	replay-config.json
```

Conversion-only does not create forecast artifacts. Existing A1.7.1 import and A1.7.2 run packages remain at their configured immutable stores; the A2-V manifest references them rather than copying or rewriting them. Create the complete output in a staging directory and publish only when all required outputs succeed; on collision, fail by default. An explicit overwrite/replace mode requires separate review and must never mutate immutable A1 packages. Source JSON may be referenced by basename/hash but should not be copied unless the user explicitly requests an external local copy; never store credentials.

## CSV and JSON results

`SPY_forecast_comparison.csv` is row-per-model/horizon and includes instrument, session date, model ID/version/config identity, origin, horizon, target session, forecast status, predicted/actual price, price basis, signed error (`predicted − actual`), absolute error, percentage error when actual is positive, outcome disposition, and diagnostics/status. Missing/failed outcomes remain rows with blank numeric result cells and explicit status; they are not dropped or replaced by zero.

`SPY_forecast_metrics.csv` includes model, version, horizon, metric, value/status, numerator/denominator or scoreable count, and undefined reason where provided by A1.7.2. Include MAE, RMSE, directional accuracy, relative MAE vs naive, and coverage/failures. Use existing definitions and matched eligible cohorts; do not rank unequal cohorts silently. A single-origin metric is a diagnostic display, not statistical evidence.

`SPY_forecast_replay.json` uses the A2-V replay-view schema and contains verified A1 import/run references, source/conversion hashes, instrument/calendar/basis/provenance, training/origin/target schedules, forecasts, outcomes, indicators, metrics, warnings, and chart configuration. `SPY_manifest.json` uses its own versioned envelope and records all generated file SHA-256 values, converter ID/version, A1 import and research identities, ScottPlot version, renderer environment, and input config hash. The existing A1 content fingerprint stays authoritative for research; chart settings and PNG bytes are not inputs to A1 fingerprints.

## CLI behavior and diagnostics

- `--help` prints command syntax; unknown/duplicate options and malformed configurations fail with a nonzero argument/configuration status.
- Cancellation propagates and returns the repository's cancellation status. File access, input size, parsing, admission, artifact verification, model failure, render, and publication failures are reported distinctly with actionable diagnostics.
- No broad catch converts failure to an empty chart or successful exit; no output artifact is silently overwritten.
- No network access or external market service is required. Missing input reports the configured path and command; it never downloads/reconstructs data.
- `inspect` of output/replay, if added, must verify its own manifest checksums and then use existing A1 artifact readers to verify referenced imports/runs; do not provide a bypass mode.

## Defaults and reproducibility

Initial chart defaults are 1600 × 900 pixels, the most recent 90 eligible historical observations for the historical overview (or ten for forecast detail), five scheduled evaluation targets, forecast horizons 1–5, and MA-10/MA-20 in the overview. The model training window remains independently declared and may be expanding or a permitted rolling window. Deterministic numerical CSV/JSON content should match for equivalent input/configuration and software versions. PNG byte equality is not required across operating systems, fonts, graphics runtimes, or ScottPlot versions; record rendering configuration/environment and test semantic series/configuration separately from image bytes. Rendering is implemented in A2-V.3; end-to-end CLI composition and output-bundle publication remain A2-V.4.

A2-V.3 implements only the reusable renderer and renderer-independent chart data. A2-V.4 must perform bounded file reads before allocating an entire input, verify conversion-report/CSV/import-configuration consistency, and safely publish the complete output bundle. No network acquisition is authorized.
