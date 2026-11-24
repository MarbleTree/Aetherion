# A1.8 Real-Market Historical Validation Results

**Status: Executed for SPY as a retrospective experiment; conclusions are limited by approximately two years of data and unknown provenance.** This is not verified point-in-time research and does not establish a trading strategy.

## A. Executive summary

- Instrument: SPY ETF, one dataset, 500 daily observations from 2024-11-25 through 2026-11-23 (approximately two years; below the preferred three-year minimum).
- Mode: `Retrospective`; no source-retrieval or historical-availability timestamps were inferred.
- Evaluation holdout: 2025-11-21 through 2026-11-23. Predeclared origins were 2025-11-14 through 2026-11-16, daily stride, 252 eligible origins.
- All three models completed all 252 attempts at each of five horizons; zero missing outcomes, model failures, and other forecast failures.
- Harmonic forecasting did **not** improve MAE over naive at any horizon. Matched-cohort relative MAE was 3.403, 2.379, 2.101, 1.895, and 1.721 for horizons 1–5. Drift was close to naive, modestly better at horizons 2–3 and modestly worse at 1, 4, and 5.
- Results repeated exactly for research-content artifacts. These descriptive results do not support generalization beyond this instrument and period.

## B. Dataset provenance and admission

| Item | SPY record |
|---|---|
| Provider / acquisition | Yahoo Finance chart-response data, user-provided CSV conversion; original `SPY.json` is absent, so its reported checksum and conversion cannot be independently replayed |
| Instrument | SPY; `US:NYSEARCA:SPY`; ETF; USD |
| CSV sessions / observations | 2024-11-25..2026-11-23; 500 accepted, 0 rejected |
| CSV SHA-256 | `ac71a1924d75a63ec97ec8cabd3582b249c480699cfc8a7a31e6c7a6b567efc6` (matches supplied provenance) |
| Source retrieval / historical availability | Unknown / absent; no values fabricated; no independent point-in-time evidence |
| Adjusted close | Yahoo's supplied `indicators.adjclose[0].adjclose` preserved using `ProviderDefined`. Exact corporate-action methodology, adjustment vintage, and revision lineage are undocumented and unverified; no split/dividend semantics are asserted. |
| Source terms | Storage/redistribution terms are not confirmed; raw source and full exports remain outside Git. |
| Calendar | `us-equity/1.0`, exceptional closure `2025-01-09` registered in the import configuration |
| Quality | 500 unknown-availability warnings, 0 errors, 0 missing sessions after registering the closure; no repair or interpolation |
| Readiness | `InsufficientProvenance`; strict point-in-time and independently verified readiness remain false. Retrospective execution was admitted only through the explicit A1.8 R1 path for unknown retrieval time. |

The CSV checksum matches the supplied provenance. It reports original JSON SHA-256 `e3b067ba999dbbcedbccdeff240ce7eac6fb324480321888c3c8f131ebcb74b1`, but the original JSON is unavailable for verification. Import package is stored outside Git under `Aetherion-A1.8-local-data\SPY\historical-store`.

For A1.8.2, the CSV itself is kept outside the repository at the configurable local input path described in the [reproduction guide](A1_8_REPRODUCTION_GUIDE.md); its expected SHA-256 remains recorded above and in the dataset record. The original Yahoo JSON and full research export are not committed. Removing the CSV from the current Git tree does not erase it from earlier commits; history has not been rewritten. Results below are the recorded A1.8.1 metrics and are unchanged by this cleanup.

- Import ID: `import-0d7d1382b85a42b7a9c90bb1a82674fe`
- Historical-import fingerprint: `aetherion.a1.historical-import.v1:fe9d0b864f54a634491b3790ca1cc388685e04790335c84d5b6b2bf8a62f3192`
- Normalization: `aetherion.a1.csv-importer.v1`
- Package imported at `2026-11-24T21:03:37.6710930Z`; this is Aetherion package-import time, **not** Yahoo retrieval time.

## C. Experiment configuration

Configuration: [`SPY_Aetherion_A1_8_RESEARCH.json`](../samples/a1.8/SPY_Aetherion_A1_8_RESEARCH.json).

- Mode `Retrospective`; `RetrospectiveImportedSnapshot`; cutoff enforcement off.
- Models: `baseline.naive` / `1.0`, `baseline.drift` / `1.0`, `tensorspace.harmonic` / `1.0`; horizons 1–5 trading sessions.
- Harmonic: fixed `0.05` cycles/session, linear trend enabled, minimum 60 observations, condition-number limit 10,000,000, relative tolerance `1e-8`, absolute tolerance `1e-10`. No holdout tuning.
- Expanding training window, minimum 60 observations, `AllowGapsWithoutImputation`; no post-origin observations.
- Holdout: last 252 available sessions, 2025-11-21..2026-11-23. Origins 2025-11-14..2026-11-16, stride 1. Boundaries were fixed before forecasting.
- 252 origins × 3 models × 5 horizons = 3,780 forecast and 3,780 evaluation rows; 252 harmonic calls. All expected evaluation outcomes were available.
- Primary comparison uses A1.4 calculations and same-origin/same-target three-model matched cohorts; counts at horizons 1–5 are 248, 249, 250, 251, and 252.

**Execution-order deviation:** the separate date-sequence preflight confirming target availability and these cohort counts was performed after both recorded research runs, rather than before the first run as requested. The holdout and configuration had been frozen beforehand and were not changed after observing results. The post-run preflight confirms the recorded counts but does not satisfy the requested pre-run verification order.

## D. Results

Each model/horizon had 252 eligible origins, 252 attempts, 252 successes, 0 missing outcomes, 0 model failures, and 0 other failures. Scoreable counts match the cohort sizes below. The unscored origins at horizons 1–4 target dates before the declared evaluation window, not missing data or model failures.

