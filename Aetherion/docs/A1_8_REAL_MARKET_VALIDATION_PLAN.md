# A1.8 Real-Market Historical Validation Plan

**Status: SPY retrospective experiment executed under A1.8 R1.** Findings are limited to one approximately two-year dataset and unknown historical provenance; this is not point-in-time-verified research or a trading-strategy evaluation.

## Data availability and limitations

The user supplied `SPY_Aetherion_A1_8.csv` with `samples/a1.8/SPY_Aetherion_A1_8_PROVENANCE.md`, identifying a Yahoo Finance chart-response conversion. Its expected CSV SHA-256 is retained in `samples/a1.8/SPY_Aetherion_A1_8_DATASET_RECORD.json`; the CSV is now kept outside the repository at a configurable local path. The original `SPY.json` is not present, so its original-file hash and conversion cannot be independently replayed. User provenance says source retrieval time was not recorded and Yahoo's exact adjustment methodology and revision lineage are undocumented. The data were evaluated only retrospectively under the A1.8 R1 admission refinement. No separate provider download, undocumented endpoint, or synthetic substitute was used.

The final A1.7.1 import completed with 500 accepted rows, no rejected rows, 500 unknown-availability warnings, and no missing sessions or errors. The identified 2025-01-09 exceptional closure is registered using the existing import calendar mechanism. Readiness remains `InsufficientProvenance` and its general `RetrospectiveResearchCompatible` value remains false because source retrieval time is unknown. A1.8 R1 permits null retrieval provenance only through the explicit retrospective adapter branch, only when it is the sole missing provenance field and the dataset otherwise passes structural, adjustment, and source-identity checks. Strict point-in-time admission remains unchanged and still requires complete availability and retrieval provenance.

The supplied source terms have not been independently confirmed. Preserve the CSV, import package, and full result export locally outside Git; do not redistribute restricted source or derived results. No source retrieval or row-availability timestamps are fabricated.

## Candidate instruments and scope

| Symbol | Intended role | Status |
|---|---|---|
| SPY | Broad-market ETF context | Evaluated retrospectively; limited evidence |
| MSFT | Large-cap individual stock | Pending authorized data |
| NVDA | Higher-volatility individual stock | Pending authorized data |

These are research candidates, not investment recommendations. Reduce scope to the instruments for which authorized, semantically usable adjusted-close data is actually provided. Record each source separately. Prefer five years of daily observations; three years is the minimum for a qualified initial comparison. A shorter file is only a data-pipeline smoke test and cannot support the planned conclusions.

## Admission and provenance

Use the existing A1.7.1 `a1 data import` workflow only. For each dataset, record provider and acquisition/export method, retrieval time, source file SHA-256, first/last session, observation count, exact source columns, adjustment and corporate-action semantics, availability evidence, applicable storage/redistribution terms, import ID/fingerprint, readiness, and all quality findings. Review missing sessions, duplicate/nontrading dates, invalid OHLC, adjusted-close validity, volume anomalies, and calendar findings. Do not repair or silently omit warnings.

The import used `ProviderDefined` solely because the supplied provenance identifies the CSV `AdjustedClose` values as Yahoo's `indicators.adjclose[0].adjclose`; the recorded policy description explicitly states that exact methodology, corporate-action semantics, and revision history are not documented or independently verified. No `SplitAdjusted`, `DividendAdjusted`, or other specific semantics were asserted. This import normalizes the provider-supplied field, but still does not establish historical adjustment vintages. Availability is `UnknownHistoricalAvailability`; no per-row timestamps were added. The identified 2025-01-09 calendar closure is explicitly registered; no row was repaired or interpolated.

Ordinary exports without independently authenticated historical publication evidence use **Retrospective** mode; no run is called verified point-in-time research. Null source retrieval time stays null throughout import and research artifacts. The actual package import time is separate snapshot-creation metadata and never substitutes for source retrieval. Do not substitute the import timestamp or file modification time.

