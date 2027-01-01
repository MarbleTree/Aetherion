# Aetherion Desktop UI1 Implementation Plan

**Status:** UI1 authorized and implemented for review on `draft/Desktop-UI1`, based directly on approved UI0 revision `1a3b2aa296ee3baf50da1e8079d09d5c755324c5`. No UI0-R1 is required. See `DESKTOP_UI1_IMPLEMENTATION.md` for actual implementation and validation results.

## Approved decisions and scope

D1 approves Windows-first WPF/.NET 10 (`net10.0-windows`), C#/XAML, MVVM, CommunityToolkit.Mvvm, Microsoft.Extensions.DependencyInjection/Logging, an initial dark theme and local in-process execution. D2 accepts the existing Application-to-Research dependency for now; no refactor is included. Desktop must not directly reference Research, research runners or CLI, and ViewModels must not expose runner contracts. D3 requires incremental feature-driven package additions; ScottPlot.WPF 5.1.59 is deferred to UI2. D4 keeps existing platform-neutral test projects unchanged and permits a small Windows-targeted test project. D5 retains file-based dataset storage, authorizes no database and permits preference persistence to be deferred.

UI1 establishes WPF startup/shutdown, a desktop-local composition root, DI, Debug logging, an MVVM shell, navigation, a dark theme, truthful status/error presentation and application lifecycle management. It does not implement market data, scientific analysis, interactive charts, comparison, forecasting or persistence.

## Project and package design

Create one executable at `Aetherion/src/Aetherion.Desktop/Aetherion.Desktop.csproj` with `WinExe`, `net10.0-windows` and `UseWPF=true`. Inherit nullable, implicit usings, analyzers and warnings-as-errors from `Directory.Build.props`. Keep it under `/src/` in `Aetherion.slnx`.

The central package pins implemented in UI1 are:

| Package | Version | Purpose |
|---|---:|---|
| `CommunityToolkit.Mvvm` | 8.4.2 | Observable shell/navigation state and commands. |
| `Microsoft.Extensions.DependencyInjection` | 10.0.16 | Desktop-local composition and constructor injection. |
| `Microsoft.Extensions.Logging` | 10.0.16 | Startup/shutdown and navigation diagnostics. |
| `Microsoft.Extensions.Logging.Debug` | 10.0.16 | Visual Studio Debug output provider. |

All four direct packages and the resolved Microsoft.Extensions transitive dependencies declare MIT in NuGet metadata. No existing package versions are upgraded. Do not add ScottPlot.WPF in UI1; UI2 is the first chart milestone. Do not add Generic Host or a separate System.Text.Json package.

UI1 Desktop has no Aetherion project references. It does not reference Application, MarketData, Analysis, Research, Visualization, TensorSpace or CLI. The accepted Application-to-Research relationship is untouched. No separate presentation-core project is introduced.

## Internal organization

Use only folders/types required for the implemented shell: `App.xaml` and `App.xaml.cs`; `Composition`; `Shell`; `Navigation`; `Resources/Themes`; and `Resources/Styles`. The shell uses a single content template for explicit placeholder page state rather than empty page-specific abstractions. A dedicated `tests/Aetherion.Desktop.Tests` target uses `net10.0-windows` and references Desktop; existing test targets remain unchanged.

## Lifecycle and user experience

- `App.xaml` declares `OnMainWindowClose`; `App.OnStartup` builds and validates the provider, resolves the main window, sets `Application.MainWindow` and shows it.
- Startup errors are logged when the logger is available and shown in an error dialog. `App.OnExit` logs shutdown and disposes the owned provider.
- Logging uses one Microsoft.Extensions pipeline with the Debug provider. No credentials, source market rows or sensitive user data are logged; no persistent sink or Generic Host is added.
- The grid shell has identity/navigation, a context header, page content and a status bar. It shows no loaded instrument, dataset, metrics or forecast unless real state exists.
- Seven navigation destinations are observable and selectable. Unimplemented pages explicitly say planned/unavailable; Forecasting says unavailable/future and contains no forecast values or trading controls.
- Status is Ready on idle, and Error is used only for a real navigation error. No Working state or progress is simulated. ViewModels remain WPF-control independent.

## Focused validation plan

- Restore and build the Desktop project with zero warnings/errors.
- Resolve the shell ViewModel and navigation service from the validated composition root; test navigation, selected-item state, unavailable pages, error presentation and provider disposal.
- Run only the dedicated Windows-targeted desktop tests; do not make platform-neutral projects Windows-dependent or run a full regression suite.
- Launch locally on Windows. Verify startup, resize, all seven destinations, selected state, unavailable/future labels, no fabricated forecasts and clean close. Record any GUI/screenshot limitation truthfully.
- Capture real dashboard, Scientific Analysis placeholder and Forecasting unavailable screenshots only when local GUI capture works; never fabricate them.

## Acceptance and boundaries

UI1 code and focused validation are complete; product-owner acceptance remains pending. Startup and clean shutdown were exercised locally. The UIA smoke navigated all seven destinations and resized the live window; focused tests passed. The three actual window screenshots are retained under `docs/desktop/screenshots/`; the session image reader could not visually inspect them, so visual approval remains with the product owner.

No UI2 data/chart work, UI3 engine integration, UI4 comparison, UI5 forecasting, FD6, TensorSpace change, market-data package, new database, installer, full regression suite, GitHub Actions run or main merge is authorized by this milestone.
