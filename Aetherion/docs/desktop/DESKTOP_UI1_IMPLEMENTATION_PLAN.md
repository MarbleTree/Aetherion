# Aetherion Desktop UI1 Implementation Plan

**Status:** Planning only. UI1 is not authorized by UI0 and must not start until the UI0 technology/architecture proposal is reviewed and approved, followed by explicit UI1 authorization.

## Objective and boundary

Create a minimal, maintainable WPF desktop foundation: application lifecycle, composition root, logging, MVVM, main shell, navigation, initial dark theme and truthful status management. UI1 does not implement historical data import/browsing, scientific analysis, interactive charts, comparisons, forecasting, trading controls, provider access, persistence of market data, or any numerical algorithm. Placeholder pages must not imply that these features are functional.

## Preconditions

1. Product owner and architect approve WPF, Windows-only initial support, `net10.0-windows`, MVVM and initial theme direction.
2. Product owner approves the initial navigation and whether Forecasting appears as a clearly unavailable future destination.
3. Resolve whether Desktop may carry the current `Aetherion.Application -> Aetherion.Research` transitive reference, or authorize a separate scoped decoupling first. UI1 must not directly reference or invoke Research/runner types.
4. Approve package versions/license review and ScottPlot.WPF 5.1.59 native dependency packaging approach. ScottPlot.WPF need not be added until the UI milestone that introduces charts; the package metadata match is documented in `DESKTOP_TECHNOLOGY_DECISION.md`.
5. Authorize UI1 implementation on a branch based on the reviewed UI0 commit. No main merge is implied.

## Proposed project and solution changes

Create `Aetherion/src/Aetherion.Desktop/Aetherion.Desktop.csproj` as a WPF executable targeting `net10.0-windows`, with `<UseWPF>true</UseWPF>`. Add it to the existing `Aetherion/Aetherion.slnx` under `/src/`.

For UI1, add only dependencies the shell uses:

- `CommunityToolkit.Mvvm` for observable ViewModels and commands.
- `Microsoft.Extensions.DependencyInjection` for desktop-local composition.
- `Microsoft.Extensions.Logging` with `Microsoft.Extensions.Logging.Debug` for development diagnostics in Visual Studio's Debug output; do not add a second logging framework or a persistent log sink in UI1.
- Use the .NET 10 `System.Text.Json` runtime APIs only if preferences/theme serialization is included; UI1 may defer persistent preferences.

Use central package management in `Aetherion/Directory.Packages.props` if approved. Package versions are intentionally not fixed here except that `ScottPlot.WPF` 5.1.59 matches ScottPlot 5.1.59 for a future chart milestone. Do not upgrade existing dependencies. UI1 shell does not need `Aetherion.Visualization`, CLI, research or TensorSpace project references. Add Application/MarketData references in UI2 and Analysis/Visualization references in UI3 only when consumed; Domain is direct only if a Desktop API actually exposes/uses its types.

## Proposed internal file organization

```text
Aetherion/src/Aetherion.Desktop/
  Aetherion.Desktop.csproj
  App.xaml
  App.xaml.cs
  Composition/DesktopCompositionRoot.cs
  Shell/MainWindow.xaml
  Shell/MainWindow.xaml.cs
  Shell/MainWindowViewModel.cs
  Navigation/INavigationService.cs
  Navigation/NavigationService.cs
  Navigation/NavigationDestination.cs
  Navigation/NavigationItemViewModel.cs
  Views/DashboardView.xaml
  Views/MarketDataView.xaml
  Views/ScientificAnalysisView.xaml
  Views/ComparisonView.xaml
  Views/ForecastingView.xaml
  Views/WorkspaceView.xaml
  Views/SettingsView.xaml
  ViewModels/PlaceholderPageViewModel.cs
  Presentation/Models/DesktopStatus.cs
  Resources/Themes/DarkTheme.xaml
  Resources/Styles/Controls.xaml
```

Keep the initial implementation smaller if a type/folder has no real behavior. Use one shell ViewModel and a small navigation contract rather than a general plugin or docking system. No separate presentation-core project is proposed.

## Implementation sequence

### 1. Create project and central package entries

- Add the Windows-targeted WPF executable with nullable, implicit usings, warnings-as-errors and analyzers inherited from `Directory.Build.props`.
- Set `<OutputType>WinExe</OutputType>` and `<UseWPF>true</UseWPF>`.
- Add only approved package entries and use central package versions.
- Add the project to the existing solution structure. Do not alter Aetherion.Analysis, Domain, TensorSpace or existing project references.

### 2. Establish startup, composition and disposal

