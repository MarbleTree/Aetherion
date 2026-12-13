# Aetherion FD5.2 — Frozen Frequency Component Selection Protocol

**Status: FROZEN before implementation and numerical execution.** This protocol authorizes only the FD5.2 R1 campaign described here. It is frozen on accepted main revision `747b3ce77d7caa9133c3998295b668842763a196`, which merges accepted FD5.0 and FD5.1. FD5.1 evidence and its accepted anchor remain immutable. FD5.3 and later milestones remain unauthorized.

## 1. Accepted prerequisites and decision

FD5.0 architecture, experimental protocol, metric contracts and implementation plan are authoritative design inputs. The accepted FD5.0 G5 inventory is used exactly as written; no Cartesian expansion or post-outcome change is allowed. FD5.1 is verified in accepted-complete mode with externally pinned acceptance-anchor SHA-256 `2e060a50b19e3fd75320d9fc32b96e8599096e291148924732a78785d997f245`. Its accepted package identity is `aetherion.a2.fd5.reconstruction-study.v1:421604c6c1c56ea110edda208d8d66b46bbb744d3f514643c149464c09f81ce8`; manifest SHA-256/bytes are `421604c6c1c56ea110edda208d8d66b46bbb744d3f514643c149464c09f81ce8` / 12,063; report SHA-256/bytes are `c293f8e184ecd1f6c463348e8d9a66b2c755496f12c8069df5c98760718b0620` / 2,994. Accepted-complete verification passed with 469 mandatory checks.

The FD5.0 G5 key enumeration and this campaign reconcile without contradiction. All fixtures use accepted native support, Identity, `D=0`, rectangular preprocessing and existing full signed TensorSpace spectra. There are no new FFT calls. Do not substitute direct-DFT values for TensorSpace coefficients. Independent direct DFT/IDFT calculations are verification references only. No FD5.1 evidence, protocol, report, accepted/review anchor or historical implementation source is rewritten.

## 2. Exact G5 configuration and reuse inventory

Canonical configuration ID is `AC/G5/<fixture>/<selector-key>`. Exact selector keys are `CS1-K1`, `CS1-K2`, `CS2-DCEX-0-2OVER-N`, `CS3-Q90`, `CS3-Q99`, and `CS4-KNOWN`; runtime selector IDs are `CS1`, `CS2`, `CS3`, and `CS4`, respectively. Fixed configuration fields are native support `0..N-1`, coordinate origin 0, coordinate unit `observation`, signal unit `arbitrary-signal-unit`, Identity, `D0`, rectangular window, and the selector/parameter below. Configurations are ordered by selector family then fixture order as listed in each row; CS1 K1 precedes K2. Exact IDs expand the approved FD5.0 G5 inventory without additions.

| Selector family | Ordered fixture IDs | Selector parameters | New configs |
|---|---|---|---:|
| CS1 | C03, C07, C08, C09, A01, A09 | K=1 and K=2 | 12 |
| CS2 | C03, C07, C08, C09, A01, A09 | `0 < f <= 2/N` cycles/observation | 6 |
| CS3 | C03, C07, C08, C09, A01, A09 | eligible interior-energy target q=0.90 and q=0.99 | 12 |
| CS4 | C03, C07, A04a, A01, C09 | fixture-declared known periodic components | 5 |
| **Total** | **7 distinct fixtures** | | **35** |

The seven unique spectrum references, in source-reference order, are C03 (N=16), C07 (40), C08 (16), C09 (32), A01 (64), A09 (64), and A04a (64). They refer to accepted FD5.1 `AC/G0/<fixture>/CS0` results. CS1–CS4 configurations/results are new; G0 spectrum and representation rows are reused by reference and are not new executions. The seven supports contain 296 observations and the full signed spectra contain 296 coefficient rows. Source references must bind the accepted FD5.1 package identity, manifest digest, source artifact identity/digests, source G0 key, fixture/support identity, estimator convention, TensorSpace source revision and estimator source blob. The accepted FD5.1 spectral artifact is `spectral_coefficients.csv.gz`, 1,023 rows, raw SHA-256 `42ea347c18b49b609f4f7a91204b71931685731a474fe694b1ebbc9fc2ab1ad3`, 28,425 bytes, decoded SHA-256 `3396fe455041300406cf2be4171873339696b41fe95e6a419d2a887ea6218cc3`, 132,739 bytes. Verify all seven source identities and the copied/reference coefficient values against that accepted artifact; preserve signed coefficient values and positive/negative grouping exactly.

