# A2-V.4 Offline Research Pipeline User Guide

This guide covers the accepted local-file CLI pipeline. It does not download data, authenticate with a provider, or make forecasts suitable for trading. Yahoo Finance Chart JSON without independently supported historical availability/revision evidence is **retrospective** research, not verified point-in-time forecasting.

## Build and run

From the repository root:

```powershell
dotnet restore .\Aetherion\Aetherion.slnx
dotnet build .\Aetherion\Aetherion.slnx -c Release
dotnet run --project .\Aetherion\src\Aetherion.Cli\Aetherion.Cli.csproj -c Release -- a1 data convert --config .\conversion-config.json
dotnet run --project .\Aetherion\src\Aetherion.Cli\Aetherion.Cli.csproj -c Release -- a1 historical replay --config .\replay-config.json
```

Both commands stay under the existing `aetherion a1 ...` hierarchy. Configuration paths are resolved relative to the configuration file, not the current directory. Source files are local and read with size limits before complete allocation; no source is copied into replay output by default.

## Prepare a local Yahoo Chart JSON file

Save an authorized Yahoo Finance **daily chart JSON response** to a local file, for example `synthetic-yahoo.json` next to the configuration. The supported provider ID is `yahoo-finance`; format ID/version are `yahoo-chart-json` / `1`. The supported response has one `chart.result` entry, `meta`, Unix-second `timestamp` values, one quote indicator with open/high/low/close/volume arrays, and an adjusted-close indicator. Use synthetic data for tests and demonstrations; do not commit real or restricted provider data.

For a reproducible 125-observation synthetic fixture (not real-market data), run this from the repository root:

```powershell
powershell -ExecutionPolicy Bypass -File .\Aetherion\samples\a2v\New-SyntheticYahooChart.ps1 -OutputPath .\synthetic-yahoo.json
```

The generated final session is `2023-07-03`; the examples below use this completion date. The fixture generator uses only local .NET/PowerShell code and makes no network requests.

Explicitly map the source symbol, exchange name(s), and source timezone to the chosen Aetherion instrument/exchange/timezone. The example uses a Windows timezone ID because it is the effective timezone used by the US calendar on Windows. Set `completionPolicy.lastCompletedSessionDate` to the last completed exchange session represented in the source; alternatively choose `excludeLastObservation` with a null date. This is a user-declared data-completion rule, not evidence that the data was available at that time.

Do not invent `sourceRetrievedAtUtc`, historical availability timestamps, or revision IDs. Leave retrieval fields null unless you possess independent evidence. A supplied retrieval timestamp and evidence description must agree between the provider input and import metadata. Yahoo's adjusted-close series is recorded as provider-defined; do not call it split-adjusted or dividend-adjusted unless a source documents that semantics.

## Conversion-only command

Save this as `conversion-config.json` in the same folder as the source file. Replace the completion date and input filename for the local data.

```json
{
  "schemaId": "aetherion.marketdata.conversion-config.v1",
  "schemaVersion": 1,
  "sourceFile": "synthetic-yahoo.json",
  "outputDirectory": "converted",
  "providerId": "yahoo-finance",
  "formatId": "yahoo-chart-json",
  "formatVersion": "1",
  "instrumentMapping": {
	"sourceInstrumentIdentifier": "SYNTH",
	"instrument": {
	  "instrumentId": "US:NYSE:SYNTH",
	  "symbol": "SYNTH",
	  "exchange": "NYSE",
	  "currency": "USD",
	  "assetType": "Equity"
	},
	"exchangeNameMappings": {
	  "NYSE": "NYSE",
	  "New York Stock Exchange": "NYSE"
	},
	"timeZoneMappings": {
	  "America/New_York": "Eastern Standard Time"
	}
  },
  "calendar": { "identifier": "us-equity", "version": "1.0" },
  "completionPolicy": {
	"kind": "lastCompletedSessionDate",
  "lastCompletedSessionDate": "2023-07-03"
  },
  "sourceRetrievedAtUtc": null,
  "sourceRetrievalEvidenceDescription": null
}
```

