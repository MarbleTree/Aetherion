# ADR-A1-001 — Forecast model boundary

**Status:** Accepted for A1.0 contracts.

## Context

A1 must compare financial baselines and TensorSpace-backed research without exposing future outcomes to model execution or coupling reusable research contracts to CLI, persistence, or a trading calendar. The A0 constant-price runner is a non-predictive scaffold.

## Decision

Define `IForecastModel` in `Aetherion.Research.Contracts`. Its immutable request contains instrument, origin/cutoff, point-in-time training observations, explicit horizon/target-session mappings, canonical configuration, and optional seed. Execution is asynchronous and cancellation-aware. Result identity must match the executed implementation; per-horizon outputs use explicit status and prediction invariants. Application owns calendar mapping/orchestration. Analysis remains the TensorSpace adapter layer; Domain remains numerical-library independent. Do not add a registry/plugin framework.

## Alternatives

- Put model execution in CLI or Application handlers: rejected because it couples the research boundary to a host/use case.
- Put TensorSpace types in Research or Domain: rejected because research contracts must remain numerical-library neutral.
- Give models a complete snapshot including future values: rejected because it permits accidental look-ahead.
- Add a model registry now: deferred; one interface is sufficient for the first comparisons.

## Consequences

Models receive only immutable eligible training data and explicit targets. Calendar-dependent mapping is performed by Application and recorded in the request/result. Failures and no-signal states are representable without a fake numeric prediction. A1.0 adds no execution engine or algorithm.

## Deferred questions

Define a persisted A1 forecast artifact and A1 fingerprint before execution/persistence. Define feature and preprocessing contracts only when an initial model requires them. Determine how model metadata records package/runtime identity without confusing descriptive metadata with executable identity.
