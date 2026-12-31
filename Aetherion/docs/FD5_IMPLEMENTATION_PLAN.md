# Aetherion FD5.0 — Implementation Plan and Approval Gates

**Status: FD5.0–FD5.2 are architecturally accepted; FD5.3 implementation is complete with verification deferred; FD5.4 implementation is closed; FD5.5-A implementation closure is approved at `b8787e045acaddf0b2fd5a18a54bfa545ad1ee6c`; FD5.5-B implementation is delivered on `draft/FD5.5` and stops for architectural review.** FD5.2 was accepted at `5217f667e1e72e699b811b86606731aca7447c6a`. Formal scientific acceptance and FD5.5-C remain deferred.

## 1. Milestone sequence and stop gates

| Milestone | Proposed scope | Required evidence / gate | Authorization state |
|---|---|---|---|
| **FD5.0 — Architecture and protocol** | Representation domains, selection/reconstruction contracts, metrics, bounded inventory, dependencies, adversarial cases and provenance rules. | Accepted R2 design documents; the broad FD5 protocol remains a design reference. FD5.1 has its own separately frozen protocol. | Accepted at `952d8074`. |
| **FD5.1 — Mathematical reconstruction controls** | Validate rectangular-window CS0 full-spectrum reconstruction on the exact G0 18-fixture set using RM1→RT1 and RM2→RT2 only. | Exact 18 configuration/36 method-output subset, direct DFT reference and independent verifier; normalization, conjugate/DC/Nyquist, imaginary residual, Parseval and sample-error gates; exact artifact/report association. Stop for architectural review. | Authorized only as specified by `FD5_1_FROZEN_PROTOCOL.md`. |
| **FD5.2 — Frequency component selection** | Evaluate deterministic CS1–CS4 eligibility, ties, energy accounting, zero-energy and insufficient-component behavior on the approved controls; reuse accepted CS0. | Frozen protocol `FD5_2_FROZEN_PROTOCOL.md`; exact 35 configurations and seven accepted source references; independent selection/reconstruction verifier; review and acceptance anchors. Stop for external digest confirmation. | Architecturally accepted at `5217f667`; final acceptance anchor issued. |
| **FD5.3 — Preprocessing and reconstruction** | Compare `P/S/D/R/W` and RT1–RT4 across approved causal transforms, level/trend removal and tapers; compare RM1/RM2/RM3 only where supported. | Frozen protocol `FD5_3_FROZEN_PROTOCOL.md`; exact 67 new configurations, 51 fresh spectra, 67 selector results, 153 outputs, 41 T2.6 fit attempts; package/assembly identity pins and independent verifier. | Functional implementation complete at `2d9d38dbf707ecfd721c5da2bbbb9d15371d18e6`; formal verification, campaign, package checks and acceptance remain deferred. |
| **FD5.4 — Dynamic fidelity and endpoints** | Implement reusable first/second differences, turning-point detection/matching, endpoint measures, G7 shifted support, and bounded overlap-aware window comparisons. | Existing frozen metric contracts; exact support/domain/status handling; focused deterministic tests; no new acceptance infrastructure or predictive interpretation. Stop for architectural review. | Implementation closed at `d54d9994fa293285837eda15fd010603d272fad6` on `draft/FD5.4`; F1–F3 corrections are recorded in the R1 closure note and the focused dynamic-metric tests were reported passing 19/19. Formal scientific acceptance remains deferred. |
| **FD5.5 original scientific acceptance milestone (deferred)** | Preserve the original scope: synthesize scientific evidence, limitations, disagreements and open questions; prepare and review an acceptance candidate. | All historical package/provenance gates, exact source/report associations, deviations/negative outcomes, independent review, and explicit architectural acceptance. | Deferred stabilization work; requirements and historical contracts are not removed or reinterpreted. |

No gate is inherited merely because the previous milestone passes. FD5.0 acceptance alone is not blanket authority for later FD5 milestones; FD5.1 is separately authorized only by its frozen protocol.

### Revised FD5.5 implementation milestones

