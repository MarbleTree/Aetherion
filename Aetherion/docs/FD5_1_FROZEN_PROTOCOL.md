# Aetherion FD5.1 — Frozen Mathematical Reconstruction Protocol

**Status: FROZEN.** This protocol is the FD5.1-A freeze authorized after acceptance of FD5.0 revision `952d8074fb242c69c5c96a13695f1846685045a9`. The commit containing this document is the frozen protocol revision. No threshold, fixture, key, schema, status, check ID, or expected count may be changed after numerical outcomes are inspected. A material discrepancy requires stopping and obtaining a separately approved protocol amendment before implementation or execution. FD5.1-B and FD5.1-C are authorized only within this protocol. FD5.2 and later remain unauthorized.

## 1. Scope and preserved provenance

FD5.1 uses only the 18 accepted analytical definitions listed below, on native support. The exact definitions are the frozen source text, not paraphrases in this document:

- FD1 controls: `C01`, `C02`, `C03`, `C05`, `C06`, `C07`, `C08`, `C09` from `Aetherion/docs/evidence/FD1/EXPECTATIONS_V1.md`, accepted-main revision `3a4e119da391440dcbf873a6fda86f64d5e168c6`, Git blob `9a7f5df915f5ffd413d4fe1b6d23915f527a41a6`.
- FD4 controls: `A01`, `A04a`, `A04b`, `A04c`, `A05`, `A07`, `A08`, `A09`, `A09b`, `A10` from `Aetherion/docs/evidence/FD4/EXPECTATIONS_V1.md`, accepted-main revision `3a4e119da391440dcbf873a6fda86f64d5e168c6`, Git blob `eda30b1b5a426d77a849ddeb3d1eeef07892eb09`.
- Accepted FD5.0 architecture and protocol source: revision `952d8074fb242c69c5c96a13695f1846685045a9`; `Aetherion/docs/FD5_EXPERIMENTAL_PROTOCOL_DRAFT.md` Git blob `679e618e3a4d012606dab150b4d8f4675d11993f`.

All accepted FD1–FD4 packages, reports, manifests, fixtures, and historical source identities are immutable. FD5.1 uses the analytical definitions as fresh numerical inputs; it does not substitute previously accepted spectral output for any required TensorSpace evaluation. No observation-derived source window is in scope. Accepted prerequisite packages and exact report-copy associations are checked in accepted-complete verification as described in §9; historical numerical campaigns are not rerun or represented as freshly executed.

The accepted prerequisite package/report pins are frozen as follows. Manifest SHA-256 values were independently checked against the repository copies where available; report hashes and byte lengths were checked against the exact repository report copies. CP2.4's accepted manifest is an external package pin, not a local FD5.1 input; only its accepted identity/pin and repository report association are checked, and no claim is made that its external package was freshly revalidated.

