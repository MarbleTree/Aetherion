# Aetherion FD4 — Mixed and Irregular Signal Analysis

- **Version:** 1.
- **Status:** Frozen before FD4 experimental execution.
- **Starting accepted-main revision:** `801e3a20a6bcc092c1de6b1e402b08c5587d4b23`.
- **Working branch:** `draft/FD4`.
- **Authorization:** Bounded deterministic synthetic scientific research. Stop for architectural review after the candidate package. No forecasting, reconstruction pipeline, real-market data, TensorSpace API change, production/UI/API/database work, or automatic preprocessing selection.
- **Question:** How do known additive components remain attributable and distinguishable in finite mixed/irregular sequences under causal smoothing, local level/trend treatment, and finite windows? Outcomes are descriptive; no method is required or expected to outperform another.

## Accepted prerequisites and immutable inputs

Before FD4 execution, run FD3 corrected R2 and fixed-frequency supplement accepted-complete verification against their exact repository report copies. Pins:

| Package | Identity | Raw manifest SHA-256 | Report |
|---|---|---|---|
| FD3 corrected R2 | `aetherion.a2.fd3.finite-window-spectral-leakage-corrected.v2:0b77a8e4b0ed7a3562f06f4530d0c702a4ef7306dd2bf29d7d7b1ed1dfee8e3c` | `7c0a792f827dcbe65afe37e96bb7ed6061f1087f6ab67153d4591eb4c674a444` | `Aetherion/docs/evidence/FD3/FD3_SCIENTIFIC_REPORT_R2.md` |
| FD3 fixed-frequency supplement | `aetherion.a2.fd3.fixed-frequency-resolution-supplement.v1:bc1f9491be161dc99fcfb31c7537c68292ca4753acfa4f8f32e21b25ddb17025` | `75be083a1a4ceea1a0e44a960f3365473a07500778ab81d43c35a67b495b533d` | `Aetherion/docs/evidence/FD3/SUPPLEMENTAL_FIXED_FREQUENCY_RESOLUTION_R1.md` |

Require exact package identity, raw manifest digest, and accepted report associations. Record that FD1, corrected FD2, and CP2.4 are reused as accepted references where relevant; do not rerun their historical numerical campaigns. Do not modify accepted evidence.

## Signal and component definitions

All analytical coordinates `n` are integers. The real-valued signal is the exact sum `x[n]=L[n]+T[n]+P[n]+R[n]+D[n]`. Each component is retained separately, including components that are identically zero. `i` denotes the imaginary unit only in DFT definitions.

- Level: `L[n]=4` for level-bearing controls, otherwise `0`.
- Trend: `T[n]=s(n-o)` for trend-bearing controls, with coordinate origin `o=0`; `s` is explicitly supplied per control. Trend-free controls use `T[n]=0`.
- Periodic component `P_j[n]=A_j cos(2π f_j n + φ_j)`. Frequencies are cycles/observation, amplitudes are peak amplitudes, phases are radians at coordinate zero. Definitions are per control below; a component ID denotes one individual cosine, never their sum.
- Deterministic irregular component for all integer `n`:
  `R[n]=0.22 sin(2π n √2/17 + 0.23) + 0.13 cos(2π n √3/11 − 0.41) + 0.09 (((5n mod 13)−6)/6)`.
  The modulo is the nonnegative residue in `0..12`, including for negative `n`. This fixed structured sequence is not asserted to be white or frequency-free.
- Isolated disturbance: `D[n]=q` when `n=p`, otherwise `0`; sign `q` and coordinate `p` are specified per control. Disturbance is not folded into the irregular component.

Frozen analytical controls (unlisted component categories are zero):