Run:

```powershell
dotnet run --project .\Aetherion\src\Aetherion.Cli\Aetherion.Cli.csproj -c Release -- a1 data convert --config .\conversion-config.json
```

A successful command creates a new `converted` directory containing `SYNTH_market_data.csv`, `SYNTH_conversion_report.json`, and the config record. It does not import or forecast. Existing output directories are not overwritten.

## Integrated replay configuration

Exactly one input mode must be selected. All examples use the same synthetic instrument and US-equity calendar. `trainingWindow` is independent of chart display settings. If omitted, chart defaults are 1600×900, 90 overview observations, and 10 detail observations.

### Mode C — provider source file

Use the source file and provider/conversion details directly. Conversion, consistency checking, existing A1 import, replay, both charts, exports, and manifest generation run as one command.

```json
{
  "schemaId": "aetherion.a2v.replay-config.v1",
  "schemaVersion": 1,
  "input": {
	"mode": "providerSource",
	"sourcePath": "synthetic-yahoo.json",
	"providerId": "yahoo-finance",
	"formatId": "yahoo-chart-json",
	"formatVersion": "1",
	"instrumentMapping": {
	  "sourceInstrumentIdentifier": "SYNTH",
	  "instrument": {
		"instrumentId": "US:NYSE:SYNTH",
		"symbol": "SYNTH",
		"exchange": "NYSE",
		"currency": "USD",
		"assetType": "Equity"
	  },
	  "exchangeNameMappings": {
		"NYSE": "NYSE",
		"New York Stock Exchange": "NYSE"
	  },
	  "timeZoneMappings": { "America/New_York": "Eastern Standard Time" }
	},
	"calendar": { "identifier": "us-equity", "version": "1.0" },
	"completionPolicy": {
	  "kind": "lastCompletedSessionDate",
		"lastCompletedSessionDate": "2023-07-03"
	},
	"sourceRetrievedAtUtc": null,
	"sourceRetrievalEvidenceDescription": null
  },
  "historicalDataStore": "historical-store",
  "researchStore": "research-store",
  "outputDirectory": "results",
  "researchMode": "Retrospective",
  "trainingWindow": {
	"mode": "Expanding",
	"minimumObservationCount": 60,
	"maximumLookbackTradingSessions": null,
	"missingSessionBehavior": "RejectWindow"
  },
  "forecastOriginSession": null,
  "evaluationAsOfUtc": null,
  "directionalAccuracyTiePolicy": "CountAsIncorrect",
  "acceptQualityWarnings": false,
  "importMetadata": {
	"datasetIdentifier": "synthetic-yahoo-sample",
	"instrument": {
	  "instrumentId": "US:NYSE:SYNTH",
	  "symbol": "SYNTH",
	  "exchange": "NYSE",
	  "currency": "USD",
	  "assetType": "Equity"
	},
	"sourceIdentifier": null,
	"sourceFormatVersion": null,
	"declaredMarket": "NYSE",
	"declaredTimeZoneId": "Eastern Standard Time",
	"priceAdjustmentPolicy": "ProviderDefined",
	"volumeAdjustmentPolicy": "Unknown",
	"providerRevisionIdentifier": null,
	"providerAdjustmentMethodology": null,
	"providerVolumeAdjustmentMethodology": null,
	"sourceRetrievedAtUtc": null,
	"availabilityPolicy": "UnknownHistoricalAvailability",
	"calendarIdentifier": "us-equity",
	"calendarVersion": "1.0",
	"missingSessionPolicy": "Warn",
	"duplicateSessionPolicy": "RejectImport",
	"invalidRowPolicy": "RejectImport",
	"importAdjustedCloseColumn": true,
	"importAvailabilityColumn": false,
	"importProviderRevisionColumn": false,
	"closeEqualsAdjustedCloseDeclared": false,
	"exceptionalCalendarClosures": []
  },
  "chart": {
	"width": 1600,
	"height": 900,
	"historicalOverviewObservationCount": 90,
	"forecastDetailObservationCount": 10
  }
}
```

