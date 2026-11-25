# Aetherion — Product and Research Vision


**Status:** Owner-endorsed product direction. A2.0 is accepted at `713fdf9dda7a862720c4529231228100a315a700`; A2-V.4 R1 is accepted at `74b213d0c109775503c6a1259e584c82e3e2af2b`; A2.1.1 R1 is accepted at `6cabab044c8869839e672472f46ee6f7a64ebf12`. A2.1.2.0 is a proposed design-only milestone; later algorithms and experiments remain gated.

## 1. Mission

Aetherion is a configurable financial market dynamics analysis and research platform. Its purpose is to help users understand probable direction, approximate magnitude, trends, cycles, acceleration, deceleration and turning points, rather than claim to know exact future closing prices. A forecast of +$10 is a rough movement estimate, not a promise; +$9 and +$11 may be practically similar, while a flat or negative outcome must still be distinguished. A positive estimate alone is not evidence of a calibrated probability of an increase.

The initial research horizon is one to five trading observations. Longer-term seasonal dynamics, including annual calendar patterns and their interaction with short-term behavior, remain important research goals. The product should support traders and scientific researchers without claiming guaranteed returns or predictive superiority.

## 2. Durable design decisions

| ID | Decision |
|---|---|
| V01 | Preserve original market observations and provenance. Transformations are additional representations, never replacements. |
| V02 | Use contiguous eligible observation indices for short-term numerical analysis. Dates, availability, missing sessions and source identity remain separate metadata. |
| V03 | Make smoothing optional and configurable. MA-2 is the initial hypothesis because it is simple and close to the original curve, not a mandated default or proven winner. |
| V04 | Smoothing/transformation, descriptive and spectral analysis, curve fitting, forecasting, financial interpretation, historical evaluation, and visualization are independently selectable capabilities; no analytical stage is mandatory where it is not needed. |
| V05 | Allow users to select, configure, compare and eventually save compatible analytical methods. |
| V06 | Preserve irregularities and residuals for research; do not automatically classify them as meaningless noise. |
| V07 | Evaluate direction, magnitude and dynamics alongside traditional numerical errors; distinguish smoothed-target accuracy from actual market movement accuracy. |
| V08 | Keep TensorSpace independent of financial markets. Aetherion owns financial semantics, data, research orchestration and presentation. |
| V09 | Require reproducible, causal, out-of-sample experiments; no future leakage, fabricated prices or unsupported probability claims. |
| V10 | Design for extensibility, implement incrementally, and let evidence guide complexity. |

**Explicit owner-confirmed requirement:** users must be able to select a smoothing method or none, a curve-fitting method or none, and a forecasting method or none independently; select compatible spectral analysis methods independently; configure algorithm-specific parameters; compare analytical configurations; save/reuse analysis profiles; run descriptive analysis without forecasting; and evaluate configurations against historical observations. Compatibility is validated explicitly rather than forcing every stage into one fixed pipeline. The modular contracts are proposed in [A2_MODULAR_ANALYSIS_DESIGN.md](A2_MODULAR_ANALYSIS_DESIGN.md); this product requirement is accepted, while its implementation details remain subject to architecture review.

## 3. Analytical pipeline

Original observations → eligibility and coordinate mapping → optional signal transformation → optional descriptive analysis / fitting → optional forecasting → financial interpretation → visualization and validation.

Each stage should declare its input/output domain, units, parameters, algorithm identity/version, configuration schema, minimum observations, warm-up, coordinate alignment, endpoint behavior, causality, extrapolation capability, compatibility, diagnostics/failure semantics, and reproducibility identity. Configurations must reject incompatible combinations explicitly. Persist enough information to reproduce a run, including source, coordinate-map, and effective configuration identities. Do not require every stage for every analysis.

### Numerical coordinates

