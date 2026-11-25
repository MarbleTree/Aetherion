# Aetherion A2-V — CLI and Research Artifact Specification

**Status: A2-V.4 R1 accepted at baseline `74b213d0c109775503c6a1259e584c82e3e2af2b`.** Preserve the existing `aetherion a1 ...` command family, strict JSON configuration, cancellation/error conventions, config-relative paths, explicit store paths, and no-overwrite behavior. A2-V.4 adds conversion-only and integrated replay commands at the existing composition boundary. A2-V.5 remains gated on architectural review.

## Command design

The current CLI routes `aetherion a1 data ...` to offline historical import commands and `aetherion a1 historical ...` to immutable historical research run commands. Extend these families rather than adding a desktop/web host or a second executable.

### Conversion only

```powershell
aetherion a1 data convert --config .\SPY-conversion.json
```

This parses the user-supplied Yahoo JSON locally and publishes canonical CSV and a versioned conversion report inside a new output directory. It does not import or forecast, contact Yahoo, or use credentials. The conversion configuration is `aetherion.marketdata.conversion-config.v1` and all paths resolve relative to it.

### Existing imported dataset replay

```powershell
aetherion a1 historical replay --config .\SPY-replay.json
```

The `aetherion.a2v.replay-config.v1` configuration selects exactly one input: an existing verified import, a canonical CSV to import through the existing importer, or a provider source file resolved through the explicit registry. It declares research mode, optional explicit origin, training/evaluation settings, chart, output directory, and import provenance.

### Integrated JSON-to-results pipeline

```powershell
aetherion a1 historical replay --config .\SPY-yahoo-replay.json
```

The integrated workflow performs optional conversion/import, mode-specific admission through the existing replay workflow, verified A1.7.2 one-origin forecast/evaluation, both accepted chart views, structured CSV/JSON export, and manifest generation. The CLI composes Application, MarketData, and Visualization adapters; Application remains independent of Visualization. Existing `a1 data import`, `a1 historical run|inspect|list|export` commands remain usable and behavior-compatible.

An integrated config is a small versioned A2-V replay envelope that references existing A1 import/research fields and policies; it must not redefine canonical domain or forecast contracts. Generated A1 v1 import/research configuration artifacts may be retained in the output bundle for audit. If application workflows need object-based entry points, add only narrow additive orchestration APIs after review; do not change A1 v1 schema/fingerprint semantics.

## Configuration

Use strict UTF-8 JSON with duplicate/unknown-property rejection, an explicit schema ID/version, a maximum config size/depth aligned with repository patterns, and paths resolved relative to the config file. Proposed identifiers:

- `aetherion.marketdata.conversion-config.v1` for `data convert`.
- `aetherion.a2v.replay-config.v1` for integrated replay.
- `aetherion.marketdata.conversion-report.v1` for conversion report output.
- `aetherion.a2v.forecast-replay.v1` for replay JSON output.
- `aetherion.a2v.output-manifest.v1` for the additive output bundle manifest.

A conversion config includes provider ID (`yahoo-finance`), input format (`yahoo-chart-json`), local input path, output directory, instrument mapping, exchange/timezone mappings, `lastCompletedSessionDate` or explicit `excludeLastObservation`, and optional independently evidenced `sourceRetrievedAtUtc`. No `download`, URL, auth, or credential field is accepted.

A replay config includes exactly one of: existing A1 import ID/store; normalized CSV plus explicit import metadata; or local provider source plus provider, format/version, conversion calendar/completion policy, and import metadata. It also declares historical/research/output paths, research mode, training policy, optional origin, and chart dimensions/counts. Source retrieval time remains null unless the user supplies independently supported evidence. `lastCompletedSessionDate` is not availability evidence. Five scheduled target sessions and the installed three-model set are fixed by existing replay contracts.

Do not invent or silently default financial facts. Unknown metadata stays unknown; invalid strict-mode configuration fails. Model parameters remain the installed canonical configs unless the existing approved config explicitly permits otherwise; no tuning is done by replay.

## Workflow and output layout

For provider-source input:

1. Check size and perform bounded source reads before allocating the full input; convert offline and retain exact generated CSV/report bytes.
2. Construct/use the existing A1 import v1 config and run `HistoricalDatasetImportWorkflow`; verify readiness and stop if replay admission fails. Persist import only through `HistoricalDatasetArtifactStore`, then verify its stored source checksum equals the exact canonical CSV checksum used by this pipeline execution.
3. Determine N−5 origin and calendar targets; construct/use the existing A1.7.2 historical config with the explicit retrospective/strict policy and existing fixed trio; execute and persist using `HistoricalResearchRunWorkflow`/`HistoricalResearchArtifactStore`.
4. Reload/verify the import and research run, then build replay data and compute chart-only SMA series. Join outcomes only after forecasting completes.
5. Render both accepted PNG views through `Aetherion.Visualization`/ScottPlot and export deterministic numerical CSV/JSON. Write a manifest with checksums and references to existing import/run IDs and fingerprints.