| Accepted evidence | Package identity | Raw manifest SHA-256 | Manifest location | Exact report copy (bytes; SHA-256) |
|---|---|---|---|---|
| CP2.4 R1 | `aetherion.a2.long-history-cp2-4-cross-family-synthesis.v1:bff16e73febd84bab6fdddbe34c5823620b0f48fcd09467cc253fdf0ec8baaad` | `23d1d738a724a1b5de4e156cf8bc97430f5936e9caf5063246164066d84a05c1` | External accepted package; pin is recorded in accepted FD2/FD4 manifests. | `Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_4/A2_1_2_2A_3_3_CP2_4_CROSS_FAMILY_SYNTHESIS_R1.md` (10,003; `9623008885e40ad659e977ced5e9bd8dd30a82c1a7b66451c88b297769dcaa3b`) |
| FD1 accepted R1 | `aetherion.a2.fd1.fft-mathematical-controls.v1:9c128cd6c523beda4ea840477927b5ed33769aa4e3f1bde513544bf4884034f2` | `0222f07ebe490fc9833a26649ec00cdcf03c3a6b87e77777ea61aff8fa7260f2` | `Aetherion/research/fd1/results-r1/analysis_manifest.v1.json` | `Aetherion/docs/evidence/FD1/FD1_SCIENTIFIC_REPORT_R1.md` (8,172; `3c79e123229518fe864d83dfc7db3f4bf330cfbb59e1596cdef3fc13a3644aca`) |
| FD2 accepted corrected R1 | `aetherion.a2.fd2.smoothing-spectral-preservation.v1:11eb7799fc21c57e18baea25e9886d9c77f49704568df56fdf3fff2e1d038708` | `be580f67d8656acaa182823adc0c8992d8fc69888c88596e66bcad2c3608139b` | `Aetherion/research/fd2/results-r1-corrected/analysis_manifest.v1.json` | `Aetherion/docs/evidence/FD2/FD2_SCIENTIFIC_REPORT_R1_CORRECTED.md` (13,065; `8663f1417f75b7cf8f584eb6c9ac78b32e15ed42f22f5d5aa000a1aa185eb7a4`) |
| FD3 accepted corrected R2 | `aetherion.a2.fd3.finite-window-spectral-leakage-corrected.v2:0b77a8e4b0ed7a3562f06f4530d0c702a4ef7306dd2bf29d7d7b1ed1dfee8e3c` | `7c0a792f827dcbe65afe37e96bb7ed6061f1087f6ab67153d4591eb4c674a444` | `Aetherion/research/fd3/results-r2-corrected/analysis_manifest.v2.json` | `Aetherion/docs/evidence/FD3/FD3_SCIENTIFIC_REPORT_R2.md` (9,900; `f8c20ed20728865543525020d439a3c7a2c78a18660bad0ec1b4ceb8ca61d512`) |
| FD3 fixed-frequency supplement | `aetherion.a2.fd3.fixed-frequency-resolution-supplement.v1:bc1f9491be161dc99fcfb31c7537c68292ca4753acfa4f8f32e21b25ddb17025` | `75be083a1a4ceea1a0e44a960f3365473a07500778ab81d43c35a67b495b533d` | `Aetherion/research/fd3/supplemental-fixed-r1/analysis_manifest.v1.json` | `Aetherion/docs/evidence/FD3/SUPPLEMENTAL_FIXED_FREQUENCY_RESOLUTION_R1.md` (1,062; `03ac66f3b91ac06e51bff1128a5e023870f51f17cb63f8a18dc2858286cebfa3`) |
| FD4 accepted corrected primary | `aetherion.a2.fd4.final-review-corrections.v1:fad2367a1b85e1fff3a76ed016b1fe5776524cef64aa7096f29740eef804afa1` | `e8db810cf7142c0e050a8906d1deaa1296d1bcd845bfc2ee65cb78bd4c2f7ab2` | `Aetherion/research/fd4/results-r2-corrected/correction_manifest.v1.json` | `Aetherion/docs/evidence/FD4/FD4_SCIENTIFIC_REPORT_R2_CORRECTED.md` (4,194; `28a8c2bede4f0e8d4b476883ade0d7816fe87f271a2acf81f8681114fa5a866f`) |
| FD4 accepted long-period supplement | `aetherion.a2.fd4.long-period-supplement.v1:5e8ec4db95494c1c5ed96025369550c0372a6c8badb32372c6b523790547bb97` | `d501422b5ba266645f27516dedaccea3296b5db512ad50cfbe8e18c3c675ee6a` | `Aetherion/research/fd4/results-long-period-r1/supplement_manifest.v1.json` | `Aetherion/docs/evidence/FD4/FD4_LONG_PERIOD_SUPPLEMENT_R1.md` (3,631; `de2c1de70d3a64ee3e1ca00502ad891297a7cd2ab39e765137219501d145c836`) |
| FD4 accepted corrected long-period supplement | `aetherion.a2.fd4.long-period-final-review-corrections.v1:2ba27eb30a2960ae4f3ec86b7745d89d8c8a9240cc9440b3beb914c37950711f` | `85ac91f31193038c1c0eadd05918f6fa17169ac240c228c2a1ce2988578ebb76` | `Aetherion/research/fd4/results-long-period-r2-corrected/correction_manifest.v1.json` | `Aetherion/docs/evidence/FD4/FD4_LONG_PERIOD_SUPPLEMENT_R2_CORRECTED.md` (5,212; `07c0f4e17ac83433baf6e4bdba02e05eb083071a562b9a1bff970f5c8c82fad9`) |