- **FD5.5 — Practical Scientific Integration and Visualization.** This revised implementation direction is distinct from, and does not replace, the deferred original scientific acceptance milestone above.
- **FD5.5-A — Integrated Scientific Analysis Engine:** implementation closure approved at `b8787e045acaddf0b2fd5a18a54bfa545ad1ee6c`; F1–F2 semantics and the R1 local test-execution blocker are recorded in `FD5_5_IMPLEMENTATION_PLAN.md`.
- **FD5.5-B — Scientific Visualization:** implemented on `draft/FD5.5` using the existing ScottPlot layer, the structured Analysis results, and the `scientific` CLI; focused tests and direct CLI runtime limitation are recorded in `FD5_5_IMPLEMENTATION_PLAN.md`. Stop for architectural review.
- **FD5.5-C — Practical Market Data Exploration:** deferred; not authorized by FD5.5-B.

## 2. Bounded execution inventory and scope controls

The protocol enumerates 18 mathematical reference definitions (FD1 C01/C02/C03/C05/C06/C07/C08/C09 and FD4 A01/A04a/A04b/A04c/A05/A07/A08/A09/A09b/A10), A02 for matched detrending, and accepted FD4 windows L10–L13. Its F6/F7-reconciled inventory is **122 unique configurations, 71 forward spectrum evaluations, 122 selector results, 262 method outputs** (RT1=99, RT2=139, RT3=24), and **262 RT4 records** (225 available, 24 unavailable, 13 not applicable). The exact identities are listed in the protocol; these are proposed counts, not executed evidence.

The only accepted observation-derived fixture windows proposed are L10–L13 with actual eligible coordinates and warm-up. No new fixture file, synthetic artifact, market input, or source sample is to be created during FD5.0. Any future fixture load must be read-only and independently verify accepted source row, date, availability, checksum, accepted identity, and warm-up association before inclusion.

The design intentionally avoids multiplying every input by every transform, preprocessing choice, taper, selector, and reconstruction method. Each group answers a bounded contrast: exact reconstruction, window effect, matched trend/level restoration, causal smoothing, accepted-fixture demonstration, selector behavior, taper-guided RM3 frequency refitting, selected-component smoothing, or endpoint shift. No post-outcome expansion is allowed; an added cell requires a protocol amendment, new freeze, and authorization.

## 3. Implementation and evidence responsibilities

### FD5.1: mathematical controls

- The committed research runner implements direct complex DFT/IDFT references, independently verified against TensorSpace-derived coefficients. The inverse remains research-only and is not a TensorSpace or production API.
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

- Compute first/second differences, direction status/confusion, turning-point matches, endpoint value/slope and sensitivity only on exact matched support. Do not fabricate the first difference at sample zero or second difference at samples zero and one.
- Reuse existing reconstruction outputs and keep RT1/RT2/RT3 target-domain fidelity separate from RT4 original-domain discrepancy. Do not rerun spectra or harmonic fits for these metrics.
- Retain flat/undefined/unmatched statuses and denominators. Window-length comparisons identify nested/overlapping support; shifted endpoints retain absolute observation and local sample coordinate maps.
- G7 adds only A09 shifted supports 1–64 for rectangular and periodic Hann, CS0; preserve the existing RM1→RT1 / RM2→RT2 / RM1→RT1 three-output matrix.
- No inference, significance, or transfer from synthetic controls to market data.

### FD5.5: synthesis

- Preserve source and package candidates; create corrected overlays only if a predeclared discrepancy requires one, never rewriting accepted bytes.
- Separate mandatory numerical correctness from descriptive outcomes and from any quality comparison. Report null/error statuses and failures.
- **Observation O1:** Use matched fixture-level comparisons and report paired per-fixture outcomes; do not infer selector rankings from aggregate absolute reconstruction-error summaries. This records a future synthesis consideration only and does not authorize FD5.5.
- Verify exact package identity, raw manifest digest, all artifact and table hashes/lengths, exact report-copy path/bytes, source fixture pins and historical implementation Git objects. Package-only mode must not claim historical prerequisites were freshly rerun. Accepted-complete mode checks the approved exact report associations.
- Confirm preservation by byte/digest comparison and explicit Git path inventory; maintain original and correction packages in separate paths. No evidence identity is reused for different content.

