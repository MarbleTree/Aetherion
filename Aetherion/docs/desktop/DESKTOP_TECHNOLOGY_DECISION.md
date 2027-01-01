# Aetherion Desktop Technology Decision

**Status:** Proposed decision for UI0 review. No framework, package addition or UI implementation is approved by this document. Final selection requires architectural and product-owner approval.

## Recommendation

**Proposed:** introduce one WPF application project at `Aetherion/src/Aetherion.Desktop/Aetherion.Desktop.csproj`, targeting `net10.0-windows`, using C#, XAML, MVVM, CommunityToolkit.Mvvm, Microsoft.Extensions.DependencyInjection, Microsoft.Extensions.Logging and ScottPlot.WPF. Use the existing `System.Text.Json` runtime APIs for versioned desktop preferences/configuration; do not add a standalone JSON package without need.

The recommendation follows the current .NET 10 solution, the stated Visual Studio desktop target, and the verified ScottPlot.WPF package match. WPF is Windows-only. No concrete technical blocker to WPF was found for the proposed initial Windows workstation. A mandatory cross-platform desktop release is the concrete condition that would make WPF unsuitable.

The architect's preferred technology is a proposal, not an accepted decision. Do not create the project, edit package manifests, install packages or begin UI1 until a separate approval.

## Comparison

| Criterion | WPF | Avalonia | Blazor Hybrid | WinUI 3 |
|---|---|---|---|---|
| Existing .NET 10 fit | Direct `net10.0-windows` target; aligns with repository-wide `net10.0` and Windows-specific UI target. | .NET 10 is usable, but requires Avalonia framework/tooling packages and a platform-specific project setup. | .NET 10 C# code can be hosted through a Hybrid shell; typically requires MAUI/Blazor Hybrid or another WebView host and its associated project/package model. | .NET 10 Windows app is possible, but requires Windows App SDK and its packaging/runtime model. |
| Native interactive chart | Direct fit: ScottPlot.WPF 5.1.59 is metadata-compatible with existing ScottPlot 5.1.59. | Requires a separate Avalonia plotting control/package; existing repository metadata does not establish that package/version compatibility. | Requires a web chart surface or separate browser chart library; ScottPlot.WPF is not a Blazor component. | ScottPlot.WPF is not a WinUI control; another chart control/package or adapter is required. |
| Visual Studio experience | Mature Visual Studio project and XAML workflow; best fit for a Windows-first Visual Studio desktop target. | Viable XAML/.NET workflow, but separate framework extension/tooling and ecosystem. | Familiar C# plus web markup/CSS; hybrid lifecycle and WebView debugging add another surface. | First-party Windows UI stack and Visual Studio tooling; additional Windows App SDK concepts. |
| Responsiveness | Suitable for async UI; CPU-heavy engine work must run off-dispatcher. | Also supports asynchronous UI; same engine execution design applies. | WebView/render thread boundary and interop must be managed; CPU-bound .NET work still needs background execution. | Supports async UI; same explicit background execution and dispatcher requirements apply. |
| Complex scientific workspace | Mature controls, data binding and XAML support; simple shell/grid/tab layout is sufficient initially. | Strong cross-platform custom UI option, but package/tooling choice adds new framework decisions. | Layout flexibility is high; desktop-native workspace behavior and chart integration need deliberate design. | Fluent Windows controls, but no direct reuse of the proposed ScottPlot.WPF control. |
| Dependency/packaging complexity | Moderate: WPF runtime plus ScottPlot.WPF brings OpenTK, OpenTK.GLWpfControl and SkiaSharp.Views.WPF dependencies. | Moderate-to-high for this repository: new UI framework and chart package/platform matrix. | Highest for this need: hybrid host, WebView runtime and web charting dependencies; web-server deployment model is still separate. | Moderate-to-high: Windows App SDK/runtime and packaging choices, plus a compatible chart control. |
| Cross-platform desktop | No; Windows only. | Yes; strongest alternative if Windows/macOS/Linux is a release requirement. | Platform options depend on the Hybrid host; does not automatically provide a server/web app. | No; Windows only. |
| Future web architecture | Little UI-code sharing with web; reusable Aetherion services/contracts remain shareable. | Little direct UI-code sharing with web; services/contracts remain shareable. | Strongest path to sharing Blazor UI with a future Blazor web UI, but not a general web/API architecture by itself. | Little UI-code sharing with web; services/contracts remain shareable. |
| Maintainability | Mature framework with familiar Windows/.NET patterns; broad ecosystem. | Maintainable if cross-platform value justifies another framework and chart dependency. | Maintainable when web UI sharing is a real near-term requirement; otherwise dual web/desktop concerns are unnecessary. | Maintainable for a Windows-first Fluent application if its control/package choices are accepted. |
| Licensing | WPF/.NET and ScottPlot are permissively licensed; ScottPlot.WPF 5.1.59 NuGet metadata declares MIT. | Avalonia core has permissive licensing; optional ecosystem products and any selected chart package require separate license review. | Microsoft .NET/Blazor components are permissively licensed; all selected web/chart packages require review. | Microsoft Windows App SDK/UI stack is permissively licensed; selected chart dependencies require review. |

