# A1 Forecasting Architecture

**Status:** A1.0 contracts, A1.1 baselines, and A1.2 in-memory walk-forward execution are implemented. Outcome evaluation, persistence, and A1 fingerprinting are not implemented.

## Responsibilities and dependencies

- **Domain** owns immutable financial data, instrument identity, market-data provenance, and `ForecastHorizon`. It has no dependency on providers, storage, hosts, or TensorSpace.
- **Analysis** owns numerical adapters. Its current TensorSpace adapter evaluates an existing harmonic snapshot; it is not a forecast model. TensorSpace remains confined to Analysis.
- **Research** owns `IForecastModel`, the immutable naive and historical-drift implementations, model requests/results, status/diagnostic contracts, training-window and walk-forward specifications, and evaluation policy. It does not depend on CLI, persistence, or MarketData implementations.
- **Application** constructs point-in-time training inputs, maps origins and horizons through `ITradingCalendar`, coordinates sequential model execution, validates results, and retains an in-memory outcome ledger. It does not collect outcomes, evaluate metrics, or persist A1 results.
- **MarketData** owns trading-calendar and source contracts. Research does not take a dependency on its calendar implementation.
- **CLI** remains an executable host; A1.0 adds no command or forecasting logic to CLI.

The project-reference graph is unchanged: Domain has no project dependencies; MarketData -> Domain; Analysis -> Domain + TensorSpace.SignalProcessing; Research -> Domain + Analysis; Application -> Domain + Research + MarketData; CLI -> Application.

## Model boundary

`IForecastModel` exposes an immutable `ForecastModelRequest` and a `CancellationToken`, and returns a `ForecastModelResult`. The request contains the instrument, origin session, explicit UTC information cutoff, eligible training observations with effective availability times, explicit horizon-to-target-session mappings, canonical model configuration, optional seed, and an optional expected-session sequence. It contains no snapshot, future prices, outcomes, or outcome-availability timestamps.

The request validates that observations are ordered, belong to one instrument, use one known adjusted-price policy, are available by the cutoff, and end at the origin session. The initial cutoff policy is intentionally strict: the cutoff equals the origin adjusted-close observation's known availability timestamp. Each target session must be after the origin and is supplied by the Application workflow using the trading calendar; Research does not infer a market calendar from a date.

`ForecastModelIdentity` is the identity of the implementation actually executed, not a user-facing alias. It carries a model identifier/version and optional canonical implementation metadata. The caller must validate returned identity and all forecast targets against the request using `ForecastModelResult.ValidateFor`.

Each `ForecastHorizonResult` records horizon, target session, explicit status, optional positive predicted adjusted close, and immutable diagnostics. Success requires a positive prediction; every non-success status forbids a numeric prediction. Statuses distinguish success, insufficient history, no signal, invalid input, numerical failure, and model failure. Cancellation is represented by the execution task's cancellation, not a fabricated forecast value.

## A1.1 baseline implementations

`NaiveForecastModel` (`baseline.naive`, `1.0`) repeats the last eligible origin adjusted close for each explicit target. `HistoricalDriftForecastModel` (`baseline.drift`, `1.0`) estimates the arithmetic mean of consecutive one-session simple returns and compounds it by each integer trading-session horizon, using checked decimal arithmetic only. Both reject nonempty model configuration, ignore optional seeds, validate their results against the request, and propagate cancellation.

Drift requires a caller-supplied `TrainingSessionSequence` containing the expected trading-session dates and calendar identifier/version. The Application coordinator derives it using the configured calendar; Research does not depend on MarketData or infer session continuity from calendar-day differences. The sequence can include expected sessions absent from the observations, including a missing rolling-window prefix; request construction permits this representation and drift still returns per-target `InvalidInput` unless observations exactly match the sequence. Fewer than two observations yield per-target `InsufficientHistory`; overflow and nonpositive growth/predictions yield `NumericalFailure` with diagnostics. A compounding failure at one horizon does not discard other successful horizon results.

## Training and evaluation contracts

`TrainingWindowSpecification` is versioned and distinguishes expanding and rolling windows. Its minimum is an observation count; rolling maximum is explicitly a count of trading sessions. The Application training-window builder uses the earliest point-in-time eligible observation as the expanding start because the current specification has no separate training-history start. Missing sessions are rejected or retained without imputation according to policy.

`WalkForwardSpecification` versions the origin range/stride, horizons, cutoff policy, training window, and evaluation policy. The evaluation contract versions the target-session window, selected metric names, missing-outcome policy, directional-accuracy tie behavior, and zero-naive-error denominator behavior. No metric is calculated in A1.0.

### Evaluation record design (planned)

A future versioned evaluation record will refer to a forecast by the A1 experiment-specification fingerprint, model identity, instrument ID, origin session and information cutoff, target session, and trading-session horizon. An observed outcome will carry the target adjusted close and its actual UTC availability timestamp; it is eligible only after it becomes available. A missing/not-yet-available outcome will use an explicit outcome status with no numeric value, not an ambiguous nullable price. Forecast failures/no-signal outcomes remain in the forecast ledger but are not scored as numeric errors.

Metric definitions are fixed by the versioned evaluation schema: MAE/RMSE use predicted minus observed adjusted-close price; directional accuracy compares predicted and observed change from the same origin adjusted close, with the configured tie rule; relative MAE is model MAE divided by naive-baseline MAE, with explicit zero-denominator behavior. A change to a formula or direction convention requires a new evaluation schema version. Aggregate results are grouped by evaluation-window identity, instrument, model identity/version, and horizon; baseline comparisons use matched origin/target cohorts rather than favorable independent subsets. The evaluation-window identity includes the A1 specification fingerprint and target-session window/policy. These evaluation-record, aggregation, and metric-calculation implementations are deferred.

The future persisted forecast artifact must keep predictions/statuses separate from observed outcomes and include the A1 experiment fingerprint. The A1.0 `ForecastModelResult` is an in-memory execution contract, not a persistence format. The existing A0 fingerprint type is not reused as an A1 identity because it omits A1 research inputs.

## A1.2 implemented workflow

1. Validate trading-session origin endpoints and construct the complete chronological origin/target schedule before model invocation.
2. Resolve each origin cutoff from the exact effective availability timestamp of its adjusted-close observation.
3. Build eligible observations and the calendar-validated training sequence for each origin; no future row or target actual is supplied to a model.
4. Execute models sequentially in stable identity order with equivalent inputs and fixed per-model configuration/seed.
5. Validate every model result and retain all origin/model/horizon outcomes, including unavailable origins, rejected/insufficient windows, returned failures, and model exceptions.
6. Propagate cancellation and return only a complete in-memory, non-persisted ledger.

The coordinator does not fit preprocessing, tune/select models, retrieve target outcomes, evaluate metrics, persist results, or compute an A1 fingerprint. The A1.2 request currently accepts only empty model configurations because the supported baseline implementations have no parameters.

Multi-session forecasts overlap across adjacent origins. Their errors are therefore dependent; future inference must account for that dependence. Hyperparameter selection must not use the final holdout outcomes.

## Out of scope

A1.2 adds no metric calculations, TensorSpace forecasting/fitting pipeline, model registry/plugin framework, CLI commands, providers, persistence format, or database. No TensorSpace algorithm is copied or reimplemented.
