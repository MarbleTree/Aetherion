# Aetherion Desktop Architecture

**Status:** UI0 planning proposal based on approved FD5.5-C revision `22f9d4562ea135ca8ddd4a5e9c2f5e6d03865958`. No production code, project, package or schema is changed by this document. The proposed dependency graph is not an approved change.

## 1. Existing solution inventory

`Aetherion/Aetherion.slnx` contains the following primary production projects. Repository-wide `Aetherion/Directory.Build.props` sets `net10.0`, nullable reference types, implicit usings, warnings-as-errors and current analyzers for these projects; a WPF app would override to `net10.0-windows` and enable WPF.

| Project | Responsibility and actual project references |
|---|---|
| `Aetherion.Domain` | Market-domain entities and contracts (`Instrument`, `MarketBar`, `MarketDataSnapshot`, provenance, forecast value types). No project references. |
| `Aetherion.MarketData` | Market calendar/source/conversion and historical CSV import/quality/readiness contracts. References Domain. |
| `Aetherion.Analysis` | Reusable numerical and scientific contracts/adapters, including FD5 scientific analysis and dynamic fidelity. References Domain and NuGet `TensorSpace.SignalProcessing`. |
| `Aetherion.Research` | Research/forecast model contracts and execution implementations. References Domain and Analysis. This is a reusable research project, not the FD5 runner. |
| `Aetherion.Application` | Research workflow façade and broader orchestration, historical-data import/artifact storage and research artifact workflows. References Analysis, Domain, Research and MarketData. `AetherionApplicationService` currently wraps `IResearchExperimentRunner`; it is not a general desktop service container. |
| `Aetherion.Visualization` | ScottPlot-based scientific PNG renderer, report writer and forecast-replay chart rendering. References Application and Analysis; references NuGet `ScottPlot`. Scientific PNG rendering consumes Analysis results and does not call the Application forecast path. |
| `Aetherion.Cli` | Executable text/JSON entry points, configuration mapping, CLI invocation and output paths; includes scientific `run`/`demo` and historical/data commands. References Application, Analysis, MarketData and Visualization. It is not the desktop analysis API. |

Other solution projects include FD1-FD5 research runners, FD5 tests/verifier, `Aetherion.ScientificValidation`, and three primary Aetherion test projects. The FD5 runner references `Aetherion.Analysis`; research-specific runner/test projects are not application UI dependencies.

### Current package and test conventions

- Central package management is enabled in `Aetherion/Directory.Packages.props`. Existing package versions include ScottPlot **5.1.59**, TensorSpace.Core **1.0.0**, TensorSpace.SignalProcessing **1.0.0**, Microsoft.NET.Test.Sdk **17.14.1**, xunit **2.9.3**, xunit.runner.visualstudio **3.1.4** and coverlet.collector **6.0.4**.
- No CommunityToolkit.Mvvm, Microsoft.Extensions.DependencyInjection, Microsoft.Extensions.Logging or ScottPlot.WPF dependency is present. Source search found no `IServiceCollection`, DI registration, `ILogger<T>` or logging setup convention. Existing application classes use explicit constructors/default adapters and async methods accept cancellation tokens.
- `System.Text.Json` is already used by application, CLI and artifact code; .NET 10 includes it.
- Unit tests live in `Aetherion.UnitTests`; integration/CLI/visualization tests in `Aetherion.IntegrationTests`; research tests in `Aetherion.ResearchTests`. They use xUnit and inherit `net10.0`. Additional FD5 research tests are separately organized under `research/fd5/tests`; TensorSpace has its own test projects. None is a WPF-targeted desktop test project.

## 2. Current dependency graph

```text
Aetherion.Domain
  ^                         ^
  |                         |
Aetherion.MarketData       Aetherion.Analysis ----> TensorSpace.SignalProcessing
  ^                         ^                           |
  |                         |                           v
  |                    Aetherion.Research          TensorSpace.Core (transitive)
  |                         ^
  +------ Aetherion.Application <------------------+
				 ^       ^
				 |       +---- Aetherion.Analysis
				 |
		  Aetherion.Visualization ----> Aetherion.Analysis
				 ^
				 |
Aetherion.Cli ----+  (also references Application, Analysis, MarketData)
```

The accurate project references are: MarketData -> Domain; Analysis -> Domain + TensorSpace.SignalProcessing; Research -> Domain + Analysis; Application -> Analysis + Domain + Research + MarketData; Visualization -> Application + Analysis + ScottPlot; CLI -> Application + Analysis + MarketData + Visualization. TensorSpace.SignalProcessing itself depends on TensorSpace.Core.

