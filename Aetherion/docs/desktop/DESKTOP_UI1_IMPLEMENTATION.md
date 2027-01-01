# Aetherion Desktop UI1 Implementation

**Status:** Implemented on `draft/Desktop-UI1` from approved UI0 revision `1a3b2aa296ee3baf50da1e8079d09d5c755324c5`; awaiting architectural and product-owner review. UI1 does not authorize UI2.

UI1 closure recorded for UI2-A baseline: approved base revision `404cc6c86a7945ee9e48fece205d3cdce79a3399`; Desktop build reported successful with zero warnings/errors; all 10 focused automated tests reportedly passed; product owner verified Windows application launch, seven navigation destinations, dark-theme readability/window layout, truthful unavailable-feature identification, and startup/shutdown; no UI1-R1 or additional regression testing required. Preserve limitations: Debug output was not independently captured, startup failure injection was not performed, Windows-targeted solution build requirements differ from platform-neutral scientific builds, and UI1 placeholder navigation/hardcoded dataset context were planned to evolve in UI2. Do not reopen UI1 for unrelated changes. Retain all scientific verification deferrals.

## Project structure and boundaries

```text
src/Aetherion.Desktop/
  Aetherion.Desktop.csproj
  App.xaml, App.xaml.cs
  Composition/DesktopCompositionRoot.cs
  Navigation/                       # destination enum, observable state, service
  Shell/MainWindow.xaml(.cs), MainWindowViewModel.cs
  Resources/Themes/DarkTheme.xaml
  Resources/Styles/Controls.xaml

tests/Aetherion.Desktop.Tests/
  Aetherion.Desktop.Tests.csproj
  DesktopNavigationTests.cs
```

The executable is `WinExe`, targets `net10.0-windows`, enables WPF and inherits nullable references, implicit usings, analyzers and warnings-as-errors from `Directory.Build.props`. It has no Aetherion project references. Desktop uses only the approved MVVM, DI and logging packages; no scientific engine, historical-data, Research, Visualization, TensorSpace or CLI dependency is present. `Aetherion.Desktop.Tests` is a small `net10.0-windows` project referencing the executable. Existing platform-neutral test targets and production references were not changed.

## Selected packages

Central versions in `Directory.Packages.props`:

| Package | Version | Purpose |
|---|---:|---|
| `CommunityToolkit.Mvvm` | 8.4.2 | Observable navigation state and command generation. |
| `Microsoft.Extensions.DependencyInjection` | 10.0.16 | Desktop-local composition and constructor injection. |
| `Microsoft.Extensions.Logging` | 10.0.16 | Application and navigation diagnostics. |
| `Microsoft.Extensions.Logging.Debug` | 10.0.16 | Single Debug-output logging provider. |

All four direct packages and the resolved Microsoft.Extensions transitive packages declare MIT in NuGet metadata. Restore resolved `Microsoft.Extensions.DependencyInjection.Abstractions`, `Microsoft.Extensions.Logging.Abstractions`, `Microsoft.Extensions.Options` and `Microsoft.Extensions.Primitives`, all 10.0.16. CommunityToolkit adds no transitive packages for the selected .NET 10 asset. Existing package versions were not upgraded. No `System.Text.Json` package, Generic Host, ScottPlot.WPF, commercial UI framework or persistent logging sink was added. ScottPlot.WPF 5.1.59 remains deferred until UI2 implements the first interactive chart.

## Composition and application lifecycle

`DesktopCompositionRoot` registers the navigation service, shell ViewModel and main window as singletons and configures one Microsoft.Extensions logging pipeline with the Debug provider. The provider enables scope/build validation. No shared reusable application service or hosted background worker is registered.

`App.xaml` sets `ShutdownMode="OnMainWindowClose"` and merges the dark theme and controls dictionaries. `App.OnStartup` creates the provider, resolves the logger and main window through constructor injection, assigns `Application.MainWindow` and shows it. A top-level startup failure is logged if logging is available and shown in an error dialog; it is not converted into a success state. `App.OnExit` logs shutdown and disposes the owned provider. No credentials, market rows or sensitive user data are logged.

## Shell, theme and navigation

The resizable grid shell contains Aetherion identity, a left navigation rail, a context/header area, page content and a status bar. It states that no dataset is selected and no market data is loaded; it presents no fabricated observations, metrics, forecasts, trading, positions or execution controls. Standard window chrome and ordinary minimize/maximize/close behavior are retained.

The initial dark palette and standard WPF resource styles define background/surface/text/selection/focus/border colors, typography, spacing, hover and keyboard-focus states. There is no runtime theme switch or docking framework.

MVVM navigation exposes Dashboard, Market Data, Scientific Analysis, Comparison, Forecasting, Workspace and Settings through one observable navigation service and a single page template. Selected destination and current page update together. The dashboard identifies Aetherion as a scientific market analysis workstation. Other pages say planned/unavailable; Forecasting explicitly says it is unavailable and has no forecast values or controls. Navigation does not start data or numerical work. Status remains `Ready` while idle and reports an error only for a real invalid-navigation request; no progress is simulated.

