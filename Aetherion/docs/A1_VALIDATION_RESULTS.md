# A1.6 Controlled Validation Results

## Run identity

These are measured results from the complete default synthetic suite run through the A1 CLI after implementation. The run returned exit code 0 and wrote the version-1 JSON report and the underlying A1 artifacts. All six scenarios used the fixed default generator inputs, calendar `NYSE/1.0`, evaluation-as-of `2025-01-01T00:00:00Z`, three existing models, and horizons 1/5/10. Standard scenarios had 11 forecast origins; the missing-availability scenario had 22. Metrics below are MAE on the validation-only three-model common cohort.

All seven recorded checks were Passed for every scenario except `expectedAnalyticalBaselineBehavior`, which was correctly NotApplicable in scenarios without a closed-form baseline assertion. Overall `succeeded` was true. The full report records RMSE, directional accuracy, original A1.4 relative MAE, outcome coverage, diagnostics, fingerprints, and artifact checksums.

## Point-in-time mutation coverage (A1.6 R1)

For the five complete-data scenarios, all 11 origins had a known cutoff and origin adjusted close and were tested with genuinely changed future prices. Each scenario compared 99 model/horizon rows (11 origins × 3 models × 3 horizons), with zero mismatches. First, middle, and final origin sessions were all included. Delayed and unknown availability categories were explicitly NotApplicable for these fixtures.

The missing-availability scenario planned 22 origins; 20 had a known cutoff and origin close (the absent session at index 35 and unknown-availability origin at index 100 were excluded). Future prices were changed and the selected origin compared at all 20 eligible origins. The delayed historical price at index 85 was mutated at the applicable origin index 90 (`2024-05-10`); the unknown-availability price at index 100 was mutated at origin indices 105, 110, 115, and 120 (`2024-06-03`, `2024-06-10`, `2024-06-17`, `2024-06-25`). Coverage was 20 future-mutation origins, 1 delayed-availability origin, 4 unknown-availability origins, 225 model/horizon comparisons, and zero mismatches.

The point-in-time detail reported 22 distinct skipped planned origins in that scenario: two origins had no usable cutoff/close; 19 eligible-origin delayed-category opportunities and 16 unknown-category opportunities had no qualifying historical bar at that cutoff. These category skip counts overlap by origin. Required delay/unknown mutations were nevertheless exercised at least once each, and every eligible origin had a real future-price mutation; therefore the overall check Passed. No missing mutation was counted as a successful test. A focused no-future-observation case returned Inconclusive, as required.

Two test-only regression probes passed: (1) a future-reading model caused the check to fail with 33 mismatches across 11 origins and three horizons, and (2) a training-sensitive model retained all 75 expected comparisons across the missing-data scenario while proving delayed/unknown observations were absent at their affected cutoffs. A separate selected-origin test confirmed that an earlier-origin comparison remains equal when later-origin forecasts legitimately change.

## Measured common-cohort MAE

| Scenario | Model | Horizon 1 | Horizon 5 | Horizon 10 | Common rows / horizon |
|---|---|---:|---:|---:|---:|
| Constant price | Naive | 0 | 0 | 0 | 11 |
| Constant price | Drift | 0 | 0 | 0 | 11 |
| Constant price | Harmonic | 9.09090909090909e-14 | 9.09090909090909e-14 | 6.363636363636364e-14 | 11 |
| Linear trend | Naive | 0.1 | 0.5 | 1 | 11 |
| Linear trend | Drift | 0.004652726444318258 | 0.024264842824613622 | 0.05103989990131694 | 11 |
| Linear trend | Harmonic | 0 | 0 | 0 | 11 |
| Harmonic signal | Naive | 0.5742234663636364 | 3.0090909090909093 | 2.8545454545454545 | 11 |
| Harmonic signal | Drift | 0.5871206906667582 | 3.0736267228325747 | 2.887888749726505 | 11 |
| Harmonic signal | Harmonic | 2.29509090909091e-09 | 1.12381818181818e-10 | 1.4074545454545456e-10 | 11 |
| Regime change | Naive | 0.09272727272727273 | 0.4636363636363636 | 0.8636363636363636 | 11 |
| Regime change | Drift | 0.10104033247859232 | 0.5056467478187089 | 1.094226729040618 | 11 |
| Regime change | Harmonic | 1.2189208608899091 | 1.7129146963329092 | 2.3004255888392726 | 11 |
| Deterministic noise | Naive | 0.0546 | 0.11371818181818182 | 0.15095454545454545 | 11 |
| Deterministic noise | Drift | 0.054195916011493074 | 0.09433719454228764 | 0.14417014812229614 | 11 |
| Deterministic noise | Harmonic | 0.10492132757809092 | 0.11984729324627273 | 0.1074705183730909 | 11 |

## Coverage and unavailable outcomes

In the missing-availability scenario, each model/horizon had 22 planned forecast rows. Naive completed 11 and failed 11; it had 10 scoreable rows at horizon 1 and 9 at horizons 5 and 10. Drift and harmonic each retained 22 failures and zero scoreable forecasts. The three-model common cohort was empty at every horizon, so all common-cohort metrics were unavailable and no model was ranked. This reflects insufficient training and explicit availability/missing-outcome restrictions, not zero error.

At horizon 1, each model's 22 evaluation rows contained 21 available outcomes and one unknown-availability outcome. At horizons 5 and 10, each model's rows contained 20 available, one missing, and one not-yet-available outcome. The artifacts retain the failed forecasts and outcome states.

## Interpretation

- **Mathematical correctness:** analytical naive errors matched 0/0/0 for the constant path and 0.1/0.5/1 at horizons 1/5/10 for the linear path. Drift's independently asserted deterministic behavior passed. Constant-series harmonic errors were measured near zero, not assumed exactly zero.
- **Methodological correctness:** exhaustive per-origin future-price mutation, applicable delayed/unknown historical-price mutation, deterministic rerun, trading-calendar target mapping, outcome eligibility, stored-artifact integrity, and common-cohort accounting passed across all scenarios. A scenario with no future prices to mutate is Inconclusive, not Passed. The synthetic dataset's declared availability metadata is the boundary of this guarantee.
- **Observed synthetic performance:** the fixed harmonic model fit the constructed harmonic signal closely, had higher MAE than naive in the regime-change and noise cases at some or all horizons, and was not universally superior. These synthetic values are not real historical market performance, evidence of profitability, or statistical significance.

The repeatability integration test executes the suite twice and verifies identical A1 experiment/snapshot fingerprints and byte-identical canonical validation report content while allowing operational execution IDs to differ. The CLI's full JSON report contains measured run timestamps and execution-specific artifact checksums.
