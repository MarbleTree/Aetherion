# Aetherion FD5.3 — Frozen Harmonic-Fit Diagnostics Protocol

**Status: FROZEN.** This FD5.3-A protocol authorizes only the finite scope below. It is frozen before FD5.3 scientific implementation and execution. No fixture, support, key, frequency, method, target, tolerance, status, schema, check ID, count, or acceptance rule may be changed after inspecting FD5.3 numerical outcomes. A material discrepancy requires stopping for an explicitly approved protocol amendment. This freeze does not accept the resulting scientific evidence.

## 1. Authority, prerequisites, and preserved evidence

The accepted FD5.0 architecture and broad experimental definitions in `FD5_EXPERIMENTAL_PROTOCOL_DRAFT.md` are incorporated only for the explicitly enumerated FD5.3 subset below. The exact support, fixture formulas, coordinate mappings, trailing moving-average warm-up, detrending, window, selector, reconstruction, metric, status, and RT4 rules in that draft remain normative; this document does not expand or redefine them. The accepted FD5.1 and FD5.2 frozen protocols remain authoritative for their respective evidence schemas, serialization, deterministic reproduction, verification modes, and immutable historical identities, except for the explicit FD5.3 additions and omissions below.

FD5.1 is accepted-complete under anchor SHA-256 `2e060a50b19e3fd75320d9fc32b96e8599096e291148924732a78785d997f245`, manifest SHA-256 `421604c6c1c56ea110edda208d8d66b46bbb744d3f514643c149464c09f81ce8`, and implementation `ef6de39e8b6c2e72439af257f5f066734ac2f307`. FD5.2 is accepted-complete under anchor SHA-256 `d98e1da044adcd0e316d075ac6ea9d353c6182c35e1c0ac7ab4a78de1d350c33`, manifest SHA-256 `99194323e975bcb669515bdcf985045a137f95e4f1f75549555be5e2e01881bd`, and implementation `67506ded973fa336ac6b132ed185281dde4b05b4`. Their packages, manifests, reports, anchors, protocols, source identities, and TensorSpace execution histories are immutable. Reuse must retain exact package/artifact/row/support/preprocessing provenance; no historical campaign is regenerated or described as a fresh execution.

The FD5.3 branch is resumed from Aetherion `a9054fb83e7779fdd8049af10600fb136bc973c2`. The separately committed P0 integration is `f46b15f316d003179b21a8509d7a1181d2aff6bc` and pins the authorized TensorSpace T2.6 source revision `d8e3257a8a99138058b7a21653c8655884f2f078`. The exact packages, assembly identities and digests, Math.NET identity, lock hashes, runtime, and compatibility-gate evidence are recorded in `FD5_3_TENSORSPACE_DEPENDENCY_GATE.md`; that record is part of this protocol by reference. No FD5.3 fit may resolve TensorSpace from a mutable source tree, stale package cache, or unpinned assembly. FD1–FD4 and FD5.1/FD5.2 retain their historical dependency identities.

The canonical document is the sole source of scientific data. Browser, platform, and runtime outputs are not substituted for accepted input bytes. Direct DFT/IDFT calculations are independent verification references only and never replace recorded TensorSpace coefficients or production fit diagnostics.

## 2. Scope and canonical inventory

Canonical configuration, spectrum, selector, output, RT4, and cohort identities follow FD5.0 §4. Methods, targets, and cohort membership do not create configuration aliases. A spectrum is unique by exact input representation, support, detrending, discovery window, and estimator convention. Selector results are unique by spectrum and selector parameters, except direct-known selectors, which have no spectrum. Reused records are linked, never duplicated.

