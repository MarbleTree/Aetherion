# Aetherion FD5.0 — Frequency Component Selection and Signal Reconstruction Architecture

**Status: scientific architecture approved in principle; final protocol approval pending.** FD5.0 remains documentation-only. The reconciled protocol is not frozen and authorizes no numerical execution, fixture generation, TensorSpace change, production/research implementation, forecasting, or real-market analysis. FD5.1–FD5.5 each require separate authorization.

## Purpose and governing boundaries

FD5 investigates deterministic frequency-component selection and finite-window signal reconstruction. The questions are numerical fidelity, dynamic fidelity, endpoint behavior, and preprocessing sensitivity. It does not investigate forecasting, investment behavior, real-market performance, optimal preprocessing, or automatic method tuning.

This proposal follows the A2 product boundary: original observations and provenance remain authoritative; transformed signals, residuals, spectra, and reconstructions are additional named representations. Descriptive component detection is not evidence of persistence, causality, or forecast value. No accepted CP2.4 or FD1–FD4 evidence, identity, manifest, report, fixture, source table, or historical provenance may be rewritten or implicitly upgraded.

### Relevant inherited findings and constraints

- Accepted FD1–FD3 establish the unnormalized forward DFT convention, one-sided estimator limitations, finite-window leakage, taper and endpoint effects, and the absence of a public TensorSpace full-spectrum or inverse transform API. The previous direct IDFT was explicitly a research reference.
- Accepted FD4 distinguishes smoothed-target component preservation from combined-signal interference. It shows that mean removal can eliminate constant-level contamination in the selected controls, while linear detrending may suppress genuine long-period components. Cleaner spectra are not necessarily more faithful reconstructions.
- FD4's corrected primary and long-period evidence, including all original packages and overlays, remains immutable. Read-only reuse must bind the exact accepted revision, package identity, manifest digest, report path/digest/length, and source table/key.
- Existing A1 v1 forecast models, schemas, fingerprints, calendars, and artifacts remain outside this proposal.
- A finite-record FFT grid is not physical frequency resolution. Zero-padding may interpolate a displayed grid but does not add observations or improve physical resolution.

## Representation and support contract

All arrays are finite binary64 real values unless explicitly complex. The default analysis coordinate is the contiguous eligible-observation ordinal `n=0,...,N-1`, with unit spacing of one eligible observation. Frequency is cycles/observation; angular frequency is radians/observation (`ω=2πf`). It is not automatically cycles/calendar-day or scheduled-session. Date, scheduled-session ordinal, physical source row, eligible coordinate, availability timestamp/status, and source identity remain a parallel immutable map; none substitutes for `n`.

For a causal trailing moving average of width `m`, exactly `m-1` preceding eligible values are required: immutable actual source rows for observed cohorts, or exact formula evaluations at preceding integer coordinates for analytical synthetic fixtures. They are warm-up inputs only and do not count toward `N`; they are not future values, circularly wrapped, or padded. The transformed values retain the original coordinate of their rightmost operand. The effective comparison support is the intersection of real observations with defined outputs; no fill, interpolation, or silent trimming is permitted. Every result names its support start/end, sample count, coordinate origin, warm-up range, and availability state.

