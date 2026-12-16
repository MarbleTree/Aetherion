# Aetherion + TensorSpace

## Status
Aetherion **A0.0–A0.5**, **A1.0–A1.8.2**, and the A2.1.0/A2.1.1 observation-domain preparation and configurable signal-transformation foundations are implemented in `Aetherion/Aetherion` and await architectural/source review. A2.1.1 adds no experiment or forecasting behavior. A genuine redistributable market-data demonstration remains pending authorization. The end-to-end fixtures are synthetic test data only.

## Solution layout
```text
Aetherion/
  Aetherion.slnx
  Directory.Build.props
  Directory.Packages.props
  src/
	Aetherion.Domain
	Aetherion.Analysis
	Aetherion.Research
	Aetherion.Application
	Aetherion.MarketData
	Aetherion.Cli
  tests/
	Aetherion.UnitTests
	Aetherion.ResearchTests
	Aetherion.IntegrationTests
  docs/
  migration-log.md
```

## TensorSpace integration (A0.0)
- Production Aetherion projects retain the accepted TensorSpace T5 packages from source revision `499e2dff34637386bdea82663d0871fe08fe6392`. FD5.3 research projects alone use the authorized T2.6 packages from `d8e3257a8a99138058b7a21653c8655884f2f078`.
- Both revisions use package version `1.0.0` and identical assembly names. Never restore or test the T5 production graph and T2.6 FD5 graph together: use `Aetherion/NuGet.T5.config` or `Aetherion/NuGet.T26.config` with separate package caches and build/test processes.
- The T5 feed is `Aetherion/TensorSpace.T5/artifacts/packages`; the FD5.3 T2.6 feed is `Aetherion/TensorSpace/artifacts/packages`. The configs map `TensorSpace.*` packages exclusively to the selected local feed.
- The accepted T5 archive verifier is read-only and refuses to rebuild or substitute missing archives. See [`FD5_3_STAGE_A_RECOVERY.md`](Aetherion/docs/FD5_3_STAGE_A_RECOVERY.md) for the current recovery status and validation commands.

## Build and test
The solution includes projects that intentionally consume different TensorSpace binaries, so do not run a solution-wide restore/build/test. Use the recovery workflow or restore only the explicitly selected project graph with its matching NuGet config and isolated package cache.

The recovery workflow at `.github/workflows/fd5-3-validation.yml` is the authoritative build/test entry point. Production validation stays blocked until the original accepted T5 archives are recovered; the workflow reports that blocker explicitly and never runs the FD5.3 campaign.

## Offline research workflow (A0.4)

The included synthetic fixture and versioned config demonstrate a fully offline run. CSV input is limited to 16 MiB; see the fixture contract and CLI documentation for input and storage limits.

```powershell
dotnet run --project Aetherion\src\Aetherion.Cli -- research run --config Aetherion\samples\a0.4-research.json
```

Use the reported execution ID and specification fingerprint with `research inspect`, `research list`, and `research export`. The original `run` command remains compatible. The new scaffold workflow validates the CSV, fingerprints the snapshot/specification, persists lifecycle and result files, and exports deterministic research-content JSON/CSV. A0.4 still uses only the non-predictive constant-price scaffold; it adds no forecasting model or metrics.

## A1.5 reproducible offline research workflow

A1.5 adds an explicit `a1` namespace that composes the existing walk-forward and as-of evaluation capabilities over validated local CSV data. It writes versioned A1 specification, forecast, evaluation, metrics, and manifest artifacts under a separate A1 store. No network service is required.

```powershell
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 --help
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 run --config Aetherion\samples\a1.5-research.json
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 list --store .\research-store
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 inspect --execution <execution-id> --store .\research-store
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 export --execution <execution-id> --store .\research-store --format json --output .\research-content.json
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 compare --left <execution-id> --right <execution-id> --store .\research-store
```

