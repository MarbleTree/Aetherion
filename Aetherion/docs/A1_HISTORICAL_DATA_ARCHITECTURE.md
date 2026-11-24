# A1.7.1 Historical Market Data Architecture

**Status:** Implemented as an offline, provider-neutral CSV import and research-readiness layer. A1.7.2 consumes verified imports through a separate historical research adapter; see [`A1_HISTORICAL_RESEARCH_ARCHITECTURE.md`](A1_HISTORICAL_RESEARCH_ARCHITECTURE.md).

## Flow and boundaries

```text
local source.csv + versioned import config
  -> Aetherion.Application.HistoricalData workflow
  -> Aetherion.MarketData.Historical IHistoricalMarketDataImporter
  -> strict CSV parse, row validation, calendar checks, normalization, quality/readiness
  -> immutable historical-data/imports/<import-id> package
  -> inspect/list/export (verified normalized JSON only)
```

The importer reuses the existing domain `Instrument` and `MarketBar` validity rules, `ITradingCalendar`/`UsEquityTradingCalendar`, the shared quoted-record CSV parser used by A0 fixtures, and stable `MarketDataDiagnostic` values. It does not change A0's fixture schema or snapshot behavior. The original source bytes are stored unchanged; normalized rows retain source line numbers and distinguish provider-supplied adjusted close from an adjusted close whose semantics are accepted for research.

The local artifact store is an Application adapter, not a Domain contract. It writes a new package through a staging directory and refuses to replace an existing import ID. The manifest and normalized artifact name normalization algorithm `aetherion.a1.csv-importer.v1`; reads verify bounded file sizes and manifest checksums, reject unsupported algorithm/schema identities, rerun normalization from the stored source/specification, and require byte-identical normalized, quality, and readiness artifacts. Readiness reports use schema v2; a v1 readiness report is accepted only after checksum, envelope, and exact legacy-rule replay validation, and the reader returns the recomputed v2 assessment rather than the old status. A checksum detects accidental or partial changes; it is not a signature or source-authenticity proof.

TensorSpace remains outside ingestion and has no financial-market dependency. No A1.2 model or evaluation component is changed or invoked by import, inspection, listing, or export.

## Source versus normalized data

`source.csv` is the exact byte sequence read from disk, including any UTF-8 BOM and original line endings. Its lowercase SHA-256 is recorded in the manifest and import result. The importer accepts UTF-8 (optional BOM), invariant decimals, ISO `yyyy-MM-dd` dates, and UTC timestamps ending in `Z`. Source rows are not rewritten in place.

Normalized observations are sorted by session date and then source row number. Any source-order change is reported; every normalized row retains its original source row number. No missing session is filled, no observation is interpolated, and no corporate action or volume adjustment is calculated.

`ProviderAdjustedClose` is the numeric source-column value. `NormalizedAdjustedClose` is set only when a known declared price-adjustment policy makes that value usable. When policy is `Unknown`, the source value is retained for audit but normalized adjusted close remains null. Raw `Close` is never copied to normalized adjusted close unless the specification explicitly declares close/adjusted-close equivalence (only allowed for `Raw` policy when the optional adjusted-close column is absent).

## Availability and provenance

The import specification stores source identifier, optional source retrieval time, declared market/time zone, provider revision/methodology, and availability policy separately. `DataAvailableAtUtc` is per-observation historical availability, not download time. With `UnknownHistoricalAvailability`, no availability timestamp is created or copied from retrieval/import time; such rows remain unavailable to point-in-time selection. `ExplicitPerObservation` requires the configured column and a valid UTC timestamp on every accepted row. `DocumentedProviderPolicy` is reserved and rejected until a documented, versioned rule exists.

Explicit timestamps, provider revision IDs, and adjustment descriptions remain claims supplied by the file/configuration. Aetherion validates shape and policy consistency but cannot authenticate the provider, recover overwritten vintages, or prove that a supplied timestamp/revision matches what a historical strategy could actually have known.

`AvailabilityMetadataComplete` and `RevisionMetadataComplete` are metadata-shape/coverage properties only. The CSV importer always sets `HistoricalEvidenceIndependentlyVerified` to false. Even complete, plausible timestamps and revision IDs produce at most `PointInTimeEvidenceUnverified`, never `PointInTimeResearchReady`. `ForecastingCompatible` means that required normalized values and declared availability metadata could fit the forecasting input contract; it does not certify their historical truth. A trusted evidence mechanism (for example provider-certified publication records or archived point-in-time vintages) is future work.

## Research-content identity and artifacts

The separate fingerprint schema is `aetherion.a1.historical-import.v1`; it does not modify A0 snapshot or A1 research-spec fingerprints/vectors. It includes the source-byte SHA-256, normalization algorithm identity, and research-relevant normalization/configuration: dataset/instrument/source identifiers, source format/version, declared market/time zone, adjustment and volume policy/methodology, provider revision identifier, availability policy, calendar identifier/version/exceptional closures, missing/duplicate/invalid-row policies, configured optional columns, and explicit close-equivalence declaration. Changing the importer algorithm identity changes the research fingerprint.

Source filename, filesystem/config/output paths, source retrieval timestamp, package import timestamp, generated import ID, and package checksums are excluded from the research fingerprint. The source retrieval timestamp is recorded as provenance but is not treated as historical availability. Identical source bytes/configuration therefore have identical research fingerprints across repeated imports; changing source bytes or a normalization policy changes the fingerprint.

Each package contains `source.csv`, `specification.json`, `normalized.json`, `quality-report.json`, `readiness.json`, and `manifest.json`. The manifest checksums every data/artifact file. Package paths are under `<store>/historical-data/imports/<import-id>/`. This local JSON backend coordinates writers only within one process and relies on local filesystem directory-move behavior; it is not a cross-process lock, transactional database, or signed archive.

## A1.7.2 boundary

`HistoricalResearchDatasetAdapter` is the Application boundary that loads this immutable package, verifies its import ID/fingerprint/source checksum through the artifact reader, and constructs the A0 snapshot only when imported bars satisfy the existing contracts. It preserves `PriceAdjustmentPolicy`, provider revision/provenance, nullable per-row availability, and normalized adjusted-close semantics; it never replaces unknown availability with retrieval time or raw close with adjusted close. A1.8 R1 also preserves a null source retrieval time only when the A1.7.2 run is explicitly retrospective and the remaining admission checks pass; strict runs require a known retrieval time. Retrospective execution is a separately labeled path with no invented timestamps; see the A1.7.2 architecture document for its safeguards and limitations. The importer itself still never executes forecasts or changes A1.2 cutoff behavior.

## Limitations

- Initial input support is local CSV schema v1 and the existing calculated US-equity calendar v1.0; there is no provider client or network access.
- Calendar gap detection is bounded to the observed first-to-last accepted session because no expected coverage range is inferred. Leading/trailing omissions cannot be detected without a declared range.
- The current calendar is not an authoritative historical exchange schedule and does not model early closes.
- Historical adjusted-price vendor methodology and revision history may be incomplete or revised after session dates. Synthetic/declared availability metadata is not evidence of historical market-data authenticity.
- A dataset can be retrospective-research-ready while not being adjusted-close or point-in-time forecasting-compatible. Readiness is descriptive, not a performance or trading claim.
