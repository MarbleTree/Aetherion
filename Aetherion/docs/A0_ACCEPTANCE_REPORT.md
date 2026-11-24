# Aetherion A0 Acceptance Report

## A. Executive summary

**Recommendation: ACCEPT WITH DOCUMENTED LIMITATIONS.** A0.0-A0.4 provide a reproducible offline foundation, and A0.5 verified the architecture, data validation, fingerprints, lifecycle persistence, CLI, and exports without introducing A1 research capabilities. The full test suite passes (158 tests), and the committed synthetic sample completes end to end. Remaining limitations are appropriate to the A0 scope and are recorded below; review this report before starting A1.

## B. Milestone coverage

- **A0.0:** .NET 10 solution, analyzer/central package configuration, xUnit projects, CLI host, and pinned TensorSpace package integration.
- **A0.1:** financial domain contracts, immutable market-data values, provenance and availability semantics.
- **A0.2:** US-equity calendar rules, structured validation, strict offline CSV fixture loading, and synthetic fixtures.
- **A0.3:** canonical snapshot/specification fingerprints, reproducibility manifests, execution lifecycle records, and local JSON execution storage.
- **A0.4:** offline research CLI, scaffold result artifacts, inspect/list commands, deterministic content JSON/CSV, and execution-audit JSON.
- **A0.5:** baseline re-verification, integration and failure-path tests, bounded local input reads, documentation reconciliation, CLI/sample verification, and A1 readiness documentation. No forecasting model, provider, database, UI, or walk-forward capability was added.

## C. Architecture verification

The project-reference graph is acyclic:

```text
Aetherion.Domain       -> (none)
Aetherion.MarketData   -> Aetherion.Domain
Aetherion.Analysis     -> Aetherion.Domain + TensorSpace.SignalProcessing 1.0.0
Aetherion.Research     -> Aetherion.Domain + Aetherion.Analysis
Aetherion.Application -> Aetherion.Domain + Aetherion.Research + Aetherion.MarketData
Aetherion.Cli          -> Aetherion.Application
```

The three test projects cover the appropriate domain/unit, research-contract, and integration/CLI surfaces. Architecture integration tests verify project references, Domain independence, the package pin, and that TensorSpace projects do not reference Aetherion. No cycle or accidental CLI/storage dependency in Domain was found.

TensorSpace is consumed through the pinned `TensorSpace.SignalProcessing` 1.0.0 NuGet contract using the configured local package feed. No TensorSpace source was copied. `Aetherion.Analysis` contains a narrow public-contract harmonic evaluator adapter; this is not a forecast model or a complete W1 pipeline.

**A0 design decision/deviation:** no separate Infrastructure project was introduced. The local JSON execution and result stores remain Application adapters, keeping the offline foundation small. This is adequate for A0; a future persistence implementation can be separated if A1/A2 needs justify it. Research remains UI-independent, and TensorSpace has no Aetherion dependency.

## D. Functional verification

The offline path was verified from the synthetic CSV through strict parsing, market-data validation, immutable snapshot creation, snapshot fingerprint, experiment specification/fingerprint, reproducibility manifest, Created/Running/Completed records, scaffold output artifact, inspect/list, and JSON/CSV/audit exports.

The scaffold is always identified as `constant-price-scaffold` version `a0`, marked non-predictive, and repeats the last adjusted close. Unsupported model identities are rejected before execution storage is created. Forecast target sessions for the sample origin `2024-01-08` were `2024-01-09`, `2024-01-10`, `2024-01-11`, and `2024-01-16`; the five-session target correctly skips the January 15 MLK market holiday.

CLI verification covered `--help`, legacy `run`, `research --help`, research `run`, `inspect`, `list`, JSON export, CSV export, and audit JSON export. The committed sample config and fixture were copied to a temporary directory with their relative layout preserved so that all generated storage/exports remained isolated. All commands succeeded. Integration tests additionally exercised exit codes 1, 2, 3, 4, and 130; storage failure now persists a Failed record and returns code 4.

## E. Reproducibility verification

- Existing fixed schema-v1 snapshot and specification fingerprint test vectors remain unchanged.
- Tests verify that operational snapshot IDs/retrieval timestamps and display-only experiment names do not affect identity, while research-relevant bars/provenance/availability, horizons, model/evaluation settings, seed, and snapshot identity do.
- Repeated sample runs produced distinct execution IDs but identical specification and snapshot fingerprints:
  - Specification: `aetherion.experiment.sha256.v1:f1adfe3b6ea5cec6b1db9ce11865803c959ffc92c56ca16d69db0285843c7fe6`
  - Snapshot: `aetherion.snapshot.sha256.v1:0651a04cd0e3f4deff0aaf8b3b6da4fa82e77f38aad955302cfbda7ec555d77d`
- Research-content JSON and CSV were byte-identical across the two executions (SHA-256 respectively `06841EA4BB421B603B5FD3494F85D159E185597F29A84DDA28B8D04BF8A5D69E` and `49192CC47FC0267CD14EA274189921D6D11E4E996EC446F5A2F98E42AFA72331`). Audit output is execution-specific and is not expected to match.
- Existing tests cover current-culture independence, config-relative paths from differing working directories, canonical JSON configuration ordering, and exclusion of process/run metadata. No claim is made for bitwise equality of future floating-point models across hardware/runtime combinations.

