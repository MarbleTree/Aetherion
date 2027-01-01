# Aetherion Desktop Architecture

**Status:** UI0 architecture approved at `1a3b2aa296ee3baf50da1e8079d09d5c755324c5`; UI1 implementation is authorized from that revision. UI1 adds one Windows WPF executable with no Aetherion production project references. No scientific contracts or historical storage were changed.

## 1. Existing solution inventory

`Aetherion/Aetherion.slnx` contains the following primary production projects. Repository-wide `Aetherion/Directory.Build.props` sets `net10.0`, nullable reference types, implicit usings, warnings-as-errors and current analyzers for these projects; the new WPF Desktop project overrides the target to `net10.0-windows` and enables WPF.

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
- At the UI0 baseline, no CommunityToolkit.Mvvm, Microsoft.Extensions.DependencyInjection, Microsoft.Extensions.Logging or ScottPlot.WPF dependency was present. UI1 adds the first three only to Desktop. Source search found no prior shared `IServiceCollection`, DI registration, `ILogger<T>` or logging setup convention. Existing application classes use explicit constructors/default adapters and async methods accept cancellation tokens.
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

UI1 adds `Aetherion.Desktop` with no Aetherion project references; its NuGet dependencies are Desktop-local. The dedicated `Aetherion.Desktop.Tests` project references only Desktop. The current graph above preserves the existing production relationships.

The accurate project references are: MarketData -> Domain; Analysis -> Domain + TensorSpace.SignalProcessing; Research -> Domain + Analysis; Application -> Analysis + Domain + Research + MarketData; Visualization -> Application + Analysis + ScottPlot; CLI -> Application + Analysis + MarketData + Visualization. TensorSpace.SignalProcessing itself depends on TensorSpace.Core.

There is no project-reference cycle in this graph. The existing `Application -> Research` coupling is accepted for now under approved decision D2; UI1 does not refactor it. UI1 Desktop has no Aetherion project reference and therefore does not acquire that transitive dependency. If a later milestone references Application, the transitive Research dependency remains accepted unless separately reviewed. Desktop must not directly reference Research, research runners or CLI, or expose runner contracts in ViewModels.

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

## 4. Desktop project and boundaries

**Implemented UI1 project:** `Aetherion/src/Aetherion.Desktop/Aetherion.Desktop.csproj`
**Target:** `net10.0-windows` with `<UseWPF>true</UseWPF>`.

UI1's actual organization is `App.xaml`/`App.xaml.cs`, `Composition`, `Shell`, `Navigation`, and `Resources/Themes`/`Resources/Styles`. At UI1 closure, the executable referenced no Aetherion projects and used only the approved MVVM, DI and logging packages. UI2-A adds the single direct `Aetherion.Application` reference required for historical storage and import; Application's existing references provide MarketData and Domain transitively. UI2-B adds no project reference. Desktop still does not directly reference Analysis, Research, Visualization, TensorSpace or CLI.

UI1 centrally pins only CommunityToolkit.Mvvm 8.4.2 and Microsoft.Extensions.DependencyInjection, Logging and Logging.Debug 10.0.16. No package was added for UI2-A or UI2-B. `App.xaml.cs` composes and displays one `MainWindow`; Debug is the only logging provider.

Keep the composition root and WPF lifecycle in the desktop executable. Do not create a separate presentation-core library absent a concrete second presentation host requiring shared UI behavior.

Later workspace milestones may add `Views`, page-specific `ViewModels`, `Presentation/Charts` and desktop-only presentation models when those features exist. UI1 deliberately has no empty page-specific or chart-adapter layers.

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

References are staged by feature: UI1 had no Aetherion project references; UI2-A references Application and relies on its existing MarketData/Domain dependencies for verified storage contracts. UI2-B adds no reference; its typed import entry point and the preserved CLI configuration path live in the existing WPF-free Application project. ScottPlot.WPF 5.1.59 remains deferred until UI2-C's interactive chart. UI3 adds Analysis contracts but no new chart package. Visualization is referenced only if a concrete report/static-export path is used. Desktop must never reference CLI, `Aetherion.Research` or a research runner directly. All WPF and ScottPlot.WPF dependencies stay in Desktop; Analysis, Domain and TensorSpace stay framework-neutral. Shared Application services must have no desktop-specific dependencies.

### Small application-layer adapters recommended for later UI milestones

1. **Historical workspace/import contracts:** UI2-A uses the existing `HistoricalDatasetArtifactStore.ListAsync` and exact-ID `GetAsync` verification paths through a Desktop storage-root adapter. UI2-B adds a typed overload to `HistoricalDatasetImportWorkflow` that accepts the existing `HistoricalDatasetImportConfiguration`; the JSON-config CLI overload delegates to the same importer and immutable persistence path. Both remain WPF-free and reuse existing identity, provenance, quality, and readiness results.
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