The fixture row order and `N` values are fixed:

| Order | Fixture | N | Definition source |
|---:|---|---:|---|
| 1 | C01 | 16 | FD1 |
| 2 | C02 | 15 | FD1 |
| 3 | C03 | 16 | FD1 |
| 4 | C05 | 40 | FD1 |
| 5 | C06 | 16 | FD1 |
| 6 | C07 | 40 | FD1 |
| 7 | C08 | 16 | FD1 |
| 8 | C09 | 32 | FD1 |
| 9 | A01 | 64 | FD4 |
| 10 | A04a | 64 | FD4 |
| 11 | A04b | 64 | FD4 |
| 12 | A04c | 64 | FD4 |
| 13 | A05 | 128 | FD4 |
| 14 | A07 | 128 | FD4 |
| 15 | A08 | 64 | FD4 |
| 16 | A09 | 64 | FD4 |
| 17 | A09b | 128 | FD4 |
| 18 | A10 | 64 | FD4 |
| **Total** | **18** | **1,023 samples** | |

The independent component-group arithmetic is `Σ(floor(N/2)+1)=529`. Expected forward estimator calls are 18, one fresh call per fixture. Each call uses the unchanged TensorSpace `SpectralEstimator`, rectangular `WindowFunction.Create(N, WindowType.Rectangular, WindowConvention.Periodic)`, and its unnormalized-forward output. The accepted source is pinned to FD5.0 revision above: `SpectralEstimator.cs` blob `79411366299f8e32e577eeffe59a2b3f2ccb6aab`, `SpectrumResult.cs` blob `2c6bb591895a5039d3011e0b7b337a74ef0b77a1`, and `TensorSpace.SignalProcessing.csproj` blob `f14e44071676a2ff1216ed18ae68a37b41597cb4`. The project is `TensorSpace.SignalProcessing/1.0.0` and uses MathNet.Numerics `5.0.0`. No TensorSpace source, package, or public API change is allowed.

## 2. Canonical identities and expected inventory

For each fixture in §1 there is exactly one configuration key:

`AC/G0/<fixture-id>/CS0`

Its fixed dimensions are: native support `0..N-1`, coordinate origin 0, Identity transform, removed component `D=0`, rectangular window, and CS0 selecting every real-signal component group. RM method and RT target are output dimensions, never configuration dimensions.

Each configuration has exactly these fresh/recomputed identities:

- Forward spectrum: `X/<configuration-id>`; one TensorSpace evaluation.
- Selector result: `SEL/<configuration-id>/CS0`; CS0 includes every group, including numerically zero groups.
- RM1→RT1 output: `OUT/<configuration-id>/RM1/RT1`.
- RM2→RT2 output: `OUT/<configuration-id>/RM2/RT2`.
- Derived RT4 record for each output: `RT4/<output-id>`, available against original `P` on identical support.

Expected totals are 18 unique configurations, 18 fresh TensorSpace forward spectrum evaluations, 18 CS0 selector results, 36 reconstruction outputs, and 36 available RT4 records. No RT3, RM3, additional selector, additional output, or other cohort is authorized.

## 3. Mathematical representation and reconstruction contract

For every fixture, the original finite observation vector is `P[n]`, `n=0..N-1`. Define and retain separately:

- `S[n]=P[n]` (Identity; same signal unit and support).
- `D[n]=0` (no removed level/trend; same signal unit and support).
- `R[n]=S[n]-D[n]=P[n]`.
- `w[n]=1` (rectangular; dimensionless).
- `W[n]=w[n]R[n]=R[n]`.

