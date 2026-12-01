# Aetherion A2.1.2.0 — Experimental Protocol and Artifact Design

**Status:** This remains the accepted A2.1.2.0 design baseline. Later additive work packages 1a, 1b R1, and 1c are implemented separately; see the linked milestone records. The protocol itself remains design history and does not authorize forecasting or persistent storage.

## Baselines, questions, and boundary

- Accepted Aetherion A2.1.1 R1: `6cabab044c8869839e672472f46ee6f7a64ebf12` (236 Unit, 208 Integration, 103 Research tests reported passing).
- Accepted TensorSpace T4 source: `2eef2cf3e4fc28171915c58e4dd97f1a4fb03cdb` (405 tests reported passing).
- Aetherion retains financial admission, provenance, coordinates, configuration, cohorts, interpretation and artifacts. TensorSpace retains reusable domain-neutral numerical algorithms. Existing A1 schemas, fingerprints, model behavior and the scheduled-session training-window study remain unchanged.

Keep three questions separate:

1. **Q1 descriptive characteristics:** how Identity and causal trailing SMA affect level, local changes, roughness, turning points, extremes and residuals. E01–E04 initially answer only the explicitly defined descriptive metrics in [A2.1.2 metric specification](A2_1_2_DESCRIPTIVE_METRIC_SPEC.md). They do not include FFT, curve fitting or forecast evaluation.
2. **Q2 predictive usefulness:** whether a transformation improves genuine out-of-sample forecasts under controlled, domain-compatible targets. This is a separate later study; no smoothing benefit is assumed.
3. **Q3 temporal stability:** whether characteristics replicate across origins, training windows, instruments and regimes. Overlapping origin windows are dependent and are not independent replications.

A smoother output is not necessarily a better signal; residuals and irregularities are not presumed noise. Descriptive results are not predictive evidence.

## Incremental sequence

| Work package | Proposed scope | Gate/dependency |
|---|---|---|
| **A2.1.2.0** | This protocol, metric and artifact designs, and implementation plan. | Architectural review before implementation. |
| **A2.1.2.1a** | Independently callable T5 descriptive metric foundation. | Accepted T5 APIs and A2.1.1 transformation results. |
| **A2.1.2.1b R1** | Fixed E01–E04 specification and outcome-independent common-cohort preflight. | Verified import and authoritative calendar/admission preparation. |
| **A2.1.2.1c** | Bounded in-memory controlled execution, paired comparisons, execution coverage, reproducibility identities, and descriptive aggregates. | Accepted 1b R1 cohort, verified dependency evidence, synthetic known-answer/integrity validation, and no predictive experiment. |
| **A2.1.2.2a (proposed subdivision)** | Descriptive training-window sensitivity of transformations, with matched coordinate/cohort policies; not the existing A1 window study. | A2.1.2.1 protocol/results and separately frozen windows/cohort. |
| **A2.1.2.2b (proposed subdivision)** | Predictive comparison only when compatible forecast-domain requests, model identities, target-domain rules, baselines, later untouched evaluation data and a forecast adapter/model exist. | Likely depends on A2.2 forecasting/fit capabilities and separate review. Do not change A1 harmonic v1.0 or claim A1 models accept transformed signals. |

A2.1.2.2 may be further split; its predictive part must not be forced into A2.1.2.1. Existing A1-model sensitivity research—63/126/252 scheduled-session windows versus expanding history—remains a distinct study with its existing models, semantics and A1 artifacts. It is not the A2 eligible-observation comparison.

## Initial controlled matrix

| Experiment | Transformation | Window |
|---|---|---:|
| E01 | Identity numerical representation of original adjusted-close observations | Not applicable |
| E02 | Causal trailing SMA | 2 |
| E03 | Causal trailing SMA | 3 |
| E04 | Causal trailing SMA | 5 |

