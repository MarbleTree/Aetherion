# A1.7.2 Historical Research Architecture

**Status:** Implemented as an offline workflow over immutable A1.7.1 imports. The first end-to-end fixtures are deliberately synthetic; a genuine redistributable market-data demonstration remains pending authorization.

## Flow

```text
A1.7.1 import ID
  -> HistoricalDatasetArtifactStore.GetAsync (checksum + normalization replay)
  -> HistoricalResearchDatasetAdapter (identity, readiness, calendar, adjusted-close admission)
  -> versioned HistoricalResearchExperimentSpecification + research fingerprint
  -> strict: existing A1.2 WalkForwardCoordinator + existing A1.4 evaluation coordinator
	 retrospective: isolated HistoricalResearchExecutor path + existing forecast models/A1.4 calculator
  -> forecast ledger + evaluation ledger + research report
  -> immutable checksummed historical-research run package
	-> reads: artifact integrity + verified-import semantic integrity
  -> a1 historical run | inspect | list | export
```

`Aetherion.Domain` and TensorSpace were not changed. The Application adapter loads only by historical import ID through the A1.7.1 artifact reader; there is no raw-CSV research shortcut. It verifies the requested import, source hash, imported research fingerprint, instrument, adjustment semantics, and calendar identity. It preserves observation ordering, source and per-row provenance, nullable availability, and normalized adjusted-close meaning. Raw close is not silently promoted to adjusted close. Imported observations must be strictly increasing and unique, be sessions in the imported calendar, and have a usable normalized adjusted close. The bounded calendar resolver currently supports `us-equity/1.0` only.

## Strict point-in-time mode

Strict runs delegate origins, cutoffs, training windows, and model execution to the existing A1.2 `WalkForwardCoordinator`, then delegate outcome resolution and as-of evaluation to A1.4. The adapter requires complete explicit per-observation availability metadata and the existing forecasting-compatible readiness conditions. It does not change A1.2's cutoff rules or substitute source-retrieval time for availability.

Reports separately state that cutoff enforcement was performed, availability metadata was supplied, and independent historical evidence verification was not established. Ordinary imported CSV timestamps and revision IDs remain unauthenticated claims. Therefore a strict run from this importer is never described as verified point-in-time research.

## Retrospective mode

Retrospective runs use a separate execution branch because the strict engine correctly requires actual cutoff timestamps. The branch does not manufacture timestamps and does not send an invented cutoff to strict A1.2. It builds each training window from observations dated no later than its origin, preserves any original nullable availability in each `ForecastTrainingObservation`, uses the imported calendar to enumerate expected training sessions and targets, and invokes the same naive, historical-drift, and TensorSpace harmonic implementations. The existing evaluator's explicit retrospective entry point scores values tagged `RetrospectiveValue` without availability claims.

Missing sessions are never filled or interpolated. The configured window policy either rejects an incomplete window or retains the gap without imputation; models that require contiguous history report their normal failure status. Each model failure is isolated, recorded for all requested horizons, and retained in the coverage ledger. Cancellation propagates.

Retrospective use describes forecast behavior on imported historical values; it does not represent an information set that a strategy could necessarily have observed. Later corporate-action adjustment or provider revision can contaminate earlier values even when training rows are date-filtered.

## Research scope and boundaries

The specification declares the historical import identity/fingerprint, source hash, normalization algorithm, instrument/source/adjustment/availability/calendar identity, readiness metadata, research mode, origin/evaluation windows, stride, horizons 1–5, model versions/configurations, training-window policy, missing/outcome policy, cutoff and as-of policy, evaluation metrics, and three-model comparison policy. Model defaults are explicit; the harmonic configuration remains the accepted versioned A1.3 configuration. No model selection or parameter search is performed.

Reports retain model-specific coverage and compare models only on a common scoreable cohort keyed by the same origin and target at the same horizon. If that cohort is empty, comparison metrics remain undefined and the report does not rank models.

No provider, network access, intraday data, strategy, transaction cost, chart, recommendation, database, or UI is introduced. There is no genuine real-market fixture in this milestone because redistribution authorization was not established. Generated synthetic data in integration tests is labeled as synthetic and is not reported as historical market performance.

## Components

- `HistoricalResearchDatasetAdapter`: admission and A1.7.1-to-A0 boundary.
- `HistoricalResearchExperimentSpecification`: schema v1 and deterministic research fingerprint.
- `HistoricalResearchExecutor`: strict delegation and isolated retrospective execution.
- `HistoricalResearchReportBuilder`: model-specific and common-cohort summaries using A1.4 results.
- `HistoricalResearchArtifactStore`: versioned immutable files, SHA-256 checksums, and two-layer read verification; reloads the referenced A1.7.1 import from the configured historical-data store and rebuilds the report from authoritative import/specification/ledger evidence.
- `A1HistoricalResearchCliHost`: offline run/inspect/list/export commands.

See the [versioned specification](A1_HISTORICAL_RESEARCH_SPECIFICATION_V1.md), [evaluation contract](A1_HISTORICAL_RESEARCH_EVALUATION.md), [reproducibility rules](A1_HISTORICAL_RESEARCH_REPRODUCIBILITY.md), and [CLI guide](A1_HISTORICAL_RESEARCH_CLI.md).
