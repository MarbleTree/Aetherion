# A1 Historical Research Readiness

`HistoricalResearchReadinessAssessment` separates import validity, retrospective suitability, and point-in-time evidence. Status is an explanation of what this importer can establish, not a judgment of forecast quality or trading utility.

## Status meanings

| Status | Meaning |
|---|---|
| `ImportRejected` | A fatal source/specification/row/calendar error occurred, or no usable observations remain. No research use is recommended. |
| `InsufficientProvenance` | Data may parse, but required provenance context (source identity/retrieval, declared market/time zone/currency, or interpretable adjustment semantics) is incomplete. |
| `ImportedWithWarnings` | At least some records were imported, but data-quality warnings, exclusions, or gaps prevent an unqualified readiness result. |
| `RetrospectiveResearchReady` | Structurally acceptable historical observations with known price semantics and source context can support retrospective analysis. This does not assert that values were available at each historical origin, and raw-only datasets can qualify. |
| `PointInTimeResearchReady` | Strict criteria below are all met. This indicates declared evidence and data semantics pass local checks; it does not authenticate historical truth. |

Status selection is conservative: rejection takes priority, then insufficient provenance, then warnings/quality gaps, then point-in-time readiness, then retrospective readiness. The assessment also records `RetrospectiveResearchCompatible`, `ForecastingCompatible`, `HistoricalAvailabilityVerified`, `ProviderRevisionCoverageComplete`, adjusted-close completeness, counts, and deterministic reasons explaining both successful criteria and blockers.

## Criteria

- **Structural validity:** successful parse, required fields and numeric checks, valid OHLC relationships, accepted duplicate/nontrading handling, and at least one accepted observation. Any fatal error rejects the import.
- **Provenance completeness:** source identifier, source retrieval timestamp, declared market and time zone, instrument currency, and known price-adjustment semantics. Retrieval time is provenance only; it is not historical availability.
- **Retrospective compatibility:** structural validity plus known adjustment semantics and complete provenance. Unknown/late availability does not automatically prevent retrospective use, but is a prominent limitation. Raw OHLCV may be useful for non-adjusted retrospective analyses while remaining forecast-incompatible.
- **Forecasting compatibility:** usable normalized adjusted close for every accepted observation, explicit per-observation availability, and complete provenance. This is only an input-shape/semantics assessment; conversion to an A0 snapshot and acceptance by the existing A1.2 walk-forward contracts must still be validated without weakening their cutoff rules.
- **Point-in-time readiness:** forecasting compatibility plus per-row explicit availability, known adjustment semantics, provider revision coverage (every row has a revision ID or a dataset-level provider revision identifier is declared), continuous calendar coverage between observed bounds, and no data-quality warnings/errors. A timestamp's presence cannot establish that the provider actually made the value available then or that prior revisions are preserved.

`DocumentedProviderPolicy` is not implemented in v1; the importer rejects it rather than guessing a timestamp rule. Unknown availability remains null and excluded by existing A1.2 selection.

## Interpretation and caveats

A historical data download's retrieval date says when the file was obtained, not what an investor could have known at a past origin. Adjusted prices may incorporate later dividends, splits, corrections, or vendor methodology. A source may be revised, and one import is not a complete point-in-time vintage store. Declared source, revision, methodology, timezone, and availability are auditable claims, not independently verified facts.

A1.7.2 must not bypass `PointInTimeTrainingWindowBuilder`, the existing forecast request validation, or A1.4 outcome as-of checks. It must carry each accepted bar's provenance/availability and keep unknown values ineligible. A1.7.1 performs no forecasts and makes no synthetic or real-market performance claim.
