# Aetherion FD3 — Finite-Window Effects and Spectral Leakage

- **Version:** 1
- **Status:** Frozen before FD3 numerical execution.
- **Pre-execution correction:** The endpoint-disturbance windows use starts 0, 32, and 63 so the disturbance at coordinate 63 is respectively the final, interior, and first observed sample. This corrected text was committed before numerical execution; no FD3 outcome had been inspected.
- **Starting accepted-main revision:** `523952596609d9f7ed223d82f0f010be174b3877`.
- **Working branch:** `draft/FD3`.
- **Authorization:** Bounded deterministic synthetic finite-window characterization. Stop for architectural review after the candidate package. No forecasting, real-market data, production/UI/API/database changes, new TensorSpace Fourier API, or FD4 is authorized.
- **Question:** How do observation length, frequency alignment, taper, zero-padding, window origin/boundaries, and trailing moving-average preprocessing affect finite-record spectral measurements? This is descriptive research; no universally superior configuration is sought.
- **Frozen experiment budget:** Exactly 170 weighted analytical/fixture series: WP1 32, WP2 18, WP3 9, WP4 12, WP5 45, WP6 36, WP7 18. Each series has exactly one preprocessing method and one explicit periodic window. WP1–WP5 use Identity; WP6 crosses four declared preprocessing methods with three windows; WP7 uses Identity. Padding variants are separately counted. No unlisted Cartesian products are allowed.

## 1. Accepted prerequisites and immutable inputs

Require accepted FD1 identity `aetherion.a2.fd1.fft-mathematical-controls.v1:9c128cd6c523beda4ea840477927b5ed33769aa4e3f1bde513544bf4884034f2`, raw manifest SHA-256 `0222f07ebe490fc9833a26649ec00cdcf03c3a6b87e77777ea61aff8fa7260f2`, and exact report copy `Aetherion/docs/evidence/FD1/FD1_SCIENTIFIC_REPORT_R1.md` (SHA-256 `3c79e123229518fe864d83dfc7db3f4bf330cfbb59e1596cdef3fc13a3644aca`, 8,172 bytes). Require accepted FD2 identity `aetherion.a2.fd2.smoothing-spectral-preservation.v1:11eb7799fc21c57e18baea25e9886d9c77f49704568df56fdf3fff2e1d038708`, raw manifest SHA-256 `be580f67d8656acaa182823adc0c8992d8fc69888c88596e66bcad2c3608139b`, and exact corrected report association `Aetherion/docs/evidence/FD2/FD2_SCIENTIFIC_REPORT_R1_CORRECTED.md` (SHA-256 `8663f1417f75b7cf8f584eb6c9ac78b32e15ed42f22f5d5aa000a1aa185eb7a4`, 13,065 bytes). Require accepted CP2.4 identity `aetherion.a2.long-history-cp2-4-cross-family-synthesis.v1:bff16e73febd84bab6fdddbe34c5823620b0f48fcd09467cc253fdf0ec8baaad`, raw manifest SHA-256 `23d1d738a724a1b5de4e156cf8bc97430f5936e9caf5063246164066d84a05c1`, exact report copy `Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_4/A2_1_2_2A_3_3_CP2_4_CROSS_FAMILY_SYNTHESIS_R1.md` (SHA-256 `9623008885e40ad659e977ced5e9bd8dd30a82c1a7b66451c88b297769dcaa3b`, 10,003 bytes), and the accepted analytical reference tables/source associations. Run their existing accepted-complete verifiers before FD3 execution. Verification checks historical evidence; it does not rerun historical numerical campaigns. Do not modify accepted packages, fixture sources, or report copies.

