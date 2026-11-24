# A1.8 Real-Market Validation Results

**Status: PENDING — A1.8 has not completed.** The required authorized genuine historical market data was not present in the repository or supplied with this task. Per the A1.8 stop condition, no forecasting experiment was run and no synthetic dataset was substituted.

## Executive summary

- Genuine instruments analyzed: none.
- Research mode / evaluation range / observations / origins: not applicable; no eligible historical imports exist.
- Naive, drift, and harmonic model comparisons: not run.
- Matched-cohort MAE, RMSE, directional accuracy, relative MAE, model failures, and coverage: unavailable, not zero.
- Repeatability check: not run because there is no authorized data input.
- Conclusions about horizons, regimes, instruments, or whether improvements merit follow-up: none can be drawn.

## Dataset provenance

| Candidate | Provider / acquisition | Sessions / observations | Source SHA-256 | Adjustment policy / semantics | Quality / readiness | Status |
|---|---|---|---|---|---|---|
| SPY | Not supplied | Not available | Not available | Not assessed | Not assessed | Pending authorized CSV |
| MSFT | Not supplied | Not available | Not available | Not assessed | Not assessed | Pending authorized CSV |
| NVDA | Not supplied | Not available | Not available | Not assessed | Not assessed | Pending authorized CSV |

The repository's `fixtures/a0.4-sample.csv` is a five-row Aetherion fixture explicitly labeled as such. It is not genuine market data and was not admitted. Unit-test CSVs are test data and were not admitted either.

## Experiment configuration and results

The intended fixed model set, horizons 1–5, 0.05 cycles/session harmonic configuration, expanding training policy, retrospective mode, last-252-session holdout rule, matched-cohort policy, and repeatability check are predeclared in [the validation plan](A1_8_REAL_MARKET_VALIDATION_PLAN.md). Exact session endpoints must be fixed from actual imported data before any model result is examined. No run IDs or research fingerprints exist for A1.8.

No metrics are presented. Undefined/unavailable results are not replaced with zeros, and there is no model ranking.

## Limitations and next action

The proposed study remains blocked on authorized source data and adjustment semantics. Even after data is supplied, ordinary historical exports will be retrospective: current adjusted prices may include later corporate actions or revisions, and provided timestamp/revision fields alone do not authenticate historical availability. Instrument selection is limited; regimes and overlapping horizons require cautious descriptive treatment; transaction costs, portfolio construction, and trading profitability are out of scope.

**Required next action:** provide or place locally an authorized genuine daily CSV export for at least one candidate instrument, its provider/acquisition details and applicable usage restrictions, and enough documentation to assess adjusted-close semantics. The import and experiment templates are in `samples/a1.8/`. Keep restricted raw files outside Git. Once the source is available, import and inspect it through A1.7.1 before pre-registering exact dates and executing A1.7.2.
