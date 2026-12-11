# Aetherion FD2 — Smoothing and Spectral Preservation (R1 corrected)

- **Candidate identity:** `aetherion.a2.fd2.smoothing-spectral-preservation.v1:11eb7799fc21c57e18baea25e9886d9c77f49704568df56fdf3fff2e1d038708`
- **Status:** candidate for architectural review; acceptance is not claimed.
- **Corrects preserved candidate:** `aetherion.a2.fd2.smoothing-spectral-preservation.v1:05a2f691c4c6905812959897e515dc4bd0b2952855d369564e20f014b6d87a2a`; original manifest `df32b9f1757bd06a5bba7b033c6e57e0737b4ec5c599d2d7ad17cfd1191d5fc0` and its report copy remain unchanged.
- **Final-review corrections:** F1–F4 strengthen historical provenance, exact response/reference reconciliation, candidate acceptance, artifact/row inventories, and fixture warm-up verification; F5 canonicalizes only mathematically exact response roots.
- **Frozen expectations:** `Aetherion/docs/evidence/FD2/EXPECTATIONS_V1.md` at `878a225f34c192186d222c9c8c5ad2428cf2562b`; committed before numerical execution.
- **Starting accepted-main revision:** `f8a163f88b4139e47aead06c05e3386289a53e0c`.
- **Accepted FD1 R1:** `aetherion.a2.fd1.fft-mathematical-controls.v1:9c128cd6c523beda4ea840477927b5ed33769aa4e3f1bde513544bf4884034f2`; manifest `0222f07ebe490fc9833a26649ec00cdcf03c3a6b87e77777ea61aff8fa7260f2`; exact report copy verified.
- **Accepted CP2.4 R1:** `aetherion.a2.long-history-cp2-4-cross-family-synthesis.v1:bff16e73febd84bab6fdddbe34c5823620b0f48fcd09467cc253fdf0ec8baaad`; manifest `23d1d738a724a1b5de4e156cf8bc97430f5936e9caf5063246164066d84a05c1`; exact report copy and analytical/fixture table associations verified.
- **FFT:** existing TensorSpace `SpectralEstimator`; unnormalized MathNet forward transform. Full-spectrum comparison uses conjugate symmetry and the independent O(N²) direct DFT; inverse reconstruction is a reference-only direct IDFT.
- **Scope:** Identity and trailing MA-2/MA-3/MA-5; ten exact synthetic controls and three accepted synthetic baseline fixture windows; no ranking or forecast-quality claim.

## Protocol and support

Each signal and all four methods use exactly matched observation coordinates and sample length. Analytic warm-up uses formula-evaluated preceding samples; fixture warm-up uses the actual eligible four source rows at ordinals 396–399. Fixture output coordinates are the accepted rows at ordinals 400–439. No circular wrap, future sample, interpolation, centered average, padding, taper, detrending, or DC removal is used.
The ten controls cover constant DC, alternating period 2, single tones, exact response roots at f=0.5/0.333…/0.2/0.4, positive and negative signed response branches, and the FD1 N=40 period-20 plus period-4 signal. Exact response roots have zero ideal gain; their phase is unavailable. The analytic response is `H_m(f)=(1/m)Σ[j=0..m−1]exp(−i2πfj)`, and its nonroot ideal group delay is `(m−1)/2` observations. Negative signed response adds a π phase-branch offset; wrapped phase displacement is not group delay.

## Numerical summary

The TensorSpace forward estimator succeeded for **52 transformed series** (40 analytic and 12 fixture-method series); there are **2800 full-spectrum bins**, **120 unique fixture coordinates across 480 fixture/method rows**, **48 analytical component/method response rows**, and **4 root checks**.
Maximum reconstruction absolute residual: `8.52651e-13`. Maximum time-versus-spectral total-energy residual: `2.32831e-10`. Maximum measured-versus-closed-form complex response error: `3.8347e-14`. All configured tolerances are unchanged; status is independently recomputed by the verifier.

### Complex gain, amplitude, phase, and roots

