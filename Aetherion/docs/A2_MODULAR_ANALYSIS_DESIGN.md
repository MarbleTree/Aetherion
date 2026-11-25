# Aetherion A2 — Modular Analysis Design

**Status:** Product requirement confirmed; A2.0 architecture accepted at `713fdf9dda7a862720c4529231228100a315a700`; A2.1.0 preparation and A2.1.1 configurable Identity/trailing-SMA transformation are implemented for review. Fitting, forecasting, profiles, and persisted analysis schemas remain out of scope.

## 1. Purpose and decision status

Aetherion must allow smoothing, curve fitting, forecasting, and compatible spectral/descriptive analysis to be selected and configured independently. No one of these stages is a mandatory product default. A user must be able to analyze observations without fitting or forecasting, forecast raw observations without smoothing, fit a curve without forecasting, and combine compatible transformations, fits, and forecasts for controlled comparison. Algorithm-specific parameters, explicit disabled choices, comparison runs, and eventually reusable analysis profiles are product requirements.

| Classification | Content |
|---|---|
| **Confirmed product requirements** | Independent stage selection; algorithm-specific configuration; descriptive-only operation; compatible configuration comparison; reusable profiles; historical evaluation; preserve raw data, provenance, and explicit failures. |
| **Existing accepted behavior** | A1.7.1 import validation, A1.7.2 scheduled-session training/targets, naive/drift/harmonic v1.0, evaluation semantics, A1 artifacts/fingerprints, TensorSpace package contracts, and A2-V.4 R1 CLI/replay contracts. |
| **Proposed architecture** | The stage contracts, compatibility rules, SMA preparation policy, additional evaluation domains, and versioned analysis-profile boundary below. Architect approval is required before implementation. |
| **Experimental hypothesis** | E02 trailing SMA-2 may suppress alternating one-observation variation while retaining useful short-term movement. It is not a proven improvement or product default. |
| **Deferred candidates** | EMA, weighted/Gaussian/Savitzky–Golay filters, FFT-derived forecast selection, multi-harmonic fitting, polynomial/local/spline/LOESS methods, probabilistic outputs, and UI/API hosts. |

## 2. Bounded architecture

```text
verified observations
  -> eligibility and observation-coordinate map
  -> optional causal signal transformation
  -> optional descriptive/spectral analysis
  -> optional curve fit
  -> optional forecast/extrapolation
  -> optional financial interpretation
  -> domain-aware historical evaluation
  -> visualization and reproducible artifacts
```

The flow is a set of independently selectable capabilities, not a requirement that every configuration traverse every stage in this order. A profile identifies stages and their inputs/outputs; a small explicit capability catalog and compatibility validator is preferred over reflection discovery, arbitrary user plugins, or an expansive workflow framework. Every disabled capability is explicit (`identity` for an unchanged signal; `none` for optional fitting, spectral analysis, or forecasting), not an omitted field that silently selects a model.

A proposed immutable stage descriptor records: stable algorithm identifier and version; configuration schema identifier/version and canonical validated parameters; input/output signal domain and units; minimum observations and warm-up; coordinate alignment; endpoint behavior; causality; extrapolation support; compatibility constraints; diagnostics/failure/cancellation semantics; and implementation/runtime identity needed for reproducibility. Each property that does not apply to a capability is explicitly marked `notApplicable`; omission must not imply a hidden default. A profile/run identity includes all effective analytical choices and relevant input/map identities. It excludes operational paths and timestamps. These are new A2 design concepts and must not be added to A0/A1 schemas or fingerprints.

