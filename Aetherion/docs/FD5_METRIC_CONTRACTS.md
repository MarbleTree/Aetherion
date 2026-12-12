# Aetherion FD5.0 — Metric Contracts

**Status: architecture approved in principle; final protocol approval pending.** These contracts remain proposed, not frozen or implemented. FD5.0 performs no metric computation. Any future numerical run must freeze the exact metric version, domains, support, tolerances, flat/phase/turn definitions, and status vocabulary before outcomes.

**Acceptance update:** FD5.0 is accepted at `952d8074fb242c69c5c96a13695f1846685045a9`. The broader FD5 metrics remain proposed for later milestones; FD5.1's exact pointwise metrics, tolerances, schemas, and statuses are frozen only in `FD5_1_FROZEN_PROTOCOL.md`.

## 1. Common metric record and support rules

Every metric result is keyed by `(study, fixture/source, support, transform, removed-component method, taper, selector, reconstruction track, reconstruction method, metric ID/version)`. It records target and estimate representation IDs, units, ordered support key/hash, coordinate origin, observation count, numerator, denominator, tolerance/threshold, output value, availability status, and a reason when null.

Availability states are `available`, `unavailable_zero_denominator`, `unavailable_unresolved_phase`, `unavailable_missing_operand`, `unavailable_incompatible_domain`, `unavailable_incompatible_support`, `unavailable_insufficient_samples`, `unavailable_rank_deficient`, `unavailable_unsupported_endpoint`, `not_applicable`, and the RT4-specific `not_applicable_tapered_domain`. A numerical failure is separately `failed` with explicit code/message. A status may not be converted to zero, omitted, or success-shaped output. All metric numerators and denominators must be finite. Comparisons use exact common support; nested supports get separate cohort IDs, not a silently shortened intersection.

The target domain is declared per track:

- RT1 errors compare `What` to tapered residual `W` (units of input signal).
- RT2 errors compare `Rhat` to untapered residual `R`.
- RT3 errors compare `Shat=D+Rhat` to transformed signal `S`.
- RT4 errors compare to original `P` only on compatible common support. For smoothed transforms, RT4 is a transformed/original discrepancy and not reconstruction of `P`.

## 2. Numerical reference tolerances and phase

Let `ε=2⁻⁵²`, length `N`, and for the relevant real input `x`, `A=Σ|x[n]|`, `E=Σx[n]²`. Proposed inherited absolute references are:

- Direct DFT coefficient and inverse sample: `τx=64 ε N max(1,A)`.
- Parseval/time-vs-frequency energy: `τE=64 ε N max(1,E)`.
- Representation additivity/reconciliation uses the corresponding operand scale and the same fixed coefficient/sample/energy form.

The exact operand and threshold are recorded for every check. Do not compare thresholds from unlike units/domains, and never widen them after observing results. These are numerical validation tolerances, not scientific-effect thresholds.

For spectral coefficients, `τX=64 ε N max(1,Σ|x[n]|)` is the numerical-availability threshold; it is not a detection/significance threshold. For phase, wrap a difference as `wrap(θ)=((θ+π) mod 2π)−π`, with the canonical range `[-π,π)`. Phase is unavailable when either compared coefficient magnitude is `≤τX`; do not encode unavailable phase as zero. For synthetic known-component controls, reference phase is at the declared coordinate origin. RM3 reports phase centered at `u=n−(N−1)/2`; convert it to the declared origin before error calculation: `φ_origin=φ_center−2πf(N−1)/2`, then wrap the difference. For a translated support, compare after the analytically expected origin rotation or retain raw phase and report rotation separately. For arbitrary observations, report coefficient phase descriptively, not error against unknown ground truth.

## 3. Pointwise reconstruction errors

For matched target `x[n]` and estimate `x̂[n]` on exact support `I`, `|I|=M`:

- `MAE = (1/M) Σ_I |x̂[n]−x[n]|` (input units).
- `RMSE = sqrt((1/M) Σ_I (x̂[n]−x[n])²)` (input units).
- `MaxAbsError = max_I |x̂[n]−x[n]|` (input units).