| Symbol | Proposed representation | Units | Support / coordinate | Availability and interpretation |
|---|---|---|---|---|
| `P[n]` | Original observed signal | Declared input unit | Original matched support `I`; coordinates and source mapping retained | Available only for actual eligible observations. Authoritative; never overwritten. |
| `S[n]` | Optional transformed signal; Identity is `P` | Same as `P` | Same right-edge coordinates as `P`; causal trailing transforms declare their `m-1` warm-up rows | Unavailable for warm-up/out-of-support coordinates. Smoothing is not presumed invertible. |
| `D[n]` | Explicit removed level or fitted trend | Same as `P` | Same support and coordinates as `S` | `D=0` for no removal; mean or linear OLS projection values are retained with fit diagnostics. It is not inferred from a selected spectrum. |
| `R[n]=S[n]-D[n]` | Untapered residual | Same as `P` | Exactly the matched `S`/`D` support | Available only where both operands are. Preserve residual samples and fitted `D`. |
| `w[n]` | Taper coefficients | Dimensionless | `n=0,...,N-1`, exact finite analysis support | Always recorded; window type, convention, and coefficients are identified. |
| `W[n]=w[n]R[n]` | Tapered residual | Same as `P` | Exactly `R` support | Available when both operands are finite. `W` is a distinct domain, not `R`. |
| `X[k]` | Complex DFT coefficients of the declared transform input | Input units | `k=0,...,N-1`; full signed-frequency spectrum is reconstructed as appropriate | Available only after finite input validation and successful spectrum calculation; binds input representation and window. |
| `Q[n]` | Selected-component reconstruction | Declared reconstruction domain and units | Exactly the selected support unless a status says otherwise | Binds selector, method, coefficient source and all omitted-bin/fit diagnostics. It is never implicitly a forecast. |

### Forward and inverse conventions

For real `x[n]` on `n=0,...,N-1`, the forward DFT is unnormalized:

`X[k] = Σ(n=0..N−1) x[n] exp(−i 2πkn/N)`.

The full-spectrum inverse is:

`x̂[n] = (1/N) Σ(k=0..N−1) X̂[k] exp(+i 2πkn/N)`.

Signed bin frequency is `k/N` for `k≤floor(N/2)` and `(k−N)/N` otherwise. Real-input coefficients satisfy conjugate symmetry within fixed numerical tolerance. DC (`k=0`) and, for even `N`, Nyquist (`k=N/2`) are self-conjugate and are counted once. Odd `N` has no Nyquist bin. Interior positive-frequency selections always include their negative-frequency conjugates. The coordinate origin for phase is the first sample of the exact declared support, `n=0`; shifting a window changes phase by the known origin rotation and must not silently re-anchor it.

The forward estimator's one-sided amplitude normalization is not itself an inverse-transform scaling. Reconstruction uses the raw complex `X[k]` values under the inverse `1/N` factor, never a coherent-gain-corrected amplitude as an inverse coefficient. Taper coherent gain and taper energy are reported separately. A direct-frequency coefficient is not an FFT bin and is not interchangeable with `X[k]`.

### Taper definitions

Proposed controls use rectangular, periodic Hann and periodic Hamming windows. For `n=0,...,N-1`:

- Rectangular: `w[n]=1`.
- Periodic Hann: `w[n]=0.5(1−cos(2πn/N))`.
- Periodic Hamming: `w[n]=0.54−0.46cos(2πn/N)`.

The protocol pins the explicit `Periodic` convention; it is not inferred from an API default. Record `C=Σw[n]`, coherent gain `C/N`, `Ew=Σw[n]²`, and mean-square window weight `Ew/N`. For each tapered reconstruction the comparison target is `W`, not `R`, `S`, or `P`.

## Reconstruction tracks RT1–RT4

| Track | Exact target and operation | Allowed interpretation / required status |
|---|---|---|
| **RT1 — tapered residual reconstruction** | Select full-spectrum coefficients of `W`; apply RM1 inverse sum to produce `What[n]`. Compare against `W[n]` on the same support. | Fidelity in the tapered residual domain only. Never call it an untapered or original-signal reconstruction. |
| **RT2 — untapered residual reconstruction** | Compute the rectangular-window spectrum of `R`; select coefficients; inverse sum via RM2 to produce `Rhat[n]`. Compare against `R[n]`. | Fidelity in the untapered residual domain. It is a distinct analysis from RT1, even when full-spectrum identities are algebraically related. |
| **RT3 — transformed-signal reconstruction with trend restoration** | Reconstruct `R` with RM2 or RM3 and add the retained `D[n]` exactly once: `Shat[n]=D[n]+Rhat[n]`. Compare to `S[n]`. | Requires explicit `D` and matched support. This restores only the declared removed level/trend; it does not invert smoothing or restore omitted periodic components. RM1/tapered coefficients cannot be pointwise de-tapered to obtain this track. |
| **RT4 — original-signal comparison on matched support** | Compare the output of a declared track with `P[n]` only where `P`, transformation, trend, reconstruction, and coordinate map share a compatible support. | With Identity, this is a reconstruction-vs-original comparison. With smoothing, report the difference as a transformed-vs-original discrepancy; do not call it recovery or invert the smoothing. Incompatible support/domain is `unavailable_incompatible_support`, not a score. |

