# Desktop UI2-B — CSV Import and Admission

## Authorization and UI2-A closure

UI2-B was implemented on `draft/Desktop-UI2` from the approved UI2-A-R1 base `02a4ff1c7f6be95b5c61ee826e9e9377e8512ba0`. UI2-B-R1 corrections F1/F2 were reviewed against `2993a6233b8f1deab8ec02068d92d68593e43307`; the overall UI2-B architecture is approved, and only F1/F2 were in scope. No main merge was performed. This document records implementation evidence and preparation for review; it does not claim product-owner acceptance of UI2-B or authorize UI2-C.

UI2-A and UI2-A-R1 closure decisions are retained:

- F1-F3 corrections were accepted. Desktop and its Windows-targeted test project builds were reported successful, and all 21 focused automated tests were reported passing.
- The product owner verified application build/launch, the Market Data workspace, and empty storage.
- Dataset-dependent UI2-A manual checks were not performed because no locally admitted dataset existed and UI2-A had no import interface. These checks are explicitly deferred to UI2-B, not recorded as passed.
- UI2-A-R2 and additional regression testing are not required.
- Original UI1 closure and its nonblocking Debug-output/startup-failure-injection limitations remain recorded in [DESKTOP_UI2A_IMPLEMENTATION.md](DESKTOP_UI2A_IMPLEMENTATION.md).

## Existing import and admission contracts

The Desktop calls the production `Aetherion.Application.HistoricalData.HistoricalDatasetImportWorkflow` in-process. It does not launch the CLI, parse packages, validate observations, calculate checksums/fingerprints, or implement parallel quality/readiness logic.

- Existing `ImportAsync(string configurationPath, CancellationToken)` continues to load the versioned JSON configuration and delegates into the same shared importer/persistence implementation.
- New `ImportAsync(HistoricalDatasetImportConfiguration configuration, CancellationToken)` accepts the existing typed configuration directly. Its source path, storage directory, specification, and trading calendar are supplied without creating a temporary JSON file. The typed path validates nonblank paths and the source filename/specification match, then uses the existing bounded file read, `IHistoricalMarketDataImporter`, import-ID creation, and `HistoricalDatasetArtifactStore.SaveAsync` path.
- `HistoricalDatasetImportConfigurationLoader`, `HistoricalDatasetImportSpecification`, `HistoricalImportCalendarResolver`, `CsvHistoricalMarketDataImporter`, `HistoricalDatasetArtifactStore`, and the existing import result/quality/readiness/provenance contracts remain authoritative. The existing CLI configuration-file path is preserved; `HistoricalDatasetImportWorkflowIntegrationTests.ImportWorkflow_PersistsImmutableAuditablePackageAndSupportsCliCommands` remains the CLI compatibility test.
- The existing package store keeps its immutable package semantics under `<storageRoot>\historical-data\imports\<importId>`. A failed/rejected result may still be persisted by the production workflow for diagnostics; Desktop does not expose it as a browseable successful dataset.

### Supported CSV format

The importer accepts UTF-8 CSV (a UTF-8 BOM is permitted) with exact, case-sensitive headers in any order:

- Required: `Date`, `Open`, `High`, `Low`, `Close`, `Volume`.
- Optional: `AdjustedClose`, `DataAvailableAtUtc`, `ProviderRevisionId`. Each optional column must be explicitly enabled in the import configuration; an unconfigured or unsupported header is rejected.
- Session dates use `yyyy-MM-dd`; decimal values use invariant notation. `DataAvailableAtUtc` values must be ISO UTC timestamps ending in `Z`.
- The source file is read in place, never modified or copied by Desktop. The existing importer/workflow enforces its source-size bound (16 MiB).

No arbitrary column mapping, provider download, CSV format detection, or scientific admission-rule changes were added.

### Metadata and supported policies

The dialog requires the selected source file, dataset identifier, instrument identifier, symbol, exchange, currency, asset type, a price-adjustment policy, a volume-adjustment policy, and explicit confirmation of the only current calendar, `us-equity` version `1.0`. Asset type choices are the existing `Equity` and `Etf` values. The calendar resolver uses the configured instrument exchange and any explicitly supplied exceptional closures; it is not a general calendar selector.