| Cohort | New configurations | New forward spectra | New selector results | New method outputs | Scope |
|---|---:|---:|---:|---:|---|
| Deferred G0 | 0 | 0 | 0 | 7 | A10 RM3→RT2; C07, A09, and A10 RM2→RT3 and RM3→RT3 on their existing G0 keys. The C07/A09 RM3→RT2 outputs are counted in G6, not here. |
| G1 | 12 | 12 | 12 | 12 | C03, C08, C09, A04c, A09, A10 × periodic Hann/Hamming; Identity, D=0, CS0; RM1→RT1. |
| G2 | 9 | 9 | 9 | 45 | A02 baseline plus mean/linear-OLS removal for C07, A02, A09, A10; five prescribed outputs per configuration. |
| G3 | 15 | 15 | 15 | 30 | C03, C07, C09, A09, A10 × trailing MA-2/3/5; Identity controls reuse G0. RM1→RT1 and RM2→RT2. |
| G4 | 8 | 8 | 8 | 16 | L10–L13, coordinates 400–431; Identity and trailing MA-5 with the actual four preceding eligible source observations. |
| G6 | 4 | 0 | 4 | 8 | Direct-known C03, C07, C09, A09 configurations with no discovery window/spectrum; four RM3 outputs on these plus four RM3 outputs attached to the existing G5 CS1 keys. |
| G8 | 7 | 1 | 7 | 11 | C09/A01/A09 periodic-Hann CS1 K=1/K=2 (six); A01 direct-known without a spectrum. Rectangular comparisons and four existing G6 outputs are references, not duplicate outputs. |
| G9 | 12 | 6 | 12 | 24 | A01/A09 × MA-2/3/5 × CS1 K=1/K=2; RM2→RT2 and RM3→RT2. Identity rows and their eight method outputs are reused. |
| **FD5.3 total** | **67** | **51** | **67** | **153** | Seven deferred G0 outputs plus 146 new outputs in G1/G2/G3/G4/G6/G8/G9. |

The new canonical IDs expand exactly as follows (using the tuple and identifier rules in FD5.0 §4):

- G1: `AC/G1/{C03,C08,C09,A04c,A09,A10}/{PER-HANN,PER-HAMM}/CS0` (12).
- G2: `AC/G2/A02/CS0`; and `AC/G2/{C07,A02,A09,A10}/{D-MEAN,D-LINEAR}/CS0` (9 total).
- G3: `AC/G3/{C03,C07,C09,A09,A10}/{MA2,MA3,MA5}/CS0` (15).
- G4: `AC/G4/{L10,L11,L12,L13}/{IDENTITY,MA5}/CS0` (8).
- G6: `AC/G6/{C03,C07,C09,A09}/DIRECT-KNOWN` (4). The associated reused CS1 keys are exactly G5 C03/K1, C07/K2, C09/K1, and A09/K1.
- G8: `AC/G8/{C09,A01,A09}/{CS1-K1,CS1-K2}` with periodic Hann (6), and `AC/G8/A01/DIRECT-KNOWN` with window NONE (1).
- G9: `AC/G9/{A01,A09}/{MA2,MA3,MA5}/{CS1-K1,CS1-K2}` (12).

The only direct-known lists are C03 `{3/16}`, C07 `{1/20,1/4}`, C09 `{2.5/32}`, A09 `{1/96}`, and A01 `{1/8,5.25/64}`. G2 RM3 uses those same fixture lists for its baseline, mean, and linear configurations; A10 is empty/intercept-only. Frequencies 0 and 0.5 are not RM3 frequencies. G2 has nine distinct RM3 fits, shared between its RT2 and RT3 outputs. The seven deferred G0 outputs and all support/domain details are precisely those in FD5.0 §§4–5; no added fixture or frequency is authorized.

### Independently reconciled output statuses

There are 44 RT1, 85 RT2, and 24 RT3 outputs (153 total). Every output has exactly one RT4 availability record: 117 `available`, 24 `unavailable_incompatible_domain`, and 12 `not_applicable_tapered_domain`. The 24 unavailable outputs are the un-restored G2 mean/linear residual RT1/RT2 branches; the 12 not-applicable outputs are G1 tapered RT1 outputs. All other RT4 statuses are `available` on the exact support and against the prescribed original representation. RT4 is a comparison record, never a reconstruction method.

