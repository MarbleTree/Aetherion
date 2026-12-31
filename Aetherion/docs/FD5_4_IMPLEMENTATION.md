# FD5.4 — Dynamic Fidelity and Endpoint Behavior

**Status: functional implementation authorized on `draft/FD5.4`; stop for architectural review after focused local validation.** FD5.3 remains implementation-complete with formal verification deferred; no FD5.3 scientific acceptance is implied or required to exercise these metrics.

## Numerical components

`Fd5DynamicFidelityAnalyzer` compares finite binary64 series only when units, representation domain, support identity, absolute observation coordinates, and local sample coordinates are compatible. It reports first differences only at observations 1 through N−1 and second differences only at observations 2 through N−1. MAE, RMSE, maximum absolute error, valid sample count, denominator, direction distributions, 3×3 direction confusion, jointly non-flat direction agreement, flat/flat count, and one-sided-flat counts remain separately available. The frozen `64 ε` amplitude-scaled first-difference threshold and first-difference-scaled second-difference threshold are applied as specified in `FD5_METRIC_CONTRACTS.md`.

Turning points use the inherited sign-sequence definition: up-to-down is a peak, down-to-up is a trough, opposite signs around a flat run produce one event at the midpoint of the first and last plateau observations, and boundaries are not inferred. The first plateau observation is the preceding non-flat difference index plus one. A dynamic-programming sequence matcher preserves order, polarity, and one-to-one pairing; its objective is maximum cardinality, minimum total absolute displacement (one observation inclusive), then the frozen lexicographically earliest coordinate-pair tie break. Match, missed, extra, signed/absolute displacement, precision/recall denominators, flat and unavailable states are retained explicitly.

Endpoint output includes both final values, signed/absolute value error, final backward first differences, signed/absolute slope error, endpoint direction agreement, and absolute/local coordinate mapping. A one-observation support has an available endpoint value and unavailable slope; empty or incompatible support does not receive a fabricated value or slope.

Window sensitivity reports full-support comparisons and a separate comparison restricted to the exact common absolute-coordinate intersection. It labels supports as identical, nested, overlapping, or disjoint and retains each window's local sample mapping. It does not silently trim a target/reconstruction support mismatch or conflate shifted coordinates. The generic comparison accepts existing A09/A09b outputs for approved window-length sensitivity and shifted A09 outputs for G7 endpoint sensitivity.

## G7 and reconstruction integration

The new G7 inventory contains only:

- `AC/G7/A09/RECT/CS0` — absolute observation coordinates 1–64, local sample coordinates 0–63.
- `AC/G7/A09/PER-HANN/CS0` — the same shifted support and CS0 selector.

Its unchanged three-output method/target matrix is rectangular RM1→RT1, rectangular RM2→RT2, and periodic-Hann RM1→RT1. `ExecuteG7EndpointShift` reuses the existing TensorSpace spectral estimator, CS0 selection, FD5 RM2 reconstruction, and direct inverse routine; it performs only the two G7 spectrum evaluations when explicitly called. It does not run the FD5.3 campaign or repeat a harmonic fit.

The existing FD5.3 reconstruction builder now associates in-memory dynamic analyses with each RT1/RT2/RT3 output using its already computed samples. RT1 compares only in W, RT2 only in R, and RT3 only in S. A separate RT4 discrepancy analysis is created only when the existing RT4 support/domain status allows comparison to P, and it remains labeled as transformed/original discrepancy. The frozen FD5.3 artifact schema, metric rows, protocol, evidence, and campaign counts are unchanged; FD5.4 metrics remain independent of evidence serialization.

## FD5.4-R1 targeted corrections

The flat-run midpoint now uses the first plateau observation (`previousIndex + 1`) for both absolute and local coordinates. `flat_no_turning_points` is reserved for comparisons where both series are classified as flat; when the reference has no turning points, precision and recall stay unavailable with explicit reasons while reconstructed extra-turn counts remain available. Window supports are classified as nested whenever one nonempty contiguous support is fully contained in the other, including suffix and interior containment.

The following observations are deferred for future integration or stabilization and are not R1 requirements:

- Complete spectral metadata for window sensitivity.
- Endpoint disturbance and taper-weight reporting.
- Dynamic metric report integration.
- Stronger configuration compatibility for scientific comparisons.
- Turning-point matching scalability.

## Focused controls and boundaries

Focused tests cover identical/constant series, increasing and decreasing linear signals, quadratic curvature, flat-threshold classification and confusion counts, periodic turns, flat runs, shifted/missing/extra turns, endpoint measures, amplitude scaling, mismatched and insufficient support, nested and shifted overlaps, and the G7 inventory/execution. The FD5.4-R1 test project build succeeded with zero warnings and errors; the focused dynamic-fidelity test run passed 19/19. An earlier FD5.4 test rerun had been blocked by Windows Application Control; no retry or hosted substitution was used for that prior blocker. No hosted validation was used. No financial or forecasting assumptions are introduced; TensorSpace and accepted evidence are unchanged.

Known deferred work remains: FD5.3's final campaign, deterministic reproduction, complete package-only verification, full public F1–F3 adversarial path, external review-candidate verification, and unresolved window-identifier mismatch. The approved historical CP2.4 scope-artifact limitation is not broadened. No hosted validation, full campaign, formal scientific acceptance, merge to main, or FD5.5 work is included in this implementation.
