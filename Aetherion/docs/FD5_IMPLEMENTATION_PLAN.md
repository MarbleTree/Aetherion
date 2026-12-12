# Aetherion FD5.0 — Implementation Plan and Approval Gates

**Status: FD5.0 architecture approved in principle; final protocol approval pending.** No numerical or software implementation is authorized. This plan records a candidate sequence only. Every FD5.1–FD5.5 step needs its own explicit authorization after its relevant review and protocol freeze.

## 1. Milestone sequence and stop gates

| Milestone | Proposed scope | Required evidence / gate | Authorization state |
|---|---|---|---|
| **FD5.0 — Architecture and protocol** | Representation domains, selection/reconstruction contracts, metrics, bounded inventory, dependencies, adversarial cases and provenance rules. | Four proposed documents; roadmap/decision/migration entries; consistency and Git-diff checks; reviewed documentation commit. Protocol remains draft until architectural approval and a separate explicit freeze. | Design preparation authorized. No experiment or implementation. |
| **FD5.1 — Mathematical reconstruction controls** | After separate authorization and protocol freeze, validate rectangular-window CS0 full-spectrum reconstruction on the exact G0 18-fixture set using RM1→RT1 and RM2→RT2 only. | Exact 18 configuration/36 method-output subset, direct DFT reference and independent verifier; normalization, conjugate/DC/Nyquist, imaginary residual, Parseval and sample-error gates; exact artifact/report association. Stop for architectural review. | Not authorized. |
| **FD5.2 — Frequency component selection** | After separate authorization, evaluate deterministic CS0–CS4 eligibility, ties, energy accounting, zero-energy and insufficient-component behavior on the approved controls. | Frozen selection definitions and exact inventory; selection verifier independently recomputes keys/order/energy/status; CS4 restricted to synthetic controls. Stop for architectural review. | Not authorized. |
| **FD5.3 — Preprocessing and reconstruction** | After separate authorization, compare `P/S/D/R/W` and RT1–RT4 across approved causal transforms, level/trend removal and tapers; compare RM1/RM2/RM3 only where supported. | Frozen matched support/domain cohorts, warm-up, taper convention, restoration semantics, conditioning policy and no-inverse-windowing rule; independent numeric audits. Stop for architectural review. | Not authorized. |
| **FD5.4 — Dynamic fidelity and endpoints** | After separate authorization, execute approved first/second-difference, turning-point, endpoint, window-length and endpoint-shift comparisons. | Frozen metric/flat/tie/turn-matching rules and support availability; independent metric verifier; no predictive interpretation. Stop for architectural review. | Not authorized. |
| **FD5.5 — Scientific synthesis and final acceptance** | After separate authorization, synthesize all accepted FD5 packages, evidence limits, disagreements and open questions; finalize acceptance candidate. | All package and historical provenance gates; exact source/report associations; complete deviations/negative outcomes; independent final review and explicit architectural acceptance. | Not authorized. |

No gate is inherited merely because the previous milestone passes. Approval of the FD5.0 architecture is not protocol freeze or numerical execution authority.

## 2. Bounded execution inventory and scope controls

The protocol enumerates 18 mathematical reference definitions (FD1 C01/C02/C03/C05/C06/C07/C08/C09 and FD4 A01/A04a/A04b/A04c/A05/A07/A08/A09/A09b/A10), A02 for matched detrending, and accepted FD4 windows L10–L13. Its F6/F7-reconciled inventory is **122 unique configurations, 71 forward spectrum evaluations, 122 selector results, 262 method outputs** (RT1=99, RT2=139, RT3=24), and **262 RT4 records** (225 available, 24 unavailable, 13 not applicable). The exact identities are listed in the protocol; these are proposed counts, not executed evidence.

The only accepted observation-derived fixture windows proposed are L10–L13 with actual eligible coordinates and warm-up. No new fixture file, synthetic artifact, market input, or source sample is to be created during FD5.0. Any future fixture load must be read-only and independently verify accepted source row, date, availability, checksum, accepted identity, and warm-up association before inclusion.

The design intentionally avoids multiplying every input by every transform, preprocessing choice, taper, selector, and reconstruction method. Each group answers a bounded contrast: exact reconstruction, window effect, matched trend/level restoration, causal smoothing, accepted-fixture demonstration, selector behavior, taper-guided RM3 frequency refitting, selected-component smoothing, or endpoint shift. No post-outcome expansion is allowed; an added cell requires a protocol amendment, new freeze, and authorization.

## 3. Implementation and evidence responsibilities (future only)

### FD5.1: mathematical controls