The independently reconciled inventory is:

| Item | Exact count | Identity/counting rule |
|---|---:|---|
| New canonical configurations | 35 | Exact table above; no method/RT branches in config identity. |
| Unique source spectrum references | 7 | One per fixture; all reused from FD5.1 G0. |
| Fresh TensorSpace forward FFT evaluations | 0 | Prohibited and unnecessary. |
| New selector results | 35 | One per new canonical config. |
| Selected reconstruction outputs | 70 | Two per selector result: RM1→RT1 and RM2→RT2. |
| RT4 availability/comparison records | 70 | One per output, exact original-domain association. |
| Signed source coefficients | 296 | `ΣN=296`, one row per signed bin in the seven referenced spectra. |
| Candidate-group decision rows | 723 | `6×9 + 6×21 + 5×9 + 6×17 + 6×33 + 5×33 + 1×33`. |
| Reconstruction sample rows | 2,752 | `2×Σ(N for each of the 35 configurations)=2×1,376`. |
| Metric rows | 420 | Six per output: MAE/RMSE/MaxAbsError for RT target and RT4/P comparison. |
| Known-component coverage rows | 8 | One per fixture-declared CS4 periodic component. |
| Fixture provenance rows | 7 | One per unique referenced fixture. |
| Mandatory numeric-validation rows | 1,445 | Exact check inventory in §9. |

Component-group arithmetic is independently checked from FD5.1 support sizes: C03 `floor(16/2)+1=9`; C07 `21`; C08 `9`; C09 `17`; A01/A09/A04a `33` each. Each such group appears once for each selector config on that fixture, including rejected groups and endpoints: C03 6 configs, C07 6, C08 5, C09 6, A01 6, A09 5, A04a 1, totaling 723 rows.

## 3. Fixed representation, frequency and component definitions

Use accepted FD5.1 fixture definitions, source paths/blobs and exact ordered samples; do not generate or alter fixture values. For every referenced fixture, `P=S=R=W`, `D=0`, and `w=1`, on exact native support; coordinate `n` is the sample index and unit is `arbitrary-signal-unit` (weight unit `1`). Spectrum coefficients are raw unnormalized-forward TensorSpace complex coefficients, with signed frequency `k/N` for `k<=floor(N/2)` and `(k-N)/N` otherwise. DC is one singleton; even-N Nyquist is one singleton; all other positive bins form a positive/negative conjugate pair. There is no Nyquist for odd N. Positive-bin component group ID is `CG/<fixture>/K<positive-bin-index>`; DC and Nyquist use their own singleton group keys as established by FD5.1.

The coefficient numerical-zero threshold for fixture input x is fixed at `tauX=64*2^-52*N*max(1,sum(abs(x[n])))`. Magnitude `<=tauX` is numerically unresolved and ineligible for CS1–CS3, not statistically insignificant. Preserve every group, both original complex coefficients for a pair, amplitude, energy, endpoint class, eligibility, exclusion reason, rank and selected status. No selector mutates the source spectrum.

## 4. Selector contracts and status vocabulary

### CS1 — Top-K amplitude

Eligible set is nonzero-frequency interior conjugate pairs with positive coefficient magnitude `>tauX`; DC and even Nyquist are excluded. Rank by descending one-sided amplitude `2*|X[k]|/N`, then ascending positive bin index, then lexicographic signed-bin tuple. K counts real-signal groups. Select the first `min(K, eligible count)` groups; do not pad with zero/unresolved candidates. Status is `available` when actual=K and `insufficient_components` when actual<K (including zero). Store requested/actual/eligible counts, ranked identities, tie decisions, selected energy and denominator.

### CS2 — low-frequency band