| Control | Component | Method | f (cycles/observation) | Ideal amplitude | Measured gain amplitude | Wrapped phase displacement (rad) | Original ideal-root floating residual | Signed branch | Bin status |
|---|---|---|---:|---:|---:|---:|---:|---|---|
| C02 | alternating period-2 | trailing_ma2 | 0.5 | 0 | 0.0 | unavailable | 6.123233995736766e-17 | zero | annihilated-at-analytic-root |
| C02 | alternating period-2 | trailing_ma3 | 0.5 | 0.333333333333 | 0.3333333333333333 | 0.0 | not-root | negative | preserved-at-declared-bin |
| C02 | alternating period-2 | trailing_ma5 | 0.5 | 0.2 | 0.19999999999999998 | 0.0 | not-root | positive | preserved-at-declared-bin |
| C04 | MA-3 root tone | trailing_ma2 | 0.33333333 | 0.5 | 0.4999999999999998 | -1.0471975511965974 | not-root | positive | preserved-at-declared-bin |
| C04 | MA-3 root tone | trailing_ma3 | 0.33333333 | 0 | 1.2679359996300344e-16 | unavailable | 1.0467283057891834e-16 | zero | annihilated-at-analytic-root |
| C04 | MA-3 root tone | trailing_ma5 | 0.33333333 | 0.2 | 0.19999999999999996 | -1.047197551196597 | not-root | negative | preserved-at-declared-bin |
| C05 | MA-5 root tone | trailing_ma2 | 0.2 | 0.809016994375 | 0.8090169943749473 | -0.6283185307179586 | not-root | positive | preserved-at-declared-bin |
| C05 | MA-5 root tone | trailing_ma3 | 0.2 | 0.539344662917 | 0.5393446629166314 | -1.2566370614359166 | not-root | positive | preserved-at-declared-bin |
| C05 | MA-5 root tone | trailing_ma5 | 0.2 | 0 | 6.437387146797955e-17 | unavailable | 3.140184917367551e-17 | zero | annihilated-at-analytic-root |
| C06 | negative MA-3 branch and MA-5 root | trailing_ma2 | 0.4 | 0.309016994375 | 0.3090169943749471 | -1.2566370614359181 | not-root | positive | preserved-at-declared-bin |
| C06 | negative MA-3 branch and MA-5 root | trailing_ma3 | 0.4 | 0.206011329583 | 0.20601132958329835 | 0.6283185307179586 | not-root | negative | preserved-at-declared-bin |
| C06 | negative MA-3 branch and MA-5 root | trailing_ma5 | 0.4 | 0 | 7.96671386909447e-17 | unavailable | 6.753223014464259e-17 | zero | annihilated-at-analytic-root |
| C07 | negative MA-5 branch | trailing_ma2 | 0.3 | 0.587785252292 | 0.5877852522924734 | -0.9424777960769362 | not-root | positive | preserved-at-declared-bin |
| C07 | negative MA-5 branch | trailing_ma3 | 0.3 | 0.12732200375 | 0.12732200375003508 | -1.8849555921538743 | not-root | positive | preserved-at-declared-bin |
| C07 | negative MA-5 branch | trailing_ma5 | 0.3 | 0.2472135955 | 0.24721359549995817 | -0.6283185307179573 | not-root | negative | preserved-at-declared-bin |
| C08 | positive response branch | trailing_ma2 | 0.1 | 0.951056516295 | 0.9510565162951531 | -0.31415926535897976 | not-root | positive | preserved-at-declared-bin |
| C08 | positive response branch | trailing_ma3 | 0.1 | 0.87267799625 | 0.8726779962499646 | -0.6283185307179595 | not-root | positive | preserved-at-declared-bin |
| C08 | positive response branch | trailing_ma5 | 0.1 | 0.6472135955 | 0.6472135954999582 | -1.2566370614359184 | not-root | positive | preserved-at-declared-bin |
| C09 | positive MA-5 post-root branch | trailing_ma2 | 0.45 | 0.15643446504 | 0.15643446504023104 | -1.4137166941154065 | not-root | positive | preserved-at-declared-bin |
| C09 | positive MA-5 post-root branch | trailing_ma3 | 0.45 | 0.300704344197 | 0.3007043441967689 | 0.31415926535897976 | not-root | negative | preserved-at-declared-bin |
| C09 | positive MA-5 post-root branch | trailing_ma5 | 0.45 | 0.143184191232 | 0.1431841912319174 | 0.62831853071796 | not-root | positive | preserved-at-declared-bin |
| C10 | DC component | trailing_ma2 | 0 | 1 | 1.0 | 0.0 | not-root | positive | preserved-at-declared-bin |
| C10 | DC component | trailing_ma3 | 0 | 1 | 1.0 | 0.0 | not-root | positive | preserved-at-declared-bin |
| C10 | DC component | trailing_ma5 | 0 | 1 | 1.0 | 0.0 | not-root | positive | preserved-at-declared-bin |
| C10 | period-20 component | trailing_ma2 | 0.05 | 0.987688340595 | 0.9876883405951394 | -0.1570796326794892 | not-root | positive | preserved-at-declared-bin |
| C10 | period-20 component | trailing_ma3 | 0.05 | 0.967371010863 | 0.9673710108634368 | -0.31415926535897754 | not-root | positive | preserved-at-declared-bin |
| C10 | period-20 component | trailing_ma5 | 0.05 | 0.904029404268 | 0.9040294042680402 | -0.6283185307179586 | not-root | positive | preserved-at-declared-bin |
| C10 | period-4 component | trailing_ma2 | 0.25 | 0.707106781187 | 0.7071067811865243 | -0.7853981633974692 | not-root | positive | preserved-at-declared-bin |
| C10 | period-4 component | trailing_ma3 | 0.25 | 0.333333333333 | 0.333333333333314 | -1.570796326794996 | not-root | positive | preserved-at-declared-bin |
| C10 | period-4 component | trailing_ma5 | 0.25 | 0.2 | 0.19999999999997997 | 1.1901590823981678e-13 | not-root | negative | preserved-at-declared-bin |