| Capability | Input and output contract | Requirements and failure semantics |
|---|---|---|
| **Observation preparation and mapping** | Verified eligible raw observations -> ordered values on `t=0,1,...,N-1`, plus a parallel immutable map from index to original observation identity, date, source, instrument, calendar, availability/eligibility, adjustment basis, and provenance. Missing expected dates remain separate diagnostics. | Preserve source rows and provenance; do not impute, interpolate, forward-fill, sort, or create calendar-gap samples. Reject invalid data under existing policy. Report compressed date gaps. This is the numerical-coordinate boundary; calendar dates still drive target scheduling and exact outcome joins. |
| **Signal transformation / smoothing** | A named source domain (initially raw adjusted-close price) -> same-length, right-edge-aligned transformed values and, where defined, residuals. Raw input is immutable and retained. | Causal for forecast-facing use; first `k-1` SMA outputs are unavailable, never padded or shifted. Declare warm-up, gap behavior, units, endpoint and insufficient-history behavior. Numerical failure is explicit; no successful-looking default series. |
| **Descriptive / spectral analysis** | A declared raw or transformed training segment -> descriptive statistics, spectrum/peak candidates, amplitudes/phases, and diagnostics. | Optional and independent of fitting/forecasting. Declare detrending, window, normalization, sample interval/unit, searched frequency range, resolution, leakage, Nyquist and candidate ranking. Discovery uses only data allowed for its declared descriptive period; any forecast-facing selection is training-only. Empty peak sets are valid descriptive results, not forecasts. |
| **Curve fitting** | A declared source-domain segment and coordinates -> immutable fitted representation, historical fitted values, residuals, fit diagnostics and optional endpoint/slope values. | Independent of smoothing and forecasting; fit only eligible training information for predictive use. Preserve fit domain/units and sample coordinates. Fit success does not imply extrapolation support; fitting, numerical failure, ill-conditioning and cancellation are explicit. |
| **Forecasting / extrapolation** | A declared signal domain, eligible training values, origin and exact scheduled target-date/index map -> domain-labelled forecast values/statuses. | Optional. No forecast is a valid configuration. Forecasting uses no held-out outcome. Extrapolation must be an explicit capability/policy; its mathematical value is not a calibrated probability. Keep A1 v1 models and target alignment unchanged. |
| **Financial interpretation** | A forecast or descriptive output with explicit units/reference domain -> separately identified movement, direction, magnitude, trend, cycle or turning-point statements. | Never infer probability from model agreement. State reference price/domain, return/change formula, horizon, threshold/tolerance and evidence limits. Unavailable or incompatible interpretation is explicit, not guessed. |
| **Historical evaluation** | Forecasts and separately admitted outcomes -> metrics whose target domain and eligible cohort are explicit. | Preserve A1.4 metrics and semantics. Distinguish transformed-signal accuracy from raw-price movement accuracy; require matching domains or an explicit validated mapping. Retain failures, missing outcomes, undefined reasons and coverage. |
| **Visualization / artifacts** | Immutable input, transforms, fits, forecasts and evaluation records -> labeled chart series and versioned artifacts. | Keep raw, transformed, fitted, forecast, held-out actual and residual series distinguishable. Show domains, units, mappings, statuses and provenance. Visual continuity must not hide an endpoint mismatch. Presentation settings do not mutate source values or existing A1 fingerprints. |

## 3. Compatibility and independent selection

Supported conceptual paths include:

1. Raw observations -> forecast (`identity` transform, no fit).
2. Causally smoothed observations -> forecast (forecast target is the smoothed domain unless a distinct interpretation is specified).
3. Raw observations -> curve fit -> historical description only.
4. Raw observations -> curve fit -> explicit extrapolation.
5. Smoothed observations -> curve fit -> explicit extrapolation.
6. Raw and/or transformed observations -> descriptive/spectral analysis without fitting or forecasting.
7. Any valid descriptive configuration -> no forecast and no evaluation result.

The compatibility validator checks units, signal-domain identity, coordinate map, causal eligibility, required warm-up, supported sample axes, model target domain, extrapolation permission and evaluation target. It rejects combinations that cannot preserve those contracts. A spectrum may be requested independently, but selecting spectral analysis does not silently choose its peak as a forecast frequency. If a later forecasting method uses frequency selection, the selection and its parameters are part of that forecasting configuration and use training-only inputs.

## 4. Initial transformation experiments E01–E04

For eligible raw adjusted-close observations `P[t]`, the primary proposed transformation is the causal trailing simple moving average:

`SMA_k[t] = (P[t] + P[t-1] + ... + P[t-k+1]) / k`.

| Experiment | Signal | Role |
|---|---|---|
| **E01** | Raw adjusted close (identity) | Control |
| **E02** | Trailing SMA-2 | Primary hypothesis; not a proven winner or default |
| **E03** | Trailing SMA-3 | Light-smoothing comparison |
| **E04** | Trailing SMA-5 | Stronger-smoothing comparison |

