# Aetherion A2-V — Test Plan

**Status:** A2-V.0 architecture, A2-V.1 R1 conversion, A2-V.2 R1 replay, and A2-V.3 R3 chart presentation are accepted. A2-V.4 implementation and full validation are complete; external review is requested. Use xUnit and synthetic fixtures only. No A1.8 SPY CSV, real Yahoo history, or network access is required. Conversion tests do not establish source authenticity; replay/chart tests do not establish predictive superiority.

## Conversion tests

| Area | Measurable assertions |
|---|---|
| Schema and limits | Synthetic single-result daily chart parses; malformed UTF-8/JSON, recursive duplicate properties (including escaped control characters), `chart.error` with pretty-printed multiline content, missing/multiple results, unsupported interval, missing required arrays/metadata, 16 MiB input/output overflow, JSON depth >32, >250,000 rows, and array-length mismatches fail explicitly without CSV publication. |
| Metadata | Symbol/instrument/exchange/timezone/currency/granularity map only through declared mappings; inconsistent or unsupported metadata fails or requires explicit override. No ticker-only identity guess. |
| Timestamps and alignment | Unix seconds map to exchange-local dates across timezone/DST examples; machine timezone does not matter. Source order is checked before completion filtering; descending timestamps fail without sorting. Missing/null/malformed/unrepresentable timestamps fail with the original zero-based array index. Null price/volume cells remain aligned and do not shift later values. |
| Numeric fidelity | Lexical decimal parsing has no intermediate `double`; exact .NET decimal values round-trip without rounding, unsupported precision/range and non-number values fail, insignificant trailing zeroes are removed, and culture changes do not alter bytes. |
| Completion | Last-completed-date policy includes only dates through the declared boundary and records excluded rows; terminal-row policy excludes exactly the final timestamp. Conflicting/neither policy construction fails. Report describes exclusion as user-declared, never evidence of remaining-row completeness; completion does not populate retrieval or row availability. |
| CSV/import compatibility | Exact header/order `Date,Open,High,Low,Close,AdjustedClose,Volume`, invariant fixed-point decimals, LF endings, final LF, UTF-8 without BOM, deterministic bytes and output SHA-256 are asserted. Adjusted-close column is always present; absent/null values are blank and never synthesized. Generated CSV is passed through the real A1.7.1 workflow/store. |
| Provenance/report | Source SHA-256 covers exact admitted bytes; oversized rejection does not hash/copy/retain the caller buffer and reports `sourceSha256: null`; output SHA-256 covers exact CSV bytes; schema/version, metadata, explicit mapping, calendar, policy, counts and source-index diagnostics are retained. Retrieval evidence is marked unverified, and availability/revision remain unknown absent genuine evidence. Conversion time is operational metadata. |
| Diagnostic limits | At most 1,000 diagnostics are retained; source-derived messages have no control characters and are at most 512 characters; total count and explicit truncation state are asserted. A fatal error remains in the retained diagnostics after truncation. Fatal conversion returns empty CSV and null CSV hash. |
| Offline boundary | Synthetic in-memory/local fixtures; no HTTP/acquisition dependency, hidden downloader, or external market-data call. |

Implemented test classes: `YahooFinanceChartJsonConverterTests` (unit), `YahooFinanceConversionImportIntegrationTests` (actual importer workflow/store), and `HistoricalResearchWorkflowIntegrationTests` (verified import/replay, calendar, training, isolation, provenance, and artifact verification). Replay fixtures are generated synthetic CSVs; no provider data is committed.

## Replay and evaluation tests

