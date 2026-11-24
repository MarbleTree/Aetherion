# Aetherion + TensorSpace

## Status
Aetherion **A0.0 repository foundation, A0.1 financial domain contracts, A0.2 offline market-data preparation, and A0.3 reproducible experiment identity/storage** are implemented in `Aetherion/Aetherion`.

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
```

## Documentation index
- Aetherion docs: `Aetherion/docs`
- Financial domain contracts: `Aetherion/docs/MARKET_DATA_CONTRACTS.md`
- US equity trading calendar: `Aetherion/docs/TRADING_CALENDAR.md`
- Offline CSV fixture schema: `Aetherion/docs/CSV_FIXTURE_FORMAT.md`
- Experiment fingerprints and local execution storage: `Aetherion/docs/EXPERIMENT_REPRODUCIBILITY.md`
- Cross-repo integration docs: `Integration`
- TensorSpace docs/contracts/packages: `TensorSpace`