The output is aligned to the newest included observation at `t`; the first `k-1` values are unavailable. Do not shift the output left to conceal lag, extrapolate a moving average past its endpoint, or substitute raw values during warm-up. Require at least `k` eligible observations for a defined SMA output. Preserve `P[t]`, `SMA_k[t]`, and residual `P[t]-SMA_k[t]` where defined, all with the same price unit and original-date mapping. A trailing box filter has nominal linear-phase group delay `(k-1)/2` observations; endpoint and turning-point effects are reported rather than corrected by a noncausal shift.

The forecast-facing transform is recomputed at each origin from eligible information only. For the controlled initial comparison, up to `k-1` earlier eligible observations may be consumed as **warm-up-only** context immediately before the declared model-fit window; those inputs must be available by the origin, recorded separately from fitted training observations, and used identically for raw/smoothed cohorts. No held-out observation is warm-up. The exact window/count convention remains subject to architect approval before any run. Missing exchange sessions are not created: the numerical array advances over eligible observations and the date-gap diagnostics are preserved. A declared non-session closure is not reported as a missing observation.

MA-2 is hypothesized to reduce alternating two-observation variation with a half-observation theoretical delay; it may erase or attenuate useful reversals. No predictive benefit is assumed. EMA, weighted moving averages, Gaussian, Savitzky–Golay and other transforms are future candidates only.

## 5. Spectral analysis versus curve fitting and forecasting

FFT-based frequency discovery and harmonic regression are different capabilities. TensorSpace's existing spectral estimator performs a forward FFT and peak detection on a uniformly sampled `SampledSeries`; TensorSpace's harmonic regression fits explicitly supplied frequencies. The current Aetherion `tensorspace.harmonic` v1.0 model uses a fixed `0.05` cycles per scheduled trading-session sample and a linear trend. It does not use FFT peaks or perform frequency selection. Keep that identity/configuration as an unchanged scientific control.

For `N` equally spaced observations at interval `Δt`, nominal DFT-bin spacing is `1/(N·Δt)` and Nyquist is `1/(2·Δt)`. Under unit-spaced observation coordinates these are cycles per observation, with bin spacing `1/N` and Nyquist `0.5`. Missing observations compress calendar time; frequencies in cycles/observation do not automatically mean cycles per scheduled session or calendar day. Always report the date map and gaps. Seasonal analysis uses actual dates and calendar-year groupings, not an observation-index reinterpretation.

Any spectral experiment predeclares the input domain/units, detrending (or none), window type/convention, amplitude and power normalization, frequency range, peak count/ranking, minimum separation, frequency resolution and Nyquist handling. Detrending can remove genuine low-frequency signal. A finite record leaks energy when components do not align with DFT bins; a window can reduce some leakage but changes coherent gain, amplitude and effective resolution. Compare like-for-like transforms/windows and report sensitivity. Retain DC/Nyquist policy, peak phases/amplitudes, all candidates and empty-result status. Frequency selection or tuning for a forecast uses only the training segment at that origin; a peak discovered on the full history cannot be used retrospectively as a point-in-time predictor.

Curve fitting remains independently selectable. Initial conceptual paths include raw or smoothed input to linear/harmonic fitting, then optional extrapolation. Polynomial, local, spline and LOESS fits are candidates, not current requirements. A fit may provide descriptive historical values and residuals without extrapolation.

## 6. Harmonic-fit and forecast-continuation diagnostics

The corrected local SPY replay is exploratory evidence, not a new experiment or untouched holdout. Its expanding fit used 495 observations; the origin adjusted-close price was approximately `$740`; the first harmonic forecast was approximately `$778`; later harmonic forecasts rose gradually while held-out actual prices generally declined relative to origin. An endpoint mismatch is a plausible explanation for the first-step jump because the current harmonic model evaluates its fitted function directly at future sample coordinates. The mismatch and its contribution have **not** been numerically isolated here; no causal explanation or accuracy conclusion is asserted.