No RT track implies that a taper is undone. Pointwise division `What[n]/w[n]` is prohibited as a default reconstruction operation. Hann has a zero endpoint coefficient; other coefficients can be numerically near-zero. If a future study proposes inverse weighting, it requires a separately approved method with a frozen minimum-weight threshold, support exclusion/masking rule, variance/conditioning analysis, and endpoint availability semantics; that is not part of this proposal.

## Deterministic component selection contracts

A candidate is an eligible **real-signal component group**, not an arbitrary independent half of a conjugate pair. The canonical candidate record includes signed bin(s), positive representative bin, physical frequency (cycles/observation), complex coefficient(s), one-sided amplitude, per-pair energy, endpoint class, eligibility, and deterministic rank keys. All comparisons retain source spectrum and effective sample count `N`.

- **CS0 — all components:** select every full-spectrum component, including DC and Nyquist where defined. It is the exact full-spectrum reconstruction control. A zero-energy signal has an empty nonzero-component set but a valid all-components zero reconstruction.
- **CS1 — Top-K amplitude:** rank eligible nonzero-frequency conjugate pairs by descending one-sided amplitude. `K` counts pairs, not signed bins. Default eligibility excludes DC and Nyquist; optional endpoint inclusion is an explicit setting and endpoints each count as one real component. Ties resolve by lower positive bin index, then lower signed-bin tuple. If fewer than `K` eligible components exist, select all eligible and report `insufficient_components` with requested/available counts; never pad or select an ineligible bin. Zero-amplitude candidates are excluded under the scale-aware resolution threshold.
- **CS2 — low-frequency selection:** select eligible groups satisfying frozen inclusive `f_min≤|f|≤f_max` using actual FFT-bin frequencies. The proposed default band is `0<f≤2/N`; the protocol must state `f_min`, `f_max`, whether DC is included, and whether Nyquist is eligible. Empty range returns a successful empty selection with `no_eligible_components`, distinct from an error. It is not a continuous low-pass filter and does not interpolate bins.
- **CS3 — cumulative spectral energy:** order eligible components by descending contribution to real-signal energy, ties by lower positive bin. Select the shortest prefix whose cumulative energy is at least the frozen target fraction (`0<q≤1`). Per-group energy is `|X[0]|²/N` for DC, `|X[N/2]|²/N` for even Nyquist, and `2|X[k]|²/N` for an interior positive/negative pair. The denominator is the sum over the declared eligible set; report excluded DC/Nyquist energy separately. If eligible energy is zero, return an empty selection and `zero_eligible_energy`; if `q` is invalid, reject the configuration. The last component may cross the threshold; do not split its conjugate pair.
- **CS4 — known-component synthetic reference:** select only fixture-declared components that are exactly representable as FFT bins by rational frequency or exact bin identity fixed before execution. Record requested, exactly representable, selected, off-bin-unrepresented and numerically ineligible component IDs/frequencies and `complete`/`partial`/`unavailable` coverage. Complete requires a nonempty request with all components exactly representable and selected; partial requires at least one selected and one unrepresented or numerically ineligible request; unavailable means none selected, including an all-off-bin request. Empty requests are invalid. CS4 is synthetic-only; off-bin frequencies are never rounded or snapped. A known off-bin frequency may instead be supplied to a separately labeled direct-known RM3 fit, not represented as a CS4 bin selection.

### Eligibility, ties, energy and endpoints

