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
- Aetherion uses **version-pinned** `TensorSpace.SignalProcessing` **1.0.0**.
- The local feed defaults to `TensorSpace\artifacts\packages` and is configurable with the `TensorSpaceLocalPackageFeed` MSBuild property. Package versions remain pinned in `Aetherion\Directory.Packages.props`.
- This avoids source duplication and keeps TensorSpace consumption strictly through public package contracts.

From the Aetherion repository root, pack the accepted TensorSpace checkout into the existing local feed and restore using a fresh NuGet package cache. A fresh cache is required because T4 intentionally retains package version `1.0.0`; an older cached package with the same version must not mask the accepted T4 binaries.

```powershell
$tensorSpace = (Resolve-Path ..\TensorSpace\TensorSpace).Path
$feed = (Resolve-Path .\TensorSpace\artifacts\packages).Path
dotnet pack (Join-Path $tensorSpace 'src\TensorSpace.Core\TensorSpace.Core.csproj') --configuration Release --output $feed
dotnet pack (Join-Path $tensorSpace 'src\TensorSpace.SignalProcessing\TensorSpace.SignalProcessing.csproj') --configuration Release --output $feed
$packageCache = Join-Path $env:TEMP ('Aetherion-NuGet-' + [Guid]::NewGuid().ToString('N'))
dotnet restore .\Aetherion\Aetherion.slnx --packages $packageCache "-p:TensorSpaceLocalPackageFeed=$feed"
dotnet build .\Aetherion\Aetherion.slnx --configuration Release --no-restore "-p:RestorePackagesPath=$packageCache"
dotnet test .\Aetherion\Aetherion.slnx --configuration Release --no-build --no-restore "-p:RestorePackagesPath=$packageCache"
```

The accepted TensorSpace checkout is the sibling `..\TensorSpace\TensorSpace` repository at source commit `2eef2cf3e4fc28171915c58e4dd97f1a4fb03cdb`; the nested `TensorSpace` snapshot in this repository is not the T4 package source. Package IDs and versions remain `TensorSpace.SignalProcessing` 1.0.0, `TensorSpace.Core` 1.0.0, and transitive `MathNet.Numerics` 5.0.0. See [`A2_1_1_SIGNAL_TRANSFORMATION.md`](Aetherion/docs/A2_1_1_SIGNAL_TRANSFORMATION.md) for accepted T4 package and assembly SHA-256 values and the isolated restore evidence. For a different feed location, pass its absolute path as `TensorSpaceLocalPackageFeed` to restore.

For source-commit, clean-working-tree, feed-package, isolated-cache, resolved-assembly hash/identity, and focused T4 API verification in one fail-closed procedure, run `scripts\Verify-TensorSpaceT4.ps1` where permitted. Do not bypass PowerShell execution policy; the A2.1.1 specification documents equivalent interactive commands when script execution is unavailable.

## Build and test
From the repository root, after the pack and restore steps above:

```powershell
dotnet build Aetherion\Aetherion.slnx --no-restore
dotnet test Aetherion\Aetherion.slnx --no-build
dotnet run --project Aetherion\src\Aetherion.Cli --no-build -- --help
dotnet run --project Aetherion\src\Aetherion.Cli --no-build -- run
dotnet run --project Aetherion\src\Aetherion.Cli --no-build -- research --help
```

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
