# A1 Historical Research Readiness

`HistoricalResearchReadinessAssessment` distinguishes data shape and declared metadata from independently verified historical evidence. Readiness is descriptive, not a judgment of forecast quality or trading utility.

## Status meanings

| Status | Meaning |
|---|---|
| `ImportRejected` | A fatal source/specification/row/calendar error occurred, or no usable observations remain. |
| `InsufficientProvenance` | Required source context or interpretable price-adjustment semantics are missing. |
| `ImportedWithWarnings` | Observations remain, but data-quality findings prevent an unqualified readiness result. |
| `RetrospectiveResearchReady` | Structurally acceptable observations, known price semantics, and complete source context support retrospective analysis. This does not establish historical availability. |
| `PointInTimeEvidenceUnverified` | Strict structure, price, availability-metadata, revision-metadata, calendar, and quality criteria are met, but historical claims are not independently authenticated. This status is the strongest A1.7.1 CSV import may emit. |
| `PointInTimeResearchReady` | Reserved for data whose historical availability and revision evidence are independently verified through a trusted mechanism. The A1.7.1 offline CSV importer never emits this status. |

Existing enum values remain unchanged; `PointInTimeEvidenceUnverified` is appended. Status selection prioritizes rejection, insufficient provenance, quality warnings, unverified point-in-time evidence, then retrospective readiness.

## Independent assessment properties

- `AvailabilityMetadataComplete`: every accepted observation has a syntactically valid UTC availability timestamp under `ExplicitPerObservation`. This is a completeness check, not an authenticity claim.
- `RevisionMetadataComplete`: accepted observations have revision IDs as required by the import metadata policy, or a dataset-level revision identifier is declared. This does not prove complete vintage history.
- `HistoricalEvidenceIndependentlyVerified`: availability, revision, and historical price/vintage claims are supported by an independent trusted mechanism. It is always `false` for the current CSV importer.
- `ForecastingCompatible`: the import has structurally usable, normalized adjusted-close values, complete declared source context, and complete availability metadata. It describes potential input compatibility only; it is not evidence verification and does not bypass A1.2's point-in-time eligibility checks.
- `RetrospectiveResearchCompatible`: structure, source context, and price-adjustment semantics support retrospective analysis. Unknown availability does not itself block retrospective compatibility.

The assessment also records structural validity, calendar coverage, adjustment semantics, adjusted-close completeness, counts, and deterministic reasons for the status and evidence limitations.

## Criteria and provenance limitations

Structural validity requires successful parsing/required-field checks, valid OHLC relationships, accepted duplicate and session handling, and at least one observation. Provenance completeness includes source identifier/retrieval time, declared market/time zone, instrument exchange/currency, and known price-adjustment semantics. Retrieval time is operational source context only; it is never substituted for observation availability.

For potential forecast input, normalized adjusted close and explicit availability metadata must be complete. Unknown availability remains null. For `PointInTimeEvidenceUnverified`, provider revision metadata and in-range calendar coverage must also be complete, with no blocking data-quality warnings. None of these declared fields can authenticate the source or historical knowledge state.

**Aetherion A1.7.1 validates declared historical-data metadata but does not independently authenticate provider publication times, adjustment vintages, or historical revisions.** Plausible timestamps and revision IDs in a CSV therefore cannot produce `PointInTimeResearchReady` or set `HistoricalEvidenceIndependentlyVerified` to true.

A verified point-in-time classification requires a future trusted evidence mechanism, such as provider-certified publication metadata, archived historical data vintages, or another independently defensible availability/revision source. No such mechanism is implemented in R1. The calculated US-equity calendar is also not a complete authoritative historical exchange schedule, and a single imported file cannot reconstruct superseded provider vintages or later-adjusted price histories.

A1.7.2 must not bypass `PointInTimeTrainingWindowBuilder`, existing forecast request validation, or A1.4 outcome as-of checks. It must preserve per-bar provenance and exclude observations whose availability is unknown or later than the origin cutoff. A1.7.1 runs no forecasts and makes no synthetic or real-market performance claim.

## Readiness artifact compatibility

The new readiness artifact uses schema identifier `aetherion.a1.historical-readiness.v2`, version 2. Existing v1 packages are still read: their checksums and v1 envelope are validated, then the stored assessment must exactly match a deterministic replay of the legacy v1 readiness rules. The reader returns the newly recomputed v2 assessment, never the old status as current evidence. Thus, a legacy `PointInTimeResearchReady` status based on metadata completeness is not exposed as independently verified. V1 source/specification/normalized/quality artifacts and research fingerprints remain unchanged. Unsupported schema versions and any checksum or replay mismatch are rejected explicitly; stored packages are not rewritten.