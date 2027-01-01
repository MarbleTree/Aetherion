# Desktop UI2 Implementation Plan

## Authorization and baseline

UI2-A and UI2-A-R1 implementation closure were approved at `02a4ff1c7f6be95b5c61ee826e9e9377e8512ba0`. The current authorization is limited to UI2-B on the existing `draft/Desktop-UI2` branch. Do not merge to `main`; after UI2-B, stop for architectural and product-owner review. UI2-C is not authorized.

UI1 closure is recorded as follows: the Desktop build reportedly completed with zero warnings and errors; all 10 focused automated tests reportedly passed; the product owner verified Windows launch, all seven navigation destinations, dark-theme readability and window layout, truthful identification of unavailable functionality, and application startup/shutdown. No UI1-R1 or further regression testing is required. Preserve these nonblocking limitations: Debug output was not independently captured, startup failure injection was not performed, Windows-targeted build requirements remain distinct from platform-neutral scientific builds, and UI1 placeholders/hardcoded dataset context are expected to evolve during UI2.

## UI2 milestone subdivision

| Milestone | Scope | Authorization |
|---|---|---|
| UI2-A — Historical data integration and dataset browsing | Existing local storage integration, dataset discovery/listing, exact-identity selection, verified retrieval, observation browsing, quality/provenance display, and shared selected-dataset context. | Implementation closed at the approved UI2-A-R1 base; dataset-dependent manual checks remain pending. |
| UI2-B — CSV import and admission workflow | User file selection, source metadata, existing import/admission execution, quality results, and persistent dataset registration. | Authorized and implemented on `draft/Desktop-UI2` for review; product-owner acceptance remains pending. |
| UI2-C — Interactive historical price visualization | ScottPlot.WPF 5.1.59, historical chart, pan/zoom, cursor inspection, and price-field selection. | Deferred; not authorized here. |
| UI2-D — Workspace integration and acceptance | Integrated workspace behavior, focused usability corrections, and product-owner manual acceptance. | Deferred; not authorized here. |

## UI2-A implementation approach

1. Reuse the production `HistoricalDatasetArtifactStore` for listing and exact `ImportId` retrieval. Its existing `ListAsync` and `GetAsync` verification paths remain authoritative for package checksums, replay validation, dataset identity, quality, and readiness. Do not copy parser, admission, integrity, identity, quality, or readiness logic into Desktop.
2. Add only the Desktop-to-Application project reference required to use the store. Keep WPF, UI state, and WPF projections in Desktop. Do not add Analysis, Visualization, ScottPlot.WPF, providers, numerical or database dependencies, or direct Research references.
3. Configure an injectable, user-writable storage root defaulting to `%LOCALAPPDATA%\Aetherion\MarketData`. Follow the existing store layout beneath that root; do not discover CLI roots, create data automatically, or change existing packages.
4. Extend UI1 navigation with a dedicated Market Data view and persistent ViewModel. Keep the remaining six destinations truthful placeholders. Bind the shell header/status to a shared verified dataset context rather than hardcoded symbols or dataset claims.
5. List stored datasets as distinct package identities, even when instrument identifiers match. Permit a simple instrument/dataset filter and manual refresh; never auto-select a dataset.
6. Retrieve the selected package by its exact `ImportId` using verified storage retrieval. Clear previous observations and context before a new retrieval, distinguish empty/loading/loaded/unavailable/failure states, cancel obsolete requests when possible, and guard against late results replacing a newer selection.
7. Bind the read-only, virtualized observation table directly to existing observations, keeping raw close, provider adjusted close, and normalized adjusted close distinct. Present only available metadata and existing quality/readiness/provenance results; mark absent metadata as unavailable and do not infer experiment suitability from admission/readiness.
8. Reuse the Windows-targeted Desktop test project with isolated temporary storage. Focus tests on empty storage, multiple packages for one instrument, exact retrieval, context synchronization, integrity failure, stale results, unavailable metadata, and navigation/workspace retention. Do not run full regression or hosted workflows.

## Acceptance and stop conditions

