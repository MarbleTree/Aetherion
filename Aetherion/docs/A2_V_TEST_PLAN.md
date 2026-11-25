# Aetherion A2-V — Test Plan

**Status:** A2-V.0 architecture, A2-V.1 R1 conversion, A2-V.2 R1 replay, and A2-V.3 R2 observation-domain rendering/tests are implemented. Use xUnit and synthetic fixtures only. No A1.8 SPY CSV, Yahoo history, network access, or full market-data export is required. Conversion tests do not establish source authenticity; replay/chart tests do not establish predictive superiority. Integrated CLI and bundle-publication tests remain A2-V.4.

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
- Implemented: renderer semantics use ScottPlot `HorizontalSpan` for vertical evaluation shading and an external right-edge legend panel; minimum/default dimensions, compact annotations, target-date labels, adjusted-close/currency/provenance warnings, uninvoked-model metadata, and presentation independence are asserted.
- Implemented: Windows headless PNG smoke tests check signature, exact dimensions, checksum, package/runtime metadata, no-overwrite, cancellation, and immutable A1 artifact hashes after publication failures. No cross-platform byte equality or pixel snapshots are required.
- Decimal model/evaluation values remain unchanged; decimal-to-double conversion occurs only at the ScottPlot boundary. No metrics are reconstructed from chart coordinates.
- Exercise conversion-only and integrated replay through the existing CLI routing with synthetic fixture. `--help`, malformed config, unknown/duplicate properties, cancellation, missing input, size limits, import/model/render/publication errors return nonzero/actionable diagnostics; no network fallback.
- Assert manifest hashes and references bind source JSON -> conversion report/CSV -> A1 import -> A1 run -> output artifacts. Tampering fails verification. Existing import/run artifacts remain immutable.
- Assert output collision fails without modifying existing results; failed pipeline does not publish a success-shaped partial bundle. Staging cleanup is bounded to the task's output path.
- Assert existing `aetherion a1 data import` and `aetherion a1 historical run|inspect|list|export` behavior remains compatible.
- At A2-V.4, compare the conversion report against exact generated CSV bytes and historical import configuration, including instrument, exchange, timezone, adjustment policy, availability policy, source retrieval metadata, and CSV checksum.

## Test layers and regression gate

1. **Unit:** A2-V.1 conversion robustness and A2-V.3 SMA/options tests are implemented.
2. **Application/integration:** A2-V.1 synthetic conversion through A1.7.1; A2-V.2 replay through verified A1.7.2 artifacts; and A2-V.3 synthetic replay-to-PNG, strict availability, renderer semantics, and artifact preservation are implemented.
3. **Renderer/CLI:** Windows x64/.NET 10 headless PNG is verified. Other RIDs are unverified. Integrated CLI, bounded input reading, conversion-report/CSV/import-configuration consistency, and complete bundle publication remain A2-V.4.
4. **Regression:** targeted A0/A1/A2 suites and then full suite before implementation milestone completion; no baselines/fixtures altered and no historic artifact rewritten.

- A2-V.3 R2 validation: `dotnet restore` succeeded; Release solution build succeeded with 0 warnings/errors; targeted chart/options/SMA and replay integration tests passed 47/47; full Release suite passed 440/440 (189 Unit, 148 Integration, 103 Research; 0 failed/skipped). Five synthetic demos were generated and verified for PNG signature, dimensions, and SHA-256 on Windows x64/.NET 10. Human visual inspection is still required; no pixel-level or cross-platform rendering acceptance is claimed.
- A2-V.3 R2 synthetic demos were generated outside Git in `%TEMP%\aetherion-a2v3-r2-demos`:
  - `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v3-r2-demos\a2v3-r2-historical-overview-complete-1600x900-9bc2968bb4d3484aa0da6f19a787b162.png` — 1600×900 — SHA-256 `cb29135d01b33f9ee71c414fc466832c8469ec9d283e5e62b52e46b0c0d3d463`.
  - `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v3-r2-demos\a2v3-r2-forecast-detail-complete-1600x900-9bc2968bb4d3484aa0da6f19a787b162.png` — 1600×900 — SHA-256 `d504b800e4b4be631316ce9fe0c3a35584846a1573e41ba201043f1956b7f5a8`.
  - `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v3-r2-demos\a2v3-r2-historical-overview-missing-observations-1600x900-9bc2968bb4d3484aa0da6f19a787b162.png` — 1600×900 — SHA-256 `0a30323fc351167f04524275bae0416b88c47a4f06007b0ac68c3e13df36017a`.
  - `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v3-r2-demos\a2v3-r2-forecast-detail-missing-outcomes-failed-forecasts-1600x900-9bc2968bb4d3484aa0da6f19a787b162.png` — 1600×900 — SHA-256 `f49487c189a69f0313ed820c81e93779e0ffb92521a209a999a476e0daa085d7`.
  - `C:\Users\sylee\AppData\Local\Temp\aetherion-a2v3-r2-demos\a2v3-r2-minimum-supported-640x480-9bc2968bb4d3484aa0da6f19a787b162.png` — 640×480 — SHA-256 `bd5c4cb20931c92b95ad6925247108294ac1934ac24841c09ddd113a6f1656de`.
  Automated signature/dimension/hash checks do not constitute visual acceptance; request human inspection. Available image inspection cannot confirm text clipping, overlap, or legibility.
- Native dependency reporting reads resolved package versions from `.deps.json`; actual native-runtime version is explicitly unavailable where not exposed by the managed API. Only Windows x64/.NET 10 was validated.