## 4. FD5.1 frozen protocol boundary

The exact frozen mathematical-control subset is recorded in `FD5_1_FROZEN_PROTOCOL.md`, which is authoritative for implementation and execution. It is limited to the 18 existing G0 canonical keys: `AC/G0/{C01,C02,C03,C05,C06,C07,C08,C09,A01,A04a,A04b,A04c,A05,A07,A08,A09,A09b,A10}/CS0`. Each is Identity, `D=0`, rectangular, native support, and CS0. It has **18 configurations, 18 forward spectrum evaluations, 18 CS0 selector results, 36 method outputs** (RM1→RT1 and RM2→RT2 for each), and 36 available derived RT4 comparisons. No G2, G3–G9 or accepted observation-derived L10–L13 cohort is part of FD5.1.

| FD5.1 artifact | Exact proposed scope |
|---|---|
| `study_configurations.csv.gz` | 18 G0 CS0 configuration rows, in the exact canonical-key order above. |
| `representation_samples.csv.gz` | Six separate `P/S/D/R/w/W` rows per observation; aggregate 1,023 observations × 6 = 6,138 rows. Preserve units and support per representation. |
| `spectral_coefficients.csv.gz` | Full signed complex spectrum, `N` bins per fixture; `ΣN=1,023` rows, independently reconciled against the unchanged estimator's one-sided output wherever defined. |
| `selection_components.csv.gz` | One CS0 real-signal component-group row per nonnegative-frequency group; `Σ(floor(N/2)+1)=529` rows, including zero-valued groups and defined DC/Nyquist singleton rules. |
| `reconstruction_samples.csv.gz` | 36 method branches × their fixture support; `2×ΣN=2,046` rows. RT1 compares only to W, RT2 only to R. |
| `metric_results.csv.gz` | MAE/RMSE/MaxAbsError for each of the 36 matched reconstruction outputs; exactly 108 rows. |
| `fixture_provenance.csv.gz` | 18 analytic-definition/source-reference rows; no generated fixture file or new source sample. |
| `numeric_validation.csv.gz` | Exactly 469 keyed mandatory checks, as frozen in `FD5_1_FROZEN_PROTOCOL.md`. |
| `rt4_availability.csv.gz` | 36 explicit RT4 status/support records; separate from metric rows. |
| `analysis_manifest.v1.json` | Binds FD5.1 frozen expectations, exact 18/36 inventory, accepted evidence pins, source/package/implementation provenance, table digests/counts, and report bytes. Candidate package/report locations are `Aetherion/research/fd5/results-fd5-1-r1/` and `Aetherion/docs/evidence/FD5/FD5_1_SCIENTIFIC_REPORT_R1.md`. |

FD5.1 mandatory checks, exact statuses, and artifact schemas are defined by the frozen protocol. Existing CS0 is the only selector. No amplitude/phase selection assessment, Top-K/CS2/CS3/CS4 tuning, taper comparison, detrending, smoothing, RM3/harmonic fit, dynamic/turning-point/end-point sensitivity, or forecasting is in FD5.1. These remain later milestones. `fit_diagnostics.csv.gz` and SVG charts are not emitted.

## 5. FD5.0-R1/R2 review refinement record