Published output structure (all paths local; no provider JSON is copied by default):

```text
results/SPY/<new-run-id>/
  SPY_market_data.csv
  SPY_conversion_report.json
	SPY_historical_overview.png
  SPY_forecast_detail.png
  SPY_forecast_comparison.csv
  SPY_forecast_metrics.csv
  SPY_forecast_replay.json
  SPY_manifest.json
	config/
	import-config.json
	replay-config.json
	effective-replay-config.json
```

Conversion-only writes only CSV, report, and configuration record. Existing A1.7.1 import and A1.7.2 run packages remain at their configured immutable stores; the A2-V manifest references them rather than copying or rewriting them. Replay artifacts are built in a same-filesystem staging directory and published under a unique execution ID only after all outputs and checksums verify. Existing paths are never overwritten. Source JSON is referenced by path/basename and checksum but is not copied; never store credentials.

## CSV and JSON results

`SPY_forecast_comparison.csv` is row-per-model/horizon and includes instrument, session date, model ID/version/config identity, origin, horizon, target session, forecast status, predicted/actual price, price basis, signed error (`predicted − actual`), absolute error, percentage error when actual is positive, outcome disposition, and diagnostics/status. Missing/failed outcomes remain rows with blank numeric result cells and explicit status; they are not dropped or replaced by zero.

`SPY_forecast_metrics.csv` includes model, version, horizon, metric, value/status, numerator/denominator or scoreable count, and the matching undefined reason from A1.7.2 model-horizon diagnostics when present. A missing reason remains empty; do not invent one. Include MAE, RMSE, directional accuracy, relative MAE vs naive, and coverage/failures. Use existing definitions and matched eligible cohorts; do not rank unequal cohorts silently. A single-origin metric is a diagnostic display, not statistical evidence.

`SPY_forecast_replay.json` uses the A2-V replay-view schema and contains verified A1 import/run references, source/conversion hashes, instrument/calendar/basis/provenance, training/origin/target schedules, forecasts, outcomes, indicators, metrics, warnings, and chart configuration. `SPY_manifest.json` uses its own versioned envelope and records all generated file SHA-256 values, converter ID/version, A1 import and research identities, ScottPlot version, renderer environment, and input config hash. The existing A1 content fingerprint stays authoritative for research; chart settings and PNG bytes are not inputs to A1 fingerprints.

## CLI behavior and diagnostics

- `--help` prints command syntax; unknown/duplicate options and malformed configurations fail with a nonzero argument/configuration status.
- Cancellation propagates and returns the repository's cancellation status. File access, input size, parsing, admission, artifact verification, model failure, render, and publication failures are reported distinctly with actionable diagnostics.
- When every prediction fails, the CLI labels the package as diagnostic-only, reports successful/failed/total prediction counts, and prints the primary training rejection code and message. The chart prominently marks forecasts unavailable and includes the primary training rejection; historical-only context is not presented as a successful forecast.
- No broad catch converts failure to an empty chart or successful exit; no output artifact is silently overwritten.
- No network access or external market service is required. Missing input reports the configured path and command; it never downloads/reconstructs data.
- `inspect` of output/replay, if added, must verify its own manifest checksums and then use existing A1 artifact readers to verify referenced imports/runs; do not provide a bypass mode.

## Defaults and reproducibility

Initial chart defaults are 1600 × 900 pixels, the most recent 90 eligible historical observations for the historical overview (or ten for forecast detail), five scheduled evaluation targets, forecast horizons 1–5, and MA-10/MA-20 in the overview. Replay requests the maximum of the independently configured overview/detail history counts, including available moving-average warm-up; if that history is unavailable, the CLI rejects the configuration rather than silently truncating. The model training window remains independently declared and may be expanding or a permitted rolling window. Deterministic numerical CSV/JSON content should match for equivalent input/configuration and software versions. PNG byte equality is not required across operating systems, fonts, graphics runtimes, or ScottPlot versions; record rendering configuration/environment and test semantic series/configuration separately from image bytes. Rendering is implemented in A2-V.3; end-to-end CLI composition and output-bundle publication remain A2-V.4.

A2-V.4 verifies conversion request/report/CSV/import metadata consistency, reconciles Yahoo caller declarations without strengthening unsupported provider provenance, uses bounded local reads (including file-growth checks), stages and verifies complete packages, and records the rendering runtime in the manifest. Invalid JSON value types and unsafe Windows filename components return configuration errors. Any future input adapter, especially the CLI's eventual file-reading path, must enforce a bound before allocating the entire file. No network acquisition is authorized.
