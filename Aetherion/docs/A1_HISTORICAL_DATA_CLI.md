# A1 Historical Data CLI

The offline commands live under `aetherion a1 data`. They use the existing A1 store root; package files are stored below `<store>/historical-data/imports/`. Conversion is separate from import and does not forecast or contact a market-data service. See the [A2-V research pipeline user guide](A2_V_RESEARCH_PIPELINE_USER_GUIDE.md) for conversion and integrated replay examples.

## Commands

```powershell
aetherion a1 data convert --config .\conversion-config.json
aetherion a1 data import --config .\historical-import.json
aetherion a1 data inspect --import-id import-<id>
aetherion a1 data list
aetherion a1 data export --import-id import-<id> --output .\normalized.json
```

`convert` accepts the versioned `aetherion.marketdata.conversion-config.v1` contract and currently supports the registered Yahoo Finance daily Chart JSON format only. It reads a local bounded input and publishes canonical CSV plus conversion report in a new no-overwrite output directory. It does not import data; use `import` separately or use `aetherion a1 historical replay` for the integrated workflow.

`inspect`, `list`, and `export` accept the existing `--store <absolute-path>` override when using a non-default store. Export writes the verified normalized JSON artifact to the supplied output path and refuses to write inside the immutable import store. Use a new output file; imports themselves are never overwritten. Inspect includes identity/checksum, source and calendar provenance, quality findings, and readiness reasons.

## Configuration

The config is strict JSON with schema `aetherion.a1.historical-import-config.v1`; see [Historical Import Specification v1](A1_HISTORICAL_IMPORT_SPECIFICATION_V1.md) for all fields and policies. In brief, it declares the dataset/instrument, a local CSV source path, source and adjustment semantics, availability policy, calendar identity/version, row/gap policies, and optional source-column flags. Relative source and storage paths are resolved relative to the configuration file. Storage is offline and local.

Minimal invocation:

```powershell
aetherion a1 data import --config .\historical-import.json
```

The import workflow loads the source bytes, validates the configuration, runs the importer, prints accepted/rejected counts and the readiness decision, then persists an immutable package under a generated import ID. A rejected dataset is still stored as an audit package when source-level validation allowed the importer to produce a result; the command then returns a non-success status. It never silently drops invalid rows or changes the source file.

## Results and errors

- Import output includes generated import ID, research fingerprint, source SHA-256, accepted/rejected rows, warning/error counts, readiness, and package path.
- `list` is stably ordered by package import timestamp and then import ID. Listing reads and verifies packages; corrupt or unsupported artifacts are reported as errors rather than ignored.
- `inspect` and `export` verify checksums and deterministically replay parsing/normalization before returning data.
- Unsupported schema, malformed configuration, invalid source, storage collision, checksum mismatch, or replay mismatch is surfaced as an explicit command error.
- No command produces A0/A1 forecasts, outcome evaluations, or market-data requests.