- Implement or adapt only a research-runner direct complex DFT/IDFT reference, independently validated from TensorSpace coefficients. It must not be presented as a TensorSpace API or production implementation.
- Reuse the unchanged public `SpectralEstimator` for forward FFT output and verify its one-sided complex coefficients against a direct reference.
- Establish `N`, odd/even endpoint rules, complex scaling, inverse `1/N`, conjugate reconstruction, real-valued residuals, and Parseval using known controls.
- Keep full-spectrum CS0 separate from selected approximations. Include output-specific statuses and immutable raw input references.
- Stop if the public estimator's conventions or the accepted source association do not match the predeclared contract; do not silently substitute another FFT implementation.

### FD5.2: component selection

- Implement selectors only after CS0 reconstruction controls pass and selection contracts are frozen.
- Independently recompute sorted candidate groups, tie order, conjugate closure, endpoint policy, selected-energy denominator and zero/insufficient status.
- Keep direct frequencies separate from FFT bins. CS4 is available only for fixture-declared synthetic truth. No selector may use reconstruction error, future samples, or later metric outcomes to change selection.
- Preserve all unselected components and rejected reasons; no automatic method choice or tuning loop.

### FD5.3: representations and reconstruction

- Preserve all `P/S/D/R/w/W/X` values separately and verify `S=D+R`, `W=wR`, plus inverse outputs.
- RM1 compares to `W`; RM2 compares to `R`; RM3 fits the untapered `R` on matched support; RT3 restores `D` once. RT4 is valid only on compatible common support and is not an inverse-smoothing claim.
- Do not divide by zero/near-zero taper coefficients. No pointwise inverse tapering or silent endpoint drop.
- RM3 uses existing `HarmonicRegressor` only for distinct interior frequencies and reports its intercept, rank, singular values/condition diagnostics and fit status. Nyquist fit is unsupported; the FFT reconstruction path remains available.
- If scientific needs require public inverse FFT/full-spectrum/endpoint-regression capabilities, stop and prepare a separate TensorSpace architectural dependency proposal rather than implementing a duplicate production algorithm in Aetherion.

### FD5.4: dynamics and sensitivity

- Compute first/second differences, direction status/confusion, turning-point matches, endpoint value/slope and sensitivity only on frozen support.
- Retain flat/undefined/unmatched statuses and denominators. Window-length comparisons identify nested support; shifted endpoints retain absolute and local coordinate maps.
- No inference, significance, or transfer from synthetic controls to market data.

### FD5.5: synthesis

- Preserve source and package candidates; create corrected overlays only if a predeclared discrepancy requires one, never rewriting accepted bytes.
- Separate mandatory numerical correctness from descriptive outcomes and from any quality comparison. Report null/error statuses and failures.
- Verify exact package identity, raw manifest digest, all artifact and table hashes/lengths, exact report-copy path/bytes, source fixture pins and historical implementation Git objects. Package-only mode must not claim historical prerequisites were freshly rerun. Accepted-complete mode checks the approved exact report associations.
- Confirm preservation by byte/digest comparison and explicit Git path inventory; maintain original and correction packages in separate paths. No evidence identity is reused for different content.

## 4. FD5.1 proposed freeze-candidate boundary (not frozen)

This is the exact proposed mathematical-control subset, not execution authority. FD5.1 requires final architectural approval, a committed/frozen protocol candidate, and separate explicit authorization. It is intentionally limited to the 18 existing G0 canonical keys: `AC/G0/{C01,C02,C03,C05,C06,C07,C08,C09,A01,A04a,A04b,A04c,A05,A07,A08,A09,A09b,A10}/CS0`. Each is Identity, `D=0`, rectangular, native support, and CS0. It has **18 configurations, 18 forward spectrum evaluations, 18 CS0 selector results, 36 method outputs** (RM1→RT1 and RM2→RT2 for each), and 36 available derived RT4 comparisons. No G2, G3–G9 or accepted observation-derived L10–L13 cohort is part of FD5.1.

| FD5.1 artifact | Exact proposed scope |
|---|---|
| `study_configurations.csv.gz` | 18 G0 CS0 configuration rows, in the exact canonical-key order above. |
| `representation_samples.csv.gz` | Six separate `P/S/D/R/w/W` rows per observation; aggregate 1,023 observations × 6 = 6,138 rows. Preserve units and support per representation. |
| `spectral_coefficients.csv.gz` | Full signed complex spectrum, `N` bins per fixture; `ΣN=1,023` rows, independently reconciled against the unchanged estimator's one-sided output wherever defined. |
| `selection_components.csv.gz` | One CS0 real-signal component-group row per nonnegative-frequency group; `Σ(floor(N/2)+1)=529` rows, including zero-valued groups and defined DC/Nyquist singleton rules. |
| `reconstruction_samples.csv.gz` | 36 method branches × their fixture support; `2×ΣN=2,046` rows. RT1 compares only to W, RT2 only to R. |
| `metric_results.csv.gz` | MAE/RMSE/MaxAbsError for each of the 36 matched reconstruction outputs; exactly 108 rows. |
| `fixture_provenance.csv.gz` | 18 analytic-definition/source-reference rows; no generated fixture file or new source sample. |
| `numeric_validation.csv.gz` | Keyed mandatory numerical checks listed below; exact check IDs and counts are pinned in the frozen expectations. |
| `analysis_manifest.v1.json` | Binds FD5.1 frozen expectations, exact 18/36 inventory, accepted evidence pins, source/package/implementation provenance, table digests/counts, and report bytes. Candidate package/report locations are `Aetherion/research/fd5/results-fd5-1-r1/` and `Aetherion/docs/evidence/FD5/FD5_1_SCIENTIFIC_REPORT_R1.md`. |