There is no project-reference cycle in this graph. Important existing coupling is `Application -> Research` and `Visualization -> Application`. A desktop reference to Application therefore brings Research transitively into the build graph, even if Desktop does not directly reference or invoke Research. UI0 does not refactor this existing coupling. The proposed design must not add a direct Desktop -> Research/runner reference, expose research-runner contracts in desktop ViewModels, or treat research execution as the primary interactive analysis mechanism. If product/architecture approval requires zero transitive research dependency, decoupling the reusable Application surface is a separate scoped decision before UI1; it is not silently included here.

## 3. Existing data and application capabilities

### Historical data

- `CsvHistoricalMarketDataImporter` and `IHistoricalMarketDataImporter` own the current CSV admission rules and create `HistoricalDatasetImportResult`, normalized observations, quality diagnostics, source hash, research fingerprint and readiness assessment.
- `HistoricalDatasetImportWorkflow.ImportAsync(configurationPath, cancellationToken)` loads a versioned JSON import configuration, reads a bounded CSV, imports it and writes an immutable package using `HistoricalDatasetArtifactStore`.
- `HistoricalDatasetArtifactStore` supports `SaveAsync`, `GetAsync`, `ListAsync`, verified normalized/source access and export. Reads validate checksums and re-run normalization against the stored source/specification. Artifacts are stored as files/JSON under a configured absolute storage directory; no database or provider is present.
- `HistoricalDatasetObservation` includes session date, OHLCV, provider/normalized adjusted close, availability timestamp and provider revision. Quality/readiness models preserve data-quality counts, provenance/availability unknowns and readiness limitations.
- Existing import execution is directly reusable from Application. UI integration needs a small adapter because the workflow is configuration-file-based and the desktop must translate a selected admitted price series, dates, units and stable dataset identity into analysis input. The adapter should accept a typed import request rather than invent temporary JSON configuration files, but should delegate all admission and storage to existing services.
- A workspace catalog adapter can delegate list/verified retrieval to the existing store. Do not reimplement checksum, normalization, quality or readiness rules in UI code. The importer currently supports CSV; UI0 adds no provider or alternative storage.

### Scientific analysis and comparisons

- `ScientificAnalysisEngine.Analyze(input, configuration, cancellationToken)` and `.Compare(comparisonId, input, configurations, cancellationToken)` are the reusable entry points in `Aetherion.Analysis.Scientific`. Both are synchronous and token-aware; the engine does not expose a meaningful progress callback or percentage.
- `ScientificAnalysisInput` captures observations, support ID, absolute observation origin, local sample origin and source/signal units. `ScientificAnalysisConfiguration` explicitly captures window, smoothing, removed component, spectral window, selector and reconstruction method/target.
- `ScientificAnalysisResult` exposes availability, warm-up, original/smoothed/removed/untapered/tapered representations, frequency analysis/selector results, reconstruction/component/restored contributions, fit diagnostics and original-domain fidelity. Dynamic fidelity includes first/second differences, turning points and endpoint measures. Failed/unavailable states and reasons are result data; unsupported combinations must not be silently changed.
- `ScientificComparisonResult` and `ScientificAnalysisEngine.Compare` analyze only the supplied configurations and return pairwise availability/reasons. There is no automatic ranking/search.
- `Fd5DynamicFidelityAnalyzer` directly exposes dynamic analysis and `CompareWindowSensitivity`, which aligns nested inputs on common absolute-observation coordinates. Reuse this implementation for matched-overlap analysis; do not reconstruct it in presentation code.
- Values from decimal historical data must be converted to finite double observations at an explicit adapter boundary. The adapter retains the exact price field, units, data identity, dates and coordinate origins; it does not silently treat calendar days as observation indices.

### Visualization and CLI

- `ScientificAnalysisPngRenderer` consumes `ScientificAnalysisResult` and configuration arrays; it renders signal representations, frequency selection, component/reconstruction views, dynamic fidelity, endpoint detail and compatible comparison overlays. `ScientificAnalysisReportWriter` emits structured JSON and Markdown summaries.
- The renderer owns ScottPlot `Plot` instances and saves PNGs. Its detailed plotting methods are private and it is not a WPF interactive chart control or a reusable view-model data service. Do not use PNGs as the primary UI chart source.
- Incremental reuse: use the result's existing arrays, domain/unit/support/availability and contribution classifications; keep CLI renderer/report output unchanged. In a later chart milestone, extract only a narrowly scoped, UI-framework-independent chart-series/label description if actual duplication appears. Keep ScottPlot.WPF controls in Desktop; do not require a full renderer rewrite before UI1 or duplicate FFT, smoothing, selection, reconstruction, metric or turning-point logic.
- `ScientificAnalysisCliHost` provides a reference for strict JSON configuration parsing, mapping to Analysis contracts, date labels and output/report handling. Desktop must invoke the engine/service in-process rather than start the CLI executable.

## 4. Proposed desktop project and boundaries

**Proposed path:** `Aetherion/src/Aetherion.Desktop/Aetherion.Desktop.csproj`
**Proposed target:** `net10.0-windows` with `<UseWPF>true</UseWPF>`.