UI2-A closure is recorded above; its dataset-dependent product-owner checks remain pending. UI2-B and focused UI2-B-R1 corrections are complete for architectural review with no new project/package references, a typed workflow entry point that preserves the CLI JSON path, supported CSV metadata/quality presentation, and exact-ImportId verified workspace integration. Desktop, Desktop.Tests, and IntegrationTests builds succeeded; all 30 Desktop tests and both focused import integration tests passed. No manual GUI validation was performed. See `DESKTOP_UI2B_IMPLEMENTATION.md` for the F1/F2 decisions, exact contracts, manual instructions, pending acceptance checklist, and known limitations. Stop for architectural review; do not begin UI2-C.

## UI2-B implementation and review state

- Reuse `HistoricalDatasetImportWorkflow` and its `HistoricalDatasetImportConfiguration`. The new typed overload and existing JSON-config CLI overload share the same bounded source read, importer, ImportId generation, and immutable artifact-store save path.
- The dialog supports only the existing strict CSV schema: required `Date,Open,High,Low,Close,Volume`; optional exact `AdjustedClose`, `DataAvailableAtUtc`, and `ProviderRevisionId` columns when configured. UI metadata and policies use existing specification, enum, and `us-equity` 1.0 calendar contracts; unknown source provenance stays unknown.
- WPF dialog/file-picker/MVVM state remains in Desktop. No project references or packages changed. Import runs asynchronously with cancellation and duplicate-execution prevention. A rejected diagnostic artifact is not listed as browseable; admitted data is catalog-refreshed and retrieved by exact ImportId before context changes.
- Desktop, Desktop.Tests, and IntegrationTests builds succeeded; all 30 Desktop tests passed. The initial focused integration attempt was blocked by Windows Application Control (`0x800711C7`); during UI2-B-R1, the typed-workflow and existing JSON/CLI compatibility tests passed (2/2). No manual GUI checks or screenshots were produced. Product-owner manual acceptance remains pending.
- The exact supported contract, synthetic test-data steps, SPY provenance/settings, acceptance checklist, and known limitations are in `DESKTOP_UI2B_IMPLEMENTATION.md`. UI2-C charting and UI2-D acceptance remain deferred; stop for architectural/product-owner review.

## UI2-B-R1 focused corrections

Reviewed UI2-B revision: `2993a6233b8f1deab8ec02068d92d68593e43307`. Only F1 and F2 were authorized.

- Resolve the initial import calendar from the persisted specification. Reject a caller-supplied calendar whose supported implementation, exchange, or exceptional closures differ, and use the canonical resolved instance for import so artifact replay applies identical semantics. Preserve the JSON-config CLI entry point.
- After successful persistence, make the import dialog read-only and disable further import/file selection; retain the result/ImportId and return it when closing. Validation failures, admission rejections, and cancellations remain retryable; each new dialog is a new import session.
- Application, Desktop, Desktop.Tests, and IntegrationTests builds succeeded. Desktop tests passed 30/30; the focused typed import and existing JSON/CLI compatibility integration tests passed 2/2. GUI/manual validation was not performed; acceptance remains pending. UI2-C remains unauthorized.

## UI2-A-R1 focused corrections

Reviewed revision: `f497175e473e4441288d24ee20a5911929e2d997`. R1 is limited to selection/filtering preservation, refresh failure state, and price-field presentation; it does not authorize UI2-B.

- Use a stable WPF collection view for dataset filtering. Preserve selection and loaded state by exact `ImportId` when visible; clear selected data/context when excluded; do not reselect automatically when the filter is cleared. Reconcile refresh results without replacing unchanged item objects.
- Discover on first Market Data activation only. Returning through shell navigation preserves the loaded workspace; an explicit refresh still retrieves and verifies the selected dataset.
- Invalidate data/context before discovery. On discovery failure, clear stale catalog/selection and prevent late requests from restoring context; distinguish cancellation from integrity failure. Keep the existing artifact store's verification and all-or-fail behavior unchanged.
- Label `Close` as source-defined; retain separate provider-adjusted and normalized-adjusted fields and show the existing adjustment policy.
- Add focused coverage for actual WPF selection binding, shell navigation, refresh re-verification, disappearance, failure/stale-request invalidation, recovery, and cancellation.

R1 Desktop and test-project builds succeeded. Visual Studio Test Explorer and `dotnet test ... --no-build` each passed **21/21** focused Desktop tests with zero failures and zero skips. GUI/manual validation and screenshots were not performed. Keep the documented CLI synthetic-data preparation procedure for product-owner acceptance and stop for architectural review before any UI2-B work.
