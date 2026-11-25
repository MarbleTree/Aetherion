# Aetherion A2 Research Roadmap

**Status: A2.0 design reconciliation accepted at `713fdf9dda7a862720c4529231228100a315a700`; A2.1.0 preparation and A2.1.1 configurable transformation implemented for review; no A2 experiment is authorized.** Baseline: accepted A2-V.4 R1 at `74b213d0c109775503c6a1259e584c82e3e2af2b`. Main A2 and A2-V milestone identifiers remain unchanged. Future work remains conditional on the relevant review, data, and acceptance gates.

## Reconciled proposed execution sequence

The ordered work packages below implement the owner-confirmed product direction while preserving all A2.0–A2.6 and A2-V.0–A2-V.6 identifiers. Steps 2–3 are prerequisites/work packages, not newly numbered milestones. A2.0 remains documentation-only until reviewed.

| Order | Work package | Original milestone mapping | Gate |
|---:|---|---|---|
| 1 | A2 design reconciliation: product direction, modular analysis contracts, TensorSpace inventory, experiment semantics and roadmap. | A2.0 | Architect approves the documentation set and resolves blocking design questions before implementation. |
| 2 | Observation-domain numerical preparation and source/date/eligibility mapping on contiguous eligible observations. | Prerequisite for A2.1/A2.2; no new milestone ID. | Define missing-gap compression, session-target mapping, provenance and compatibility with untouched A1 v1 before any new model path. |
| 3 | Minimal configurable transformation foundation: explicit identity and causal trailing SMA with positive integer windows; Identity is the no-smoothing default. | A2.1.1 prerequisite/work package; no new milestone ID. | Implementation is complete for review. A2.1.0 preparation/source maps are preserved; no transform comparison or forecast runs until separately approved. |
| 4 | Controlled E01–E04 smoothing comparisons and existing 63/126/252/expanding training-window sensitivity as separate one-factor experiments. | A2.1, with transformation comparison as an additive proposed study. | Lock authorized data, origins, targets, horizons, model/configs, cohorts, warm-up and outcome semantics; do not combine factors until individual contrasts are complete. |
| 5 | Harmonic fitted-curve diagnostics and direct versus endpoint-anchored continuation research. | A2.2 extension/work package. | Keep harmonic v1.0 unchanged; expose fit/origin/residual/slope diagnostics; compare separately identified continuation variants on common held-out cohorts. |
| 6 | FFT-derived frequency discovery and only then separately approved frequency-selected forecasting research. | A2.2 local signal characterization. | Predeclare detrending, windowing, normalization, resolution, leakage sensitivity and train-only selection; never tune on final holdout. |
| 7 | Additional curve-fitting methods, evaluated independently of smoothing before combining capabilities. | A2.2 extension/work package. | Demonstrate a justified candidate and reusable numerical need; specify conditioning, endpoint, extrapolation and fit-domain semantics. |
| 8 | Comparative visualization of approved raw/transformed/fitted/forecast/actual domains and configuration comparisons. | A2-V.5. | Depends on the approved analysis contracts and matching artifact semantics; no chart presentation may imply false fit-to-origin continuity. |
| 9 | Expanded market-direction/magnitude/dynamics evaluation and A2-V.6 integration/reproducibility validation. | Evaluation capabilities; A2.5 validation preparation; A2-V.6. | Define thresholds, reference values, cohorts, tolerances and target domains before outcomes. A2.5 final acceptance remains gated on step 10 as noted below. |
| 10 | Calendar-aware annual-seasonal and irregular-dynamics studies using sufficient authorized data and untouched periods. | A2.3 and A2.4; then complete A2.5/A2.6 final validation and synthesis. | Preserve original A2.3/A2.4 research questions. A2.5/A2.6 claims and go/no-go follow the studies or explicit documented deferral. |

**Approved sequencing decision:** A2-V.6 infrastructure validation may occur at order 9 before seasonal/irregular research at order 10. Order 9 is evaluation-capability and A2-V validation preparation only; final scientific A2.5 validation and A2.6 synthesis require completion of relevant A2.1–A2.4 research tracks or an explicit documented deferral for each. This sequencing does not renumber any milestone.

## Original-to-reconciled milestone mapping

| Existing identity (preserved) | Original commitment | Reconciled location |
|---|---|---|
| A2.0 | Research architecture and experimental design. | Order 1; this documentation-only reconciliation. |
| A2.1 | Existing-model training-window sensitivity (63/126/252 scheduled sessions vs expanding). | Order 4; retain as a raw-price A1 control. E01–E04 is a separate one-factor transform comparison; a factorial interaction is later and must be predeclared. |
| A2.2 | Local signal characterization. | Orders 5–7: harmonic diagnostics, FFT description/selection research, and fit candidates as distinct activities. |
| A2.3 | Annual/calendar seasonality. | Order 10; date/calendar based, with whole-year holdouts and original data requirements. |
| A2.4 | Irregular dynamics. | Order 10; retain extremes and use origin-available diagnostics. |
| A2.5 | Integrated out-of-sample validation. | Validation preparation at order 9; final cross-track validation after order 10 (or an explicit deferral decision). |
| A2.6 | Research synthesis and decision gate. | Final synthesis after A2.5 and disposition of A2.3/A2.4 at order 10. |
| A2-V.5 | Comparative research visualization. | Order 8; remains a separate A2-V milestone, informed by approved modular analysis artifacts. |
| A2-V.6 | Integration and research validation. | Order 9; remains separate from the scientific acceptance of A2.5/A2.6. |