One executable project is sufficient for the initial workstation. Suggested internal organization:

```text
Aetherion.Desktop/
  App.xaml, App.xaml.cs                 # startup, shutdown and composition root
  Composition/                           # desktop-only DI/logging registrations
  Shell/                                 # MainWindow and shell ViewModel
  Navigation/                            # navigation contract/state and destinations
  Views/{Dashboard,MarketData,Analysis,Comparison,Workspace,Settings}/
  ViewModels/{Dashboard,MarketData,Analysis,Comparison,Workspace,Settings}/
  Presentation/Services/                 # dialogs, status and presentation-only services
  Presentation/Charts/                   # ScottPlot.WPF adapters; no scientific algorithms
  Presentation/Models/                   # desktop-only view state and chart series descriptors
  Resources/Themes/                      # dark theme, styles and shared resource dictionaries
```

Keep the composition root and WPF lifecycle in the desktop executable. Do not create a separate presentation-core library absent a concrete second presentation host requiring shared UI behavior.

### Proposed dependency graph (future full workspace)

```text
Aetherion.Desktop (WPF / MVVM / ScottPlot.WPF)
  |-- Aetherion.Application       # historical workspace/import and app orchestration adapters
  |-- Aetherion.Analysis           # explicit scientific contracts/results when presented directly
  |-- Aetherion.MarketData         # existing typed historical import models when consumed directly
  |-- Aetherion.Domain             # only if desktop code directly uses domain types
  +-- Aetherion.Visualization      # optional PNG/report export integration; not interactive chart source
	   |-- Aetherion.Analysis
	   +-- Aetherion.Application (existing reference)

Aetherion.Application -> Aetherion.Analysis + Domain + MarketData + Research (existing)
Aetherion.Analysis -> Domain + TensorSpace.SignalProcessing -> TensorSpace.Core
```

References should be staged by milestone: UI1 shell should not add unused scientific/data project references; UI2 adds the existing Application/MarketData surface as needed; UI3 adds Analysis contracts and ScottPlot.WPF chart dependencies; Visualization is referenced only if a concrete report/static-export path is used. Desktop must never reference CLI, `Aetherion.Research` or a research runner directly. All WPF and ScottPlot.WPF dependencies stay in Desktop; Analysis, Domain and TensorSpace stay framework-neutral. Shared Application services must have no desktop-specific dependencies.

### Small application-layer adapters recommended for later UI milestones

1. **Historical workspace facade:** typed listing/import/get requests over `HistoricalDatasetArtifactStore` and `HistoricalDatasetImportWorkflow`; return dataset identity, provenance, coverage, quality/readiness and admitted observations. It avoids ViewModels constructing paths or JSON and avoids duplicating admission policy.
2. **Admitted-data-to-analysis-input mapper:** explicit field/units/support/date/coordinate mapping from a verified import result to `ScientificAnalysisInput`, preserving absolute/local indices, warm-up and date labels. Invalid/missing price fields are explicit.
3. **Scientific analysis application orchestration:** a WPF-independent service accepting existing `ScientificAnalysisInput` and typed configurations and calling `Analyze`/`Compare` on a worker thread with the supplied `CancellationToken`. Since the engine is synchronous, the service can use `Task.Run` for CPU-bound work; it must not claim stage percentages the engine cannot report. It returns the existing result types and does not change scientific behavior.
4. **Desktop presentation adapters:** translate result contracts into chart series and UI status, but never perform FFT, smoothing, selection, reconstruction, scoring, turning-point detection or metric recomputation. Prefer a shared pure chart-description helper only if the existing private PNG logic creates a concrete duplication need.

These are proposals, not existing types. Keep them in existing `Aetherion.Application` where they remain reusable and WPF-free; do not add an extra Application or presentation project by default.

## 5. Scientific interaction and chart semantics

ViewModels capture user-entered values and construct only validated existing `ScientificAnalysisConfiguration`/selection contracts. The run command uses the selected dataset-to-input adapter and calls application orchestration. Controls cover Identity/MA-2/3/5; none/mean/linear trend removal; rectangular/periodic Hann/periodic Hamming; existing CS0-CS3 selection with the parameters required by the chosen method; RM1-RM3; and the supported target choices. Configuration validation/unavailability stays explicit.

A native chart adapter presents the original and transformed series, removed trend/level, selected/unselected frequency bins, reconstruction and its exposed contributions/restoration, differences, turning points, endpoint and compatible overlays. Distinguish DC contribution, RM3 fitted intercept and restored level/trend as separate result categories; do not infer them from line shapes. Comparison overlays require same compatible coordinates, support, domain and units, or are explicitly unavailable. Date labels decorate observation coordinates and do not replace them.