Eligible set is interior conjugate pairs with magnitude `>tauX` and `0<|f|<=2/N`, with the upper bound inclusive. DC and Nyquist are excluded. Evaluate the stated rational boundary against the exact FFT-bin frequency; no tolerance expansion, interpolation, or snapping. Store explicit lower/upper comparisons and endpoint eligibility. Status is `available` if any group is selected, otherwise `no_eligible_components`.

### CS3 — cumulative eligible interior energy

Eligible set is nonzero-frequency interior conjugate pairs with magnitude `>tauX`; DC and Nyquist are excluded. Per-group energy is `2*|X[k]|^2/N`. Denominator is the sum of eligible interior-group energies only; excluded DC/Nyquist and total-spectrum energy are recorded separately. Rank descending group energy, then ascending positive bin index, then signed-bin tuple. Select the shortest prefix for which cumulative eligible energy is `>= q*eligible-energy denominator` using binary64 arithmetic as evaluated, with no added comparison tolerance. The last group is indivisible and may cross the threshold. For q=0.90 and 0.99, report eligible-energy retention and total-spectrum energy retention separately. If eligible denominator is zero, return no selected groups and `zero_eligible_energy`; retention is null with `unavailable_zero_denominator`. Otherwise status is `available`. Record and independently verify the minimum-prefix property by proving the selected prefix meets q and its predecessor does not.

### CS4 — known synthetic components

Use only the following exact fixture-declared periodic component identities; DC, impulse/disturbance terms and unrelated bins are not requested:

| Fixture | Requested component IDs / exact frequency (cycles/observation) | Expected coverage |
|---|---|---|
| C03 | `C03-T1:3/16`, A=2, phase=0 | complete |
| C07 | `C07-T1:1/20`, A=4, phase=−π/2; `C07-T2:1/4`, A=1.5, phase=−π/2 | complete |
| A04a | `A04a-T1:13/256`, A=1, phase=0.25; `A04a-T2:1/4`, A=0.5, phase=−0.30 | partial |
| A01 | `A01-T1:1/8`, A=1.2, phase=0.20; `A01-T2:21/256`, A=0.7, phase=−0.35 | partial |
| C09 | `C09-T1:5/64`, A=1, phase=0 | unavailable |

Rational equality with a unique FFT bin k/N is the only representability test. No nearest-bin selection, interpolation, zero-padding or harmonic refitting. Record requested, exactly representable, selected and unrepresented component IDs/frequencies. An exactly representable request is selected only if its group is numerically eligible; otherwise mark `numerically_ineligible`. Coverage is `complete` only when all nonempty requests are represented and selected; `partial` when at least one is selected and at least one is off-bin or numerically ineligible; `unavailable` when none is selected, including C09. The eight coverage rows carry component truth amplitude/phase, exact-bin amplitude/phase when defined, wrapped phase diagnostic, and explicit status; off-bin FFT amplitude/phase error is null with `unavailable_off_bin_component`, never a nearest-bin physical estimate. CS4's unavailable coverage is distinct from a mathematically valid empty-spectrum reconstruction.

Selector statuses are closed to `available`, `insufficient_components`, `no_eligible_components`, `zero_eligible_energy`, `complete`, `partial`, and `unavailable`. Candidate eligibility reasons are `eligible`, `excluded_dc`, `excluded_nyquist`, `below_numerical_zero_threshold`, `outside_frequency_band`, and `not_requested_known_component`; selection reasons are `selected`, `ranked_beyond_requested_count`, `below_cumulative_prefix`, `not_selected`, and `ineligible`. CS4 component representability status is `exact_bin` or `off_bin`; exact-bin eligibility is `selected` or `numerically_ineligible`. Invalid or duplicate group identities, missing/broken conjugate pairs, invalid/nonfinite parameters, source mismatch or inconsistent N are hard errors, not statuses.

## 5. Energy and metric applicability