Future fit diagnostics should expose the fitted historical curve, `f(t)` at origin, observed origin `P(t)`, origin residual `e(t)=P(t)-f(t)`, the residual series `P(i)-f(i)`, fitted slope at/near `t`, and the separately labeled future continuation. Compare as separately versioned experimental variants:

- **Direct fit continuation:** `Forecast(t+h) = f(t+h)`.
- **Endpoint-anchored movement continuation:** `Forecast(t+h) = P(t) + f(t+h) - f(t)`.

Endpoint anchoring is a research hypothesis, not a presumed improvement. It does not change `tensorspace.harmonic` v1.0; preserve v1 outputs as a control. For a fitted transformed signal, `P(t)` in the anchored formula must be replaced with a same-domain transformed observation/reference, or a separately specified mapping must translate the predicted movement into raw-price space. Never add a smoothed-domain value to a raw-price reference silently. Compare transformed-signal continuation against held-out transformed values separately from actual-price movement using the same declared origin reference.

## 7. Evaluation semantics

Keep current A1 MAE, RMSE, baseline comparison and exact artifact/status semantics. Additive future metrics are distinct, versioned study outputs. For price movement, define `ΔP_h = P(t+h)-P(t)` and predicted `ΔP̂_h = P̂(t+h)-P(t)`; for returns, define the exact simple/log-return formula and valid-price rules. A direction classifier uses a preregistered flat deadband `ε` in declared units: up above `+ε`, down below `-ε`, flat within `[-ε,+ε]`. Report class counts, per-class recall, a declared balanced-accuracy rule, exact ties, numerical tolerances and undefined/absent-class behavior. `ε` and evaluation tolerance are separate quantities and are frozen before inspecting outcomes.

Eligibility is per exact `(instrument, origin, target, horizon, signal domain)` row and valid outcome. Missing values are unavailable, never zero. A prediction of transformed SMA is scored against the correspondingly transformed held-out signal for transformed-signal accuracy; it is not raw-close accuracy. Actual-price movement accuracy is a separate outcome using an explicit mapping/reference rule. Report both only when each target is valid and make the target-domain difference prominent. Movement-magnitude error, return error, trend-slope error and turning-point timing/coverage require separately frozen definitions. Forecast failures and coverage accompany every conditional metric. Agreement among methods is not probability calibration; uncertainty/calibration requires its own targets, interval/probability definitions and validation.

## 8. Reproducibility, boundaries, and gates

Profiles and study artifacts include exact input/import identity, coordinate map policy, eligibility/calendar/version/closures, source and adjustment limitations, stage identities/config schema/canonical parameters, target domain, warm-up, model/evaluation policy, implementation versions and compatibility decisions. Keep existing A1 artifact schemas/fingerprints unchanged. The CLI configuration and PNG/CSV/JSON artifacts remain the initial user experience; desktop UI, web, and public APIs are deferred.

TensorSpace remains a general-purpose numerical library. It may own reusable smoothing, transforms, FFT/spectral algorithms, regression/fitting, and statistics. Aetherion owns financial observations, calendar/eligibility/provenance, profile composition, forecast target mapping, financial interpretation, historical validation and visualization. The inspected capability inventory and gaps are in [A2_TENSORSPACE_CAPABILITY_GAPS.md](A2_TENSORSPACE_CAPABILITY_GAPS.md); no TensorSpace change is authorized by this design.

### A2.1.0 ownership and boundary

The implemented foundation keeps observation preparation, verified import admission, date/source mapping, eligible-observation windows, warm-up, gap policy, and scheduled target generation in `Aetherion.Application`/`Aetherion.Analysis`. `Aetherion.Analysis` owns the immutable financial-series contracts and explicit TensorSpace adapters; TensorSpace receives only numerical samples with interval one and unit `observation`. No general pipeline/profile framework is implemented. See [A2.1.0 Observation-Domain Foundation](A2_1_0_OBSERVATION_DOMAIN_FOUNDATION.md).

### A2.1.1 transformation ownership and semantics

