# FD5.5 — Practical Scientific Integration and Visualization

**Status:** FD5.5-A implementation is authorized on `draft/FD5.5`; stop for architectural review after focused local validation. FD5.5-B and FD5.5-C are not authorized. Scientific acceptance remains deferred.

## Milestones and boundaries

- **FD5.5-A — Integrated Scientific Analysis Engine:** reusable, configurable analysis for finite observation series and synthetic signals; structured results and explicitly bounded comparisons. This document records the A implementation.
- **FD5.5-B — Scientific Visualization:** future visualization and export work; not part of this implementation.
- **FD5.5-C — Practical Market Data Exploration:** future practical market-data exploration; not part of this implementation.

The original FD5 scientific acceptance milestone is retained as deferred stabilization work. Historical scientific protocols, acceptance requirements, evidence, and interpretation rules are not deleted or reinterpreted. FD5.5-A does not require accepted FD5.3 packages, run historical campaigns, or establish scientific acceptance.

## Architecture and project placement

- **TensorSpace** remains the general-purpose numerical library. No TensorSpace project, source, API, or tests were changed.
- **`Aetherion.Analysis`** hosts the application-independent configuration, analysis engine, results, shared FD5 selector and dynamic-fidelity implementations. It depends on the existing `TensorSpace.SignalProcessing` package and `Aetherion.Domain`; it does not depend on research runners, tests, CLI, visualization, or a desktop UI.
- **FD5 research runner** now references `Aetherion.Analysis`. Its selection facade delegates to the shared selector; the G7 inventory/execution remains research-only. The runner's scientific entry points retain their behavior. The dependency direction is runner → Analysis → TensorSpace, never production → research runner.
- **CLI and future desktop application** remain consumers of the Analysis API. No CLI command, visualization, desktop surface, service, database, web API, plugin framework, or evidence-package workflow was added. The runnable programmatic example below exercises the same public API intended for those consumers.

Existing implementations reused: TensorSpace `SpectralEstimator`, periodic window generation and `HarmonicRegressor`; the FD5 component-selection contracts, validation and inverse reconstruction; and the FD5 dynamic metrics implementation. The inverse remains the existing direct inverse DFT because TensorSpace has no public inverse API; its quadratic cost is a known limit, not a substitute FFT or a TensorSpace change.

## Configuration and support contracts

`ScientificAnalysisInput` snapshots finite source observations and requires explicit source/signal units, support identity, absolute-coordinate origin, and local-sample origin. `ScientificObservationWindow` gives an exact input start index and count. Coordinates are mapped without reindexing; the result records the exact support identity.

Causal trailing MA-2/3/5 requires the actual preceding `m-1` observations in the supplied input before the selected window. Those warm-up values and both coordinate maps are returned separately. No centered smoothing, forward fill, extrapolation, or future values are used. The original `P` signal remains separately available.

Typed options cover Identity/MA-2/MA-3/MA-5, no removal/mean/linear detrending, rectangular/periodic Hann/periodic Hamming, CS0–CS3, and RM1–RM3. CS4 remains unavailable in ordinary analysis. Selection parameters are validated at construction. RM/RT incompatibilities are returned as explicit `incompatible` results. RM1 targets only `W`; RM2 targets `R` or `S` with a rectangular spectrum; RM3 fits untapered `R` and may target `R` or `S`. `S` restoration adds `D` once; RM3 exposes the fitted residual intercept separately. A selected Nyquist component in RM3 is reported unsupported rather than dropped. Harmonic fitting uses TensorSpace's reject-ill-conditioning policy and does not regularize or retry with fewer frequencies.

## Result and comparison contracts

Each `ScientificAnalysisResult` identifies the requested configuration, source/signal units, warm-up, support and absolute/local coordinates. It contains distinct `P/S/D/R/w/W` representations and full signed `X[k]` bins, coefficient magnitudes, cycles/observation, periods when defined, selector decisions and energy accounting. Reconstruction includes the prescribed target/domain, pointwise MAE/RMSE/maximum error, FD5 first/second-difference, direction, turning-point and endpoint metrics, component contributions, separate restored level/intercept/trend contributions, fit diagnostics, and original-domain discrepancy only when unit/support compatibility permits it. A tapered-residual result is never represented as an original-price reconstruction. Results describe reconstruction fidelity, not forecasting accuracy or independently established physical market forces.

