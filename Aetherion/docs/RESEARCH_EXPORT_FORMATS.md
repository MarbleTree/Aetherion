# Research Export Formats (A0.4)

All exports are UTF-8 without a BOM and are written to a caller-selected file path. The default is to reject an existing file. Specify `--overwrite` to replace it. Outputs inside the execution storage directory are refused to protect records and artifacts. Export does not change stored research identity or execution state.

## Deterministic research-content JSON v1

Use `research export --format json` without `--audit`. The JSON uses explicit schema version `1`, fixed property order, indented serialization, explicit nullable `randomSeed`, invariant numeric values, ISO `yyyy-MM-dd` dates, and stable ascending horizon order. It excludes execution ID, creation/start/completion timestamps, runtime details, and absolute file paths. These exports contain results only for the existing A0 constant-price scaffold and declare `isPredictiveModel: false`.

Top-level properties are written in this order:

1. `schemaVersion` (integer, `1`)
2. `exportType` (`research-content`)
3. `specificationFingerprint`
4. `snapshotContentFingerprint`
5. `instrumentId`
6. `specificationSchemaVersion`
7. `configurationSchemaVersion`
8. `modelIdentifier`, `modelVersion`
9. `modelConfiguration`, `evaluationConfiguration` (canonical JSON objects)
10. `randomSeed` (integer or explicit `null`)
11. `isPredictiveModel` (`false`), `scaffoldDesignation`
12. `originSession`
13. `forecasts`, with rows ordered by `horizonTradingSessions`

Each forecast row has `horizonTradingSessions`, `originSession`, `targetSession`, and decimal `predictedAdjustedClose`, in that order. No observed outcomes, error metrics, confidence intervals, or model-quality claims are included.

Example shape:

```json
{
  "schemaVersion": 1,
  "exportType": "research-content",
  "specificationFingerprint": "aetherion.experiment.sha256.v1:<64 lowercase hex characters>",
  "snapshotContentFingerprint": "aetherion.snapshot.sha256.v1:<64 lowercase hex characters>",
  "instrumentId": "SYNTH-XNAS",
  "specificationSchemaVersion": 1,
  "configurationSchemaVersion": 1,
  "modelIdentifier": "constant-price-scaffold",
  "modelVersion": "a0",
  "modelConfiguration": {},
  "evaluationConfiguration": {},
  "randomSeed": 17,
  "isPredictiveModel": false,
  "scaffoldDesignation": "A0.0 constant-price scaffold; not a validated predictive model.",
  "originSession": "2024-01-08",
  "forecasts": [
	{
	  "horizonTradingSessions": 1,
	  "originSession": "2024-01-08",
	  "targetSession": "2024-01-09",
	  "predictedAdjustedClose": 104
	}
  ]
}
```

Whitespace/indentation is fixed by the writer. Numeric values use invariant decimal text with insignificant trailing fractional zeroes removed. Identical research content using the same export schema produces byte-identical JSON, including across executions with different IDs and across current cultures. This does not change or replace the A0.3 fingerprint serialization.

## Deterministic research-content CSV v1

Use `research export --format csv`. The fixed columns are:

```text
specificationFingerprint,snapshotContentFingerprint,instrumentId,modelIdentifier,modelVersion,horizonTradingSessions,originSession,targetSession,predictedAdjustedClose,isPredictiveModel
```

There is one row per forecast horizon, sorted by ascending horizon. Output uses CRLF line endings and UTF-8 without BOM. Dates use `yyyy-MM-dd`; numbers use invariant decimal notation; the final field is lowercase `false`. RFC 4180 quoting is applied when a field contains a comma, quote, CR, or LF; quotes inside quoted fields are doubled. The v1 schema has no nullable columns, so no null placeholder is needed. It contains no heterogeneous result types or quality metrics.

The CSV is also deterministic for identical research content. `--audit` is not valid with CSV. This export is machine-readable research data, not spreadsheet-safe output: RFC 4180 quoting does not prevent spreadsheet formula evaluation. Do not open CSV files containing untrusted string fields (including `instrumentId`) in spreadsheet software; use a trusted machine-readable consumer or sanitize a separate copy for spreadsheet use.

## Execution-audit JSON v1

Use `research export --format json --audit`. It has its own schema version and `exportType: execution-audit`. It includes execution ID, status, specification/snapshot fingerprints, model and software package versions, UTC creation/start/completion timestamps, revision, warnings, failure details, artifact references, and a small result-artifact summary when a completed artifact is available. These values are intentionally execution-specific; audit exports from separate executions are not expected to be byte-identical.

Audit output does not contain local absolute storage paths or environment-specific machine details beyond the manifest's runtime description. A non-completed execution can be audited without a result artifact. A completed execution with a missing or corrupt result artifact returns an explicit error rather than emitting a success-shaped audit that suggests the referenced result is available.

## Artifact linkage and consistency

The stored result artifact is schema v1 and includes the execution/specification/snapshot identities, instrument, model/configuration identity, optional seed, origin, ordered horizon targets/values, and explicit non-predictive scaffold designation. Its filename is referenced from the completed execution record. Artifact and execution record publication are separate filesystem operations: the artifact is published first, then the lifecycle record is advanced to `Completed`. A crash/failure between these operations can leave an orphan artifact, and loss/corruption after completion can leave a broken reference. There is no cross-file transaction or automatic repair. Inspect remains available for the execution record; result export reports missing/corrupt artifacts explicitly.

File publication uses a temporary file in the same directory and then a move/replace where supported by the filesystem. The implementation cleans temporary files on ordinary failure/cancellation paths but does not claim cross-process locking, transactional durability, or parent-directory fsync guarantees.