The coordinate unit is `observation`; frequency is cycles/observation; synthetic signal values and reconstruction errors use the explicit unit `arbitrary-signal-unit`; taper weights use `1`. All six arrays have exactly N aligned values, support ID `SUP/<fixture-id>/N<N>/ORIGIN0`, coordinate `n` equal to sample index, and no warm-up. No values are inferred, smoothed, detrended, dropped, padded, or resampled.

The forward convention is `X[k]=Σ(n=0..N-1) x[n] exp(-i 2πkn/N)` with no scaling. The inverse convention is `x[n]=(1/N)Σ(k=0..N-1) X[k] exp(+i 2πkn/N)`. For real input, preserve TensorSpace's one-sided coefficients at `k=0..floor(N/2)` and expand to exactly N signed bins: DC once; even-N Nyquist `k=N/2` once; every other positive-frequency bin paired with `N-k` as its complex conjugate. Odd N has no Nyquist bin. Signed frequency is `k/N` for `k≤floor(N/2)` and `(k-N)/N` otherwise. Do not recalculate or replace TensorSpace coefficients on the reconstruction path.

RM1 consumes the TensorSpace-derived full spectrum of `W` and records RT1. RM2 consumes the TensorSpace-derived full spectrum of `R` and records RT2. The independent O(N²) direct complex DFT is a separate reference only. The research-only direct IDFT is not a TensorSpace API. Preserve the full complex inverse residual and each output's real value; do not silently discard a nonzero imaginary residual.

## 4. Fixed tolerances and numerical definitions

Use binary64 and `ε=2^-52`. For a fixture input `x`, define the approved operand-scale bounds:

- Coefficient and sample bound: `τx = 64 ε N max(1, Σ|x[n]|)`.
- Energy bound: `τE = 64 ε N max(1, Σx[n]^2)`.
- Metric-recomputation bound: apply `τx` to the error-vector operands; compare each independently recomputed metric to the stored metric within that bound.

These are absolute bounds. No relative threshold, empirical widening, or outcome-dependent tuning is permitted. Non-finite intermediate or artifact values fail. Coefficient reconciliation compares every full signed TensorSpace coefficient with the independent direct DFT coefficient, with maximum complex absolute difference ≤τx. Conjugate symmetry and real-only endpoint imaginary residuals use τx. Sample reconstruction and RM1/RM2 equivalence use τx; because both methods apply the same inverse to the same rectangular-domain coefficients, their serialized real and imaginary values must additionally be bit-identical. Parseval is `Σ|x[n]|² = (1/N)Σ|X[k]|²` over the full signed spectrum, absolute residual ≤τE. The inverse factor is exactly `1/N`; exponent sign and scaling are verified against the independent reference and source vector, not inferred from a plausible magnitude alone.

For each output with target `T` (`W` for RT1, `R` for RT2), calculate `e[n]=reconstruction[n]-T[n]` over all N samples:

- `MAE=Σ|e[n]|/N`.
- `RMSE=sqrt(Σe[n]²/N)`.
- `MaxAbsError=max|e[n]|`.

The denominator is exactly N, support is the full fixture, and units are `arbitrary-signal-unit`. These are descriptive full-spectrum numerical errors, not a component-selection or scientific-usefulness score. All 36 outputs have exactly three metric records: 108 metric rows total. RT4 availability is a separate record inventory and does not add rows to `metric_results.csv.gz`.

## 5. Frozen evidence inventory and exact CSV contracts

The package directory is `Aetherion/research/fd5/results-fd5-1-r1/`. It contains exactly the nine UTF-8 CSV tables below as gzip files and `analysis_manifest.v1.json`; no other file, fit diagnostic, or SVG is permitted. CSV headers are the exact ordered fields shown. All CSV decoded bytes are UTF-8 without BOM, LF line endings, one header line, a final LF, invariant-culture numbers using round-trip binary64 (`R`) formatting, lowercase booleans `true|false`, and `\N` for null. No NaN or Infinity is allowed. Rows use the ordering defined below; duplicate or missing primary keys fail.

