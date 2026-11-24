# A1.8 Real-Market Validation Reproduction Guide

**Current state: the supplied SPY CSV has been imported and evaluated in retrospective mode.** The source retrieval time and historical availability remain unknown; this is not point-in-time-verified research. See the [results report](A1_8_REAL_MARKET_VALIDATION_RESULTS.md) and [reproducibility report](A1_8_REPRODUCIBILITY_REPORT.md).

## 1. Obtain and preserve permitted data

Market-data files are not tracked in this repository. To reproduce the recorded SPY import, obtain the exact authorized CSV independently and place it outside the checkout, for example at `../Aetherion-A1.8-local-data/SPY/SPY_Aetherion_A1_8.csv` relative to the repository root. The expected SHA-256 is `ac71a1924d75a63ec97ec8cabd3582b249c480699cfc8a7a31e6c7a6b567efc6` (also recorded in `samples/a1.8/SPY_Aetherion_A1_8_DATASET_RECORD.json`). This is the checksum of the supplied CSV, not proof that its source permissions are authorized. Do not use undocumented scraping, automatic downloads, or credentials. Keep the CSV, original source, import store, and full research export outside Git.

The recorded file is a roughly two-year Yahoo Finance chart-response conversion (2024-11-25..2026-11-23), below the preferred three-year minimum. Its provenance is [`SPY_Aetherion_A1_8_PROVENANCE.md`](../samples/a1.8/SPY_Aetherion_A1_8_PROVENANCE.md). The original `SPY.json` is unavailable; its reported hash and the conversion cannot be independently replayed. Retrieval time and historical availability are unknown, and the CSV's source terms remain unconfirmed. Do not claim point-in-time verification or assert unverified adjustment semantics.

The import config's `sourceCsvPath` is explicitly set to the external example path above, resolved relative to the config file. Change that one value to the exact authorized local file path as needed; an absolute path is also accepted. Before importing, fail fast if the configured file is absent or not the recorded input:

```powershell
$csvPath = Resolve-Path '..\Aetherion-A1.8-local-data\SPY\SPY_Aetherion_A1_8.csv' -ErrorAction SilentlyContinue
if (-not $csvPath) { throw 'Required authorized SPY CSV is missing; place it outside the repository and update sourceCsvPath in SPY_Aetherion_A1_8_IMPORT.json.' }
$actualHash = (Get-FileHash -LiteralPath $csvPath.Path -Algorithm SHA256).Hash.ToLowerInvariant()
$expectedHash = 'ac71a1924d75a63ec97ec8cabd3582b249c480699cfc8a7a31e6c7a6b567efc6'
if ($actualHash -ne $expectedHash) { throw "SPY CSV checksum mismatch: expected $expectedHash, got $actualHash. This is not the recorded dataset." }
```

If the exact CSV is unavailable, do not download or reconstruct it. Supply another authorized CSV through an edited `sourceCsvPath` and corresponding instrument/provenance configuration; treat it as a different dataset and do not claim exact reproduction of the recorded SPY experiment.

The expected CSV columns are `Date,Open,High,Low,Close,AdjustedClose,Volume`; additional `DataAvailableAtUtc` and `ProviderRevisionId` columns may be included only when correctly configured. Values use UTF-8, ISO `yyyy-MM-dd` sessions, and invariant decimal notation. Do not convert or clean the provider file silently. Keep the exact original bytes.

Before import, record provider/source identifier, acquisition method/export workflow, instrument identity and exchange, CSV header/column meanings, adjusted-close methodology, known corporate-action treatment, availability evidence/authentication status, redistribution/storage restrictions, and the original file's first and last session. Here, source retrieval time and exact adjustment methodology are unknown; preserve both as unknown and do not infer them from file timestamps or import time. Calculate the source checksum in PowerShell:

```powershell
Get-FileHash .\authorized-data\<source-file>.csv -Algorithm SHA256
```

## 2. Import and review through A1.7.1

For this dataset, the exact importer config is [`samples/a1.8/SPY_Aetherion_A1_8_IMPORT.json`](../samples/a1.8/SPY_Aetherion_A1_8_IMPORT.json); it uses `AssetType.Etf`, `NYSEARCA`, `ProviderDefined` only to retain the supplied Yahoo adjusted-close field with the unknown-methodology caveat, `sourceRetrievedAtUtc: null`, `UnknownHistoricalAvailability`, and exceptional closure `2025-01-09`. The configured source CSV and store paths resolve outside the Git checkout. For another instrument, copy `samples/a1.8/historical-import.template.json` and replace every placeholder, including `sourceCsvPath`. Declare an adjustment policy only when the source provides a defensible field interpretation; the importer does not infer adjustment semantics. Unknown availability remains unknown. Do not fabricate timestamps.

This SPY CSV was imported with `PriceAdjustmentPolicy=ProviderDefined` solely to map the provider-supplied Yahoo `indicators.adjclose[0].adjclose` field; the policy description records that exact methodology and corporate-action/revision lineage are undocumented and unverified. This does not claim a specific split/dividend adjustment rule. Availability and source retrieval remain unknown; no timestamps were added. The importer accepted 500 rows, rejected 0, and produced source SHA-256 `ac71a1924d75a63ec97ec8cabd3582b249c480699cfc8a7a31e6c7a6b567efc6` and import fingerprint `aetherion.a1.historical-import.v1:fe9d0b864f54a634491b3790ca1cc388685e04790335c84d5b6b2bf8a62f3192`.

Import/inspect with the existing CLI (the validated package is stored outside Git under local application data):