| # | Behavior | Test and measurable assertion |
|---:|---|---|
| 1 | Default origin and targets | Implemented: complete synthetic 500-session history uses calendar origin N−5 and exact target horizons 1–5; all five forecasts have one shared origin. |
| 2 | Leakage isolation | Implemented: mutate only five held-out prices; each model/horizon prediction/status stays equal while actuals/errors change. Fingerprints are compared separately and may change. |
| 3 | Calendar semantics | Implemented: weekend, exchange holiday, exceptional closure, and missing expected target session preserve exact target dates; no shift/interpolation occurs. |
| 4 | Explicit/ineligible origins | Implemented: explicit historical origin succeeds; weekend and missing-observation origins fail with actionable replay codes. |
| 5 | Training requirements and authoritative metadata | Implemented: expanding and rolling (63-, 126-, and 252-session) policies are asserted; expected, available, and actual training counts are distinguished; rejected/uninvoked models report no actual training data; missing retrospective and delayed strict availability are verified against actual execution metadata and shared point-in-time window construction; insufficient history and gap policies remain explicit. |
| 6 | Display boundaries and independence | Implemented: overview/detail contexts request 90/10 eligible observations and preserve forecasts, A1 research fingerprints, and training counts; requested display/warm-up start, actual first eligible observation, expected schedule, and missing-session reasons remain distinct. Up to 19 preceding eligible observations are supplied for MA-20 warm-up; strict cutoff eligibility and original observation-date/source mapping are verified. |
| 7 | Price basis | Implemented: normalized adjusted close is required; unknown adjustment semantics fail explicitly and raw close is never a fallback. |
| 8 | Evaluator equivalence | Implemented: replay forecast tuples match a separate single-origin A1.7.2 run; outcomes, error projection, existing per-horizon metrics/cohorts, tie policy, and verified artifact references are retained. |
| 9 | Provenance and mode | Implemented: strict cutoffs and declared availability are preserved; retrospective limitations remain visible; independent source verification is not claimed. Existing strict missing-evidence rejection remains covered by A1 tests. |
| 10 | Determinism/fingerprint/cancellation | Implemented: numerical forecasts and replay fingerprints repeat deterministically; changing effective canonical model configuration changes the new A2-V replay fingerprint; display settings change only replay identity and do not change the A1 research fingerprint; pre-cancelled replay throws `OperationCanceledException`. |
| 11 | Fixed model set | Implemented: replay DTO contains the fixed naive/drift/harmonic trio for each horizon and preserves explicit forecast/evaluation statuses. No model or parameter is added. |
| 12 | Workflow admission boundary | Implemented: the config-plus-adapted-dataset overload is internal; mismatched verified import and mismatched research mode are rejected before A1 research artifacts are published; public configuration-file execution remains covered. |

## Chart, CLI, and bundle tests

- Implemented: historical numerical points use contiguous eligible-observation indices and exact original-date/source mappings; schedule dates and missing-session reasons are parallel metadata. Historical overview defaults to 90 observations, detail to ten, and both preserve the exact five scheduled target dates/forecasts without a horizon-zero point.
- Implemented: MA-10/20 use complete checked-decimal observation windows across missing dates; up to 19 preceding eligible observations warm MA-20. Insufficient windows remain undefined, strict availability filtering is enforced, no interpolation occurs, and held-out mutation changes only applicable display-only post-origin values.
- Implemented: overview/detail views consume identical replay forecasts and evaluation results; missing actuals and failed/unavailable forecasts are never fabricated. Tests cover historical continuity across calendar gaps, forecast/index/date mapping, origin isolation, required visible numerical series, non-color model distinction, isolated forecast visibility, and preservation of all model results when hidden.
- Implemented: renderer semantics use ScottPlot `HorizontalSpan` for vertical evaluation shading and a compact external horizontal legend below the plot. Tests assert all requested short labels, responsive font metadata, Trading date axis title, origin marker without an axis annotation, exact target-date mappings, and preserved coordinate semantics.
- Implemented: held-out actual and per-model forecast origin connectors appear only when origin price and first target data exist; they remain renderer-only and do not add horizon-zero chart data or change replay forecasts. Missing target actuals and failed first forecasts do not receive connectors or bridge gaps.
- Implemented: compact availability summaries count actual outcomes and each model's successful forecasts from replay statuses only when coverage is incomplete; full statuses/diagnostics remain structured. Tests assert exact missing/failed counts and unchanged replay/chart-data fingerprints and forecast points.
- Implemented: responsive title/subtitle/integrity-warning layout and all five forecast-detail ISO target labels at default/minimum dimensions; 640×480 is retained as a tested layout configuration pending human readability acceptance.
- Implemented: Windows headless PNG smoke tests check signature, exact dimensions, checksum, package/runtime metadata, no-overwrite, cancellation, and immutable A1 artifact hashes after publication failures. No cross-platform byte equality or pixel snapshots are required.
- Decimal model/evaluation values remain unchanged; decimal-to-double conversion occurs only at the ScottPlot boundary. No metrics are reconstructed from chart coordinates.
- Implemented in `A2VIntegratedPipelineTests`: conversion-only and all three replay input modes run through the existing CLI routing using synthetic Yahoo/CSV fixtures; tests assert canonical CSV preservation, conversion artifact presence/absence, 15 comparison rows, exact five target mapping, both PNGs, manifest artifact checksums, deterministic numerical CSVs on repeat execution, strict-mode rejection without package publication, and duplicate/unknown/unsupported config rejection.
- Remaining targeted validation: malformed config, cancellation, missing/oversized/growing input, metadata conflicts, output collision/path traversal, import/research/render/manifest/publication failures, and package cleanup. These must return nonzero/actionable diagnostics without network fallback or successful partial package.
- Assert manifest hashes and references bind source JSON -> conversion report/CSV -> A1 import -> A1 run -> output artifacts. Tampering fails verification. Existing import/run artifacts remain immutable.
- Assert output collision fails without modifying existing results; failed pipeline does not publish a success-shaped partial bundle. Staging cleanup is bounded to the task's output path.
- Assert existing `aetherion a1 data import` and `aetherion a1 historical run|inspect|list|export` behavior remains compatible.
- A2-V.4 verifies the conversion report against exact generated CSV bytes and historical import configuration, including instrument, exchange, timezone, adjustment/volume policy, availability policy, source retrieval metadata, and source/CSV checksums.