| ID | N | Components |
|---|---:|---|
| A01 | 64 | `L`; P1 `(A=1.2,f=1/8,φ=0.20)`; P2 `(A=0.7,f=5.25/64,φ=−0.35)` |
| A02 | 64 | `T(s=+0.020)`; P1 `(1.2,1/8,0.20)`; P2 `(0.7,5.25/64,−0.35)` |
| A03 | 128 | P1 `(1.0,1/16,0.10)`; P2 `(0.6,5.25/128,−0.40)`; `R` |
| A04a | 64 | P1 `(1.0,3.25/64,0.25)`; P2 `(0.5,1/4,−0.30)`; `D(q=+2,p=0)` |
| A04b | 64 | As A04a, `D(q=−2,p=32)` |
| A04c | 64 | As A04a, `D(q=+2,p=63)` |
| A05 | 128 | `L`; `T(s=−0.012)`; P1 `(0.9,1/16,0.15)`; `R` |
| A06 | 128 | `L`; `T(s=+0.012)`; P1 `(0.9,1/16,0.15)`; `R`; `D(q=+2,p=127)` |
| A07 | 128 | `R` only; no designated periodic component |
| A08 | 64 | `L`; `T(s=−0.020)` only; no designated periodic component |
| A09 | 64 | `T(s=+0.020)`; P1 `(1.0,1/96,0.30)`; incomplete long-period cycle |
| A09b | 128 | As A09, with same physical `f=1/96` and same trend |
| A10 | 64 | `L` only, with `L=4`; no trend or designated periodic component |

A01 provides level plus periodic controls, A02 trend plus periodic, A03 periodic plus irregular, A04a-c periodic plus isolated disturbances at beginning/middle/latest, A05 level/trend/periodic/irregular, A06 full mixed, A07 irregular-only, A08 level/trend-only, A09/A09b trend-scale partial-cycle comparisons, and A10 constant-level-only controls. A01/A02/A04 contain bin-centered and off-bin tones. The long-period component is kept distinct from the actual linear trend.

## Exact analysis inventory

A primary configuration is `(control ID, smoothing method, level/trend treatment, taper)`. Analysis coordinates are exactly `0..N−1`; analytic signals and all causal smoothing warm-up values are evaluated from the frozen formulas at negative and nonnegative integer coordinates.

Methods are `identity`, `trailing_ma2`, `trailing_ma3`, `trailing_ma5`; for width `m`, `y[n]=(1/m)Σ(j=0..m−1)x[n−j]`. Treatment is applied after smoothing, independently within the matched N-observation window: `raw` (no projection), `mean_centered` (`r[n]=y[n]−mean(y)`), or `ols_linear_detrended` (`r[n]=y[n]−(a+b(n−n̄))`, least-squares fit to the N available window observations). The centered-coordinate fit uses `n̄=(N−1)/2`, `b=Σ((n−n̄)(y−ȳ))/Σ((n−n̄)^2)`, `a=ȳ`; the fitted intercept at coordinate zero is also recorded as `a0=a−b n̄`. There is no trend extrapolation.

The primary processing order is causal smoothing with analytic historical warm-up; take exactly coordinates `0..N−1`; fit and subtract the selected local treatment; multiply by the selected window; execute the TensorSpace forward estimator. Apply the same linear transformation, support, fit coordinates and weights to each retained component independently. This linear projection is defined even for zero-valued components. No future samples, circular warm-up, centered smoothing, interpolation, or dropped endpoint.

Tapers are `rectangular: w[n]=1`; `periodic_hann: w[n]=0.5−0.5cos(2πn/N)`; `periodic_hamming: w[n]=0.54−0.46cos(2πn/N)`. FFT length is exactly `N`, with no padding. One-sided TensorSpace bins are `k=0..floor(N/2)` at `k/N`; retain actual TensorSpace frequency and resolution values alongside expected coordinates. The forward DFT is unnormalized `X[k]=Σ(n=0..N−1)z[n]exp(−i2πkn/N)`. Interior positive bins are doubled for one-sided amplitude and energy; DC and even-N Nyquist are not doubled. Report raw coefficient and coherent-gain-corrected amplitude distinctly; coherent gain is `Σw/N`. Do not coherent-gain-correct Parseval energy.

Targeted analytical inventory: full 4×3×3 method/treatment/window bundles for A01, A02, A03 and A06 (144 configurations); plus one control-only configuration each for A04a/A04b/A04c/A05/A07/A08/A09/A09b: `(identity, raw, rectangular)` (8 configurations); plus exactly eight A10 configurations: `(identity, raw, rectangular)`, `(identity, raw, periodic_hann)`, `(identity, raw, periodic_hamming)`, `(identity, mean_centered, rectangular)`, `(identity, mean_centered, periodic_hann)`, `(identity, mean_centered, periodic_hamming)`, `(identity, ols_linear_detrended, rectangular)`, and `(identity, ols_linear_detrended, periodic_hann)`. These isolate raw level spreading, mean-centered equivalents, and selected linear-detrended equivalents without introducing trend or periodic components. Exact analytical total: **160 unique configurations**. The targeted subset is descriptive and is not a full Cartesian product for other controls.