## 3. T2.6 harmonic-fit and diagnostics contract

The browser/application layer does not define fit coordinates or scientific outcomes. The accepted canonical support, untapered residual `R`, and exact frequencies are supplied to TensorSpace T2.6. For each distinct `(configuration, selected/direct-known frequency list)` fit input, call `HarmonicRegressor.Attempt` exactly once with the exact ordered frequencies, `IncludeLinearTrend=false`, `IllConditioningPolicy.Reject`, `HarmonicSingularValueRetention.FullArray`, and `RetainSourceSeries=true`. Do not call `Fit` and then retry, execute a second production fit to recover diagnostics, detrend implicitly in RM3, or add a new scientific metric. `FitQualityAnalyzer` may be used only for the already-approved source/reference verification semantics; it must not add metrics or alter the fit.

There are exactly **41 distinct RM3 fit attempts**: one deferred G0 A10 intercept-only fit, nine G2 fits, eight G6 fits, eleven new G8 fits, and twelve G9 fits. RT2/RT3 branches that consume the same fit reuse its one fit result. Every attempt is keyed to the exact configuration, selector result (or direct-known selector), ordered rational frequency list, support, and exact immutable residual instance. Successful results must retain `SolverDiagnostics`; `SourceSeries` must be reference-identical to the untapered residual instance passed to that attempt.

For every successful fit, record and independently reconcile:

- `Retention=FullArray`; `DesignConvention=ColumnNormalized`; sample count equals support length; parameter count is `1 + 2 × frequency_count` (one intercept and sine/cosine columns per distinct interior frequency).
- The complete returned singular-value vector, exactly `ParameterCount` entries, in the exact TensorSpace-returned order. Do not sort, reconstruct, or replace it. Each value is finite and nonnegative; recorded minimum/maximum equal the extrema of that vector.
- `ε=2⁻⁵²`, `RankTolerance=max(N,p)·ε·σmax`, numerical rank equals the count strictly above that tolerance, full rank is required, and `ConditionNumber=σmax/σmin`. Reject `κ > 1/√ε = 67,108,864` (strict inequality) under the pinned `Reject` policy.
- Exact source-series object identity at execution time, and source/configuration/support/frequency provenance in the evidence record.

`fit_diagnostics.csv.gz` contains exactly one row per attempt. Its closed header is `fit_id,configuration_id,selection_id,frequency_source,frequency_list_json,source_representation_id,sample_count,parameter_count,include_linear_trend,ill_conditioning_policy,singular_value_retention,design_convention,rank_tolerance,numerical_rank,minimum_singular_value,maximum_singular_value,condition_number,singular_values_json,source_series_sha256,attempt_status,failure_stage,failure_code`. `frequency_source` is `fixture_declared`, `direct_known_selector`, or `selected_frequency_list`; `frequency_list_json` is a compact ordered JSON array of exact rational strings (for example `["1/20","1/4"]`; A10 is `[]`). `singular_values_json` is a compact JSON array of finite round-trip binary64 values in original returned order. Both JSON arrays contain no insignificant whitespace and use invariant canonical values. The `selection_id`, configuration, and frequency source together bind the fit to the frozen input; direct-known `requested_parameter` uses the same ordered rational tokens joined by `;`. `source_series_sha256` is SHA-256 over the binary64 little-endian bytes of the exact ordered untapered residual samples; it is not a substitute for the required runtime reference-identity assertion. Null diagnostic fields are permitted only when the T2.6 Attempt contract says the failure stage does not provide them; no field may be fabricated. Any rejected fit remains explicitly rejected and is never represented as a successful reconstruction. If any expected FD5.3 output cannot be produced under the frozen policy, stop without publishing a complete candidate package or report.

Cancellation, deadline, resource, numerical, and ill-conditioning failure classifications remain distinct. Failure diagnostics are taken from the same `Attempt`; no second production fit is executed. Failure-stage behavior is covered by compatibility/unit tests, not by adding scientific configurations.

## 4. Fixed numerical rules and controls

