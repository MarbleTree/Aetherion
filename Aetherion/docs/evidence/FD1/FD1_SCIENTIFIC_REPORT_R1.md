# Aetherion FD1 — FFT Mathematical Controls and Initial MA-2 Comparison

- **Candidate identity:** `aetherion.a2.fd1.fft-mathematical-controls.v1:9c128cd6c523beda4ea840477927b5ed33769aa4e3f1bde513544bf4884034f2`
- **Status:** candidate for architectural review; acceptance is not claimed.
- **Frozen protocol:** `Aetherion/docs/evidence/FD1/EXPECTATIONS_V1.md`; committed before FD1 experiments.
- **Accepted CP2.4 prerequisite:** `aetherion.a2.long-history-cp2-4-cross-family-synthesis.v1:bff16e73febd84bab6fdddbe34c5823620b0f48fcd09467cc253fdf0ec8baaad`; pinned manifest `23d1d738a724a1b5de4e156cf8bc97430f5936e9caf5063246164066d84a05c1` and exact report association verified before outcome derivation.
- **TensorSpace implementation:** `TensorSpace.SignalProcessing.Spectral.SpectralEstimator` using `MathNet.Numerics.IntegralTransforms.Fourier.Forward / FourierOptions.NoScaling`; unnormalized forward coefficients.
- **Reconstruction limitation:** TensorSpace exposes no public inverse FFT or full-complex-spectrum API. Positive TensorSpace bins were extended by real-input conjugate symmetry; every bin was checked against direct DFT. Reconstruction is explicitly reference-only direct IDFT.
- **Scope:** deterministic synthetic controls and three accepted synthetic baseline fixture windows; no forecasting or real-market analysis.

## Protocol and implementation

Observation-index coordinates, unit spacing, cycles/observation, radians/observation, unnormalized forward DFT, inverse normalization `1/N`, full complex spectrum, rectangular window, no padding/detrending, and retained DC followed the frozen V1 conventions. The TensorSpace estimator returned a successful result for all 24 series at N=15, 16, 32, and 40, including odd and non-power-of-two lengths. DC/interior/Nyquist one-sided amplitudes are `|X[0]|/N`, `2|X[k]|/N`, and `|X[N/2]|/N`; Parseval spectral energy is `Σ|X[k]|²/N`. Native one-sided amplitudes and PSD integrated over bin spacing reconciled to the declared mean-square power.

The independent O(N²) direct DFT validated all coefficients, including the negative-frequency bins derived from TensorSpace's positive bins. The direct inverse sum used all N coefficients. No independent Python FFT was substituted for TensorSpace.

## Mathematical controls and numerical results

The ten frozen WP1 controls cover zero, constant, bin-centered cosine/sine, phase-shifted sinusoid, Nyquist alternation, two periodic components, impulse, non-bin-centered leakage, and odd length. Direct complex coefficients, bin indexing, phase, conjugate symmetry, DC/Nyquist, one-sided amplitudes, mean-square power, Parseval and reconstruction were checked.

- Series transformed: **24** (10 mathematical controls, 4 MA-2 control inputs and outputs, and 3 accepted fixtures with matched Identity/MA-2 outputs).
- Maximum direct-DFT coefficient difference: `1.48839e-11`; maximum Parseval energy residual: `2.32831e-10`.
- Full-spectrum reconstruction (24 inputs): maximum absolute error `8.2423e-13`, mean absolute error `1.86162e-13`, maximum RMSE `2.58524e-13`, maximum defined relative L2 error `1.23968e-14`, maximum imaginary residual `1.82309e-13`, and maximum energy reconciliation residual `2.32831e-10`.
- Relative L2 error is not defined for the zero-energy input and is reported as unavailable; zero-series absolute reconstruction remains explicitly measured.
- The non-bin-centered input has true frequency `2.5/32` cycles/observation; the largest bin is `0.09375` and `0.193564` of spectral energy lies outside the four nearest positive/negative bins. This largest bin is not an exact frequency estimate.

## Identity versus trailing MA-2

All four mathematical comparisons used the same N=40 coordinates and analytical `n=-1` warm-up. MA-2 retained the DC component and changed nonzero periodic components according to its complex response; each measured response is compared with the accepted CP2.4 analytical reference when available, and with the frozen formula. Non-annihilated tones remain at their declared bins; the alternating Nyquist component is annihilated and has no output peak or phase.

