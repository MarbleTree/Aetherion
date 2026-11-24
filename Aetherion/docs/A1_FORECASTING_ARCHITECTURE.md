# A1 Forecasting Architecture

**Status:** A1.0 contracts and A1.1 naive/random-walk and historical-drift models are implemented. Walk-forward execution, persistence, and evaluation are not implemented.

## Responsibilities and dependencies

- **Domain** owns immutable financial data, instrument identity, market-data provenance, and `ForecastHorizon`. It has no dependency on providers, storage, hosts, or TensorSpace.
- **Analysis** owns numerical adapters. Its current TensorSpace adapter evaluates an existing harmonic snapshot; it is not a forecast model. TensorSpace remains confined to Analysis.
- **Research** owns `IForecastModel`, the immutable naive and historical-drift implementations, model requests/results, status/diagnostic contracts, training-window and walk-forward specifications, and evaluation policy. It does not depend on CLI, persistence, or MarketData implementations.
- **Application** will later construct point-in-time inputs, map horizons to target sessions with the market calendar, coordinate model execution/evaluation, and coordinate persistence/export. No A1 walk-forward orchestration is implemented.
- **MarketData** owns trading-calendar and source contracts. Research does not take a dependency on its calendar implementation.
- **CLI** remains an executable host; A1.0 adds no command or forecasting logic to CLI.

The project-reference graph is unchanged: Domain has no project dependencies; MarketData -> Domain; Analysis -> Domain + TensorSpace.SignalProcessing; Research -> Domain + Analysis; Application -> Domain + Research + MarketData; CLI -> Application.

## Model boundary

`IForecastModel` exposes an immutable `ForecastModelRequest` and a `CancellationToken`, and returns a `ForecastModelResult`. The request contains the instrument, origin session, explicit UTC information cutoff, eligible training observations with effective availability times, explicit horizon-to-target-session mappings, canonical model configuration, and optional seed. It contains no future prices or outcomes.

The request validates that observations are ordered, belong to one instrument, use one known adjusted-price policy, are available by the cutoff, and end at the origin session. The initial cutoff policy is intentionally strict: the cutoff equals the origin adjusted-close observation's known availability timestamp. Each target session must be after the origin and is supplied by the Application workflow using the trading calendar; Research does not infer a market calendar from a date.

`ForecastModelIdentity` is the identity of the implementation actually executed, not a user-facing alias. It carries a model identifier/version and optional canonical implementation metadata. The caller must validate returned identity and all forecast targets against the request using `ForecastModelResult.ValidateFor`.

Each `ForecastHorizonResult` records horizon, target session, explicit status, optional positive predicted adjusted close, and immutable diagnostics. Success requires a positive prediction; every non-success status forbids a numeric prediction. Statuses distinguish success, insufficient history, no signal, invalid input, numerical failure, and model failure. Cancellation is represented by the execution task's cancellation, not a fabricated forecast value.

## A1.1 baseline implementations

`NaiveForecastModel` (`baseline.naive`, `1.0`) repeats the last eligible origin adjusted close for each explicit target. `HistoricalDriftForecastModel` (`baseline.drift`, `1.0`) estimates the arithmetic mean of consecutive one-session simple returns and compounds it by each integer trading-session horizon, using checked decimal arithmetic only. Both reject nonempty model configuration, ignore optional seeds, validate their results against the request, and propagate cancellation.

Drift requires a caller-supplied `TrainingSessionSequence` containing the expected trading-session dates and calendar identifier/version. The caller must derive it from calendar-based validation; Research does not reference MarketData or guess session continuity from calendar-day differences. Fewer than two observations yield per-target `InsufficientHistory`; absent or mismatched continuity yields per-target `InvalidInput`; overflow and nonpositive growth/predictions yield `NumericalFailure` with diagnostics. A compounding failure at one horizon does not discard other successful horizon results.

## A1.1 baseline implementations