Apply the exact support, causal warm-up, preprocessing, selector eligibility, tie ordering, coefficient grouping, inverse convention, trend restoration, metric definitions, tolerances, and result statuses from FD5.0 §§2–5 and §8. In particular: do not snap off-bin frequencies; preserve the full complex spectrum before selection; keep DC/even-N Nyquist singleton rules and conjugate pairs; use positive-exponent inverse normalization `1/N`; add `D` exactly once for RT3; never inverse a taper or divide by a near-zero taper weight; and never present transformed/original discrepancy as recovery. Undefined metrics remain null with explicit availability status/reason. Numerical checks are acceptance checks, not scientific-outcome superiority thresholds.

The exact new forward-evaluation increments are G1 12, G2 9, G3 15, G4 8, G6 0, G8 1 (A01 Hann; C09/A09 reuse G1), and G9 6 (MA-2/3/5 for A01/A09); total 51. Existing G0/G5 spectra and selector results are reused only after accepted-package identity and row-level provenance checks. G6 direct-known inputs and G8 A01 direct-known have no discovery spectrum. No TensorSpace forward evaluation may be attributed to an accepted historical package.

## 5. Closed evidence package

Candidate package path is `Aetherion/research/fd5/results-fd5-3-r1/`; report-copy path is `Aetherion/docs/evidence/FD5/FD5_3_SCIENTIFIC_REPORT_R1.md`. The package contains exactly the twelve gzip CSV artifacts below and `analysis_manifest.v1.json`; no chart, CS4 coverage file, temporary file, or other payload is permitted. CSV serialization, deterministic gzip, safe-path rules, keys, and numeric formatting follow FD5.1 §5 and FD5.2 §7 unless the exact field/header is listed below.

| Artifact | Exact rows | Order / primary key |
|---|---:|---|
| `study_configurations.csv.gz` | 67 | Canonical configuration order; `(configuration_id)` |
| `representation_samples.csv.gz` | 19,488 | Config order, sample index, `P,S,D,R,w,W`; `(configuration_id,representation_id,sample_index)` |
| `spectrum_references.csv.gz` | 57 | Fresh spectrum-key order followed by accepted source-reference order; `(spectrum_reference_id)` |
| `spectral_coefficients.csv.gz` | 2,672 | Spectrum-reference order, signed bin index `0..N-1`; `(spectrum_reference_id,bin_index)` |
| `selection_results.csv.gz` | 67 | Config order; `(selection_id)` |
| `selection_components.csv.gz` | 1,578 | Config order, one-sided group/bin order; `(selection_id,component_group_id)` |
| `reconstruction_samples.csv.gz` | 7,808 | Canonical output order then sample index; `(output_id,sample_index)` |
| `metric_results.csv.gz` | 918 | Output order, RT_TARGET then RT4_ORIGINAL, MAE/RMSE/MaxAbsError; `(output_id,comparison_id,metric_id)` |
| `fit_diagnostics.csv.gz` | 41 | First use in canonical output order; `(fit_id)` |
| `fixture_provenance.csv.gz` | 13 | First appearance in canonical configuration order; `(fixture_id)` |
| `rt4_availability.csv.gz` | 153 | Canonical output order; `(output_id)` |
| `numeric_validation.csv.gz` | 2,519 | Check-ID order and subject order in §6; `(check_id,subject_id)` |
| `analysis_manifest.v1.json` | 1 | Closed JSON schema |

The exact headers are inherited from the cited accepted frozen protocols except for `spectrum_references` and the new `fit_diagnostics` table. `study_configurations` uses the FD5.2 §7 header; `source_spectrum_reference_id` is null only for the five direct-known/no-window configurations. `representation_samples` uses the FD5.1 §5 header. `spectral_coefficients`, `selection_results`, `selection_components`, `reconstruction_samples`, `metric_results`, `fixture_provenance`, `rt4_availability`, and `numeric_validation` use their exact FD5.2 §7 headers. No `cs4_component_coverage.csv.gz` is emitted because CS4 is outside this frozen subset.

