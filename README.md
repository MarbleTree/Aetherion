# Aetherion + TensorSpace

## Status
Aetherion **A0.0 repository and solution foundation** is implemented in `Aetherion/Aetherion`.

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
- Temporary local integration is configured through `RestoreAdditionalProjectSources` in `Aetherion/Directory.Build.props` and points to local TensorSpace `bin/Release` package directories.
- This avoids source duplication and keeps TensorSpace consumption strictly through public package contracts.

## Build and test
From `Aetherion/Aetherion`:

```powershell
dotnet build Aetherion.slnx
dotnet test Aetherion.slnx
dotnet run --project src\Aetherion.Cli -- --help
```

## Documentation index
- Aetherion docs: `Aetherion/docs`
- Cross-repo integration docs: `Integration`
- TensorSpace docs/contracts/packages: `TensorSpace`
