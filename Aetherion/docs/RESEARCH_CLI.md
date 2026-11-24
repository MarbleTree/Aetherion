# Offline Research CLI (A0.4)

## Commands

```text
aetherion --help
aetherion run
aetherion research --help
aetherion research run --config <file>
aetherion research inspect --execution <id> --store <directory>
aetherion research list --specification <fingerprint> --store <directory>
aetherion research export --execution <id> --store <directory> --format json|csv --output <path> [--overwrite]
aetherion research export --execution <id> --store <directory> --format json --audit --output <path> [--overwrite]
```

The original `run` command and no-argument behavior remain the A0.0 baseline scaffold. Inspect, list, and export take an explicit store directory because the run configuration may select any local path. Relative `--store` and `--output` values are resolved against the process working directory. Relative `csvPath` and `storage.directory` configuration paths are resolved against the configuration file's directory.

The CLI does not prompt, access a network, or download data. Ctrl+C requests cancellation. A canceled execution is persisted as `Canceled` where a record has already been created. Exit codes are:

| Code | Meaning |
|---:|---|
| 0 | Success |
| 1 | Research execution failure |
| 2 | Invalid CLI arguments or configuration |
| 3 | CSV/market-data validation failure |
| 4 | Storage, result-artifact, or export failure |
| 130 | Canceled |

Legacy unsupported root commands and unsupported arguments to `run` retain their existing exit code 1.

## Configuration schema v1

Configuration is strict UTF-8 JSON with duplicate and unknown properties rejected. `schemaVersion` must be `1`. All properties below, except where marked optional, are required.

```json
{
  "schemaVersion": 1,
  "experimentName": "A0.4 Synthetic Research Fixture",
  "marketData": {
	"csvPath": "../fixtures/a0.4-sample.csv",
	"instrumentId": "SYNTH-XNAS",
	"symbol": "SYNTH",
	"exchange": "XNAS",
	"currency": "USD",
	"assetType": "Equity",
	"sourceId": "synthetic-fixture",
	"datasetId": "a0.4-sample",
	"datasetVersion": "1",
	"adjustmentPolicy": "SplitAdjusted"
  },
  "research": {
	"horizons": [1, 2, 3, 5],
	"modelId": "constant-price-scaffold",
	"modelVersion": "a0",
	"modelConfiguration": {},
	"evaluationConfiguration": {},
	"randomSeed": 17,
	"dataAvailableByUtc": "2024-01-09T00:00:00Z"
  },
  "storage": {
	"directory": "../research-store"
  }
}
```

`providerAdjustmentDescription` is optional and is valid only when `adjustmentPolicy` is `ProviderDefined`; that policy requires a description. `randomSeed` and `dataAvailableByUtc` are optional. The cutoff timestamp must be UTC, end in `Z`, and use an ISO-8601 second timestamp with optional fractional seconds. When supplied, every CSV row must have a known availability timestamp at or before the cutoff; unavailable or unknown rows block the run. Without a cutoff the CLI preserves unknown availability but makes no claim of complete point-in-time/leakage protection.

The configuration is limited to 1 MiB and JSON nesting depth 32. The referenced CSV fixture is limited to 16 MiB. Credential-like properties (API keys, passwords, secrets, credentials, and access/refresh tokens) are rejected in model/evaluation settings. Paths, storage locations, execution IDs, timestamps, and runtime information are not added to the experiment specification fingerprint. The configured data cutoff is an ingestion/run admission rule; the selected snapshot content and actual research specification continue to use the existing A0.3 fingerprint schema.

## Execution flow

1. Load strict configuration and resolve paths relative to its file.
2. Load the local CSV fixture with the A0.2 loader and US equity trading calendar; blocking validator errors stop the run before an execution is created.
3. Enforce the optional known-availability cutoff, then compute the existing snapshot content fingerprint.
4. Construct the A0.3 experiment specification, fingerprint, reproducibility manifest, and `Created` execution record.
5. Persist `Created`, transition and persist `Running`, execute the existing constant-price research scaffold, and calculate target sessions using the configured trading calendar.
6. Publish the result artifact, then persist `Completed` with its reference. On scaffold/artifact failure, attempt to persist `Failed`; on cancellation, attempt `Canceled`. Failure to persist a terminal state is reported explicitly with the original error preserved.

The scaffold repeats the last adjusted close for each requested horizon. Its outputs are marked non-predictive and are not accuracy, forecast-quality, or financial-performance results. This workflow does not implement training, model fitting, walk-forward evaluation, metrics, or A1 leakage controls.

## Storage and failure behavior

The configured directory contains A0.3 execution records named `<execution-id>.json` and A0.4 result artifacts under `results/result-<execution-id>.json`. Each stored record and artifact read is limited to 64 MiB. These are separate files. The artifact is published before the completed record points to it; a failure between these operations can leave an orphan artifact. There is no transaction spanning the two files. A completed record referencing a missing, oversized, or corrupt result artifact remains intact; content export fails with an explicit artifact error rather than emitting incomplete output.

The existing JSON execution store provides same-process serialization and revision-checked lifecycle updates; cross-process concurrent writers are unsupported. Atomic file publication and crash durability depend on filesystem behavior. Export files are published through a temporary file in the output directory; an existing output is rejected unless `--overwrite` is specified. Output paths inside the execution store are rejected. Export does not edit execution records, manifests, specifications, or fingerprints.

## End-to-end sample

From the repository root:

```powershell
dotnet run --project Aetherion\src\Aetherion.Cli -- research run --config Aetherion\samples\a0.4-research.json
```

Copy the reported execution ID and specification fingerprint for follow-up commands. The sample fixture and configuration contain only a few synthetic rows; generated data is written to the ignored `Aetherion\research-store` directory.

```powershell
dotnet run --project Aetherion\src\Aetherion.Cli -- research inspect --execution <id> --store Aetherion\research-store
dotnet run --project Aetherion\src\Aetherion.Cli -- research list --specification <fingerprint> --store Aetherion\research-store
dotnet run --project Aetherion\src\Aetherion.Cli -- research export --execution <id> --store Aetherion\research-store --format json --output .\research-content.json
dotnet run --project Aetherion\src\Aetherion.Cli -- research export --execution <id> --store Aetherion\research-store --format csv --output .\research-content.csv
```

Use `--audit` with JSON export to produce the separate execution-audit format. Run the same experiment again to get a new execution ID; the specification and snapshot fingerprints and deterministic research-content exports remain the same for identical content/configuration.