| Artifact | Exact rows / order | Exact header |
|---|---|---|
| `study_configurations.csv.gz` | 18; fixture order in §1 | `configuration_id,fixture_id,fixture_type,source_protocol_path,source_protocol_git_blob,source_commit,observation_count,support_id,coordinate_origin,coordinate_unit,signal_unit,transform_id,removed_component_id,window_id,selector_id,forward_spectrum_id,selection_id` |
| `representation_samples.csv.gz` | 6,138; fixture order, then sample index ascending, then `P,S,D,R,w,W` | `configuration_id,fixture_id,support_id,representation_id,sample_index,coordinate,value,value_unit,availability_status` |
| `spectral_coefficients.csv.gz` | 1,023; fixture order, then signed-array bin index `0..N-1` | `configuration_id,fixture_id,sample_count,bin_index,signed_frequency_cycles_per_observation,conjugate_partner_bin_index,bin_kind,tensorspace_dft_real,tensorspace_dft_imaginary,direct_dft_real,direct_dft_imaginary` |
| `selection_components.csv.gz` | 529; fixture order, then nonnegative bin index ascending | `configuration_id,fixture_id,selection_id,component_group_id,positive_bin_index,conjugate_bin_index,component_kind,is_selected,selection_status` |
| `reconstruction_samples.csv.gz` | 2,046; fixture order, RM1 then RM2, then sample index ascending | `configuration_id,output_id,fixture_id,method_id,target_id,support_id,sample_index,coordinate,value_real,imaginary_residual,value_unit,availability_status` |
| `metric_results.csv.gz` | 108; fixture order, RM1 then RM2, metrics `MAE,RMSE,MaxAbsError` | `configuration_id,output_id,fixture_id,method_id,target_id,metric_id,value,value_unit,denominator_count,support_id,availability_status` |
| `fixture_provenance.csv.gz` | 18; fixture order | `fixture_id,fixture_type,source_protocol_path,source_protocol_git_blob,source_commit,definition_version,observation_count,support_id,coordinate_origin,coordinate_unit,signal_unit,formula_reference` |
| `rt4_availability.csv.gz` | 36; fixture order, RM1 then RM2 | `configuration_id,output_id,fixture_id,comparison_target_id,source_representation_id,support_id,record_status,availability_reason,compared_sample_count,unit` |
| `numeric_validation.csv.gz` | 469; check-ID order and subject order in §6 | `check_id,subject_type,subject_id,status,expected_value,observed_value,absolute_error,tolerance,unit,detail` |

CSV type rules: identifiers, enums, paths, units, and formula references are strings; counts, indices, and origins are base-10 integers; values, frequencies, errors, and tolerances are finite round-trip binary64 decimals; booleans are exactly `true` or `false`. `availability_status` for representation, reconstruction, and metric rows is exactly `available`. The only `bin_kind` values are `dc`, `interior_positive`, `nyquist_even`, and `interior_negative`; `component_kind` values are `dc`, `conjugate_pair`, and `nyquist`. CS0 sets `is_selected=true` and `selection_status=selected` for every group, including zero-valued groups. DC and Nyquist have no partner; an interior positive bin's partner is `N-k`; an interior negative bin's partner is `N-k` in signed-array indexing. `selection_components` has one record per one-sided group, not per signed coefficient.

Exact primary keys are: configurations `(configuration_id)`; representation samples `(configuration_id,representation_id,sample_index)`; spectral coefficients `(configuration_id,bin_index)`; selection components `(selection_id,component_group_id)`; reconstruction samples `(output_id,sample_index)`; metrics `(output_id,metric_id)`; fixture provenance `(fixture_id)`; RT4 availability `(output_id)`; numerical validation `(check_id,subject_id)`. Exact foreign-key associations follow the IDs in §2. `fixture_type` is `fd1_control` or `fd4_control`; `transform_id=Identity`; `removed_component_id=D0`; `window_id=rectangular`; `selector_id=CS0`; `method_id` is `RM1` or `RM2`; `target_id` is `RT1` or `RT2`; `metric_id` is `MAE`, `RMSE`, or `MaxAbsError`; `representation_id` is one of `P,S,D,R,w,W`; numerical check `subject_type` is `fixture`, `output`, or `package`. `component_group_id` is `CG/<fixture-id>/K<positive-bin-index>` using unpadded decimal bin indices. Null partner bins use `\N` only for DC/Nyquist singleton records. Every value row's unit is derived from its representation/metric (`arbitrary-signal-unit` for signal values/errors, `1` for `w`); coordinates are `observation`; frequencies are `cycles/observation`.