No commercial UI framework or commercial chart component is proposed. Product-owner approval is still required for the initial Windows-only platform decision.

## ScottPlot.WPF compatibility verification

- The repository centrally pins `ScottPlot` to **5.1.59** in `Aetherion/Directory.Packages.props`; `Aetherion.Visualization` already consumes that package.
- The official NuGet package metadata for [`ScottPlot.WPF` 5.1.59](https://api.nuget.org/v3-flatcontainer/scottplot.wpf/5.1.59/scottplot.wpf.nuspec) includes a `net10.0-windows7.0` dependency group and declares an exact `ScottPlot` dependency version of **5.1.59**. It also declares the WPF framework reference. This matches a `net10.0-windows` WPF application and the existing ScottPlot version; no ScottPlot version conflict is indicated by the package metadata.
- The WPF package also brings `OpenTK` 4.9.4, `OpenTK.GLWpfControl` 4.3.3 and `SkiaSharp.Views.WPF` 3.119.0 for that target group. Native/runtime packaging and an actual WPF build must still be verified during authorized UI1; UI0 did not restore or install the package.
- The existing local ScottPlot 5.1.59 package nuspec declares the MIT license. The WPF 5.1.59 nuspec also declares MIT. This checks license metadata for the proposed plotting dependency, not a complete legal review of all transitive package notices.
- No `ScottPlot.WPF` package was present in the local package cache; compatibility above was checked from the official package nuspec, not by restore/build.

## Proposed package policy

| Package / capability | Proposed use | UI0 finding |
|---|---|---|
| `CommunityToolkit.Mvvm` | Observable state, commands and source-generated MVVM helpers. | Not present in the solution. Select and centrally pin a version only after approval; keep ViewModels free of numerical implementation. |
| `Microsoft.Extensions.DependencyInjection` | Desktop composition root and constructor injection. | Not present in the solution. No shared-service registrations or DI convention currently exists; registrations belong in Desktop. |
| `Microsoft.Extensions.Logging` | Structured application logging and startup/runtime diagnostics. | Not present in the solution. No logger convention currently exists; do not put desktop logging dependencies in reusable services. |
| `Microsoft.Extensions.Logging.Debug` | Development-time logging provider for Visual Studio's Debug output. | Proposed only for UI1 development diagnostics; no persistent production logging sink is selected here. Pin a .NET 10-compatible version after approval. |
| `ScottPlot.WPF` | Native interactive plots. | Proposed 5.1.59, matching repository ScottPlot 5.1.59 per official nuspec metadata. Add only in UI1 after approval. |
| `System.Text.Json` | Versioned local preferences/configuration serialization. | Already used by existing Aetherion application/CLI code and included in .NET 10; do not add a separate package unless a later compatibility need appears. |

No version is selected here for CommunityToolkit.Mvvm or Microsoft.Extensions packages. If approved, use central package management in `Directory.Packages.props`, select versions compatible with .NET 10, review licenses/transitive dependencies and preserve the existing warning-as-error build policy. Do not upgrade existing packages as a side effect of UI1.

## Proposed project shape

- Target `net10.0-windows` and set `<UseWPF>true</UseWPF>`.
- Add the project under the existing `src` solution folder.
- Keep one executable project; use internal folders for shell, navigation, views/viewmodels, presentation services, chart adapters, desktop models, resources and composition.
- Add references to existing application/scientific projects only as each UI milestone consumes them. Never reference CLI or research runners from the desktop. Keep WPF and ScottPlot.WPF types inside Desktop.
- Do not introduce a separate presentation-core project absent a demonstrated non-WPF presentation host that needs the same presentation implementation.

## Decision gate and open questions

1. Product owner confirms Windows-only initial desktop, or switches to cross-platform evaluation before UI1.
2. Architect/product owner approves WPF, MVVM, the package set and the initial dark-theme direction.
3. Resolve whether the current `Aetherion.Application -> Aetherion.Research` project dependency is acceptable as a transitive dependency of Desktop, or whether a separately authorized application-layer decoupling is required.
4. Approve package versions and any Windows packaging/distribution target at UI1.
5. If future web UI code reuse becomes a near-term requirement, compare a shared service/API boundary separately; do not choose Blazor Hybrid solely as a proxy for future web architecture.
