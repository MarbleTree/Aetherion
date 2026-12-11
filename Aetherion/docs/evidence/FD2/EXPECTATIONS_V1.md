# Aetherion FD2 — Smoothing and Spectral Preservation

- **Version:** 1
- **Status:** Frozen before FD2 numerical execution.
- **Starting accepted-main revision:** `f8a163f88b4139e47aead06c05e3386289a53e0c`.
- **Working branch:** `draft/FD2`.
- **Authorization:** Bounded synthetic frequency-domain characterization. Stop for architectural review after the candidate package; no FD3, production, UI/API/database, TensorSpace API, forecasting, or real-market work is authorized.
- **Question:** Characterize Identity and trailing moving averages of widths 2, 3, and 5 for amplitude, complex/signed response, phase, frequency-bin preservation, DC, total energy, and oscillatory energy. Do not rank transformations or infer forecasting quality.

## Accepted prerequisites and immutable inputs

Before FD2 outcome execution, verify accepted FD1 R1 identity `aetherion.a2.fd1.fft-mathematical-controls.v1:9c128cd6c523beda4ea840477927b5ed33769aa4e3f1bde513544bf4884034f2`, raw manifest SHA-256 `0222f07ebe490fc9833a26649ec00cdcf03c3a6b87e77777ea61aff8fa7260f2`, and exact report-associated copy `Aetherion/docs/evidence/FD1/FD1_SCIENTIFIC_REPORT_R1.md` (SHA-256 `3c79e123229518fe864d83dfc7db3f4bf330cfbb59e1596cdef3fc13a3644aca`, 8,172 bytes). Verify accepted CP2.4 R1 identity `aetherion.a2.long-history-cp2-4-cross-family-synthesis.v1:bff16e73febd84bab6fdddbe34c5823620b0f48fcd09467cc253fdf0ec8baaad`, raw manifest SHA-256 `23d1d738a724a1b5de4e156cf8bc97430f5936e9caf5063246164066d84a05c1`, and exact report-associated copy `Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_4/A2_1_2_2A_3_3_CP2_4_CROSS_FAMILY_SYNTHESIS_R1.md` (SHA-256 `9623008885e40ad659e977ced5e9bd8dd30a82c1a7b66451c88b297769dcaa3b`, 10,003 bytes). Require the CP2.4 analytic response-table and selected fixture/source associations. Preserve all accepted packages and report copies byte-for-byte; verification of historical prerequisites is not a request to rerun their numerical research.

Selected committed inputs are baseline fixtures L04/L05/L06 only. Source CSV SHA-256 values: L04 `060ad968f29b4127f71742ab205da2e4e90cf76eb6431f102ce8c042ad90387f`; L05 `267950511f8382902ecbd5bbe417f935d4b08fa7798689586c61544296f1380a`; L06 `8920c3b7706f17a36589c6389ebed1ffcd1f04b07109ce9516c8ec5e51ca691a`. Frozen fixture-manifest SHA-256 is `707ed89d9c4bf32232cbe62b42bde983ab0be0258a72d4f711a8a8a22f907aaa`; source-evidence manifest SHA-256 is `de2cf7ed9319b7a614a9dc9ab8ffcb782683f8030aa09c27698d9ffc7bcaae65`; session-date list SHA-256 is `9bc40a62507b6cccd2afbcf47d6018ab847da653c43a2be2eef9fb9ea37463e6` (517 scheduled sessions). CP2.4 baseline `scope_inventory.csv.gz` must independently associate each exact source checksum, fixture identity, dataset fingerprint, and accepted experiment/source identity. Any mismatch blocks that fixture, not the other work.

## Frozen support, transformations, and controls

Coordinates are integer scheduled-observation ordinals with unit observation spacing. Each analytic signal is defined for all integer `n`, allowing exact formula warm-up; each accepted fixture uses only its actual preceding observations. For every input and transformation, retain output coordinates `0..N-1` (or fixture ordinals 400–439), and compute all four transforms on identical `N` and output coordinates. Trailing SMA width `m` is `y[n]=(1/m)Σ(j=0..m−1)x[n−j]`; Identity returns `x[n]`. No circular warm-up, future sample, interpolation, centered window, or dropped endpoint is allowed. At most four preceding observations are used. Fixture support uses only eligible baseline source rows: warm-up ordinals 396–399, then measured ordinals 400–439, without exceeding availability boundaries. Transform methods are `identity`, `trailing_ma2`, `trailing_ma3`, and `trailing_ma5`.

The exact deterministic analytical suite is:

| ID | N | Input |
|---|---:|---|
| C01 | 60 | Constant `x[n]=2`. |
| C02 | 60 | Alternating `x[n]=(-1)^n`. |
| C03 | 60 | Single tone `x[n]=2 sin(2π·5n/60)` (`f=1/12`). |
| C04 | 60 | MA-3 exact-root tone `x[n]=cos(2π·20n/60)` (`f=1/3`). |
| C05 | 60 | MA-5 exact-root tone `x[n]=cos(2π·12n/60)` (`f=1/5`). |
| C06 | 60 | Signed-branch tone `x[n]=cos(2π·24n/60)` (`f=0.4`): MA-3 has negative signed scalar response; MA-5 has an exact response root. |
| C07 | 60 | Signed-branch tone `x[n]=cos(2π·18n/60)` (`f=0.3`): MA-5 has negative signed scalar response. |
| C08 | 60 | Positive-branch tone `x[n]=cos(2π·6n/60)` (`f=0.1`). |
| C09 | 60 | Positive MA-5 lobe tone `x[n]=cos(2π·27n/60)` (`f=0.45`). |
| C10 | 40 | Accepted FD1 illustrative control `x[n]=100+4 sin(2πn/20)+1.5 sin(2πn/4)`. |

The suite covers DC, period 2, single tones, every exact root of MA-2/3/5 in `[0,0.5]` (`f=1/2`, `1/3`, `1/5`, `2/5`), positive and negative signed-response branches, and a two-tone signal. C10 retains FD1's N=40 support. C01–C09 use complete 60-observation periodic support with bin-centered components. The finite fixtures are not ideal periodic controls.

## Frequency, phase, and numerical conventions

Use the accepted FD1 convention: unnormalized forward DFT `X[k]=Σ x[n]exp(−i2πkn/N)`, inverse `x[n]=(1/N)ΣX[k]exp(+i2πkn/N)`, rectangular window, no taper, padding, detrending, interpolation, or component removal. Preserve DC in all FFT inputs. Use TensorSpace's existing `TensorSpace.SignalProcessing.Spectral.SpectralEstimator` and its MathNet `Fourier.Forward / FourierOptions.NoScaling` implementation without TensorSpace changes. It returns nonnegative bins only; reconstruct real-input negative bins by conjugate symmetry and independently reconcile all full-spectrum coefficients with a direct O(N²) DFT. Any reconstruction is reference-only direct IDFT, not a TensorSpace inverse FFT.

The ideal trailing response is `H_m(f)=(1/m)Σ(j=0..m−1)exp(−i2πfj)`, equivalently `exp(−iπf(m−1)) sin(πmf)/(m sin(πf))`, with continuous DC limit 1; Identity is 1. Compare measured complex gain only when the input complex coefficient is resolved. At exact roots retain measured complex residual and amplitude but mark output phase/displacement unavailable when below the frozen threshold. One-sided phase is unavailable at amplitude `≤1e−12·max(1,max|x|)`. Wrapped phase differences use `[-π,π)`. Preserve measured complex response and signed real factor separately from magnitude. At nonroots, the ideal local group delay is `(m−1)/2` observations on a smooth response branch; the wrapped phase of a negative signed branch contains a π offset and must not be interpreted by dividing its wrapped value by frequency. A single measured point does not independently estimate group delay.

The frequency bin convention and one-sided amplitude follow FD1 (`|X[0]|/N`, twice the interior positive-bin magnitude over N, and `|X[N/2]|/N` at even Nyquist). Numerical tolerances are fixed: direct-DFT coefficient and IDFT sample absolute error `64·2⁻⁵²·N·max(1,Σ|x|)`; total/partition energy reconciliation `64·2⁻⁵²·N·max(1,Σx²)`; complex response-to-closed-form error `1e−11`; response-to-pinned-CP2.4 analytic reference error `1e−12`; root residual amplitude `≤1e−11·max(1,max|x|)`. Never widen thresholds after seeing results. Report each failed check and derived acceptance status independently. All serialized numeric values must be finite; unavailable quantities are null, not zero or NaN.

## Energy partition and ratios

For every input and transformed output independently calculate time energy `Σx²`, full-spectrum energy `Σ|X[k]|²/N`, DC energy `|X[0]|²/N`, non-DC spectral energy `Σ(k≠0)|X[k]|²/N`, centered time energy `Σ(x−mean(x))²`, mean-square power `Σx²/N`, and oscillatory mean-square power `Σ(x−mean(x))²/N`. Reconcile total = spectral total, total = DC + oscillatory spectral energy, and oscillatory spectral energy = centered time energy. Report output/input ratios separately for total, DC, and oscillatory energy; a zero input denominator is an explicit null with reason. Do not assume finite-window ratios are at most one. Do not remove DC from the estimator input.

## Accepted fixture demonstration