Configuration and artifact contracts, a fixed fingerprint vector, a complete example config, and persistence/reproducibility limitations are documented in [`A1_RESEARCH_CLI.md`](Aetherion/docs/A1_RESEARCH_CLI.md), [`A1_RESEARCH_EXPERIMENT_SPECIFICATION.md`](Aetherion/docs/A1_RESEARCH_EXPERIMENT_SPECIFICATION.md), [`A1_FINGERPRINT_SCHEMA_V1.md`](Aetherion/docs/A1_FINGERPRINT_SCHEMA_V1.md), and [`A1_ARTIFACT_SCHEMA_V1.md`](Aetherion/docs/A1_ARTIFACT_SCHEMA_V1.md). `a1 compare` is descriptive only and warns when inputs/cohorts are incompatible. The A1 local JSON store is same-process coordinated and does not provide a multi-file transaction or cross-process locking.

## A1.6 controlled validation

A1.6 adds a deterministic synthetic validation suite over the existing naive, historical-drift, and TensorSpace harmonic models. It reuses the A1.5 runner/artifacts and A1.4 evaluation semantics, checks point-in-time isolation and repeatability, and reports a separate three-model common cohort without changing A1.4 relative-MAE semantics. It is methodological validation, not real-market performance evidence.

```powershell
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 validate --config Aetherion\samples\a1.6-validation.json
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 validate --output-dir .\validation-results --scenario constant-price,linear-trend
```

See [`A1_CONTROLLED_VALIDATION_DESIGN.md`](Aetherion/docs/A1_CONTROLLED_VALIDATION_DESIGN.md), [`A1_VALIDATION_SCENARIOS.md`](Aetherion/docs/A1_VALIDATION_SCENARIOS.md), [`A1_VALIDATION_REPORT_SCHEMA_V1.md`](Aetherion/docs/A1_VALIDATION_REPORT_SCHEMA_V1.md), and [`A1_VALIDATION_RESULTS.md`](Aetherion/docs/A1_VALIDATION_RESULTS.md). A fresh output directory is required; reports and underlying artifacts are emitted as local JSON.

## A1.7.1 offline historical-data import foundation

A1.7.1 adds a provider-neutral, local CSV import workflow with source-byte preservation, deterministic normalization/quality reporting, explicit provenance and availability policies, research-readiness assessment, and an independent versioned import fingerprint. Unknown availability is not inferred from retrieval time, and raw `Close` is not substituted for adjusted close without an explicit declaration. Imports remain offline and do not execute forecasts.

```powershell
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 data import --config .\historical-import.json
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 data list --store .\historical-store
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 data inspect --import-id <import-id> --store .\historical-store
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 data export --import-id <import-id> --store .\historical-store --output .\normalized.json
```

See [`A1_HISTORICAL_DATA_ARCHITECTURE.md`](Aetherion/docs/A1_HISTORICAL_DATA_ARCHITECTURE.md), [`A1_HISTORICAL_IMPORT_SPECIFICATION_V1.md`](Aetherion/docs/A1_HISTORICAL_IMPORT_SPECIFICATION_V1.md), [`A1_HISTORICAL_DATA_QUALITY.md`](Aetherion/docs/A1_HISTORICAL_DATA_QUALITY.md), [`A1_HISTORICAL_RESEARCH_READINESS.md`](Aetherion/docs/A1_HISTORICAL_RESEARCH_READINESS.md), and [`A1_HISTORICAL_DATA_CLI.md`](Aetherion/docs/A1_HISTORICAL_DATA_CLI.md). Reproducible checksums/fingerprints do not prove source authenticity, historical availability, or provider revision completeness.

## A1.7.2 historical research workflow

A1.7.2 admits only verified A1.7.1 imports, binds each run to the import ID and research fingerprint, and evaluates the existing naive, historical-drift, and TensorSpace harmonic forecasts at trading-session horizons 1–5. Strict point-in-time runs reuse the existing A1.2/A1.4 engines without weakening cutoffs. Retrospective runs are explicitly labeled, use a separate execution path without invented availability timestamps, and disclose historical adjusted-price revision risks. Reports include model-specific coverage, actual metrics, and same-origin/target three-model matched cohorts; no model is presumed superior.

```powershell
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 historical run --config .\historical-research.json
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 historical inspect --run <run-id> --store .\research-store
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 historical list --store .\research-store
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 historical export --run <run-id> --store .\research-store --output .\historical-research-export.json
```