- Use `App.xaml` for resources and `App.xaml.cs` as the composition root/lifecycle boundary.
- Build the DI container with desktop-only registrations for `MainWindow`, shell/navigation ViewModels and `INavigationService`.
- Configure a single `ILoggerFactory`/logger pipeline with the Debug provider. Exclude credentials, full source rows and sensitive provider input. Decide on a bounded persistent log destination during UI7 packaging/stabilization rather than adding one in UI1.
- Resolve/show the main window on startup. Catch only top-level startup failures to log and show a clear fatal message; do not hide service failures behind default data.
- On exit, dispose the service provider and any owned disposable application-level services. Avoid introducing Generic Host unless background lifetime/configuration needs justify the package.

### 3. Implement MVVM shell and navigation

- Build a simple grid-based `MainWindow`: navigation rail; context bar; content presenter; status bar.
- Use CommunityToolkit.Mvvm observable properties and commands for shell state. ViewModels must not reference WPF controls or compute scientific values.
- Navigate among Dashboard, Market Data, Scientific Analysis, Comparison, Forecasting, Workspace and Settings placeholders. Reuse one placeholder ViewModel/view where practical; do not build page-specific controls yet.
- Forecasting page is visibly marked future/unavailable and contains no generated price line, mock probability or order-related control.
- Keep main navigation selection and current page state in the shell. Navigation does not start any calculation or load a real dataset in UI1.

### 4. Apply initial theme and status behavior

- Add a small dark palette through resource dictionaries, with readable text, focus/selection states and consistent button/spacing styles.
- Avoid custom control libraries or complex theme switching. Keep contrast and accessibility for later review.
- Implement shell statuses such as Ready, Working, Canceled and Error only where real shell events exist. Do not show fake percentages or simulated data operations.
- Surface navigation/startup errors explicitly. Logging and user-facing messaging must not claim a successful operation when an exception occurred.

### 5. Add focused tests and manual smoke checks

- Preserve existing UnitTests/IntegrationTests/ResearchTests targets and do not turn them into Windows-only suites.
- Add a small `Aetherion.Desktop.Tests` project targeting `net10.0-windows` only if needed to exercise shell navigation/DI using WPF; keep it xUnit and reuse centrally pinned test package versions. This dedicated Windows target avoids changing the current `net10.0` test suite. If all testable shell logic can live in plain .NET code without WPF references, use existing tests instead and do not add a project merely for organization.
- Automated checks: Desktop project build; DI graph resolves required shell services; navigation state transitions among declared destinations; startup failure is surfaced; shutdown disposes owned services.
- Manual smoke: launch on supported Windows, verify dark theme and window resize/minimize/close; navigate all placeholders; confirm Forecasting is clearly unavailable and no trading controls/forecast values appear; inspect logs for startup/shutdown and absence of secrets.
- Do not run full regression tests as a blanket step; run only authorized targeted checks and record exact results.

## Expected UI1 deliverables

- WPF executable in the solution, targeting `net10.0-windows`.
- Desktop-local dependency injection and logging composition, with clean app shutdown.
- MVVM shell and navigation using a simple, maintainable layout.
- Initial dark theme and basic status/error presentation.
- Focused tests or smoke checklist, concise developer launch instructions and updated solution documentation.
- No scientific/data/trading behavior and no change to existing product or scientific contracts.

## Acceptance checklist

- [ ] UI0 framework and UI1 scope separately approved; branch base recorded.
- [ ] Desktop project uses inherited repository build settings and Windows-only WPF target.
- [ ] Project is included in `Aetherion.slnx` and builds without warnings/errors under the authorized environment.
- [ ] DI registration resolves only desktop shell components; no direct CLI, Research or runner reference is added.
- [ ] Logging works without exposing credentials/source data and startup/shutdown errors are explicit.
- [ ] Shell navigates all listed destinations; Forecasting remains unavailable and contains no fabricated result/control.
- [ ] Main window and WPF resources are only accessed on the dispatcher; no long-running task blocks the UI.
- [ ] Owned services are disposed on shutdown; focused checks pass; no full regression, hosted workflow or scientific campaign is started without separate authorization.
- [ ] No changes to TensorSpace, scientific algorithms, datasets, providers, generated PNG/report contracts or main branch.

## Explicit out of scope

UI2 data integration; UI3 analysis controls, engine execution, progress, charts or metrics; UI4 comparisons and persistence; UI5 forecast integration; UI6 watchlists; UI7 packaging/release stabilization; data redistribution decisions; commercial frameworks; new database; background job infrastructure; FD6 implementation; and scientific acceptance.