For every configuration, RT4 has two rows (one per reconstruction output), all `record_status=available`, `availability_reason=identity-domain-matched`, `comparison_target_id=P`, `source_representation_id=P`, the exact native support, and `compared_sample_count=N`. This status table is deliberately separate from the 108 `metric_results` rows; it does not silently change the approved metric-row count.

## 6. Frozen mandatory numerical-validation inventory

`numeric_validation.csv.gz` has only mandatory check rows. Every check status must be `pass`; `fail`, `unavailable`, and `not_applicable` are not acceptable substitutes. Fixture-level checks occur in §1 fixture order; output-level checks occur in the canonical output order (fixture order, RM1 then RM2); the package-level check is last. Numeric fields not applicable to a structural check are `\N`, not fabricated zeros. Exact check IDs and expected row counts are:

| Check ID | Scope / assertion | Rows |
|---|---|---:|
| `FIXTURE_SOURCE_MATCH` | Fixture ID, pinned accepted definition source/blob, exact N, and formula version match the frozen inventory. | 18 |
| `CONFIGURATION_KEY` | Exact unique canonical key and fixed dimensions match §2. | 18 |
| `OUTPUT_KEY` | Exact unique RM1→RT1 and RM2→RT2 IDs, no extras or missing keys. | 36 |
| `SUPPORT_COORDINATES` | Exactly `n=0..N-1`, unit observation, origin 0, no gaps or duplicate coordinates. | 18 |
| `IDENTITY_TRANSFORM` | Every S sample equals P; Identity metadata is exact. | 18 |
| `ZERO_REMOVAL` | Every D sample is exactly zero and `D=0` metadata is exact. | 18 |
| `REPRESENTATION_IDENTITIES` | Samplewise `S=D+R`, `W=wR`; all six named arrays are separately present. | 18 |
| `RECTANGULAR_WEIGHTS` | Every weight is exactly 1; weight unit is dimensionless. | 18 |
| `TAPERED_RESIDUALS` | W equals R on exact matched support; no pointwise inverse tapering. | 18 |
| `DIRECT_DFT_RECONCILIATION` | All N signed TensorSpace coefficients reconcile to independent direct DFT within τx. | 18 |
| `CONJUGATE_SYMMETRY` | All conjugate pairs and real-only DC/even-N Nyquist endpoints satisfy τx. | 18 |
| `DC_NYQUIST_RULES` | DC is single; even N has one Nyquist; odd N has none; exact bin inventory agrees. | 18 |
| `CS0_COMPONENT_COVERAGE` | Every one-sided group, including zero-valued groups, occurs exactly once and is selected. | 18 |
| `INVERSE_NORMALIZATION_AND_SIGN` | Each output uses positive-exponent inverse with exact 1/N and reconciles to the independent IDFT/source within τx. | 36 |
| `PARSEVAL_ENERGY` | Full-spectrum Parseval residual is within τE for each fixture. | 18 |
| `IMAGINARY_RESIDUAL` | Each output's maximum imaginary reconstruction residual is within τx; residual is retained. | 36 |
| `RT1_SAMPLE_RECONSTRUCTION` | Each RM1 output matches W at every sample within τx. | 18 |
| `RT2_SAMPLE_RECONSTRUCTION` | Each RM2 output matches R at every sample within τx. | 18 |
| `RM1_RM2_RECTANGULAR_EQUIVALENCE` | RM1 and RM2 real/imaginary output values are bit-identical and each is within τx of the shared input. | 18 |
| `METRIC_RECOMPUTATION` | All three metric rows for each output match independent recomputation within τx. | 36 |
| `RT4_AVAILABILITY_SUPPORT` | Each output has exactly one available RT4 record against P on exact N-sample support. | 36 |
| `DETERMINISTIC_REPRODUCTION` | Two isolated executions produce identical raw bytes and hashes for every package table and identical report bytes. | 1 |
| **Total** | **All mandatory checks** | **469** |