The fixed proposed numerical-resolution threshold for a coefficient is `τX=64 ε N max(1,Σ|x[n]|)`, with `ε=2⁻⁵²`, applied to complex magnitude; values at or below it have unresolved phase and are not eligible as nonzero components. This threshold is a numerical-availability rule, not a significance threshold. Energy accounting always includes DC and Nyquist in totals even when a selector excludes them. The all-zero/zero-energy case has explicit unavailable ratios and must not create NaN/Infinity or success-shaped zeros for undefined metrics. Full-spectrum energy must reconcile with time-domain energy under Parseval within the frozen tolerance.

A single selection result must report requested `K`/fraction/band, eligible and selected counts, ordered keys, omitted-bin/pair count, selected-energy numerator, denominator and ratio (or null plus reason), DC/Nyquist policy, and status. Conflicting selectors, non-finite parameters, invalid bins, missing conjugate partners, or mismatched `N` are hard errors. These contracts separate FFT-bin selection from direct-frequency selection; zero-padding is not a means to claim finer physical resolution.

## Reconstruction methods RM1–RM3

### RM1 — direct inverse DFT in tapered domain

Input is the complete complex spectrum of `W`. Apply the inverse sum with the exact `1/N` normalization and positive exponential; selected bins are expanded to a full conjugate-symmetric array before inversion. DC/Nyquist appear once. Record maximum imaginary residual; a material imaginary part is a numerical failure, not silently discarded. RM1 is eligible for RT1 only. Full CS0 must reconstruct `W` within the independent direct-reference tolerance; selected CS1–CS4 results are approximate and must state omitted energy.

### RM2 — reconstruction from the untapered rectangular-window spectrum

Input is the rectangular-window spectrum of `R` (no taper multiplication or coherent-gain correction). Use the same `1/N` inverse convention and conjugate handling as RM1. RM2 serves RT2 and, with explicit `D`, RT3. Full CS0 is exact up to the frozen floating tolerance; selected-component output is approximate. No extrapolation or future coordinates are created.

### RM3 — harmonic refitting against the untapered residual

Fit selected **interior** frequencies against the original untapered `R[n]` on exactly its `N` observations, with coordinates centered at `u=n−(N−1)/2`. The real model is `R[n]=c+Σ_j(a_j cos(2πf_j u)+b_j sin(2πf_j u))+e[n]`. Frequency set and its source (`FFT-bin selection`, `known synthetic direct frequency`, or explicit predeclared list) are fixed before the fit. Amplitude is `hypot(a_j,b_j)`; center-referenced phase under `A cos(2πf u+φ)` is `atan2(−b_j,a_j)`. RM3 is ordinary unweighted least squares; it does not fit tapered observations and has no window correction.

The current TensorSpace `HarmonicRegressor` always includes an intercept and optionally a linear trend. FD5 RM3 uses its intercept once to represent residual DC; when `D` is restored in RT3, do not add a second level/trend from the fit. For mean/linear-preprocessed `R`, retain the fitted residual intercept as a diagnostic and restore only the explicitly retained `D`; document any residual intercept rather than silently deleting it. A fitted trend is disabled in RM3 because `D` already carries any declared trend. The public fitter accepts only `0<f<0.5`; DC is the intercept, while Nyquist and duplicate/aliased frequencies are unsupported by RM3 and receive `unsupported_frequency_endpoint`/`rank_deficient` status. Their FFT reconstruction remains available under RM1/RM2.

Require full column rank, finite fitted coefficients, positive degrees of freedom where residual diagnostics require them, and finite condition diagnostics. Do not form normal equations. Rank deficiency or ill-conditioning under the pinned TensorSpace policy produces an explicit failure/status; no frequency is silently removed and no regularization is introduced. Record solver/API version, singular values/rank/condition, parameter count, residual degrees of freedom, selected frequency source, and failure code. RM3 is harmonic regression, not an inverse DFT; it can differ from bin coefficient reconstruction even at identical nominal frequencies because of finite-window non-orthogonality and refitting.

## FD5.0-R1/R2 inventory and review refinements