Fixture demonstrations are limited to accepted baseline L05 and L06. Pin L05 CSV SHA-256 `267950511f8382902ecbd5bbe417f935d4b08fa7798689586c61544296f1380a`, source identity `aetherion.a1.historical-import.v1:d69dfd562756d5dcb1bfa9204bfd7749c392b58fee49b261686ead7f923abe70`, fixture-manifest identity `aetherion.a2.segmented-manifest.v1:2138e0e6e5403e5d8a3ca933f5913791e4c6815bfd9f59d05aa31c7f3565143e`, and manifest SHA-256 `e6184c1e59b83c0457ad65b8c48d143444134ea586324e0b866c2dbaafd15f10`; pin L06 CSV SHA-256 `8920c3b7706f17a36589c6389ebed1ffcd1f04b07109ce9516c8ec5e51ca691a`, source identity `aetherion.a1.historical-import.v1:918675ca52d92553183613a02271740a2a09f5fa38d1078125c90c29c911365a`, fixture-manifest identity `aetherion.a2.segmented-manifest.v1:fea1a5525a3570c6875efda76f31b0c550bc0e26b9d53e1ca2ef67b0d60e5bbd`, and manifest SHA-256 `d1f050b9a91da04adc0d7c8b28177c779a60b54caf8440ebde7a1e747fafbb9d`. Confirm exact sources against accepted CP2.4 scope inventory and the frozen/source evidence manifests. Use only actual eligible observations and valid preceding observations within source availability boundaries.

## 2. Coordinates, input formulas, and exact experiment inventory

All synthetic observation coordinates are integer `n`, unit observation spacing; frequency is cycles/observation `f`, angular frequency is `2πf`, and phase is radians. All analytical formulas extend to every integer coordinate, including smoothing warm-up and shifted-window samples. For each `N`, the measured output coordinates are precisely the declared contiguous observation interval; no date arithmetic, interpolation, circular warm-up, future sample, or dropped endpoint is permitted. Amplitudes below are peak amplitudes.

Use these input definitions (phase `φ`, coordinate `n`, and component amplitude are explicit):

- `T(f,φ) = cos(2πfn + φ)` (single tone, amplitude 1).
- `D(f1,f2) = cos(2πf1n) + cos(2πf2n)` (two equal-amplitude, zero-phase tones).
- `DC(f) = 2 + cos(2πfn)`.
- `TR(f) = 2 + 0.01n + cos(2πfn)`.
- `IMP(q) = cos(2πn/16) + 2·I(n=q)`.

**WP1 — resolution and observation length (32 series, rectangular, N ∈ {32,64,128,256}):** For each N, add `T(3/N,0)` and `T(7/N,0)` (8 bin-centered); `T(3.25/N,0)` and `T(7.25/N,0)` (8 fractional-bin); `T(1/16,0)` and `T(3/32,0)` (8 fixed-physical-frequency series unchanged across N); `D(1/16,1/16+8/N)` (well-separated) and `D(1/16,1/16+2/N)` (close pair) (8 two-tone series). This explicitly keeps the physical frequencies fixed for the length-sensitivity controls and varies them only for the deliberately bin-index-relative controls.

**WP2 — leakage and phase sensitivity (18 series, N=64):** For each fractional-bin offset `δ ∈ {0,0.25,0.5}`, phase `φ ∈ {0,π/4}`, and window in `{rectangular, periodic Hann, periodic Hamming}`, include `T((5+δ)/64,φ)`. This is the exact 3×2×3 set; windows do not change between phase comparisons.

**WP3 — window-function comparison (9 series, N=64):** For each of the same three windows, include `T(5/64,0)`, `T(5.25/64,0)`, and `D(1/16,1/16+2/64)`. This group deliberately compares exact-bin, off-bin, and close two-component shapes under matched support.

**WP4 — zero-padding (12 series):** Use N=64, rectangular window, and the four signals `T(5/64,0)`, `T(5.25/64,0)`, `D(1/16,1/16+8/64)`, `D(1/16,1/16+2/64)`. For each signal use FFT lengths `{N,2N,4N}`. Multiply only the N observed samples; append exactly `fftLength-N` zeros after that weighted sequence. Padded positions are not observations and are excluded from coherent-gain normalization.

Use 5 input families, starts `s ∈ {0,32,63}`, and all 3 windows. The local observation at index `j` is the extended signal evaluated at absolute coordinate `n=s+j`; record both `s` and local index. Families are stationary `T(1/16,0)`, off-bin `T(5.25/64,0)`, offset `DC(1/16)`, trend `TR(1/16)`, and endpoint disturbance `IMP(63)`. The disturbance is at absolute coordinate 63: it is the last sample of the first window, interior to the second, and the first sample of the third. Report the signed observed endpoint difference `x[last]−x[first]` and the signed implied periodic-extension seam `x[first]−x[last]` separately; these are opposite orientations of the same endpoint pair. Do not call either a forecast error. Report phase relative to the absolute-origin formula, accounting for the exact expected `2πfs` rotation.

