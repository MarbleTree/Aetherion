# A1 Research Experiment Specification v1

**Status:** Implemented for the A1.5 offline CLI workflow. Schema and implementation details are versioned; this does not change A0 identity or artifacts.

## Purpose and identity boundaries

`A1ResearchExperimentSpecification` is an immutable Research contract describing inputs that determine the forecast and evaluation. Its fingerprint uses `aetherion.a1.research-spec.v1` and the separate canonicalization rules in [`A1_FINGERPRINT_SCHEMA_V1.md`](A1_FINGERPRINT_SCHEMA_V1.md).

Three identities are deliberately distinct:

1. The A0 market-data content fingerprint describes the ordered content and provenance of one snapshot.
2. The A1 experiment fingerprint identifies the complete research specification, including the forecast and outcome snapshot fingerprints and evaluation-as-of policy.
3. The execution ID identifies one execution attempt. Repeating the same specification creates another execution ID, not another experiment fingerprint.

The artifact checksum identifies serialized artifact bytes. It is not a substitute for either fingerprint. A0 records and schemas are not migrated or reinterpreted as A1.

## Schema fields

Schema identifier: `aetherion.a1.research-spec.v1`; `specificationSchemaVersion` is `1`.

The canonical top-level object has this exact order and uses explicit `null` for nullable properties:

| Property | Meaning |
|---|---|
| `fingerprintSchema`, `specificationSchemaVersion` | Fingerprint and specification schema identities. |
| `instrumentId` | Stable Domain instrument identity. |
| `marketDataFingerprint` | Existing A0 snapshot content fingerprint; not an A1 experiment identity. |
| `adjustmentPolicy`, `sourceId`, `datasetId`, `datasetVersion`, `providerAdjustmentDescription` | Forecast input adjustment and dataset provenance. |
| `calendarIdentifier`, `calendarVersion`, `calendarConfiguration`, `sessionPolicyVersion` | Declared calendar identity/version, canonical exceptional-closure/configuration content, and session-policy version. |
| `walkForward` | Schema version, origin start/end, stride, ordered horizons, cutoff policy, training-window mode/minimum/lookback, and missing-session behavior. |
| `models` | Each executed model's stable identifier/version, implementation metadata, canonical configuration, and seed. |
| `evaluationSchemaVersion`, `evaluationAsOfUtc`, `evaluationPolicy` | Evaluation schema and explicit UTC as-of, target window, metrics, missing-outcome, direction-tie, and zero-naive-denominator policies. |
| `outcomeSnapshotFingerprint`, `outcomeSourceId`, `outcomeDatasetId`, `outcomeDatasetVersion`, `outcomeAdjustmentMetadata` | Separately supplied outcome snapshot identity and provenance. |
| `algorithmIdentities` | Executed walk-forward/evaluation/calendar algorithm and numerical-precision identities. Package versions that affect a model are also recorded in that model's implementation metadata. |

The actual harmonic configuration is not replaced by a label: its fixed frequency, trend option, minimum observations, tolerances, condition limit, and resource policy are part of canonical model configuration and identity metadata. The CLI accepts only the three existing implementations (naive, historical drift, and TensorSpace harmonic); no new model or fitting algorithm is introduced.

The current walk-forward contract applies one random seed to all models. Configuration therefore rejects differing model seeds; the shared executed seed is recorded for each model. Configured calendar identity must match the exchange used to construct the existing US-equity calendar. The actual calendar implementation version and exceptional closures are included in canonical calendar configuration.

## Execution and validation

The Application runner validates snapshot and model identity before execution, creates the complete specification and fingerprint from the exact inputs, then calls the existing walk-forward and evaluation coordinators. Evaluation uses the completed forecast ledger and a compatible outcome snapshot; outcome prices are never supplied to a forecast model. A mismatch in snapshot ID, instrument, adjustment policy, source/dataset/version, or adjustment metadata is rejected. A differing outcome content fingerprint is allowed only as the explicitly supplied compatible snapshot and is recorded as a limitation/diagnostic; historical revisions are not reconstructed.

The CLI loader reuses the strict offline CSV fixture importer and calendar. Unknown historical availability stays unknown and is not replaced with retrieval time or another synthetic timestamp. Origins without trustworthy availability remain explicit unavailable rows under the existing walk-forward behavior.

## Operational metadata excluded from identity

Execution ID, execution timestamps, snapshot retrieval timestamps, runtime/OS, output directory, and logging do not affect the A1 fingerprint. Runtime and platform are captured in the execution manifest. New manifests may record local forecast/outcome snapshot retrieval times separately from execution lifecycle times; older artifacts without them do not receive invented retrieval times. Bar-level availability and supplied provider revision metadata remain research-relevant snapshot provenance; retrieval time is never used as a substitute for missing availability. An implementation or policy version that changes numerical semantics belongs in the appropriate specification identity and must be versioned when changed.

See [`A1_ARTIFACT_SCHEMA_V1.md`](A1_ARTIFACT_SCHEMA_V1.md) for persisted artifacts and publication constraints.