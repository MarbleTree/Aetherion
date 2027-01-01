# FD5.5 — Practical Scientific Integration and Visualization

**Status:** FD5.5-A implementation closure is approved at `b8787e045acaddf0b2fd5a18a54bfa545ad1ee6c`. FD5.5-B-R1 implementation closure is recorded at `ee833bf9224529ec3ca3b83a3b2269058cfa9ea1`. FD5.5-C implementation closure and the completion of the FD5 implementation phase are recorded below. This is implementation completion, not formal scientific acceptance. Existing scientific acceptance and verification deferrals remain unchanged.

## Milestones and boundaries

- **FD5.5-A — Integrated Scientific Analysis Engine:** reusable, configurable analysis for finite observation series and synthetic signals; structured results and explicitly bounded comparisons. Implementation closure is approved at the revision above.
- **FD5.5-B — Scientific Visualization:** reusable ScottPlot rendering, machine-readable summaries, bounded comparison reporting, and `scientific` CLI commands. This implementation stops for architectural review.
- **FD5.5-C — Practical Market Data Exploration:** the authorized SPY exploration is complete; see [`FD5_5C_MARKET_EXPLORATION.md`](FD5_5C_MARKET_EXPLORATION.md). It is retrospective reconstruction, not acceptance or forecasting.

The original FD5 scientific acceptance milestone is retained as deferred stabilization work. Historical scientific protocols, acceptance requirements, evidence, and interpretation rules are not deleted or reinterpreted. FD5.5-A does not require accepted FD5.3 packages, run historical campaigns, or establish scientific acceptance.

## Architecture and project placement

- **TensorSpace** remains the general-purpose numerical library. No TensorSpace project, source, API, or tests were changed.
- **`Aetherion.Analysis`** hosts the application-independent configuration, analysis engine, results, shared FD5 selector and dynamic-fidelity implementations. It depends on the existing `TensorSpace.SignalProcessing` package and `Aetherion.Domain`; it does not depend on research runners, tests, CLI, visualization, or a desktop UI.
- **FD5 research runner** now references `Aetherion.Analysis`. Its selection facade delegates to the shared selector; the G7 inventory/execution remains research-only. The runner's scientific entry points retain their behavior. The dependency direction is runner → Analysis → TensorSpace, never production → research runner.
- **`Aetherion.Visualization`** consumes `Aetherion.Analysis` directly and owns the ScottPlot renderer and report writer. Its pre-existing `Aetherion.Application` dependency remains for the existing forecast/replay chart; scientific visualization does not call that application path. No new plotting dependency or numerical implementation was added.
- **Aetherion CLI** consumes Analysis and Visualization, owns JSON input/configuration, invocation, output directories, and the deterministic `scientific demo` entry point. The renderer is independent of CLI parsing and can be reused by a future desktop application. No desktop UI, service, database, web API, plugin framework, or formal evidence-package workflow was added.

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

## FD5.5-B visualization and reporting

- `ScientificAnalysisPngRenderer` generates signal/domain panels, a one-sided selected/unselected spectrum, bounded per-component and full-reconstruction charts, first/second-difference and turning-point charts, endpoint details, and compatible-domain comparison overlays. It plots the engine's returned arrays/metrics and selector contributions; it does not detect turning points or recompute scientific analyses. Absolute observation coordinates drive alignment; optional dates are labels only.
- `ScientificAnalysisReportWriter` emits `analysis-summary.json` and, for multiple configurations, `comparison-summary.md`. Metrics retain value, unit, denominator, status, and reason; frequency groups retain normalized one-sided amplitudes and selection/energy metadata. Different smoothing targets and original-domain discrepancy are described separately. No ranking or automatic parameter search is performed.
- `scientific run --config <file>` accepts finite observations, units, absolute/local origins, an explicit window, optional ISO-date labels, and one or more typed analysis configurations. `--output-dir`, `--charts`, `--endpoint-length`, and `--max-components` are supported. Output files are not overwritten.
- The deterministic demo command is:

  ```powershell
  dotnet run --project .\Aetherion\src\Aetherion.Cli\Aetherion.Cli.csproj -- scientific demo --output-dir .\artifacts\fd5.5b-demo
  ```

  It declares 64 common analysis observations after three actual warm-up observations; the signal includes a linear trend, two periodic terms, and a higher-frequency disturbance. It compares Identity/RM2, MA-2/RM2, and MA-2/RM3 using CS1 Top-K=2 and transformed-signal targets. The synthetic input is not market-performance evidence.

  A configured run is invoked as:

  ```powershell
  dotnet run --project .\Aetherion\src\Aetherion.Cli\Aetherion.Cli.csproj -- scientific run --config .\scientific-analysis.json
  ```

  Minimal JSON shape (repeat the `configurations` entry for explicitly bounded comparisons):

  ```json
  {
	"schemaId": "aetherion.scientific-analysis-config.v1",
	"schemaVersion": 1,
	"outputDirectory": "scientific-output",
	"input": {
	  "supportId": "example-series",
	  "observations": [10, 11, 12, 11, 10, 9, 10, 11, 12],
	  "absoluteObservationOrigin": 300,
	  "localSampleOrigin": 40,
	  "sourceUnit": "USD/share",
	  "signalUnit": "USD/share",
	  "observationDates": ["2025-01-02", "2025-01-03", "2025-01-06", "2025-01-07", "2025-01-08", "2025-01-09", "2025-01-10", "2025-01-13", "2025-01-14"]
	},
	"configurations": [{
	  "configurationId": "identity-rm2",
	  "observationWindow": { "startIndex": 1, "count": 8 },
	  "smoothing": "identity",
	  "removedComponent": "none",
	  "spectralWindow": "rectangular",
	  "selection": { "method": "cs1", "topK": 2 },
	  "reconstructionMethod": "rm2",
	  "reconstructionTarget": "untaperedResidual"
	}]
  }
  ```

  Select chart subsets with `--charts signal,frequency,waves,dynamics,endpoint,comparison`; names are comma-separated and all chart types are enabled by default. Endpoint length defaults to 10 and only affects display. The output root contains collision-free configuration subdirectories, `configuration-comparison.png` when requested, `analysis-summary.json`, and `comparison-summary.md` for multiple configurations.

