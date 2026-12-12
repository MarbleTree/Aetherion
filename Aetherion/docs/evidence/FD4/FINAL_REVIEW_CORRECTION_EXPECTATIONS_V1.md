# Aetherion FD4 — Final-Review Correction Expectations V1

- **Version:** 1.
- **Status:** Frozen before derivation of corrected evidence.
- **Purpose:** Close final-review items F1–F5 using only already measured FD4 evidence. This is a bounded evidence-verification and descriptive-refinement step, not a new experiment or scientific milestone.
- **Reviewed source revision:** `8b82b638555e257b8bef7e5d32e5dc605cd72697`.
- **Preserved primary source package:** `Aetherion/research/fd4/results-r1/`, identity `aetherion.a2.fd4.mixed-irregular-signal-analysis.v1:a3d8d5cb622612c831e856e5a2ffad3abb558143abaf0fed1d8cb07ac4343d6c`, manifest SHA-256 `885d2a82c8fac226ce6a5d189a4926eed3417a0db943dbf9541d4b1c367ab76c`.
- **Preserved long-period source package:** `Aetherion/research/fd4/results-long-period-r1/`, identity `aetherion.a2.fd4.long-period-supplement.v1:5e8ec4db95494c1c5ed96025369550c0372a6c8badb32372c6b523790547bb97`, manifest SHA-256 `d501422b5ba266645f27516dedaccea3296b5db512ad50cfbe8e18c3c675ee6a`.
- **Frozen source protocols:** Primary expectations revision `d3b1e8bdb8b129a7ab55130b6a1af2efc5325506`, blob `eda30b1b5a426d77a849ddeb3d1eeef07892eb09`; long-period supplement revision `4208ae86e9367d3649a7dd28fe1f570492f0fb33`, blob `88b8c286af4e85383f77ce8ca46e4d2830ca9405`.

## Scope and preservation

Do not invoke TensorSpace, execute another FFT campaign, add configurations, change the original protocols, or edit either source package. Read the recorded observations, fitted samples, weights, coefficients, and measurements; independently recompute direct references and descriptive fields from those recorded operands. The corrected primary and supplemental packages are separately identified overlays containing byte-identical copies of every source table and unchanged chart except where explicitly revised below. Preserve all original sample, spectrum, fit, measurement, report, and chart artifacts. The combined evidence remains 168 primary and eight supplemental configurations, 1,127 recorded TensorSpace component evaluations.

The accepted FD1–FD3 and CP2.4 evidence, source identities, protocol blobs, historical tolerances, and reports are immutable prerequisites. Do not rank preprocessing methods or imply FD4 acceptance or FD5 authorization.

## F1 — Independent spectral-reference reconciliation

For every recorded series/component/bin, use the stored post-treatment, post-window `weightedValue` samples as the independent DFT operand and the stored verified `windowWeight` sequence for coherent gain. Recompute the direct complex coefficient by the frozen direct-DFT definition. Reconcile all recorded and expected values: direct real and imaginary parts; coefficient-error magnitude; coherent gain; raw one-sided amplitude; coherent-gain-corrected one-sided amplitude; `k/N` frequency; `1/N` resolution; FFT length and bin inventory; DC and even-N Nyquist flags; and raw one-sided Parseval bin energy. Never use a recorded gain as a reference.

Preserve the frozen tolerances: coefficient and additivity checks use `64·2⁻⁵²·N·max(1, Σ|z|)`; frequency coordinates use `4·2⁻⁵²·max(1,k/N)`; verified window weights use absolute `2e-14`; normalization and recorded-value comparisons use the existing V1 `1e-12·max(1,|reference|)` convention. Raw energy is not coherent-gain corrected. The existing actual-N Parseval tolerance remains `64·2⁻⁵²·N·max(1,Σz²)`.

Corrected evidence records one audit row per source spectral row with independently evaluated values, per-field discrepancies/tolerances, FFT length, and DC/Nyquist classification. Digest-rebound incorrect direct coefficients, coefficient errors, or gains must fail verification.

## F2 — Frozen historical detection and refined numerical availability

Preserve the original V1 component metrics and their meanings unchanged, including the historical `detected` rule (`assignedBin` exists and its raw amplitude is greater than zero), frozen local-maximum rule, unmatched-peak definition, and multi-component valley classification. Do not relabel the historical `detected` value as evidence of a qualifying peak.

Add separately identified refined fields:

1. `assignedBinIndex` and assigned-bin frequency: greatest raw one-sided amplitude among positive bins within `1/N` of the physical target, ties to the lower bin.
2. `qualifyingLocalPeakBinIndex`: greatest-amplitude V1 local maximum within `1/N`, ties to the lower bin; local maxima remain strict-left/non-strict-right and exclude DC/Nyquist endpoints.
3. Target and combined coefficient numerical resolution: `resolved` only when the corresponding complex magnitude is strictly greater than the scale-aware threshold `64·2⁻⁵²·N·max(1, Σ|z|)` calculated from that coefficient's own weighted input. Otherwise `unresolved`. This is a numerical availability rule, not an outcome criterion.
4. `detectionStatus`: one of `qualifying_local_peak`, `assigned_bin_without_qualifying_peak`, `no_assigned_bin`, or `no_periodic_target`; this remains descriptive and does not change V1 detection.
5. Multi-component resolution classification: reproduce the V1 local-peak assignment and −3 dB valley rule for two or more targets; use `not_applicable` otherwise.

Do not emit a refined contamination ratio unless the target coefficient is numerically resolved. Use explicit nullable values and a specific availability reason for unresolved target/combined coefficients, missing assigned bins, phase unavailability, and inapplicable measurements. Mathematical acceptance requires correct recomputation and semantics, not a particular detection or resolution result.

## F3 — Complete descriptive reconciliation

For each exact component record, independently reconcile every applicable V1 field: target physical frequency; direct-frequency complex coefficient and amplitude; assigned-bin frequency and frequency error; raw peak amplitude; coherent-gain-corrected amplitude; amplitude error and retention; wrapped phase interference; contamination; positive-frequency component-neighborhood energy; peak separation; resolution and historical detection status; unmatched peak count; unavailable reason; and level-component DC amplitude/energy, non-DC energy, apparent low-frequency peak frequency/amplitude, and remaining contamination. Require exact component-record inventories, including exactly one `no_periodic_target` record for configurations without designated tones.

Recompute the complete local-peak set and each peak's frequency, amplitude, matched-component association, unmatched flag, count, and resolution label. Reject missing, duplicate, or unexpected peak rows. Check all nullable and categorical states. Reconcile reported fit diagnostics and endpoint disturbance retention directly from source samples, fitted projections, window weights, and the frozen disturbance coordinate. Preserve original values; if a source value fails independent reconciliation, report its exact source package/table/key/field and old and recomputed values rather than changing the source artifact.

## F4 — Verifier contracts

The supplemental source-package verifier must enforce the same strength of artifact, table, chart, primary-key, numeric, integer, categorical, nullable, finite-value, report, prerequisite, protocol, and historical Git-object association checks as the primary verifier. Reject duplicate table/chart records before mapping them by path. Retain the exact source-package and report association requirements. Corrected overlays pin the exact base identity and raw manifest digest and contain exact artifact/key inventories.

## F5 — Target preservation and mixed-signal interference

Using only the independently verified complex coefficients, add per-target fields for:

- coherent-gain-corrected one-sided target-component amplitude at the assigned bin;
- target-component amplitude divided by the original designated amplitude;
- coherent-gain-corrected combined-signal amplitude divided by the original designated amplitude (the retained V1 combined-signal measure, identified as such);
- complex non-target contribution `Xcombined[k] − Xtarget[k]` (real, imaginary, and magnitude);
- target and combined coefficient phases and their wrapped difference, only when both coefficients are numerically resolved; and
- separate availability status/reason for each result.

The assigned-bin quantities are distinct from the direct-frequency coefficient/amplitude at the exact physical frequency. The target-component ratio describes the transformed target component at one assigned FFT bin; for off-bin and partial-cycle controls it is not exact recovery of the original physical amplitude. The combined-signal ratio can differ due to complex interference from non-target components. Do not interpret a cleaner spectrum as necessarily a more faithful reconstruction.

Update only charts whose scientific interpretation needs target-versus-combined clarification: the primary A01 smoothing comparison and the A09/A09b long-period comparison. Preserve all other source chart bytes. Update both reports to explain these definitions and results.

## Corrected outputs and verification

Publish primary evidence at `Aetherion/research/fd4/results-r2-corrected/` with report `Aetherion/docs/evidence/FD4/FD4_SCIENTIFIC_REPORT_R2_CORRECTED.md`; publish the long-period evidence at `Aetherion/research/fd4/results-long-period-r2-corrected/` with report `Aetherion/docs/evidence/FD4/FD4_LONG_PERIOD_SUPPLEMENT_R2_CORRECTED.md`. Include source table copies byte-identical to their original packages, `spectral_reference_audit.csv.gz`, `refined_component_metrics.csv.gz`, and `refined_peak_metrics.csv.gz`, with raw and decoded table digests, exact headers and primary keys, finite-number and nullable contracts, exact chart-source records, exact report association, frozen protocol Git blob, exact historical implementation Git objects, and pinned source package identity/manifest/report association.

The primary output contains 168 configurations and 1,079 spectral audit evaluations; the supplemental output contains eight configurations and 48 spectral audit evaluations. Verify both overlays independently and compare every copied source artifact byte-for-byte against the preserved source package. Focused digest-rebound tests cover all newly strengthened fields and refined contracts. No numerical experiment is rerun.