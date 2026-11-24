# A1.7.2 Historical Research Reproducibility

## Identity and deterministic content

The experiment research fingerprint includes the imported dataset's research fingerprint and source SHA-256, normalization algorithm, source/instrument/adjustment/availability/calendar identity, research mode and ranges, training/evaluation policies, horizons, and exact model versions/configurations. Canonical serialization is invariant-culture and property/model ordering is fixed. Generated run IDs, execution timestamps, filesystem paths, and operational import IDs do not affect research identity.

The actual import ID remains in the immutable run manifest and specification for traceability. Reimporting identical bytes/configuration can therefore produce a different import ID while preserving import and experiment research fingerprints.

## Stored files

Each immutable run package under `<research-store>/historical-research/runs/<run-id>/` contains:

- `specification.json`
- `forecast-ledger.json`
- `evaluation-ledger.json`
- `report.json`
- `manifest.json`

The manifest records version, run ID, experiment fingerprint, actual historical import ID, execution timestamp, and SHA-256 checksums for every data artifact. Publication stages files in a temporary directory and moves the package into place; existing run IDs are never overwritten. Run IDs and execution timestamps are operational audit metadata, not research inputs.

## Read verification

A read enforces bounded file sizes, manifest and artifact schema versions, duplicate-property rejection, checksum validity, manifest/specification/import identity agreement, and the exact model/configuration/horizon/session identity of each ledger row. It rechecks that forecast and evaluation ledgers map one-to-one and agree on target, model status, prediction, and origin price. It recalculates A1.4 evaluation from stored inputs and verifies report model summaries and matched cohorts against both ledgers. Corrupt or inconsistent artifacts are rejected; stored results are never silently recalculated or replaced.

Checksums protect against accidental corruption, not malicious rewriting by an actor able to rewrite both files and manifest. Packages are local, unsigned filesystem artifacts; cross-process locking and transactional database durability are not claimed.

## Export

The JSON export envelope contains the specification, both ledgers, report, stable research fingerprint, and run reference. Re-exporting the same stored run is deterministic; execution metadata is kept in the manifest and excluded from research content. Export does not recalculate forecasts or modify a stored result.

## Reproducibility boundary

Deterministic inputs and stable fingerprints identify the intended research, not source truth. The importer cannot authenticate publication times, provider revision history, or historical adjustment vintages. Floating-point metrics retain A1.4's numerical safeguards, but universal bitwise equality across arbitrary runtimes/hardware is not asserted. A genuine redistributable market-data fixture is pending source authorization; synthetic integration fixtures are explicitly labeled and never presented as historical performance.
