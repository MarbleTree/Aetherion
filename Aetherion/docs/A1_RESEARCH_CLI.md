# A1 Research CLI

The `a1` namespace is an offline research host over validated local CSV snapshots. It reuses the existing walk-forward and evaluation coordinators and stores A1 artifacts separately from A0 results.

```powershell
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 --help
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 run --config .\experiment.json
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 list --store .\research-store
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 inspect --execution <execution-id> --store .\research-store
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 export --execution <execution-id> --store .\research-store --format json --output .\research-content.json
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 compare --left <execution-id> --right <execution-id> --store .\research-store
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 validate --config Aetherion\samples\a1.6-validation.json
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 validate --output-dir .\validation-results --scenario constant-price,linear-trend
```

`a1 run` requires one strict, version-1 JSON config. Paths for CSV inputs and storage are resolved relative to the config file. Unknown and duplicate properties are rejected. `marketData` identifies the snapshot, stable instrument, source/dataset/version, adjustment policy and optional provider adjustment metadata; an optional distinct `outcomeCsvPath` supplies compatible evaluation outcomes. Calendar closure dates are explicit. `walkForward` provides origin range/stride, horizons, training-window options, and target window, metrics, policies, and UTC evaluation-as-of. `models` chooses the existing `baseline.naive`, `baseline.drift`, and/or `tensorspace.harmonic` implementations with their actual versions/configurations and optional seed. All model seeds must agree because the current walk-forward request applies one shared seed.

The configured calendar identifier must match the instrument exchange used by the current US-equity calendar. Calendar version, session-policy version and exceptional closures are fingerprinted. The implementation uses the repository's existing calculated calendar and its documented supported range; configured closures do not imply a complete authoritative historical exchange schedule.

The repository includes a compact end-to-end example using only the committed synthetic local CSV:

```powershell
dotnet run --project Aetherion\src\Aetherion.Cli -- a1 run --config Aetherion\samples\a1.5-research.json
```

It runs all three existing models. With the deliberately short fixture, harmonic forecasts are retained as insufficient-history rows and the next-session outcome is retained as missing; this is a workflow exercise, not evidence of model performance. The configured store is `Aetherion\research-store` relative to the repository root and should be treated as generated local data.

## Example configuration

Replace the paths, instrument and provenance values with those for a validated local fixture. The sample harmonic values are the A1.3 fixed-frequency model's schema-v1 configuration; they select no frequency automatically.

```json
{
  "schemaVersion": 1,
  "marketData": {
	"csvPath": "prices.csv",
	"snapshotId": "prices-2024-v1",
	"instrument": { "instrumentId": "US:NYSE:EXAMPLE", "symbol": "EXAMPLE", "exchange": "NYSE", "currency": "USD", "assetType": "Equity" },
	"sourceId": "local-fixture",
	"datasetId": "prices-2024",
	"datasetVersion": "1",
	"adjustmentPolicy": "SplitAdjusted"
  },
  "calendar": { "identifier": "NYSE", "version": "us-equity-calendar-v1", "sessionPolicyVersion": "aetherion.session-policy.v1", "exceptionalClosures": [] },
  "walkForward": {
	"originStartSession": "2024-04-01",
	"originEndSession": "2024-06-28",
	"originStrideTradingSessions": 5,
	"horizons": [1, 5],
	"trainingWindow": { "mode": "Expanding", "minimumObservationCount": 2, "maximumLookbackTradingSessions": null, "missingSessionBehavior": "RejectWindow" },
	"evaluation": {
	  "targetWindowStartSession": "2024-04-02",
	  "targetWindowEndSession": "2024-07-08",
	  "metrics": ["MeanAbsoluteError", "RootMeanSquaredError", "DirectionalAccuracy", "RelativeMaeVsNaive"],
	  "missingOutcomePolicy": "RetainAsUnscored",
	  "directionalAccuracyTiePolicy": "CountAsIncorrect",
	  "relativeMetricDenominatorPolicy": "MarkUndefinedWhenNaiveMaeIsZero",
	  "evaluationAsOfUtc": "2024-07-09T00:00:00Z"
	}
  },
  "models": [
	{ "identifier": "baseline.naive", "version": "1.0", "configuration": {}, "seed": null },
	{ "identifier": "baseline.drift", "version": "1.0", "configuration": {}, "seed": null },
	{ "identifier": "tensorspace.harmonic", "version": "1.0", "configuration": { "schemaVersion": 1, "frequencyCyclesPerSession": 0.05, "includeLinearTrend": true, "minimumObservations": 60, "maximumConditionNumber": 10000000, "relativeTolerance": 1e-8, "absoluteTolerance": 1e-10 }, "seed": null }
  ],
  "storageDirectory": "research-store"
}
```

