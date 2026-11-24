# A1.6 Controlled Out-of-Sample Validation Design

## Purpose and boundary

A1.6 is a thin validation layer above the accepted A1.5 research workflow. It runs reproducible synthetic experiments through the existing `A1ResearchExperimentRunner`, which in turn reuses the A1.2 walk-forward coordinator and A1.4 evaluation. It compares the existing naive, historical-drift, and TensorSpace harmonic forecasts; it does not select or tune a model.

The validation runner owns scenario generation, repeatability/leakage checks, a validation-only three-model common cohort, report assembly, and CLI presentation. Forecast generation, outcome eligibility, A1 fingerprints/artifacts, and A1.4 metrics remain owned by existing A1 components. TensorSpace is unchanged and remains used through the existing public integration.

## Run contract

Each scenario declares a version, purpose, generating parameters, optional deterministic seed, market snapshot, outcome snapshot, and forecast request. The fixed suite uses the NYSE calendar identity/version `NYSE/1.0`, session policy `1.0`, evaluation-as-of `2025-01-01T00:00:00Z`, horizons 1/5/10, and the same three model identities/configurations. The calendar generates all input sessions and forecast targets.

For each origin, A1.2 establishes the origin session and information cutoff, constructs only the eligible training window, and invokes models with that training data and declared future target sessions. A1.4 subsequently evaluates the resulting ledger against outcomes eligible at the explicit evaluation-as-of. Future prices and outcome values are not passed into model fitting.

## Point-in-time mutation strategy (A1.6 R1)

For every origin with a known information cutoff and origin adjusted close, the validator creates a fresh snapshot in which every adjusted-close price strictly after that origin is doubled (with row OHLC values kept internally consistent). It verifies that the mutation changed snapshot content, preserves each row's bar-level provenance/availability and all snapshot metadata, constructs a request with the exact same calendar/specification/model instances/configurations/seed, and reruns the walk-forward coordinator. It compares only the selected origin, not later origins whose training inputs legitimately include the changed prices. Comparison covers origin status/session/cutoff/close/diagnostic codes, model identity/configuration/execution status/diagnostic codes, and each horizon's status/target/prediction/diagnostic codes.

For scenarios declaring a delayed training observation or unknown-availability observation, the validator also processes every applicable origin. It finds all adjusted-close bars strictly before that origin and inside the declared expanding/rolling training-window date range whose explicit per-bar-or-snapshot availability is respectively later than the cutoff or unknown. Each selected set is price-mutated in a separate snapshot without changing availability, then the same request is rerun and only that origin is compared. The unavailable values are not passed as training inputs by A1.2. The outcome snapshot is never modified, and mutation runs use only the in-memory walk-forward coordinator; they do not publish or alter A1 research artifacts.

Coverage counts and stable origin-session lists are written in the existing `pointInTimeIsolation` check detail. `originsSkipped` counts distinct planned origins for which there was no usable cutoff or at least one required category had no candidate; `skipReasons` provides category/origin counts and can exceed the distinct-origin count. Scenario-undeclared delayed/unknown categories are explicitly `NotApplicable`. Every eligible origin must have at least one future price actually changed. A required category with no tested candidate, any eligible origin with no future price to mutate, or no usable origin yields `Inconclusive`; changed forecasts yield `Failed`; all required coverage with zero mismatches yields `Passed`. A no-op mutation never counts as tested.

Tests include a test-only future-reading model whose forecast changes under future-price mutation, a training-sensitive test model that proves delayed/unknown price changes stay excluded, and a no-future-data case. These test doubles are confined to integration tests and are not production models.

## Three-model common-cohort view

A1.4's published metrics are preserved. In particular, relative MAE remains the existing model-versus-naive matched scoreable cohort metric. A1.6 separately intersects scoreable `(instrument, origin, information cutoff, target session, horizon)` identities across all configured models, then calculates MAE, RMSE, and directional accuracy on that common set. Each model/horizon reports its own forecast and scoreable counts alongside the common count.

An empty intersection is unavailable, has a reason/status, and has no metrics or ranking. Forecast failures remain in the report and reduce coverage; they are not silently dropped from the forecast ledger.

## Required validation checks

Every report records explicit `Passed`, `Failed`, `NotApplicable`, or `Inconclusive` statuses for:

- `pointInTimeIsolation`: perform future-price mutation at every eligible origin, plus all applicable delayed/unknown historical-price mutations; compare every configured model/horizon at only the selected origin and report coverage/mismatches.
- `forecastDeterminism`: repeat the same walk-forward request and compare ordered target sessions, predictions, statuses, and diagnostic codes.
- `calendarCorrectness`: verify origin/target schedules against the configured trading calendar.
- `outcomeEligibility`: check outcome eligibility against the fixed as-of and retain unavailable states.
- `artifactIntegrity`: read the persisted A1 artifacts through A1.5 checksum and semantic validation.
- `cohortMatching`: verify the common cohort and metric denominators against the three-way scoreable intersection.
- `expectedAnalyticalBaselineBehavior`: check the constant and linear analytical cases; other scenarios are `NotApplicable`.

A required `Failed` or `Inconclusive` check makes the validation unsuccessful. `NotApplicable` is not a pass, and a model's measured error does not determine validation success.

## Reproducibility and identity

Synthetic data generation and scenario parameters are fixed and versioned. The noise generator is the explicitly specified `xorshift64star-v1`, with default seed `20240617`; only the noise scenario accepts a nonzero seed override. A1.5 experiment fingerprints continue to identify the actual forecasting/evaluation inputs. A1.6 introduces a separately versioned report schema, not a replacement A1 fingerprint.

The full JSON report contains generated time, A1 execution IDs, and persisted artifact checksums. Canonical research-content serialization omits those operational identities/checksums while retaining scenario inputs, A1 fingerprints, metrics, and checks. It is used for repeatability comparison. A1 artifact checksums may vary across repeat executions because artifacts include execution-specific metadata.

## Limits and exclusions

These tests establish behavior for supplied synthetic snapshots and supplied availability/revision metadata; they do not prove that a third-party historical source is genuinely point-in-time accurate, reconstruct superseded provider revisions, or establish out-of-sample financial profitability. Mutation tests validate the Aetherion request/coordinator boundaries and specified model behavior; they cannot establish that external historical source vintages were authentic. Synthetic performance is not evidence of real-market performance. The fixed calendar implementation is bounded by its configured range and known closures.

A1.6 adds no new forecast algorithm, frequency optimization, hyperparameter search, significance testing, confidence intervals, trading/portfolio/backtest logic, live provider, database, UI, API, or TensorSpace change. It does not modify A0 or A1 fingerprint schema v1 or existing A1.4 metric semantics.