Source format/version are fixed to the importer contract (`csv`/`1`). Optional metadata remains blank/unknown unless supplied: source identifier, declared market/time zone, provider revision, provider price/volume methodology, source retrieval timestamp, and exceptional calendar closures. The filename-derived dataset identifier is only a suggestion and can be edited. Retrieval time must be supplied as UTC ending in `Z`; it is never filled with the current time.

The UI uses existing policy enum values. Price adjustment: `Unknown`, `Raw`, `SplitAdjusted`, `DividendAdjusted`, `TotalReturnAdjusted`, `ProviderDefined`. Volume adjustment: `Unknown`, `Raw`, `SplitAdjusted`, `ProviderDefined`. Availability: `UnknownHistoricalAvailability` or `ExplicitPerObservation`; the reserved `DocumentedProviderPolicy` is not offered because v1 rejects it. Missing sessions: `Warn` or `RejectImport`. Duplicate sessions: `RejectImport` or `ExcludeDuplicateRows`. Invalid rows: `RejectImport` or `ExcludeInvalidRows`. `ProviderDefined` requires its corresponding methodology text; explicit per-observation availability requires the matching CSV column. Unknown source retrieval/provenance remains null/Unknown.

## Desktop workflow and state behavior

The Market Data workspace now exposes **Import CSV** and opens a modal WPF import window. Standard Windows file selection is isolated behind `IHistoricalCsvFileSelectionService`. The dialog shows the selected path, required CSV columns, metadata fields, validation errors, operation status, actual returned result, quality diagnostics, readiness limitations, and provenance limitations. No fake percentage progress is shown.

Configuration and file accessibility are checked before execution. The existing workflow runs off the WPF dispatcher through an asynchronous MVVM command. Repeated execution is disabled while active; cancellation is supported through the existing importer/workflow token path. If cancellation happens during persistence, the UI does not claim rollback: it states that any already committed package remains stored and can be verified by refresh.

Admission success is distinct from research readiness. The dialog displays the actual `Succeeded` result, stored `ImportId`, source checksum, research fingerprint, input/accepted/rejected counts, session coverage, missing sessions, warning/error counts, quality diagnostics, readiness status/reasons, provenance limitations, and price/volume semantics. Warning-bearing admitted data remains visibly warning-bearing. Readiness is not presented as suitability for every experiment. A rejected diagnostic artifact is not listed as a browseable dataset.

After an admitted/persisted result, the workspace clears the list filter, runs the existing cancellable verified catalog refresh, locates the item by the exact returned `ImportId`, and retrieves it through the existing verified `GetAsync` path. Only that verification path updates observations and shared `SelectedDatasetContext`. A catalog refresh failure or exact-ID retrieval failure is reported as “persisted, but not loaded”; no import observations are injected directly. A canceled or rejected import does not refresh or invalidate an unrelated selected dataset. Existing UI2-A-R1 selection generation, stale-request, filtering, and refresh protections remain in force.

## Dependencies and project boundaries

No project reference or package dependency was added. Desktop still directly references `Aetherion.Application`; its existing references provide MarketData and Domain transitively. The Windows Desktop test project already references the existing contracts. WPF types and dialog/view-model behavior remain in Desktop. No Analysis, Visualization, ScottPlot.WPF, provider, database, numerical, Research, or CLI reference was added to Desktop. The accepted transitive Application-to-Research dependency is unchanged.

## Focused build/test verification and GUI status

The following focused builds succeeded during this implementation:

- `Aetherion.Desktop.csproj`
- `Aetherion.Desktop.Tests.csproj`
- `Aetherion.IntegrationTests.csproj`

Focused tests were added for typed workflow persistence/discovery, import configuration and result behavior, warnings and unknown provenance, unsupported CSV headers, cancellation/duplicate prevention, exact-ImportId workspace selection, unsuccessful-import exclusion, preservation of a prior selection after rejection, and persisted-but-refresh/retrieval-failed outcomes. Existing CLI import integration coverage remains present.