Use x = 0, 1, …, N−1 for eligible observations. FFT frequency is then cycles per observation, not automatically cycles per calendar day or scheduled session. Missing observations compress observation time; this assumption must be explicit. Keep date mapping and quality diagnostics, and retain calendar-based forecast target alignment until a separately specified change is validated. For prospective targets, each next scheduled exchange session is assumed to represent one prospective observation step (`N - 1 + h`); missing held-out outcomes do not shift later target dates. This is not a guarantee of future availability. Calendar dates are essential for seasonal research and point-in-time eligibility even when not used as numerical coordinates. Distinguish actual exchange closures from genuine missing data. Never fabricate observations to fill gaps. The separately versioned A2 path counts eligible observations; existing A1 training windows remain scheduled-session based.

### Transformation and fitting options

Initial transformations: raw (identity), trailing SMA-2, SMA-3 and SMA-5. Future candidates: EMA, weighted moving average, Savitzky–Golay, Gaussian smoothing and other justified methods. Future analysis/fitting candidates: linear and polynomial regression, harmonic regression, FFT, splines, LOESS and wavelets. These are candidate capabilities, not implementation commitments. FFT discovers spectral content; it is not itself a forecast. A fitting method need not support extrapolation.

For forecasting, transformations must be causal at each origin. Centered filters or retrospective fits must not access held-out values. Preserve raw and transformed signals and their residual where defined. Do not silently pad warm-up values or shift timestamps.

## 4. Initial scientific hypothesis and experiment

MA-2: S[t] = (P[t] + P[t−1])/2. It suppresses alternating two-observation fluctuations while retaining much of longer-period motion. Its theoretical linear-phase delay is half an observation; smoothing may also remove useful reversals. Predictive benefit remains unproven.

| Experiment | Input | Role |
|---|---|---|
| E01 | Raw adjusted close | Control |
| E02 | SMA-2 | Primary hypothesis |
| E03 | SMA-3 | Alternative light smoothing |
| E04 | SMA-5 | Stronger smoothing |

Experiment A: compare spectral characteristics, amplitudes, high-frequency energy, frequency stability and turning-point preservation. Specify detrending, windowing, frequency units and normalization before comparing spectra.

Experiment B: compare predictive performance under identical origins, training-window policies, model parameters and held-out outcomes. Use common eligible cohorts, disclose warm-up and failures, and define whether warm-up observations outside the training window are permitted. Preserve existing raw-price baselines. Separate fixed-frequency harmonic regression from future FFT-derived frequency selection; any selection must occur using training data only.

A forecast of SMA is a forecast of SMA, not directly a forecast of raw closing price. Score it against the corresponding held-out SMA and separately evaluate actual-price direction/magnitude using an explicitly specified common reference and interpretation rule. Do not silently invert the smoothing transformation or compare unlike targets as if identical.

## 5. Evaluation and product experience

Retain MAE/RMSE and baseline comparisons. Proposed additional measures: directional and balanced directional accuracy, flat/tie handling, return magnitude error, slope and turning-point accuracy, coverage and uncertainty. Specify definitions and tolerances before experiments. Probability estimates require separate calibration and validation; model agreement is not a probability. Report failures and undefined metrics explicitly. Avoid ranking configurations on incomparable cohorts. Previously inspected SPY data is exploratory, not a fresh independent final holdout. Overlapping horizons are not independent observations.

Future users should be able to select an instrument, history length, transformation and parameters, fitting/analysis method, forecasting method, horizon and objective. Provide descriptive-only mode, saved profiles and side-by-side comparisons. Show raw observations, transformed signals, fitted curves and forecast continuations with clear labels and distinct held-out actuals. Explain disagreement, data limitations and historical performance. CLI JSON and PNG/CSV/JSON artifacts remain the initial delivery mechanism; desktop and later web/API interfaces are future options.

## 6. Project boundaries

