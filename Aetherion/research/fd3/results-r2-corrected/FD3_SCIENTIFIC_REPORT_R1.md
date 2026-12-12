# Aetherion FD3 — Scientific Report R1

**Status:** FD3 candidate package for architectural review; this report is descriptive, not acceptance of FD3.
**Frozen expectations:** `6a51efc7c0dee78f959601b6526315564b82060d` (blob `2ae6f137310453216bea154f943dd5091c631062`).
**Execution:** 170 frozen weighted series; actual TensorSpace `SpectralEstimator`; no forecasting or real-market inputs.

## Experiment inventory

| Group | Series |
|---|---:|
| WP1 | 32 |
| WP2 | 18 |
| WP3 | 9 |
| WP4 | 12 |
| WP5 | 45 |
| WP6 | 36 |
| WP7 | 18 |
| **Total** | **170** |

## Principal scientific findings

- **Frequency grid versus observed resolution:** the fixed physical `f=1/16` WP1 control remained at that frequency for N=32, 64, 128, and 256; the maximum measured frequency and amplitude errors were 0 and 0. The frozen two-peak/3 dB-valley criterion classified 8/8 tested two-tone windows (including the selected 2/N close spacing) as resolved. These outcomes characterize the chosen amplitudes/windows, not a universal resolution limit.
- **Off-bin leakage and taper:** for the N=64 half-bin, zero-phase tone, corrected dominant amplitudes and energy outside the fixed ±2/N neighborhood were:

| Window | Corrected peak amplitude | Outside-neighborhood energy fraction |
|---|---:|---:|
| rectangular | 0.661905 | 0.100739 |
| periodic_hann | 0.849102 | 0.000870 |
| periodic_hamming | 0.820860 | 0.000888 |

  The neighborhood fraction includes main-lobe spreading; tapering also broadens the main lobe. Coherent-gain correction does not eliminate the off-bin amplitude error. Phase sensitivity across the declared offsets/phases is retained in `component_metrics.csv.gz`.
- **Zero-padding:** with N=64 held fixed, the off-bin dominant peak was:

| FFT length L | Detected peak frequency | Observation spacing 1/N | FFT grid spacing 1/L |
|---:|---:|---:|---:|
| 64 | 0.07812500 | 0.01562500 | 0.01562500 |
| 128 | 0.07812500 | 0.01562500 | 0.00781250 |
| 256 | 0.08203125 | 0.01562500 | 0.00390625 |

  The shared-frequency coefficients and weighted energy reconcile; the denser grid does not add observed history.
- **Origin and endpoint:** for the stationary N=64 control, the maximum phase error after the expected origin rotation was 3.55e-15 radians. For the disturbance at coordinate 63 under periodic Hann:

| Start | Disturbance local index | Weight | Weighted contribution |
|---:|---:|---:|---:|
| 0 | 63 | 0.002408 | 0.007040 |
| 32 | 31 | 0.997592 | 2.916840 |
| 63 | 0 | 0.000000 | 0.000000 |

  The periodic Hann endpoint weight suppresses the latest sample; this is a finite-window effect, not a forecast conclusion.
- **Trailing smoothing interaction:** for the off-bin N=64 control with the rectangular taper, corrected dominant amplitudes were:

| Preprocessing | Corrected peak amplitude |
|---|---:|
| identity | 0.911851 |
| trailing_ma2 | 0.889684 |
| trailing_ma3 | 0.843285 |
| trailing_ma5 | 0.687958 |

  The other taper/method combinations and DC/oscillatory partitions are reported separately. These values do not rank preprocessing methods.
- **Accepted fixture demonstration:** selected L05/L06 N=32 windows at ordinal 400 have these descriptive non-DC maximum bins (no ideal component target is imposed):

| Fixture | Window | Dominant non-DC frequency | Corrected amplitude |
|---|---|---:|---:|
| L05 | rectangular | 0.062500 | 2.703507 |
| L05 | periodic_hann | 0.031250 | 117.082039 |
| L05 | periodic_hamming | 0.031250 | 99.378097 |
| L06 | rectangular | 0.062500 | 2.655568 |
| L06 | periodic_hann | 0.031250 | 131.255455 |
| L06 | periodic_hamming | 0.031250 | 111.920641 |

## Numerical validation

- Mandatory checks: 14847; passed: 14847; failed: 0.
- TensorSpace's raw complex coefficients were compared with an independent direct O(L²) DFT; negative frequencies are conjugate-derived for real signals only. The estimator's rectangular amplitude normalization was kept distinct from the final observation-window-sum correction.
- Weighted Parseval uses raw (not coherent-gain-corrected) coefficients and denominator L; DC and oscillatory energy are separately retained.
- The complete check inventory, tolerances frozen before execution, and independently recomputed statuses are in `numeric_validation.csv.gz`.

## Charts

- `fixtures_endpoint_disturbance.svg` — sources: fixture_provenance.csv.gz, series_samples.csv.gz, window_metrics.csv.gz.
- `leakage_bin_alignment.svg` — sources: spectra.csv.gz, component_metrics.csv.gz.
- `length_resolution.svg` — sources: spectra.csv.gz, peak_metrics.csv.gz.
- `smoothing_taper_interaction.svg` — sources: spectra.csv.gz, component_metrics.csv.gz.
- `window_leakage_amplitude.svg` — sources: spectra.csv.gz, component_metrics.csv.gz.
- `window_origin_boundary.svg` — sources: series_samples.csv.gz, spectra.csv.gz, peak_metrics.csv.gz.
- `window_shapes_responses.svg` — sources: series_samples.csv.gz, spectra.csv.gz, window_metrics.csv.gz.
- `zero_padding_observation_history.svg` — sources: spectra.csv.gz, series_samples.csv.gz.

## Limitations

Results describe only the frozen deterministic controls and selected accepted, rounded L05/L06 fixture windows. Frequency-grid density is not physical resolution; the tested pair separations do not establish general resolving power. The energy outside declared neighborhoods is descriptive, not a universal leakage penalty. No result supports universal window selection, statistical inference, forecasting, extrapolation, market/investment conclusions, or signal reconstruction. Unfavorable taper/smoothing outcomes remain valid descriptive results. Stop for architectural review before FD3 acceptance or FD4.