The analytic component evaluation set is all component sequences present in each configuration plus `combined`; each uses exactly the same method, warm-up support, fitted projection, taper and FFT length. Each configuration has the five component categories `level`, `trend`, `periodic`, `irregular`, and `disturbance`; retain one row for each category, including zero-valued rows for absent categories, and separate periodic components into one sequence per declared tone. This gives six baseline TensorSpace evaluations per analytical configuration plus one additional evaluation per periodic tone beyond the first. Thus the analytical component-level evaluation inventory is exactly 1,071 (160×6 plus 111 extra periodic-tone evaluations). Fixture demonstrations use observed combined fixture sequences without inferred component attribution, adding eight combined-sequence evaluations. Total TensorSpace forward evaluations are exactly 1,079. No aliasing or component merging is allowed.

## Attribution, detection and measurements

For each source component, retain the original unsmoothed component, causally smoothed component, removed component, residual, weighted, and FFT-input samples. Since treatment is applied after smoothing, independently check `smoothed=removed+residual` sample-by-sample; retain and independently verify original component samples separately against their frozen definitions. Mean-centered residual sum and OLS residual sum and centered first moment are checked independently. Record mean, fitted intercept at zero, centered intercept, slope, coordinate origin, fit support, and diagnostics. Removed samples remain available for future reconstruction research but are not extrapolated.

For every transformed component and combined sequence, retain raw TensorSpace complex coefficients and independently computed direct-DFT coefficients. Verify complex additivity bin-wise: `Xcombined=ΣXcomponent`. Energy is not additive: independently report each component energy and the cross-term residual `E(combined)−ΣE(component)`, where `E=Σ|X[k]|²/N` over the full spectrum reconstructed by real-signal conjugate symmetry (equivalently time-domain weighted energy). Keep pre-taper residual energy distinct from post-taper weighted energy. Verify full energy/cross-term reconciliation; DC and oscillatory partitions are separate. No amplitudes or energies are described as additive.

For designated periodic components, report known physical frequency, frequency-estimation error (assigned detected-bin frequency minus physical frequency), direct-frequency coefficient evaluated at the exact physical frequency, assigned detected-bin frequency, peak amplitude, amplitude error and retention, detected-peak separation when a pair applies, wrapped phase error in `[-π,π)`, component-neighborhood energy, complex non-target contamination ratio, and detection/resolution description. Off-bin physical and detected-bin frequencies are separate fields. For amplitude/detection, assign the greatest-amplitude positive-frequency bin within `1/N` of the physical frequency; ties go to the lowest bin. A detected peak is a local maximum of non-DC one-sided magnitude with strict-left/non-strict-right tie handling; unmatched peaks are detected local maxima not within one observation-bin spacing `1/N` of any designated periodic frequency. Report the count, not a significance claim. A component is `detected` when the maximum within `1/N` of its physical frequency is greater than zero; otherwise `not_detected`. For resolution and peak separation, assign the greatest-amplitude local maximum within `1/N` of each physical frequency (ties go to the lowest bin). Detected-peak separation is the absolute difference between assigned local-maximum frequencies, unavailable if either peak is unavailable or both targets map to one bin. Resolution is `resolved` only when their independently assigned local maxima are distinct and the minimum intervening magnitude is `≤0.7071067811865476` times the smaller peak; otherwise `unresolved`. With fewer than two periodic components, separation is not applicable and resolution is `not_applicable`. These classifications are descriptive, not pass/fail criteria.

Frequency-estimation error is assigned detected-bin frequency minus physical frequency. Component amplitude retention is measured coherent-gain-corrected amplitude at that assigned bin divided by input component amplitude; amplitude error is that corrected amplitude minus input amplitude. Zero denominator is unavailable with reason. Complex contamination ratio is `|Xcombined[k*]−Xtarget[k*]|/|Xtarget[k*]|` at the assigned bin, unavailable when the target coefficient magnitude is zero. Wrapped phase error is the wrapped difference between the combined signal's measured coefficient and the isolated target-component measured coefficient at that same bin; it quantifies interference, not a phase estimate from real observations. Phase is unavailable when either coefficient magnitude is `≤1e−12·max(1,max|FFT input|)`. Component-neighborhood energy uses positive-frequency bins within `2/N` of physical frequency, with DC excluded; report the actual bin set and denominator. Endpoint disturbance retention is the disturbance contribution's weighted value at its coordinate divided by its pre-taper disturbance value; unavailable if the source disturbance value is zero. Distinguish total, background, and isolated disturbance values.