`Aetherion.Analysis.Contracts` owns the immutable transformation configuration, result, signal-domain identifiers, financial mappings and algorithm metadata. `Aetherion.Analysis.TensorSpace` converts eligible decimals at the numerical boundary, invokes the accepted T4 `ISignalSmoother` implementations, validates alignment/diagnostics and maps outputs to fitting coordinates. `Aetherion.Application.Research.Historical` owns the callable request/workflow, derives and validates warm-up against the A2.1.0 preparation request, propagates cancellation and retains source-quality evidence. TensorSpace owns numerical execution, endpoint residuals and operation-specific estimates; it receives no financial metadata.

Identity is the no-smoothing default. Configurable causal trailing SMA uses one algorithm for any positive integer window; SMA-2/3/5 are initial configurations. Rolling windows derive `w-1` preceding eligible observations and retain exactly the requested fitting count when context is sufficient. Expanding history uses no external warm-up and preserves the omitted-prefix offset. Both output values and TensorSpace residuals remain endpoint-aligned to original source/date mappings; prospective scheduled targets are unchanged. See [A2.1.1 Signal Transformation](A2_1_1_SIGNAL_TRANSFORMATION.md) for APIs, failure handling and dependency evidence.

Each transformed signal also exposes a versioned effective signal identity distinct from its stable domain-family identifier. The effective identity incorporates the transformation configuration (so Identity and SMA-1, and each SMA window, remain distinct) but not the source dataset or number of samples; source identity/provenance remains separate. Residual identity incorporates the originating signal identity under a residual-family identifier. Future forecast/evaluation contracts can use this identifier to prevent cross-domain comparisons; compatibility orchestration is not implemented here.

The separately versioned A2 path counts eligible observations; the existing A1-model training-window sensitivity study continues to count scheduled sessions. For prospective targets, each future scheduled session is treated as one prospective observation step (`N - 1 + h`); this assumption is independent of held-out outcome availability. This is a declared model contract, not an availability guarantee.

The original A2.0–A2.6 and A2-V.0–A2-V.6 identities remain unchanged. A2.0 was accepted at `713fdf9dda7a862720c4529231228100a315a700`; A2.1.0 and A2.1.1 implementations await architectural/source review. No experiment or A2.1.2 work begins until review and its separate scope/data/holdout gates are satisfied. The proposed sequence and mapping are in [A2_ROADMAP.md](A2_ROADMAP.md).

## 9. Open decisions for review

1. Confirm transform warm-up-only observations are allowed before a model-fit window and define whether nominal windows count eligible observations or scheduled sessions in the new A2 path.
2. Confirm how the new observation-domain policy compares against existing A1 scheduled-session controls when gaps exist; A1 v1 remains unchanged and is not silently adapted.
3. Select raw/transformed target and the exact mapping/reference for evaluating transformed forecasts against raw movement; define price/return thresholds, flat tolerance and balanced accuracy rules before experiments.
4. Approve the minimal profile/config identity and artifact boundary, including whether profiles are versioned A2 artifacts or only CLI configuration until reuse is justified.
5. Approve E01–E04 study ordering/cohort rules and the interactions between the existing A2.1 window study and smoothing comparisons.
6. Decide which fit/continuation diagnostics are required for the first harmonic study and whether endpoint anchoring merits a new Aetherion model identity, configuration, or only an A2 analysis variant.
7. Approve detrending, window, normalization, frequency-search, leakage sensitivity and train-only selection protocol before FFT-derived forecast research.
8. Resolve the ordering of seasonal/irregular studies versus the existing A2.5/A2.6 final validation/synthesis gates, as identified in the roadmap.

## References

[Product vision](AETHERION_PRODUCT_VISION.md), [overall architecture](ARCHITECTURE.md), [A2 research vision](A2_RESEARCH_VISION.md), [A2 architecture](A2_RESEARCH_ARCHITECTURE.md), [experimental design](A2_EXPERIMENTAL_DESIGN.md), [observation-domain design](A2_OBSERVATION_DOMAIN_DESIGN.md), [research protocol](RESEARCH-PROTOCOL.md), [A2 roadmap](A2_ROADMAP.md), [A2 decision log](A2_DECISION_LOG.md), [A2-V chart specification](A2_V_CHART_SPECIFICATION.md), [A1 harmonic model](A1_HARMONIC_FORECAST_MODEL.md), and [TensorSpace capability gaps](A2_TENSORSPACE_CAPABILITY_GAPS.md).