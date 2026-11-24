# A1.8 SPY Reproducibility Report

**Status: A1.8.1 import package replay-verified; retrospective SPY experiment completed and repeated.** Source retrieval time and historical availability remain unknown, so results are not point-in-time verified. A1.8.2 removes the CSV from the current Git tree because data-use permissions remain unconfirmed. Reproduction now requires the authorized local CSV at the configured external path; no data is downloaded or regenerated.

## Source evidence

- Required local input: `../Aetherion-A1.8-local-data/SPY/SPY_Aetherion_A1_8.csv` relative to the repository root, or another explicitly configured external path. The file is not tracked by Git.
- User provenance: `samples/a1.8/SPY_Aetherion_A1_8_PROVENANCE.md`.
- Provider/source described by provenance: Yahoo Finance chart-response JSON, converted by aligning `indicators.quote[0]` fields and `indicators.adjclose[0].adjclose` by array index.
- Expected CSV SHA-256: `ac71a1924d75a63ec97ec8cabd3582b249c480699cfc8a7a31e6c7a6b567efc6` (matches supplied provenance; exact reproduction requires this input checksum).
- Original JSON SHA-256 stated in provenance: `e3b067ba999dbbcedbccdeff240ce7eac6fb324480321888c3c8f131ebcb74b1`. The original `SPY.json` is not present; its hash and conversion cannot be independently replayed here.
- Data interval / range / count: daily, 2024-11-25..2026-11-23, 500 rows (approximately two years; below the preferred three-year minimum).
- Retrieval time: absent in source provenance. Import time is operational metadata and is not substituted for source retrieval.
- Historical availability/revision evidence: absent. No availability timestamp or revision identifier was added.
- Terms: source provenance requires checking Yahoo's data terms before redistribution. No raw or derived market data should be shared until permissions are confirmed.

## Import configuration as executed

The A1.7.1 importer was run offline against the supplied CSV with these research-relevant declarations:

| Field | Declared value |
|---|---|
| `instrument.instrumentId` / symbol | `US:NYSEARCA:SPY` / `SPY` |
| Exchange / currency / asset type | `NYSEARCA` / `USD` / `Etf` |
| `sourceIdentifier` | `Yahoo Finance chart response (user-provided; provenance document)` |
| Calendar | `us-equity/1.0`; exceptional closure `2025-01-09` |
| `priceAdjustmentPolicy` | `ProviderDefined` |
| `providerAdjustmentMethodology` | The Yahoo `indicators.adjclose[0].adjclose` field was used as supplied; exact corporate-action methodology/revision lineage not documented in supplied provenance and not independently verified. |
| `volumeAdjustmentPolicy` | `Unknown` |
| `sourceRetrievedAtUtc` | `null` |
| `availabilityPolicy` | `UnknownHistoricalAvailability` |
| CSV optional columns | `AdjustedClose` enabled; availability and provider-revision columns disabled |
| Missing-session policy | `Warn`; no row repaired or interpolated |

`ProviderDefined` is used only to preserve the provider-supplied field as normalized adjusted close. It is not a claim about a specific split/dividend rule, historical adjustment vintage, or provider revision method. Unknown source retrieval and per-observation availability remain null; neither import time nor file metadata was substituted.

## Verified import identity

- Import ID: `import-0d7d1382b85a42b7a9c90bb1a82674fe`
- Historical research fingerprint: `aetherion.a1.historical-import.v1:fe9d0b864f54a634491b3790ca1cc388685e04790335c84d5b6b2bf8a62f3192`
- Source SHA-256: `ac71a1924d75a63ec97ec8cabd3582b249c480699cfc8a7a31e6c7a6b567efc6`
- Normalization algorithm: `aetherion.a1.csv-importer.v1`
- Import package: stored outside the Git checkout in the sibling `Aetherion-A1.8-local-data` directory; its manifest/source and normalization were read through the existing `HistoricalDatasetArtifactStore` verification path.
- Import timestamp: `2026-11-24T21:03:37.6710930Z` (time the Aetherion package was imported; **not** the Yahoo retrieval timestamp).

## Reproduction of the importer validation

The file contains the exact required header `Date,Open,High,Low,Close,AdjustedClose,Volume`. Independent local checks found 500 rows, no duplicate dates, no nonpositive adjusted-close values, and no basic OHLC relationship violations. The importer reported:

- 500 accepted; 0 rejected.
- 0 duplicate sessions, nontrading dates, invalid prices, invalid OHLC, invalid volume, or missing adjusted-close values.
- The 2025-01-09 US equity-market closure is registered as an exceptional calendar closure; no missing sessions remain and no interpolation/fill was performed.
- 500 unknown-availability warnings, 0 errors.
- Readiness `InsufficientProvenance`; `RetrospectiveResearchCompatible=false`; `ForecastingCompatible=false`; independent historical evidence verification false.

During A1.8.1, the supplied CSV was imported using the A1.7.1 workflow and its immutable import was successfully read, verifying checksums plus normalization replay. In A1.8.2, `samples/a1.8/SPY_Aetherion_A1_8_IMPORT.json` is configured to read from the external local-data example path; reproduce only after placing the authorized file there (or changing `sourceCsvPath`) and confirming the expected checksum. If it is absent, follow the explicit missing-input preflight in the [reproduction guide](A1_8_REPRODUCTION_GUIDE.md); do not download or reconstruct it. The storage root is a sibling directory outside the Git checkout. Its research fingerprint is deterministic for the supplied source/configuration. The Aetherion-import timestamp is operational and is not a substitute source-retrieval claim.

## Research reproducibility status

The final retrospective configuration fixed the last 252 observations as evaluation targets (2025-11-21..2026-11-23), daily origins 2025-11-14..2026-11-16, expanding training with minimum 60 observations, `AllowGapsWithoutImputation`, naive/drift/harmonic version 1.0, fixed frequency 0.05, and horizons 1–5. It accepted the 500 unknown-availability warnings. The predeclared run comprised 252 origins, 3,780 forecast and evaluation rows, and 252 harmonic calls. **Execution-order deviation:** the separate date-sequence preflight verifying outcome availability and matched-cohort counts was performed after both reported runs, not before the first. The configuration and boundaries had been frozen before forecasting and were not changed after results; the later check confirms the reported counts but does not satisfy the requested pre-run verification order.

The first run ID is `run-f7ce4c91e0f847958a5bd6bcbb8724fb`; repeat run ID is `run-59bce7d79a7a4249bf5732bc4e64aa45`. Both have research fingerprint `aetherion.a1.historical-research.v1:fd60e1a61d9af3f9ff6f010e84d135142ccb71b41a0028427d5c1161458f2128`. All three models completed all 252 attempts per horizon; there were 0 missing outcomes and 0 forecast failures. Matched-cohort sizes at horizons 1–5 were 248, 249, 250, 251, and 252. Harmonic relative MAE versus naive was 3.4035, 2.3786, 2.1007, 1.8952, and 1.7210; see the [results report](A1_8_REAL_MARKET_VALIDATION_RESULTS.md) for all metrics.

Exact SHA-256 comparisons were identical across runs for `specification.json` (`D93AE575299F262CF14D9D079CC4EC35AAAC6A559E1BBF28323E90C7F7234856`), `forecast-ledger.json` (`9EDC7447773C14F42941FA64D5A9F467193BEBC97740ED6850618C33B3A34A11`), `evaluation-ledger.json` (`468BFA30D8ED6232F826F8BAEBC216C9F6A9472455DB8403350FE73A42589B2D`), and `report.json` (`E479E416A8BB6217B94F9016D63DAA9E084EBA278E8067F72EF608F798E77348`). Operational IDs/timestamps differ as expected. The full export remains outside Git.

### Retrospective null-retrieval refinement

The importer readiness remains honestly `InsufficientProvenance`; it is not relabeled compatible or verified. The narrowly scoped adapter permits null retrieval time only for retrospective mode when that is the sole missing provenance field and structural, adjustment, and source identity checks pass. Provenance remains null in the snapshot, version-1 specification/report, inspection, export, and artifact replay. Snapshot creation uses the actual package import time as a separate operational timestamp. Strict mode still rejects unknown availability and missing retrieval time. No source retrieval or row-availability timestamp was fabricated.

See the [A1.8 results report](A1_8_REAL_MARKET_VALIDATION_RESULTS.md), [plan](A1_8_REAL_MARKET_VALIDATION_PLAN.md), and [reproduction guide](A1_8_REPRODUCTION_GUIDE.md).

## Repository handling and history limitation

The CSV is absent from the current Git tree and its exact path is ignored. The source file is preserved only in local external storage; the original Yahoo JSON and full research export remain uncommitted. Removing a file from the current tree does not erase it from prior Git commits. Repository history was not rewritten, so the CSV may still be retrievable from earlier history. No force-push or history rewrite was performed.