- **F1 — method/output matrix:** The G0–G9 matrix assigns RT targets, separates the 122 configuration rows from 262 method outputs, pins RT1/RT2/RT3 totals, gives RT4 status totals, and records not-emitted combinations. Tapered-domain values remain confined to RT1.
- **F2 — matched A02 baseline:** G2 includes the A02 no-removal CS0 control and matched mean/linear variants; support, selector, frequency lists and RM1/RM2/RM3 outputs align. The no-removal case includes explicit `D=0` RT3 branches.
- **F3 — CS4 coverage:** Requests, exactly representable bins, selected IDs, unrepresented off-bin IDs and coverage status are recorded. C03/C07 are complete, A01/A04a partial, C09 unavailable; no nearest-bin snapping.
- **F4 — taper-guided RM3:** Rectangular and periodic-Hann CS1 K=1/K=2 discovery feeds fits on identical untapered residuals; known-frequency references and provenance remain distinct from selected frequency sources.
- **F5 — selected-component smoothing:** A01/A09 compare Identity and trailing MA-2/3/5 on matched support and settings. Causal warm-up is fixed by formula; transformed-domain errors and original-domain discrepancies are separate and do not imply forecasting or method superiority.
- **F6 — canonical configuration identity:** Independently enumerated every G0–G9 canonical key. Four G6 CS1 configurations alias exact G5 keys; G6 adds only four new direct-known configs. The resulting total is 122 configurations, 71 spectra, and 122 selector results.
- **F7 — matched RT3 baselines:** Added six RM2/RM3→RT3 outputs on the existing no-removal C07/A09/A10 keys. They are distinct `D=0` RT3 target records and increase method outputs to 262 (RT1=99, RT2=139, RT3=24); RT4 is 225 available, 24 unavailable, 13 not applicable.
- **Turning-point objective:** Maximize valid match cardinality, then minimize total absolute displacement, then apply deterministic lexicographic tie-break, with maximum displacement one observation inclusive.
- **Evidence contract:** The broad FD5.0 study remains a later-stage design reference. FD5.1's exact schemas, identities, provenance, null/status rules and verifier requirements are frozen in `FD5_1_FROZEN_PROTOCOL.md`.

F1–F7 are closed in accepted FD5.0 R2. FD5.1 implementation and execution are authorized after the frozen-protocol commit; no FD5.2+ execution or TensorSpace change is authorized.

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

## 7. Completed FD5.0 documentation acceptance gates

This checklist is retained as the historical FD5.0 gate; FD5.0 was accepted at `952d8074fb242c69c5c96a13695f1846685045a9`.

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

## 8. Historical pre-R2 architectural questions

The R2 decision record closed F1–F7 at the design level. FD5.1-specific definitions and authorized scope are frozen in `FD5_1_FROZEN_PROTOCOL.md`; questions for FD5.2–FD5.5 remain outside the present authorization.

## 9. Completion boundary

FD5.0 and FD5.1 are accepted and complete. FD5.2 has a separately frozen protocol and completed R1 review candidate; its acceptance remains pending architectural review. Commit and push the candidate, report all requested identities/results/limitations, and stop. Do not create an accepted FD5.2 anchor, merge it into main, begin FD5.3+, or alter TensorSpace.

## 10. FD5.1 R1 review-candidate execution record

- **Implementation:** Commit `ef6de39e8b6c2e72439af257f5f066734ac2f307` adds the isolated runner, independent verifier, and focused adversarial tests. The verifier has no project dependency on the runner; accepted-complete checks the implementation source against its committed Git objects.
- **Evidence identity:** `aetherion.a2.fd5.reconstruction-study.v1:421604c6c1c56ea110edda208d8d66b46bbb744d3f514643c149464c09f81ce8` (`analysis_manifest.v1.json`, 12,063 bytes). The frozen report copy is `Aetherion/docs/evidence/FD5/FD5_1_SCIENTIFIC_REPORT_R1.md` (2,994 bytes; SHA-256 `c293f8e184ecd1f6c463348e8d9a66b2c755496f12c8069df5c98760718b0620`).
- **Reconciled results:** 18 configurations, fresh forward evaluations and selector results; 36 outputs (RT1=18, RT2=18, RT3=0); 36 available RT4 records; 6,138 representation, 1,023 signed-spectrum, 529 selection, 2,046 reconstruction, 108 metric, 18 provenance, and 469 validation rows. All 469 mandatory checks passed.
- **Verification and boundary:** Independent package-only and accepted-complete verification passed. Accepted historical evidence/report pins, frozen protocol/source objects, TensorSpace source/package identity, and implementation Git objects were checked; historical FD1–FD4/CP2.4 numerical campaigns were not rerun. Focused Release tests passed 29/29 and the Aetherion Release solution build succeeded with zero warnings/errors. TensorSpace source/API and accepted evidence remain unchanged. No forecasting, market analysis, or FD5.2 work was performed.
- **Disposition:** Review candidate only. Commit/push the final evidence and governance update, then stop for architectural review.

