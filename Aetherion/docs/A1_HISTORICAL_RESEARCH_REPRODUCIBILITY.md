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

Every read has two verification layers:

1. **Artifact integrity:** bounded file sizes, manifest and artifact schema versions, duplicate-property rejection, checksum validity, manifest/specification/run identity agreement, and exact model/configuration/horizon/session identities for ledger rows.
2. **Research semantic integrity:** the reader loads the referenced import from the configured historical-data store through `HistoricalDatasetArtifactStore.GetAsync`, which verifies import checksums and replays normalization. It checks import ID, research fingerprint, source hash, normalization algorithm, instrument/source/calendar/adjustment/availability/readiness identity against the experiment specification; recalculates A1.4 results from the evaluation ledger; checks forecast/evaluation correspondence and same-origin/same-target matched cohorts; then rebuilds the complete deterministic report from the verified import, specification, and ledgers and compares its serialized research content with the stored report. This covers observation/date summaries, quality counts/findings, provenance, research mode/evidence distinctions, limitations, and interpretation guidance.

`inspect`, `list`, and `export` therefore require the existing historical-data store location (CLI option `--historical-data-store`). If any referenced import is absent, corrupt, unsupported, or does not match the stored specification, the run is rejected with a verification error; semantic checks are never skipped. This path does not recompute forecasts, alter artifact contents, or change schemas or fingerprints. Valid A1.7.2 v1 packages remain readable when their original imports are available and valid.

Checksums protect against accidental corruption, not malicious rewriting by an actor able to rewrite both files and manifest. Packages are local, unsigned filesystem artifacts; cross-process locking and transactional database durability are not claimed.

## Export

The JSON export envelope contains the specification, both ledgers, report, stable research fingerprint, and run reference. Re-exporting the same stored run is deterministic; execution metadata is kept in the manifest and excluded from research content. Export does not recalculate forecasts or modify a stored result.

## Reproducibility boundary

Deterministic inputs and stable fingerprints identify the intended research, not source truth. The importer cannot authenticate publication times, provider revision history, or historical adjustment vintages. Floating-point metrics retain A1.4's numerical safeguards, but universal bitwise equality across arbitrary runtimes/hardware is not asserted. A genuine redistributable market-data fixture is pending source authorization; synthetic integration fixtures are explicitly labeled and never presented as historical performance.
