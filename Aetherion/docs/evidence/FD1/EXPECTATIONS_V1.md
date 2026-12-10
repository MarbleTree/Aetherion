# Aetherion FD1 — Frozen FFT Mathematical Controls and Initial MA-2 Comparison

- **Version:** 1
- **Status:** Frozen before FD1 experiment execution. No FD1 numerical result has been inspected.
- **Starting accepted-main revision:** `d503c9e3a6e4819e21dd6957ba1f95481b91f293`.
- **Working branch:** `draft/FD1`.
- **Authorization:** FD1 is authorized as a bounded synthetic frequency-domain investigation. FD1 stops for architectural review; it does not authorize FD2, forecasting, production/UI/API/database changes, or TensorSpace API changes.
- **Scope:** mathematical controls, descriptive Identity-versus-trailing-MA-2 comparisons, and one predeclared common-coordinate demonstration from accepted synthetic baseline fixtures. No real-market data, prediction, significance, or signal-quality claim.

## Accepted prerequisite pins and fixture associations

The accepted CP2.4 R1 package is pinned by analysis identity `aetherion.a2.long-history-cp2-4-cross-family-synthesis.v1:bff16e73febd84bab6fdddbe34c5823620b0f48fcd09467cc253fdf0ec8baaad`, raw manifest SHA-256 `23d1d738a724a1b5de4e156cf8bc97430f5936e9caf5063246164066d84a05c1`, and exact report SHA-256 `9623008885e40ad659e977ced5e9bd8dd30a82c1a7b66451c88b297769dcaa3b` (10,003 bytes). Before this freeze, the repository's existing verifier passed pinned `accepted-complete` report-associated verification; its result explicitly records that historical prerequisites were validated as recorded evidence, not freshly rerun.

The selected historical inputs are the committed accepted source fixtures `L04.csv`, `L05.csv`, and `L06.csv`, baseline only. Their byte SHA-256 values are respectively `060ad968f29b4127f71742ab205da2e4e90cf76eb6431f102ce8c042ad90387f`, `267950511f8382902ecbd5bbe417f935d4b08fa7798689586c61544296f1380a`, and `8920c3b7706f17a36589c6389ebed1ffcd1f04b07109ce9516c8ec5e51ca691a`. These match the accepted CP2.4 `scope_inventory.csv.gz` baseline source checksums and frozen fixture manifest entries. The frozen fixture manifest SHA-256 is `707ed89d9c4bf32232cbe62b42bde983ab0be0258a72d4f711a8a8a22f907aaa`; the source evidence manifest SHA-256 is `de2cf7ed9319b7a614a9dc9ab8ffcb782683f8030aa09c27698d9ffc7bcaae65`; and the accepted session-date list SHA-256 is `9bc40a62507b6cccd2afbcf47d6018ab847da653c43a2be2eef9fb9ea37463e6` (517 scheduled sessions). The CP2.4 report copy and accepted fixture files are read-only inputs and must remain byte-identical.

For each fixture demonstration, use only `Close` from scheduled-session ordinals **400 through 439 inclusive** (N=40), map ordinal `s` to the corresponding accepted source-fixture CSV record (header is record 1; ordinal 0 is record 2), and retain its exact date and `DataAvailableAtUtc`. The MA-2 warm-up at ordinal 399 is the preceding value from that same accepted fixture. No missing-value interpolation, date-spacing substitution, circular wraparound, or future observation is permitted. Identity and MA-2 results are compared on exactly ordinals 400–439. These are rounded finite historical fixture values; they are not exact mathematical controls.

## Frozen mathematical conventions