For the constant-level-only A10 and level-plus-periodic A01 controls, independently check `DFT(Lw)=L·DFT(w)` for every bin. Record DC amplitude/energy, non-DC energy of the isolated constant-level component, apparent low-frequency peak, periodic amplitude/phase errors, and contamination under raw/mean-centered/OLS treatments. Mean removal is not presumed to remove trend leakage.

## Independent numerical checks and fixed tolerances

Use `ε=2⁻⁵²`. Direct complex DFT coefficient and complex additivity tolerance: `64 ε N max(1, Σ|z[n]|)` evaluated from relevant FFT input. Sample reconciliation and OLS moments use `64 ε N max(1, Σ|x[n]|)`. Energy/Parseval/cross-term tolerance: `64 ε N max(1, Σx[n]²)` on the relevant pre- or post-taper sequence. Window and formula checks: absolute `2e−14`. Frequency coordinates: `4 ε max(1,k/N)`. Direct-frequency coefficients use the independently summed complex exponential definition and tolerance `64 ε N max(1,Σ|z[n]|)`. Fixed `1e−12·max(1,max|r|)` tolerance for mean or centered OLS first-moment residual checks; OLS slope/intercept reference differences `1e−12·max(1,max|y|)`. Phase comparisons use wrapped difference. Check every coefficient and sample; do not widen tolerances after execution.

Mandatory acceptance checks include exact control/configuration/component inventories; finite input/output and serialized numeric values; causal matched smoothing support; exact window weights and normalization; stable local OLS fits; component removed/residual reconciliation; residual projection moments; actual TensorSpace dimensions and frequency semantics; TensorSpace-versus-direct DFT coefficients; direct-frequency coefficients; component additivity; energy, Parseval and cross-term reconciliation; DC/Nyquist conventions; independent recomputation of detection, resolution, contamination, amplitude, phase and endpoint statuses; and the analytical constant-window identity. Numerical acceptance does not require favorable scientific outcomes. Undefined phase, zero denominator, and inapplicable resolution use explicit nulls plus reason/status; never substitute zero.

## Accepted mixed-fixture demonstrations

Use L10, L11, L12 and L13, at baseline eligible source coordinates 400–431 (N=32), with exact source-row, availability, accepted source identity, fixture-manifest identity/digest, source checksum, and valid historical warm-up associations. For each fixture use exactly two configurations: `(identity, raw, rectangular)` and `(trailing_ma5, raw, rectangular)`, so the fixture demonstration adds **8** configurations and total primary inventory is **168**. Retain the actual preceding four eligible observations for MA-5. L10 is trend+periodic, L11 periodic+irregular, L12 trend+periodic+irregular+impulses, and L13 fixed-level+irregular according to accepted source-family declarations. Frozen accepted CP2.4 baseline associations are:

| Fixture | Source CSV SHA-256 | Dataset/source identity | Segmented manifest identity | Segmented manifest SHA-256 |
|---|---|---|---|---|
| L10 | `898b8c0b7346ee70b851336f67af0ca428d92a0689e6695fb2c5c36ac32b21c1` | `aetherion.a1.historical-import.v1:d486b370fa8064cdd69a51171149423c235d23100f4448d256316efe67a5ed18` | `aetherion.a2.segmented-manifest.v1:faccfdf8f7a36ec4281323435bb2df0a0dc02c4826c2435e931ccc10d56daa3f` | `e42a87fffeb633867776ad855ffb4c947fe68b72fb4208747d637322291ad301` |
| L11 | `ad3413a6962af02dcf6853237376f268153adaeca706578a309e73c3d0e526be` | `aetherion.a1.historical-import.v1:dcaea9d02e9e14f081ccb16b98143fd08a036ac0f354c44eef243e388cd3ff27` | `aetherion.a2.segmented-manifest.v1:df0d509fb8208bee00bb98d4547ac836b166b06f97bf3401d4bb7104b1301305` | `d6598f494404685a824025f037df84a905eb2dfc890bebd5e2796bcc5974937c` |
| L12 | `0ad97b52fa9cf508883c7a286e3808469e82b28a033cba87c53e1beb7e23583c` | `aetherion.a1.historical-import.v1:ed9fce4569802037515d8065bed0a08f2e8afc427851aa51bc0e563e4f480e5d` | `aetherion.a2.segmented-manifest.v1:fdedf30fae1cc3f6623354c38f5d7b1199104690ed9324959021cb94453733e2` | `597160da503bc84d778760bf95b3c5400b633671ab210988cee11def5d81abaa` |
| L13 | `70613003243a66dfe36ce9edd3dd00368c305e1bde6f7b8311949e6cb8557469` | `aetherion.a1.historical-import.v1:88e8d80edb0ad3b2e5da2776747579020ae72ea95cafd28646e15b726400601a` | `aetherion.a2.segmented-manifest.v1:78a8fb7f1e5d71a60289d811b29ce2a1721641af1f687c5345674e6e925bcf3d` | `ae41281e155d359d2d1852f54fe0786951fbb2d03ffece93c099609fe3c60882` |