## Test layers and regression gate

1. **Unit:** A2-V.1 conversion robustness and A2-V.3 SMA/options tests are implemented.
2. **Application/integration:** A2-V.1 synthetic conversion through A1.7.1; A2-V.2 replay through verified A1.7.2 artifacts; and A2-V.3 synthetic replay-to-PNG, strict availability, renderer semantics, and artifact preservation are implemented.
3. **Renderer/CLI:** Windows x64/.NET 10 headless PNG and A2-V.4 bounded reads, conversion/report/import consistency, both-view rendering, and staged manifest publication are verified; other RIDs are unverified.
4. **Regression:** full Release suite passed; accepted baselines/fixtures were not altered and no historic artifact was rewritten.

- A2-V.3 R2 validation: `dotnet restore` succeeded; Release solution build succeeded with 0 warnings/errors; targeted chart/options/SMA and replay integration tests passed 47/47; full Release suite passed 440/440 (189 Unit, 148 Integration, 103 Research; 0 failed/skipped). Five synthetic demos were generated and verified for PNG signature, dimensions, and SHA-256 on Windows x64/.NET 10. Human visual inspection is still required; no pixel-level or cross-platform rendering acceptance is claimed.
- A2-V.3 R2 synthetic demos were generated outside Git in `%TEMP%\aetherion-a2v3-r2-demos`:
  - `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v3-r2-demos\a2v3-r2-historical-overview-complete-1600x900-9bc2968bb4d3484aa0da6f19a787b162.png` — 1600×900 — SHA-256 `cb29135d01b33f9ee71c414fc466832c8469ec9d283e5e62b52e46b0c0d3d463`.
  - `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v3-r2-demos\a2v3-r2-forecast-detail-complete-1600x900-9bc2968bb4d3484aa0da6f19a787b162.png` — 1600×900 — SHA-256 `d504b800e4b4be631316ce9fe0c3a35584846a1573e41ba201043f1956b7f5a8`.
  - `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v3-r2-demos\a2v3-r2-historical-overview-missing-observations-1600x900-9bc2968bb4d3484aa0da6f19a787b162.png` — 1600×900 — SHA-256 `0a30323fc351167f04524275bae0416b88c47a4f06007b0ac68c3e13df36017a`.
  - `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v3-r2-demos\a2v3-r2-forecast-detail-missing-outcomes-failed-forecasts-1600x900-9bc2968bb4d3484aa0da6f19a787b162.png` — 1600×900 — SHA-256 `f49487c189a69f0313ed820c81e93779e0ffb92521a209a999a476e0daa085d7`.
  - `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v3-r2-demos\a2v3-r2-minimum-supported-640x480-9bc2968bb4d3484aa0da6f19a787b162.png` — 640×480 — SHA-256 `bd5c4cb20931c92b95ad6925247108294ac1934ac24841c09ddd113a6f1656de`.
	Automated signature/dimension/hash checks do not constitute visual acceptance. The project architect later inspected all five R3 images and accepted the presentation baseline.