- Coordinate is integer observation index `n`, unit observation spacing; frequency is cycles/observation `f`, angular frequency is radians/observation `ω=2πf`.
- Forward DFT is unnormalized: `X[k]=Σ(n=0..N-1) x[n] exp(-i 2πkn/N)`. Inverse convention is `x[n]=(1/N)Σ(k=0..N-1) X[k] exp(+i 2πkn/N)`.
- Preserve the DC term. Input is real-valued. Use the complete complex spectrum. Signed bin frequency is `k/N` for `k≤floor(N/2)` and `(k-N)/N` otherwise; even-N `k=N/2` is the unique Nyquist bin. Derive the one-sided spectrum at `k=0..floor(N/2)`.
- Rectangular window, no taper, no zero padding, no detrending, no interpolation, and no component selection. TensorSpace's native forward transform is explicitly unnormalized; therefore its complex coefficients need no forward rescaling.
- One-sided amplitude is `|X[0]|/N` at DC; `2|X[k]|/N` at interior positive bins; and `|X[N/2]|/N` for even-N Nyquist. Odd N has no Nyquist bin. Phase is `arg(X[k])`; report unavailable where amplitude is at or below `1e-12 × max(1, max_n |x[n]|)`. Wrapped phase differences lie in `[-π,π)`.
- Define two-sided spectral energy per bin as `|X[k]|²/N`; Parseval is `Σ|x[n]|² = Σ|X[k]|²/N`. Define time mean-square power as `Σ|x[n]|²/N`; one-sided power per bin is `|X[k]|²/N²` at DC/Nyquist and `2|X[k]|²/N²` at interior bins, so its sum equals mean-square power.
- All component reconstructions use every full-spectrum bin with the stated inverse sum; no bins are selected or omitted. Relative L2 error is unavailable when input L2 norm is zero. Energy ratios are unavailable for zero-energy input and otherwise report the explicit zero/nonzero case.

## Frozen implementation and independent reference

TensorSpace `TensorSpace.SignalProcessing.Spectral.SpectralEstimator` is the forward FFT implementation under investigation. Its source constructs `MathNet.Numerics.IntegralTransforms.Fourier.Forward(..., FourierOptions.NoScaling)` and returns complex coefficients only for nonnegative bins; it does not expose a public full-spectrum API or inverse FFT API. FD1 will use this unchanged public estimator and its rectangular-window input. For real inputs, negative coefficients are reconstructed by conjugate symmetry and checked against the direct DFT. The independent reference is the O(N²) direct complex DFT using the frozen forward convention.

Because TensorSpace has no public inverse FFT capability, reconstruction is explicitly a **reference-only direct inverse DFT**, not a TensorSpace inverse FFT and not a claim that TensorSpace provides that feature. It uses every complex coefficient returned or derived as above. No TensorSpace code or public API is changed. Record exact TensorSpace source/project provenance and the limitation in the manifest and report.

The implemented lengths are the preregistered controls below: N=15 (odd/non-power-of-two), N=16 (power-of-two), N=32 (power-of-two), and N=40 (non-power-of-two). Results at all lengths record whether the TensorSpace estimator returned success; a failure blocks unsupported cases rather than being silently replaced by another FFT.

## WP1–WP3: controls, spectral checks, reconstruction

Generate these deterministic controls with binary64 arithmetic, exactly as defined, in order:

| ID | N | Frozen input |
|---|---:|---|
| C01 | 16 | Zero: `x[n]=0`. |
| C02 | 15 | Constant: `x[n]=3`. |
| C03 | 16 | Bin-centered cosine: `x[n]=2 cos(2π·3n/16)`. |
| C04 | 15 | Bin-centered sine: `x[n]=1.25 sin(2π·2n/15)`. |
| C05 | 40 | Phase-shifted sinusoid: `x[n]=3 cos(2π·2n/40+0.37)`. |
| C06 | 16 | Alternating Nyquist: `x[n]=(-1)^n`. |
| C07 | 40 | Illustrative two-component control: `x[n]=100+4 sin(2πn/20)+1.5 sin(2πn/4)`. |
| C08 | 16 | Isolated impulse: `x[n]=1` for `n=3`, otherwise 0. |
| C09 | 32 | Non-bin-centered cosine: `x[n]=cos(2π·2.5n/32)`. |
| C10 | 15 | Odd-length control: `x[n]=1+0.75 cos(2π·3n/15+0.2)`. |

For each, independently check every full complex coefficient against direct DFT; signed-bin indexing, known bins/frequency, expected coefficient and phase for applicable controls, conjugate symmetry, DC/Nyquist, one-sided amplitudes and power, Parseval, and direct inverse reconstruction. For C09 report leakage over all bins and its non-bin-centered input frequency; do not identify its largest bin as an exact frequency estimate. For odd lengths record absence of a Nyquist bin. Report complex coefficient values and unavailable phase status without replacing unresolved phase by zero.

Pre-outcome numerical tolerances are: complex-coefficient absolute error `≤64 ε N max(1, Σ|x[n]|)`, direct-inverse sample absolute error `≤64 ε N max(1, Σ|x[n]|)`, and energy reconciliation absolute error `≤64 ε N max(1, Σ|x[n]|²)`, where `ε=2^-52` and N is the exact signal length. Formula-derived amplitude and phase checks use the coefficient tolerance propagated through the frozen amplitude/phase definitions; wrapped phase comparison is only made when the frozen unresolved-amplitude rule says both values are resolved. Analytical MA-2 complex response uses absolute complex error `≤1e-11`. These thresholds are fixed; failures are reported, never repaired by widening tolerances.