Report all three plus `M`, support key/hash, target/estimate representation and domain. A missing sample cannot be silently omitted. If `M=0`, each metric is unavailable with `unavailable_insufficient_samples`. MAE/RMSE/max error do not have a universal selected-component acceptance threshold; report actual results with binary64 precision and compare only matched domains/supports. CS0 must meet its independently frozen direct inverse tolerance. Relative L2 error, when included as a supplementary quantity, is `||x̂−x||₂/||x||₂`; it is unavailable when `||x||₂=0`, not zero or infinity.

## 4. Spectral energy and selection accounting

The transform input is explicitly `R` (rectangular spectrum) or `W` (tapered spectrum). Full-spectrum Parseval energy is `E_X=(1/N)Σ_(k=0..N−1)|X[k]|²`. For a one-sided real representation, define `q_k=1` at DC and even-N Nyquist, `q_k=2` for interior positive bins, and `q_k=0` for no odd-N Nyquist. Then `E_X=(1/N)Σ_(k=0..floor(N/2))q_k|X[k]|²`.

- **Selected spectral energy retention:** `ρ_sel=E(selected eligible groups)/E(all eligible groups)`. Report numerator and denominator. DC and Nyquist excluded by a selector remain separately accounted and must not disappear from full-signal energy summaries.
- **Total reconstruction energy retention:** `ρ_total=E(selected reconstruction)/E(declared target representation)`. This is not the same as selected spectral energy fraction when groups interfere in a finite window; retain both quantities separately.
- **Unselected/residual energy:** compute from the complement of the full selected conjugate-paired bins, and also compute time-domain residual energy `Σ(target−reconstruction)²`. Reconcile where algebraically applicable; do not claim independent component energies add to combined energy.
- **CS4 coverage:** record requested known-component count/IDs and exact frequencies, exactly representable FFT-bin count/IDs, selected count/IDs, unrepresented off-bin IDs, numerically ineligible representable IDs, and `complete`/`partial`/`unavailable` coverage status. `complete` requires a nonempty request with all components exactly representable and selected; `partial` requires at least one selected and one unrepresented or numerically ineligible request; `unavailable` means none is selected, including an all-off-bin request. Empty requests are invalid. Off-bin frequencies are never rounded. Coverage is synthetic-only and not an amplitude-recovery score.

If denominator is zero, ratio is null with `unavailable_zero_denominator`; if eligible energy is zero but total energy is nonzero due excluded endpoint components, report `zero_eligible_energy` and the excluded energy, not 0% as a meaningful component-selection result. Ratios greater than one are retained when the defined finite-window numerator/denominator permits them; no clamping.

## 5. Component amplitude and phase

For a known synthetic sinusoid `A cos(2πf n+φ)` with explicit `A>0`, report `amplitudeError=Â−A` (input units), absolute error, relative error only if `A≠0`, and wrapped phase error `wrap(φ̂−φ)` (radians). FFT-bin amplitude uses the inherited one-sided normalization from raw coefficients: `|X[0]|/N` at DC, `2|X[k]|/N` at interior bins, and `|X[N/2]|/N` at even Nyquist. Preserve the exact amplitude definition and support; taper-corrected amplitude is a separate estimate and not an inverse coefficient.

For off-bin tones, the nearest-bin amplitude is not physical amplitude recovery. Report (1) measured nearest-bin frequency and its error, (2) bin coefficient/amplitude, and (3) direct-frequency complex projection at the known `f`, each with a separate method/unit/status. Do not label assigned-bin estimates as exact physical amplitudes. Direct-frequency coefficient is `C(f)=Σ x[n] exp(−i2πfn)` on the exact support; it is not an FFT bin unless `f=k/N`.

A measured component amplitude/phase error is available only for synthetic controls with declared component truth and a predeclared association. For arbitrary observations, truth error is unavailable; observed bin magnitude/phase can still be described. At zero/near-zero amplitude phase is unavailable. Signed-frequency branch conventions and negative real response do not imply a physical π-shift independent of the chosen origin.

