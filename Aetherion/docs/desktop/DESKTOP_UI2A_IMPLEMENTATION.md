# Desktop UI2-A Implementation

## Scope and baseline

UI2-A and UI2-A-R1 are accepted for implementation closure on `draft/Desktop-UI2`; this document records the approved UI1 base `404cc6c86a7945ee9e48fece205d3cdce79a3399`, the R1 review at `f497175e473e4441288d24ee20a5911929e2d997`, and delivery at `02a4ff1c7f6be95b5c61ee826e9e9377e8512ba0`. No main merge was performed. UI2-B implementation is complete on the branch and pending architectural/product-owner review; UI2-C charting and UI2-D integrated acceptance remain deferred.

UI1 closure is recorded here without reopening UI1: the Desktop build reportedly completed with zero warnings and errors; all 10 focused automated tests reportedly passed; the product owner verified Windows launch, all seven navigation destinations, dark-theme readability and window layout, truthful unavailable-feature identification, and startup/shutdown. No UI1-R1 or additional regression testing is required. Retained nonblocking limitations are that Debug output was not independently captured and startup failure injection was not performed. Windows-targeted build requirements remain distinct from platform-neutral scientific builds. UI1 placeholders and hardcoded dataset context were explicitly expected to evolve during UI2.

## Existing production services reused

- `Aetherion.Application.HistoricalData.HistoricalDatasetArtifactStore` is the authoritative local package store. Its constructor accepts an absolute storage directory and uses `<storageDirectory>\historical-data\imports` internally.
- `ListAsync(CancellationToken)` enumerates stored imports and uses the existing verified retrieval path for each package. A corrupt package can therefore make discovery fail rather than being silently omitted.
- `GetAsync(importId, CancellationToken)` retrieves a package by the exact store key (`ImportId`), validates the stored artifact checksums, replays existing import validation, and checks the normalized data, quality, readiness, specification, source checksum, and research fingerprint. Desktop does not parse packages or recompute any of these results.
- `HistoricalDatasetStoredImport.Result` provides the existing `HistoricalDatasetImportSpecification`, source SHA-256, research fingerprint, ordered observations, `HistoricalDataQualityReport`, and `HistoricalResearchReadinessAssessment`. The specification supplies instrument, source identifier/format, price and volume adjustment policies, source retrieval time, availability policy, and provider revision/methodology metadata where available.
- `ImportId` is the package-selection key used with `GetAsync`; `ResearchFingerprint` remains the reproducibility/content identity shown in details, not a substitute store key.
- No new application-layer historical service was needed: the existing store already exposes the reusable verified listing and retrieval contracts. `HistoricalDatasetWorkspaceReader` is a small Desktop adapter that supplies the storage root and exposes those existing calls to the WPF ViewModel. It does not duplicate service rules.
- UI2-A does not invoke the CLI from Desktop and does not add a direct Research reference. The existing Application-to-Research dependency remains accepted.

## Project references

- `Aetherion.Desktop` now directly references `Aetherion.Application`, the project that owns the existing artifact store.
- `Aetherion.Application` already references `Aetherion.MarketData` and `Aetherion.Domain`; Desktop does not add redundant direct references to those projects.
- The Windows Desktop test project references Desktop and the Application, MarketData, and Domain contracts required by its isolated production-import fixtures.
- No WPF dependency was introduced into Application, MarketData, Domain, Analysis, or Research. No Visualization, ScottPlot.WPF, numerical, database, or provider dependency was added.

## Storage configuration and layout

The default Desktop storage root is `%LOCALAPPDATA%\Aetherion\MarketData`, computed from `Environment.SpecialFolder.LocalApplicationData`. The root is injectable through `DesktopCompositionRoot.CreateServiceProvider(historicalDataStorageRoot)` and `HistoricalDatasetWorkspaceReader`; tests use unique temporary directories. The application does not create or import a dataset to fill an empty workspace, search arbitrary CLI roots, or write data into the repository/install directory.

The existing store arranges packages as:

