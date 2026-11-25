# Aetherion — Research & Validation Protocol (mandatory)

## Scientific question
Does a pre-specified local harmonic model improve 1/2/3/5-trading-day out-of-sample forecasts over naive benchmarks, after controlling for data leakage, repeated tuning and realistic market effects?

## Experiment design
1. Fix instruments, data coverage, data availability assumptions, horizons and primary metrics before evaluation.
2. Split chronologically into development/tuning and untouched final holdout. Do not use random shuffled train/test splitting for forecasts.
3. For each forecast origin in a walk-forward schedule, construct training data only through that origin; tune parameters using prior data only (nested/rolling validation).
4. Fit preprocessing, spectrum and model only on that training slice; save fit metadata and prediction before revealing target actuals.
5. Advance to the next origin; preserve all forecasts including failures and no-signal cases.
6. Evaluate on untouched holdout once; if models change afterward, create a new evaluation version and fresh holdout.

## Independently selectable analysis capabilities

Smoothing/transformation, descriptive/spectral analysis, curve fitting, forecasting, financial interpretation and evaluation are separate choices. A predeclared study may disable fitting or forecasting and remain descriptive. For every time-forward comparison, fit preprocessing/transforms and select spectral frequencies using only the permitted training data at each origin. Keep raw and transformed targets distinct: a transformed-signal prediction is scored against that transformed signal; actual-price movement requires its own reference/mapping and outcome. Record the algorithm/version, configuration schema/parameters, signal domain/units, warm-up, coordinate mapping, endpoint/causality policy, failure/coverage, cohort and reproducibility identity. See [A2 modular analysis design](A2_MODULAR_ANALYSIS_DESIGN.md).

### A2.1.2 descriptive protocol

Keep descriptive signal characterization (Q1), predictive usefulness (Q2), and temporal stability (Q3) separate. The proposed first E01–E04 study is descriptive-only, fixes a 126 eligible-observation rolling window, uses the same preflighted origin cohort and exact per-configuration warm-up, and reports paired and configuration-specific coverage. Do not infer forecast benefit from lower roughness or residual magnitude. Freeze metric formulas, coordinate support, tolerances, undefined statuses and dependency identities before running. For expanding comparisons, retain full output and calculate paired metrics only on matched original coordinates; calculate derivatives before matching their endpoint coordinates. See [A2.1.2 protocol](A2_1_2_0_EXPERIMENTAL_PROTOCOL.md) and [metric definitions](A2_1_2_DESCRIPTIVE_METRIC_SPEC.md).

## Metrics
Retain existing A1 MAE/RMSE and baseline semantics for existing A1 targets. Any new return/movement metric predeclares its formula, units, origin/reference value, eligible cohort, flat deadband, numerical tolerance, undefined/absent-class behavior, and benchmark. Direction/magnitude for a transformed target is not silently interpreted as raw-price movement. Additional balanced direction, slope, turning-point, coverage, uncertainty or calibration metrics require versioned definitions and validation before implementation. Report uncertainty with dependence-aware inference; do not treat overlapping horizon forecasts as independent. See [A2 modular analysis design](A2_MODULAR_ANALYSIS_DESIGN.md).

## Benchmark and null tests
Random walk, drift, simple momentum; phase-randomized or otherwise suitable surrogate series as exploratory nulls. Use matched train/test windows and identical data. Investigate sensitivity to window length, frequency count and data transformations.

## Leakage checklist
No future-adjusted normalization, global frequency selection, bidirectional smoothing, EMD fitted to full series, revised corporate-action hindsight, future universe membership, overlapping target contamination, or post-hoc cherry-picking of favorable stocks/windows.

## Statistical discipline
Track all model and hyperparameter trials. Correct interpretation for multiple comparisons and selection bias; report negative results. If studying a trading strategy, include slippage, fees, turnover and realistic execution constraints separately from pure forecast error.

## Go/no-go
Proceed to product UI only after reproducible baseline results and an honest limitations report; commercial performance claims require further independent validation. No guaranteed return or fixed directional-accuracy target.
