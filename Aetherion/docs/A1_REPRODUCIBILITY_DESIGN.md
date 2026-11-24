# A1 Reproducibility and Schema Evolution Design

**Status:** A1.0 defines research inputs and A1.2 adds in-memory execution; neither adds A1 fingerprint computation or changes any A0 schema.

## A0 compatibility boundary

A0 snapshot and experiment fingerprint algorithms, fixed schema-v1 test vectors, manifests, execution records, result artifact schema, and content exports remain unchanged. A0 artifacts continue to be read and interpreted under their existing schemas. A0's optional data-availability cutoff is an input-admission rule, not a per-origin A1 leakage guarantee. No A0 artifact may silently acquire A1 meaning.

## Planned A1 identity

Before A1 forecast-result persistence or persistent experiment identity is implemented, add a distinct versioned A1 experiment specification and fingerprint schema. Do not extend the A0 v1 canonical bytes in place or label an A0 fingerprint as a complete A1 identity. The A1 schema must represent or reference immutable content identity for every result-affecting input, including:

- A0 market-data snapshot content fingerprint and stable instrument identity;
- origin range/stride, explicit origin/cutoff policy, and horizon-to-target-session policy;
- training-window mode, minimum observation count, rolling lookback, missing-session behavior, and the calendar identifier/version plus expected session sequence used to validate contiguous drift history;
- model identifier/version and optional implementation metadata corresponding to the implementation actually executed;
- canonical model parameters, feature and preprocessing configuration, frequency-selection/fitting options, numerical precision/tolerance/resource policy, and optional seed;
- hyperparameter/model-selection procedure and its pre-origin training/validation periods;
- target-session evaluation window, selected metric definitions, directional tie convention, missing-outcome policy, and relative-metric denominator policy;
- versions of any other algorithm/configuration that can change forecasts or evaluation semantics.

Canonical encoding, ordering, numeric/date/time rules, duplicate-property rejection, identifier format, and fixed test vectors must be defined for the new schema before A1 fingerprints are persisted. Operational timestamps, output paths, and execution IDs remain metadata, not research specification inputs. Environment/runtime details belong in the reproducibility manifest unless an explicit supported-runtime constraint changes result semantics; algorithm/package versions that affect calculations belong in model identity/specification.

## Results and migrations

A future A1 forecast artifact must have its own explicit schema version and carry the A1 specification fingerprint, model/instrument identity, origin session and UTC cutoff, target session and horizon, status, prediction only for successful forecasts, and diagnostics. Evaluation outcomes and their actual availability timestamps are separate fields/contracts and are never passed into model execution. A1 readers must reject unsupported versions explicitly.

Existing A0 readers remain available. No in-place upgrade or reinterpretation is allowed. If an export or migration is later required, implement an explicit one-way versioned adapter with documented loss/translation rules, retain the original artifact, and test that A0 fingerprints and deterministic exports remain unchanged. Do not write a new schema over an A0 artifact.

## A1.2 identity and persistence boundary

The model result and `WalkForwardResult` are immutable in-memory contracts. A1.2 does not calculate an A1 fingerprint, persist forecasts, retrieve outcomes, compute metrics, or migrate an A0 result. The A1.2 ledger is explicitly non-persisted and must not be identified by an A0 fingerprint. Complete reproducibility or point-in-time validity still depends on source availability/revisions and all A1 identity inputs being represented in a future versioned specification/artifact.