The Windows-targeted Desktop test project ran all 30 tests after the final edits: 30 passed, 0 failed, and 0 skipped. An initial focused integration-test attempt during UI2-B was blocked by Windows Application Control (`0x800711C7`); during UI2-B-R1, the typed-workflow calendar-consistency test and existing JSON/CLI compatibility integration test both passed (2/2). No attempt was made to bypass the earlier policy block. No GitHub Actions, full regression suite, scientific acceptance campaign, or GUI/manual smoke test was run. No screenshots were captured.

## Manual validation preparation

From the repository root `D:\workspace\Aetherion`, launch Desktop:

```powershell
dotnet run --project .\Aetherion\src\Aetherion.Desktop\Aetherion.Desktop.csproj
```

The default local storage root is `%LOCALAPPDATA%\Aetherion\MarketData`. To produce a deliberate missing-session warning with synthetic data, create a local file such as `C:\AetherionTest\synthetic-demo.csv` with these exact contents (test data only; not provider data):

```csv
Date,Open,High,Low,Close,Volume
2023-01-03,100,101,99,100,1000
2023-01-05,102,103,101,102,1100
```

Then:

1. Open **Market Data** and click **Import CSV**.
2. Select `synthetic-demo.csv`; review/change the suggested dataset identifier to `synthetic-demo-2023`.
3. Explicitly enter instrument ID `US:NYSE:DEMO`, symbol `DEMO`, exchange `NYSE`, currency `USD`, and asset type `Equity`. These are settings for this synthetic fixture, not defaults for other instruments.
4. Enter source identifier `synthetic-test-data`, declared market `NYSE`, and time zone `America/New_York`. Keep source retrieval time, provider revision, and provider methodology blank because none exists for this synthetic file.
5. Choose `Unknown` for price and volume adjustment and `UnknownHistoricalAvailability`; confirm the supported `us-equity 1.0` calendar. Set missing-session policy to `Warn`; leave duplicate and invalid-row policies at `RejectImport`. Leave all optional CSV-column flags unchecked.
6. Import and inspect the actual stored ImportId, checksum/fingerprint, accepted/rejected row counts, missing-session warning, readiness, and explicit unknown provenance. After a successful import the dialog becomes read-only; close it to return the successful ImportId to Market Data. The workspace should refresh, find that exact ImportId, verify it, select it, show its observations, and synchronize shared context.
7. Filter the list, navigate to another destination and back, and run an explicit refresh. Confirm the selected dataset is retained when visible and no result is claimed loaded after a failed verification.
8. Close and restart Desktop using the same user profile/storage root. The package should remain discoverable; select it again and verify observations/metadata. Open a new Import CSV dialog for any subsequent import; each successful dialog session accepts only one successful import. Close the application cleanly.

### Existing SPY CSV

The existing A1.8 SPY CSV is not bundled in the repository and must not be downloaded, copied into the checkout, or redistributed. Its documented expected header is already the importer’s exact supported form: `Date,Open,High,Low,Close,AdjustedClose,Volume`. If the authorized external file is available and its actual header matches, it can be selected directly with **AdjustedClose** enabled; no header conversion is needed. A different Yahoo export using `Adj Close` (with a space), additional unconfigured columns, or other headers is not this supported CSV format and will be rejected; there is no general-purpose mapping UI.

For the exact recorded A1.8 SPY file only, use the existing metadata recorded in `samples/a1.8/SPY_Aetherion_A1_8_IMPORT.json` and `samples/a1.8/SPY_Aetherion_A1_8_PROVENANCE.md`: instrument `US:NYSEARCA:SPY`, `SPY`, `NYSEARCA`, `USD`, `Etf`; source identifier `Yahoo Finance chart response (user-provided; provenance document)`; declared market `US`; time zone `America/New_York`; calendar `us-equity`/`1.0`; exceptional closure `2025-01-09`; volume `Unknown`; availability `UnknownHistoricalAvailability`; missing-session policy `Warn`; duplicate/invalid-row policies `RejectImport`; enable only `AdjustedClose`. Keep source retrieval time and provider revision blank. The recorded price policy is `ProviderDefined` solely to preserve the user-supplied Yahoo adjusted-close field, with this explicit caveat from the existing record: “Yahoo Finance chart indicators.adjclose[0].adjclose field preserved as supplied; exact corporate-action methodology and revision lineage are not documented in supplied provenance and are not independently verified.” This does not assert a specific split/dividend rule or point-in-time evidence. Do not reuse these settings for a different SPY export or claim its usage terms are resolved. The original source JSON is unavailable and the existing guide says the converted CSV and source terms cannot be independently replayed/confirmed.

