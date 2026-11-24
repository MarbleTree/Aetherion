# A1.8 Real-Market Validation Reproduction Guide

**Current state: templates only; no authorized market data or A1.8 run is included.** Do not treat the repository fixtures as historical prices.

## 1. Obtain and preserve permitted data

Obtain a user-supplied brokerage/provider export or other dataset whose terms permit the intended local analysis. Do not use undocumented scraping or provide credentials. Prefer at least five years, and do not use less than three years for the planned initial comparison. Keep restricted raw files outside the repository, for example in a private local `authorized-data` directory.

The expected CSV columns are `Date,Open,High,Low,Close,AdjustedClose,Volume`; additional `DataAvailableAtUtc` and `ProviderRevisionId` columns may be included only when correctly configured. Values use UTF-8, ISO `yyyy-MM-dd` sessions, and invariant decimal notation. Do not convert or clean the provider file silently. Keep the exact original bytes.

Before import, record provider/source identifier, acquisition method/export workflow, UTC retrieval time, instrument identity and exchange, CSV header/column meanings, adjusted-close methodology, known corporate-action treatment, availability evidence/authentication status, redistribution/storage restrictions, and the original file's first and last session. Calculate its checksum in PowerShell:

```powershell
Get-FileHash .\authorized-data\<source-file>.csv -Algorithm SHA256
```

## 2. Import and review through A1.7.1

Copy `samples/a1.8/historical-import.template.json` to a private per-dataset config. Replace every `REPLACE_...` value and ensure `sourceFilename` exactly matches the source file basename. Declare an adjustment policy only when supported by provider documentation; the importer does not infer adjustment semantics. Unknown availability remains unknown. Ordinary downloaded history should use retrospective research later, not fabricated timestamps.

Import and inspect with the existing CLI (supply the same store path configured in the import file):

```powershell
aetherion a1 data import --config .\private\spy-import.json
aetherion a1 data inspect --import-id <import-id> --store <historical-store>
aetherion a1 data list --store <historical-store>
```

Review and record the immutable import ID/fingerprint, source SHA-256, first/last sessions, accepted/rejected rows, warning/error counts, missing sessions, duplicate/nontrading dates, invalid OHLC/adjusted-close findings, volume concerns, calendar compatibility, readiness, and every quality diagnostic. Do not proceed with unknown/unusable normalized adjusted close or silently repair warnings. Update the local provenance record from `samples/a1.8/dataset-provenance.template.json`.

## 3. Freeze the experiment before looking at results

Copy `samples/a1.8/historical-research.template.json` for each admitted instrument. Replace placeholders with the actual import ID, expected instrument, paths, and exact session dates. Select the last 252 available trading sessions as the holdout when history allows; choose and record exact endpoints based only on imported dates, before any model result is visible. Ensure sufficient pre-holdout training history (minimum 60 sessions) and end origins early enough that all target outcomes are present. Keep the provided three model versions/configurations and horizons `[1,2,3,4,5]`; do not tune the harmonic frequency.

Use a new research store or retain separate run IDs. Estimate row count as `origins × 3 × 5`; inspect artifact-size/resource bounds before running. If a fixed origin stride or chronological batching is necessary, decide it before execution and record the exact rule.

## 4. Execute and preserve outputs

```powershell
aetherion a1 historical run --config .\private\spy-research.json
aetherion a1 historical inspect --run <run-id> --store <research-store> --historical-data-store <historical-store>
aetherion a1 historical list --store <research-store> --historical-data-store <historical-store>
aetherion a1 historical export --run <run-id> --store <research-store> --historical-data-store <historical-store> --output .\private\spy-export.json
```

The reader re-verifies the referenced immutable import and research-report semantics. A missing or corrupt import fails closed. Record run ID, research fingerprint, import ID/fingerprint, mode, period, configuration, scoreable/model-failure counts, per-model/horizon metrics, matched-cohort size, and undefined reasons. Preserve results locally when redistribution rights do not permit committing derived exports.

For repeatability, rerun with identical research-relevant inputs. Compare research fingerprint, forecast ledger, evaluation ledger, and report content; allow run IDs/execution timestamps to differ. Do not require byte-identical complete exports if operational identifiers are included.

## 5. Interpret cautiously

Primary comparisons use the same-origin/same-target three-model matched cohort. Also report each model's own scoreable coverage. Relative MAE below 1 means lower MAE than naive only where defined; empty cohorts and zero denominators remain undefined. Report negative results and failures. Overlapping horizons are dependent, and this workflow does not establish significance, historically executable information sets, transaction-cost-adjusted returns, or profitability.

See the [validation plan](A1_8_REAL_MARKET_VALIDATION_PLAN.md) and [pending results](A1_8_REAL_MARKET_VALIDATION_RESULTS.md). The templates are not directly executable until all placeholders are replaced and the input import is reviewed.
