# Experiment Reproducibility (A0.3)

## Specification and execution identity

An `ExperimentSpecification` is an immutable description of research inputs: its schema versions, stable instrument ID, snapshot content fingerprint, sorted unique positive trading-session horizons, model ID/version/configuration, evaluation configuration, and optional random seed. Its display name is descriptive and excluded from identity. Runtime state, timestamps, output locations, and results are not part of a specification.

A specification fingerprint is encoded as `aetherion.experiment.sha256.v1:<64 lowercase hex characters>`. Schema v1 hashes the UTF-8 bytes of this compact canonical JSON object, with fields written in this order:

```json
{"fingerprintSchema":"aetherion.experiment.sha256.v1","specificationSchemaVersion":1,"configurationSchemaVersion":1,"instrumentId":"US:NYSE:XYZ","snapshotContentFingerprint":"aetherion.snapshot.sha256.v1:<64 lowercase hex characters>","forecastHorizons":[1,5],"modelIdentifier":"model-id","modelVersion":"1.0","modelConfiguration":{},"evaluationConfiguration":{},"randomSeed":null}
```

The shown values are illustrative; actual configurations and horizon values are written directly. The digest is SHA-256, represented as lowercase hexadecimal and prefixed by the schema identifier. Neither experiment name nor execution metadata is serialized into this fingerprint.

The fixed schema-v1 vectors in `Aetherion.ResearchTests/ExperimentIdentityTests.cs` include:

- Snapshot fixture for instrument `US:NYSE:TEST`, dataset version `dataset-v1`, and one raw bar for 2024-01-08 (OHLC 100/102/99/101, adjusted close 101, volume 1000, source `source`, dataset `dataset`, revision `revision-1`, availability `2024-01-08T22:00:00Z`): `aetherion.snapshot.sha256.v1:84aca26372141632717fd5e049d09da4dffc6fbd69575b4c166d55d244db6fd1`.
- Specification fixture for the same instrument, synthetic snapshot fingerprint ending in 64 `a` digits, horizons `[1,5]`, model `baseline` version `1.0`, model configuration `{"rate":1}`, evaluation configuration `{"metric":"mae"}`, and no seed: `aetherion.experiment.sha256.v1:bd8d9328350962d575e90553095392c86df74a47cfd42b3841e6e0f5f7183a1c`.

## Snapshot content identity

`MarketDataSnapshot.SnapshotId` remains an assigned application/caller identifier; it is not content identity. The independent content fingerprint is `aetherion.snapshot.sha256.v1:<64 lowercase hex characters>`. Snapshot schema v1 hashes compact UTF-8 canonical JSON with these fields and order:

1. `fingerprintSchema`, stable `instrumentId`, and `datasetVersion`.
2. `bars`, in the snapshot's strictly increasing session-date order. Every bar writes `sessionDate`, raw `open`, `high`, `low`, `close`, nullable `adjustedClose`, `volume`, adjustment-policy identifier, source ID, nullable dataset ID, nullable provider revision, nullable historical `dataAvailableAtUtc`, and nullable provider adjustment description.

For each bar, provenance is the bar-level provenance when supplied and otherwise the snapshot provenance. Retrieved-at and snapshot-created timestamps, and `SnapshotId`, are deliberately excluded. Price/volume values, dataset version and identities, policy, revisions, availability, adjustment descriptions, dates, and instrument ID are included. Null is represented as JSON `null`.

## Canonical encoding and versioning

Fingerprint-critical JSON is written explicitly; default object serialization and `GetHashCode()` are not used. Property order is fixed by the schema. Configuration values must be JSON objects: object keys are sorted with ordinal string comparison (`StringComparer.Ordinal`), duplicate keys are rejected, array order is preserved, and all values (including null) are explicit. JSON numbers are normalized to a plain decimal representation by removing insignificant fractional zeros and expanding exponents; equivalent values such as `100.0` and `100.00` therefore match. Decimal market values use invariant culture. Dates use `yyyy-MM-dd`; timestamps are normalized to UTC and formatted `yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'`. Strings use JSON escaping for quotation marks, backslashes, and control characters, then strict UTF-8 encoding without a BOM.

The schema identifiers are part of the hashed data and the returned fingerprint. Any change to canonicalization requires a new fingerprint schema identifier/version; v1 meanings must not be changed silently. Tests pin known v1 digest vectors. Software versions unavailable at preparation time are recorded as the explicit value `unknown`, never inferred or invented.

## Reproducibility manifest and execution lifecycle

`ExperimentReproducibilityManifest` captures specification and snapshot fingerprints, model identity/version, specification and configuration schema versions, fingerprint schema identifiers, optional seed, Aetherion version, TensorSpace package name/version, creation time, and optional runtime description. Creation time and runtime description are informational metadata, not specification identity. Callers must supply software version values or use the explicit `unknown` marker.

`ExperimentExecutionRecord` has its own GUID execution ID, separate from the specification fingerprint. New records are `Created`; legal transitions are `Created -> Running|Canceled` and `Running -> Completed|Failed|Canceled`. Started/completed times and failure details must agree with status and chronology. Failure and cancellation remain distinct. Transition methods produce immutable records with incremented revisions; warnings and artifact references are immutable and append-only across transitions. This milestone does not execute forecasting or walk-forward research; the pre-existing constant-price CLI runner remains an illustrative scaffold, not a validated financial model.