Planned chart controls are pan, zoom, reset view, cursor inspection, series visibility, coordinate/date-label display and export. WPF `WpfPlot`/plot objects are manipulated only on the dispatcher thread. Chart export should export the current chart view or invoke the existing static renderer as a separate supplementary artifact; an exported PNG is never the interactive source.

## 6. Responsiveness, cancellation and lifecycle

- Keep CPU-bound engine calls off the WPF dispatcher. Pass the original cancellation token to `Analyze`/`Compare`; cancellation must be checked before work and flow to all engine calls.
- Use an indeterminate busy state unless a later engine contract supplies meaningful progress. Do not fabricate percentages.
- On every run, associate a monotonically increasing request ID and a linked `CancellationTokenSource`. A newer run or navigation policy cancels/supersedes the previous request; only the current request ID may publish results. Cancellation is not displayed as a scientific failure.
- Marshal ViewModel-bound state and all WPF/ScottPlot control mutations to the dispatcher. Numerical computation and pure series preparation may run off-thread.
- Surface invalid configuration, import/storage, engine failure and chart/export errors with actionable messages and log context. Preserve engine `available`/`unavailable`/`failed` status and reason.
- Dispose request CTS instances, stream/file handles, plot controls, any owned plot resources and the DI provider during navigation/application shutdown. Do not retain old result buffers through chart event handlers.
- Do not add a distributed worker, job framework, database or background service.

## 7. Persistence, privacy and market data

Use existing historical import storage for admitted datasets, retaining source files, checksums, normalized observations, manifest, quality/readiness and fingerprint. Make the workspace's storage directory explicit and do not copy source datasets into install directories. UI2 must not bundle FD5.5-C SPY data while redistribution terms remain unknown.

For later desktop persistence, keep preferences and saved scientific configurations in separate, schema-versioned JSON files under a per-user local application-data directory with atomic writes and validation. Configuration records reference dataset/import identity and exact settings; they do not contain market bars or credentials. Provider credentials remain out of scope; if ever approved, use an operating-system credential store rather than plaintext workspace JSON. Existing CLI configs and report contracts remain independent.

## 8. Architecture risks and open decisions

| Risk / question | Current evidence | UI0 recommendation |
|---|---|---|
| Application project transitively includes Research | `Aetherion.Application.csproj` references `Aetherion.Research.csproj`; its existing façade directly uses research-runner contracts. | No direct Desktop reference or use of Research/runner types. Decide separately whether strict transitive isolation is required before UI1; no refactor is in UI0. |
| Existing Application surface is research-oriented, not a desktop service catalog | Main `AetherionApplicationService` wraps research experiment execution; historical store/workflow are other concrete capabilities. | Add only focused, WPF-free historical and scientific application adapters after approval; do not assume broad DI registrations already exist. |
| Engine execution is synchronous/no progress callback | `Analyze`/`Compare` accept cancellation but return results synchronously. | Offload CPU work in an app service; show indeterminate busy state and propagate cancellation. No invented percentages. |
| WPF and ScottPlot.WPF Windows-only | ScottPlot.WPF 5.1.59 metadata matches ScottPlot 5.1.59 and net10 Windows. | Approve Windows-only scope and verify actual build/packaging at UI1. Reopen framework decision if macOS/Linux is required. |
| Interactive chart logic is private in PNG renderer | Renderer owns static ScottPlot plots and file output; no reusable WPF view adapter exists. | Keep PNG/report path; add only incremental shared, framework-neutral presentation descriptors after use is demonstrated. Do not block UI1 on renderer refactoring. |
| Historical import flow requires a JSON file and current importer is CSV-only | Existing workflow is file-configured; data admission and verified storage are reusable. | Add a typed Application adapter for desktop dialogs; delegate rules unchanged. No provider/database. |
| Provenance and redistribution | FD5.5-C source availability, adjustment revision lineage and redistribution terms remain limited/unconfirmed. | Show warnings, don't bundle the data, and require separate authorization for any distribution. |
| Large charts/arrays and native dependencies | ScottPlot.WPF introduces OpenTK and SkiaSharp WPF dependencies; engine includes a known quadratic direct inverse DFT path for some sizes. | Profile real workloads only after UI3 authorization; use cancellation, display sampling only as presentation, never change underlying scientific data. |
| Future web interface | WPF XAML is not reusable as web UI. | Reuse application contracts/services and persisted schemas; make a separate future web architecture decision rather than coupling UI0 to a speculative host. |

## 9. Low-fidelity shell specification

Use a simple `Grid`-based shell rather than docking infrastructure: top app/navigation header; fixed-width navigation rail; context strip for instrument and dataset; workspace content area with left analysis controls, center tabs/charts and right metrics/details; bottom status bar. Initial UI1 may use placeholders for all destinations and only a shell-level status indicator. Forecasting is labeled future/unavailable; no price projection or trade action appears.