## 11. FD5.1-R2 final evidence verification refinement

- **F1 — external acceptance anchor:** Added `Aetherion/docs/evidence/FD5/FD5_1_R1_REVIEW_ANCHOR.json` with status `review_candidate`. Its independently pinned raw SHA-256 is `86acaa0cf026ca6640d51f2fdaff9a446bf91ded5531b547ba194aff1974066d`. A file-specific `text eol=crlf` rule pins its 700-byte raw representation across checkouts. The closed-schema anchor binds exact package identity, raw manifest SHA-256/byte count, canonical report path/SHA-256/byte count, evidence-generating implementation revision `ef6de39e8b6c2e72439af257f5f066734ac2f307`, and frozen protocol revision `6021981cbab689db1a6b882eaa7ed72067470e78`.
- **Verification modes:** `package-only` checks internal package/artifact bindings without external acceptance. `review-candidate` requires the caller-supplied anchor path plus independently supplied anchor SHA-256 and requires anchor status `review_candidate`. `accepted-complete` requires a separately supplied, independently hash-pinned anchor with status `accepted`, exact package/report/revision bindings, exact repository paths, and historical-source checks. The R1 review anchor must never be treated as final acceptance; no accepted anchor is created by R2.
- **F2 — independent report reconciliation:** The verifier rebuilds the exact UTF-8/LF scientific report from independently parsed evidence tables and recomputed coefficient discrepancy, reconstruction error, imaginary residual, Parseval error, tolerance maxima and output equivalence. Exact byte equality is mandatory. Rebound report-copy metadata cannot legitimize unsupported prose or numerical values.
- **R2 verification:** Adversarial tests reject a modified metric with rebound artifact/manifest hashes under the unchanged external anchor, a mutated anchor with its old external digest, a review anchor used for accepted-complete, and scientifically false report text with rebound report/manifest metadata. R1 evidence package/report/protocol and the R1 implementation revision are unchanged; no candidate package/report was regenerated and no corrected evidence identity was created. The final verifier-test fixture copies the immutable R1 package. During initial test development the fixture briefly invoked the runner to make temporary data; that behavior was removed before final validation.
- **Disposition:** R2 changes verifier/anchor/tests and governance only. The existing R1 numerical package identity and report digest remain `421604c6c1c56ea110edda208d8d66b46bbb744d3f514643c149464c09f81ce8` and `c293f8e184ecd1f6c463348e8d9a66b2c755496f12c8069df5c98760718b0620`. Stop for final architectural acceptance; FD5.2 remains unauthorized.

## 12. FD5.1 final acceptance and F3 provenance gate

- **Historical source contract:** Accepted-complete reads source bytes from Git objects at `ef6de39e8b6c2e72439af257f5f066734ac2f307`; it requires the exact eight-file runner/verifier/test inventory recorded in the A2 decision log and rejects a different source revision or inventory. The original implementation digest was generated from Windows checkout bytes under `core.autocrlf=true`; because the pinned blobs contain LF and the historical FD5 paths have no overriding `.gitattributes` rules, verification expands LF to CRLF before per-file SHA-256. It then rebuilds the unchanged sorted path/NUL/file-digest/LF stream. Result equals the manifest's `f0f11fec48406fa05d94efff1fd99b728449ddd6f7ba061af0f9a59aab34062d`; current verifier edits do not affect it.
- **Accepted anchor:** `Aetherion/docs/evidence/FD5/FD5_1_R1_ACCEPTANCE_ANCHOR.json` independently binds the architecturally authorized R1 package, report, implementation and frozen protocol identities. Raw file bytes are stable CRLF across checkouts: 692 bytes, SHA-256 `2e060a50b19e3fd75320d9fc32b96e8599096e291148924732a78785d997f245`. The original 700-byte review anchor and digest `86acaa0cf026ca6640d51f2fdaff9a446bf91ded5531b547ba194aff1974066d` remain unchanged.
- **Completion evidence:** Release-focused verifier tests pass 39/39. The Release Aetherion solution build succeeds with zero warnings/errors. Direct CLI verification passed package-only (469 mandatory checks), review-candidate (review anchor), and accepted-complete (accepted anchor and historical-source digest). The R1 package manifest (12,063 bytes), report (2,994 bytes), and frozen protocol were not regenerated or modified; no numerical execution occurred.
- **Disposition:** F1–F3 are closed. FD5.1 final acceptance is subject only to confirmation of the external raw anchor pin. FD5.2 and later remain unauthorized.