## FD5.5-B-R1 targeted visualization corrections

- `RenderComparison()` still selects only one compatible support/domain/unit group. The chart now names displayed and omitted configurations and gives the omitted count; chart metadata and `comparison-summary.md` retain each configuration's display decision and omission reason, including unavailable reconstruction, incompatible support/domain/unit/coordinates, and membership in another compatible group. Every supplied analysis remains in the JSON and Markdown reports; no ranking or automatic selection was added.
- Wave decomposition renders zero-frequency DC contributions in a separate chart, with period explicitly undefined and a label distinguishing DC from an RM3 fitted intercept. Only positive-frequency periodic contributions consume `MaximumVisibleComponents`; omitted counts reflect that periodic-only limit. The engine's contribution arrays and full reconstruction are unchanged.
- The deterministic demo was generated through `ScientificAnalysisCliHost` from the existing focused integration-test host. A six-chart representative set is available in `docs/FD5_5B_R1_Demo/`: `signal-comparison.png`, `frequency-spectrum.png`, `wave-combined-reconstruction.png`, `turning-points.png`, `endpoint-detail.png`, and `configuration-comparison.png`. Direct `dotnet run ... scientific demo` remains subject to the prior Windows Application Control block (`0x800711C7`). PNG structure was checked, but the session image reader could not load image bytes for visual inspection; readability review remains outstanding.

## FD5.5-B-R1 implementation closure

- Implementation closure is recorded at `ee833bf9224529ec3ca3b83a3b2269058cfa9ea1`. F1 explicitly identifies displayed/omitted comparison configurations and omission reasons while preserving all analyses in reports. F2 renders zero-frequency DC separately from positive-frequency periodic components and RM3 fitted intercepts; only positive-frequency components consume the display limit.
- The focused `ScientificVisualizationIntegrationTests` passed 5/5. The deterministic synthetic demonstration was successfully generated through the existing focused integration-test host, with six representative charts in `docs/FD5_5B_R1_Demo/`. The direct CLI invocation remains subject to Windows Application Control (`0x800711C7`); PNG structure was checked, but visual inspection remains outstanding because the session image reader could not load image bytes.

## FD5.5-C practical SPY exploration

- Reused the admitted `SPY-Aetherion-A1.8-YahooChart-2y` dataset (500 rows, 2024-11-25 through 2026-11-23; endpoint coordinate 499) without changing or committing the CSV. The exact source hash, existing import identity, provider/adjustment caveats, availability/provenance limits, support coordinates, fixed matrix, aliases, and reproduction commands are recorded in the exploration report and matrix.
- The existing CLI completed all 11 unique configurations, all available, and generated 180 chart artifacts plus JSON/Markdown analysis/comparison reports. Of 55 pairwise comparisons, 36 were available and 19 were explicitly unavailable due to incompatible supports. The C2 supports were not overlaid as identical; the compatible overlay names its 9 displayed configurations and 2 omitted supports. The existing FD5.4 matched-overlap analyzer was used for nested-window comparisons. No new numerical algorithm or production implementation was added.
- A 13-chart representative set is committed under `docs/FD5_5C_Demo/`. PNG signatures/dimensions were checked; visual inspection remains outstanding because the session image reader could not load image bytes. The temporary integration-test host method used to extract matched-overlap values and filter two renderer overlays was removed after generating its outputs. The full generated run and source-bearing CLI input remain ignored local artifacts.
- C1 showed increasing smoothing deviation and lower transformed-target error alongside higher original-domain discrepancy; C2 selected different frequencies across supports and was interpreted using matched overlaps rather than direct full-window ranking; C3 increased retained energy with K while endpoint slope/direction behavior was not monotonic. RM2/RM3 outputs agreed to floating-point residuals for matched K, with all RM3 fits available and full-rank. No winner or forecasting claim is made.
- The direct scientific CLI succeeded for this historical run. This does not revise the separate FD5.5-B-R1 synthetic-demo launch limitation. Formal scientific acceptance, FD5.3 verification/campaign work, full regression, hosted execution, and outstanding visual inspection remain deferred.
- Following FD5.5-C, Desktop UI0 architecture/technology selection and FD6 wave extrapolation/forecasting are separate development tracks that may proceed in parallel after their respective authorizations. UI0 planning is recorded in the desktop documents; WPF is proposed, not approved. FD6 implementation and UI1 remain unauthorized pending their separate reviews.