| Horizon | Matched n | Model | Scoreable | MAE | RMSE | Directional accuracy | Relative MAE vs naive |
|---:|---:|---|---:|---:|---:|---:|---:|
| 1 | 248 | Naive | 248 | 4.6326028266 | 6.2152704743 | 0.0000 | 1.0000 |
| 1 | 248 | Drift | 248 | 4.6349095286 | 6.2168881140 | 0.5161 | 1.0005 |
| 1 | 248 | TensorSpace harmonic | 248 | 15.7668903097 | 19.9786106331 | 0.5363 | 3.4035 |
| 2 | 249 | Naive | 249 | 6.7883328193 | 8.6498847881 | 0.0000 | 1.0000 |
| 2 | 249 | Drift | 249 | 6.7476542618 | 8.6579542676 | 0.5462 | 0.9940 |
| 2 | 249 | TensorSpace harmonic | 249 | 16.1465370743 | 20.4798668318 | 0.5181 | 2.3786 |
| 3 | 250 | Naive | 250 | 7.8854504840 | 10.2215467630 | 0.0000 | 1.0000 |
| 3 | 250 | Drift | 250 | 7.8568174110 | 10.2410551164 | 0.5520 | 0.9964 |
| 3 | 250 | TensorSpace harmonic | 250 | 16.5648289520 | 21.1127692676 | 0.4880 | 2.1007 |
| 4 | 251 | Naive | 251 | 9.0053589641 | 12.0001194217 | 0.0000 | 1.0000 |
| 4 | 251 | Drift | 251 | 9.0477861793 | 12.0505428974 | 0.5299 | 1.0047 |
| 4 | 251 | TensorSpace harmonic | 251 | 17.0673947557 | 22.0848303231 | 0.4701 | 1.8952 |
| 5 | 252 | Naive | 252 | 10.1189982460 | 13.3655088370 | 0.0000 | 1.0000 |
| 5 | 252 | Drift | 252 | 10.1852576977 | 13.4402834817 | 0.5278 | 1.0065 |
| 5 | 252 | TensorSpace harmonic | 252 | 17.4147904984 | 22.5700708009 | 0.4960 | 1.7210 |

Price-error metrics are in USD per provider-supplied adjusted share. Relative MAE is evaluated against naive on the matched cohort. All metrics are defined. Naive directional accuracy is zero because unchanged-price forecasts are ties and the predeclared tie policy counts ties as incorrect; this is not a forecast failure.

Harmonic MAE was substantially higher than naive at every tested horizon despite complete coverage. Drift's relative MAE was near 1 with small mixed differences. MAE increased with horizon for all three models. These are descriptive results; overlapping horizons are not independent.

## E. Cross-instrument and secondary analysis

Only SPY was supplied; cross-instrument consistency cannot be assessed. Earlier/later, regime, up/down, and volatility-stratified results were not calculated. Regime analysis is deferred rather than introducing a new indicator framework or post-hoc labels in this milestone.

## F. Failure and coverage analysis

- Forecast attempts/successes: 3,780/3,780; model failures: 0; other failures: 0; missing outcomes: 0.
- Scoreable coverage by horizon: 248/252 (98.41%), 249/252 (98.81%), 250/252 (99.21%), 251/252 (99.60%), and 252/252 (100%). Unscored origins are outside the evaluation target window.
- Matched-cohort MAE, RMSE, directional accuracy, and relative MAE were defined at all horizons; no results were replaced with zero or omitted.

## G. Methodological limitations

1. Retrospective session-date filtering does not establish what values were available at each origin. Source retrieval time and per-observation availability are unknown.
2. The downloaded adjusted-price series may incorporate later corporate actions or provider revisions; exact adjustment methodology and historical vintage are unverified.
3. Original source JSON is absent, so its reported hash and CSV conversion cannot be replay-verified. Provider usage/storage rights remain unconfirmed.
4. Approximately two years of data are below the preferred three-year minimum. Only one instrument and limited market conditions were evaluated; selection and survivorship bias are uncontrolled.
5. Horizons overlap; no independence-based significance or formal hypothesis testing is claimed.
6. Transaction costs, slippage, liquidity, execution feasibility, portfolio construction, and trading profitability are not evaluated.
7. The exceptional closure fixes the identified 2025-01-09 calendar gap, but the imported calendar is not an authoritative history of every market event.

## H. A2 implications (A2 not started)

- Do not promote the fixed-frequency harmonic model on this evidence: it had 1.72–3.40× naive MAE on these matched cohorts.
- Drift was near naive and not consistently better. Keep naive as a meaningful baseline.
- Before model tuning or stronger claims, acquire longer authorized data across multiple instruments and predeclare new holdouts; investigate harmonic underperformance across broader samples without reusing this holdout for tuning.
- Nothing here establishes model usefulness in a trading strategy. A2 is not begun.

## Run identities and repeatability

- First run: `run-f7ce4c91e0f847958a5bd6bcbb8724fb`; repeat: `run-59bce7d79a7a4249bf5732bc4e64aa45`.
- Shared research fingerprint: `aetherion.a1.historical-research.v1:fd60e1a61d9af3f9ff6f010e84d135142ccb71b41a0028427d5c1161458f2128`.
- `specification.json`, `forecast-ledger.json`, `evaluation-ledger.json`, and `report.json` have identical SHA-256 hashes across runs. Operational IDs and execution timestamps differ.
- Full export remains outside Git at `Aetherion-A1.8-local-data\SPY\SPY_A1_8_EXPORT.json`; no raw source or potentially restricted derived export is committed.