FD5.1 mandatory checks: direct forward DFT coefficients and public-estimator one-sided coefficients reconcile within the frozen operand-scale tolerance; inverse normalization is exactly `1/N`; conjugate symmetry and real-valued inverse residuals pass; DC is counted once; odd `N` has no Nyquist and even `N` counts Nyquist once; Parseval/energy reconciles; all six representation identities and full-spectrum RT1/RT2 sample values reconcile; repeat execution is deterministic; all 36 outputs have exact matched support and units. Existing CS0 is the only selector. No amplitude/phase selection assessment, Top-K/CS2/CS3/CS4 tuning, taper comparison, detrending, smoothing, RM3/harmonic fit, dynamic/turning-point/end-point sensitivity, or forecasting is in FD5.1. These remain later milestones. `fit_diagnostics.csv.gz` is not emitted; the SVG inventory is explicitly empty for this mathematical-control package.

## 5. FD5.0-R1/R2 review refinement record

- **F1 — method/output matrix:** The G0–G9 matrix assigns RT targets, separates the 122 configuration rows from 262 method outputs, pins RT1/RT2/RT3 totals, gives RT4 status totals, and records not-emitted combinations. Tapered-domain values remain confined to RT1.
- **F2 — matched A02 baseline:** G2 includes the A02 no-removal CS0 control and matched mean/linear variants; support, selector, frequency lists and RM1/RM2/RM3 outputs align. The no-removal case includes explicit `D=0` RT3 branches.
- **F3 — CS4 coverage:** Requests, exactly representable bins, selected IDs, unrepresented off-bin IDs and coverage status are recorded. C03/C07 are complete, A01/A04a partial, C09 unavailable; no nearest-bin snapping.
- **F4 — taper-guided RM3:** Rectangular and periodic-Hann CS1 K=1/K=2 discovery feeds fits on identical untapered residuals; known-frequency references and provenance remain distinct from selected frequency sources.
- **F5 — selected-component smoothing:** A01/A09 compare Identity and trailing MA-2/3/5 on matched support and settings. Causal warm-up is fixed by formula; transformed-domain errors and original-domain discrepancies are separate and do not imply forecasting or method superiority.
- **F6 — canonical configuration identity:** Independently enumerated every G0–G9 canonical key. Four G6 CS1 configurations alias exact G5 keys; G6 adds only four new direct-known configs. The resulting total is 122 configurations, 71 spectra, and 122 selector results.
- **F7 — matched RT3 baselines:** Added six RM2/RM3→RT3 outputs on the existing no-removal C07/A09/A10 keys. They are distinct `D=0` RT3 target records and increase method outputs to 262 (RT1=99, RT2=139, RT3=24); RT4 is 225 available, 24 unavailable, 13 not applicable.
- **Turning-point objective:** Maximize valid match cardinality, then minimize total absolute displacement, then apply deterministic lexicographic tie-break, with maximum displacement one observation inclusive.
- **Proposed evidence contract:** Schema ID `aetherion.a2.fd5.reconstruction-study.v1`, version 1; exact artifact names, keys, provenance, null/status and verifier requirements are specified consistently in the architecture, protocol and metric contracts. The protocol is still draft, not frozen.

F1–F7 refinements are included in this final reconciliation candidate; final protocol approval is still pending. No FD5.1 execution, fixture generation, implementation, experiment, or TensorSpace change is authorized.

## 6. Prerequisite and preservation matrix