- A2-V.3 R3 regenerated the same five synthetic demonstrations outside Git in `%TEMP%\aetherion-a2v3-r3-demos`:
  - `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v3-r3-demos\a2v3-r3-historical-overview-complete-1600x900-7c8db170152141f6a21f57b29e80f5a3.png` — 1600×900 — SHA-256 `c4fce65eb20ecd84b47f6a8de3d4c794776ba1143641c7c0420ca399519caf69`.
  - `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v3-r3-demos\a2v3-r3-forecast-detail-complete-1600x900-7c8db170152141f6a21f57b29e80f5a3.png` — 1600×900 — SHA-256 `7c864323244ec150f3eccdbfa1b1df02066bf6dfd4ef923b612fb7ffa5b08e3b`.
  - `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v3-r3-demos\a2v3-r3-historical-overview-missing-observations-1600x900-7c8db170152141f6a21f57b29e80f5a3.png` — 1600×900 — SHA-256 `7638c7cac952219a1d5dca9a878378bf7ce803d6da7736f99dc55609b60bfe77`.
  - `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v3-r3-demos\a2v3-r3-forecast-detail-missing-outcomes-failed-forecasts-1600x900-7c8db170152141f6a21f57b29e80f5a3.png` — 1600×900 — SHA-256 `4c0ae30b76cf39ca0a19f4e107f6b2b7505d7ee5f8c78cf9fc0db62ef38beaa6`.
  - `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v3-r3-demos\a2v3-r3-minimum-supported-640x480-7c8db170152141f6a21f57b29e80f5a3.png` — 640×480 — SHA-256 `88edfb77d078280077166f44cc2e02d57f1e4d5849314d52baf8582dd207fa85`.
	PNG signatures, dimensions, and hashes were verified. The project architect subsequently source-reviewed R3 and visually inspected all five images and accepted the baseline.
- A2-V.3 R3 validation: `dotnet restore` succeeded; Release solution build succeeded with 0 warnings/errors; targeted chart/options/SMA/replay tests passed 47/47; full Release suite passed 440/440 (189 Unit, 148 Integration, 103 Research; 0 failed/skipped). R3 PNG signatures, dimensions, and SHA-256 values were checked on Windows x64/.NET 10. The project architect accepted all five images after visual inspection.
- Native dependency reporting reads resolved package versions from `.deps.json`; actual native-runtime version is explicitly unavailable where not exposed by the managed API. Only Windows x64/.NET 10 was validated.

## A2-V.4 Release validation and synthetic CLI demonstration