## Consolidated product-owner acceptance checklist

The following UI2-A dataset checks remain pending until performed with an admitted dataset. UI2-B implementation/build completion is not manual acceptance.

| Acceptance item | Status |
|---|---|
| Launch application on Windows | UI2-A baseline launch was owner-verified; UI2-B manual recheck pending |
| Empty storage behavior | Owner-verified for UI2-A |
| Open Market Data and import dialog | Pending |
| Import supported synthetic CSV successfully | Pending |
| Catalog registration and exact ImportId selection | Pending |
| Verified observation retrieval and shared context | Pending |
| Source Close vs provider/normalized adjusted-price semantics | Pending |
| Quality diagnostics, readiness, and provenance limitations | Pending |
| Dataset filtering and selected-state behavior | Pending |
| Navigation away/back with loaded dataset | Pending |
| Explicit refresh and verification-failure behavior | Pending |
| Persistence after application restart | Pending |
| Invalid/unsupported CSV and admission-error handling | Pending |
| Clean application shutdown after import | UI1 shutdown was owner-verified; UI2-B manual recheck pending |

## UI2-B-R1 focused corrections

Reviewed base: `2993a6233b8f1deab8ec02068d92d68593e43307`. Only F1 calendar consistency and F2 single-success dialog lifecycle were authorized; UI2-C remains out of scope.

- **F1 — Canonical calendar:** `HistoricalDatasetImportWorkflow` resolves the calendar from the persisted import specification, verifies the caller-supplied calendar is the existing `UsEquityTradingCalendar` with the same normalized exchange and exact exceptional-closure set, rejects conflicts, and passes the canonical instance to import. `UsEquityTradingCalendar.ExceptionalClosures` exposes its immutable configuration for this comparison. The JSON configuration loader already resolves from the specification and remains compatible. The typed-workflow test admits a package with an exceptional closure, retrieves it through deterministic artifact replay, and verifies a conflicting calendar is rejected without creating another package.
- **F2 — Dialog lifecycle:** The first successful persisted import makes the dialog read-only, disables further import and file-selection commands, prevents metadata setters from changing the displayed result, and retains the successful stored result and ImportId until Close. Validation failures, rejected imports, and cancellations remain retryable. Close returns the successful dialog result to Market Data; the existing exact-ImportId refresh/retrieval path is unchanged. A new transient dialog/ViewModel permits a subsequent import.
- **Focused validation:** Application, Desktop, Desktop.Tests, and IntegrationTests builds succeeded. All 30 Desktop tests passed (0 failed, 0 skipped). The focused typed-workflow test and existing JSON/CLI compatibility integration test both passed (2/2). No GUI/manual smoke test or screenshots were produced; product-owner acceptance remains pending.

## UI2-B-R2 focused corrections

Reviewed base: `2a0c321c84ecd3d6a2ee40f53f2f1cb9e09223dd`. Product-owner feedback was that dropdowns were unreadable (light foreground on a light popup) and that closing a successful import dialog did not populate Market Data. Only F3 and F4 were authorized; import UX redesign and UI2-C remain deferred.

