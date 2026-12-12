# Aetherion FD3 — Corrected Scientific Report R2

**Status:** Corrected FD3 candidate for architectural review; not FD3 acceptance.
**Report handling:** The original R1 report body is reproduced verbatim below, followed by the targeted F1–F5 correction addendum.

---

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


## Targeted final-review corrections F1–F5

The original V1 package remains preserved byte-for-byte at `Aetherion/research/fd3/results-r1/`. In corrected R2, six original tables and all eight charts remain byte-identical; `peak_metrics.csv.gz` is corrected for pair-level fields, and `endpoint_disturbance_metrics.csv.gz` is added. The original and corrected peak table SHA-256 values are `c87959eb0a1c3e6f60434472acf30580c08a78eea5da319481355b7a390e9fc1` and `d2117c6bfab5f13a0400ba74c41327fdee32bb6c5b726ebc89dfe24c44e33489`. 133 peak-metric cells changed; only `peakSeparationCycles`, `valleyAmplitude`, and `resolvedPair` for the two components of two-tone series were eligible. The manifest's `peakMetricCorrections` ledger records each affected series/component/field, reason, and exact old/new value. The corrected verifier independently recomputes component and peak descriptions from verified TensorSpace coefficients and sample rows, and separately reconciles direct-DFT coefficients/errors, raw and corrected amplitudes, frequency/N/L associations, DC/Nyquist semantics, phase/origin adjustment, Parseval and DC/non-DC energy. Descriptive pair resolution remains an outcome, never a mathematical pass/fail criterion. Numeric fields, nullable fields, integer/categorical fields, manifest numbers, artifact records, exact primary keys, and Git-object source associations are checked explicitly.

### Supplemental fixed-physical-frequency resolution control

The separately frozen supplement uses exactly four lengths for the same fixed pair `f1=1/16`, `f2=5/64`, `Δf=1/64`; it does not change original V1 or its 170 series. The unchanged V1 two-peak criterion is applied:

| N | Separation (observation bins) | Detected f1 peak | Detected f2 peak | Intervening valley | Resolved |
|---:|---:|---:|---:|---:|:---:|
| 32 | 0.500 | 0.06250000 | 0.06250000 | 1.2057558 | false |
| 64 | 1.000 | 0.07812500 | 0.07812500 | 1 | false |
| 128 | 2.000 | 0.06250000 | 0.07812500 | 2.0277942e-16 | true |
| 256 | 4.000 | 0.06250000 | 0.07812500 | 2.8220303e-16 | true |

Supplement protocol revision `cd5ee30b0b6e74ecc4e9f8cfed6711c73d07943b` (blob `bf048263926149c8cb7ba6897a69f96f0ad30ceb`); supplemental package identity `aetherion.a2.fd3.fixed-frequency-resolution-supplement.v1:bc1f9491be161dc99fcfb31c7537c68292ca4753acfa4f8f32e21b25ddb17025`, manifest SHA-256 `75be083a1a4ceea1a0e44a960f3365473a07500778ab81d43c35a67b495b533d`. These four outcomes are descriptive; no specific resolution result was required.

### Fixture DC spreading and endpoint disturbance accounting

For accepted L05/L06 Close values, multiplying a nonzero constant level by a nonconstant window produces non-DC spectral structure. Separating the DC bin after the FFT does not undo the non-DC spreading introduced by tapering before the FFT. Thus the strongest non-DC fixture bin is not necessarily an underlying periodic component. No mean removal or detrending was applied to the original campaign.

For the isolated endpoint disturbance, the table below separates the weighted total sample, the periodic background contribution, and the isolated impulse contribution (`2 × windowWeight`) for periodic Hann:

| Window start | Disturbance local index | Weight | Weighted total sample value | Weighted periodic background | Weighted isolated disturbance |
|---:|---:|---:|---:|---:|---:|
| 0 | 63 | 0.00240764 | 0.00703964 | 0.00222437 | 0.00481527 |
| 32 | 31 | 0.99759236 | 2.91683989 | 0.92165517 | 1.99518473 |
| 63 | 0 | 0.00000000 | 0.00000000 | 0.00000000 | 0.00000000 |

Mean-centered versus raw-level fixture analysis is recorded only as a proposed FD4 research question; no FD4 implementation is authorized. All original FD3 tolerances remain unchanged. The only added corrected-package table is `endpoint_disturbance_metrics.csv.gz`, which records this decomposition; original R1 table bytes, chart bytes, and measured TensorSpace coefficients are preserved exactly.