The protocol's exact non-Cartesian inventory contains **122 unique analysis configurations**, **71 unique forward spectrum evaluations**, **122 unique selector results**, **262 unique reconstruction-method outputs** (RT1=99, RT2=139, RT3=24), and **262 derived RT4 comparisons** (225 available, 24 incompatible-domain, 13 not-applicable tapered-domain). Canonical IDs, reused selector keys, forward spectrum identity, method output identity and cohort memberships are distinct; see the exact G0–G9 enumeration in the protocol. Adding a reconstruction method never creates an analysis configuration.

- **F1 — output inventory:** G3, G4 and G7 methods/targets are explicit; G2 includes full-spectrum RM1/RM2 inverse controls. RT1 is confined to `W`; no tapered output is labeled an original-domain reconstruction.
- **F2 — matched A02 baseline:** G2 includes no-removal A02 plus matched mean-removal and linear-OLS controls, with identical support, selector and RM1/RM2/RM3 target branches. `D=0` RT3 is emitted for the baseline so all preprocessing states have compatible output targets.
- **F3 — CS4 coverage:** Complete/partial/unavailable status and requested/exact/selected/unrepresented component records are required. The bounded controls include complete, partial and all-off-bin availability; off-bin values are never snapped.
- **F4 — taper-guided refit:** Rectangular and periodic-Hann frequency discovery uses identical CS1 settings; all selected frequency lists are fit by RM3 against the same untapered residual, with direct-known references separate from discovery.
- **F5 — selected-component smoothing:** A01/A09 compare Identity and trailing MA-2/3/5 using matched support, selector, detrending and taper policies; transformed-domain reconstruction is distinct from original-domain discrepancy and causal warm-up.
- **F6 — canonical identity:** Independently enumerated all canonical keys and removed G6's four duplicate CS1 configurations already present in G5. The deduplicated count is 122; spectrum evaluations (71), selector results (122), outputs, derived RT4 records, and cohort relations have separate identities/counts.
- **F7 — matched RT3 baselines:** Added RM2→RT3 and RM3→RT3 for no-removal C07/A09/A10 keys. They are distinct target outputs on `D=0` keys and align to G2's mean/linear outputs. Final output count is 262 with RT4 partition 225/24/13.

Turning-point matching now prioritizes maximum valid cardinality, then minimum total displacement, then deterministic lexicographic ties, within one observation inclusive. These are resolved design refinements for review, not a frozen protocol or FD5.1 authorization. The exact thresholds, status rules and evidence schema are in `FD5_METRIC_CONTRACTS.md` and `FD5_EXPERIMENTAL_PROTOCOL_DRAFT.md`.

The proposed FD5.1 freeze-candidate is limited to 18 G0 Identity/`D=0`/rectangular/CS0 canonical keys, 18 forward spectra, 18 selector results, and 36 RM1→RT1/RM2→RT2 method outputs; exact evidence files and mandatory mathematical checks are enumerated in `FD5_IMPLEMENTATION_PLAN.md`. It excludes all other groups, harmonic regression, preprocessing, selection comparisons and dynamic-fidelity analysis. This is not frozen and does not authorize execution.

## Proposed artifact and configuration schemas

Propose manifest schema ID `aetherion.a2.fd5.reconstruction-study.v1`, version `1`, candidate manifest path `Aetherion/research/fd5/results-r1/analysis_manifest.v1.json`, and report copy `Aetherion/docs/evidence/FD5/FD5_SCIENTIFIC_REPORT_R1.md`. The artifact set is `study_configurations.csv.gz` (122 rows), `representation_samples.csv.gz`, `spectral_coefficients.csv.gz`, `selection_components.csv.gz`, `reconstruction_samples.csv.gz`, `metric_results.csv.gz`, `fit_diagnostics.csv.gz`, `fixture_provenance.csv.gz`, `numeric_validation.csv.gz`, plus manifest-bound deterministic SVGs. Variable table counts are derived from exact keyed inventories and pinned by the manifest. Names, schema identity and all evidence contracts remain proposed, not frozen or implemented.

These are logical schema proposals, not implemented serialization contracts. The exact proposed artifact filenames and row-count expectations are stated above and in the protocol; version and freeze only after review.

