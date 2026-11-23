# Aetherion Migration / Development Log

## 2026-11-22 — Design baseline v0.1
- Initial project design drafted; **no implementation claimed**.
- Next action: A0 market data fixture and CLI, following TensorSpace T0/T1.

## 2026-11-23 — A0.0 repository and solution foundation
- Created `Aetherion.slnx` with source projects:
  - `Aetherion.Domain`, `Aetherion.Analysis`, `Aetherion.Research`, `Aetherion.Application`, `Aetherion.MarketData`, `Aetherion.Cli`
- Created test projects:
  - `Aetherion.UnitTests`, `Aetherion.ResearchTests`, `Aetherion.IntegrationTests`
- Added centralized build/analyzer settings in `Directory.Build.props` and central package management in `Directory.Packages.props`.
- Added initial domain, market-data contracts, research runner scaffold, application coordinator, and CLI host/help output.
- Added architecture integration tests to verify:
  - Project dependency boundaries
  - TensorSpace package version pin (`TensorSpace.SignalProcessing` 1.0.0)
  - No TensorSpace dependency on Aetherion
- Temporary TensorSpace integration approach: consume local `.nupkg` artifacts via `RestoreAdditionalProjectSources` until published feeds are configured.
- Constraints honored: no forecasting-model implementation beyond deterministic baseline scaffold; no external market data provider integration, desktop UI, or database persistence.

## Log template
Date / milestone / commit / change / tests / deviations / decisions / next steps.
