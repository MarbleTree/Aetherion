# A2.1.2.1b — Experiment Contracts and Common-Cohort Preflight

**Status:** Implemented pending source/contract review and milestone acceptance. This document describes deterministic preflight only. No signal transformation, descriptive measurement, result aggregation, experiment persistence, forecasting or visualization is performed.

## Scope and ownership

A2.1.2.1b prepares an outcome-independent, reproducible candidate cohort for a later numerical-execution stage. It defines immutable versioned experiment/source/schedule/resource contracts, resolves the existing verified historical import, checks candidate/configuration eligibility through the accepted A2.1.0 preparation path, verifies common fitting support and produces stable identities.

- `Aetherion.Research` owns specification, fixed configuration matrix, eligibility/cohort records and deterministic identities.
- `Aetherion.Application.Research` owns verified-import resolution, calendar enumeration, preparation reuse, eligibility preflight, support comparison, cancellation and result publication.
- `Aetherion.Analysis` retains the accepted observation-domain and transformation contracts. This preflight does not execute transformations or descriptive metrics.
- TensorSpace remains an unchanged numerical dependency.

The application workflow loads one immutable verified import, checks specification/source consistency and calls the existing admission path once. It then prepares each candidate/configuration against the admitted dataset using the exact requested rolling window and warm-up. It does not introduce another CSV importer or bypass artifact-store integrity checks. The existing full-import admission limitation remains: a malformed record anywhere in the import can invalidate source admission even if it is outside an earlier candidate's numerical input; this is separate from numerical look-ahead.

## Fixed controlled specification

| Experiment | Transformation | Fit | Exact warm-up |
|---|---|---:|---:|
| E01 | Identity | 126 eligible observations | 0 |
| E02 | Trailing SMA-2 | 126 eligible observations | 1 |
| E03 | Trailing SMA-3 | 126 eligible observations | 2 |
| E04 | Trailing SMA-5 | 126 eligible observations | 4 |

Warm-up requirements come from the accepted immutable transformation configuration API. The specification rejects caller-supplied missing, duplicate, reordered, contradictory or alternate matrix definitions. The 126-count is an experimental control, not a product default or optimized parameter. Expanding history and alternative fit counts are unsupported.

The versioned specification records verified source/import identity and checksum, instrument, normalized adjusted-close price basis, currency, adjustment/revision/availability evidence, admission and cutoff policy, calendar/version/exceptional closures, missing-session and quality admission, inclusive date range/stride, metric IDs and versions, numeric settings and limits, common-cohort policy, deterministic-result policy, and exact TensorSpace T5 baseline reference. Store paths, random run identifiers, timestamps of execution, hostnames and diagnostics/presentation text are excluded from scientific identity.

Declared resource ceilings participate in specification identity. A request may choose a lower effective preflight resource policy; the effective policy is recorded separately in the cohort identity. Thus identical scientific specifications can have distinct preflight identities when the caller uses different effective materialization limits.

## Candidate schedule and admission

Candidate dates are enumerated in ascending order from the inclusive start through inclusive end. The stride counts scheduled sessions, not imported or eligible observations. Its anchor is the first scheduled trading session on or after the start date. Weekends, built-in holidays, declared exceptional closures, and the calendar identifier/version are honored. A scheduled candidate without a matching source observation remains in the schedule and is excluded explicitly; it is never moved to a later observation. No last-five holdout is reserved.

Strict point-in-time admission takes the exact UTC `DataAvailableAtUtc` evidence of the candidate origin as its cutoff. Missing or non-UTC origin evidence excludes that candidate; no machine-local time, current time or synthetic market-close timestamp is substituted. Fitting and warm-up observations unavailable at the exact cutoff are not admitted. Retrospective admission preserves the accepted null-cutoff convention and provenance limitations.

All four configurations receive independent preparation results. The fixed rolling fit must contain exactly 126 eligible observations and the configuration's exact warm-up. Eligibility remains per-configuration: for example, 128 eligible context observations can admit Identity, SMA-2 and SMA-3 while excluding SMA-5 for insufficient warm-up. Missing-session rejection or compression is evaluated against each exact preparation context; a longer warm-up failure must not invalidate a shorter configuration.

For configurations eligible at the same origin, preflight verifies ordered decimal fitting values, coordinates, dates, source-row identities, availability/revision evidence, import/source identity, instrument/currency/price basis, cutoff/admission mode and prospective targets. Only warm-up context may differ. No repair by reindexing, dropping, interpolating or intersecting divergent fitting windows is allowed. A source/support mismatch produces an explicit common-cohort exclusion.

Common-cohort membership requires all four configuration records to be individually eligible and to share identical fitting support. The cohort preserves every scheduled candidate, per-configuration eligibility, stable exclusion reason, bounded diagnostic codes, common membership and provenance. An empty common cohort is a valid completed preflight, not a successful numerical experiment. A canceled or otherwise incomplete workflow cannot publish a completed cohort.

## Bounded materialization and retention

Hard version-1 ceilings are:

| Resource | Maximum |
|---|---:|
| Candidate origins | 2,000 |
| Configurations per candidate | 4 |
| Configuration preflight records | 8,000 |
| Exceptional closure entries | 1,024 |
| Scheduled sessions enumerated | 25,000 |
| Calendar-date traversal | 36,600 days |
| Combined fitting and warm-up observations per preparation | 100,000 |

The caller's effective limits may only lower these ceilings. Input collections are consumed incrementally with bounded builders. Candidate and configuration counts use sufficiently wide arithmetic. An over-limit request fails explicitly; schedules and exclusion records are not silently truncated. These are Aetherion orchestration limits and do not claim a cumulative TensorSpace NumericBudget.

The schedule materializes at most 2,000 candidate dates and the result at most 8,000 compact configuration records. Prepared series are transient. For a candidate with available support, the final record retains one immutable 126-value decimal fitting snapshot, its coordinate/source mappings and prospective target mappings; it does not retain four copies for E01–E04. Per-configuration exact warm-up evidence is represented by its deterministic warm-up support identity. Diagnostic code lists are bounded. Artifact byte-size and execution-wide resource budgets remain deferred.

## Failure and cancellation behavior

Specification/resource validation occurs before candidate enumeration. Fatal source corruption/unavailability, source/admission incompatibility and unsupported calendars remain experiment-level failures rather than being disguised as large sets of candidate exclusions. Ordinary missing/invalid origins, insufficient history/warm-up and policy-rejected gaps remain explicit candidate/configuration exclusions. Resource-limit rejection, fitting-support mismatch and cancellation remain distinct. Unexpected infrastructure errors are not converted into successful cohorts.

The application cancellation token is checked before source resolution, around source admission, during bounded calendar enumeration, between origins/configurations, during support comparison and identity calculation, during result materialization, and immediately before publication. Observed cancellation propagates; no partial cohort is returned. The preflight does not create execution-success/failure records.

## Deterministic identity contracts

The implementation uses SHA-256 over invariant, ordered `a2-json-v1` canonical representations, with schema identifiers and versions:

1. **Specification identity** includes source content fingerprint/checksum, financial controls, admission/calendar/schedule, matrix, metrics, semantic numeric settings, declared resource policy and numerical dependency baseline. It excludes filesystem paths, run IDs and operational timing.
2. **Fitting-support identity** includes full import/source identity, origin, admission/cutoff and the ordered original fitting values, dates, source coordinates/rows, availability/revision evidence and prospective target mapping. It never includes transformed values.
3. **Warm-up support identity** binds exact warm-up source evidence to its fitting-support identity.
4. **Cohort identity** includes schema, specification identity, effective preflight resource limits, ordered candidates/configuration states, stable exclusion codes, common-cohort membership and support identities. Numerical outcomes are excluded.

The complete source fingerprint is deliberately retained in source-dependent identities. A valid future-price or future-availability mutation can leave an origin's eligible input and cohort membership unchanged while changing the full-import fingerprint and consequently its specification, support and cohort identities.

Independent canonical-vector calculation exposed missing separators in specification and cohort JSON construction; these encoders now produce valid canonical JSON fields. Frozen test vectors are:

- Specification: `aetherion.a2.descriptive-experiment-specification.v1:86f7688dfa582f01d8cece50fd921734b4e0c8e5a80fcef1913085a76bea93cc`
- Cohort: `aetherion.a2.descriptive-preflight-cohort.v1:56e52d50bb133aba238f2b0c0c814ecfedbe9d51056f2054b582c81bab17d680`

These vectors are independently calculated from explicitly ordered canonical fields and are checked by fixed unit tests. The canonicalization is intentionally narrow; no general-purpose canonical JSON framework or persistent artifact serializer is introduced.

## A2.1.2.1a R1 follow-ups carried in this implementation

- A singleton net-change result is mathematically undefined with expected count/support of one and realized metric count/support of zero; numerical value is null and the existing insufficient-samples reason is retained.
- Descriptive result constructors validate available scalar/series support against realized values, preserve expected and realized support separately, forbid values on non-available metrics, and reject operation success/failure states with contradictory partial numerical results. Computed intermediate differences remain representable as counts/support without publishing their values if a later operation fails.
- The verified-import append-invariance integration test checks prior first- and second-difference values at matched original endpoint coordinates. Whole-series summaries may change when the summarized input grows.

## Verification boundaries and deferred work

Preflight validation covers the fixed matrix and resource ceilings, schedule boundaries/stride/holidays/closures/empty ranges, missing scheduled observations, candidate eligibility progression from 125 through 130 observations, strict delayed fitting/warm-up evidence, retrospective unknown availability, gap policies, quality admission, source mismatch, future-data invariance, support identity and deterministic repeated results. Focused tests also exercise cancellation and independent identity vectors.

Still deferred: numerical transformation and descriptive-operation execution over the cohort, per-origin execution results, comparison/matched metric logic, cross-origin aggregation, artifact serialization/persistence, CLI, visualization, forecasting, statistical inference and real-market experiments. Source/data authorization and architectural review are required before any numerical experiment is run.