For each real-signal group, energy is `|X[0]|^2/N` at DC; `|X[N/2]|^2/N` at even Nyquist; and `2*|X[k]|^2/N` for an interior pair. Total spectrum energy includes every group and must reconcile with `sum(x[n]^2)` under Parseval. For CS1–CS3, eligible energy denominator is the sum over that selector's eligible groups; for CS4, it is the sum over exactly representable, numerically eligible requested groups. `selected_energy_retention=selected_energy/eligible_energy`; `total_energy_retention=energy(selected reconstruction)/energy(P)` (equal to selected group energy for the orthogonal full-support rectangular-bin inverse). Retain numerator and denominator; never clamp. Zero denominator yields null and `unavailable_zero_denominator`. Report excluded endpoint energy independently. Omitted spectral energy is the full-spectrum complement of selected closed groups and must reconcile with squared time-domain reconstruction error under Parseval within the inherited energy tolerance `tauE=64*2^-52*N*max(1,sum(x[n]^2))`.

For each output, target-domain metrics compare RT1 to W or RT2 to R on all N samples; separate RT4 metrics compare the same output to original P on exact compatible support. Each comparison emits MAE=`sum(abs(e))/N`, RMSE=`sqrt(sum(e^2)/N)`, and MaxAbsError=`max(abs(e))`, six records per output. Denominator is exactly N; units are `arbitrary-signal-unit`. The selected coefficient/amplitude accounting and coverage metrics are distinct from reconstruction errors. Metric values are descriptive; no universal quality acceptance threshold or selector superiority claim is allowed. All 420 values/statuses are recomputed by the verifier. Nonfinite values fail; undefined ratios/phases are null with their exact availability status, not zero.

## 6. Reconstruction and RT4

RM1 consumes the referenced full spectrum of W and RM2 consumes the same accepted rectangular R spectrum. For each result, retain selected original complex coefficient(s) without modification, include the conjugate partner, set every omitted signed coefficient exactly to complex zero, and apply the positive-exponent inverse with exact 1/N. Retain all N real outputs and per-sample imaginary residuals; maximum absolute imaginary residual must be `<=tauX`. Verify each output independently with a direct inverse implementation that does not invoke runner selection/reconstruction helpers. Under this rectangular Identity contract RM1 and RM2 arrays, including imaginary residuals, must be bit-identical for each selection result.

Emit exactly RM1→RT1 and RM2→RT2 output records for every selector result. RT1 target is W and RT2 target is R; both retain full exact observation support. RT4 is an associated original-domain comparison against P, not a reconstruction algorithm: for each output record domain `RT1/W` or `RT2/R`, comparison domain `P`, Identity/rectangular compatibility, availability `available`, reason `identity-domain-matched`, and N compared samples. Even CS4 unavailable/empty selections produce zero-valued mathematical outputs and available RT4 comparisons; scientific component coverage remains `unavailable` in its selector/coverage rows. No RM3, RT3, inverse tapering or changed preprocessing is allowed.

## 7. Exact evidence package contract

Candidate package path: `Aetherion/research/fd5/results-fd5-2-r1/`. Candidate report path: `Aetherion/docs/evidence/FD5/FD5_2_SCIENTIFIC_REPORT_R1.md`. Both are absent at freeze. Package contains exactly these deterministic UTF-8/LF, invariant-format CSV gzip artifacts and manifest; no charts or extra files:

| Artifact | Rows | Order / primary key |
|---|---:|---|
| `study_configurations.csv.gz` | 35 | selector-family/config order in §2; `configuration_id` |
| `spectrum_references.csv.gz` | 7 | source-reference order in §2; `spectrum_reference_id` |
| `spectral_coefficients.csv.gz` | 296 | source-reference then signed-array bin index `0..N-1`; `(spectrum_reference_id,bin_index)` |
| `selection_results.csv.gz` | 35 | configuration order; `selection_id` |
| `selection_components.csv.gz` | 723 | configuration order, positive group/bin ascending; `(selection_id,component_group_id)` |
| `cs4_component_coverage.csv.gz` | 8 | CS4 configuration order, declared component order; `(selection_id,known_component_id)` |
| `reconstruction_samples.csv.gz` | 2,752 | config order, RM1 then RM2, sample index; `(output_id,sample_index)` |
| `metric_results.csv.gz` | 420 | config order, RM1/RM2, target-domain metrics then RT4 metrics, MAE/RMSE/MaxAbsError; `(output_id,comparison_id,metric_id)` |
| `fixture_provenance.csv.gz` | 7 | source-reference order; `fixture_id` |
| `rt4_availability.csv.gz` | 70 | config order, RM1 then RM2; `output_id` |
| `numeric_validation.csv.gz` | 1,445 | §9 check-ID then subject order; `(check_id,subject_id)` |
| `analysis_manifest.v1.json` | 1 | closed schema and artifact order above |

