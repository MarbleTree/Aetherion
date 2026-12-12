# Aetherion FD5.1 — Mathematical Reconstruction Controls R1

**Status:** FD5.1 review candidate. The protocol is frozen in `Aetherion/docs/FD5_1_FROZEN_PROTOCOL.md`; this report is bound by the package manifest. The inverse transform is research-only and is not a TensorSpace API.

## Scope and method

The study used the 18 accepted FD1/FD4 analytical definitions on native support, Identity transformation, D=0, rectangular weights and CS0. Each independent package execution made 18 fresh TensorSpace `SpectralEstimator` calls. RM1 used the TensorSpace-derived spectrum for RT1/W; RM2 used the same spectrum for RT2/R. No previously accepted spectrum substituted for a fresh call. The independent direct DFT and research-only direct IDFT were used as references and controls.

## Inventory

- 18 configurations; 18 forward spectrum evaluations and 18 CS0 results per package execution.
- 36 reconstruction outputs: RT1=18 and RT2=18; RT3=0.
- 36 available RT4 comparisons against P, stored in the separate availability table.
- 6,138 representation samples; 1,023 signed spectrum coefficients; 529 CS0 component groups; 2,046 reconstruction samples; 108 metric rows; 469 mandatory numeric-validation rows.

## Numerical correctness

All 469 mandatory numerical checks passed. Maximum TensorSpace/direct-DFT coefficient difference was `1.1543751739632723E-11` (largest fixture τx `2.2737367544323206E-09`). Maximum sample reconstruction error was `5.684341886080801E-13`; maximum imaginary residual was `1.711177222335585E-13`. Maximum Parseval energy discrepancy was `5.820766091346741E-11` (largest fixture τE `2.2758115392207398E-07`). All measured values met the frozen operand-scale bounds.

Odd-N controls have no Nyquist singleton; even-N controls have exactly one. DC occurs once, interior coefficients are conjugate-paired, and CS0 retains zero-valued groups. Under rectangular preprocessing RM1 and RM2 produced bit-identical outputs on their distinct RT1/RT2 target records; both matched their declared arrays within τx. MAE, RMSE and maximum absolute error are reported for every output on full matched support.

## Scientific interpretation and limitations

These controls establish numerical behavior only for the frozen finite analytical fixtures. Full-spectrum reconstruction verifies the transform conventions and finite-window inversion; it does not demonstrate scientific usefulness of component selection. No forecasting, extrapolation, market behavior, smoothing superiority or optimal selection conclusion follows. The direct IDFT is a research reference because TensorSpace exposes no public inverse/full-spectrum API. Accepted historical prerequisites were checked as recorded pins and exact report-copy associations; their numerical campaigns were not rerun.

No deviations, unavailable mandatory checks, or threshold changes were permitted. The evidence package identity and manifest digest are reported outside this file to avoid a manifest/report hash cycle.