| Component | Frequency | Amplitude retention | Phase displacement (rad) | Ideal amplitude | Ideal phase (rad) |
|---|---:|---:|---:|---:|---:|
| period 20 | 0.05 | 0.987688340595 | -0.157079632679 | 0.987688340595 | -0.157079632679 |
| period 4 | 0.25 | 0.707106781187 | -0.785398163397 | 0.707106781187 | -0.785398163397 |
| Nyquist alternating | 0.5 | 0 | unavailable | 0 | unavailable (zero response) |

Maximum measured-versus-ideal complex response error across the frozen known components: `2.75945e-14`; the period-20, period-4 and Nyquist references bind to accepted CP2.4 response tables.

| Matched N=40 signal | Input energy | MA-2 energy | Output/input energy |
|---|---:|---:|---:|
| long period 20 | 320 | 312.169042607 | 0.975528258148 |
| short period 4 | 45 | 22.5 | 0.5 |
| illustrative two-component | 400365 | 400334.669043 | 0.999924241736 |
| alternating Nyquist | 40 | 0 | 0 |

The illustrative `100 + 4 sin(2πn/20) + 1.5 sin(2πn/4)` control uses N=40, an integer multiple of periods 20 and 4. MA-2 uses the preceding analytic sample, not a circular first sample. The alternating component's ideal response is exactly zero and its phase is unavailable. Energy changes are descriptive filter response, not evidence of denoising or forecast improvement.

## Accepted fixture demonstration

L04, L05 and L06 baseline `Close` values use the exact shared ordinals 400–439 and source rows 402–441; MA-2 warm-up is ordinal 399/source row 401. The source rows and warm-up availability/revision fields are retained per output coordinate. All matched inputs and outputs use the same observation coordinates. The date/availability range is 2023-08-09 through 2023-10-04; source values remain rounded finite-window evidence.

| Fixture | Source SHA-256 | Source identity | Date range | Warm-up date / availability | Identity energy | MA-2 energy | Ratio |
|---|---|---|---|---|---:|---:|---:|
| L04 | `060ad968f29b4127f71742ab205da2e4e90cf76eb6431f102ce8c042ad90387f` | `aetherion.a1.historical-import.v1:266f88fdc4baa754a4861a68322f0e64d3e4932738863bbeef752df27224247c` | 2023-08-09–2023-10-04 | 2023-08-08 / 2023-08-08T22:00:00Z | 576160 | 576000 | 0.999722299361 |
| L05 | `267950511f8382902ecbd5bbe417f935d4b08fa7798689586c61544296f1380a` | `aetherion.a1.historical-import.v1:d69dfd562756d5dcb1bfa9204bfd7749c392b58fee49b261686ead7f923abe70` | 2023-08-09–2023-10-04 | 2023-08-08 / 2023-08-08T22:00:00Z | 576319.999997 | 576312.16904 | 0.999986412137 |
| L06 | `8920c3b7706f17a36589c6389ebed1ffcd1f04b07109ce9516c8ec5e51ca691a` | `aetherion.a1.historical-import.v1:918675ca52d92553183613a02271740a2a09f5fa38d1078125c90c29c911365a` | 2023-08-09–2023-10-04 | 2023-08-08 / 2023-08-08T22:00:00Z | 678119.840484 | 678514.896162 | 1.00058257502 |

## Charts

![control_waveform_spectrum.svg](../../research/fd1/results-r1/control_waveform_spectrum.svg)

![single_dual_frequency_controls.svg](../../research/fd1/results-r1/single_dual_frequency_controls.svg)

![bin_centered_vs_leakage.svg](../../research/fd1/results-r1/bin_centered_vs_leakage.svg)

![identity_vs_ma2_waveform.svg](../../research/fd1/results-r1/identity_vs_ma2_waveform.svg)

![identity_vs_ma2_amplitude.svg](../../research/fd1/results-r1/identity_vs_ma2_amplitude.svg)

![ma2_phase_response.svg](../../research/fd1/results-r1/ma2_phase_response.svg)

![reconstruction_residuals.svg](../../research/fd1/results-r1/reconstruction_residuals.svg)

## Evidence and verification

The manifest binds every artifact, table raw/decoded digest, exact chart-source association, frozen expectation, accepted prerequisite pins, selected fixture identities, historical TensorSpace implementation source, FD1 implementation revision, and this report-copy byte association. Package verification is package-only and does not claim to rerun CP2.4 prerequisite gates.

No unexpected numerical deviation was hidden. This report is descriptive and limited to the frozen synthetic inputs. FD1 stops for architectural review; FD1 acceptance and FD2 remain out of scope.