CSV availability timestamps are not fabricated. If the file cannot establish trustworthy historical availability, the existing loader and point-in-time coordinator preserve that absence and produce explicit unavailable rows where appropriate.

## Commands

- `a1 run --config <file>` executes the complete workflow and prints execution ID/fingerprint.
- `a1 list --store <directory>` lists A1 executions only.
- `a1 inspect --execution <id> --store <directory>` validates stored artifacts and shows execution provenance, coverage, metrics, diagnostics and known limitations.
- `a1 export --execution <id> --store <directory> --format json|forecasts-csv|evaluation-csv|metrics-csv --output <path> [--overwrite]` exports deterministic research content and status/coverage fields.
- `a1 compare --left <id> --right <id> --store <directory>` describes fingerprints, instruments/models/windows/as-of, horizon metrics, coverage and matched cohorts. It does not rank models. If snapshot, provenance, calendar, policy, window or as-of inputs differ, it prints an incompatibility warning; metric differences are descriptive, not a fair performance comparison.

The store root passed to `--store` is the configured `storageDirectory`; A1 files are under its `a1` child. Publication is locally staged but not a cross-file transaction. The store coordinates writers only within one process. See [`A1_ARTIFACT_SCHEMA_V1.md`](A1_ARTIFACT_SCHEMA_V1.md) for cancellation, crash, and reproducibility details. Existing A0 CLI commands remain available and their schemas/behavior are unchanged.

## Controlled validation (A1.6)

`a1 validate` runs the deterministic synthetic validation suite over the existing naive, drift, and TensorSpace harmonic forecasts. The config form is strict JSON with `schemaVersion: 1`, required `outputDirectory`, and optional nonempty `scenarioIds` string array. If `scenarioIds` is omitted, all six scenarios run. Relative output paths are resolved relative to the config file. For example, [`../samples/a1.6-validation.json`](../samples/a1.6-validation.json) selects the default suite. Use a new output directory: the runner rejects an existing `validation-report.json` rather than overwriting research output.

Alternatively, pass `--output-dir <directory>` and optional comma-separated `--scenario <id>[,<id>...]`. The report is `validation-report.json`; the underlying A1 artifacts are in its `research-artifacts` subdirectory. Exit code 0 means no required check failed or was inconclusive; code 1 indicates validation failure; invalid arguments/configuration return code 2; I/O and artifact errors are reported separately. Model underperformance does not cause failure.

See [`A1_CONTROLLED_VALIDATION_DESIGN.md`](A1_CONTROLLED_VALIDATION_DESIGN.md), [`A1_VALIDATION_SCENARIOS.md`](A1_VALIDATION_SCENARIOS.md), [`A1_VALIDATION_REPORT_SCHEMA_V1.md`](A1_VALIDATION_REPORT_SCHEMA_V1.md), and [`A1_VALIDATION_RESULTS.md`](A1_VALIDATION_RESULTS.md). The suite uses synthetic inputs and supplied availability metadata; it is not evidence of real-market performance or source point-in-time authenticity.