See [`A1_HISTORICAL_RESEARCH_ARCHITECTURE.md`](Aetherion/docs/A1_HISTORICAL_RESEARCH_ARCHITECTURE.md), [`A1_HISTORICAL_RESEARCH_SPECIFICATION_V1.md`](Aetherion/docs/A1_HISTORICAL_RESEARCH_SPECIFICATION_V1.md), [`A1_HISTORICAL_RESEARCH_EVALUATION.md`](Aetherion/docs/A1_HISTORICAL_RESEARCH_EVALUATION.md), [`A1_HISTORICAL_RESEARCH_REPRODUCIBILITY.md`](Aetherion/docs/A1_HISTORICAL_RESEARCH_REPRODUCIBILITY.md), and [`A1_HISTORICAL_RESEARCH_CLI.md`](Aetherion/docs/A1_HISTORICAL_RESEARCH_CLI.md). No authorized genuine market-data fixture is included; synthetic integration fixtures are explicitly not historical performance evidence. Forecast accuracy is not a trading recommendation or profitability claim.

## Documentation index
- Aetherion docs: `Aetherion/docs`
- Financial domain contracts: `Aetherion/docs/MARKET_DATA_CONTRACTS.md`
- US equity trading calendar: `Aetherion/docs/TRADING_CALENDAR.md`
- Offline CSV fixture schema: `Aetherion/docs/CSV_FIXTURE_FORMAT.md`
- Experiment fingerprints and local execution storage: `Aetherion/docs/EXPERIMENT_REPRODUCIBILITY.md`
- Research CLI configuration and workflow: `Aetherion/docs/RESEARCH_CLI.md`
- Deterministic research exports and execution audit: `Aetherion/docs/RESEARCH_EXPORT_FORMATS.md`
- A0 acceptance report: `Aetherion/docs/A0_ACCEPTANCE_REPORT.md`
- A1 readiness checklist: `Aetherion/docs/A1_READINESS.md`
- A1.6 controlled-validation design, scenarios, report schema, and measured results: `Aetherion/docs/A1_CONTROLLED_VALIDATION_DESIGN.md`, `Aetherion/docs/A1_VALIDATION_SCENARIOS.md`, `Aetherion/docs/A1_VALIDATION_REPORT_SCHEMA_V1.md`, `Aetherion/docs/A1_VALIDATION_RESULTS.md`
- A1.5 CLI/configuration, specification, fingerprint, and artifact schemas: `Aetherion/docs/A1_RESEARCH_CLI.md`, `Aetherion/docs/A1_RESEARCH_EXPERIMENT_SPECIFICATION.md`, `Aetherion/docs/A1_FINGERPRINT_SCHEMA_V1.md`, `Aetherion/docs/A1_ARTIFACT_SCHEMA_V1.md`
- A1.7.1 historical-data architecture, import specification, quality, readiness, and CLI: `Aetherion/docs/A1_HISTORICAL_DATA_ARCHITECTURE.md`, `Aetherion/docs/A1_HISTORICAL_IMPORT_SPECIFICATION_V1.md`, `Aetherion/docs/A1_HISTORICAL_DATA_QUALITY.md`, `Aetherion/docs/A1_HISTORICAL_RESEARCH_READINESS.md`, `Aetherion/docs/A1_HISTORICAL_DATA_CLI.md`
- A1.7.2 historical research architecture, versioned specification, evaluation, reproducibility, and CLI: `Aetherion/docs/A1_HISTORICAL_RESEARCH_ARCHITECTURE.md`, `Aetherion/docs/A1_HISTORICAL_RESEARCH_SPECIFICATION_V1.md`, `Aetherion/docs/A1_HISTORICAL_RESEARCH_EVALUATION.md`, `Aetherion/docs/A1_HISTORICAL_RESEARCH_REPRODUCIBILITY.md`, `Aetherion/docs/A1_HISTORICAL_RESEARCH_CLI.md`
- Cross-repo integration docs: `Integration`
- TensorSpace docs/contracts/packages: `TensorSpace`