RM3 amplitude and phase use fit coefficients in the centered coordinate: `Â=hypot(a,b)`, `φ̂=atan2(−b,a)` for `A cos(2π f u+φ)`, `u=n−(N−1)/2`. Report fit residual separately from direct DFT component amplitude.

## 6. First- and second-difference dynamic fidelity

For target `x[n]` and estimate `x̂[n]`:

- `Δx[n]=x[n]−x[n−1]`, `n=1,...,N−1`; `Δ²x[n]=Δx[n]−Δx[n−1]`, `n=2,...,N−1`.
- **First-difference error:** `MAE_Δ=(1/(N−1))Σ|Δx̂−Δx|` and `RMSE_Δ=sqrt((1/(N−1))Σ(Δx̂−Δx)²)`, input units/observation.
- **Second-difference error:** analogous MAE/RMSE over `N−2` points, input units/observation².
- Derivative/difference directions use sign of differences with flat tolerance `τflat=64 ε max(1,max_n|x[n]|,max_n|x̂[n]|)`. A difference `>τflat` is positive, `<−τflat` negative, otherwise flat. Report the full 3×3 direction confusion counts for `−/flat/+`, denominator and support.
- **First-difference direction agreement:** exact same nonflat sign divided by points where both target and estimate are nonflat. Report flat/flat concordance separately and points where only one is flat. If no jointly nonflat points, agreement is null with `unavailable_insufficient_samples`; do not score two flat series as 100% dynamic agreement.
- **Second-difference direction agreement:** same rule on `Δ²`, with its own scale-derived `τflat2=64 ε max(1,max|Δx|,max|Δx̂|)`.

At least two common samples are needed for first differences and three for second differences. Report counts and availability; do not bridge support gaps or use wrapped endpoints. These are finite-support descriptive comparisons, not evidence of stochastic signal quality.

## 7. Turning-point detection and displacement

Turning points are defined from the first-difference sign sequence after classifying `−/flat/+` by `τflat`. A positive-to-negative transition is a local maximum; negative-to-positive is a local minimum. A flat run between opposite signs creates one turning event at the midpoint coordinate of the flat run (if midpoint is half-integral, preserve it as a numeric observation coordinate); same-sign transitions across a flat run do not create a turn. A turn at a support boundary is not inferred because both sides are required.

Match target and reconstructed turns separately by polarity using one-to-one, order-preserving matching, with the fixed proposed maximum displacement of **one observation, inclusive**. Optimize lexicographically: (1) maximize the number of valid polarity-compatible matches within tolerance; (2) among maximum-cardinality matchings, minimize total absolute coordinate displacement; (3) break remaining ties deterministically by the lexicographically earliest sequence of `(target coordinate, reconstructed coordinate)` pairs. Report target/reconstructed counts, matched/missed/extra counts, match threshold, signed/absolute displacement (observations), polarity, and support. Do not match unlike polarities. If no target turn exists, precision/recall-like ratios are unavailable with explicit zero-denominator reason; do not report perfect accuracy. This metric describes located turning points only and does not imply a forecast.

## 8. Endpoint value and slope error

For an aligned support with at least two observations:

- Endpoint value error: `e_v=x̂[N−1]−x[N−1]`, units of input.
- Backward endpoint slope is one-step difference `s_end=x[N−1]−x[N−2]`, units input/observation; slope error is `ŝ_end−s_end`.
- Report absolute errors, target and estimate values/slopes, support and exact local/absolute coordinate mapping. For endpoint disturbance fixtures, also report disturbance contribution and taper weight separately.

With `N<2`, slope is unavailable; endpoint value still requires an observed target and estimate. Endpoints are not discarded because a Hann weight is zero. RT1 endpoint errors compare to `W`; RT2 to `R`; RT3 to `S`; RT4 to `P`, under their own domains. No divide-by-window correction is permitted. A taper zero at an endpoint is a property of the RT1 target and is not an absent observation.

## 9. Window-length and endpoint sensitivity