| Prerequisite | Allowed use in FD5 work | Preservation requirement |
|---|---|---|
| CP2.4 accepted synthesis and frequency-domain proposal | Source analytical response, family definitions, source-to-fixture associations and previously recorded constraints. | Verify accepted identity/manifest/report association; no new CP2.4 synthesis or reinterpretation. |
| FD1 accepted mathematical controls | Forward/inverse normalization, full-complex direct-reference conventions, exact C controls and direct-IDFT limitation. | Keep packages/reports/protocol/fixtures unchanged; treat prior verification as recorded unless a later gate explicitly requires accepted-complete verification. |
| FD2 accepted smoothing/spectral preservation | Trailing MA-2/3/5 formulas, root/signed-response controls, source fixture warm-up and matched support precedent. | Preserve source/corrected packages, exact report copies, identities and manifests. |
| FD3 accepted finite-window/leakage controls and supplement | Taper, window-length, endpoint/origin and zero-padding boundaries. | Keep original and corrected packages, source coefficients and supplemental control unchanged. |
| FD4 accepted corrected primary and long-period supplement | Mixed/irregular/impulse/partial-cycle analytical definitions; source fixture windows L10–L13; target-vs-combined and trend-loss limitations. | Preserve original R1, corrected overlays and exact accepted reports/manifests/source tables/historical provenance; no retroactive addition of reconstruction results. |
| TensorSpace current public API | Reuse unchanged spectral estimator, windows, preprocessing and eligible harmonic refit. | Record exact package/source revision; no source, public API, package or test edits in FD5.0. |

An accepted package pin and a fresh prerequisite execution are different facts. A verifier must say which occurred. Do not claim accepted-complete prerequisite reruns merely because package manifests are present.

## 7. Acceptance gates for the FD5.0 documentation candidate

All must pass before commit/push:

1. Exactly the four requested FD5 documents exist under `Aetherion/docs/` and are marked proposed/draft/pending review.
2. A2 roadmap, decision log and migration log record FD5.0 design-review pending, its limitations, and the stop-before-FD5.1 condition.
3. No accepted evidence package, report, protocol, fixture, manifest, historical report, source or TensorSpace file is changed.
4. No experiment or fixture-generation command is run, no numerical output is written, and no numerical implementation is introduced.
5. The proposed inventory is internally consistent: case definitions, support, counts, configuration groups and method applicability reconcile; contradictions block freeze.
6. Cross-document equations agree on units, coordinate origin, transform order, normalized DFT, conjugate pairs, `D/R/W` support, taper/domain distinctions, DC/Nyquist, and status behavior.
7. Proposed metric formulas and null/status rules agree with every RT/RM/CS contract.
8. The TensorSpace capability assessment matches inspected public APIs; no API dependency is misrepresented as existing.
9. Git diff is documentation-only, expected file inventory only, no unrelated user changes; exact `git diff --check` passes.
10. Commit is created on the authorized branch and pushed to `origin` only after confirming remote `main`/tracking state has not advanced unexpectedly. Do not force-push or rewrite history. If the remote advanced, stop and reconcile safely rather than overwrite.

## 8. Open architectural questions

1. Is the reconciled 122-configuration, 71-spectrum, 122-selector, 262-method-output inventory approved for protocol freeze?
2. Are FD1 Cxx and FD4 Axx mathematical definitions sufficient as reusable fixtures, or must later execution consume only accepted serialized rows to avoid regeneration?
3. Are L10–L13 accepted source mappings suitable for a reconstruction cohort with `N=32` and MA-5 warm-up, given source-availability and historical provenance constraints?
4. Is the numerical coefficient threshold `64 ε N max(1,Σ|x|)` suitable for candidate eligibility, separate from significance? Should selection use a different numerical-availability rule?
5. Are CS2 default band `0<f≤2/N`, CS3 targets 0.90/0.99, CS1 K=1/2, and maximum-cardinality-first turning-point matching with one-observation inclusive tolerance approved as fixed controls?
6. Is RM3's always-present intercept and unsupported Nyquist acceptable for this research boundary, or should a separate TensorSpace proposal cover configurable intercept/Nyquist terms?
7. Should RT4 for smoothed signals remain a discrepancy-only metric, and which original-versus-transformed comparisons are scientifically meaningful on shared support?
8. Should RT3/OLS fit trend use the current centered-support projection only, or are more explicit level-plus-slope removal semantics required?
9. Are machine-precision references sufficient for all numerical gates, while reconstruction/dynamic fidelity remains descriptive rather than enforcing one global threshold?
10. Which FD5.x milestones may reuse already accepted spectrum rows as read-only operands, and what exact proof is required before skipping fresh TensorSpace execution?
11. Should the proposed FD5 study identity namespace, report/package association and artifact schema be approved before FD5.1 freeze?
12. Should a future TensorSpace dependency proposal be opened only if later acceptance gates demonstrate a concrete reusable gap, or should RM3 endpoint support be resolved before FD5.2?

## 9. Completion boundary

FD5.0 is complete only as a reviewable documentation candidate. After its commit/push, report the commit SHA, changed documents, unresolved decisions, TensorSpace dependency assessment, and proposed next milestone. Then stop. Do not start FD5.1, freeze the protocol, generate fixtures, run experiments, modify TensorSpace, or continue without architectural approval and explicit authorization.
