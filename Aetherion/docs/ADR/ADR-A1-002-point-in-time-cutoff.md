# ADR-A1-002 — Point-in-time forecast cutoff

**Status:** Accepted for the initial A1 policy.

## Context

A session date does not prove when an adjusted close, corporate action, or provider revision became knowable. Retrieval and snapshot creation times are not historical publication times. Leakage prevention therefore requires explicit point-in-time availability.

## Decision

Use the initial policy `OriginAdjustedCloseAvailableAtUtc`: issue the forecast at the actual, known UTC availability timestamp of the origin adjusted-close observation, inclusive. The model request requires this explicit timestamp, includes the origin observation, and admits only training observations whose known effective availability is no later than the cutoff. Bar-level provenance takes precedence over snapshot-level provenance under the existing A0 semantics. Do not infer publication time from session date, retrieval time, or an invented market-close timestamp. Unknown availability prevents a leakage-free claim and the observation is not eligible.

## Alternatives

- Assume all daily bars are available at a fixed clock time: rejected because historical providers/revisions may differ.
- Use retrieval or snapshot creation time: rejected because these are not historical availability.
- Permit arbitrary post-close look-ahead in the initial policy: deferred; the first policy uses the exact origin adjusted-close availability timestamp.

## Consequences

Cutoff semantics are explicit and testable, including UTC offset and equality to origin data availability. Corporate-action adjustments and revisions must have source-backed effective availability; otherwise the limitation is recorded and the experiment cannot claim complete point-in-time correctness. Preprocessing, frequency selection, tuning, and model selection use training/validation information available before each evaluated origin.

## Deferred questions

Define source-specific evidence and revision lineage for future providers. Determine whether a distinct explicitly versioned cutoff policy is needed for non-close issuance times or other instruments. Do not loosen A0 availability behavior to satisfy A1.