## Predeclared experiment

- Models: `baseline.naive` / `1.0`, `baseline.drift` / `1.0`, and `tensorspace.harmonic` / `1.0`.
- Horizons: 1, 2, 3, 4, and 5 trading sessions.
- Harmonic configuration: accepted fixed A1.3 settings, including `frequencyCyclesPerSession = 0.05`; no frequency/window/threshold search.
- Training: expanding window, minimum 60 observations, no post-origin observations, no imputation. Keep identical settings across instruments unless an explicitly recorded compatibility issue prevents it.
- Mode: `Retrospective`, `RetrospectiveImportedSnapshot`, with no invented timestamps or point-in-time claim.
- Evaluation: use the last 252 available sessions (approximately 12 months) as the final holdout when at least three years of observations are available. Fix exact session endpoints from the imported date range before the first model run. Keep earlier data as training/development history and do not inspect holdout performance to change boundaries or configuration.
- Origins: stride 1 unless resource checks performed before execution require a different fixed stride. Set origin endpoints so target observations are within the imported history; record the exact selected sessions before running. Never select origins based on model success.
- Comparison: report own coverage and A1.4 metrics for each model/horizon, plus the same-origin/same-target three-model matched cohort. Relative MAE below/equal/above 1 is interpreted only when defined.
- Repeatability: run at least one instrument twice with the exact same research-relevant configuration. Confirm identical research fingerprint, forecast ledger, evaluation ledger, and report research content while allowing run IDs/timestamps to differ.

## Resource and secondary-analysis plan

Before execution, count the predeclared origin sessions after the 60-observation warm-up. Forecast/evaluation row count is approximately `origins × 3 models × 5 horizons`; harmonic model calls are approximately `origins`. Confirm the existing 64 MiB per-research-artifact bound has sufficient headroom using actual estimated rows and serialized-size measurements. If needed, choose a fixed stride or fixed chronological batches before inspecting results; do not tune the stride against model outcomes.

Secondary descriptions will be considered only after the primary experiment is frozen. If feasible without production infrastructure, define origin-time regimes from data through each origin only: 20-session annualized standard deviation of daily log returns (high volatility at or above a predeclared 25% threshold) and 60-session adjusted-close return (up/down/flat by sign). Any up/down outcome grouping will be clearly labeled as post-origin descriptive stratification, not a predictor or selection rule. If reliable implementation is not small and auditable, defer regime analysis. Overlapping forecast horizons are dependent; no naive independent-observation significance claims will be made.

## Additional data and future research

For additional instruments, provide authorized CSVs with source/acquisition and usage terms, at least `Date,Open,High,Low,Close,AdjustedClose,Volume`, and explain adjustment methodology. State whether availability/revision evidence is independently authenticated or absent/declared. Templates are in `samples/a1.8/`; do not begin A2 or reuse this holdout for tuning.

For SPY, the frozen config `samples/a1.8/SPY_Aetherion_A1_8_RESEARCH.json` specifies evaluation targets 2025-11-21..2026-11-23 (252 observations), origins 2025-11-14..2026-11-16 (252 origins), stride 1, 3,780 forecast/evaluation rows, and 252 harmonic calls. **Execution-order deviation:** the separate date-sequence preflight was performed after both reported runs, not before the first run; it confirmed all target observations were present and expected in-window cohorts of 248, 249, 250, 251, and 252 across horizons 1–5. No boundaries or model settings changed after seeing results. The actual ordering does not meet the requested pre-run verification sequence and is documented in the results report. Measured results are in `A1_8_REAL_MARKET_VALIDATION_RESULTS.md`.

## A2 recommendations

The single SPY holdout did not show a harmonic MAE improvement over naive; drift was close to naive with small mixed differences. This finding is limited to the short retrospective sample and supports neither model superiority nor profitability claims. Obtain longer authorized multi-instrument history and predeclare new holdouts before broader research; A2 remains unstarted.