- `dotnet restore .\Aetherion\Aetherion.slnx`: succeeded.
- `dotnet build .\Aetherion\Aetherion.slnx -c Release --no-restore`: succeeded with 0 warnings/errors.
- Targeted `YahooFinanceChartJsonConverterTests`: 42/42 passed.
- Focused integrated CLI pipeline tests: 8/8 passed, including unsupported provider/format registry pairs.
- Targeted conversion/import/replay/visualization/CLI integration selectors: 64/64 passed, including 8 new integrated CLI tests.
- Full Release regression suite: 448/448 passed (189 Unit, 156 Integration, 103 Research; 0 failed/skipped). This retains all 440 accepted baseline tests plus 8 new tests.
- Actual CLI entry point command (run twice with the same config): `dotnet run --no-build -c Release --project .\Aetherion\src\Aetherion.Cli\Aetherion.Cli.csproj -- a1 historical replay --config C:\Users\sylee\AppData\Local\Temp\aetherion-a2v4-demo-2cc6e035aa6e43aabfeab34d8c6416a8\replay-config.json`.
- Synthetic source/config were outside Git under `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v4-demo-2cc6e035aa6e43aabfeab34d8c6416a8`; the local Yahoo-shaped fixture contains 125 source and 125 admitted observations, generated from synthetic prices only. Source SHA-256: `e858eb66f8674ff8b54482e2015036f89a4bc8b287e10af4e422991a2ecb6ba4`.
- Default origin: `2023-06-26`; scheduled targets: `2023-06-27`, `2023-06-28`, `2023-06-29`, `2023-06-30`, `2023-07-03`. Forecasts: 15/15 successful across the three models; outcomes: 5/5 available. Mode: retrospective.
- Run 1 package: `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v4-demo-2cc6e035aa6e43aabfeab34d8c6416a8\results\SYNTH\replay-64e19863da8645d4896a308cc2a12bcd`. Historical import `import-7d24032fbd964e3da01d003027dbd540`; import fingerprint `aetherion.a1.historical-import.v1:f82c371d7cb8133e674867832b459cea237c0771e34441083507be3bae763aba`. Research run `run-03628af75de347d0954df6cd8c2af5d6`; research fingerprint `aetherion.a1.historical-research.v1:84c9ebbc4712d0e5bcfc972a5c8cac5de1b5eef50e0537ce6b0bf6cedd240b1b`.
- Run 2 package: `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v4-demo-2cc6e035aa6e43aabfeab34d8c6416a8\results\SYNTH\replay-4aa0009e380540e68b95b3c81972a3f1`. The import/research fingerprints matched Run 1; operational IDs, timestamps, replay JSON (which includes run-scoped metadata), conversion report, effective replay configuration, and manifest hashes differed as expected.
- The comparison CSV (3,750 bytes; SHA-256 `5b63a677179274179c29df62d0c19f6661d50284ae9acf7f4244d7cf07dd1d98`) and metrics CSV (8,882 bytes; SHA-256 `a30ba52fd7fbb39a3d8c88a4ee82c13ecdb3e1fa53e511363f6cf3e08c9a53dc`) matched byte-for-byte across runs. Structured forecast tuples also matched. Every artifact path/size/hash in both package manifests was re-verified.
- Run 1 artifact inventory:

| File | Bytes | SHA-256 |
|---|---:|---|
| `SYNTH_conversion_report.json` | 3,190 | `056455e53e067c467ec8694540063318aee96e61a75c90b44959c00ab6d69259` |
| `SYNTH_forecast_comparison.csv` | 3,750 | `5b63a677179274179c29df62d0c19f6661d50284ae9acf7f4244d7cf07dd1d98` |
| `SYNTH_forecast_detail.png` | 66,814 | `efbd747683415e9c3a777f92c746d9ce38555e04dc57c5846a9a41ecc3b904d3` |
| `SYNTH_forecast_metrics.csv` | 8,882 | `a30ba52fd7fbb39a3d8c88a4ee82c13ecdb3e1fa53e511363f6cf3e08c9a53dc` |
| `SYNTH_forecast_replay.json` | 165,611 | `47e575b22772fe35fde9cef816189111f3fb5d3cfe6343d913ec6f2b507bc7bd` |
| `SYNTH_historical_overview.png` | 101,932 | `74fac1449322597a095dfacfdb2c7b8ecf073cdec68037874a52e8a01f90fa7a` |
| `SYNTH_market_data.csv` | 14,157 | `22976112bc423400ea9024e6e4aeb07710a6d9294af72d1bd95adf9d982d39df` |
| `config/conversion-config.json` | 1,059 | `1335d29732efdadaa5224f6ed0133d00eb78c55648d9811145c0d0cbd60ace9e` |
| `config/effective-replay-config.json` | 4,377 | `b218f3fa3a0743f5c73390516bbe3b0dd7c96d6f4b0513d0f423aa633d24262c` |
| `config/import-config.json` | 1,697 | `64169c75a4c198d33fea9cc04cb26ed5d5baf7fe71e62ec41a4e9011b949d204` |
| `config/replay-config.json` | 2,182 | `854bd11d3178bc37b6e2b0d4deb35cf8c405c481538a64a877ecf692000e1f1d` |
| `SYNTH_manifest.json` | 6,287 | `f9817b638ce1182cd53560520af3dba62a06d2daefa42d43f8fe7805f93aae4a` |

The manifest does not recursively inventory its own checksum; its SHA-256 is listed separately above and printed by the CLI. The demo images use the accepted R3 renderer; they are synthetic. Cross-platform PNG byte equality is not asserted.
