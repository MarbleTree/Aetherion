# A1.8 Real-Market Historical Validation Plan

**Status: BLOCKED — awaiting authorized genuine historical market data.** No real-market experiment has been run and no performance conclusion is available. This plan is preparatory only; it is not evidence that A1.8 has completed.

## Data availability and stop condition

The repository contains no user-supplied authorized historical stock-price dataset or import package. The only root-level CSV fixture, `fixtures/a0.4-sample.csv`, identifies itself as an Aetherion fixture and contains five fixture rows, not a genuine market history. Unit-test CSVs are likewise test fixtures. None is eligible for A1.8. No provider download, undocumented endpoint, or synthetic substitute will be used. The required user data is described in [the reproduction guide](A1_8_REPRODUCTION_GUIDE.md).

Proceed only after a user supplies or places locally a permitted CSV export and confirms its use/storage terms. Preserve the original source locally; do not commit restricted source data or exports.

## Candidate instruments and scope

| Symbol | Intended role | Status |
|---|---|---|
| SPY | Broad-market ETF context | Pending authorized data |
| MSFT | Large-cap individual stock | Pending authorized data |
| NVDA | Higher-volatility individual stock | Pending authorized data |

These are research candidates, not investment recommendations. Reduce scope to the instruments for which authorized, semantically usable adjusted-close data is actually provided. Record each source separately. Prefer five years of daily observations; three years is the minimum for a qualified initial comparison. A shorter file is only a data-pipeline smoke test and cannot support the planned conclusions.

## Admission and provenance

Use the existing A1.7.1 `a1 data import` workflow only. For each dataset, record provider and acquisition/export method, retrieval time, source file SHA-256, first/last session, observation count, exact source columns, adjustment and corporate-action semantics, availability evidence, applicable storage/redistribution terms, import ID/fingerprint, readiness, and all quality findings. Review missing sessions, duplicate/nontrading dates, invalid OHLC, adjusted-close validity, volume anomalies, and calendar findings. Do not repair or silently omit warnings.

The primary analysis requires normalized adjusted close with a defensible declared policy. If the provider methodology is unknown or adjustment semantics cannot be supported, do not admit that file to the primary forecast experiment. Ordinary exports without independently authenticated historical publication evidence use **Retrospective** mode; no run will be called verified point-in-time research.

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

## Required input before execution

Provide locally (or identify an existing local file path to) each authorized CSV and its source/acquisition and usage terms. Include `Date,Open,High,Low,Close,AdjustedClose,Volume` at minimum, plus provider adjustment-methodology details. State whether historical availability timestamps/revisions are authenticated or merely absent/declared. The template configuration and provenance fields are in `samples/a1.8/`.

## A2 recommendations

No A2 recommendation can be supported until real results exist. After the measured holdout is available, recommendations will be limited to questions justified by coverage and matched-cohort results; no model superiority, statistical significance, profitability, or strategy feasibility will be inferred from this plan.
