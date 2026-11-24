# A1 Artifact Schema v1

**Status:** Implemented by the local A1 research store. A1 artifacts are separate from A0 manifests/results and are not read as A0 data.

## Artifact set

Every completed execution publishes one directory containing four content artifacts and `manifest.json`. Every content artifact has an `artifactSchema` identifier and `schemaVersion: 1`.

| File | Schema identifier | Content |
|---|---|---|
| `specification.json` | `aetherion.a1.specification` | A1 fingerprint and canonical specification. |
| `forecasts.json` | `aetherion.a1.forecasts` | One row for every planned origin/model/horizon, including unavailable, insufficient, and failed forecasts; model identity/configuration, instrument, origin/cutoff and price, target/horizon, statuses, nullable prediction, and diagnostics. |
| `evaluation.json` | `aetherion.a1.evaluation` | Evaluation policy/as-of, outcome snapshot fingerprint, outcome availability/status, actual where eligible, disposition, error/direction fields, and diagnostics for every forecast-to-outcome identity. |
| `metrics.json` | `aetherion.a1.metrics` | Instrument/model/configuration/horizon groups, nullable metric values and exact-decimal price values, explicit metric status, full forecast/outcome coverage, and matched-naive cohort counts. |
| `manifest.json` | `aetherion.a1.execution-manifest` | Execution lifecycle/runtime, data and calendar provenance, executed identities/configurations, artifact schema inventory and SHA-256 checksums, and known limitations. |

Undefined metrics are JSON `null` with an explicit status; they are never serialized as zero. Binary64 MAE remains authoritative as defined by A1.4. Optional exact-decimal MAE values are retained only when the existing calculator proves them exact. JSON output rejects non-finite floating values. Decimal output is normalized and invariant. Timestamps are UTC with seven fractional digits; dates use ISO `yyyy-MM-dd`. Rows use the stable order supplied by the existing forecast/evaluation coordinators.

The manifest records runtime/framework, OS, process architecture, Aetherion version, the actual model implementation metadata (including TensorSpace package identity for the harmonic model), canonical model configurations and seed. It records both market and outcome fingerprints, source/dataset identities and adjustment metadata, calendar and algorithm identities, walk-forward/evaluation policy, as-of, each artifact schema version and checksum, and known reproducibility limitations. New manifests also record optional `providerAdjustmentDescription`, `algorithmIdentities`, `forecastSnapshotRetrievedAtUtc`, and `outcomeSnapshotRetrievedAtUtc` fields. The retrieval fields are local snapshot-load times, not bar-availability times or execution timestamps, and are excluded from the A1 fingerprint and research-content exports. Older schema-v1 manifests without these optional fields remain readable; absent metadata is not inferred. Its checksums cover the four content artifacts; the manifest is not self-checksummed.

## Reading and validation

Readers perform three distinct checks before returning artifacts:

1. **Structural validity:** supported schema IDs/versions, required fields and types, canonical UTC/date formats, and complete artifact inventory.
2. **Checksum integrity:** every listed SHA-256 digest matches the actual artifact bytes. A checksum only proves correspondence to the manifest entry; it does not prove that the manifest or bytes are authentic.
3. **Semantic consistency:** the canonical specification content recomputes to the execution fingerprint; declared models/configurations, calendar origin/target schedule, forecast and evaluation identities/statuses, metric groups/counts, manifest research identities, and completed lifecycle all agree. Tampering with both an artifact and its manifest checksum is still rejected when it violates these relationships.

The validator does not recompute numerical forecasts or evaluation metrics. It validates metric shape, finite values, undefined-value semantics, and ledger-derived coverage, not the historical dataset's authenticity or arbitrary-runtime reproducibility. Unknown or unsupported schema versions fail explicitly; malformed/truncated JSON and checksum mismatch are reported as corrupt artifacts. The store does not reinterpret an A0 artifact as an A1 artifact.

Historical session date, bar-level `DataAvailableAtUtc`, provider revision identity, local retrieval time, and execution lifecycle times are separate facts. Training eligibility uses only explicit bar-level availability at each origin cutoff; evaluation uses only explicit outcome availability at the evaluation-as-of. Missing availability stays unknown. Retrieval time is never substituted for availability and cannot establish what a provider had published historically. Snapshot fingerprints include research-relevant availability and supplied provider revision metadata, but are not proof that historical revisions were preserved.

## Publication lifecycle and guarantees

The Application lifecycle is `Created -> Running -> Completed`, with `Failed` or `Canceled` terminal alternatives. The runner calculates all forecasts/evaluation before staging artifacts. It serializes and parses every JSON file, calculates checksums, writes into a unique staging directory, validates the manifest, then publishes the directory. Only afterward does it revision-check and write the `Completed` execution record. Cancellation propagates and does not transition an execution to Completed.

The store uses a same-process per-directory semaphore and revision checks. It does not provide cross-process locking or a multi-file transaction. Directory publication and completion-record update are separate filesystem operations: a crash after directory publication may leave an orphan bundle while the execution record remains Running. This is documented rather than presented as transactional durability. Failed executions preserve a failure description; model-level forecast failures remain rows in an otherwise completed research execution.

Two executions with identical research inputs share an experiment fingerprint but have distinct execution IDs and operational timestamps. Canonical research-content JSON and data exports omit those operational fields and are byte-equivalent for supported identical runtime/numerical execution.

## Research-content exports

`a1 export --format json` contains the fingerprint, canonical specification, forecast rows, evaluation rows, and metric groups only; it omits execution IDs and operational timestamps. `forecasts-csv`, `evaluation-csv`, and `metrics-csv` retain statuses, nullable numeric fields, diagnostics, coverage, and matched cohort counts. Exports are UTF-8 without BOM and do not overwrite existing output unless `--overwrite` is supplied. CSV quoting is RFC 4180; it is not spreadsheet-formula neutralization.