**WP6 — smoothing interaction (36 series, N=64):** Use three inputs `T(5.25/64,0)`, `DC(1/16)`, and `TR(1/16)`, four preprocessing methods `{identity, trailing MA-2, trailing MA-3, trailing MA-5}`, and all three windows. For width m, compute `y[n]=(1/m)Σ(j=0..m−1)x[n−j]` using the analytical signal at preceding integer coordinates. Produce exactly n=0..63 for every method, with m−1 valid preceding input samples as warm-up; apply the window only after preprocessing. Keep DC and oscillatory energy separate; ratios may exceed one for a finite window.

**WP7 — accepted fixtures (18 series):** For each of L05 and L06 use `(N,start ordinal) ∈ {(32,400),(32,432),(64,400)}` and each of the three windows; Identity only. Read actual eligible `Close` observations at ordinals `start..start+N−1`; retain source physical rows, dates, availability timestamps, provider revision, source and manifest identities/digests, CP2.4 accepted experiment/source identity, and input coordinates. Do not substitute ideal formulas for rounded fixture values. Do not use any preceding synthetic or fixture observation outside the accepted source.

## 3. Preprocessing, windows, FFT and normalization

The only preprocessing methods are FD2-accepted Identity and trailing moving averages of widths 2, 3, 5. For each fixture, filters use actual eligible historical warm-up values from the same source; for analytical inputs, evaluate the declared formula at the preceding integer coordinates. All methods share identical measured output coordinates. Preprocessing precedes windowing.

Research-local windows, applied exactly once after preprocessing, are:

- Rectangular: `w[n]=1`.
- Periodic Hann: `w[n]=0.5−0.5 cos(2πn/N)`.
- Periodic Hamming: `w[n]=0.54−0.46 cos(2πn/N)`.

These are **periodic** windows with denominator N, not symmetric windows with denominator N−1. Compute for each actual observation window: coherent gain `CG=Σw/N`, mean-square gain `MSG=Σw²/N`, and `ENBW_bins=NΣw²/(Σw)²`. Report raw weighted-signal energy `Σ(w[n]y[n])²`. No implicit TensorSpace window is permitted; pass the already weighted series to the unchanged TensorSpace `SpectralEstimator` with its rectangular convention and preserve raw complex coefficients.

Forward DFT convention is unnormalized `X[k]=Σ(n=0..L−1) z[n] exp(−i2πkn/L)`, where `z` is the N weighted observations followed by L−N zeros (L=N except WP4). Observation count remains N. Record `observationBinSpacing=1/N` and `fftGridSpacing=1/L` separately. Real-input coefficients are nonnegative TensorSpace outputs; derive negative frequencies by conjugate symmetry only in the independent full-spectrum reference. Frequency grid is `k/L`; Nyquist is present only for even L. No detrending, interpolation, inverse TensorSpace FFT, component reconstruction, or implicit zero-padding is used.

For one-sided amplitude reporting, divide by the sum of the actual N window weights, `W=Σ(n=0..N−1)w[n]`, not by L or N. Report `|X[0]|/W` at DC; `2|X[k]|/W` at interior positive bins; and `|X[L/2]|/W` at even Nyquist. If W is zero, fail the run (none of these windows has zero W for the declared N). Coherent-gain correction does not eliminate off-bin scalloping/amplitude error. Preserve raw complex coefficients. Never apply coherent-gain correction to Parseval energy.

Two-sided energy per FFT bin is `|X[k]|²/L`; one-sided energy is `|X[0]|²/L` at DC, `2|X[k]|²/L` for interior positive bins, and `|X[L/2]|²/L` at Nyquist. Reconcile this sum with weighted time energy `Σz[n]²`; retain DC energy and separately report oscillatory energy as total minus DC. For padded data use L in the spectral energy denominator. Verify zero-padding leaves weighted time energy unchanged.

## 4. Frozen measurements and descriptive criteria

