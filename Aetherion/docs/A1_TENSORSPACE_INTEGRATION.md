# A1 TensorSpace Integration Assessment

**Inspected dependency:** `TensorSpace.SignalProcessing` 1.0.0 public package, with `TensorSpace.Core` 1.0.0 and Math.NET Numerics 5.0.0 resolved transitively. Aetherion's package remains pinned and referenced only by `Aetherion.Analysis`. TensorSpace does not reference Aetherion.

**Status:** The APIs below are available public library contracts. No A1 forecasting adapter or wave-based predictor is implemented. Aetherion's existing `TensorSpaceHarmonicSignalEvaluator` is a narrow evaluator adapter only.

## Public API building blocks

### Input and numerical representation

`TensorSpace.Core.Data.SampledSeries` is immutable and contains `double` samples plus a `TimeAxis`; for `N` observations, the axis also contains `N` coordinates. Value count must equal axis count. Harmonic fitting and spectral analysis require uniform sampling with an explicit positive sample interval and unit. Default missing/infinite policies reject NaN/infinity; the algorithms do not silently impute them. Financial `decimal` adjusted closes therefore require an explicitly documented decimal-to-double conversion and tolerance policy before use.

### Preprocessing and candidate frequencies

`SignalPreprocessor` supplies mean removal and linear detrending. `SignalProcessingPipeline` composes optional preprocessing, a selected window, `SpectralEstimator`, and `SpectralPeakDetector`; `SignalProcessingPipelineOptions` exposes the preprocessing, window type/convention, and peak-detection options. For `N` input samples, the real-valued spectrum returns the one-sided `N / 2 + 1` bins through Nyquist; peak detection returns up to its configured candidate count. `PeakDetectionResult` also exposes the effective options and sampling/window metadata. Peak search bounds, minimum separation, maximum candidate count, inclusion of DC/Nyquist, and ranking metric are configurable. A successful peak-detection result may contain no peaks, which is an explicit no-candidate/no-signal condition rather than a prediction.

### Harmonic fitting

`HarmonicRegressor.Fit(SampledSeries, HarmonicFitOptions, NumericContext)` fits only the explicitly supplied frequencies in cycles/sample, strictly between zero and Nyquist (0.5). Options control linear trend and the ill-conditioning policy. It does not select frequencies. For `K` supplied frequencies, the fit returns `K` fitted harmonic components plus intercept and optional trend; reconstructed and residual series each have `N` values. `HarmonicFitResult` also exposes residual RMS/degrees of freedom and diagnostics including rank, condition estimate, solver, and warnings. `HarmonicFitResultExtensions.ToModelSnapshot` converts that fit to an immutable in-memory model snapshot.

### Evaluation and extrapolation

`HarmonicModelEvaluator.Evaluate` returns one value and `EvaluateMany` returns one value per requested sample index. They evaluate a fitted snapshot at sample indices. Extrapolation is rejected by default; `HarmonicEvaluationOptions.AllowExtrapolation` must explicitly enable coordinates outside the training interval. Extrapolation is a numerical evaluation of the fitted function, not evidence that the values forecast financial prices accurately. Mapping a trading-session horizon to a sample coordinate, dealing with missing sessions, constructing an adjusted-close prediction, and evaluating it are Aetherion responsibilities that remain unimplemented.

## Precision, configuration, and execution behavior

TensorSpace's numerical input/output is `double`; its harmonic solver uses Math.NET Numerics Householder QR and singular-value-only SVD (resolved Math.NET version 5.0.0). Harmonic fit requires at least as many observations as model parameters: intercept, optional trend, and two coefficients per frequency. Rank-deficient, ill-conditioned, insufficient-sample, non-finite, resource-budget, time-budget, cancellation, and numerical failures have explicit `NumericResult<T>` error codes; warnings are retained in successful results.

`NumericContext` carries seed, relative/absolute tolerances, resource budget, missing/infinite policies, and a cancellation token. Operations are synchronous and poll cancellation/resource limits at implementation-defined checkpoints. Cancellation cannot be assumed to interrupt every underlying Math.NET factorization immediately. `NumericResult<T>` represents expected numerical failures explicitly; invalid API arguments may still throw.

The harmonic and signal-processing descriptors expose algorithm and options/output schema versions. Aetherion must record the actual executed algorithm/model identity, package versions, frequencies, preprocessing, window, tolerances, resource policy, and relevant feature/configuration choices in its future A1 experiment specification/manifest.

## Required Aetherion steps before any wave-based forecast

Keep these distinct and independently validated:

1. Construct an eligible adjusted-close series with explicit trading-session coordinates and no unapproved imputation.
2. Fit preprocessing using training observations only.
3. Select frequency candidates under a training-only, pre-origin policy (or use explicitly configured fixed frequencies).
4. Fit the harmonic model with explicit conditioning/resource/cancellation policy.
5. Map target trading sessions to future sample coordinates and explicitly enable extrapolation only when that model's experiment specification permits it.
6. Convert the numerical output to a valid financial prediction with an explicit precision/range policy.
7. Store forecast status/diagnostics separately from later actual outcomes and evaluation metrics.

The existing evaluator adapter addresses only numerical evaluation of an already-created model. It does not perform steps 1-6 or establish leakage safety, frequency selection, or statistical usefulness.

## Gaps and deferred TensorSpace work

Aetherion does not currently have an adapter for `HarmonicRegressor` or for the spectral candidate-selection pipeline, and TensorSpace does not provide an application-specific adjusted-price forecaster or a financial model-selection policy. Aetherion must not copy or substitute those numerical algorithms. If a future A1 experiment demonstrates a missing reusable numerical capability, propose and version it as a separate TensorSpace milestone, then consume its public package contract from Analysis. No TensorSpace public contract was changed for A1.0.