```text
<storage-root>\historical-data\imports\<importId>\
	source.csv
	specification.json
	normalized.json
	quality-report.json
	readiness.json
	manifest.json
```

No existing package was modified or copied. An absent root is treated as an empty initial storage location.

## Workspace and selection behavior

- `MarketDataViewModel` is a singleton with the navigation service, so navigating away and returning preserves its current selection and workspace state.
- The Market Data view has refresh, simple case-insensitive instrument/dataset filtering, a dataset list, details, and a read-only virtualized observations grid. Multiple packages for the same instrument remain separate; no dataset is automatically selected.
- Selecting a package retrieves it through `GetAsync` using its exact `ImportId`. The prior details, observations, and shared context are cleared before retrieval. Only a successful retrieval with matching package identity updates the observation table and `SelectedDatasetContext`.
- `SelectedDatasetContext` contains the selected `Instrument`, verified `ImportId`, and research fingerprint. The shell header and status bar bind to this shared context; no selected or unverified package is described as loaded.
- `HistoricalDatasetLoadState` distinguishes no selection, loading, loaded, unavailable, and failure. A package whose directory disappeared is unavailable; a package still present but failing retrieval/integrity remains a failure. Errors are logged and surfaced as truthful status text. Integrity failure cannot leave previous observations or context displayed.
- Refresh and retrieval are asynchronous. Changing selection cancels the previous request, and the ViewModel checks selection generation/identity before applying any result. Cancellation is honored where supported; no artificial progress percentage is shown. UI-bound updates occur after awaits on the captured WPF context. Logs include dataset identity/error context, not source observation rows.
- Observation rows are the original ordered `HistoricalDatasetObservation` instances. The table shows source row, session, OHLC, provider adjusted close, normalized adjusted close, and volume as distinct fields; formatting affects display only.
- Details display stored and reproducibility identity, source identifier/format/checksum, instrument, observation count/date coverage, source retrieval/availability/revision metadata when available, adjustment semantics, existing quality counts/diagnostics, and existing readiness status/reasons. Missing metadata is shown as unavailable/incomplete; readiness does not claim universal experiment suitability.
- CSV import is explicitly unavailable in UI2-A. The workspace states that charting is reserved for UI2-C; no chart is fabricated.

## Focused validation

The existing Windows-targeted `Aetherion.Desktop.Tests` project was extended with isolated temporary-storage tests. Fixtures are prepared through the existing `CsvHistoricalMarketDataImporter` and `HistoricalDatasetArtifactStore`, not by fabricating production packages. Coverage includes:

- an absent/empty storage root and no automatic selection;
- two separate dataset packages for the same instrument;
- filter behavior, exact package selection, verified observation order/source values, and shared context synchronization;
- incomplete provenance metadata presentation;
- a package disappearing after discovery;
- an actual source-artifact integrity failure, which clears data/context;
- a delayed earlier retrieval that cannot overwrite a newer selection;
- navigation away from and back to the persistent Market Data workspace;
- all existing navigation/placeholder and composition tests.

Focused commands, run from the repository root (`D:\workspace\Aetherion`):

```powershell
dotnet restore .\Aetherion\tests\Aetherion.Desktop.Tests\Aetherion.Desktop.Tests.csproj
dotnet build .\Aetherion\src\Aetherion.Desktop\Aetherion.Desktop.csproj --no-restore
dotnet test .\Aetherion\tests\Aetherion.Desktop.Tests\Aetherion.Desktop.Tests.csproj --no-restore
```

Final focused results: Desktop build succeeded; Desktop tests passed **17/17**, with zero failures and zero skips. No full regression suite, hosted workflow, or GitHub Actions run was performed.

## Local launch and synthetic test-data preparation

GUI navigation/visual smoke checks were not performed in this session, and no UI2 screenshots are available. Do not treat the commands below as manual acceptance. On a Windows desktop with the .NET 10 SDK, launch from `D:\workspace\Aetherion` with:

```powershell
dotnet run --project .\Aetherion\src\Aetherion.Desktop\Aetherion.Desktop.csproj
```

To prepare an explicitly synthetic local test dataset through the existing supported CLI (not through an import workaround), create `C:\AetherionTest\two-row.csv`:

```csv
Date,Open,High,Low,Close,AdjustedClose,Volume
2023-01-03,100,101,99,100,100,1000
2023-01-04,101,102,100,101,101,1000
```

Create `C:\AetherionTest\import.json` as UTF-8 JSON, replacing `<username>` with the Windows profile directory name. Its `storageDirectory` must be the same root Desktop uses (by default `%LOCALAPPDATA%\Aetherion\MarketData`):

```json
{
  "schemaId": "aetherion.a1.historical-import-config.v1",
  "schemaVersion": 1,
  "sourceCsvPath": "C:\\AetherionTest\\two-row.csv",
  "storageDirectory": "C:\\Users\\<username>\\AppData\\Local\\Aetherion\\MarketData",
  "specification": {
	"datasetIdentifier": "synthetic-observation-domain-fixture",
	"instrument": {
	  "instrumentId": "US:NYSE:DEMO",
	  "symbol": "DEMO",
	  "exchange": "NYSE",
	  "currency": "USD",
	  "assetType": "Equity"
	},
	"sourceIdentifier": "synthetic-observation-domain-fixture",
	"sourceFormat": "csv",
	"sourceFormatVersion": "1",
	"sourceFilename": "two-row.csv",
	"declaredMarket": "NYSE",
	"declaredTimeZoneId": "America/New_York",
	"priceAdjustmentPolicy": "SplitAdjusted",
	"volumeAdjustmentPolicy": "Raw",
	"providerRevisionIdentifier": null,
	"providerAdjustmentMethodology": null,
	"providerVolumeAdjustmentMethodology": null,
	"sourceRetrievedAtUtc": "2026-01-01T00:00:00Z",
	"availabilityPolicy": "UnknownHistoricalAvailability",
	"calendarIdentifier": "us-equity",
	"calendarVersion": "1.0",
	"missingSessionPolicy": "RejectImport",
	"duplicateSessionPolicy": "RejectImport",
	"invalidRowPolicy": "RejectImport",
	"importAdjustedCloseColumn": true,
	"importAvailabilityColumn": false,
	"importProviderRevisionColumn": false,
	"closeEqualsAdjustedCloseDeclared": false,
	"exceptionalCalendarClosures": [],
	"importSchemaVersion": 1
  }
}
```

From `D:\workspace\Aetherion`, run the existing CLI import and listing commands:

```powershell
dotnet run --project .\Aetherion\src\Aetherion.Cli\Aetherion.Cli.csproj -- a1 data import --config C:\AetherionTest\import.json
dotnet run --project .\Aetherion\src\Aetherion.Cli\Aetherion.Cli.csproj -- a1 data list --store "$env:LOCALAPPDATA\Aetherion\MarketData"
$importId = 'import-id-printed-by-list' # Replace with the ID returned by `list`.
dotnet run --project .\Aetherion\src\Aetherion.Cli\Aetherion.Cli.csproj -- a1 data inspect --import-id $importId --store "$env:LOCALAPPDATA\Aetherion\MarketData"
```

The import result prints an `importId`; the package is stored under `<storageDirectory>\historical-data\imports\<importId>`. The Desktop reads that same package directly when refreshed. The two-row fixture intentionally has unknown historical availability and revision metadata; it is a local test fixture, not provider data, a scientific acceptance dataset, or evidence that the dataset is suitable for forecasting.

## Limitations and deferred work