## F. Test verification

Baseline before A0.5: 153 passing tests (104 Unit, 19 Research, 30 Integration), with a successful build and no warnings reported.

Final verification commands, run from the solution directory:

```powershell
dotnet restore Aetherion.slnx
dotnet build Aetherion.slnx --no-restore
dotnet test Aetherion.slnx --no-build
```

Final result: **158 passed, 0 failed, 0 skipped** (106 Unit, 19 Research, 33 Integration). Build: **0 warnings, 0 errors**. Existing coverage includes strict UTF-8/CSV quoting and multiline fields, duplicate/out-of-order sessions, OHLCV validation, provenance and availability, holiday/weekend/year-boundary behavior, exceptional closures, stable fingerprints, lifecycle/storage integrity, cancellation, and exports. A0.5 added leap-day arithmetic, holiday-crossing target assertions, duplicate configuration-property and CLI exit-code coverage, storage-failure mapping, and oversized-input tests.

## G. Findings

### Critical — none

### Major — none

### Minor

| Component | Evidence and impact | Resolution/status |
|---|---|---|
| `ResearchRunWorkflow` / CLI | Result-artifact persistence errors were previously wrapped as generic execution failures and returned exit code 1, contrary to the documented storage-failure code. | Corrected: the run attempts to persist Failed, reports a storage error, and returns 4. Regression test verifies both the exit code and persisted lifecycle record. |
| CSV content export | `instrumentId` and other string cells are RFC 4180 quoted but not spreadsheet-formula neutralized. A crafted untrusted value can be evaluated if an exported CSV is opened in spreadsheet software. | CSV is explicitly documented as machine-readable, not spreadsheet-safe. The output preserves data identity; do not open exports containing untrusted strings in spreadsheet software. No separate spreadsheet-safe format is provided in A0. |
| Local input resource use | Configuration is capped at 1 MiB/depth 32, CSV at 16 MiB, and stored execution/artifact files at 64 MiB each. Store enumeration and aggregate data across an arbitrarily large local store are not globally capped. | Per-input caps and explicit errors are implemented and tested. A0 is a local offline CLI, not a multi-tenant service; aggregate quotas remain deferred unless product scale requires them. |

### Deferred

- The recurring US-equity calendar supports a defined 1971-2200 rule range and caller-provided exceptional closures; it is not an authoritative database of every historical exchange closure or early close.
- The optional A0 availability cutoff validates run admission only; it is not walk-forward leakage prevention.
- Cross-process JSON store writers are unsupported. Artifact and execution-record publication is not transactional; orphan artifacts or broken references can remain after a crash/failure and are reported explicitly.

## H. Known limitations

- The constant-price scaffold is non-predictive and is not a validated financial model.
- No walk-forward evaluation, actual forecasting models, observed-outcome comparison, or accuracy metrics exist.
- Historical availability must be verified for point-in-time use; missing/unknown availability is not inferred from retrieval time.
- Exceptional calendar closures require caller-supplied information; the calendar is not a complete historical exchange schedule.
- Local JSON storage only coordinates writers within one process; cross-process concurrency is unsupported.
- Result artifact and execution-record persistence are not transactional.
- Future numerical models may use floating-point computations and require explicitly defined reproducibility tolerances; A0 does not promise bitwise identity across hardware/runtime.
- CSV exports are machine-readable, not spreadsheet-safe. RFC 4180 quoting alone does not prevent formula evaluation.

## I. A1 readiness

A1 can reuse the instrument/market-data contracts, immutable snapshots, availability filtering, trading calendar, experiment specification and fingerprints, manifest/lifecycle, `IResearchExperimentRunner`, result persistence, CLI orchestration, and JSON/CSV export. `Aetherion.Analysis` already references TensorSpace through its pinned package and has a narrow `IHarmonicSignalEvaluator` adapter.

A1 still needs to design and verify (without copying numerical algorithms) the TensorSpace wave-analysis/model integration, baseline forecasting models, per-origin trading-session forecasts, walk-forward orchestration, leakage controls, and forecast metrics. At every evaluation cutoff, training data and all fitted preprocessing/frequency/model choices must be restricted to information available at that cutoff. The optional A0.4 availability cutoff is only an ingestion/run admission rule and is **not** a substitute for this per-origin point-in-time enforcement. Extend versioned result contracts/artifacts only when A1 output needs require it; do not add a registry/factory before that design is justified. See [`A1_READINESS.md`](A1_READINESS.md).

## J. Final recommendation

**ACCEPT WITH DOCUMENTED LIMITATIONS.** The baseline is built and tested, the offline workflow and required CLI/export paths work, deterministic identities/content are verified across repeated runs, architecture boundaries hold, and no blocking defect remains. The minor CSV spreadsheet-safety limitation and explicitly bounded local-storage scope are documented. Stop here for review; do not begin A1 until this report is reviewed.