For each accepted baseline L04/L05/L06, read exact `Close` observations at ordinals 400–439 and the four actual preceding observations at 396–399. All transformations have output coordinates 400–439 and N=40. Retain source file, physical CSV row, ordinal/date, availability timestamp, source identity/revision, warm-up provenance/value, fixture/source/manifest digests, CP2.4 accepted experiment/source identities, transformation, and derived output value. No changes to fixture files are permitted.

## Exact experiment and artifact inventory

Run the ten frozen analytical controls and three accepted fixture windows, each with four methods: exactly **52 transformed series** (40 analytic, 12 fixture), **120 unique fixture coordinates** (three windows × 40), and **480 fixture-coordinate/method rows** (120 × four). Record all `N` full-spectrum bins for each transformed series. The analytical suite declares 12 component-frequency pairs across its ten signals; record all **48 component/method response rows**, including roots. Also retain the exact roots for each MA width. Every table is deterministic gzip CSV with UTF-8/LF decoded text, invariant binary64 numeric text, `\N` nulls, and stable row ordering.

The package is exactly `Aetherion/research/fd2/results-r1/`, with these six tables:

1. `input_inventory.csv.gz` — one row per source signal: frozen ID/formula, category, N, all known component bin/frequency/amplitude/phase declarations, support/warm-up method, and source association.
2. `series_samples.csv.gz` — all matched input and output sample values and coordinates, transform/method, and source/warm-up association.
3. `complex_spectra.csv.gz` — all full-spectrum coefficients, signed frequency, TensorSpace and direct-DFT real/imaginary values, difference, one-sided amplitude, and phase resolution status.
4. `series_metrics.csv.gz` — 52 rows with independently recomputed reconstruction, Parseval, total/DC/oscillatory energy, power, ratios, residuals, and acceptance states.
5. `response_metrics.csv.gz` — all 12 known analytical components under each method (48 rows); measured complex gain where input is resolved, measured/predicted amplitude and signed/complex response, phase displacement only when output is resolved, bin preservation, exact-root residual/status, CP2.4 reference association, and group-delay interpretation.
6. `fixture_coordinates.csv.gz` — exactly 480 accepted fixture/method rows covering the same 120 source coordinates, with exact source/output coordinate provenance.

Generate exactly seven deterministic SVG charts with exact table bindings: `matched_waveforms.svg` ← `series_samples.csv.gz`; `oscillatory_amplitude_spectra.svg` ← `complex_spectra.csv.gz`; `measured_analytical_amplitude.svg` ← `response_metrics.csv.gz`; `measured_analytical_phase.svg` ← `response_metrics.csv.gz`; `energy_partition.svg` ← `series_metrics.csv.gz`; `exact_roots_signed_response.svg` ← `response_metrics.csv.gz`; `accepted_fixture_comparison.svg` ← `fixture_coordinates.csv.gz`. Retain DC in numerical evidence; charts may separate DC from non-DC bins and must clearly label that display choice. Label frequency in cycles/observation, coordinates, transformations, and unavailable phases. No outcome-selected plot or ranking.

The package also contains `analysis_manifest.v1.json`; the byte-identical scientific report copy is `Aetherion/docs/evidence/FD2/FD2_SCIENTIFIC_REPORT_R1.md`. Manifest identity binds frozen expectations Git blob, exact package/table/chart inventory and raw/decoded hashes and lengths, chart-source associations, inputs/prerequisite pins, implementation provenance, numerical inventories and validation summary, and exact report-copy path/bytes. Package verification is package-only and must explicitly report recorded prerequisite verification, not claim historical pipelines were freshly rerun.

## Verification, acceptance, and limits

The verifier independently checks identity material, safe paths, exact unique artifact inventory, hashes/byte counts, decoded CSV headers/row counts, all finite numeric cells, exact chart-source bindings, report-copy bytes/path, accepted FD1/CP2.4 pins, fixture source associations, 52-series, 120-unique-coordinate, 480-fixture-row, and 48-response-row inventories, DFT/response/root checks, energy identities, ratios, unresolved phase semantics, and statuses recomputed from numerical thresholds. Focused negative tests cover identity-material tampering; missing/extra artifacts; raw and decoded table digest mismatch; malformed table/header/row counts; chart-source mismatch; non-finite numeric data; inconsistent energy/status/denominator; unsafe paths; and report path/byte mismatch.

FD2 is candidate-ready for architectural review only if every frozen check passes, exact chart/table/report associations verify, tests and package verification pass, accepted inputs remain byte-identical, and roadmap, decision log, and migration log are updated. Passing does not constitute FD2 acceptance or authorize FD3. Report numerical limitations explicitly. Results characterize these declared finite signals only; no statistical significance, superiority, denoising, forecast, market, or investment claim is permitted.