For each series report the dominant nonnegative bin/frequency, amplitude, absolute error from its declared component when applicable, peak bin separation, window gains, raw/corrected amplitudes, total/DC/oscillatory energy, component-neighborhood concentration, and leakage outside the declared neighborhood. For two-tone controls, report both expected components and their detected local maxima. A pair is **descriptively resolved** only if two local maxima lie within `1/N` of their respective expected frequencies and the intervening valley is at least 3 dB below the smaller peak (`valleyAmplitude ≤ 10^(−3/20) × smallerPeakAmplitude`). This is a fixed operational criterion, not a theorem that bin spacing guarantees resolution; resolution classifications are descriptive outcomes, not pass/fail criteria.

For leakage comparisons, use the same physical frequency neighborhood `|f−f_component|≤2/N` for each corresponding observation length and all window/padding comparisons; use actual frequencies, not nearest-bin neighborhoods. Report energy in and outside that neighborhood using the one-sided Parseval convention. Call the outside fraction “energy outside declared component neighborhoods”; it can contain neighboring-component energy and main-lobe spreading, and is not universally undesirable leakage. For isolated-tone lobe metrics, main-lobe width is the distance between the first local minima bracketing the dominant peak; peak sidelobe level is the largest local maximum outside that lobe divided by the lobe peak, in dB. Report unavailable rather than infer a minimum/sidelobe when a finite grid does not contain the required local extrema. Phase sensitivity uses phase values modulo 2π and retains window-origin correction. Boundary sensitivity reports dominant frequency, amplitude, phase, energy redistribution, first/last sample difference, and taper weight/value at latest coordinate. Do not claim a taper preserves recent samples: explicitly report its final weight (periodic Hann and Hamming do not equal one at n=N−1).

Amplitude error is measured against each known input amplitude after the frozen normalization; phase error is wrapped into [−π,π). For two tones of equal amplitude, use the smaller matched peak for the separation criterion. DC is retained and independently reported, including for offset/trend inputs. A failure to resolve a component, an unexpected dominant peak, a large leakage fraction, or unfavorable smoothing/window behavior is a scientific finding, not a mathematical acceptance failure.

## 5. Mandatory numerical acceptance and tolerances

Freeze binary64 `ε=2^−52`. Before execution, fix these checks; do not widen them:

1. Exactly 170 series with the per-WP counts and parameter keys above; unique keys, expected N/L/window/method/coordinate inventory, valid warm-up and fixture provenance, and no extra/missing artifacts.
2. Every TensorSpace coefficient agrees with independent direct O(L²) DFT at tolerance `64 ε L max(1, Σ|z[n]|)`. Check all nonnegative bins, their frequency coordinates, and real-input conjugate symmetry for derived negative bins at the same bound.
3. Window samples agree with the exact frozen formulas within `4 ε`; independently reconcile CG, MSG, and ENBW to direct sums within `64 ε N max(1,|expected|)`. Check `ENBW_bins = N·MSG/(N·CG²)` within the same relative-scaled tolerance.
4. One-sided amplitude agrees with direct normalization within `64 ε L max(1,Σ|z[n]|)/W`. Check DC/Nyquist factors separately; unavailable phase is null, not zero.
5. Parseval weighted energy and one-sided/two-sided spectral partitions reconcile within `64 ε L max(1,Σz[n]²)`. Zero-padding preserves observation values, weighted energy, and raw coefficient evaluation at shared frequencies within the direct-DFT tolerance; it changes FFT grid spacing to `1/L` but never observation count or observation-based spacing.
6. All series inputs, outputs, coefficients, frequency values, derived gains, energies, ratios, and chart source numbers are finite. Null is permitted only for predeclared unavailable measures (e.g. unavailable local extrema or unresolved phase).
7. MA supports and coordinates are exact; fixture source checksums, eligible observations, warm-up rows, availability cutoffs, and accepted source identities match the pinned source evidence. Report endpoint disturbance weights and coordinates directly from the window formula.

These are mathematical/data-integrity acceptance checks. No threshold is imposed on observed resolution, leakage, amplitude estimation outcome versus ideal off-bin amplitude, smoothing retention, window preference, fixture spectrum, or phase rotation after applying the expected origin adjustment.