### `fd5Study` configuration envelope

Required fields: `schemaId`, `schemaVersion`, `milestone`, `protocolStatus`, `studyId`, `sourceEvidence[]`, `fixtureId`, `fixtureDefinitionDigest`, `seriesVariant`, `N`, `coordinateUnit`, `coordinateOrigin`, `sourceSupport`, `warmupSupport`, `comparisonSupport`, `transformId/version/parameters`, `removedComponentId/version/parameters`, `windowId/version/convention`, `selectorId/version/parameters`, `reconstructionTracks[]`, `reconstructionMethods[]`, `frequencyUnit`, `dftConvention`, `numericToleranceProfile`, `availabilityPolicy`, and `orderedConfigurationKey`.

Reject omitted required fields, non-finite numeric parameters, unsorted/duplicate frequency lists, mismatched support lengths, invalid unit combinations, or a method/track pair outside its eligible domain. No timestamps, paths, or run-order fields may be used as scientific identity inputs.

### Row contracts

- **`representation_samples.csv.gz`:** configuration key, representation ID, source coordinate, value/unit, support status, source row/date/availability mapping, warm-up flag, transform/trend/window IDs, and input digest.
- **`spectral_coefficients.csv.gz`:** configuration key, representation/window, `N`, bin `k`, signed and absolute frequency, complex real/imaginary coefficient, magnitude, one-sided amplitude, one-sided energy, DC/Nyquist/pair key, raw input digest, estimator provenance, and numerical-reference status.
- **`selection_components.csv.gz`:** selector ID/parameters, candidate key/order/rank/value/energy/eligibility/reason, selected state, requested/exact/selected/off-bin-unrepresented/numerically-ineligible known-component IDs and frequencies, selected/eligible energy sums, and separate coverage/selection status.
- **`reconstruction_samples.csv.gz`:** RT/RM IDs, configuration key, sample coordinate, complex and real reconstructed value, target representation/value, residual, imaginary residual, units, support and availability.
- **`metric_results.csv.gz`:** metric ID/version, numerator/denominator, value/unit, support key/hash, count, threshold/tolerance, availability status/reason, target representation, reconstruction representation, and cohort identity.
- **`fit_diagnostics.csv.gz`:** frequency source and selected frequencies, normalized-design rank threshold, parameter count, singular values, condition number, solver/status/failure code, and coefficient/residual diagnostics.
- **`fixture_provenance.csv.gz`:** analytic definition or accepted source row/key, exact support mapping, source/package identity and digest, warm-up source/formula, and fixture-definition digest.
- **`numeric_validation.csv.gz`:** deterministic check ID, operands/support, tolerance, actual error, expected status, result status and failure reason.
- **`analysis_manifest.v1.json`:** immutable frozen protocol hash, source package identities/digests and exact report associations, input fixture identities/rows, TensorSpace package/source commit, implementation revision, software/dependency versions, canonical configuration identity, table/chart raw and decoded hashes/lengths, exact inventory, and report-copy bytes/path association.

Use deterministic ordered keys and stable serialization; null plus a reason represents undefined/unavailable values. NaN, Infinity, silent defaults, implicit zeros, missing rows, and success-shaped error records are forbidden. Package-only verification and accepted-complete verification must remain distinct, following accepted FD evidence patterns.

## TensorSpace boundary assessment