- **F3 — Root cause/correction:** The shared control dictionary had no implicit `ComboBox` or `ComboBoxItem` styles. The dark `Window` supplied a light inherited foreground, while the platform popup retained its light default background. Added shared styles using existing dark theme brushes: surface background and primary text for closed controls and popup items, hover/selection surfaces with readable primary text, and secondary text on disabled controls. Default control templates and keyboard/mouse interaction are retained.
- **F4 — Trace and correction:** Source tracing confirms the storage root is injected once by `DesktopCompositionRoot` into both importer configuration and `HistoricalDatasetWorkspaceReader`, and the dialog service returns the transient ViewModel's successful `ImportId` after `ShowDialog` closes. It also identified a fragile code path: the follow-up catalog refresh was routed through a second generated command while the import command remained active around the synchronous modal dialog. The import operation now directly awaits the existing `RefreshAsync` core after clearing the filter, then locates the exact ImportId and uses the unchanged verified `GetAsync` path. Refresh/retrieval failures still produce explicit persisted-but-not-loaded status. Added a focused WPF test that drives the actual dialog service/window, real artifact store/reader, and bound Market Data view, then checks selected identity, observations, details, and shared context. Because Windows Application Control blocked test execution before assertions and no GUI run was possible, the runtime root cause is not confirmed; the command-path change is a code-level correction that still requires manual acceptance.
- **Focused validation:** Desktop and Desktop.Tests builds succeeded. A focused run of the new WPF tests was blocked before assertions because Windows Application Control denied loading `Aetherion.Desktop.dll` (`0x800711C7`); no test pass is claimed for F3/F4 runtime behavior. The GUI was not launched for manual verification; no screenshot or visual-acceptance claim is made. Do not bypass the policy.
- **Deferred work/limits:** F5's simplified import experience, automatic header detection, identifier generation, presets, configuration/advanced-settings redesign, and all other import UX improvements are explicitly deferred. Yahoo Finance retrieval remains future work; no provider, online retrieval, batch import, charting, admission change, or scientific behavior change is included. Product-owner manual verification remains pending; existing scientific verification deferrals and data redistribution restrictions remain intact.

## UI2-B-R3 basic control readability

Approved base: `0a658be115e665ad9dc3772e2d5ce8eaf880cbab`. Only basic readability corrections were authorized.

- **Button:** Replaced the platform-dependent visual with a small shared template that binds content/foreground and explicitly applies the existing surface, hover, pressed, focus, and disabled theme brushes. Disabled Cancel refresh/import controls therefore retain a dark surface and readable secondary text.
- **ComboBox:** Replaced the platform-dependent control template with an explicit selected-value presenter, arrow, and popup surface. ComboBoxItem now has an explicit content template and readable normal, highlighted, selected, disabled, and disabled-parent states. Theme brush references are dynamic so they resolve from the shared merged theme dictionaries and remain consistent in the popup.
- **DataGrid:** Added shared styles for the grid surface, headers, rows, cells, text, horizontal grid lines, hover, and selected rows, all using existing theme brushes.
- **Import rejection clarification:** The product-owner screenshot shows the existing rejection diagnostic explaining that a diagnostic artifact was persisted but is not browseable. This confirms that the empty catalog was due to rejected admission; it does not demonstrate a successful-import refresh failure. No admission rules or artifact behavior were changed. The R2 post-dialog refresh and verified exact-ImportId retrieval implementation are unchanged.
- **Validation:** Desktop and Desktop.Tests builds succeeded. Focused rendered-WPF tests for ComboBox/popup and disabled button/selected DataGrid states passed (2/2). Existing production dialog-to-workspace and rejected-import preservation tests passed (2/2). These tests are not product-owner visual acceptance. No manual app GUI verification or screenshot was performed; no Windows Application Control block occurred during the focused R3 test runs.
- Import dialog redesign, F5/general UX work, admission changes, Yahoo Finance, and UI2-C remain out of scope. Existing scientific verification deferrals remain.

## Known limitations and stop condition

The Desktop UI2-B import path has not been manually exercised or visually reviewed here; the product owner must execute the preparation steps and checklist above. Existing CSV admission, normalization, quality, readiness, identity, checksum, and immutable-store behavior is unchanged. Existing scientific verification deferrals and data redistribution restrictions remain intact. ScottPlot.WPF and interactive charts remain deferred to UI2-C; UI2-D consolidated product-owner acceptance is also deferred. Stop for architectural review; do not begin UI2-C.