## 6. Frozen artifact, chart, and report inventory

Build exactly these seven deterministic gzip-CSV tables (UTF-8/LF decoded bytes, invariant binary64 round-trip numeric formatting, `\N` nulls, stable keys/order):

1. `series_samples.csv.gz`: every observed input, warm-up sample used, preprocessed output, windowed output and appended padding slot (padding is explicitly marked as unobserved, with null source coordinate).
2. `spectra.csv.gz`: each TensorSpace nonnegative raw complex coefficient, direct-DFT reference, bin frequency, one-sided amplitude, energy, DC/Nyquist flags, N, L, and both spacings.
3. `window_metrics.csv.gz`: N, window definition, CG, MSG, ENBW, raw weighted energy, and endpoint weights.
4. `component_metrics.csv.gz`: declared/detected components, amplitudes, errors, phase/origin correction, neighborhood energy, and outside-neighborhood fraction.
5. `peak_metrics.csv.gz`: local maxima, peak separations, valley, resolution classification, main-lobe width, and sidelobe level/status.
6. `fixture_provenance.csv.gz`: exact L05/L06 source rows, observation coordinates, warm-up, availability, accepted source/fixture/CP2.4 associations, and analysis windows.
7. `numeric_validation.csv.gz`: one row per mandatory mathematical/data-integrity check with independent value, tolerance, status, and detail; descriptive outcomes never masquerade as acceptance checks.

Generate exactly eight deterministic SVG charts with these exact source associations: `leakage_bin_alignment.svg` ← `spectra.csv.gz`,`component_metrics.csv.gz`; `length_resolution.svg` ← `spectra.csv.gz`,`peak_metrics.csv.gz`; `window_shapes_responses.svg` ← `series_samples.csv.gz`,`spectra.csv.gz`,`window_metrics.csv.gz`; `window_leakage_amplitude.svg` ← `spectra.csv.gz`,`component_metrics.csv.gz`; `zero_padding_observation_history.svg` ← `spectra.csv.gz`,`series_samples.csv.gz`; `window_origin_boundary.svg` ← `series_samples.csv.gz`,`spectra.csv.gz`,`peak_metrics.csv.gz`; `smoothing_taper_interaction.svg` ← `spectra.csv.gz`,`component_metrics.csv.gz`; `fixtures_endpoint_disturbance.svg` ← `fixture_provenance.csv.gz`,`series_samples.csv.gz`,`window_metrics.csv.gz`. Label measured TensorSpace results versus analytical formulas, cycles/observation, N versus L, and DC separation. Use comparable physical frequency neighborhoods/scales; charts show descriptive results without ranking configurations.

The manifest binds identity material, frozen expectations repository path/blob/commit/bytes/digest, exact inventory, raw and decoded table hashes/lengths and row counts, exact chart-source bindings, report-copy path/bytes/digest, TensorSpace source/project and runner provenance, prerequisite identities and accepted report associations, fixture pins, experiment keys, validation summary, and execution environment. Package verification is independent of historical campaign reruns and independently recomputes all numerical acceptance checks and acceptance statuses from the frozen tolerances and decoded evidence. Reject missing/extra/duplicate keys, files, charts, malformed/non-finite data, changed raw/decoded digests, incorrect padding/source coordinates, report association mismatches, and recorded “passed” results that recompute as failed. Add focused negative tests for each newly introduced contract. Update FD3 report and migration/decision/roadmap logs; preserve all accepted historical evidence byte-for-byte.

## 7. Interpretation and stop rule

This fixed suite characterizes only its declared finite deterministic controls and selected accepted L05/L06 fixture windows. FFT-grid density is not added observation history; denser zero-padded samples do not in themselves improve physical component resolution. Bin spacing is not a guaranteed component-resolution limit. Window tapering redistributes main-lobe width, sidelobe levels, coherent gain, and endpoint weight; CG correction is not a guarantee of exact off-bin amplitude. Expected phase rotation from shifting the observation origin is not instability. Finite-window results do not imply forecasting performance, causality beyond the declared trailing operation, noise removal, market behavior, investment merit, or a universally best window. Report unresolved limitations and stop for architectural review; no FD3 acceptance or FD4 execution is authorized.
