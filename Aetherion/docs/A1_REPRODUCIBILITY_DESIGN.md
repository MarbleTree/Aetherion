# A1 Reproducibility and Schema Evolution Design

**Status:** A1.0 defines research inputs, A1.2/A1.3 add in-memory forecast execution, and A1.4 adds in-memory evaluation. No A1 fingerprint or persistence schema is implemented, and no A0 schema changes.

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

## A1.4 in-memory evaluation boundary

The completed walk-forward result now retains model configurations, snapshot/instrument/adjustment metadata, and the exact origin adjusted close used at each origin. These additions support in-memory forecast identity and point-in-time directional scoring; they do not create a persisted schema or change forecast predictions. The immutable evaluation identity includes instrument, model identifier/version and implementation metadata, canonical configuration, origin/cutoff, target, and horizon. It deliberately has no A1 experiment fingerprint.

Evaluation is deterministic for the same completed forecast ledger, compatible outcome snapshot, UTC as-of timestamp, policy, and supported runtime/numerical implementation. Records, aggregates, and diagnostics are explicitly ordered and immutable. As-of availability uses only effective bar/snapshot provenance; unknown timestamps are never inferred. A model's prediction is created before evaluation and is unaffected by changing the evaluation as-of timestamp or supplied outcome values.

The outcome snapshot must share the forecasting snapshot ID, instrument, adjustment policy, source, dataset ID/version, and adjustment metadata. A differing A0 snapshot-content fingerprint is accepted only with those compatibility checks, surfaced as a diagnostic, and compared only as content—not interpreted as an A1 identity. The explicitly supplied outcome values are used as available; A1.4 has no vintage store and cannot reconstruct prior revisions or prove that provider availability timestamps reflect historical knowledge. Directional calculations always use the origin price retained with the original forecast, never a later-snapshot replacement.

MAE retains decimal absolute price errors and reports a compensated `double` mean; exact zero comes from the original errors. `ExactPriceValue` and matched decimal MAE fields are optional and populated only when the decimal mean is verified exact; they remain null for rounded/underflowed decimal means rather than being derived by converting a `double` back to decimal. Relative MAE uses those finite double means from identical matched model/naive forecast keys, so a positive MAE below decimal's minimum remains a positive denominator and never triggers the zero policy. RMSE converts errors to `double`, uses scaled sum-of-squares accumulation, and requires finite results. Empty cohorts and exact-zero denominators are explicit states under the versioned policy. Overlapping forecast horizons remain dependent, so these descriptive error metrics do not establish significance or superiority. A future A1 schema must version these formulas, precision rules, outcome-snapshot compatibility, tie/missing/denominator policies, and runtime requirements before persistence or fingerprinting.