| Milestone | Scope and deliverables | Dependencies | Acceptance criteria |
|---|---|---|---|
| **A2.0 — Research architecture and experimental design** | Reconciled product vision/requirements, overall and A2 architecture, modular analysis and TensorSpace capability inventory, observation-domain policy, research protocol, experimental plans, seasonal/irregular tracks, decision log, roadmap and migration update. | Accepted A1.8.2 and A2-V.4 R1 baseline. | Required docs and cross-references are consistent; owner-confirmed independent-selection requirement is explicit; hypotheses are falsifiable; major A2.1 target/window gaps are resolved; no experiment, production algorithm, model, TensorSpace API, or persisted schema change; architect explicitly accepts before implementation. |
| **A2.1 — Training-window sensitivity and controlled transform comparison** | Preserve the existing A1 naive/drift/harmonic v1.0 63/126/252 **scheduled-session** rolling and expanding comparison. This is distinct from the E01 raw/E02 SMA-2/E03 SMA-3/E04 SMA-5 transformation comparison on the separately versioned A2 eligible-observation path. | A2.1.0 and A2.1.1 foundations are implemented for review; see [A2.1.0 specification](A2_1_0_OBSERVATION_DOMAIN_FOUNDATION.md) and [A2.1.1 specification](A2_1_1_SIGNAL_TRANSFORMATION.md). Authorized multi-year input, frozen holdout and any analysis-profile/summary contracts require separate approval. | Change one factor at a time; identical origins/targets/outcomes and common cohorts; fixed existing model configurations; explicit warm-up and target domains; no A1/A0 schema/fingerprint change; all failures/coverage retained; deterministic rerun. |
| **A2.2 — Local signal, harmonic diagnostics, spectral discovery and fitting research** | Descriptive detrending/return and local spectral/window characterization; expose harmonic fit/origin/residual/slope evidence; compare separately specified direct/anchored continuations; consider additional fitting methods independently of smoothing. | Approved modular design and observation-domain policy; TensorSpace capability review; adequate authorized data/resources and untouched periods. | Descriptive and predictive evidence separated; FFT/selection parameters frozen and train-only; fit domain, endpoint, extrapolation and failures explicit; harmonic v1.0 unchanged; no peaks/instability/negative findings retained. |
| **A2.3 — Annual seasonality** | Calendar-aware year/month/event-window return descriptions and held-out seasonal-baseline comparison. | At least five complete development years per instrument, preferably ten or more, plus at least two later untouched years; multiple authorized instruments preferred. | Calendar rules and buckets frozen; year-by-year effects shown; whole years held out; no inference from a single 252-session sine; repeated-year and negative results reported; A1.8 holdout not reused. |
| **A2.4 — Irregular dynamics** | Origin-time volatility descriptions and carefully scoped change-point/recurrence/regime candidate evaluation; preserve valid extremes. | Approved data-quality taxonomy, predeclared detection/threshold rules, sufficient independent periods. | No magnitude-only row exclusions; methods and uncertainty reported; labels use only origin-available inputs; all flags and sensitivity visible; no recession/macro or trading claims. |
| **A2.5 — Integrated out-of-sample validation** | Locked evaluation of only preselected candidates across later data and independent instruments; consolidated reproducibility package. | A2.1–A2.4 evidence (or explicit deferral dispositions), new authorized data after model/feature lock, and fresh final holdout. The precise dependency/order relative to proposed order 9 is for architect decision. | New untouched later period; same-cohort comparison and full coverage; dependence-aware inference if any, with multiplicity addressed; provenance/mode disclosed; no use of A1.8 inspected holdout for selection. |
| **A2.6 — Research synthesis and decision gate** | Summarize hypotheses, replications, negative findings, unresolved limitations, and whether any next research phase is justified. | Completion or explicit deferral of prior tracks; independent review of final evidence. | Claims trace to immutable runs and declared protocols; descriptive vs predictive vs strategy evidence separated; no silent metric/model reinterpretation; explicit go/no-go and review sign-off. |

## Execution gates

1. Each milestone begins only after its scope, data license, provenance mode, hypotheses, cohort, and artifact requirements are approved.
2. A missing authorized dataset is a stop/defer condition, not permission to scrape, fabricate, or relabel synthetic data.
3. No A2 milestone may rewrite A0/A1 artifacts, fingerprints, test vectors, or A1.8.1 metrics. Proposed A2 summary contracts are additive and versioned separately.
4. A2.1 changes training-window conditions only. Frequency and all model settings remain fixed. Any subsequent model/window selection requires a new later untouched holdout.
5. A2.2/A2.3 descriptive discoveries are exploratory until tested in a separate future-origin forecast study.
6. A2.5 and A2.6 cannot claim trading profitability without a separate approved execution/portfolio design.

## Current readiness

A2.0 is accepted at `713fdf9dda7a862720c4529231228100a315a700`. A2.1.0 and A2.1.1 implementations await architectural/source review. No new A2 experiment has started or is authorized, and A2.1.2 has not started. The corrected A2-V.4 SPY single-origin replay is exploratory existing evidence, not an A2 experiment or untouched holdout. The A1.8 SPY evaluation period remains exposed historical evidence.

## Separate proposed workstream: A2-V

A2-V is a separate workstream and does not change A2.0–A2.6 research semantics. A2-V.0–A2-V.4 R1 are accepted at baseline `74b213d0c109775503c6a1259e584c82e3e2af2b`; the authorized SPY replay corrected its per-import exceptional-closure declaration without changing `us-equity/1.0`. A2-V.5/A2-V.6 remain proposed and require the A2 modular design/review gates. See [A2-V roadmap](A2_V_ROADMAP.md) and [repository roadmap](ROADMAP.md).