`NaiveForecastModel` (`baseline.naive`, `1.0`) repeats the last eligible origin adjusted close for each explicit target. `HistoricalDriftForecastModel` (`baseline.drift`, `1.0`) estimates the arithmetic mean of consecutive one-session simple returns and compounds it by each integer trading-session horizon, using checked decimal arithmetic only. Both reject nonempty model configuration, ignore optional seeds, validate their results against the request, and propagate cancellation. Drift requires a caller-supplied `TrainingSessionSequence` with calendar identifier/version and expected trading-session dates; the model rejects missing/unverified sequence coverage rather than guessing from dates or using a MarketData calendar dependency.

Fewer than two drift observations produce per-target `InsufficientHistory`; absent or mismatched session continuity produces per-target `InvalidInput`; overflow and nonpositive growth/predictions produce `NumericalFailure` with stable diagnostics. Per-horizon compounding failures do not discard successful forecasts at other horizons. These implementations do not establish point-in-time source truth beyond the request's explicit provenance values.

## Training and evaluation contracts

`TrainingWindowSpecification` is versioned and distinguishes expanding and rolling windows. Its minimum is an observation count; rolling maximum is explicitly a count of trading sessions. Missing sessions are either a window rejection or remain absent without imputation. These are specifications only; no window generator exists.

`WalkForwardSpecification` versions the origin range/stride, horizons, cutoff policy, training window, and evaluation policy. The evaluation contract versions the target-session window, selected metric names, missing-outcome policy, directional-accuracy tie behavior, and zero-naive-error denominator behavior. No metric is calculated in A1.0.

### Evaluation record design (planned)

A future versioned evaluation record will refer to a forecast by the A1 experiment-specification fingerprint, model identity, instrument ID, origin session and information cutoff, target session, and trading-session horizon. An observed outcome will carry the target adjusted close and its actual UTC availability timestamp; it is eligible only after it becomes available. A missing/not-yet-available outcome will use an explicit outcome status with no numeric value, not an ambiguous nullable price. Forecast failures/no-signal outcomes remain in the forecast ledger but are not scored as numeric errors.

Metric definitions are fixed by the versioned evaluation schema: MAE/RMSE use predicted minus observed adjusted-close price; directional accuracy compares predicted and observed change from the same origin adjusted close, with the configured tie rule; relative MAE is model MAE divided by naive-baseline MAE, with explicit zero-denominator behavior. A change to a formula or direction convention requires a new evaluation schema version. Aggregate results are grouped by evaluation-window identity, instrument, model identity/version, and horizon; baseline comparisons use matched origin/target cohorts rather than favorable independent subsets. The evaluation-window identity includes the A1 specification fingerprint and target-session window/policy. These evaluation-record, aggregation, and metric-calculation implementations are deferred.

The future persisted forecast artifact must keep predictions/statuses separate from observed outcomes and include the A1 experiment fingerprint. The A1.0 `ForecastModelResult` is an in-memory execution contract, not a persistence format. The existing A0 fingerprint type is not reused as an A1 identity because it omits A1 research inputs.

## Future workflow (planned)

1. Select an origin and its actual adjusted-close availability timestamp.
2. Select only observations and revisions known by that cutoff; reject unknown point-in-time availability rather than inventing it.
3. Apply the versioned session-based training-window policy without forward filling/interpolation.
4. Fit preprocessing and select/configure model parameters using the training portion and only pre-origin validation history.
5. Map each requested horizon to a target session and call the model with no future outcomes.
6. Retain every per-horizon status and diagnostic, including no-signal and failure cases.
7. After forecast generation, retrieve outcomes with their actual availability times and evaluate only eligible completed targets.
8. Advance origins chronologically. Compare models on the same instruments, origins, cutoffs, horizons, target sessions, and outcome-availability policy.

Multi-session forecasts overlap across adjacent origins. Their errors are therefore dependent; future inference must account for that dependence. Hyperparameter selection must not use the final holdout outcomes.

## Out of scope

A1.1 adds no walk-forward runner, metric calculations, TensorSpace fitting/extrapolation pipeline, model registry/plugin framework, CLI commands, providers, new persistence format, or database. No TensorSpace algorithm is copied or reimplemented.