## 13. FD5.2 R1 frequency-selection review candidate

- **Authorization and freeze:** Starting from accepted main revision `747b3ce77d7caa9133c3998295b668842763a196`, FD5.2 protocol freeze, implementation, numerical execution, evidence generation, verification, and review-candidate push were authorized. Protocol commit `a07cbace8096add2674c94f6d7e04ecea5393a7d` (blob `f1cbc5d42f7c7f75cf0ff3cc092c88be19214832`) precedes all implementation and campaign execution.
- **Implementation identity:** Final implementation revision `67506ded973fa336ac6b132ed185281dde4b05b4` includes CS1–CS4 selectors, research-only inverse, deterministic generator, independent verifier, and adversarial unit controls. No TensorSpace source/API change was made.
- **Evidence identity:** `aetherion.a2.fd5.frequency-component-selection.v1:99194323e975bcb669515bdcf985045a137f95e4f1f75549555be5e2e01881bd`; manifest 18,222 bytes. The report is `Aetherion/docs/evidence/FD5/FD5_2_SCIENTIFIC_REPORT_R1.md`, 7,433 bytes, SHA-256 `8f7cb9b13e0ffe381f6da5413a84b9170cabde173a84c05e9e8bc23b3a87b629`. The external review-candidate anchor is `Aetherion/docs/evidence/FD5/FD5_2_R1_REVIEW_ANCHOR.json`, 709 bytes, SHA-256 `af408ff2f6c2625c730b5c0015dcc2d440efc96a055698225ac7c9ab86ac32d8`; no accepted FD5.2 anchor exists.
- **Reconciled results:** 35 configurations/results; seven reused FD5.1 spectra; zero new TensorSpace FFTs; 70 RM1/RM2 outputs; 70 RT4 records; 296 spectrum, 723 selection, 2,752 reconstruction, 420 metric, eight CS4 coverage, and 1,445 numeric-validation rows. All 1,445 checks passed. Deterministic reproduction, package-only verification, externally pinned review-candidate verification, and FD5.1 accepted-complete verification pass. Focused Release tests pass 15/15; Release solution build succeeds with zero warnings/errors.
- **Disposition and stop:** R1 was pending architectural review at initial submission; this candidate state is superseded by final acceptance in Section 15.

## 14. FD5.2-R2 final numerical-evidence verification (pre-acceptance)

- **F1:** The verifier independently reconstructs all 1,445 mandatory audit rows from the frozen inventory and independently verified evidence operands. It checks every field, including canonical order and exact null/detail semantics; the runner's validation-generation code is not called. Deterministic-reproduction is treated only as reconciliation of the recorded execution result, not a new execution.
- **Adversarial tests:** Eleven modified-table tests rebind both numeric artifact and manifest hashes, then verify package-only rejection of subject, ordering, numeric, status/value, unit, null, and detail tampering. All eleven controls and the unchanged original R1 package verification pass.
- **Evidence and scope:** Original R1 manifest/report/review-anchor identities are preserved. No evidence package or report was regenerated; no TensorSpace FFT, selector, protocol, tolerance, or FD5.1 artifact was changed. Historical implementation-source provenance remains checked from pinned Git objects.
- **Disposition at R2 submission:** F1 was closed and the candidate awaited final architectural review. No accepted anchor had been created at that stage; this state is superseded by Section 15.