### Mode B — canonical CSV

Use the converter-generated canonical CSV, or another valid local CSV following the existing importer contract. The example's source identifier/version and adjustment semantics are explicit; change them to describe your file. No conversion report is fabricated for this mode.

```json
{
  "schemaId": "aetherion.a2v.replay-config.v1",
  "schemaVersion": 1,
  "input": { "mode": "canonicalCsv", "csvPath": "converted/SYNTH_market_data.csv" },
  "historicalDataStore": "historical-store",
  "researchStore": "research-store",
  "outputDirectory": "results",
  "researchMode": "Retrospective",
  "trainingWindow": {
	"mode": "Expanding",
	"minimumObservationCount": 60,
	"maximumLookbackTradingSessions": null,
	"missingSessionBehavior": "RejectWindow"
  },
  "forecastOriginSession": null,
  "evaluationAsOfUtc": null,
  "directionalAccuracyTiePolicy": "CountAsIncorrect",
  "acceptQualityWarnings": false,
  "importMetadata": {
	"datasetIdentifier": "synthetic-csv-sample",
	"instrument": {
	  "instrumentId": "US:NYSE:SYNTH",
	  "symbol": "SYNTH",
	  "exchange": "NYSE",
	  "currency": "USD",
	  "assetType": "Equity"
	},
	"sourceIdentifier": "synthetic-local-export",
	"sourceFormatVersion": "1",
	"declaredMarket": "NYSE",
	"declaredTimeZoneId": "Eastern Standard Time",
	"priceAdjustmentPolicy": "ProviderDefined",
	"volumeAdjustmentPolicy": "Unknown",
	"providerRevisionIdentifier": null,
	"providerAdjustmentMethodology": "Yahoo chart adjclose series used as supplied; provider methodology, revision history, and historical vintage are not independently verified.",
	"providerVolumeAdjustmentMethodology": null,
	"sourceRetrievedAtUtc": null,
	"availabilityPolicy": "UnknownHistoricalAvailability",
	"calendarIdentifier": "us-equity",
	"calendarVersion": "1.0",
	"missingSessionPolicy": "Warn",
	"duplicateSessionPolicy": "RejectImport",
	"invalidRowPolicy": "RejectImport",
	"importAdjustedCloseColumn": true,
	"importAvailabilityColumn": false,
	"importProviderRevisionColumn": false,
	"closeEqualsAdjustedCloseDeclared": false,
	"exceptionalCalendarClosures": []
  }
}
```

Exceptional closures are explicit per-import calendar inputs, not implicit changes to the versioned `us-equity/1.0` calendar. If the source period includes the U.S. equity-market closure on 2025-01-09 for the National Day of Mourning, add `"2025-01-09"` to `importMetadata.exceptionalCalendarClosures` (and keep the same calendar identity/version). The declaration is fingerprinted and is used consistently for import, research scheduling, and replay. Do not add a synthetic price for the closed session or suppress validation of missing open sessions.

### Mode A — existing verified import

Use the generated import ID reported by `aetherion a1 data list`. This mode reads and verifies the immutable import and its exact stored source CSV; it does not reimport or modify it. Omit `importMetadata` entirely.

```json
{
  "schemaId": "aetherion.a2v.replay-config.v1",
  "schemaVersion": 1,
  "input": { "mode": "existingImport", "historicalImportId": "import-<actual-id>" },
  "historicalDataStore": "historical-store",
  "researchStore": "research-store",
  "outputDirectory": "results",
  "researchMode": "Retrospective",
  "trainingWindow": {
	"mode": "Expanding",
	"minimumObservationCount": 60,
	"maximumLookbackTradingSessions": null,
	"missingSessionBehavior": "RejectWindow"
  },
  "forecastOriginSession": null,
  "evaluationAsOfUtc": null,
  "directionalAccuracyTiePolicy": "CountAsIncorrect",
  "acceptQualityWarnings": false
}
```