Headers and field order are frozen as follows:

- `study_configurations`: `configuration_id,fixture_id,fixture_type,source_protocol_path,source_protocol_git_blob,source_commit,observation_count,support_id,coordinate_origin,coordinate_unit,signal_unit,transform_id,removed_component_id,window_id,selector_id,selector_parameter,source_spectrum_reference_id`
- `spectrum_references`: `spectrum_reference_id,fixture_id,source_configuration_id,source_package_identity,source_manifest_sha256,source_manifest_bytes,source_artifact_path,source_artifact_sha256,source_artifact_bytes,source_artifact_decoded_sha256,source_artifact_decoded_bytes,source_spectral_row_start,source_spectral_row_count,support_id,observation_count,forward_convention,tensorspace_source_commit,estimator_blob_oid`
- `spectral_coefficients`: `spectrum_reference_id,fixture_id,support_id,bin_index,signed_frequency_cycles_per_observation,conjugate_partner_bin_index,bin_kind,tensorspace_dft_real,tensorspace_dft_imaginary,source_configuration_id`
- `selection_results`: `configuration_id,selection_id,spectrum_reference_id,selector_id,requested_parameter,requested_component_count,eligible_component_count,selected_component_count,status,eligible_energy,selected_energy,selected_energy_retention,selected_energy_retention_status,total_spectrum_energy,total_time_domain_energy,total_energy_retention,total_energy_retention_status,excluded_dc_energy,excluded_nyquist_energy,cumulative_energy,threshold_energy,minimum_prefix_count`
- `selection_components`: `selection_id,configuration_id,component_group_id,positive_bin_index,conjugate_bin_index,component_kind,frequency_numerator,frequency_denominator,coefficient_real,coefficient_imaginary,conjugate_real,conjugate_imaginary,one_sided_amplitude,group_energy,endpoint_class,is_eligible,eligibility_reason,rank,is_selected,selection_reason,tie_break_key`
- `cs4_component_coverage`: `selection_id,fixture_id,known_component_id,requested_frequency_numerator,requested_frequency_denominator,truth_amplitude,truth_phase_radians,representability_status,positive_bin_index,selected,observed_bin_amplitude,observed_bin_phase_radians,amplitude_error,wrapped_phase_error,status,reason`
- `reconstruction_samples`: `configuration_id,output_id,fixture_id,selection_id,spectrum_reference_id,method_id,target_id,domain_id,support_id,sample_index,coordinate,value_real,imaginary_residual,value_unit,availability_status`
- `metric_results`: `configuration_id,output_id,comparison_id,comparison_target_id,metric_id,value,value_unit,numerator,denominator_count,support_id,availability_status,availability_reason`
- `fixture_provenance`: `fixture_id,fixture_type,source_protocol_path,source_protocol_git_blob,source_commit,definition_version,observation_count,support_id,coordinate_origin,coordinate_unit,signal_unit,formula_reference,source_configuration_id,source_manifest_sha256`
- `rt4_availability`: `configuration_id,output_id,fixture_id,source_representation_id,output_domain,comparison_target_id,comparison_domain,support_id,record_status,availability_reason,compared_sample_count,unit`
- `numeric_validation`: `check_id,subject_type,subject_id,status,expected_value,observed_value,absolute_error,tolerance,unit,detail`