| Risk / question | Current evidence | Current disposition |
|---|---|---|
| Application project transitively includes Research | `Aetherion.Application.csproj` references `Aetherion.Research.csproj`; its existing façade directly uses research-runner contracts. | Accepted for now (D2); UI2-A adds Application only for the existing historical store. Desktop must not directly reference/use Research or expose runner contracts. |
| Existing Application surface is research-oriented, not a desktop service catalog | Main `AetherionApplicationService` wraps research experiment execution; historical store/workflow are other concrete capabilities. | Add only focused, WPF-free historical and scientific application adapters after approval; do not assume broad DI registrations already exist. |
| Engine execution is synchronous/no progress callback | `Analyze`/`Compare` accept cancellation but return results synchronously. | Offload CPU work in an app service; show indeterminate busy state and propagate cancellation. No invented percentages. |
| WPF and ScottPlot.WPF Windows-only | ScottPlot.WPF 5.1.59 metadata matches ScottPlot 5.1.59 and net10 Windows. | Windows-first WPF is approved. Add ScottPlot.WPF 5.1.59 only in UI2, when the first interactive chart is implemented; no plot dependency is used by UI1. Reopen framework decision only if cross-platform becomes a requirement. |
| Interactive chart logic is private in PNG renderer | Renderer owns static ScottPlot plots and file output; no reusable WPF view adapter exists. | Keep PNG/report paths; introduce only narrowly scoped framework-neutral chart descriptions if UI2/UI3 demonstrate duplication. Do not duplicate scientific interpretation or block on a full renderer refactor. |
| Historical import flow requires a JSON file and current importer is CSV-only | Existing workflow is file-configured; data admission and verified storage are reusable. | UI2-B adds a typed `HistoricalDatasetImportConfiguration` overload while preserving the JSON CLI entry point and shared implementation. Desktop exposes only supported headers/policies; no general-purpose mapping, provider, or database is authorized. |
| Provenance and redistribution | FD5.5-C source availability, adjustment revision lineage and redistribution terms remain limited/unconfirmed. | Preserve source/availability limitations; do not bundle the dataset or distribute it without separate rights approval. |
| Large charts/arrays and native dependencies | ScottPlot.WPF brings OpenTK and SkiaSharp WPF dependencies; some engine inverse-DFT paths are computationally expensive. | Verify packaging and profile only in authorized chart/analysis milestones; display sampling is presentation-only and must not alter scientific inputs/results. |
| Future web interface | WPF XAML is not reusable as web UI. | Reuse application contracts/services and persisted schemas; make a separate future web decision rather than coupling UI1 to a speculative host. |

## 9. Low-fidelity shell specification

Use a simple `Grid`-based shell rather than docking infrastructure: top app/navigation header; fixed-width navigation rail; context strip for instrument and dataset; workspace content area with left analysis controls, center tabs/charts and right metrics/details; bottom status bar. Initial UI1 may use placeholders for all destinations and only a shell-level status indicator. Forecasting is labeled future/unavailable; no price projection or trade action appears.

## UI2-A historical data integration

UI2-A references `Aetherion.Application` for historical storage. The existing Application references supply MarketData and Domain transitively, so Desktop adds no redundant direct references. A small Desktop adapter exposes the existing `HistoricalDatasetArtifactStore.ListAsync` and `GetAsync` calls; the store remains responsible for package integrity/replay verification and its existing result carries quality, readiness, identity and provenance. The injectable default root is `%LOCALAPPDATA%\Aetherion\MarketData`, with package files beneath `historical-data\imports\<importId>`. Shared selected-dataset context and WPF projections remain Desktop-only. No WPF dependency is added to reusable projects. CSV import UI was deferred by UI2-A and is implemented in UI2-B; ScottPlot.WPF and interactive charting remain deferred to UI2-C. Existing scientific verification deferrals remain unchanged.

## UI2-B CSV import and admission

Desktop uses `HistoricalDatasetImportWorkflow` in-process. The new typed configuration overload and existing JSON-config CLI overload share the same bounded source read, `IHistoricalMarketDataImporter`, `HistoricalDatasetArtifactStore.SaveAsync`, immutable package format, ImportId generation, and admission/quality/readiness calculations. No WPF types or desktop-specific dependencies enter Application, MarketData, or Domain, and no CLI process is started.

The UI is limited to the supported CSV contract (`Date,Open,High,Low,Close,Volume` plus explicitly configured optional `AdjustedClose`, `DataAvailableAtUtc`, or `ProviderRevisionId`), existing metadata/policy contracts, and the sole current `us-equity` 1.0 calendar resolver. A filename-derived dataset identifier is reviewable; unknown source time/provenance remains unknown. The UI does not create a mapping engine or duplicate scientific rules.

An admitted stored import is not selected directly from the import result. Desktop clears the list filter, refreshes the verified catalog, finds the exact returned ImportId, and retrieves it through the existing checksum/replay verification path before changing observations or shared context. Rejected persisted diagnostic artifacts are excluded from browseable datasets. Refresh and retrieval failures are distinguished from persistence success. UI2-C charting and UI2-D consolidated product-owner acceptance remain deferred; existing scientific verification and redistribution restrictions are unchanged.