For explicit origin selection, set `forecastOriginSession` to an admitted exchange session with normalized adjusted close. The default is five scheduled trading sessions before the final admitted session. The five targets remain the next five **scheduled exchange sessions**, even if observations/outcomes are missing; dates are never shifted to fill gaps. Strict point-in-time mode requires the existing A1 availability/readiness evidence and `evaluationAsOfUtc`; Yahoo history without sufficient evidence is rejected, never silently downgraded.

## Output package and interpretation

Each successful replay creates a unique `<outputDirectory>/<sanitized-symbol>/<execution-id>/` directory. It contains the exact canonical CSV bytes, applicable conversion report/reference, replay v4 JSON, deterministic comparison and metrics CSVs, both PNGs, effective configuration records, and `aetherion.a2v.output-manifest.v1`. The original provider JSON is not copied. Existing imports and research runs remain in their immutable stores.

- **Historical overview PNG:** adjusted close, MA-10/MA-20, forecast origin, five scheduled targets, all three models, held-out actuals, and evaluation shading.
- **Forecast detail PNG:** ten historical observations by default and the same five targets/models/actuals. Origin connectors are presentation-only, not scored horizon-zero forecasts.
- The two views have independent history-count settings. Replay requests enough observations for the larger view and its available moving-average warm-up; if the actual pre-origin history is insufficient, it reports an explicit error instead of silently shortening either view.
- **Forecast comparison CSV:** one row per model and target; a complete result has 3 × 5 = 15 rows. Empty values remain empty, and statuses explain unavailable forecasts/outcomes/evaluation.
- **Forecast metrics CSV:** existing per-model/per-horizon evaluation results, coverage, counts, supported metrics, and the matching A1.7.2 undefined reason when present. Reasons are copied from the model-horizon report; none are invented. This is single-origin diagnostic evaluation, not statistically validated performance; no pooled horizon score is implied.
- **Replay JSON:** accepted replay-v4 content. **Manifest:** relative file paths, sizes and checksums, source/conversion/import/research identities, effective config hashes, forecast origin/targets, models/training settings, and renderer environment. The manifest does not recursively hash itself.

Verify any listed artifact on Windows with:

```powershell
Get-FileHash .\results\SYNTH\<run-id>\SYNTH_forecast_comparison.csv -Algorithm SHA256
```

Compare the digest with the matching `artifacts[].sha256` value in the manifest. The manifest file checksum is printed by the CLI and is not included recursively in its own artifact inventory. Numerical exports should be repeatable for the same source/config/software; PNG hashes can vary with platform/fonts/native runtime and are recorded for that execution, not required to match across systems.

## Troubleshooting

- **Unknown provider/format/version:** only `yahoo-finance/yahoo-chart-json` version `1` is registered. Check spelling and config schema version.
- **Malformed/oversized input:** ensure strict UTF-8 valid JSON, one instrument, aligned arrays, and source size within the existing converter limit. The command rejects oversized input before loading it fully.
- **Mapping or metadata inconsistency:** confirm the provider symbol, exchange names, timezone, currency, instrument, calendar, adjusted-close policy, and import metadata agree. Unknown adjustment/retrieval/availability evidence must remain unknown.
- **Import quality/readiness error:** inspect the source CSV and policy diagnostics. Do not set `acceptQualityWarnings` without review. Valid imported artifacts can remain after a later replay/render failure.
- **Strict-point-in-time rejection:** provide independently supported per-observation availability and revision evidence through an accepted A1 import; do not convert the run to retrospective automatically.
- **Output collision/publication error:** choose a new output directory. Existing files are never overwritten; failed staging directories are cleaned where possible.
- **Cancellation:** Ctrl+C cancels the command and returns exit code 130. Any valid immutable A1 import/research artifacts created before cancellation are retained.

A retrospective replay can enforce a fixed origin and avoid training on held-out outcomes, but it does not establish what a real-time observer knew about historical provider revisions or adjustment vintages. It must not be described as verified point-in-time forecasting.
