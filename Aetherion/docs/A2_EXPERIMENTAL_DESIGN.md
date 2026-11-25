# Aetherion A2 Experimental Design

**Status: A2.0 accepted at `713fdf9dda7a862720c4529231228100a315a700`; A2.1.1 R1 accepted at `6cabab044c8869839e672472f46ee6f7a64ebf12`; A2.1.2.0 design proposed for review.** No experiment is run by this document. The previously inspected A1.8 SPY holdout is not a fresh A2 holdout.

The product requirement permits smoothing, fitting, descriptive/spectral analysis and forecasting to be selected independently. The protocols below preserve that separation; the E02 SMA-2 choice is a hypothesis, not a default or expected winner. See [A2 modular analysis design](A2_MODULAR_ANALYSIS_DESIGN.md) for stage and target-domain contracts.

### A2.1.2 subdivision and current gate

The proposed sequence is A2.1.2.0 design-only; A2.1.2.1 controlled descriptive E01–E04 at a fixed 126-eligible-observation rolling window; then A2.1.2.2 transformation window sensitivity and, only after compatible forecast-domain capability exists, predictive comparison. A2.1.2.2 may be split. The existing A1-model scheduled-session window study below remains distinct. E01–E04 initially use the defined level/difference/roughness/residual and paired-comparison metrics, not FFT, curve fitting or forecast accuracy. See [protocol](A2_1_2_0_EXPERIMENTAL_PROTOCOL.md), [metric specification](A2_1_2_DESCRIPTIVE_METRIC_SPEC.md), and [artifact design](A2_1_2_EXPERIMENT_ARTIFACT_SPEC.md). No run is authorized by this design update.

## A2.1 existing A1-model experiment: training-window sensitivity

A2.1 contains distinct research tracks. This section is the existing-model A1 control study and counts scheduled trading sessions. It is not the E01–E04 transformation comparison. The A2 observation-domain path counts eligible observations; accepted A2.1.1 supplies Identity and configurable trailing SMA, but no experiment or forecasting model. E01–E04 use their separate approved A2.1.2 specification and report the different window semantics explicitly.

**Question:** Does recent history improve 1–5-trading-session forecasting relative to a longer expanding window?

### Frozen conditions

| Factor | Predeclared condition |
|---|---|
| Models | `baseline.naive` 1.0, `baseline.drift` 1.0, `tensorspace.harmonic` 1.0 |
| Windows | Rolling 63, 126, 252 scheduled trading sessions; current expanding baseline |
| Harmonic | Preserve all v1.0 settings, including fixed `0.05` cycles/session, linear trend, minimum 60 observations, conditioning threshold, and tolerances |
| Horizons | Exactly 1, 2, 3, 4, 5 trading sessions |
| Origin/target schedule | Identical dates and stride across all four conditions, generated from one versioned market calendar and fixed exceptional closures |
| Inputs | Same immutable import per instrument, same source and adjustment declarations, same evaluation range and outcome policy |
| Missing data | Use existing `AllowGapsWithoutImputation` for every run so missing scheduled slots remain visible; models requiring continuity may fail explicitly. Never fill or slide a window across a missing scheduled slot. |
| Training minimum | Set the existing `minimumObservationCount` to exactly 60 for all conditions, matching harmonic v1.0's current minimum. Preserve model-specific requirements and record all failures. The 63-session condition has little gap tolerance. |
| Research mode | Use one declared mode consistently across all four runs. Strict mode retains all A1 strict admission requirements; if authorized historical availability evidence is unavailable, use retrospective mode and make no point-in-time claim. |
| Directional ties | Use the existing `CountAsIncorrect` tie policy for the initial comparison and report numerator/denominator; a flat naive forecast can consequently have zero directional accuracy without being a failed forecast. |
| Training/evaluation | Expanding or rolling training uses no session after the origin. Outcomes are read/scored only after forecast completion. |

Window lengths in this A1 study count **scheduled trading sessions**, not calendar days and not merely the number of surviving CSV rows. The selected calendar defines sessions; weekends, holidays, and declared exceptional closures are not sessions. A scheduled session absent from the source stays a gap and is not imputed. Use the same calendar and window/gap policy in each run. This does not change A1 semantics or prescribe the count policy for the separate A2 observation-domain comparison.

### Origin schedule and cohorts

Select one frozen set of forecast origins and target dates before running any model. Each window configuration must cover that exact schedule, even if a model/window is ineligible or fails. Keep a row for every planned origin/model/horizon.

Report two layers:

1. **Within-window model comparison:** use the A1.4 common scoreable cohort across all three models for each horizon in each window condition, alongside each model's independent eligible/attempted/successful/scoreable/failure coverage.
2. **Across-window sensitivity:** for each model and horizon, recompute comparisons only on the intersection of `(instrument, origin, target, horizon)` rows scoreable in every window condition. The primary rolling-versus-expanding contrast uses this common cohort. Also report per-condition coverage and the number excluded by each failure/missing outcome. If intersection is empty, the paired comparison is undefined; do not substitute separate cohorts or zero.