- During UI2-A implementation, no GUI manual acceptance, visual review, screenshot capture, or clean-close verification was performed by the implementation agent. The product owner subsequently verified the application build and launch, the Market Data workspace, and empty-storage behavior. Dataset-dependent checks remain pending because no local admitted dataset was available and UI2-A did not contain an import interface; they are deferred to UI2-B and are not recorded as passed.
- UI2-A intentionally did not include CSV import or interactive charts. UI2-B now supplies the separate CSV workflow documented in `DESKTOP_UI2B_IMPLEMENTATION.md`; interactive charting remains UI2-C.
- Existing `ListAsync` verifies stored imports while listing; a corrupt package may fail the discovery operation as a whole rather than being silently hidden.
- The initial default root is empty until a user prepares data through an existing supported mechanism. Desktop does not discover arbitrary CLI roots; use the documented shared root.
- This milestone does not configure scientific input mapping, execute analysis, determine experiment-specific suitability, add market providers, alter scientific algorithms, implement FD6, run full regression, or make an acceptance claim. All existing scientific verification deferrals and data redistribution restrictions remain unchanged.
- UI2-D product-owner acceptance remains required. UI2-B implementation is complete for review; stop for architectural and product-owner review and do not begin UI2-C.

## UI2-A-R1 correction record

Reviewed UI2-A revision: `f497175e473e4441288d24ee20a5911929e2d997`. The approved correction scope was limited to F1-F3; UI2-B remains unauthorized and unstarted.

- **F1 — Selection and navigation:** The dataset list now binds to a stable WPF collection view. Filtering no longer clears/rebuilds the bound collection: a still-visible selection retains its exact `ImportId`, observations, details, and verified context without another retrieval. If a filter excludes the selection, the selection and active verified data/context are cleared; removing the filter does not auto-select it. Refresh reconciles items by `ImportId`, reports a removed selection as unavailable, and explicitly retrieves a still-selected package after successful discovery. The shell performs discovery on the first Market Data activation only; returning from another destination preserves state until the user explicitly refreshes.
- **F2 — Discovery failure and recovery:** Refresh invalidates the active observations, details, and shared verified context before discovery. A discovery failure clears the stale catalog and selection and reports `Failed`; an outstanding selection request is canceled/version-invalidated and cannot restore context. Cancellation clears the displayed data but reports `Canceled`, not an integrity failure. A later successful refresh repopulates the verified catalog, and context returns only after exact-identity retrieval succeeds. `HistoricalDatasetArtifactStore` and its all-or-fail discovery contract were not changed.
- **F3 — Price semantics:** The observation grid now labels the existing `Close` value as `Close (source)`. Provider adjusted close and normalized adjusted close remain separate columns. Existing adjustment policy is also visible in dataset list summaries and selected details; no values or normalization rules changed.
- **Focused coverage added:** A real WPF `ListBox` two-way `SelectedItem` binding test covers visible-filter retention, filter exclusion/reselection behavior, and retrieval-count stability. Additional tests cover shell-command navigation, explicit refresh re-verification, disappearance during refresh, discovery failure with an outstanding selection, recovery, and cancellation semantics.
- **Build and test results:** The Desktop project and Windows-targeted Desktop test project both built successfully. Visual Studio Test Explorer and the focused `dotnet test ... --no-build` run each passed **21/21** tests with zero failures and zero skips. This includes the WPF two-way selection binding, navigation, explicit re-verification, discovery-failure/stale-request/recovery, disappearance, and cancellation scenarios.
- **Manual acceptance:** The product owner verified application build/launch, Market Data, and empty storage after the R1 implementation. No admitted dataset was available, so dataset-dependent checks—import, selection, observation/provenance review, filtering, navigation with a loaded dataset, explicit refresh, and price-label inspection—remain pending for UI2-B; they are not recorded as passed. No screenshots are available. The preceding section contains synthetic CSV/JSON preparation and supported CLI instructions for that acceptance.

F1-F3 are accepted; Desktop and Desktop test-project builds succeeded and the 21 focused automated tests passed. UI2-A-R2 and additional regression testing are not required. Dataset-dependent manual acceptance remains pending and is covered by the UI2-B acceptance preparation. UI2-C charting and UI2-D consolidated product-owner acceptance remain deferred. Existing scientific verification deferrals and data redistribution restrictions remain unchanged.