TensorSpace owns reusable numerical primitives and algorithms: smoothing, FFT, spectral analysis, regression, fitting and numerical statistics as needed. No market calendars or trading assumptions in TensorSpace. Aetherion owns provider conversion, eligibility, observation mapping, financial model configurations, forecast targets, interpretation, experiment design, evaluation, visualization and user profiles. Introduce general-purpose algorithms in TensorSpace when justified; avoid duplicating them in Aetherion.

## 7. Development sequence (proposed reconciliation)

1. Complete this A2 design reconciliation and obtain architectural review.
2. A2.1.0 establishes the minimal versioned observation-domain preparation contract, preserving date/source/eligibility mapping and prospective target coordinates; implementation is complete for review, not an experiment.
3. Design a minimal configurable signal-transformation foundation, including explicit identity and causal trailing SMA options.
4. Run the existing A1-model scheduled-session training-window sensitivity study separately from controlled E01–E04 smoothing comparisons on the A2 eligible-observation path; do not combine factors until each contrast is complete.
5. Add harmonic fit diagnostics and separately versioned direct-versus-endpoint-anchored continuation research; retain harmonic v1.0 as an unchanged control.
6. Conduct train-only FFT-derived frequency discovery and, only after separate approval, frequency-selected forecasting research.
7. Evaluate additional curve-fitting methods independently of smoothing before combining capabilities.
8. Extend A2-V.5 comparative visualization to display approved configurations and distinct raw/transformed/fitted/forecast/actual domains.
9. Expand market-dynamics evaluation and complete A2-V.6 integration/validation under the approved research protocol.
10. Conduct calendar-aware seasonal and irregular-dynamics research using sufficient authorized data and untouched periods.

This sequence is a proposal, not a renumbering or acceptance of existing A2/A2-V milestones. See [A2_ROADMAP.md](A2_ROADMAP.md) for the mapping to A2.0–A2.6 and A2-V.5/A2-V.6, preserved commitments, dependencies, and sequencing questions. The corrected January 9, 2025 SPY closure was a per-import configuration declaration; the local SPY replay succeeded under the existing `us-equity/1.0` version and did not reveal a calendar-code regression. No new forecasting experiment, model, filter, UI, or research result is implemented or claimed by this document.

## 8. Documentation and AI handoff protocol

At the start of each implementation or review session, read this vision, current architecture, relevant milestone specification, roadmap, decision log and migration log from the repository. Use the exact current commit for code reviews. Treat the vision as the durable product direction and milestone specifications as implementation contracts. If they conflict, flag the conflict and request an explicit decision rather than silently changing behavior. Record accepted changes with rationale, date, affected contracts, tests and commit reference. Distinguish reported validation from independently executed validation. Update migration log after each milestone and maintain the roadmap as the current execution plan.

Suggested cross-references: VISION-AND-REQUIREMENTS.md, ARCHITECTURE.md, ROADMAP.md, RESEARCH-PROTOCOL.md, A2_RESEARCH_VISION.md, A2_RESEARCH_ARCHITECTURE.md, A2_EXPERIMENTAL_DESIGN.md, A2_OBSERVATION_DOMAIN_DESIGN.md, A2_ROADMAP.md, A2_DECISION_LOG.md and migration-log.md. Verify actual paths and current contents before editing. This document does not replace detailed specifications or historical records.

## 9. Change history

- 1.0 (2026-11-24): Recorded owner-endorsed product direction and the MA-2 research hypothesis following the integrated SPY replay.
- 1.1 (2026-11-24): Recorded the owner's explicit requirement for independent transformation, fitting, spectral/descriptive analysis, and forecasting selection; updated operational status to the accepted A2-V.4 R1 baseline; corrected the stale SPY closure diagnosis; and aligned the proposed A2 execution order without renumbering accepted milestones. Detailed contracts remain subject to architectural review.
- 1.2 (2026-11-24): Recorded A2.0 acceptance at `713fdf9dda7a862720c4529231228100a315a700`, the A2.1.0 preparation-only implementation boundary, and the prospective observation-step assumption; distinguished the existing A1 scheduled-session window study from future A2 eligible-observation transformation research.