Sensitivity is reported as a paired descriptive difference, never as a significance test or method-selection objective.

- **Window-length sensitivity:** for the A09/A09b common formula, report `Δmetric=metric(N=128)−metric(N=64)` under identical physical frequency, trend, preprocessing, taper, selector, method, unit and settings. Compare supports as nested cohorts; compute common-prefix sample metrics only on the exact first-64 intersection and full-support metrics separately. Include `N`, bin spacing `1/N`, selected bin/frequency and support hash. A denser FFT grid is not a resolution improvement claim.
- **Endpoint-shift sensitivity:** compare A09 windows on absolute coordinates 0–63 and 1–64. Report signed/absolute differences in metric values, per-point support overlap, `N`, window weights at corresponding source coordinates, and expected DFT phase rotation. Metrics whose support or local trend fit changes are explicitly labeled as changed-support/context sensitivity, not a pure endpoint-only effect.
- **Disturbance position sensitivity:** compare A04a/b/c's first/interior/latest disturbance position, report exact disturbance coordinate, `w[p]`, weighted contribution `q w[p]`, and reconstruction/endpoint metrics. These are three deterministic controls, not a random endpoint sample.

Relative sensitivity `|m₂−m₁|/|m₁|` is reported only when `m₁≠0`; otherwise null with reason. A metric cannot be compared if units, target domains, or representations differ. Missing metric status on either side makes paired sensitivity unavailable; no imputation.

## 10. Model complexity and fit diagnostics

Report representation complexity in both distinct selected real components and real degrees of freedom:

- DC: one real coefficient.
- Interior conjugate pair: two real coefficients (cosine and sine).
- Even-N Nyquist: one real coefficient.
- RM3: one intercept plus two parameters per interior frequency; include only parameters actually fitted and state `rank`, `parameterCount`, residual degrees of freedom, solver, singular values/condition diagnostics and failure policy.
- Explicitly restored `D`: report its retained parameters separately (mean: one; linear level/trend: intercept and slope as represented). Do not count the same trend/level as both a fitted RM3 coefficient and restored D.

Complexity does not rank or optimize methods. Rank-deficient/ill-conditioned fits remain visible, are not assigned a lower-complexity success, and cannot contribute a fit metric as if valid. Use the existing TensorSpace `HarmonicRegressor` policy exactly: normalized-design numerical rank threshold `max(N,p)·ε·σmax`, where `p` is parameter count; reject unless numerical rank equals `p`. Compute `κ=σmax/σmin`; under `IllConditioningPolicy.Reject`, reject when `κ>1/√ε=67,108,864` (strict greater-than; equality is accepted). Record `σmax`, `σmin`, `κ`, threshold, rank and failure code. Do not use `AllowWithWarning`, regularization, or post-outcome threshold changes. The fitter always includes an intercept and supports only `0<f<0.5`; DC is the intercept, and Nyquist fits are unavailable/unsupported rather than silently omitted.

## 11. Synthetic truth versus arbitrary-observation availability

| Measure | Synthetic known controls | Arbitrary observations |
|---|---|---|
| MAE/RMSE/max, differences, endpoint errors | Available on matched declared truth support | Available only when a defined observed target is compared with a reconstruction of compatible domain/support. |
| Spectral energy/selection accounting | Available from the finite generated control | Available from the measured input spectrum; interpretation is descriptive. |
| Component amplitude/phase error | Available only for declared component truth and fixed matching policy; off-bin limitations remain explicit. | Ground-truth error unavailable. Descriptive coefficient amplitude/phase may be reported. |
| Turning-point displacement | Available relative to declared signal's detected turns | Available only between observed-series and reconstruction turns; no true future turns or predictive meaning. |
| Window-length/endpoint sensitivity | Available for exact same synthetic formula and declared nested/shifted support | Available only for matched observed coordinates; changed cohorts and source revisions are incompatible. |
| Model complexity/rank | Available from exact selector/fitter configuration | Available from the same declared fit configuration; it is not evidence that selected terms are real physical components. |

## 12. Proposed evidence schema requirements