## Build, tests and launch

Run from the `Aetherion` solution directory on Windows with the .NET 10 SDK/runtime and Windows Desktop runtime installed:

```powershell
dotnet restore .\tests\Aetherion.Desktop.Tests\Aetherion.Desktop.Tests.csproj
dotnet build .\src\Aetherion.Desktop\Aetherion.Desktop.csproj --no-restore
dotnet test .\tests\Aetherion.Desktop.Tests\Aetherion.Desktop.Tests.csproj --no-restore
dotnet run --no-build --project .\src\Aetherion.Desktop\Aetherion.Desktop.csproj
```

Focused results in this environment:

- Desktop restore succeeded.
- Desktop build succeeded: **0 warnings, 0 errors**.
- `Aetherion.Desktop.Tests`: **10 passed, 0 failed, 0 skipped**. Coverage includes composition-root/ViewModel resolution, all six non-dashboard destinations, synchronized selected state, unavailable/future labels, invalid navigation error status, absence of fabricated forecast values, and disposed-provider behavior.
- `dotnet list reference` confirmed no project-to-project references from Desktop. Resolved direct/transitive package versions are recorded above.
- No full regression suite, hosted workflow or GitHub Actions run was performed.

## Manual smoke and visual artifacts

The app was launched locally from the built WPF executable. Windows UI Automation found the main window and all seven navigation buttons; each destination was invoked, and Dashboard, Scientific Analysis and Forecasting availability labels were observed. Focused automated tests additionally asserted the selected destination and current page state for every non-dashboard destination. The live window was resized to **1080x720** and its bounds verified. Closing the main window exited the application process cleanly with exit code 0.

| Manual smoke check | Result |
|---|---|
| Application starts and main window appears | Passed; UI Automation found the titled window. |
| Dark theme readability | Not visually reviewed; captures exist, but the session image provider could not display them. Product-owner visual review remains open. |
| Window resizing | Passed; actual window bounds changed to 1080x720. |
| All seven destinations navigate | Passed; each navigation button was invoked through UI Automation. |
| Selected navigation state | Focused automated tests verified one selected destination and matching content for each non-dashboard page. Visual styling was not reviewed. |
| Unimplemented destinations identify their status | Passed in focused tests; the displayed Dashboard, Scientific Analysis and Forecasting labels were also observed through UI Automation. |
| Forecasting has no fabricated results | Passed; page text says unavailable, and focused assertions found no forecast values. |
| Application closes cleanly | Passed; process exited with code 0 after closing the main window. |
| Startup/shutdown logging | Debug provider and lifecycle log calls are configured; Debug output was not captured during this smoke session. |

Real 1280x800 screenshots captured from the running app window:

- [Dashboard](screenshots/dashboard.png)
- [Scientific Analysis placeholder](screenshots/scientific-analysis.png)
- [Forecasting unavailable](screenshots/forecasting-unavailable.png)

The local image-view provider could not read PNG bytes for visual inspection. These screenshots are genuine captures, but color/readability and visual design approval remain for product-owner review. Startup/shutdown logging is configured through the Debug provider; Debug output itself was not captured during the smoke session. No startup-failure injection test was run.

## Known limitations and deferred work

- UI1 is a foundation only: no market-data import/browsing, providers, database, historical chart, scientific configuration/execution, comparison, forecasting or persistence is implemented.
- Persistent desktop preferences may be deferred. Existing historical dataset file storage remains the only authorized dataset persistence approach.
- The accepted Application-to-Research dependency remains unchanged. UI1 had no Application reference; UI2-A now references Application only for its historical storage API and must not directly reference Research, research runners or CLI.
- ScottPlot.WPF 5.1.59 remains deferred to UI2-C; native chart packaging/build checks belong to that milestone.
- No installer or production logging sink is included. Debug logging is development-time diagnostics only.
- Visual screenshot review is outstanding. Existing scientific verification deferrals and market-data redistribution restrictions are unchanged.
- UI1 stopped at its review boundary. Its implementation did not authorize UI2, FD6, main merge or scientific acceptance; UI2-A is authorized separately by the current instruction. Do not reopen UI1 for unrelated improvements.

## UI1 closure recorded for the UI2-A baseline

- The approved UI1 revision is `404cc6c86a7945ee9e48fece205d3cdce79a3399`. Desktop build was reported successful with zero warnings and errors, and all 10 focused automated tests were reported passing.
- The product owner verified application launch on Windows; all seven navigation destinations; dark-theme readability and window layout; truthful identification of unimplemented functionality; and application startup/shutdown.
- No UI1-R1 or additional regression testing is required.
- Nonblocking limitations remain: actual Debug logging output was not independently captured; startup failure injection was not performed; Windows-targeted solution build requirements must be considered separately from platform-neutral scientific builds; UI1 placeholder navigation and hardcoded dataset context were expected to evolve during UI2.
- These closure records do not constitute scientific acceptance or change any scientific verification deferral.
