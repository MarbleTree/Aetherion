# A1.7.2 Historical Research CLI

All commands are offline and use local input and previously imported A1.7.1 packages. They do not download market data. The additive `historical replay` command can reuse an existing import, import a local canonical CSV, or convert a local Yahoo Chart JSON file before running the accepted replay workflow; see the [A2-V research pipeline user guide](A2_V_RESEARCH_PIPELINE_USER_GUIDE.md).

## Workflow

1. Import a local CSV with the existing `a1 data import --config <import-config>` command and review its readiness/quality with `a1 data inspect`.
2. Create a version-1 historical research config referencing the exact import ID, historical-data store, research store, instrument ID, and imported calendar identity/version.
3. Set `researchMode` to `StrictPointInTime` or `Retrospective`. Strict requires complete explicit per-row availability metadata and an explicit UTC evaluation-as-of timestamp. Retrospective requires the named `RetrospectiveImportedSnapshot` policy and omits the as-of timestamp. Set `acceptQualityWarnings` only after reviewing the import diagnostics.
4. Declare exact horizons `[1,2,3,4,5]`, model versions/configurations, window settings, metric policies, and evaluation target range. The accepted harmonic configuration uses the existing 1.3 defaults; no tuning is done by the command.

```powershell
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 historical replay --config .\a2v-replay.json
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 historical run --config .\historical-research.json
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 historical inspect --run <run-id> --store .\research-store --historical-data-store .\historical-store
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 historical list --store .\research-store --historical-data-store .\historical-store
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 historical export --run <run-id> --store .\research-store --historical-data-store .\historical-store --output .\historical-research-export.json
```

`inspect`, `list`, and `export` require `--historical-data-store` so each read can verify the exact referenced import and regenerate report descriptions. If the import is missing or fails checksum/normalization replay, the command rejects the research run with a verification error. The run summary prominently labels the mode, data readiness, availability completeness, and whether independent verification exists. It lists all model/horizon coverage, metric statuses, common three-model cohort, and methodological limitations. Undefined metrics are explained, not converted to zero. No model ranking or trading recommendation is produced.

## Configuration example

This template is illustrative; replace the import ID and the evaluation dates with declared sessions from the imported calendar. Paths are relative to the config file.

```json
{
  "schemaVersion": 1,
  "historicalDataStore": "historical-store",
  "historicalImportId": "import-<actual-32-hex-id>",
  "researchStore": "research-store",
  "expectedInstrumentId": "US:NYSE:DEMO",
  "calendar": { "identifier": "us-equity", "version": "1.0" },
  "researchMode": "Retrospective",
  "originStartSession": "2024-01-02",
  "originEndSession": "2024-04-30",
  "originStrideTradingSessions": 1,
  "evaluationStartSession": "2024-01-03",
  "evaluationEndSession": "2024-05-07",
  "horizons": [1, 2, 3, 4, 5],
  "trainingWindow": {
	"mode": "Expanding",
	"minimumObservationCount": 60,
	"maximumLookbackTradingSessions": null,
	"missingSessionBehavior": "RejectWindow"
  },
  "evaluation": {
	"metrics": ["MeanAbsoluteError", "RootMeanSquaredError", "DirectionalAccuracy", "RelativeMaeVsNaive"],
	"missingOutcomePolicy": "RetainAsUnscored",
	"directionalAccuracyTiePolicy": "CountAsIncorrect",
	"relativeMetricDenominatorPolicy": "MarkUndefinedWhenNaiveMaeIsZero"
  },
  "evaluationAsOfPolicy": "RetrospectiveImportedSnapshot",
  "acceptQualityWarnings": false,
  "models": [
	{ "identifier": "baseline.naive", "version": "1.0", "configuration": {} },
	{ "identifier": "baseline.drift", "version": "1.0", "configuration": {} },
	{
	  "identifier": "tensorspace.harmonic",
	  "version": "1.0",
	  "configuration": {
		"schemaVersion": 1,
		"frequencyCyclesPerSession": 0.05,
		"includeLinearTrend": true,
		"minimumObservations": 60,
		"maximumConditionNumber": 10000000,
		"relativeTolerance": 1e-8,
		"absoluteTolerance": 1e-10
	  }
	}
  ]
}
```

For strict mode, set `researchMode` to `StrictPointInTime`, set `evaluationAsOfPolicy` to `ExplicitUtcTimestamp`, and include an `evaluationAsOfUtc` UTC `Z` timestamp. Do not copy this retrospective sample as a strict run without verifying explicit availability metadata and readiness. The importer does not independently authenticate supplied historical timestamps.

The `historical-research` integration tests use generated synthetic fixture values only. They are workflow tests, not real-market research results; an authorized genuine historical demonstration remains pending.
