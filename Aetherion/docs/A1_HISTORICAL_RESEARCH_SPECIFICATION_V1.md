# A1.7.2 Historical Research Specification v1

Schema identifier: `aetherion.a1.historical-research.v1` (schema version `1`).

## Purpose

A historical experiment is bound to one immutable A1.7.1 import by its operational import ID and research-content fingerprint. The import is reloaded and verified by the historical artifact-store reader before any forecast runs. The specification additionally retains the source SHA-256, normalizer ID, instrument/source metadata, adjustment and availability policies, calendar identity/version/exceptional closures, and readiness assessment.

The operational import ID is retained in the artifact/manifest for traceability. The research fingerprint hashes canonical research-relevant content and excludes the import ID and source retrieval timestamp. Consequently, identical imported content and experiment settings have the same research fingerprint across distinct import IDs.

## Declared experiment fields

The canonical specification includes:

- Historical import ID and import fingerprint, source SHA-256, normalization algorithm identifier, and source format/version.
- Instrument ID, symbol, exchange, currency, asset type, source identifier, declared adjustment/volume policies, provider adjustment methodology, and availability policy.
- Availability-metadata completeness, independent-verification status, readiness status, calendar identifier/version, and exceptional closures.
- `researchMode`: `StrictPointInTime` or `Retrospective`.
- Origin start/end, trading-session stride, evaluation target start/end, and exact horizons `[1, 2, 3, 4, 5]`.
- Training-window mode, minimum observations, optional rolling lookback, and missing-session policy.
- Evaluation metrics, missing-outcome policy, directional-accuracy tie policy, relative-MAE denominator policy, evaluation-as-of policy/time, and origin-cutoff policy.
- All three model identities/versions/configurations and the common three-model matched-cohort policy.

The accepted harmonic configuration remains version 1.0 with frequency `0.05` cycles/session, linear trend enabled, minimum 60 observations, condition-number ceiling `10,000,000`, relative tolerance `1e-8`, and absolute tolerance `1e-10`. Baseline configurations are empty objects. Configurations are fixed before execution; no final-period tuning is performed.

## Run configuration

Configuration JSON is strict: unknown and duplicate properties are rejected, dates use invariant `yyyy-MM-dd`, timestamps must be UTC `Z`, paths resolve relative to the config file, and the schema version is 1. Required fields include the import/store paths and ID, expected instrument, imported calendar identity, mode, origin/evaluation ranges, stride, horizons, training policy, complete metric/policy selection, as-of policy, quality-warning acceptance, and the three model definitions.

Strict mode requires `evaluationAsOfPolicy: "ExplicitUtcTimestamp"` and an `evaluationAsOfUtc`. Retrospective mode requires `evaluationAsOfPolicy: "RetrospectiveImportedSnapshot"` and no timestamp. The run configuration fixes horizons to `[1,2,3,4,5]`; it requires the four evaluation metrics (MAE, RMSE, directional accuracy, relative MAE vs naive), `RetainAsUnscored`, and `MarkUndefinedWhenNaiveMaeIsZero`. The training minimum must meet the configured harmonic model minimum.

See the CLI guide for a complete configuration template and command flow.

## Canonical identity

The fingerprint is lowercase SHA-256 over deterministic canonical JSON with fixed property order, invariant culture, explicit schema/mode, stable model ordering, and normalized configuration JSON. It incorporates the referenced historical import fingerprint, source hash, normalizer, and every declared research input. It does not incorporate generated run ID, manifest execution timestamp, machine path, or random operational import ID. Existing A0/A1 fingerprint schema-v1 contracts and fixed vectors are unchanged.

An experiment artifact stores the complete specification and recomputes its canonical identity on read. Unsupported schema versions, mismatched fingerprints, or inconsistent manifest/import identities are rejected; stored research is never silently recalculated or replaced.