Verify all accepted association fields from committed fixture/source manifests and accepted CP2.4 evidence before deriving fixture rows. Do not infer ideal components from rounded fixture observations: preserve exact accepted analytical component values only where source definitions exist, and label rounded observed fixture values separately. If a family lacks a declared component/source association, record the exact blocker and exclude only that fixture; do not invent values or provenance.

## Evidence deliverables

Package `Aetherion/research/fd4/results-r1/` has deterministic gzip CSV (UTF-8/LF, invariant binary64, `\N` nulls, fixed ordering), exact row keys and headers, raw and decoded SHA-256/byte counts, recursive finite-number checks, and manifest-bound chart sources/report copy. Required tables: `control_inventory.csv.gz`, `series_samples.csv.gz`, `spectra.csv.gz`, `component_metrics.csv.gz`, `fit_metrics.csv.gz`, `energy_metrics.csv.gz`, `peak_metrics.csv.gz`, `fixture_provenance.csv.gz`, `numeric_validation.csv.gz`. Exact key inventories and nullable/numeric field contracts are frozen by the verifier and tested after digest rebinding.

Produce eight deterministic SVG charts with exact sources: (1) `component_decomposition.svg` ← control inventory and series samples; (2) `level_window_dc_spreading.svg` ← spectra/component metrics; (3) `trend_detrending.svg` ← fit metrics/spectra; (4) `smoothing_mixed_components.svg` ← series samples/component metrics; (5) `complex_component_attribution.svg` ← spectra/component metrics; (6) `irregular_peak_distinguishability.svg` ← peak metrics/spectra; (7) `disturbance_endpoint_sensitivity.svg` ← series samples/component metrics; (8) `accepted_mixed_fixtures.svg` ← fixture provenance/series samples. Use cycles/observation consistently, separate DC where needed, and label ground truth, measured spectra, and descriptive classifications distinctly. Visualize combined values and components without implying additive magnitudes or energy.

Include the byte-exact scientific report copy at `Aetherion/docs/evidence/FD4/FD4_SCIENTIFIC_REPORT_R1.md`. Manifest identity binds frozen expectations Git revision/blob, exact implementation Git-object provenance, accepted prerequisite identities/digests, artifact/key inventory, schemas, raw and decoded digests, chart-source bindings, report path/bytes/digest, primary configuration count, component-evaluation count, and independently recomputed numerical statuses. Verifier rejects a report or artifact mismatch and any independently recomputed failed mandatory check. Add digest-rebound negative tests for wrong fitted trend, removed-component samples, component additivity, energy cross terms, peak/contamination measurements, and historical support.

## Scope and limits

No inverse estimate is a TensorSpace API result; any inverse/selected component reconstruction remains research-reference-only and is out of scope. Ground-truth attribution is an experimental validation instrument, not an algorithm for observed or market data. Findings characterize only these declared finite deterministic controls and eligible selected fixtures. Do not claim white irregular noise, universal trend truth, preprocessing superiority, general resolution, forecasting, extrapolation, denoising, investment, or production performance. Preserve all original FD1–FD3 evidence. Roadmap, decision log and migration log must record verification, unresolved issues and the stop-before-acceptance/FD5 boundary.