Never compare run-level MAEs calculated over different origins as if they were paired. A2.1's proposed `aetherion.a2.window-sensitivity.v1` summary will record each cohort count and a deterministic digest of canonical cohort keys, plus the four verified A1 run references and fingerprints needed to reproduce membership. Its A2 fingerprint excludes operational run IDs and paths and does not alter any A1 identity.

### Data period strategy

Use authorized daily adjusted-close data with clearly stated adjustment semantics. Prefer multi-year data and more than one independently chosen instrument. The existing approximately two-year SPY sample is below the preferred three-year minimum and its final holdout has already been inspected; do not use that holdout for selecting windows, frequency, models, or thresholds.

For a new confirmatory comparison, reserve chronologically later observations not seen during development, preferably later than 2026-11-23 and covering the declared final period. Predeclare dates after import/date review but before model output review. Keep an earlier development segment for protocol checks; do not move boundaries after seeing performance. Use independent instruments as replication, not as interchangeable rows in a pooled sample. If later data are not yet available or authorized, defer the confirmatory test; an exploratory run must be labeled exploratory.

For point-in-time claims, use strict admission with supported, independently justified availability evidence. If only ordinary exports are available, use retrospective mode, preserve unknowns, and explicitly limit claims to historical session-date experiments. Do not call either mode trading profitability evidence.

## Outcomes and evaluation

Reuse A1.4/A1.7.2 wherever possible:

- MAE and RMSE on the declared adjusted-close forecast target, with A1.4 numeric and undefined-value semantics. If a distinct return target is desired, predeclare it as a new study and do not mix it with A1.8 price-level results.
- Directional accuracy relative to the origin value; retain the exact tie policy, numerator, and denominator. A tie policy that counts ties incorrect can make a flat naive forecast's direction score zero; disclose this, do not interpret as forecast failure.
- Relative MAE versus the actual naive forecast on an exact matched cohort. A zero naive denominator and empty cohort stay undefined under the existing policy.
- Eligible origins, attempts, successes, scoreable values, missing/unavailable outcomes, model failures, other failures, coverage, and all undefined statuses/reasons for every model/window/horizon.
- Exact within-window three-model matched cohort and exact across-window matched cohort. Never hide model-specific coverage behind common-cohort accuracy.

Adjacent origins produce overlapping 1–5-session outcomes and dependent errors. A2.0 will not claim significance from independent-sample calculations. If formal inference is proposed later, predeclare dependence-aware methods (for example, block resampling at an appropriate temporal unit), block length, multiple-testing treatment, and limitations before final evaluation; otherwise report descriptive differences only.

## Independent transformation and model experiments

### A. Descriptive transformation characteristics (proposed A2.1.2.1)

Compare E01 Identity, E02 trailing SMA-2, E03 SMA-3 and E04 SMA-5 on common eligible input and matched original coordinates. Initial outputs are the frozen level, first/second-difference, roughness, residual and paired-domain metrics in [A2.1.2 metric specification](A2_1_2_DESCRIPTIVE_METRIC_SPEC.md). Spectral summaries, turning-point detection and extreme-event matching are deferred to A2.2 or a separately approved extension. Descriptive differences are not evidence of forecast benefit; no transformation is presumed superior.

### B. Future predictive transformation comparison (not A2.1.2.1)

Only a later separately reviewed study may use the same instrument/import, matched origins, exact target dates, compatible model identity/configuration, held-out outcomes, eligibility, window policy and failure accounting across transformations. A1 `tensorspace.harmonic` v1.0 remains unchanged and is not presumed to accept transformed inputs. Forecasting transformed signals requires an explicit compatible model/adapter and target mapping. Score transformed-domain predictions against matching transformed outcomes; assess raw-market movement separately through a declared reference/mapping. Never relabel transformed-domain error as raw closing-price accuracy. Keep window tuning as a separate factor and reserve untouched later evaluation data.

The implemented causal SMA policy uses exactly `k-1` preceding eligible observations as external warm-up for a rolling fitting window, reports them separately, and excludes them from fitting counts. Identity requires no warm-up. Outputs are right-edge/endpoint aligned, with the TensorSpace offset used to retain only outputs mapping to original fitting coordinates; no padding or recentering is permitted. Expanding history has no external warm-up and explicitly omits the first `k-1` fitting coordinates. No held-out values enter transformation input. These implementation semantics do not authorize a predictive experiment or forecast of future transformed values.

For prospective A2 targets, horizon `h` maps to the next `h` scheduled-session target date and coordinate `N - 1 + h`; each future scheduled session is explicitly assumed to be one prospective observation step. This assumption does not claim that every future observation will be available. A missing held-out outcome does not move later dates or coordinates. Target dates are generated from the versioned calendar, independently of held-out actual availability.

### C. Existing A1 training-window sensitivity

Retain the existing A2.1 comparison of 63-, 126-, and 252-scheduled-session rolling windows versus expanding history, with fixed raw-price A1 controls, model settings and calendar semantics. Execute this independently from the initial E01–E04 comparison, which holds the A2 eligible-observation window policy fixed. If a later window-by-transform factorial study is useful, predeclare all cells and a common cohort rather than selecting the best smoothing and window from one holdout.

