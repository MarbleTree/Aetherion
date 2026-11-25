# Aetherion A2.1.0 — Observation-Domain Foundation

**Status:** Accepted foundation; no smoothing, spectral, curve-fitting, or forecasting algorithm is introduced here. The accepted A2.0 design baseline is `713fdf9dda7a862720c4529231228100a315a700`. A2.1.1 R1 is accepted at `6cabab044c8869839e672472f46ee6f7a64ebf12`; A2.1.2.0 is a separate proposed design-only milestone.

## Objective and ownership

A2.1.0 supplies the minimal immutable, separately versioned financial-observation preparation contract needed by later A2 analysis. Financial admission, source/date mapping, observation-count windows, calendar targets, and provenance remain in Aetherion. Generic sampled numerical values are passed to TensorSpace through its existing `SampledSeries` API at an explicit decimal-to-double boundary. No financial metadata or new algorithms are added to TensorSpace.

The implementation is split across:

- `Aetherion.Analysis.Contracts`: immutable observation series, mappings, metadata, diagnostics, targets, policies, and resource limit.
- `Aetherion.Analysis.TensorSpace`: explicit conversion from prepared decimal fitting values to TensorSpace `SampledSeries`.
- `Aetherion.Application.Research.Historical`: request/result contracts and preparation workflow; imports are read through the existing verified historical artifact store and admitted through the existing historical research adapter.
- `Aetherion.Application`: additive project reference to `Aetherion.Analysis` for the workflow-to-contract integration.

No duplicate data store, market calendar, historical importer, A1 validation, or provenance framework is introduced.

## Accepted policy decisions

1. New A2 windows count eligible observations. Rolling observation-count and expanding-history policies are supported. Existing A1 windows continue to count scheduled sessions.
2. Optional warm-up context consists of eligible observations immediately preceding the fitting window. It is returned separately, has coordinates `-K..-1`, and does not increase the declared fitting count. All warm-up values obey the same origin/cutoff eligibility rules as fitted values.
3. Fitting coordinates are local and contiguous: `0..N-1`. Original source row, date, availability, revision, instrument, import, calendar, and provenance remain associated metadata. Warm-up coordinates are separate context coordinates.
4. Raw financial observations and future transformed signals are distinct domains. No implicit prediction conversion is defined.
5. The contracts are minimal and versioned; this is not a plugin catalog, workflow engine, profile store, or persistent A2 artifact framework.
6. Existing A0/A1 schemas, fingerprints, validation, scheduled-session training semantics, metrics, and artifacts remain unchanged.

The fitting coordinate policy is `observation-domain-v1`, version 1. Decimal adjusted-close values are preserved in Aetherion. `ObservationDomainSampledSeriesAdapter` explicitly converts fitting values to finite `double` samples, with a uniform interval of `1` and sample unit `observation`; TensorSpace `ValueUnit` records the series numerical unit.

## Preparation and admission

`ObservationDomainPreparationWorkflow` loads the requested import with `HistoricalDatasetArtifactStore`, then calls the existing historical research admission path. It does not weaken strict-mode admission. In strict mode, per-observation availability and source retrieval evidence remain subject to A1 rules; unknown availability is not admitted as verified. Retrospective mode is explicitly marked and retains unknown availability as unknown evidence.

The origin must be a scheduled exchange session and have an admitted observation. Strict mode additionally requires the declared UTC information cutoff to equal the origin adjusted-close availability timestamp. No earlier origin is silently selected. Observations after the origin are not considered for fitting or warm-up. Strictly delayed observations are excluded and diagnosed, including when they fall in warm-up context.

Preparation preserves the verified import's source quality diagnostics. Genuine missing expected sessions remain separate from numerical samples. The explicit `Reject` gap policy fails without a partial series; `CompressEligibleObservations` permits contiguous indexing and records the missing dates. The existing verified calendar distinguishes ordinary non-trading dates, exceptional closures, and expected sessions. A delayed/ineligible source observation is diagnosed separately and is not reclassified as a missing source session. No zero, null, interpolation, or carried-forward sample is created.

Strict mode deliberately requires the information cutoff to equal the origin observation's adjusted-close availability timestamp. This is the initial research policy for an origin snapshot, not a general user-facing "analysis as of a later time" policy. A later analysis-time cutoff is deferred and would require a separately specified policy; it is not implemented here.

The provider-revision control-character check intentionally covers the entire verified import, including rows after the selected origin. This is required by reuse of the existing A1 historical admission adapter, which builds a validated `MarketBar`/`MarketDataProvenance` snapshot for every imported observation before A2 window selection; those provenance contracts reject control characters. Therefore a malformed revision field after the origin can reject preparation even though valid future prices and availability timestamps cannot change fitted/warm-up values or targets. This limitation is tested and is distinct from held-out value leakage. Verified import integrity and all existing A1 admission checks remain in force.

### Windows and warm-up