## 7. Manifest, identities, and deterministic serialization

`analysis_manifest.v1.json` is UTF-8 without BOM, LF, final LF, no timestamps or machine-specific absolute paths, and properties appear in this fixed order: `schema_id`, `schema_version`, `study_id`, `frozen_protocol_commit`, `frozen_protocol_blob_oid`, `accepted_fd5_0_commit`, `implementation_commit`, `implementation_source_sha256`, `tensor_space`, `runtime`, `fixture_inventory`, `counts`, `artifacts`, `report_copy`, `verification_policy`.

- `schema_id` is exactly `aetherion.a2.fd5.reconstruction-study.v1`; `schema_version` is integer 1; `study_id` is `aetherion.a2.fd5.1.mathematical-reconstruction-controls.v1`.
- `frozen_protocol_commit` and `frozen_protocol_blob_oid` identify the committed §1 protocol. `accepted_fd5_0_commit` is the accepted R2 revision. `implementation_commit` and source digest identify the committed runner and verifier used for the evidence run; evidence generation occurs only after that commit.
- `tensor_space` records project/package ID and version, repository revision, estimator/project Git blob OIDs, MathNet version, unnormalized-forward convention, 18 successful fresh calls, and `public_api_modified=false`.
- `runtime` records exact .NET SDK/runtime, OS/architecture, and compression implementation/level. No wall-clock time, current directory, username, or machine-specific path is recorded.
- `fixture_inventory` has 18 ordered records with fixture ID, source protocol path, source revision/blob, N, and support ID. `counts` is exactly `{configurations:18, forward_spectrum_evaluations:18, selector_results:18, reconstruction_outputs:36, RT1:18, RT2:18, RT3:0, RT4_available:36, RT4_unavailable:0, RT4_not_applicable:0, representation_rows:6138, spectral_rows:1023, selection_rows:529, reconstruction_rows:2046, metric_rows:108, fixture_provenance_rows:18, numeric_validation_rows:469}`.
- `artifacts` contains exactly the nine CSV artifacts in §5, in the order listed there. Each object has `path`, `media_type`, `compression`, `row_count`, `raw_sha256`, `raw_bytes`, `decoded_sha256`, and `decoded_bytes`. Raw values hash the exact gzip bytes; decoded values hash the exact CSV bytes.
- `report_copy` binds exact repository-relative path `Aetherion/docs/evidence/FD5/FD5_1_SCIENTIFIC_REPORT_R1.md`, raw SHA-256, byte length, UTF-8/LF encoding, and `manifest_digest_embedded=false` (avoids a report/manifest hash cycle).
- `verification_policy` records package-only and accepted-complete semantics and asserts that historical prerequisite experiments were not rerun.

Nested object schemas are also closed: `tensor_space={project_id,package_version,source_commit,estimator_blob_oid,spectrum_result_blob_oid,project_blob_oid,mathnet_version,forward_convention,fresh_call_count,public_api_modified}`; `runtime={dotnet_sdk,dotnet_runtime,operating_system,process_architecture,compression,compression_level}`; each `fixture_inventory` record is `{fixture_id,source_protocol_path,source_commit,source_protocol_git_blob,observation_count,support_id}`; each artifact record is the eight fields above; `report_copy={path,raw_sha256,byte_length,encoding,manifest_digest_embedded}`; and `verification_policy={modes,historical_prerequisites_rerun,prerequisite_claim}`. `implementation_source_sha256` is SHA-256 over the UTF-8/LF text of the sorted relative-path list for runner, verifier, and focused tests, with each entry encoded as `path NUL SHA256(file bytes) LF`; the implementation commit is recorded separately. No additional or omitted manifest fields are allowed.