### D. Forecast continuation and endpoint behavior

For each fixed fitting method/configuration, compare direct fitted-value extrapolation `f(t+h)` with a separately identified endpoint-anchored movement `P(t)+f(t+h)-f(t)`. Use identical fit samples, origin dates, target dates, horizons, outcome mapping and evaluation cohort. Report historical fitted values, `f(t)`, observed origin, origin residual, residual series, endpoint slope and future continuation. A fitted transformed signal must use a same-domain anchor or an explicit mapping. Do not assume anchoring improves performance or repair historical fitted values to create artificial visual continuity. Preserve A1 harmonic v1.0 unchanged as a control.

### E. Additional curve-fitting methods

Compare fitting methods on the same raw-domain training segments before combining them with smoothing. Predeclare method/version, function class, parameter count, minimum sample/rank/conditioning policy, fit objective, residual diagnostics, endpoint/slope semantics and extrapolation support. Candidate families include linear/polynomial, multi-harmonic, local, splines and LOESS; none is selected or implemented by A2.0. Use the same descriptive/predictive separation, training-only fit and future holdout rules. Only after independent comparisons may a justified fit be combined with a selected transform.

### Domain-aware movement evaluation

In addition to existing A1 metrics, define movement relative to an explicit origin reference. For a price-level target use `ΔP_h=P(t+h)-P(t)` and predicted `ΔP̂_h=P̂(t+h)-P(t)`; for return-based analyses predeclare simple or log return and denominator/nonpositive-value rules. Define up/down/flat classes with a flat deadband `ε` in declared units, a separate numerical comparison tolerance, class supports and absent-class behavior before evaluation. Balanced accuracy must specify macro-averaging and handling of zero-support classes. Keep movement-magnitude error and turning-point/slope metrics separate and versioned. Outcomes and transformations must map to the exact scheduled date; missing values remain unavailable. Do not choose numeric `ε` after seeing holdout results.

## Track B: local signal characterization protocol

Treat spectral peaks, local amplitude/phase estimates, and residual diagnostics as **descriptive features of a defined training segment**, not forecasts. Freeze the input transform (price level, difference, simple return, or log return), sample coordinate, detrending rule, window function/convention, candidate-frequency bounds, peak count/ranking, and segment endpoints before analysis. Refit only on the permitted segment at each origin if the analysis is used in a time-forward study. Report frequency resolution, Nyquist limit, leakage/windowing choice, and sensitivity to segment length. A detected feature becomes a predictive hypothesis only in a separate future-target experiment with a locked baseline and holdout.

## Track C: annual-seasonality protocol

Use calendar-year and calendar-aligned definitions (for example, month-of-year or predeclared year-end windows), and compute price changes/returns as well as any level descriptions. Do not infer recurrence from one fitted sine wave with a nominal 252-session period. Trading sessions per year are calendar-dependent; use the actual calendar and year labels.

Require multiple independent annual observations per instrument. A planning floor for an exploratory recurrence question is at least five complete years before holdout, with at least two subsequent complete years reserved untouched for confirmation; prefer ten or more development years and multiple instruments. These are minimum design guardrails, not a guarantee of statistical power. The current two-year SPY sample is exploratory only. Hold out whole later years, report year-by-year effects, and do not let daily rows inflate the number of independent annual repetitions.

## Track D: irregular-dynamics protocol

Use deterministic data-quality criteria (valid dates, OHLC relationships, positive eligible prices, duplicates, declared calendar) to flag actual errors. Large but structurally valid observations remain in the primary data; any robustness analysis with an explicitly defined transformation is secondary and must show both original and transformed results. Separate observed extremes, volatility changes, potential structural breaks, regime labels, and unexplained variation. Candidate thresholds and windows must be set using training history only. No macroeconomic or recession prediction is in scope.

## Reproducibility and leakage controls

- Freeze data checksums, provider and acquisition, usage rights, adjustment and revision limitations, calendar/version/closures, instrument identities, mode, period, origin stride, model versions/configuration, window, metrics, tie policy, and cohort rule.
- Use A1.7.1 import and A1.7.2 execution; keep raw data outside Git unless its license explicitly permits publication.
- Re-run at least one frozen configuration; compare research fingerprint and deterministic content, with operational IDs/timestamps treated separately.
- Train-time preprocessing, detrending, spectral selection, thresholds, or transforms use no post-origin/final-holdout values.
- Keep A1.8 fingerprints, artifacts, and metrics unchanged. A new A2 comparison references existing A1 runs instead of changing their schemas.
- Retain all failures, no-signal results, undefined metrics, and negative outcomes.

## Explicit non-claims

No design in A2.0 establishes statistical significance, a persistent market cycle, historically executable information, investment value, or profitability. Overlapping forecast horizons are not independent. A2.1 window selection itself is a model-selection step and needs a separate untouched later evaluation after development comparisons.