At roots, the input coefficient is resolved and the complex gain retains the measured numerical residual; output phase and phase displacement are unavailable when output amplitude is unresolved. The new `idealRootNumericalResidual` field records the unsnapped analytical floating residual for root checks. Frequency preservation is reported only for resolved nonroot outputs at the declared bin. Each applicable CP2.4 reference names the accepted analytical table identity, table digest, exact width/frequency coordinate, and selected row digest; an unavailable reference is accepted only when neither pinned reference table contains that exact coordinate. Reference errors are recomputed from the actual accepted CP2.4 row operands.

### DC and oscillatory energy

For each output the verifier separately reconciles time-domain total energy, full spectral energy, DC energy, non-DC energy, centered time energy, mean-square power, and oscillatory mean-square power. Total, DC, and oscillatory output/input ratios are not pooled. Zero denominators are unavailable; finite-window ratios can exceed one.

### Accepted fixture comparisons

| Fixture | Method | Matched coordinates | Identity energy | Output energy | Total-energy ratio |
|---|---|---:|---:|---:|---:|
| L04 | trailing_ma2 | 40 | 576160 | 576000 | 0.999722299361 |
| L04 | trailing_ma3 | 40 | 576160 | 576017.777778 | 0.999753154988 |
| L04 | trailing_ma5 | 40 | 576160 | 576006.4 | 0.999733407387 |
| L05 | trailing_ma2 | 40 | 576319.999997 | 576312.16904 | 0.999986412137 |
| L05 | trailing_ma3 | 40 | 576319.999997 | 576299.458133 | 0.999964356842 |
| L05 | trailing_ma5 | 40 | 576319.999997 | 576261.52613 | 0.999898539237 |
| L06 | trailing_ma2 | 40 | 678119.840484 | 678514.896162 | 1.00058257502 |
| L06 | trailing_ma3 | 40 | 678119.840484 | 678835.072922 | 1.00105472867 |
| L06 | trailing_ma5 | 40 | 678119.840484 | 678765.467629 | 1.00095208414 |

The fixtures are rounded finite-window synthetic records, not bin-centered periodic controls. Their source identity, accepted CP2.4 experiment/source association, availability, rows, dates, source values, and all four actual warm-up observations are retained. Historical evidence is read-only.

## Charts

![matched_waveforms](../../../research/fd2/results-r1-corrected/matched_waveforms.svg)
![oscillatory_amplitude_spectra](../../../research/fd2/results-r1-corrected/oscillatory_amplitude_spectra.svg)
![measured_analytical_amplitude](../../../research/fd2/results-r1-corrected/measured_analytical_amplitude.svg)
![measured_analytical_phase](../../../research/fd2/results-r1-corrected/measured_analytical_phase.svg)
![energy_partition](../../../research/fd2/results-r1-corrected/energy_partition.svg)
![exact_roots_signed_response](../../../research/fd2/results-r1-corrected/exact_roots_signed_response.svg)
![accepted_fixture_comparison](../../../research/fd2/results-r1-corrected/accepted_fixture_comparison.svg)

## Evidence and verification

The package manifest binds `6` deterministic gzip tables, `7` SVG charts, exact chart-source mappings, raw/decoded table hashes and lengths, accepted prerequisite pins, TensorSpace and research implementation provenance, frozen expectations, and the report-copy bytes/path. The verifier reads the pinned CP2.4 analytical tables and validates their digests without rerunning historical gates. Accepted FD1/CP2.4 prerequisite verification remains recorded evidence; historical prerequisite numerical pipelines were not rerun.
## Limitations and stop boundary

TensorSpace still exposes only nonnegative-frequency bins and no public inverse FFT. Negative-frequency coefficients use real-input conjugate symmetry checked against the direct O(N²) DFT; reconstruction is therefore a reference-only direct IDFT, not validation of a TensorSpace inverse transform. Exact-bin analytic controls establish the frozen periodic response; rounded fixture spectra remain finite-window descriptive evidence. Group delay is the closed-form branch slope, not an estimate from one measured frequency. No full historical experiment matrix, real-market data, statistical inference, or forecasting is included.
All accepted evidence and fixture inputs remain unchanged. Findings are descriptive for these exact finite synthetic signals only; they do not establish noise removal, signal superiority, statistical significance, prediction, market behavior, or investment conclusions. **Stop for architectural review before FD2 acceptance or FD3 implementation.**