There is no self-hash field in the manifest. The externally reported package identity is `aetherion.a2.fd5.reconstruction-study.v1:<lowercase SHA-256 of exact manifest bytes>`; the manifest digest is that same SHA-256. A verifier may validate a package-only set against its own internally bound artifact hashes, but only accepted-complete verification against the committed expected manifest digest/report association establishes repository acceptance. Gzip output uses one member, no optional filename/comment fields, fixed header metadata, pinned compression implementation/level, and no trailing data; independent runs must reproduce raw and decoded table bytes exactly.

## 8. Acceptance gates and adversarial validation

All scope, inventory, representation, coefficient, endpoint, CS0, inverse, energy, sample, metric, support, RT4, and deterministic checks in §6 must pass, with the exact row counts. Every artifact must pass strict schema, header, types, key uniqueness/order, count, finite-value, raw/decoded hash/length, and safe-path verification. The report copy must match exact path, bytes, digest, and length. No accepted evidence file may change. The final package directory contains only the nine CSV gzip files and manifest. No fit diagnostics, charts, extra fixture files, or observation-derived cohort are emitted.

Negative verifier tests must each prove rejection for: omitted/duplicated signed bin; wrong inverse normalization; wrong exponent sign; corrupt conjugate; duplicated/missing DC or even-N Nyquist; false odd-N Nyquist; omitted or extra component group; missing/extra table row; changed metric with stale digest; changed metric with rebound artifact digest and manifest; wrong source definition/blob; wrong configuration/output key; wrong RT4 status/support; altered report bytes/path; altered frozen protocol identity; unsafe artifact path; extra unmanifested file; modified TensorSpace source revision; and a manifest/report hash cycle attempt. The verifier independently recomputes input definitions, direct DFT coefficients, conjugate expansion, inverse samples, Parseval, metrics, and inventory; it does not invoke runner calculation helpers.

Package-only verification validates only the package's internal structure, hashes, numerical contents, and claims recorded in the manifest. Accepted-complete additionally checks the frozen protocol commit/blob, accepted FD5.0 revision, accepted prerequisite package pins, exact report-copy repository paths/bytes/digests, historical Git objects, TensorSpace source/project objects, implementation commit, and report-to-manifest association. It does not rerun FD1–FD4 or CP2.4 campaigns. Such checks must not be reported as fresh historical execution.

## 9. Execution sequence, report, and stop gate

1. Commit this frozen protocol and the FD5.0 acceptance/FD5.1 authorization log updates before creating numerical implementation or executing any numerical validation.
2. Implement the research-only runner, independent verifier, and adversarial tests in the FD5 research area; use no TensorSpace source edit and no public API.
3. Commit implementation and focused tests. Run focused Release tests/builds before the first evidence execution.
4. Execute exactly 18 fresh TensorSpace forward evaluations and produce the nine CSV tables. From those frozen results, generate the report copy (without embedding the manifest digest), then create the manifest binding its exact report bytes and all tables.
5. Generate a second complete package and report in an isolated location; compare all CSV raw/decoded bytes, manifest bytes, and report bytes exactly. The deterministic check row is pass only when this comparison succeeds.
6. Independently run package-only and accepted-complete verification. Do not use prior FD1–FD4 outputs as fresh calls.
7. Verify accepted evidence preservation, documentation consistency, exact Git path scope, test results, Release build, package identity/digest, report digest/bytes, and clean diff. Commit and push the FD5.1 candidate.
8. The report at `Aetherion/docs/evidence/FD5/FD5_1_SCIENTIFIC_REPORT_R1.md` distinguishes numerical correctness from scientific usefulness. It reports coefficient and sample errors/tolerances, odd/even endpoint behavior, Parseval, RM1/RM2 equivalence, all failures/limitations, and research-only inverse-transform status. It makes no claims about forecasting, smoothing superiority, selected components, or method optimality.

Stop after the FD5.1 candidate is pushed and report its protocol, implementation, and evidence commit SHAs; exact counts; package identity and manifest digest; check totals/failures; test/build and independent-verifier outcomes; report path/digest/bytes; preservation result; and deviations/limitations. Do not begin FD5.2.