For every control and transformed series report maximum absolute, mean absolute, root-mean-square and relative L2 reconstruction errors, maximum absolute imaginary residual, and time/frequency energy reconciliation. The zero-input relative denominator is explicitly unavailable.

## WP4: Identity versus trailing MA-2

Use common length N=40 for all four mathematical signals: long period `x[n]=4 sin(2πn/20)`; short period `x[n]=1.5 sin(2πn/4)`; C07 illustrative two-component signal; alternating `x[n]=(-1)^n`. For `n=0..39`, calculate trailing MA-2 as `y[n]=(x[n]+x[n-1])/2`, with the exact analytic control formula evaluated at `n=-1` for warm-up. Identity is `z[n]=x[n]`. Analyze both on exactly the same 40 observation coordinates.

Report complex bins, amplitude retention, wrapped phase displacement, preserved bin frequency, input/output energy and ratio, and full-component reconstruction errors. At each known nonzero component compare measured complex gain `Y[k]/X[k]` against `H₂(f)=0.5(1+exp(-i2πf))`, and against the accepted CP2.4 analytical moving-average reference under the same trailing convention. Label that ideal response separately from any finite-window/rounding difference. For fixture demos use exact historical row `s=399` as warm-up and no formula substitution.

No attenuation is evidence of noise removal, denoising, improved signal quality, causality beyond the declared trailing operation, or forecasting benefit.

## WP5: predeclared accepted fixture demonstration

Demonstrate the three accepted baseline fixtures L04, L05 and L06 on the shared ordinals 400–439 only, reading raw frozen `Close` values without interpolation. Retain source file and source-row identity, fixture/source/manifest digests, accepted CP2.4 experiment/source identities, session ordinal/date, availability timestamp, source warm-up row and value, transformation, and output coordinate. Keep these records separate from C01–C10 exact mathematical controls. The finite rounded fixtures do not meet ideal bin-centered assumptions by declaration.

## Frozen deliverables, charts, and evidence rules

The compact package is `Aetherion/research/fd1/` and its manifest-bound report copy is `Aetherion/docs/evidence/FD1/FD1_SCIENTIFIC_REPORT.md`. It will contain expectations V1, control input inventory, full complex and derived one-sided spectra, mathematical validation, reconstruction metrics, Identity/MA-2 comparison, accepted fixture demonstration, exact artifact manifest, research implementation, and focused verifier tests. Text artifacts are UTF-8 without BOM and LF; CSV artifacts are deterministic gzip CSV with UTF-8/LF decoded bytes, invariant numeric text, and `\N` nulls. The manifest binds exact unique paths, raw and decoded table digests/lengths, chart sources, report-copy bytes, input identities, and TensorSpace/historical implementation provenance.

Generate exactly seven charts with source associations bound in the manifest: (1) control waveform and spectrum; (2) single- versus dual-frequency control spectrum; (3) bin-centered versus non-bin-centered leakage; (4) Identity versus MA-2 waveform; (5) Identity versus MA-2 one-sided amplitude; (6) measured versus ideal MA-2 complex phase response; (7) full-component reconstruction residuals. Use an SVG renderer with deterministic geometry and no external chart library. No charts are outcome-selected beyond the declared inventory.

The verifier must check identity material, exact artifact inventory, safe paths, raw/decoded table hashes and lengths, CSV headers/row counts, exact chart-source associations, all reconciliation totals, report-copy path/bytes, input fixture digests and accepted CP2.4 pins, and verification-mode distinction. Focused negative tests cover manifest identity/artifact tampering, missing/extra outputs, raw/decoded digest mismatch, malformed tables, chart association mismatch, unsafe artifact paths, and report-copy mismatch. Fresh historical prerequisite verification must not be claimed by an FD1 package-only verifier.

## Interpretation and stop rule

Report all deviations, support limitations and implementation gaps. Mathematical controls establish only the stated finite-series properties. Accepted fixture demonstrations are descriptive of three deterministic synthetic baseline windows, not a confirmatory or stochastic study. Do not claim statistical significance, superiority, noise reduction, causal effects, prediction, market properties, or investment conclusions. FD1 completion is candidate-ready for architectural review only. Stop after the package, focused verification and review-log updates; do not accept FD1 or begin FD2.