## 15. FD5.2 final acceptance

- **Architectural acceptance:** FD5.2-R2 is approved at revision `5217f667e1e72e699b811b86606731aca7447c6a`; F1 is closed. No R3 refinement or campaign regeneration is required or authorized.
- **Accepted anchor:** `Aetherion/docs/evidence/FD5/FD5_2_R1_ACCEPTANCE_ANCHOR.json` has status `accepted`, raw SHA-256 `d98e1da044adcd0e316d075ac6ea9d353c6182c35e1c0ac7ab4a78de1d350c33`, 701 bytes, and explicit CRLF Git attributes. Original R1 package, report, and review-anchor bytes remain unchanged.
- **Verification:** Package-only, pinned review-candidate, and accepted-complete passed; review-candidate anchor was rejected by accepted-complete; all 1,445 validation records were independently reconciled. Historical implementation-source digest and frozen protocol Git object passed; FD5.1 accepted-complete passed 469/469. Release tests pass 66/66 and the tracked solution build has zero warnings/errors.
- **Execution boundary:** No fresh campaign reproduction or TensorSpace FFT was executed. The deterministic-reproduction row is reconciled as recorded evidence only.
- **Observation O1:** FD5.5 synthesis should use matched fixture-level comparisons and paired per-fixture outcomes, not aggregate absolute reconstruction-error rankings. No FD5.3 or FD5.5 work is authorized by this observation.
- **Stop:** Acceptance-anchor commit `bc905011a10e5a1c35f3c4f3be14b040ec4f7a64` is pushed to `origin/draft/FD5.2`. Stop for external confirmation of the anchor digest. Do not merge into main or begin FD5.3.

## 16. FD5.3 verification deferral and FD5.4 authorization

- FD5.3 remains **Implementation Complete — Verification Deferred**. Its frozen protocol, implementation, dependency identities and provisional research results remain preserved; formal acceptance, a final campaign, acceptance-anchor creation, full package-only verification, public F1–F3 adversarial verification, and review-candidate verification are not prerequisites for FD5.4 development.
- FD5.4 starts from Aetherion commit `efb158d0dfdbb5832093f6e15a29a77759ecb9fc` on `draft/FD5.4`. It implements only the previously specified difference, turning-point, endpoint, G7, and bounded support-sensitivity analyses. TensorSpace, frozen protocols, accepted evidence, and FD5.3 package schemas remain unchanged.
- Local checks are limited to the FD5 test project build and focused deterministic controls. The project build succeeds; after four initial test assertion expectations were corrected, Windows Application Control blocked loading the test assembly for the focused rerun. Do not replace this local blocker with hosted validation or a full scientific campaign. Stop for architectural review; do not begin FD5.5 or merge to main.

## 17. FD5.5 implementation closure and visualization

- FD5.4 implementation closure is recorded at `d54d9994fa293285837eda15fd010603d272fad6`, with its reported 19/19 focused dynamic tests; formal acceptance remains deferred. FD5.5-A-R1 closure is approved at `b8787e045acaddf0b2fd5a18a54bfa545ad1ee6c`. Valid empty inverse selections remain zero reconstructions, RM3 permits TensorSpace intercept-only fitting, and the R1 local test attempt was blocked by Windows Application Control after successful reported builds (zero tests executed in that attempt).
- FD5.5-B keeps analysis in `Aetherion.Analysis`, plotting/reporting in `Aetherion.Visualization`, and input/configuration/output in the CLI. It reuses ScottPlot and existing analysis outputs; it adds no numerical algorithm, plotting dependency, formal evidence package, or market-data experiment. The direct demo launch was blocked by Windows Application Control; focused integration tests and project builds are recorded in the companion implementation plan.
- FD5.3 verification, formal scientific acceptance, and the original acceptance milestone remain deferred. FD5.5-C, main merge, hosted validation, full campaign, and full regression execution are not authorized.