The closed `spectrum_references` header is `spectrum_reference_id,reference_kind,fixture_id,source_configuration_id,source_package_identity,source_manifest_sha256,source_manifest_bytes,source_artifact_path,source_artifact_sha256,source_artifact_bytes,source_artifact_decoded_sha256,source_artifact_decoded_bytes,source_spectral_row_start,source_spectral_row_count,support_id,observation_count,forward_convention,tensorspace_source_commit,estimator_blob_oid`. Each row is either one fresh T2.6 evaluation (`reference_kind=fresh_tensorspace`; source-package/artifact fields null) or one exact accepted source spectrum (`reference_kind=accepted_source`; all source identity fields populated and verified). The six accepted source spectra are C03, C07, C09, A01, and A09 from the accepted FD5.2 references and A10 from FD5.1. Fresh spectrum IDs are assigned to the first canonical configuration key for their unique spectrum input; selectors sharing a spectrum point to that same ID. Accepted references use `SP/SOURCE/<fixture_id>`; fresh IDs use `SP/FRESH/<first-configuration-id>`.

The `spectral_coefficients` header is `spectrum_reference_id,fixture_id,support_id,bin_index,signed_frequency_cycles_per_observation,conjugate_partner_bin_index,bin_kind,tensorspace_dft_real,tensorspace_dft_imaginary,source_configuration_id`. It preserves all signed coefficient rows and TensorSpace order/value. The five direct-known results have no spectrum reference and no component-group rows; their ordered frequencies are the frozen selector input and are linked by `selection_id` to fit diagnostics. The other 62 selector results have complete one-sided component-group records, including ineligible groups and reasons.

All FD5.3 table rows are new evidence rows. Accepted source values are copied only where needed as source-reference coefficient rows; their source artifact/package identity is explicit and the source bytes are independently verified. Foreign keys from deferred G0 outputs or reused G5 configurations/outputs resolve through the pinned accepted FD5.1/FD5.2 package and exact table/key; they do not require duplicated configuration or output rows in this package. No accepted source package/report/anchor is modified. No extra cohort aliases or duplicated matched outputs are emitted.

The manifest schema ID is `aetherion.a2.fd5.harmonic-fit-diagnostics.v1`, version 1; study ID is `aetherion.a2.fd5.3.harmonic-fit-diagnostics.v1`. It binds the frozen protocol commit/blob; Aetherion base and implementation commits; accepted FD5.1/FD5.2 package, anchor, manifest, and report pins; the exact T2.6 source, packages, assembly identities and SHA-256 values, Math.NET package/assembly identity, lock content hashes, runtime; all fixture/source identities; 67/51/67/153 and row counts; the 41 fit keys/options/diagnostic contracts; ordered artifact hashes/lengths; report-copy path/hash/bytes; and verification policy. It contains no timestamps, absolute paths, or self-hash. Package identity is `aetherion.a2.fd5.harmonic-fit-diagnostics.v1:<SHA-256 of exact manifest bytes>`.

## 6. Mandatory numeric-validation inventory (exact 2,519 rows)

Every row must have status `pass`; a mandatory failure blocks publication. Rows use the FD5.2 `numeric_validation` header, exact primary key, invariant formatting, and `\N` only for fields not applicable to a structural check. Subject order is canonical within each check ID.

