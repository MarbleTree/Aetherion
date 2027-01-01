# Aetherion Desktop Technology Decision

**Status:** Approved UI0 decisions; the UI1 foundation is implemented on `draft/Desktop-UI1`. This record distinguishes approved decisions from future milestone proposals.

## Approved decisions

- **D1 - Technology:** Windows-first WPF, .NET 10, `net10.0-windows`, C#/XAML and MVVM. Use CommunityToolkit.Mvvm, Microsoft.Extensions.DependencyInjection and Microsoft.Extensions.Logging. Start with a dark theme and local, in-process execution. Cross-platform desktop is not an initial requirement.
- **D2 - Research dependency:** Accept the existing `Aetherion.Application -> Aetherion.Research` dependency for now. Do not refactor it during UI1. Desktop must not directly reference Research, research runners or CLI; ViewModels must not expose runner contracts.
- **D3 - Incremental dependencies:** Add packages only when an implemented feature consumes them. UI1 has no scientific-engine, historical-data, Research, Visualization or TensorSpace project references. Add ScottPlot.WPF 5.1.59 in UI2, the first milestone that implements interactive charts.
- **D4 - Testing:** Keep existing platform-neutral test projects platform-neutral. Use a small Windows-targeted test project when testing the Windows-targeted desktop app; do not create a presentation-core library solely for testability.
- **D5 - Persistence:** Retain the existing file-based historical dataset architecture. No database is authorized. Persistent desktop preferences may be deferred.

## Technology rationale and alternatives

WPF is a direct fit for the Windows-first Visual Studio desktop target and mature XAML/MVVM workflow. No concrete technical blocker to WPF was identified. A mandatory cross-platform desktop release would be the concrete reason to reconsider WPF. A future web UI remains a separate architecture decision; shared services/contracts, not XAML, are the reuse boundary.

| Criterion | WPF | Avalonia | Blazor Hybrid | WinUI 3 |
|---|---|---|---|---|
| Existing .NET 10 fit | Direct `net10.0-windows` target and first-party WPF tooling. | Viable, but adds a UI framework/tooling decision. | Requires a Hybrid/WebView host and its project/package model. | Windows-focused, with Windows App SDK/runtime decisions. |
| Native charting | ScottPlot.WPF is compatible with existing ScottPlot 5.1.59; add in UI2. | Requires a separately reviewed Avalonia plotting package. | Requires a web chart surface; ScottPlot.WPF is not a Blazor control. | ScottPlot.WPF is not a WinUI control; another chart choice is required. |
| Responsiveness/workspace | Mature data binding and controls; CPU work must remain off the dispatcher. | Suitable for async interfaces; cross-platform value must justify framework/tooling. | WebView/render interop adds another lifecycle/thread boundary. | Suitable for async interfaces; same dispatcher discipline applies. |
| Dependency/packaging | Moderate; ScottPlot.WPF will add OpenTK and SkiaSharp WPF dependencies when UI2 consumes it. | Moderate-to-high for this repository due to new framework and chart package matrix. | Higher for this need due to host, WebView and web charting dependencies. | Moderate-to-high due to Windows App SDK/runtime and chart choice. |
| Cross-platform / future web | Windows only; reusable Aetherion services remain shareable. | Strongest desktop cross-platform option. | Strongest Blazor UI sharing option, but not a general web/API architecture by itself. | Windows only; reusable services remain shareable. |
| Licensing | WPF/.NET and selected UI1 NuGet packages declare permissive MIT metadata; no commercial UI framework. | Core is permissively licensed; selected chart/add-on packages need review. | Selected chart/web packages need review. | Selected chart dependencies need review. |

## ScottPlot.WPF compatibility (future UI2 dependency)

- The existing central ScottPlot pin is **5.1.59**.
- Official NuGet metadata for [ScottPlot.WPF 5.1.59](https://api.nuget.org/v3-flatcontainer/scottplot.wpf/5.1.59/scottplot.wpf.nuspec) targets `net10.0-windows7.0`, declares an exact ScottPlot **5.1.59** dependency, and declares the WPF framework reference. It matches the approved `net10.0-windows` target.
- That package also brings OpenTK 4.9.4, OpenTK.GLWpfControl 4.3.3 and SkiaSharp.Views.WPF 3.119.0 for the Windows target. Its NuGet license metadata declares MIT. Actual restore/build/native packaging verification remains for UI2.
- **Timing:** ScottPlot.WPF is not part of UI1. Introduce it in UI2 when the historical-price interactive chart is implemented.

## UI1 selected packages and license/dependency review

| Direct package | Version | UI1 use and rationale | NuGet license metadata |
|---|---:|---|---|
| `CommunityToolkit.Mvvm` | 8.4.2 | Observable shell/navigation state and commands; stable package supporting the `net10.0-windows` target. | MIT |
| `Microsoft.Extensions.DependencyInjection` | 10.0.16 | Desktop-local constructor-injection composition root; .NET 10 servicing line. | MIT |
| `Microsoft.Extensions.Logging` | 10.0.16 | Application and navigation diagnostics; same .NET 10 servicing line. | MIT |
| `Microsoft.Extensions.Logging.Debug` | 10.0.16 | Single Debug-output provider; same .NET 10 servicing line. | MIT |

NuGet restore resolved the following Desktop transitives for `net10.0-windows`: `Microsoft.Extensions.DependencyInjection.Abstractions` 10.0.16, `Microsoft.Extensions.Logging.Abstractions` 10.0.16, `Microsoft.Extensions.Options` 10.0.16 and `Microsoft.Extensions.Primitives` 10.0.16. Their official package metadata also declares MIT. The selected CommunityToolkit target asset has no additional transitive packages in the restored project. No existing package version was upgraded.

No separate `System.Text.Json` package is needed; .NET 10 provides the runtime API. No Generic Host, ScottPlot.WPF, commercial UI framework, persistent logging sink or new database is included in UI1. The test project reuses the already-pinned xUnit and test SDK packages.

## Implemented project and future dependency boundaries

- UI1 project: `Aetherion/src/Aetherion.Desktop/Aetherion.Desktop.csproj`, `WinExe`, `net10.0-windows`, WPF enabled. It has **no Aetherion project references**.
- Desktop-local composition, shell, navigation and WPF resources remain in the one executable. The separate `Aetherion.Desktop.Tests` project targets `net10.0-windows` and references Desktop; existing platform-neutral test targets were not changed.
- UI2 may add the consumed Application/MarketData capabilities and ScottPlot.WPF 5.1.59. UI3 adds Analysis contracts when interactive scientific analysis is implemented. Visualization is optional for static report/export integration. Never reference CLI or Research directly from Desktop.
- No separate presentation-core project is justified. The accepted Application-to-Research coupling is documented; no refactor is included.

## Remaining decisions

UI1 framework and scope decisions D1-D5 are approved. Release packaging/support details, accessibility review, and any future cross-platform or web application are later product/architecture decisions. Market-data redistribution rights and existing scientific verification deferrals remain unchanged.
