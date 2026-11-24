# Aetherion A2-V — Test Plan

**Status:** A2-V.0 architecture accepted; A2-V.1 conversion implementation and tests are present. Use current xUnit projects and synthetic provider-format fixtures. Do not require the A1.8 SPY CSV, original Yahoo history, network access, or a full market-data export. Conversion tests establish parsing/serialization/import compatibility, not source authenticity or predictive superiority. Replay, renderer, and integrated CLI rows remain future milestone tests.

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

Implemented test classes: `YahooFinanceChartJsonConverterTests` (unit) and `YahooFinanceConversionImportIntegrationTests` (actual importer workflow/store). All fixtures are synthetic.

## Replay and evaluation tests

| # | Behavior | Test and measurable assertion |
|---:|---|---|
| 1 | Default origin and targets | For complete synthetic calendar history, preserve the approved five-session replay behavior and horizons 1–5. Also test the accepted V0-R4 calendar-based default origin when the imported history does not extend through the latest expected session; `N <= 5` produces explicit insufficient-data failure. |
| 2 | Leakage isolation | Recording model receives no training observation/feature/normalization input after origin; one origin only; future actuals and post-origin indicators absent. |
| 3 | Holdout mutation | Keep origin-available data/config fixed, mutate only target actuals. Each model/horizon forecast value/status remains identical; applicable actual/error changes. Import/research fingerprints may change. |
| 4 | Calendar semantics | Weekend, holiday, exceptional closure and a missing expected session do not shift or compress targets; exact missing date remains unscored. |
| 5 | Training requirements | Short prefix/window below existing minimum returns existing explicit insufficient-history status; no silent shorter window or imputation. |
| 6 | Moving averages | Compare SMA-10/20 to hand-calculated trailing means; require full consecutive valid windows; gap-crossing/short-history values null; changing later values does not change earlier points. |
| 7 | Price basis | Synthetic raw close differs from adjusted close; origin/history/indicators/actuals use consistent normalized adjusted close and policy. Unsupported basis fails. |
| 8 | Evaluator equivalence | Compare replay forecast and metric content to existing A1.7.2 ledgers for equivalent import/origin/model/window/calendar/horizons, including status, exact dates, errors, tie/missing policies and coverage. |
| 9 | Provenance | Retrospective null evidence stays null and yields warning; strict mode missing evidence is rejected by existing rules and never falls back. No run/import time is substituted for retrieval/availability. |
| 10 | Determinism | Repeat with same verified import/config/software and compare numerical research content. Run IDs/timestamps can differ; existing fingerprint semantics remain unchanged. |
| 11 | Fixed model set | A1.7.2 v1 executes required naive/drift/harmonic set; visibility filters chart only. Unsupported arbitrary or single-model v1 configuration fails. |

## Chart, CLI, and bundle tests

- Assert chart coordinate map uses trading-session positions and exact calendar dates; defaults are 1600×900, 90-session display, horizon 5, MA-10/MA-20; training window is independent from chart range.
- Assert actuals, all visible forecast points, no scored h=0 anchor, origin marker, shaded evaluation window, missing target visibility, model line styles, adjusted-price/currency labels, and post-origin SMA retrospective marking in the renderer input/configuration.
- Assert decimal model/evaluation/export values are unchanged by renderer conversion to ScottPlot floating-point coordinates; no metrics are computed from chart coordinates.
- Smoke-test headless PNG creation in supported RID(s); validate dimensions/nonempty image and semantic series/configuration. Do not require cross-platform byte-identical PNG or brittle pixel snapshots unless fonts/native/runtime are pinned.
- Exercise conversion-only and integrated replay through the existing CLI routing with synthetic fixture. `--help`, malformed config, unknown/duplicate properties, cancellation, missing input, size limits, import/model/render/publication errors return nonzero/actionable diagnostics; no network fallback.
- Assert manifest hashes and references bind source JSON -> conversion report/CSV -> A1 import -> A1 run -> output artifacts. Tampering fails verification. Existing import/run artifacts remain immutable.
- Assert output collision fails without modifying existing results; failed pipeline does not publish a success-shaped partial bundle. Staging cleanup is bounded to the task's output path.
- Assert existing `aetherion a1 data import` and `aetherion a1 historical run|inspect|list|export` behavior remains compatible.
- At A2-V.4, compare the conversion report against exact generated CSV bytes and historical import configuration, including instrument, exchange, timezone, adjustment policy, availability policy, source retrieval metadata, and CSV checksum.

## Test layers and regression gate

1. **Unit:** A2-V.1 JSON validation/conversion/serialization/report and completion tests are implemented; future layers cover origin/calendar target planning, SMA, error projection, chart coordinate/model mapping and config validation.
2. **Application/integration:** A2-V.1 synthetic conversion through actual A1.7.1 importer and artifact store is implemented; future layers cover verified A1.7.2 path, strict/retrospective mode, missing outcomes, manifest tamper checks and integrated output publication.
3. **Renderer/CLI:** headless smoke test for supported target runtimes, synthetic chart semantics, help/config/error/no-overwrite/offline behavior. The future CLI must perform bounded file reads before allocating an entire input file.
4. **Regression:** targeted A0/A1/A2 suites and then full suite before implementation milestone completion; no baselines/fixtures altered and no historic artifact rewritten.

A five-session replay and visual chart are correctness demonstrations only. They are not validation of general model quality, independence across horizons, investment performance, or historical point-in-time validity. Accepted V0-R5 additionally calls for a default chart range of 90 historical sessions plus five evaluation sessions; the rendering tests must keep display range independent from training-window selection. Accepted V0-R6 requires deterministic research content to be separated from operational metadata and existing immutable A1 artifacts to remain intact if later rendering fails.
