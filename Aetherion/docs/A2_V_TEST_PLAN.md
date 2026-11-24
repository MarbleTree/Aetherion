# Aetherion A2-V — Future Test Plan

**Status: Test design only; no A2-V production code or tests are implemented.** Use current xUnit projects and synthetic provider-format fixtures. Do not require the A1.8 SPY CSV, original Yahoo history, network access, or a full market-data export. Tests establish conversion/replay/output correctness, not predictive superiority.

## Conversion tests

| Area | Measurable assertions |
|---|---|
| Schema and limits | Valid synthetic single-result daily chart parses; malformed UTF-8/JSON, duplicate JSON properties, `chart.error`, no result, multiple results, unsupported interval, missing arrays/metadata, size/depth/row overflow, and array-length mismatch fail explicitly without partial publication. |
| Metadata | Symbol/instrument/exchange/timezone/currency/granularity map only through declared mappings; inconsistent or unsupported metadata fails or requires explicit override. No ticker-only identity guess. |
| Timestamps and alignment | Unix seconds convert to exchange-local dates across timezone/DST examples; machine timezone does not matter. Values/volumes remain aligned by original index. Nulls and invalid elements do not shift following values; unparseable timestamp reports its original index. |
| Numeric fidelity | Decimal parsing and invariant CSV serialization preserve representable source precision; integral volume remains integral; locale changes do not alter output. No intermediate `double` or rounding. |
| Completion | Explicit completed-session boundary includes only eligible dates and reports later row index/date/reason; explicit last-row exclusion excludes exactly one; absent/ambiguous completion policy fails. Completion never populates source retrieval or row availability. |
| CSV/import compatibility | Output header/order and optional columns match existing A1.7.1 importer; run generated CSV through importer to verify real validation/fingerprint path. Missing adjusted close is not synthesized; duplicate dates/OHLC/volume/calendar rules are delegated to existing import policy. |
| Provenance/report | Source hash covers exact original bytes; CSV hash covers exact serialized bytes; source retrieval/availability/revision remain null absent evidence; report identifies converter/provider/schema/config, included/excluded counts, warnings and reasons. Same bytes/config/version yield deterministic CSV/report research content, excluding operational execution time. |
| Offline boundary | Test converter with in-memory/local fixture and assert no HTTP/acquisition dependency or hidden downloader path. |

## Replay and evaluation tests

| # | Behavior | Test and measurable assertion |
|---:|---|---|
| 1 | Five-session default | For 500 completed contiguous sessions, origin is observation 495 (one-based), eligible prefix ends at 495, targets are next five expected calendar sessions and map to horizons 1–5. Test `N <= 5` explicit insufficient-data failure. |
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

## Test layers and regression gate

1. **Unit:** JSON validation/conversion/serialization/report, completion policy, origin/calendar target planning, SMA, error projection, chart coordinate/model mapping and config validation.
2. **Application/integration:** synthetic conversion through actual A1.7.1 importer, verified A1.7.2 artifact path, strict/retrospective mode, missing outcomes, manifest tamper checks and integrated output publication.
3. **Renderer/CLI:** headless smoke test for supported target runtimes, synthetic chart semantics, help/config/error/no-overwrite/offline behavior.
4. **Regression:** targeted A0/A1/A2 suites and then full suite before implementation milestone completion; no baselines/fixtures altered and no historic artifact rewritten.

A five-session replay and visual chart are correctness demonstrations only. They are not validation of general model quality, independence across horizons, investment performance, or historical point-in-time validity.
