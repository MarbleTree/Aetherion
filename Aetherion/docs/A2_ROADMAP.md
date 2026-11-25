# Aetherion A2 Research Roadmap

**Status: A2.0 proposed design sequence, pending review.** No A2.1-or-later work is authorized or started by this document. Milestones are conditional on authorized data, protocol review, and passing acceptance criteria; no schedule estimates imply research completion.

| Milestone | Scope and deliverables | Dependencies | Acceptance criteria |
|---|---|---|---|
| **A2.0 — Research architecture and experimental design** | Research vision, architecture, experimental design, short-term, seasonal, irregular, roadmap, and decision-log documents; readiness/migration update. | Accepted A1.8.2 baseline. | Eight documents are consistent; hypotheses are measurable and falsifiable; A2.1 has no major design ambiguity; no experiment, production algorithm, model, or schema change; review explicitly accepts before A2.1. |
| **A2.1 — Training-window sensitivity** | Run existing naive, drift, and harmonic v1.0 under 63/126/252 scheduled-session rolling windows and expanding baseline, horizons 1–5; write a deterministic `aetherion.a2.window-sensitivity.v1` summary referencing the four verified A1 run packages. | Approved A2.0 and A2 summary schema; authorized multi-year import(s); frozen new evaluation period. | Same origin/target schedule and input data across conditions; fixed 0.05 harmonic frequency; all failures/coverage and within/across-window matched cohorts reported; no A1/A0 schema/fingerprint change; repeated comparison is deterministic; negative outcomes retained. |
| **A2.2 — Local signal characterization** | Descriptive detrending/return and local spectral/window analysis using inspected TensorSpace public APIs; sensitivity and stability report. | Approved analysis choices, adequate contiguous sampling and resources, authorized data; independent descriptive/train-only periods. | Input transform/window/frequency range fixed; resolution, Nyquist, leakage, aliasing and nonstationarity disclosed; no future leakage; descriptive output is not presented as forecast; instability/no peaks reported as valid outcomes. |
| **A2.3 — Annual seasonality** | Calendar-aware year/month/event-window return descriptions and held-out seasonal-baseline comparison. | At least five complete development years per instrument, preferably ten or more, plus at least two later untouched years; multiple authorized instruments preferred. | Calendar rules and buckets frozen; year-by-year effects shown; whole years held out; no inference from a single 252-session sine; repeated-year and negative results reported; A1.8 holdout not reused. |
| **A2.4 — Irregular dynamics** | Origin-time volatility descriptions and carefully scoped change-point/recurrence/regime candidate evaluation; preserve valid extremes. | Approved data-quality taxonomy, predeclared detection/threshold rules, sufficient independent periods. | No magnitude-only row exclusions; methods and uncertainty reported; labels use only origin-available inputs; all flags and sensitivity visible; no recession/macro or trading claims. |
| **A2.5 — Integrated out-of-sample validation** | Locked evaluation of only preselected candidates across later data and independent instruments; consolidated reproducibility package. | A2.1–A2.4 evidence and new authorized data arriving after model/feature lock; fresh final holdout. | New untouched later period; same-cohort comparison and full coverage; dependence-aware inference if any, with multiplicity addressed; provenance/mode disclosed; no use of A1.8 inspected holdout for selection. |
| **A2.6 — Research synthesis and decision gate** | Summarize hypotheses, replications, negative findings, unresolved limitations, and whether any next research phase is justified. | Completion or explicit deferral of prior tracks; independent review of final evidence. | Claims trace to immutable runs and declared protocols; descriptive vs predictive vs strategy evidence separated; no silent metric/model reinterpretation; explicit go/no-go and review sign-off. |

## Execution gates

1. Each milestone begins only after its scope, data license, provenance mode, hypotheses, cohort, and artifact requirements are approved.
2. A missing authorized dataset is a stop/defer condition, not permission to scrape, fabricate, or relabel synthetic data.
3. No A2 milestone may rewrite A0/A1 artifacts, fingerprints, test vectors, or A1.8.1 metrics. Proposed A2 summary contracts are additive and versioned separately.
4. A2.1 changes training-window conditions only. Frequency and all model settings remain fixed. Any subsequent model/window selection requires a new later untouched holdout.
5. A2.2/A2.3 descriptive discoveries are exploratory until tested in a separate future-origin forecast study.
6. A2.5 and A2.6 cannot claim trading profitability without a separate approved execution/portfolio design.

## Current readiness

A2.0 documents are prepared for review only. They are not accepted, no A2.1 implementation has begun, no forecast has been run, and the A1.8 SPY holdout remains exposed historical evidence.

## Separate proposed workstream: A2-V

A2-V is a separate workstream and does not extend, implement, or change any A2.0–A2.6 research milestone. Its CLI-first architecture and A2-V.1 R1 conversion are accepted; A2-V.2 implements a synthetic-data historical replay using verified A1.7.1/A1.7.2 infrastructure and is awaiting review. No ScottPlot renderer, integrated CLI pipeline, provider acquisition, or real-market experiment is included. See the [A2-V roadmap](A2_V_ROADMAP.md) and [repository roadmap](ROADMAP.md). Stop after A2-V.2 pending review; do not begin A2-V.3 without approval.
