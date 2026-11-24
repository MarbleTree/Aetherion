# Aetherion + TensorSpace

## Status
Aetherion **A0.0–A0.5** and **A1.0–A1.6** are implemented in `Aetherion/Aetherion`. A1.6 is complete and stopped for review/acceptance; see its validation design, measured synthetic results, and documented limitations before any later milestone.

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

From the repository root, pack TensorSpace's package projects and restore Aetherion against that feed:

```powershell
dotnet pack TensorSpace\src\TensorSpace.Core\TensorSpace.Core.csproj --configuration Release --output TensorSpace\artifacts\packages
dotnet pack TensorSpace\src\TensorSpace.SignalProcessing\TensorSpace.SignalProcessing.csproj --configuration Release --output TensorSpace\artifacts\packages
$feed = (Resolve-Path .\TensorSpace\artifacts\packages).Path
dotnet restore Aetherion\Aetherion.slnx "-p:TensorSpaceLocalPackageFeed=$feed"
```

For a different local feed location, pass its absolute path as `TensorSpaceLocalPackageFeed` to `dotnet restore`.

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
- Cross-repo integration docs: `Integration`
- TensorSpace docs/contracts/packages: `TensorSpace`
