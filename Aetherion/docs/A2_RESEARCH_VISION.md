# Aetherion A2 Research Vision

**Status: A2.0 design proposal, pending review.** No A2 production capability, forecast, or real-market experiment is implemented or executed by this design.

## Purpose

A2 supports the owner-confirmed product purpose: a configurable financial market dynamics analysis and research platform for understanding direction, approximate magnitude, trends, cycles, acceleration, deceleration and turning points. Exact future closing-price prediction is useful research, but it is not the sole or primary product objective. A2 studies whether short-term behavior, calendar-aligned seasonal effects and irregular dynamics contain stable, measurable information. It makes claims falsifiable; it does not assume observed oscillations are persistent cycles or that more complex methods forecast better.

Financial observations may combine regular oscillations, irregular dynamics, regime changes, and stochastic variation. A2 keeps these explanations open. It preserves negative outcomes and all valid observations, including extreme moves. A detected frequency is descriptive evidence about a sampled series; it is not evidence that the frequency persists or forecasts future prices.

## Research objectives and falsifiable hypotheses

| Track | Hypothesis to test | Measurement and comparison | A meaningful negative outcome |
|---|---|---|---|
| A — Training-window sensitivity | Recent training history can improve 1–5-session forecast error relative to a longer expanding history. | Compare 63-, 126-, and 252-scheduled-session rolling windows with the existing expanding baseline using identical origins, targets, model versions, configurations, and matched cohorts. | Rolling windows have equal/worse matched MAE/RMSE, lower coverage, or no stable advantage across instruments/periods. |
| B — Local signal characterization | A measured local spectral component is reproducible across predeclared adjacent training windows or instruments. | Describe peak frequency, amplitude, phase, residual structure, and their change across trailing windows; compare against predeclared null/surrogate diagnostics where justified. Forecast usefulness is a separate later test. | Peaks disappear, shift materially, are explained by leakage/trend/windowing, or do not recur; no stable component is found. |
| C — Annual seasonality | Calendar-aligned return patterns recur across independent years and add information beyond short-term history. | Compare predeclared calendar buckets and seasonal baselines on year-held-out observations, instrument by instrument and in a common cohort. | Effects vary in sign, fail to recur out of sample, or add no measurable predictive value. |
| D — Irregular dynamics | Some observed changes are persistent changes in volatility or structure rather than invalid data or disposable noise. | Describe predeclared rolling-volatility and candidate change/regime diagnostics using only origin-available data; retain all valid extremes. | Candidate regimes are unstable, not reproducible, or do not explain held-out behavior beyond a simple baseline. |

Every hypothesis must have a frozen measurement, a comparison, coverage/failure accounting, and a result that can falsify it before implementation. Exploratory discovery may generate a later hypothesis but cannot be reported as confirmatory evidence on the same holdout.

## Independent analysis capabilities

Smoothing, descriptive/spectral analysis, curve fitting, forecasting, interpretation and evaluation are independently selectable product capabilities. The initial proposed transformation comparisons are E01 raw adjusted close, E02 trailing SMA-2 (primary hypothesis), E03 SMA-3 and E04 SMA-5. A user may select no smoothing, no fit, no forecast, or descriptive analysis only. These are configuration requirements, not implemented A2 algorithms. A prediction retains its signal domain: transformed-signal accuracy and raw-price movement accuracy are separate estimands. See [A2 modular analysis design](A2_MODULAR_ANALYSIS_DESIGN.md) for proposed contracts and compatibility rules.

## Scientific principles

1. Preserve all structurally valid financial observations. A genuine extreme move is not a data error simply because it is large.
2. Separate descriptive signal characterization from a forecast model and from a trading strategy.
3. Use only inputs permitted by the declared information-availability mode. Strict point-in-time admission and retrospective date-filtered analysis remain distinct.
4. Fix instrument set, calendar, windows, horizon, outcome policy, metrics, and model parameters before evaluation.
5. Keep failures, missing outcomes, undefined metrics, and unfavorable results visible.
6. Compare methods on the same origin/target cohort; show model-specific coverage beside conditional accuracy.
7. Do not use the final evaluation period for model/window/frequency selection.
8. Treat overlapping multi-session forecast errors as dependent; do not claim independent-observation significance.
9. Preserve deterministic inputs, provenance, immutable source imports, and content fingerprints.

## A1 evidence boundary

A1.8.1 evaluated 500 SPY observations from 2024-11-25 through 2026-11-23 in retrospective mode, using 252 origins, three existing models, and horizons 1–5. The inspected final holdout is exposed evidence, not a fresh untouched holdout for A2-selected methods. The fixed harmonic model did not beat naive MAE at any horizon; drift was close to naive with small mixed differences. A2 must neither overwrite nor reinterpret those results.

Source retrieval time and historical availability are unknown; Yahoo adjusted-close methodology/revision vintage and use rights are unconfirmed. The original Yahoo JSON is unavailable. The raw CSV is not in the current repository tree and is not included in this design. Its removal did not rewrite history. A2 experiments require authorized, user-supplied data kept outside Git, with exact source and adjustment declarations. Do not substitute current prices or synthetic fixtures as genuine history.

## Goals

- Reconcile the modular analysis architecture with the product vision without changing A1 v1 model, evaluation, artifact or fingerprint semantics.
- Establish a versioned observation-domain mapping and signal-transformation foundation before controlled smoothing/forecast comparisons.
- Compare E01–E04 as a predeclared transformation experiment, with common eligible origins/targets and raw-price baselines retained.
- Specify a controlled training-window comparison with fixed 1–5-session horizons and existing naive, drift, and TensorSpace harmonic v1.0 models.
- Characterize local signals with explicit sampling, leakage, resolution, and nonstationarity limits.
- Specify calendar-aware annual-seasonality tests based on multiple independent annual observations and held-out years.
- Define an evidence-based taxonomy for irregular moves, volatility changes, structural breaks, and data errors.
- Reuse A1.4 evaluation, A1.7.1 import, A1.7.2 execution, and A0/A1 provenance and artifact verification wherever possible.

## Non-goals

A2.0 and the present design reconciliation implement no production code and run no new experiment. Product or performance claims are outside scope.

## Evidence ladder

- **Data-quality evidence:** whether the declared source file passes existing admission checks; this does not authenticate source history or data rights.
- **Descriptive signal evidence:** properties of a fixed observed training segment; no forecast claim.
- **Forecast evidence:** future targets predicted at declared origins and scored only after prediction, on predeclared and matched cohorts.
- **Strategy evidence:** requires separate execution, costs, liquidity, portfolio, and survivorship controls and is not provided by A2.

Passing one level does not imply the next. A2.0 is a design document set pending review, not an accepted scientific conclusion.