For architectural review, propose manifest schema ID `aetherion.a2.fd5.reconstruction-study.v1`, version `1`, in `Aetherion/research/fd5/results-r1/analysis_manifest.v1.json`; proposal report copy path is `Aetherion/docs/evidence/FD5/FD5_SCIENTIFIC_REPORT_R1.md`. These names and IDs are not frozen or implemented. The exact artifact set is: `study_configurations.csv.gz` (122 unique configuration rows), `representation_samples.csv.gz`, `spectral_coefficients.csv.gz`, `selection_components.csv.gz`, `reconstruction_samples.csv.gz`, `metric_results.csv.gz`, `fit_diagnostics.csv.gz`, `fixture_provenance.csv.gz`, `numeric_validation.csv.gz`, and the manifest-bound deterministic SVG inventory declared by the frozen protocol. The reconciled inventory is 71 unique forward spectra, 122 selector results, 262 method outputs (RT1=99, RT2=139, RT3=24), and 262 derived RT4 records (225 available, 24 incompatible-domain, 13 not-applicable). All variable-length table counts are derived from the exact keyed inventory, independently verified, and pinned in the manifest; no missing or extra rows are permitted.

Every record requires a deterministic primary key and explicit representation/domain, support key/hash, coordinate origin, units, method/config IDs, numeric status/reason, source provenance and applicable denominator/tolerance. CSV artifacts are gzip with decoded UTF-8/LF, invariant numeric text and `\N` nulls; reject NaN/Infinity and noncanonical values. The JSON manifest is deterministic UTF-8/LF, with stable field ordering/canonical identity material, safe relative paths, exact raw and decoded hashes/lengths, exact unique inventory, row counts, source tables and chart-source mappings. SVGs are deterministic, with exact table associations. Manifest identity binds the frozen expectations Git blob, all accepted prerequisite package identities/digests and exact report paths/bytes/digests/lengths, fixture row/source identities, TensorSpace and research implementation Git-object provenance, package/dependency versions, all artifact digests and the exact report-copy bytes. Scientific identity excludes operational timestamps and machine-specific absolute paths.

Verifier modes are distinct: package-only validates package contents and records prerequisite pins as recorded; accepted-complete additionally verifies exact approved report-copy associations and accepted prerequisite gates when authorized. Corruption tests cover identities, raw/decoded hashes and lengths, missing/extra rows/files, nonfinite values, status/denominator manipulation, chart-source mismatch, unsafe paths, report mismatch, source fixture association and Git-object provenance. No evidence package or output artifact is created in FD5.0.

The F1–F7 revisions are accounted for in keyed evidence: canonical configurations are independent of RM/RT branches; unique spectra, selector results, method outputs, RT4 comparisons, cohort memberships and reused records are distinct; G2 has matched no-removal/mean/linear RT outputs; CS4 records coverage and exact-bin limitations; F4/F5 retain their frequency-source and transformed/original-domain distinctions. Turning-point matching maximizes cardinality before minimizing displacement. These schemas and counts remain proposed and require approval before freeze.

## 13. Acceptance and adversarial requirements

The verifier independently recomputes metric operands, support joins, units, null reasons, denominators, energy weights, wrapped phases, flat classification, turn matching, endpoint coordinates, sensitivity comparisons, complexity and fit rank/status from preserved source rows and coefficients. It rejects non-finite numbers, unsupported domains, silently dropped samples, relabeled estimates, altered report/chart bindings, or status tampering after digest rebinding.

Adversarial checks include zero/constant signals; all-flat direction cases; one-sided flat differences; opposite polarity turns; equal-cost turn matches; no target turns; zero selected energy; taper with zero/near-zero endpoints; shifted coordinate origin; odd-N/no-Nyquist; even-N Nyquist; direct off-bin frequency; selected conjugate-pair mismatch; wrong energy factor of two; zero denominator; missing support coordinate; nested-vs-common support mismatch; short `N`; rank-deficient duplicate frequencies; excluded trend restored twice; and a smoothed series mislabeled as original reconstruction.
