# Aetherion A2 Decision Log

**Status: Design proposals for review.** Decisions below describe the proposed A2 policy; this log does not authorize implementation or mark A2.0 accepted.

## Proposed decisions

| ID | Decision for A2 | Reason | Alternative considered / disposition |
|---|---|---|---|
| D-A2-01 | A2.1 uses only the existing naive, drift, and TensorSpace harmonic v1.0 models. Keep harmonic frequency at 0.05 cycles/session and all other parameters fixed. | Isolates training-window sensitivity from model-parameter selection. | Tune frequency/window jointly: deferred; would confound A2.1 and require a separately locked holdout. |
| D-A2-02 | Compare 63/126/252 scheduled-session rolling windows with the expanding baseline at identical origins and targets. | Answers the primary short-term-history question and permits paired comparisons. | Compare unrelated run averages: rejected because differing cohorts can reverse apparent performance. |
| D-A2-03 | Use A1.4 semantics and report per-model coverage, failures, undefined metrics, within-run three-model cohorts, and an across-window cohort common to all conditions. | Preserves A1 evaluation consistency and prevents coverage selection. | Build a new metric engine: rejected unless A1.4 demonstrably lacks a required, specified metric. |
| D-A2-04 | Keep A0/A1 fingerprints, schemas, and vectors unchanged. A2.1 produces a separate immutable `aetherion.a2.window-sensitivity.v1` summary referencing the four verified A1 runs; its A2 fingerprint is separate and excludes operational run IDs/paths. | A1 has no cross-run cohort artifact; the additive envelope preserves existing evidence while making matched comparisons reproducible. | Add window-comparison fields to A1 v1: rejected; that would alter an existing contract. |
| D-A2-05 | Treat A1.8 SPY's inspected final period as exposed; use later unseen outcomes for confirmatory A2 evaluation. | Prevents reusing a holdout after seeing it. | Re-label the old period as untouched: rejected. |
| D-A2-06 | Preserve the strict/retrospective distinction and all unknown provenance. Retrospective admission is not point-in-time verification. | Consistent with A1.8.2 provenance safeguards. | Substitute import time, file time, or guessed exchange-close timestamps: rejected. |
| D-A2-07 | Treat spectral results as descriptive until independently forecast-tested. Use calendar-aware repeated-year analysis for annual effects; do not infer recurrence from a single 252-session sinusoid. | Separates signal detection, recurrence, prediction, and calendar semantics. | Treat a fitted peak as a forecast or annual proof: rejected. |
| D-A2-08 | Retain structurally valid extremes and irregular observations; only documented quality rules can reject data. | Avoids outcome-driven cleanup and preserves genuine events. | Clip/remove large errors by magnitude: rejected for primary analysis; any robust transform must be secondary and fully reported. |
| D-A2-09 | Use TensorSpace public APIs for appropriate generic numerical work; no copied algorithms or finance-specific TensorSpace feature. | Preserves library boundary and current sufficient public spectral/harmonic primitives. | Implement a duplicate FFT/change-point engine in Aetherion: rejected. A demonstrated generic library gap needs a separate TensorSpace proposal. |
| D-A2-10 | No new providers, network access, trading behavior, UI, or database in the A2 research phase. | Keeps the milestone scientific and offline. | Productization: deferred until independent evidence and separate approval. |

## Alternatives deferred

- Automatic spectral peak selection and frequency tuning: defer until local stability is characterized, a development/selection procedure is approved, and an untouched later holdout is available.
- Change-point, recurrence, and regime algorithms: candidate research only; select none until methods, false-alarm behavior, and validation are specified.
- Return-target forecast models, uncertainty intervals, statistical inference, and strategy simulation: not required for A2.1; any addition needs a separate measurable question and contract review.
- A broader historical universe, calendar expansion, and authenticated data-vintage service: no implementation in A2.0; current calendar and source authentication limitations remain.

## Open questions requiring review

1. Which authorized instruments and data provider/export routes are available, what are their redistribution/storage terms, and can complete adjustment/revision semantics be documented?
2. Will strict independently supported availability data be available for confirmatory tests, or must the initial A2 runs be explicitly retrospective?
3. What later observation period will be untouched after A2.1's window-selection/development stage? How many independent instruments and full annual cycles can be obtained?
4. Approve the proposed A2.1 summary's exact canonical property order, cohort-key digest encoding, and local publication path before implementation; the separate, immutable A2 envelope is the proposed output, not an A1 schema change.
5. What missing-session policy best balances equal model inputs with continuity requirements? A2.1 should select one policy before run and quantify any failures, especially for 63 sessions.
6. Which return definition and seasonal buckets are scientifically justified for A2.3, and what sample size is available for year-level replication?
7. If inferential statistics are later requested, which block/dependence method and multiple-testing controls will be predeclared?
8. What calendar version and exceptional closures are supported for the proposed instruments and periods, and how will incomplete leading/trailing history be represented?

## Change control

Resolve questions that affect A2.1 inputs/cohorts before writing code. Record any approved deviation with rationale and compatibility impact. A2.0 remains pending review; no A2.1 work starts without explicit approval.

## A2-V.3 R2 observation-domain decision

The project owner established that numerical analysis uses a continuous array of valid eligible observations while calendar dates, expected-session gaps, and provenance remain separate metadata. This applies to the A2-V replay visualization contract: source observations preserve their original values and dates; missing dates do not become null/zero/imputed numerical entries. Historical MA windows and chart coordinates use contiguous observation indices, while forecast targets and outcome evaluation remain bound to the exact five scheduled dates.

Replay schema v4 is an additive A2-V read-model change needed to retain source observation identity, availability/cutoff eligibility, and missing-session reasons. It does not modify A1 import or research contracts, A1 schemas/fingerprints, v1 model semantics, TensorSpace, or historical results. Any observation-domain forecasting/FFT change remains a separately versioned proposal; current A1 training windows, harmonic coordinates, and their frequency interpretation are unchanged. See [A2_OBSERVATION_DOMAIN_DESIGN.md](A2_OBSERVATION_DOMAIN_DESIGN.md).