CSV strings use `\N` only for nullable fields, integers use canonical base-10, finite binary64 values use invariant round-trip formatting, booleans are exactly `true`/`false`; reject NaN/Infinity, duplicate keys, missing/extra records/files, unsafe paths and noncanonical enums. `bin_kind` is `dc`, `interior_positive`, `nyquist_even`, or `interior_negative`; `component_kind` is `dc`, `conjugate_pair`, or `nyquist`; `endpoint_class` is `dc`, `interior_pair`, or `nyquist_even`. Selection-result `status` uses §4; component `eligibility_reason` and `selection_reason` use the closed sets in §4. CS4 representability is `exact_bin` or `off_bin`; coverage status is `complete`, `partial`, or `unavailable`; component diagnostic status is `available`, `unavailable_off_bin_component`, or `unavailable_numerically_ineligible`. Output, point-metric and RT4 record availability is `available`; RT4 record status is `available`. Metric comparison IDs are `RT_TARGET` and `RT4_ORIGINAL`; metric IDs are `MAE`, `RMSE`, and `MaxAbsError`. Nullable amplitude/phase fields are null only for off-bin or numerically ineligible requests, with the exact component status above. Source spectrum rows in this package copy the accepted TensorSpace coefficient values; their FD5.1 source artifact and row association are bound by source-reference records. No FD5.2 spectrum execution identity is minted.

The deterministic manifest schema ID is `aetherion.a2.fd5.frequency-component-selection.v1`, version 1, study ID `aetherion.a2.fd5.2.frequency-component-selection.v1`. It records the frozen protocol commit/blob, accepted main/FD5.0/FD5.1 revisions and raw anchor digest, FD5.1 package identity and report/path/digests, historical source pins, implementation commit and deterministic source-byte digest, runtime/compression contract, seven source references, exact 35/7/0/35/70/70 inventory, row counts, statuses, ordered artifact raw/decoded hashes and lengths, exact report-copy path/hash/bytes, and verification policy. It has no timestamps, absolute paths or self-hash. Package identity is `aetherion.a2.fd5.frequency-component-selection.v1:<SHA-256 of exact manifest bytes>`.

## 8. Frozen verification and report contracts

The independent verifier implements selectors and inverse calculations separately from the runner. It loads the immutable FD5.1 package, verifies its accepted-complete identity with the pinned anchor, checks all source package/file/raw/decoded hashes and source table rows, and confirms the fixture source bytes, exact support, P/S/D/R/w/W values, TensorSpace revision/estimator blob, forward convention and component grouping. It recomputes every candidate, eligibility/rejection reason, rank/tie order, selector result/status, energy denominator/ratio, CS3 minimal prefix, CS4 exact rational coverage, coefficient closure, reconstruction, imaginary residual, energy reconciliation, metric, RT4 status and report claim. It must not depend on runner selection/reconstruction functions.

Verification modes remain distinct: `package-only` verifies package contents, schemas, identities, hashes and recomputed numerical claims; `review-candidate` additionally requires an externally pinned review-candidate anchor and validates exact package/report bindings; `accepted-complete` requires a separately authorized externally pinned accepted anchor and checks accepted repository report/prerequisite/history associations. Do not create an accepted FD5.2 anchor before architectural acceptance. FD5.1 verification behavior/contracts remain unchanged.

The report is independently regenerated from verified rows and claims: explain CS1 vs CS2 vs CS3 vs CS4; list selected counts and both energy-retention denominators; distinguish reconstruction error from exact/partial/unavailable analytical component coverage; describe exact-bin/off-bin limits and DC/Nyquist exclusions; state insufficient/no-eligible/zero-energy/unavailable cases; include negative/unexpected results and all numerical check totals/failures. Separate mathematical correctness from descriptive quality. Do not assert universal selector superiority, forecasting performance or market behavior. Report path/digest/byte count are bound in manifest and external review anchor without embedding the manifest digest in report bytes.

## 9. Mandatory numerical validation inventory (exact 1,445 rows)

Every row must be `pass`; any failed mandatory check blocks the package. Check rows are keyed by listed subject IDs and ordered by check ID below:

