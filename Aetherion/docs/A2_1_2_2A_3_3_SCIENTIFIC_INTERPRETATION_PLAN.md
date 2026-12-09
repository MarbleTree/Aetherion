# Aetherion A2.1.2.2a.3.3 — Scientific Interpretation Plan

**Status:** proposed follow-on plan; no interpretation was implemented in CP1. The accepted 45-experiment evidence is prepared for review, but CP2 requires separate architectural authorization and a predeclared analysis protocol. This document contains no result, preferred configuration, statistical significance claim, or predictive conclusion.

## Purpose and evidence boundary

CP1 provides a deterministic, read-only extraction of the accepted synthetic long-history study. Its purpose is to make the accepted evidence reusable for future analysis and visualization without repeating numerical execution or the full independent verification campaign. The extracted datasets preserve accepted production values and their statuses; CP1 does not calculate new scientific estimands or make claims from them.

The accepted inventory consists of 15 frozen signal families, three source variants per family, 45 independently verified experiments, 1,035 scheduled origins, 16,560 configuration slots, 12,165 successful configurations, 4,395 ineligible slots, zero failed configurations, 84,240 aggregate records and 1,937,520 aggregate-origin associations. It includes the three preserved CP1 pilots and 42 CP2 experiments. It is a synthetic fixture study, not real-market evidence.

Primary future inputs are the versioned [D01–D10 schema](evidence/A2_1_2_2A_3_3_CP1/derived_extraction_schema.v1.json), the full external derived tables, their compact [derived manifest](evidence/A2_1_2_2A_3_3_CP1/derived_extraction_manifest.v1.json), and the accepted CP2 completion record. Do not treat the compact representative sample as a complete study input. The original segmented evidence remains the point-level authority and is queried selectively through D09 when the tabular summaries are insufficient.

## Candidate CP2 investigation categories

These are research questions for protocol design, not conclusions or commitments to every analysis. Before any CP2 implementation, an architect must authorize the exact scope and the study owner must freeze the selected questions, quantities, comparison population, aggregation level, missingness/status treatment, visualization rules, and validation checks. Preserve negative, undefined, unavailable, and zero evidence separately.

| Category | Questions that could be predeclared | Evidence surfaces | Guardrails |
|---|---|---|---|
| 1. Frozen family descriptions | How do accepted scalar descriptive measurements vary across the 15 already-defined family archetypes, origins, windows and transformations? | D01, D02, D03, D08; D09 series when needed. | Use frozen family labels only. Do not derive new labels from numerical outcomes or imply the fixture describes a market population. |
| 2. Transformation comparison structure | What do C01 matched-support roughness and direction records show for declared pairs, and how do pair-specific results relate to the accepted complete-four-way population? | D04, D07, D08; D09 support operands. | Keep matched support explicit; distinguish roughness from prediction and exact-zero direction evidence from undefined evidence. No preferred transform selection. |
| 3. Training-window sensitivity descriptions | How do C02 full-window metric operands and signed differences vary across the accepted reference/alternate windows? | D05 and its D02 configuration boundaries; D08 summaries. | Preserve full-window semantics; do not reinterpret as paired-coordinate comparisons or rank a “best” window. |
| 4. Common-coordinate comparisons | How do C03 signed-difference summaries vary by declared domain, window pair and transformation under matrix-wide primary support versus pair-specific supplementary support? | D06, D07, D09 point operands and stencils. | Never pool or relabel pair-specific and all-16 supports. Reconcile expected/realized identities, endpoints, stencils, context and numerical agreement first. |
| 5. Source-variant and event-relative evidence | How are scheduled origins and accepted evidence statuses arranged around frozen baseline, missing-D180 and delayed-D249 definitions? | D01, D02, D07, D10; D09 event-relative query. | Distinguish schedule, physical source row, eligible coordinate, evaluation and availability. Event annotations are fixed definitions; do not infer causation or add outcome-derived event labels. |
| 6. Eligibility, population and coverage | Which predeclared populations are expected, realized, excluded or unavailable, and how do those counts relate to each comparison role? | D02, D07 membership and coverage, D08 denominators. | Eligibility is not execution success; exclusions and failures are not interchangeable. Do not silently drop origins to improve a result. |
| 7. Aggregate and origin-level traceability | Can each accepted summary be traced to its declared metric/population/configuration and ordered contributing origin records? | D08, D08A, D07 and selected D03–D06 rows. | Production aggregate values remain authoritative; do not substitute a newly recomputed average. Any separate derived calculation must be explicitly versioned and reconciled. |
| 8. Signal, derivative and local-context displays | Which bounded displays best expose the original fitting series, warm-up, transformed levels, residuals, differences, mappings, stencils and local transformation context for a declared example? | D09 and accepted segmented bundles. | Use selective bounded reads; preserve exact binary64/decimal evidence and coordinate domains. Visualization must not imply unsupported continuity, availability or forecast meaning. |

