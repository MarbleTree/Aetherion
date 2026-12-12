# Aetherion FD4 — Mixed and Irregular Signal Analysis R1

**Status:** Bounded candidate for architectural review; not FD4 acceptance.
**Frozen expectations:** `d3b1e8bdb8b129a7ab55130b6a1af2efc5325506` (blob `eda30b1b5a426d77a849ddeb3d1eeef07892eb09`).
**Primary configurations:** 168; component-level TensorSpace evaluations: 1071; total TensorSpace forward evaluations: 1079.
**Scope:** Deterministic analytical controls and selected accepted L10–L13 baseline fixture observations; no forecasting or real-market inputs.

## Inventory and numerical validation

- 168 primary configurations: 160 analytical plus 8 accepted-fixture demonstration configurations.
- 256 fixture source-coordinate associations, including actual MA-5 historical warm-up.
- 214276/214276 independently evaluated mandatory checks passed.
- TensorSpace forward coefficients and their actual frequency coordinates were compared with independent direct references; sample count, FFT length, DC/Nyquist and Parseval conventions are retained.
- Per-component local mean/OLS projections, original and causally smoothed samples, removed components and residuals are independently reconciled; component complex additivity and energy cross terms are recorded separately.

## Descriptive scientific outcomes

- A01 rectangular/raw periodic measurement sample: 1 target rows; corresponding mean-centered sample: 1 rows. Dedicated A10 level-only controls compare raw rectangular/Hann/Hamming, mean-centered equivalents, and selected OLS equivalents. Detailed estimates are in `component_metrics.csv.gz`; no preprocessing ranking is implied.
- In A10, raw Hann weighting of the constant level gives DC amplitude 2 and non-DC level energy 128; Hamming gives 2.16 and 108.339. Mean-centered and OLS-Hann level non-DC energies are 0 and 0; these constant-only outcomes do not imply that either treatment removes trend leakage.
- For A02's linear trend component, non-DC energy is raw 34.1376, mean-centered 8.736, and OLS-detrended 2.02764e-31. This is a finite synthetic control, not a claim about real-data trend truth.
- A01 periodic_1 coherent-gain-corrected amplitude retention across identity/MA-2/MA-3/MA-5 is identity 0.966154, trailing_ma2 0.891602, trailing_ma3 0.772296, trailing_ma5 0.454419; smoothing reduces this known bin-centered component progressively in this control.
- A03's irregular-plus-two-tone control has raw periodic_1 retention 0.99113, mean-centered retention 0.99113, 6 unmatched peaks and status `resolved`. The irregular component is deterministic and structured, not presumed white.
- Disturbance retention at the latest isolated A04c observation is 1 under identity/rectangular analysis; the A06 latest impulse under trailing-MA5, OLS and Hann has endpoint retention 0.000116734. The full weighted total/background/impulse sequences remain separate in the tables.
- A09/A09b long-period controls initially contain only raw identity comparisons in the frozen 168-configuration V1 campaign; the separately frozen `LONG_PERIOD_SUPPLEMENT_EXPECTATIONS_V1.md` adds OLS, MA-5, and Hann comparisons without rewriting V1 evidence. See the linked supplemental report for those additional measurements.
- The deterministic irregular component has fixed finite spectral structure by construction. It is not treated as white noise or assumed frequency-free.
- Window multiplication spreads a constant level across bins for nonconstant tapers; mean removal reduces the level component but is not assumed to remove trend leakage. The analytic `DFT(Lw)=L·DFT(w)` check is a mandatory numerical identity.
- Local linear detrending may attenuate long-period partial cycles; the fitted trend is only a window-local least-squares description, not a claim about a true underlying process.
- Smoothing and tapering alter mixed component amplitudes, phases, neighborhoods, and impulse contributions. Those changes are descriptive and no method is required to outperform another.
- Resolution and unmatched-peak labels use the frozen operational definitions and are not generalized beyond these finite controls.

## Charts

- `component_decomposition.svg` — sources: control_inventory.csv.gz, series_samples.csv.gz.
- `level_window_dc_spreading.svg` — sources: spectra.csv.gz, component_metrics.csv.gz.
- `trend_detrending.svg` — sources: fit_metrics.csv.gz, spectra.csv.gz.
- `smoothing_mixed_components.svg` — sources: series_samples.csv.gz, component_metrics.csv.gz.
- `complex_component_attribution.svg` — sources: spectra.csv.gz, component_metrics.csv.gz.
- `irregular_peak_distinguishability.svg` — sources: peak_metrics.csv.gz, spectra.csv.gz.
- `disturbance_endpoint_sensitivity.svg` — sources: series_samples.csv.gz, component_metrics.csv.gz.
- `accepted_mixed_fixtures.svg` — sources: fixture_provenance.csv.gz, series_samples.csv.gz.

## Limitations

Findings characterize only frozen deterministic controls and selected eligible rounded fixtures. Ground-truth attribution is experimental validation only. The existing TensorSpace estimator provides nonnegative frequency bins; direct DFT is research reference, not a TensorSpace inverse. No component-selection/reconstruction, forecasting, extrapolation, market/investment, denoising, automatic method choice, or production conclusion is supported. Preserve accepted FD1–FD3 evidence and stop for architectural review before FD4 acceptance or FD5 implementation.