The only varied factor is the versioned transformation configuration. Fix the following before any run: rolling fit length **126 eligible observations**; instrument/import and source checksum; price basis/currency; admission mode and cutoff policy; calendar identity/version/exceptional closures; missing-session policy; candidate origin schedule; cohort policy; exact A2.1.1/TensorSpace implementation; numerical semantic settings and execution limits; metric versions/tolerances; deterministic output policy. No spectrum, detrending, curve fit, forecast, target outcome or model tuning is included. The 126 length is an experimental control, not an optimized window or product default.

For each candidate origin, preflight the identical 126 fitting observations and maximum required preceding context of four observations under the same financial eligibility rules. Each transformation receives only its exact context: Identity 0, SMA-2 1, SMA-3 2, SMA-5 4. Do not pass excess context. Fitting dates, coordinates, values and source rows are identical across successful configurations. E01–E04 preserve the original decimal observations and source provenance; eligible values cross the existing explicit decimal-to-double boundary only for numerical execution. Transformations use TensorSpace's right-edge alignment and accepted diagnostics; no padding, shifting, interpolation or imputation is allowed.

## Common cohort and failures

Predeclare the candidate origin calendar/range/stride independently of outcomes. For every candidate and every configuration, record a preflight result before executing any transformation. Classify origins as:

- **Candidate:** generated by the locked schedule.
- **Preflight eligible:** common source/admission/calendar conditions, full 126 eligible fit values, and enough exact preceding context for each configuration.
- **Preflight excluded:** retain each failing configuration and stable reason code (insufficient fit/context, ineligible origin, source/calendar/policy conflict, resource bound, etc.). Eligibility must not depend on outcomes, transformed values, or accuracy.
- **Execution attempted:** retain a row for each configuration even if it fails or is canceled.
- **Successful configuration:** complete validated result exists.
- **Complete matched origin:** all four configurations succeeded for the same fitting coordinates/dates/source observations.

The primary four-way paired comparison uses only complete matched origins. Also publish each configuration's full success/attempt/eligible coverage and pairwise matched counts; pairwise comparisons may use origins where that pair succeeded, but must be labeled as pairwise and must not replace the primary complete cohort. Never silently drop execution failures or relabel them as preflight exclusions. Report candidate, preflight-eligible, attempted, successful, failed/canceled, pairwise-matched and four-way-matched denominators. A run with some failed configurations can be complete-with-failures if all planned attempts reached a terminal state; a canceled/interrupted run is incomplete, not a successful partial experiment.

For 1c, primary E02/E03/E04 comparisons share the same realized origin set: frozen common-cohort origins where all four configurations succeeded. Supplementary pairwise comparisons use origins where E01 and the corresponding transformed configuration were individually eligible and succeeded; they are labeled separately and cannot replace primary results. Execution preserves every scheduled candidate and its preflight disposition. Cross-origin coverage uses defined metrics over the explicitly declared expected population, retaining undefined and failed/unavailable origins in the denominator. The detailed direction deadband, comparison formulae, resource ceilings and identity rules are specified in [A2.1.2.1c controlled execution](A2_1_2_1C_CONTROLLED_EXECUTION.md).

Define a deterministic cohort key from source/import content fingerprint, instrument, origin session, admission/cutoff policy, fit coordinates and ordered fitting source/date identities. Cohort identity hashes the canonical ordered candidate/preflight membership and stable exclusion codes under a versioned cohort schema. Keep execution outcomes outside the preflight cohort identity; a separate coverage/result identity records execution success/failure. Run paths, IDs and timestamps are excluded.

## Rolling and future expanding-history comparison

A2.1.2.1 uses rolling windows only. A future expanding-history study must preserve each configuration's **full** valid output and report both (a) full-series measurements and (b) paired measurements restricted to the intersection of valid original fitting coordinates. It must not fabricate prehistory or shift outputs.

Calculate each configuration's first/second differences on its own complete valid transformed series first; then match those derived values by their original endpoint coordinate. Do not restrict levels first and accidentally form a difference across a missing coordinate. Give each derived quantity its own valid-coordinate intersection and count. This convention keeps each difference's actual adjacent inputs explicit.