## Local JSON execution store

`IExperimentExecutionStore` is implemented by `JsonFileExperimentExecutionStore` in the Application project. The caller configures an absolute storage directory; no working-directory default is assumed. Each execution is stored in a `<32-character-guid>.json` file using store schema version 1. JSON property order is explicit and stable; UTC timestamps use the canonical timestamp format above. There are no provider credentials in manifests.

- `SaveAsync` accepts only a new `Created` record at revision zero. Duplicate IDs raise `DuplicateExperimentExecutionException`; records are never silently overwritten.
- `GetAsync` raises `ExperimentExecutionNotFoundException` when absent. Listing is scoped by specification fingerprint and sorted by execution ID.
- Lifecycle changes use `UpdateAsync(record, expectedRevision, ...)`: the revision must advance exactly once, match the current persisted revision, preserve execution/specification/manifest identity, and satisfy a legal transition. Stale revisions raise `ExperimentExecutionConcurrencyException`.
- Malformed records raise `CorruptExperimentStoreRecordException`; unknown store schema versions raise `UnsupportedExperimentStoreSchemaException`.
- Individual execution-record reads are limited to 64 MiB; oversized files are reported as corrupt rather than fully read into memory.
- Writes use a unique temporary file in the same directory, flush and close it, then publish by file move/replace. A per-directory in-process semaphore serializes access, including across store instances in this process. Cancellation is observed while waiting and during reads/writes; temporary files are cleaned on ordinary cancellation/error paths.

The temporary file and destination share a directory to permit atomic rename/replacement on filesystems that provide that guarantee. Atomic visibility and crash durability vary by filesystem; the implementation does not claim power-loss durability or fsync the parent directory. Concurrent writers from multiple processes are unsupported and can race; use a single writer process. The local store is intended for the offline research CLI stage, not as a multi-process database.

## End-to-end example

```text
A0.2 CSV fixture
  -> strict validation and immutable MarketDataSnapshot
  -> MarketDataSnapshotFingerprinter.Compute(snapshot)
  -> ExperimentSpecification(snapshot fingerprint, model/evaluation settings)
  -> specification.Fingerprint
  -> ExperimentReproducibilityManifest + ExperimentExecutionRecord.Create(...)
  -> JsonFileExperimentExecutionStore.SaveAsync(...)
```

The CSV loader requires no network service. Identical canonical research inputs produce equal identities, while separate executions receive distinct IDs. Identical inputs do not guarantee bitwise-identical floating-point results across different CPU hardware, runtime implementations, or future numerical libraries.

## A0.4 CLI execution and result artifacts

The offline `research run --config <file>` flow resolves fixture and storage paths relative to the configuration file, validates the CSV, builds the immutable snapshot, applies an optional known-availability cutoff, and then uses the existing A0.2/A0.3 contracts. A supplied cutoff requires every input row to have a known availability timestamp no later than that cutoff. Without a cutoff, unknown availability remains preserved and the workflow does not claim complete A1 point-in-time/leakage protection. The cutoff is an admission rule; the A0.3 fingerprint schema and canonical bytes are unchanged.

The workflow writes A0.3 execution JSON files as `<execution-id>.json` in the configured store and A0.4 result artifacts as `results/result-<execution-id>.json`. Reads of either stored JSON format are limited to 64 MiB per file. A result artifact is schema v1 and includes its execution, specification, and snapshot identities; model/configuration identity; optional random seed; origin and target sessions; ordered horizon/output values; and the explicit non-predictive scaffold designation. It stores the actual scaffold output, not merely a filename, and invents no observed outcomes or model metrics.

After the scaffold succeeds, the result file is published first, then the execution is advanced to `Completed` with the artifact reference. If the record update fails after artifact publication, an orphan artifact may remain. Filesystem publication cannot make the artifact and execution record a single transaction. A completed record whose artifact later goes missing or becomes corrupt remains inspectable; content export fails explicitly. This policy preserves A0.3 storage APIs and avoids a general-purpose artifact system.

Deterministic research-content JSON and CSV exclude execution IDs, timestamps, runtime details, and absolute paths. For identical snapshot/specification/result content and the same export schema version, bytes are stable across separate executions and current cultures. Execution-audit JSON is a separate schema and includes execution-specific IDs, timestamps, status, revisions, warnings/failure details, and software/runtime metadata; its bytes are not expected to match across executions. Exports never change the specification or either A0.3 fingerprint. See [`RESEARCH_EXPORT_FORMATS.md`](RESEARCH_EXPORT_FORMATS.md) for field order and CSV rules and [`RESEARCH_CLI.md`](RESEARCH_CLI.md) for command/configuration details.

## Known limitations and deferred work

A0.4 still does not implement a model registry, validated forecasting model, training, walk-forward evaluation, metrics, backtesting, providers, database persistence, or multi-process locking. The local file store can be manually edited or damaged; schema errors are surfaced and not repaired automatically. Historical provider revisions and adjustment metadata are only as complete as the source snapshot. Bitwise reproducibility across hardware/runtime has not been promised. The next milestone requires review before work proceeds.