| Capability | Existing surface | FD5.0 recommendation |
|---|---|---|
| Forward FFT/spectrum | `SpectralEstimator` accepts a finite uniformly sampled series and window, uses unnormalized forward Math.NET FFT, returns nonnegative bins only; one-sided amplitude and PSD are window-normalized. | Reuse unchanged. Bind exact window and ensure no accidental second window application. |
| Windows | `WindowFunction` supports rectangular/Hann/Hamming/Blackman and explicit symmetric/periodic conventions. | Reuse unchanged; this protocol chooses rectangular and periodic Hann/Hamming. |
| Mean removal / linear detrend | `SignalPreprocessor` exposes mean removal and centered OLS linear detrending. | Reuse for the exact declared `D`; preserve fitted values and diagnostics. Do not claim invertibility or causal forecasting behavior. |
| Harmonic fit | `HarmonicRegressor` uses normalized design columns, QR then SVD diagnostics; it always includes an intercept, optionally a linear trend, and accepts only distinct `0<f<0.5` cycles/sample. | Sufficient for bounded RM3 interior-frequency fits subject to rank/conditioning statuses. Nyquist fit is unsupported; DC is intercept. |
| Inverse/full spectrum | No public inverse DFT/FFT or full complex spectrum API is exposed. | Use a research-only independent direct IDFT and conjugate expansion as a reference. No new public Fourier API is required for FD5.0/FD5.1 proposal. |
| More reusable regression | Existing API does not expose an omit-intercept mode, explicit Nyquist sinusoid basis, or a generalized selected-bin inverse. | No immediate dependency proposal is necessary if RM3 contract excludes Nyquist and reports the always-included intercept. If later scope requires public endpoint parity or reusable inverse transforms, submit a separate TensorSpace architectural dependency proposal before implementation. |

No TensorSpace source, public API, package, dependency, or test is changed by FD5.0. Any future TensorSpace API request is a separate proposal with generic use cases, compatibility/versioning, complexity/resource constraints, and known-answer tests.

## Reviewed source basis

The design was checked against the current [Aetherion product vision](AETHERION_PRODUCT_VISION.md), [A2 research vision](A2_RESEARCH_VISION.md), [A2 research architecture](A2_RESEARCH_ARCHITECTURE.md), [A2 roadmap](A2_ROADMAP.md), [A2 decision log](A2_DECISION_LOG.md), [scientific interpretation plan](A2_1_2_2A_3_3_SCIENTIFIC_INTERPRETATION_PLAN.md), [implementation plan](A2_1_2_2A_IMPLEMENTATION_PLAN.md), [CP2.4 synthesis](evidence/A2_1_2_2A_3_3_CP2_4/A2_1_2_2A_3_3_CP2_4_CROSS_FAMILY_SYNTHESIS_R1.md), and [frequency-domain proposal](evidence/A2_1_2_2A_3_3_CP2_4/A2_1_2_2A_3_3_CP2_4_FREQUENCY_DOMAIN_PROPOSAL.md). It also uses the accepted FD1–FD4 expectations/reports under `docs/evidence/FD1` through `docs/evidence/FD4`, including corrected FD4 primary and long-period reports; the migration log; and TensorSpace `NUMERICAL-SPEC.md`, `SpectralEstimator`, `SignalPreprocessor`, `WindowFunction`, and `HarmonicRegressor` public contracts. Exact package/report pins remain those in the accepted evidence and the current A2 decision/roadmap records; this proposal creates no replacement identity or historical interpretation.

## Open architectural decisions requiring approval

1. Approve observation-coordinate and warm-up semantics, including whether accepted synthetic source-coordinate mappings are the only fixture source.
2. Approve exact D choices (none, mean removal, linear OLS), and whether level and trend are ever separate restored components in one configuration.
3. Approve periodic Hann/Hamming as the taper convention and the zero/near-zero weight policy (no pointwise inverse).
4. Approve component eligibility defaults, CS1 `K` values, CS2 band, CS3 target fractions, numerical zero threshold, and the treatment of DC/Nyquist.
5. Approve whether RM3's explicit unsupported Nyquist status is acceptable or requires a separate TensorSpace API dependency proposal.
6. Approve RT4 semantics for smoothed signals: discrepancy only, never original-signal recovery.
7. Approve the bounded configuration inventory and whether any additional control is scientifically necessary before the protocol is frozen.
8. Approve artifact identity namespace, evidence-manifest requirements, tolerances, and independent-verifier ownership for each later milestone.

Until these decisions are approved and the protocol is explicitly frozen, all content remains a draft. Acceptance of FD5.0 design does not by itself authorize FD5.1 or later work.