- **Expanding history:** all eligible observations at or before the origin are fitted. A positive warm-up request fails explicitly because there is no preceding eligible history outside the expanding fit.
- **Rolling observation count:** selects exactly the requested number of most recent eligible observations, including the origin. Insufficient history fails; the count is never silently shortened.
- **Warm-up:** selects exactly the requested preceding eligible observations. Insufficient warm-up fails; the requested amount is never reduced. Fit and warm-up mappings do not overlap.
- **Resource bound:** at most 100,000 combined fitting and warm-up observations are prepared. Expanding history is subject to the same maximum.

Fitting observations use coordinates `0..N-1`; warm-up observations use `-K..-1`. Source row numbers remain independently available, and dates/source rows are validated for unique chronological alignment. The result is immutable (`ImmutableArray`-backed) and deterministic for identical admitted input and effective policy. The bounded input is the existing verified historical import; this workflow does not introduce a separate reader.

## Prospective targets

The workflow creates the existing next one-to-five scheduled-session target dates from the verified market calendar. Target horizon `h` maps to numerical coordinate `N - 1 + h`; the public policy identifier is `scheduled-session-as-prospective-observation-step-v1`. This is an explicit assumption that each future scheduled session represents one prospective observation step, not a claim that every future observation will be available. Target dates are generated without reading future prices or outcomes. A missing held-out outcome does not move a later scheduled date to an earlier horizon.

## Diagnostics and failure behavior

Preparation returns explicit statuses for invalid configuration, unavailable/rejected/corrupt import, unsupported calendar, invalid or unavailable origin, insufficient fitting history, insufficient warm-up, disallowed gaps, resource-limit violations, and invalid source. Failure results contain no series. Cancellation is propagated; no broad exception catch converts cancellation or programming errors into a success-shaped result.

Public contract constructors enforce a maximum of 100,000 combined fit/warm-up values and mappings, bounded materialization of caller enumerables, and bounded target/diagnostic/missing-date collections. Missing-session duplicates are **rejected** rather than silently canonicalized; dates must be non-default, inside the warm-up/fitting context, absent from prepared observations, outside declared exceptional closures, and compatible with the selected gap policy. Calendar-specific classification remains in the Aetherion preparation workflow; no calendar dependency is added to TensorSpace.

Diagnostic messages replace control characters, are bounded to 512 characters, and use a nonempty safe placeholder if the source text contains only controls. Diagnostic codes and optional source date/row remain available. No persistent numerical fingerprint or A2 artifact schema is added; the verified A1 import fingerprint and source checksum are retained as input provenance only.

## TensorSpace boundary

The adapter produces the existing `TensorSpace.Core.Data.SampledSeries` with a uniform axis, interval `1`, unit `observation`, and the Aetherion series numerical unit. Conversion checks each decimal input and rejects any non-finite result. It converts only fitting values; warm-up remains separate context. Frequency semantics for any future spectral analysis are cycles per eligible observation, never implicitly cycles per calendar day or scheduled session. TensorSpace source and package dependencies are unchanged.

## Verification

Synthetic integration tests cover:

- contiguous coordinates, fractional decimal preservation, source/date/row mapping, repeated deterministic preparation, and explicit source-order normalization;
- 63/126/252 rolling counts, expanding history, insufficient history, missing origin, and exact warm-up counts 0/1/2/4;
- insufficient warm-up, strict warm-up availability, retrospective unknown availability, and strict-mode unknown/delayed availability behavior;
- gap compression/rejection, no fabricated samples, and ordinary holiday/weekend/exceptional-closure calendar behavior;
- future-price and future-availability mutation isolation, and target stability when a held-out outcome is missing;
- five scheduled targets with correct observation coordinates;
- TensorSpace uniform interval and observation unit;
- malformed provider-revision provenance with source location, resource-limit handling, invalid configuration, cancellation, and diagnostic sanitation/bounds.
- direct construction of public contracts for evidence/timestamp combinations, cutoff eligibility, duplicate source rows, coordinate alignment, fit/warm-up overlap, inconsistent targets/missing-session metadata, defensive copying, immutable results, maximum collection bounds, and bounded lazy-enumerable rejection.
- malformed provider-revision metadata in fitting, warm-up, and post-origin rows; valid future price/availability mutations with unchanged prepared values and target mappings; corruption and existing inadmissible-import rejection.

Full Release build and complete regression suite results are recorded in the migration log and completion report for the implementation commit.

## Limitations and deferred work

A2.1.0 does not calculate SMA/EMA or other transforms, FFT/spectra, curve fits, forecast values, evaluation scores, profiles, or persistent A2 artifacts. It does not modify TensorSpace. Availability quality remains limited by the existing import evidence; retrospective mode does not imply point-in-time verification. Full-import revision validation means malformed post-origin revision metadata is not origin-isolated. The existing calendar's supported range remains authoritative. No real-market experiment is part of this milestone. A2-V.6 infrastructure validation may precede seasonal/irregular research; final scientific A2.5 validation and A2.6 synthesis require completion of relevant research tracks or an explicit documented deferral for each.