| Check ID | Exact subjects and assertion | Rows |
|---|---|---:|
| `CONFIGURATION_INVENTORY` | 35 canonical keys, fixed dimensions and exact G5 membership | 35 |
| `SPECTRUM_REFERENCE_IDENTITY` | 7 accepted G0 package/artifact/source/fixture/support identities | 7 |
| `SPECTRUM_COEFFICIENT_REUSE` | 7 source spectra independently verified, exact signed coefficient values/grouping | 7 |
| `COMPONENT_GROUP_INVENTORY` | 35 selector configurations contain every expected group once, including DC/Nyquist and rejected groups | 35 |
| `SELECTOR_DECISION_RECOMPUTATION` | 35 independent eligibility, ordering, tie, selected identity, status and energy decisions | 35 |
| `COMPONENT_ELIGIBILITY_REASON` | All 723 group decision rows have independently recomputed eligibility and reason | 723 |
| `CS1_REQUESTED_ACTUAL_STATUS` | 12 K requests, selected/available counts and insufficient status | 12 |
| `CS2_INCLUSIVE_BOUNDARY` | Six band configurations verify `2/N` inclusive, DC excluded, Nyquist ineligible and exact bin tests | 6 |
| `CS3_DENOMINATOR_MINIMUM_PREFIX` | 12 configurations verify interior denominator, cumulative threshold, shortest prefix, and separate total retention | 12 |
| `CS4_EXACT_COMPONENT_COVERAGE` | Five CS4 selections verify requested/exact/selected/off-bin IDs and coverage status | 5 |
| `CONJUGATE_AND_ENDPOINT_POLICY` | 35 selector outputs verify closed pairs, DC singleton, even-N Nyquist singleton and no odd-N Nyquist | 35 |
| `SELECTED_COEFFICIENT_PRESERVATION` | 70 output branches preserve each selected original complex coefficient and pair | 70 |
| `OMITTED_COEFFICIENT_ZEROING` | 70 output branches set every omitted signed coefficient exactly to zero | 70 |
| `INDEPENDENT_INVERSE_RECONSTRUCTION` | 70 outputs independently recomputed with positive exponent and exact 1/N | 70 |
| `IMAGINARY_RESIDUAL_BOUND` | 70 output residual maxima retained and `<=tauX` | 70 |
| `PARSEVAL_SOURCE_ENERGY` | Seven referenced full spectra reconcile with source time-domain energy within tauE | 7 |
| `OMITTED_ENERGY_ERROR_RECONCILIATION` | 70 outputs reconcile omitted spectral energy to sample squared error within tauE | 70 |
| `RM1_RM2_RECTANGULAR_EQUIVALENCE` | 35 pairs have bit-identical outputs/residuals | 35 |
| `METRIC_AND_AVAILABILITY_RECOMPUTATION` | 70 outputs independently recompute all target and RT4 metrics/status/support | 70 |
| `RT4_DOMAIN_SUPPORT` | 70 output comparisons have explicit compatible RT1/W or RT2/R to P association | 70 |
| `DETERMINISTIC_REPRODUCTION` | Two isolated candidate generations have byte-identical artifacts, manifest and report | 1 |
| **Total** | | **1,445** |

## 10. Adversarial unit controls, execution gates and stop boundary

Implementation tests (not scientific configurations) must deterministically cover equal-amplitude ties; numerical-zero candidates; zero eligible energy; K beyond eligible count; exact inclusive band boundary; CS3 exact threshold and minimum-prefix cases; odd/even DC/Nyquist rules; CS4 partial/unavailable outcomes; duplicate/missing groups; broken conjugate pairs; altered selected coefficients; incorrect denominator; nonminimal prefix; tampered artifact/report with rebound manifest hashes under an unchanged external anchor; stale/mutated anchor; source reference substitution; and report false claims after digest rebinding.

Freeze commit precedes implementation and any FD5.2 scientific execution. Implementation and tests are committed before execution. Generate two deterministic packages from reused evidence; no TensorSpace forward FFT is invoked. Run focused Release tests, Release solution build, package-only and externally pinned review-candidate verification; verify FD5.1 accepted-complete still passes and all previously accepted artifacts/reports/protocol/anchors/source provenance remain unchanged. Bind the report and candidate package to a review-candidate anchor; commit and push the FD5.2 R1 candidate. Do not create a final accepted anchor. Stop for architectural review. FD5.3+ and merging this candidate into main are not authorized.