| Check ID | Exact subject and assertion | Rows |
|---|---|---:|
| `CONFIGURATION_INVENTORY` | All 67 exact canonical keys and fixed tuple dimensions. | 67 |
| `FIXTURE_SOURCE_IDENTITY` | Thirteen exact synthetic/source fixture definitions, source blobs, support, row identity, and warm-up provenance. | 13 |
| `REPRESENTATION_IDENTITY` | All six representations, support, coordinate, transform, removal, window, and samplewise identities per new configuration. | 67 |
| `SPECTRUM_REFERENCE_IDENTITY` | All 57 fresh/source references, supports, source package/artifact/rows, estimator and dependency identity. | 57 |
| `FRESH_DFT_RECONCILIATION` | All 51 fresh T2.6 spectra reconcile with the independent direct DFT, signed-bin, endpoint, and conjugate rules. | 51 |
| `FRESH_SPECTRUM_ENERGY` | All 51 fresh spectra satisfy the frozen Parseval/energy and exact inverse-convention checks. | 51 |
| `SELECTOR_DECISION_RECOMPUTATION` | All 67 selector outputs, eligibility, parameters, tie/order, selected/omitted status, and energy accounting. | 67 |
| `COMPONENT_GROUP_INVENTORY` | Every expected one-sided group occurs exactly once for each spectrum-based selector (direct-known excluded). | 62 |
| `COMPONENT_ELIGIBILITY_REASON` | Every one of the 1,578 component-group decisions and reasons independently recomputed. | 1,578 |
| `DIRECT_KNOWN_FREQUENCY_PROVENANCE` | Exact ordered rational frequencies and direct-known status for the five no-spectrum selectors. | 5 |
| `FIT_DIAGNOSTICS_RECONCILIATION` | Each of 41 single `Attempt` calls, exact source/support/options, full singular vector/order, extrema, rank/tolerance, condition, and failure semantics. | 41 |
| `OUTPUT_INVENTORY_AND_SUPPORT` | Every one of the 153 output keys, method/target, exact support, coordinates, and RT4 status partition. | 153 |
| `INDEPENDENT_RECONSTRUCTION` | Every output independently reconstructed from its recorded method/input; RM3 coefficients and trend restoration are checked without invoking runner helpers. | 153 |
| `METRIC_AND_RT4_RECOMPUTATION` | All target/RT4 metric values, null/unavailable states, comparison domains, and support independently recomputed. | 153 |
| `DETERMINISTIC_REPRODUCTION` | Two isolated candidate generations have byte-identical artifacts, manifest, and report. | 1 |
| **Total** | | **2,519** |

The variable-length counts are independently reconciled as follows. New configurations have total support length 3,248; six representations yield 19,488 rows. The 51 fresh signed spectra contain 2,392 rows; the six accepted source spectra contain 280 rows (C03 16, C07 40, C09 32, A01/A09/A10 64 each), totaling 2,672. The 62 spectrum-based selector configurations contain `Σ(floor(N/2)+1)=1,578` one-sided groups. The 153 output branches contain 7,808 samples. Each output emits three RT_TARGET and three RT4_ORIGINAL metric records, including explicit null/status rows when RT4 is unavailable or not applicable, totaling 918. Numeric-validation rows sum to exactly 2,519.

## 7. Verification, publication, and stop boundary

The runner and independent verifier must be separate calculation paths. The verifier independently validates accepted-source package/anchor/report bindings, exact fixture and support inputs, fresh TensorSpace identities, full spectrum rows, selector decisions and groups, all RM1/RM2/RM3 outputs, fit diagnostics and source identity, metrics, RT4 statuses, every table schema/key/count/hash, and report claims. It must not call runner numerical helpers. Package-only and review-candidate verification remain distinct; no accepted-complete FD5.3 anchor is created before architectural acceptance. Report claims must trace to manifest-bound rows and counts.

Before protocol freeze, independently reconcile 67 configurations, 51 fresh spectra, 67 selector results, 153 outputs, the 41 fit attempts, and all variable-length row counts above. Commit this protocol freeze separately before scientific implementation, fixtures, campaign output, or scientific verifier changes. Then implement and test the runner/verifier; run the Release solution build, focused regression tests, the T2.6 public-API integration tests, and dependency/historical compatibility gates. Generate two isolated deterministic candidate packages only after implementation is committed. Verify package-only and externally pinned review-candidate modes; preserve all accepted evidence unchanged. Update governance history with the original dependency blocker and its resolution. Commit and push the FD5.3 R1 review candidate and stop for architectural review. Do not merge to main, create an accepted FD5.3 anchor, or begin FD5.4.