## FD5.5-C implementation closure and FD5 implementation phase completion

- **Implementation disposition:** The authorized FD5.5-C SPY exploration is complete. All 11 unique configurations reportedly completed and all 11 analyses were available; 180 chart artifacts were generated, with 13 representative charts retained. Of 55 pairwise comparisons, 36 were compatible/available and 19 were explicitly unavailable because their supports were incompatible. The complete exploratory account and output limitations remain in [`FD5_5C_MARKET_EXPLORATION.md`](FD5_5C_MARKET_EXPLORATION.md).
- **Existing findings:** C1 showed greater smoothing deviation, lower transformed-target error and higher original-domain discrepancy as smoothing increased. C2 selected different frequencies across observation supports and required matched-overlap interpretation rather than full-window ranking. C3 retained more energy as K increased, while endpoint slope/direction behavior was not monotonic. Matched-K RM2/RM3 reconstructions agreed to floating-point residuals; RM3 fits were available and full-rank. No configuration winner or forecasting claim is made.
- **Closure boundary:** FD5 implementation work is complete. No FD5.5-C-R1 is required and no additional regression testing is required for this implementation closure. This does not claim that a full regression suite was run or that scientific findings were accepted. Formal scientific acceptance, FD5.3 verification/campaign, full regression, hosted execution, and the historical CP2.4 scope-artifact limitation remain deferred as previously recorded.
- **Nonblocking observations retained:** O1 dominant-frequency sensitivity to observation support; O2 transformed-target fidelity versus original-signal discrepancy; O3 historical reconstruction fidelity versus endpoint fidelity; O4 reusable matched-overlap analysis and experiment-specific comparison views; O5 historical availability and adjustment provenance limitations; O6 outstanding actual PNG visual inspection; O7 unconfirmed market-data redistribution terms. These observations do not block implementation closure and are not resolved by the desktop plan.

## Focused validation and known limitations

- The IntegrationTests project build succeeded, and the focused `ScientificVisualizationIntegrationTests` passed 5/5. Controls cover empty inverse/intercept-only output, explicit failed and incompatible states, absolute support, omitted comparison configurations/reasons and report metadata, DC separation and periodic-only component limits, CLI mapping, and PNG output. No full suite was run.
- The demo's existing CLI host completed successfully when invoked from the focused integration-test process, and the six representative PNGs were generated. Direct CLI executable invocation remains blocked by Windows Application Control while loading `Aetherion.Application.dll` (`0x800711C7`). The local session image reader could not load image bytes, so chart visual inspection was not possible; no hosted execution was substituted.
- FD5.5-A-R1 Analysis and UnitTests builds succeeded, but R1 test assembly loading was blocked by Windows Application Control; zero R1 tests executed in that attempt, so no R1 pass count is claimed. The previously reported focused selector/dynamic tests remain 33/33.
- The existing quadratic direct inverse DFT may be slow for large windows. Existing public TensorSpace solver diagnostics are used; no TensorSpace or historical research change was made. Deferred technical observations remain: inverse DFT performance, additional solver diagnostic exposure, harmonic-fit cache reuse, stronger scientific compatibility, and metric status vocabulary reconciliation.
- FD5.3 formal verification/campaign, deterministic reproduction, package-level F1–F3 adversarial checks, review-candidate verification, and the documented window-identifier mismatch remain deferred; the approved historical CP2.4 scope-artifact limitation is unchanged. FD5.5 adds no acceptance manifest or scientific evidence package.
- No full regression suite, hosted workflow, scientific campaign, formal scientific acceptance, forecasting, desktop project/UI1, or FD6 implementation was performed. UI0 is documentation-only and stops for architectural and product-owner review; do not merge to main.