```powershell
dotnet run --project .\src\Aetherion.Cli\Aetherion.Cli.csproj -- a1 data import --config .\samples\a1.8\SPY_Aetherion_A1_8_IMPORT.json
dotnet run --project .\src\Aetherion.Cli\Aetherion.Cli.csproj -- a1 data inspect --import-id <import-id> --store <historical-store>
dotnet run --project .\src\Aetherion.Cli\Aetherion.Cli.csproj -- a1 data list --store <historical-store>
```

Review and record the immutable import ID/fingerprint, source SHA-256, first/last sessions, accepted/rejected rows, warning/error counts, missing sessions, duplicate/nontrading dates, invalid OHLC/adjusted-close findings, volume concerns, calendar compatibility, readiness, and every quality diagnostic. Do not proceed with unknown/unusable normalized adjusted close or silently repair warnings. Update the local provenance record from `samples/a1.8/dataset-provenance.template.json`.

Importer diagnostics for the final import: 500 accepted; 0 rejected, duplicate, nontrading, invalid-price, invalid-OHLC, invalid-volume, missing-adjusted-close, or missing-session rows; 500 unknown-availability warnings; 0 errors. The identified 2025-01-09 exceptional closure is registered using the existing calendar mechanism, so it is not reported as a missing session. No interpolation or repair occurred. Readiness remains `InsufficientProvenance` and its general `RetrospectiveResearchCompatible` flag remains false because source retrieval time is unknown; the explicit retrospective A1.8 R1 admission path preserves this status and does not change strict readiness. The importer fails if its configured CSV path cannot be opened; the preflight above provides an earlier, explicit missing-file error.

## 3. Retrospective admission and strict safeguards

The A1.8 R1 change permits null `SourceRetrievedAtUtc` only through explicitly retrospective admission when it is the sole missing provenance field and the dataset otherwise passes structural, adjustment, and source-identity checks. Null is retained in market-data provenance, the specification, report, import replay, inspection, and export. The actual package `ImportedAtUtc` is used only as snapshot creation time and is never represented as source retrieval. Strict mode still rejects unknown per-observation availability and null source retrieval time. This admission exception does not make the importer readiness status point-in-time ready. Do not replace unknown retrieval with import time, file modification time, or invented per-row availability.

The SPY experiment is complete using the approved retrospective-null path. For additional datasets, preserve unknown retrieval and availability provenance, confirm source terms, and do not claim point-in-time validity without independently supported evidence.

The final holdout and resource estimate are frozen in [`SPY_Aetherion_A1_8_RESEARCH.json`](../samples/a1.8/SPY_Aetherion_A1_8_RESEARCH.json): evaluation 2025-11-21..2026-11-23, origins 2025-11-14..2026-11-16, 252 origins, 3,780 model/horizon rows, and 252 harmonic calls. The primary and repeat runs completed; see the result and reproducibility reports for metrics, run IDs, and compared artifacts.

## 4. Freeze the experiment before looking at results

Copy `samples/a1.8/historical-research.template.json` for each admitted instrument. Replace placeholders with the actual import ID, expected instrument, paths, and exact session dates. Select the last 252 available trading sessions as the holdout when history allows; choose and record exact endpoints based only on imported dates, before any model result is visible. Ensure sufficient pre-holdout training history (minimum 60 sessions) and end origins early enough that all target outcomes are present. Keep the provided three model versions/configurations and horizons `[1,2,3,4,5]`; do not tune the harmonic frequency.

Use a new research store or retain separate run IDs. Estimate row count as `origins × 3 × 5`; inspect artifact-size/resource bounds before running. If a fixed origin stride or chronological batching is necessary, decide it before execution and record the exact rule.

## 5. Execute and preserve outputs

```powershell
dotnet run --project .\src\Aetherion.Cli\Aetherion.Cli.csproj -- a1 historical run --config .\samples\a1.8\SPY_Aetherion_A1_8_RESEARCH.json
dotnet run --project .\src\Aetherion.Cli\Aetherion.Cli.csproj -- a1 historical inspect --run <run-id> --store <research-store> --historical-data-store <historical-store>
dotnet run --project .\src\Aetherion.Cli\Aetherion.Cli.csproj -- a1 historical list --store <research-store> --historical-data-store <historical-store>
dotnet run --project .\src\Aetherion.Cli\Aetherion.Cli.csproj -- a1 historical export --run <run-id> --store <research-store> --historical-data-store <historical-store> --output .\private\spy-export.json
```

The reader re-verifies the referenced immutable import and research-report semantics. A missing or corrupt import fails closed. The historical research config uses the local store paths under `Aetherion-A1.8-local-data`; edit those fields if your local layout differs. Record run ID, research fingerprint, import ID/fingerprint, mode, period, configuration, scoreable/model-failure counts, per-model/horizon metrics, matched-cohort size, and undefined reasons. Preserve results locally when redistribution rights do not permit committing derived exports.

For repeatability, rerun with identical research-relevant inputs. Compare research fingerprint, forecast ledger, evaluation ledger, and report content; allow run IDs/execution timestamps to differ. Do not require byte-identical complete exports if operational identifiers are included.

## 6. Interpret cautiously

Primary comparisons use the same-origin/same-target three-model matched cohort. Also report each model's own scoreable coverage. Relative MAE below 1 means lower MAE than naive only where defined; empty cohorts and zero denominators remain undefined. Report negative results and failures. Overlapping horizons are dependent, and this workflow does not establish significance, historically executable information sets, transaction-cost-adjusted returns, or profitability.

See the [validation results](A1_8_REAL_MARKET_VALIDATION_RESULTS.md) for measured outcomes and the reproducibility report for run identities and checksum comparisons. Templates require updated placeholders and import identity for other datasets.

The A1.8.2 cleanup removes the CSV from the current Git tree and ignores only that exact SPY path. This does not erase the file from earlier commits; Git history was not rewritten. No original Yahoo JSON or full research export is committed.