Example, expanding inputs `x=[1,2,3,4,5]` at coordinates `0..4`: Identity has all five values; SMA-2 gives `1.5,2.5,3.5,4.5` at `1..4`; SMA-3 gives `2,3,4` at `2..4`. Full outputs remain stored. The common level coordinates are `2..4`. First differences are computed before restriction: Identity endpoints `1..4`, SMA-2 `2..4`, SMA-3 `3..4`; their common endpoints are `3..4`. Second differences have their own endpoint coordinates and common support (here endpoint `4` only). No coordinate is relabeled zero to conceal an omitted prefix. Rolling windows with sufficient context instead map every method to the same 126 fit coordinates.

## Domains, prospective targets, and future prediction

Preserve the A2.1.1 stable signal-domain family, configuration identity, effective signal identity, effective residual identity and originating transform. Raw financial observations, Identity's numerical representation, each SMA effective signal, and endpoint-aligned residuals remain different named domains. Intentional descriptive comparisons across domains are allowed only through metrics defined for matched units/coordinates. Domain ID alone never proves forecast compatibility.

Any future forecast/outcome comparison must also match instrument, price basis, currency/numerical unit, origin, exact target date, horizon, observation-coordinate mapping and admission. Forecast and outcome effective signal identities must match unless an independently approved explicit mapping is applied. Different SMA windows and Identity versus SMA-1 are not interchangeable. Do not transform future targets, invert SMA, shift theoretical group delay, or alter the original prospective scheduled-session targets. Missing held-out outcomes never shift subsequent dates. Future predictive work must hold the forecasting method constant, include naive and drift baselines, report coverage/error/direction/magnitude, preserve failures and undefined metrics, and distinguish transformed-domain forecasts from actual-price movement.

## Synthetic and real-market protocol

A2.1.2.1 must first validate the calculations using independently calculated synthetic fixtures: constant; increasing/decreasing ramps; alternating values; sinusoid; isolated spike; persistent level shift; trend reversal; mixed trend plus periodic component; seeded irregular fluctuations; genuine missing eligible session; and delayed/unavailable observation. Expected behavior and small exact examples are specified in [metric specification](A2_1_2_DESCRIPTIVE_METRIC_SPEC.md) and [implementation plan](A2_1_2_IMPLEMENTATION_PLAN.md). Synthetic fixtures validate semantics only and are never market evidence.

No real-market experiment is authorized in A2.1.2.0. Later runs require authorized data acquisition/use; verified import/source checksum and disclosed provenance limits; sufficient history; predeclared strict or retrospective admission; locked configurations, origins/cohort and metrics; quality review; and development data separated from an untouched evaluation period. The previously examined SPY data is development/exploratory, not an untouched holdout. Strict import metadata does not independently authenticate source availability or historical adjusted-price vintages; retrospective results must say so.

## Reconciliation with existing decisions

The existing A2 roadmap keeps the A1 scheduled-session window study separate from E01–E04, and the accepted A2.1.1 R1 contract fixes causal trailing-SMA alignment/warm-up. This design does not replace those decisions. It resolves an ambiguity in earlier A2 experimental text: spectral characteristics belong to the separate A2.2 descriptive/spectral track, and transformation prediction belongs to a later compatible predictive study, not initial E01–E04. A2.1.2.0 authorizes neither execution nor A2.1.2.1 implementation.

See [metric specification](A2_1_2_DESCRIPTIVE_METRIC_SPEC.md), [artifact specification](A2_1_2_EXPERIMENT_ARTIFACT_SPEC.md), [implementation plan](A2_1_2_IMPLEMENTATION_PLAN.md), [TensorSpace capability inventory](A2_TENSORSPACE_CAPABILITY_GAPS.md), and [A2 roadmap](A2_ROADMAP.md).