## Proposed analysis workflow for an authorized CP2

1. Select one or more questions above and state whether each is descriptive, an integrity audit, or a separately authorized inferential question. CP1 authorizes only preparation, not inferential testing.
2. Freeze the exact input extraction identity, accepted source/variant inventory, metric IDs, comparison family, support role, population, coordinate domain, origin/event selection, and required output shape before viewing outcome summaries.
3. Declare the unit of analysis and how repeated origins within a fixture are presented. Keep all 15 families and all three variants available unless a protocol gives a prospective, evidence-independent reason for a narrower view.
4. Declare status and denominator handling before calculations: `Defined`, `Undefined`, `Unavailable`, eligibility, execution state, zero, exclusions and failure must remain distinct. Report scheduled and realized coverage alongside any described value.
5. For comparisons, preserve C01 matched support, C02 full-window operands, and C03 common coordinates as separate objects. Preserve C03 pair-specific supplementary and all-16 matrix-wide primary roles separately. Validate support identities/counts and D09 point operands where required.
6. Produce reproducible tables/visualizations whose axes state units, session/eligible coordinates, population and support role. Keep annotations sourced from D10 visibly separate from measured results. Record extraction and query identities with outputs.
7. Retain all declared outcomes and limitations. Do not make significance, superiority, selection, causal, real-market, trading, or prediction claims unless a later separately approved protocol and evidence base explicitly authorizes them.

## Integrity and interpretation safeguards

- **Coordinate domains:** scheduled session ordinals, physical CSV rows, eligible-observation coordinates, fitting coordinates, evaluation coordinates, and availability timestamps are distinct. Do not join by coincidental integer equality.
- **Support domains:** full-window observations are not common-coordinate operands. Pair-specific support is not the matrix-wide primary population. Expected and realized identities/counts must agree with the selected role.
- **Lifecycle and values:** eligible does not mean executed; successful does not mean every metric is defined. A defined zero is not null, undefined or unavailable. Never coerce missing statuses to zero.
- **Identity and agreement:** exact source/manifest/support identity is distinct from numerical tolerance agreement. Do not weaken identities to make values appear comparable.
- **Provenance:** accepted production observations and aggregate results remain unchanged. D10 annotations come only from the frozen fixture definitions and are not production scientific outputs.
- **Scope:** no numerical rerun, production algorithm or identity-schema change, TensorSpace change, real-market data, prediction, preferred-window/transform selection, external service, database, or UI is authorized by this plan.

## Readiness and open limitations

CP1 extraction reconciles all accepted counts and binds every output to its accepted input inventory. Full extraction identity is `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`; see the [CP1 extraction report](A2_1_2_2A_3_3_CP1_EVIDENCE_EXTRACTION.md) and committed [report summary](evidence/A2_1_2_2A_3_3_CP1/extraction_report_summary.v1.json).

No independently verified backup of the accepted local artifact root was available, and no separate-device copy was made. This is a material retention limitation that requires product-owner disposition before migration or cleanup; the derived data are not a backup. The full derived datasets also remain outside Git at the configured output location. Observed extraction memory/time are not guarantees. These limitations must accompany any CP2 review package.

**Transition:** submit this plan and the extraction implementation for architectural review. Do not begin CP2 implementation until separately authorized; do not merge CP1 into `main` before review closure.