`ScientificAnalysisEngine.Compare` accepts one input and only the explicitly supplied configurations. It shares identical spectra, selections and harmonic fits within that request. Pairwise reconstruction metrics are produced only for matching support, units, and reconstruction domain; other pairs return an explicit unavailable reason. It does not rank, tune, optimize, or sweep configurations.

## Deterministic programmatic example

```csharp
using Aetherion.Analysis.Scientific;

const int count = 64;
double[] observations = Enumerable.Range(0, count + 1)
	.Select(index => 30 + 0.1 * index + 2 * Math.Cos(2 * Math.PI * 5 * index / count))
	.ToArray();
ScientificAnalysisInput input = new("synthetic/demo", observations, 1000, 0, "USD/share", "USD/share");
ScientificObservationWindow window = new(1, count);
ScientificAnalysisConfiguration[] configurations =
[
	new("identity-rm2", window, ScientificSmoothing.Identity, ScientificRemovedComponent.None,
		ScientificSpectralWindow.Rectangular, ScientificSelectionConfiguration.Cs1(1),
		ScientificReconstructionMethod.Rm2, ScientificReconstructionTarget.UntaperedResidual),
	new("ma2-rm3", window, ScientificSmoothing.TrailingMa2, ScientificRemovedComponent.None,
		ScientificSpectralWindow.Rectangular, ScientificSelectionConfiguration.Cs1(1),
		ScientificReconstructionMethod.Rm3, ScientificReconstructionTarget.UntaperedResidual),
];
ScientificComparisonResult comparison = new ScientificAnalysisEngine().Compare("demo", input, configurations);
ScientificAnalysisResult harmonic = comparison.Analyses.Single(result => result.ConfigurationId == "ma2-rm3");
double? dynamicMae = harmonic.Reconstruction.DynamicFidelity?.FirstDifferences.Mae.Value;
double? endpointError = harmonic.Reconstruction.DynamicFidelity?.Endpoint.AbsoluteEndpointError.Value;
```

This is a deterministic synthetic example only. Identity and MA-2 use the same declared support, MA-2 consumes the actual preceding observation, and RM2/RM3 target the untapered residual.

## FD5.5-A-R1 targeted reconstruction semantics

- RM1/RM2 preserve a valid empty selected spectrum as a zero inverse reconstruction. The empty frequency-contribution list remains empty; RM2 restores `D` once only for the transformed-signal target. Pointwise and dynamic metrics are computed against the declared target. Selection status and energy accounting remain attached to the frequency result. Failed spectra, invalid selections, and incompatible configurations remain explicit non-success states.
- RM3 passes the selected interior frequencies, including an empty collection, directly to TensorSpace `HarmonicRegressor`. The fitter's intercept remains a model parameter independent of selected DC; no periodic component is synthesized. The existing reject-ill-conditioning policy and Nyquist rejection remain in force; removed `D` is restored only for the transformed-signal target.
- Focused `ScientificAnalysisEngineTests` include controls for empty RM1, RM2/RT2, RM2/RT3; intercept-only RM3 with no selected DC; selection accounting; unsupported Nyquist; and failed spectral computation.

## Focused validation and known limitations

- `Aetherion.Analysis` project build succeeded.
- The Analysis and UnitTests projects build successfully. Focused test discovery was blocked when Windows Application Control denied loading the UnitTests assembly; 0 tests executed in the latest attempt, so no R1 test pass count is claimed.
- Existing focused FD5 selector and dynamic-fidelity tests: 33/33 passed after extraction to the shared component.
- No full regression suite, full FD5 campaign, hosted validation, scientific acceptance, or historical evidence verification was run.
- RM1/RM2 inverse reconstruction uses the existing quadratic direct inverse and may be slow for large windows. TensorSpace does not expose a reusable inverse transform; a separate TensorSpace change is not authorized.
- Fit diagnostics expose the existing TensorSpace public rank, condition, solver and fit metadata; singular-value arrays are not part of that public `Fit` result. No private TensorSpace implementation was accessed.
- Deferred observations: direct inverse DFT performance for large windows; additional TensorSpace solver diagnostic exposure; harmonic-fit cache reuse optimization; stronger scientific configuration compatibility; and common metric status vocabulary reconciliation.
- The inherited FD5.3 formal verification/campaign, deterministic reproduction, package-level F1–F3 adversarial checks, review-candidate verification, and documented window-identifier mismatch remain deferred. The approved historical CP2.4 scope-artifact limitation is unchanged.
- Visualization, PNG generation, interactive UI, real-market experiments, forecasting, and the original scientific acceptance milestone remain deferred. No subsequent milestone is authorized by this implementation.
