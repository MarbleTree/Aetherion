# Aetherion A2-V — Test Plan

**Status:** A2-V.0 architecture, A2-V.1 R1 conversion, A2-V.2 R1 replay, and A2-V.3 headless rendering/tests are implemented. Use xUnit and synthetic fixtures only. No A1.8 SPY CSV, Yahoo history, network access, or full market-data export is required. Conversion tests do not establish source authenticity; replay/chart tests do not establish predictive superiority. Integrated CLI and bundle-publication tests remain A2-V.4.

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
| 6 | Display boundaries and independence | Implemented: 90- and 30-session replay contexts preserve forecasts, A1 research fingerprints, and training counts; requested display/warm-up start, actual first eligible observation, and expected/available/missing sessions are distinct. A2-V.3 verifies exact scheduled ordinals and strict-availability gaps. |
| 7 | Price basis | Implemented: normalized adjusted close is required; unknown adjustment semantics fail explicitly and raw close is never a fallback. |
| 8 | Evaluator equivalence | Implemented: replay forecast tuples match a separate single-origin A1.7.2 run; outcomes, error projection, existing per-horizon metrics/cohorts, tie policy, and verified artifact references are retained. |
| 9 | Provenance and mode | Implemented: strict cutoffs and declared availability are preserved; retrospective limitations remain visible; independent source verification is not claimed. Existing strict missing-evidence rejection remains covered by A1 tests. |
| 10 | Determinism/fingerprint/cancellation | Implemented: numerical forecasts and replay fingerprints repeat deterministically; changing effective canonical model configuration changes the new A2-V replay fingerprint; display settings change only replay identity and do not change the A1 research fingerprint; pre-cancelled replay throws `OperationCanceledException`. |
| 11 | Fixed model set | Implemented: replay DTO contains the fixed naive/drift/harmonic trio for each horizon and preserves explicit forecast/evaluation statuses. No model or parameter is added. |
| 12 | Workflow admission boundary | Implemented: the config-plus-adapted-dataset overload is internal; mismatched verified import and mismatched research mode are rejected before A1 research artifacts are published; public configuration-file execution remains covered. |

## Chart, CLI, and bundle tests

- Implemented: exact scheduled history and target ordinals use the replay calendar schedule, including weekends, holiday and exceptional closure exclusions; missing history/outcomes remain gaps. Default chart uses 90 scheduled historical sessions plus five targets; no horizon-zero forecast point is present.
- Implemented: SMA-10/20 complete windows, 19-session warm-up, missing-session invalidation, checked-decimal overflow diagnostics, no future leakage, and held-out mutation affecting only applicable post-origin SMA values.
- Implemented: fixed three-model styles/statuses, origin/evaluation display mapping, adjusted-close/currency/provenance warnings, uninvoked-model metadata, presentation independence, invalid options and allocation bounds.
- Implemented: Windows headless PNG smoke test checks signature, exact dimensions, checksum, package/runtime metadata, no-overwrite, cancellation, and immutable A1 artifact hashes after publication failures. No cross-platform byte equality or pixel snapshots are required.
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

- Completed A2-V.3 validation: restore succeeded; Release solution build succeeded with 0 warnings/errors; chart/SMA/options tests passed 18/18; historical replay/importer integration tests passed 32/32; full Release suite passed 434/434 (189 Unit, 142 Integration, 103 Research; 0 failed/skipped). Headless PNG was tested on Windows x64/.NET 10 only.
- A2-V.3 R1 validation: Release restore/build succeeded with 0 warnings/errors; chart option tests 12/12, SMA tests 6/6, and historical replay integration class 27/27 passed (45 targeted tests total); full Release regression passed 438/438 (189 Unit, 146 Integration, 103 Research; 0 failed/skipped). Headless demos were generated and signature/dimensions/checksums verified; human visual inspection remains outstanding because the current image viewer cannot read image bytes.
- Native dependency reporting reads resolved package versions from `.deps.json`; actual native-runtime version is explicitly unavailable where not exposed by the managed API. Only Windows x64/.NET 10 was validated.
