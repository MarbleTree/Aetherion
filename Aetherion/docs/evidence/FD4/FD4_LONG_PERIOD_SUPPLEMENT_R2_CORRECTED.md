# Aetherion FD4 — Long-Period Final-Review Corrections R2

**Status:** Corrected evidence candidate for architectural review; not FD4 acceptance.
**Frozen correction definitions:** `6d9d2b9b61b2418fbf3607b5c7a0ab4c048ffd4a` (blob `c5c79954667560cebd3fdef401db205e681b1cef`).
**Preserved supplement:** `aetherion.a2.fd4.long-period-supplement.v1:5e8ec4db95494c1c5ed96025369550c0372a6c8badb32372c6b523790547bb97`; manifest SHA-256 `d501422b5ba266645f27516dedaccea3296b5db512ad50cfbe8e18c3c675ee6a`.
**Base FD4 package:** `aetherion.a2.fd4.mixed-irregular-signal-analysis.v1:a3d8d5cb622612c831e856e5a2ffad3abb558143abaf0fed1d8cb07ac4343d6c`; manifest SHA-256 `885d2a82c8fac226ce6a5d189a4926eed3417a0db943dbf9541d4b1c367ab76c`.
**Inventory:** 8 configurations; 48 existing TensorSpace evaluations; 48 independently reconciled spectral rows.

## A09/A09b: target preservation and combined-signal interference

The retained V1 amplitude-retention value is the coherent-gain-corrected combined-signal amplitude at the assigned bin divided by the original designated amplitude. It is not target-only retention. The additional target-component ratio is computed from that component's verified complex coefficient at the same assigned bin. The non-target complex contribution is `Xcombined − Xtarget`; its magnitude and ratio are available only when target and combined coefficients exceed their scale-aware numerical thresholds. Assigned-bin values differ from direct-frequency values at the exact physical frequency.
No original derived measurement was changed; the refined target/interference fields are additive. All original sample, spectrum, fit, measurement, and provenance tables are copied byte-for-byte from the preserved supplement.

### A09
- `identity/raw/rectangular`: target-component/original amplitude `0.84166354`; combined-signal/original amplitude `0.55272148`; assigned-bin `1`; qualifying local peak `1`; target/combined status `available` / `available`; non-target contamination ratio `0.48427941`; phase interference `0.42468701`.
- `identity/ols_linear_detrended/rectangular`: target-component/original amplitude `0.48338592`; combined-signal/original amplitude `0.48338592`; assigned-bin `1`; qualifying local peak `1`; target/combined status `available` / `available`; non-target contamination ratio `1.2839297e-16`; phase interference `0`.
- `trailing_ma5/ols_linear_detrended/rectangular`: target-component/original amplitude `0.42273482`; combined-signal/original amplitude `0.42273482`; assigned-bin `1`; qualifying local peak `1`; target/combined status `available` / `available`; non-target contamination ratio `2.1020554e-16`; phase interference `0`.
- `identity/ols_linear_detrended/periodic_hann`: target-component/original amplitude `0.46093723`; combined-signal/original amplitude `0.46093723`; assigned-bin `1`; qualifying local peak `1`; target/combined status `available` / `available`; non-target contamination ratio `0`; phase interference `0`.
### A09b
- `identity/raw/rectangular`: target-component/original amplitude `0.72630943`; combined-signal/original amplitude `1.5196074`; assigned-bin `1`; qualifying local peak `1`; target/combined status `available` / `available`; non-target contamination ratio `1.1220495`; phase interference `0.17787864`.
- `identity/ols_linear_detrended/rectangular`: target-component/original amplitude `0.60564834`; combined-signal/original amplitude `0.60564834`; assigned-bin `1`; qualifying local peak `1`; target/combined status `available` / `available`; non-target contamination ratio `0`; phase interference `0`.
- `trailing_ma5/ols_linear_detrended/rectangular`: target-component/original amplitude `0.63826247`; combined-signal/original amplitude `0.63826247`; assigned-bin `1`; qualifying local peak `1`; target/combined status `available` / `available`; non-target contamination ratio `1.9447596e-16`; phase interference `0`.
- `identity/ols_linear_detrended/periodic_hann`: target-component/original amplitude `0.87392866`; combined-signal/original amplitude `0.87392866`; assigned-bin `1`; qualifying local peak `1`; target/combined status `available` / `available`; non-target contamination ratio `0`; phase interference `0`.

The A09/A09b comparisons are finite partial-cycle observations, not exact recovery of the original physical amplitude. A lower contamination ratio or cleaner spectrum is not necessarily a more faithful reconstruction: target attenuation and interference are distinct effects. Local OLS remains a window-fitted description, not a claim that the true underlying trend is linear.

## Verification and limits

The preserved eight-configuration, 48-evaluation supplement is copied byte-for-byte for original tables. 48/48 recorded spectral rows passed independent reconciliation from the source samples; no TensorSpace calls or new FFT measurements were made. Source protocol, package, report, and historical implementation objects are pinned. The corrected chart plots target-component and combined-signal ratios separately.

The results remain synthetic and descriptive. They do not authorize frequency selection, reconstruction, forecasting, market conclusions, FD4 acceptance, or FD5 implementation.
