# Aetherion Desktop Product Requirements

**Status:** Approved product requirements for the Windows-first UI1 foundation; implementation details and current validation are recorded in `DESKTOP_UI1_IMPLEMENTATION.md`.

## Approved desktop foundation decisions

- Windows-first WPF on .NET 10 (`net10.0-windows`), C#/XAML and MVVM; use CommunityToolkit.Mvvm, Microsoft.Extensions.DependencyInjection and Microsoft.Extensions.Logging. The initial theme is dark and execution is local/in-process.
- The existing Aetherion.Application-to-Aetherion.Research dependency is accepted for now; UI1 does not refactor it. Desktop does not directly reference Research, research runners or CLI, and ViewModels do not expose runner contracts.
- Add packages only when an implemented feature consumes them. ScottPlot.WPF 5.1.59 is deferred to UI2, the first interactive-chart milestone.
- Keep existing platform-neutral test targets unchanged; use a separate Windows-targeted test project where WPF project testing is needed. No presentation-core project is justified solely for testing.
- Retain file-based historical dataset storage; no new database is authorized. Persistent desktop preferences may be deferred.

## Product objective

Aetherion Desktop is a scientific market analysis workstation for interactive exploration of historical market behavior through configurable numerical and scientific methods. It brings the existing Aetherion analysis and data capabilities into a coherent desktop workspace; it does not change the meaning or acceptance status of those capabilities.

The durable product direction remains the owner-endorsed [Aetherion Product Vision](../AETHERION_PRODUCT_VISION.md): help users study probable direction, approximate magnitude, trends, cycles, acceleration, deceleration and turning behavior rather than claim certainty about exact future prices. Future forecasting should emphasize short-horizon direction, magnitude, trend, turning behavior and uncertainty, while keeping prediction targets and domains explicit.

Aetherion Desktop is not a brokerage application, automated trading platform, order execution system, generic stock-charting product, personalized investment-advice service, or guaranteed price prediction system. It must not show controls implying orders, positions, portfolio execution or fabricated forecasts.

## Intended users and outcomes

- Scientific and financial-market researchers exploring historical observations with explicit support, units, configuration and provenance.
- Practitioners inspecting descriptive and retrospective analysis without being forced to run a forecast.
- Users who need to import, inspect, compare and preserve reproducible local datasets and analysis configurations.

A successful workflow makes it possible to understand what data and support were used, what mathematical configuration was requested, which outputs are available or unavailable, and how transformed-target fidelity differs from original-signal discrepancy. A chart or metric is not a scientific acceptance claim.

## Product principles

1. Preserve original observations and provenance; transformations are additional representations, never silent replacements.
2. Keep data identity, availability, adjustment policy, dates, observation coordinates, support, units and analysis domain visible.
3. Reuse Aetherion and TensorSpace scientific contracts. UI code presents and orchestrates; it does not implement numerical methods.
4. Keep configuration selection explicit. Do not silently substitute unsupported settings, rank configurations, or imply a winner.
5. Report available, explicitly unavailable, failed and canceled states distinctly. Preserve reasons and omitted-comparison coverage.
6. Make retrospective reconstruction visibly distinct from out-of-sample prediction and actual market outcomes.
7. Keep descriptive-only analysis usable; forecasting is optional and future-gated.
8. Treat market-data rights, unknown provenance and adjustment limitations as first-class restrictions.
9. Prefer a simple, maintainable desktop layout over docking frameworks or speculative extensibility.

## Functional requirements

### Shell and navigation

- Provide a desktop shell with Dashboard, Market Data, Scientific Analysis, Comparison, Forecasting, Workspace and Settings navigation destinations.
- Show a persistent instrument/dataset context and a status area for busy, cancellation, completion and error states.
- Forecasting is explicitly marked as future/unavailable until authorized capabilities are integrated. It contains no sample or synthetic forecast presented as a real result.
- A dark theme is the initial visual direction; theme choice and contrast remain subject to accessibility review.

### Historical data workspace

- Browse locally admitted datasets and imports through existing Aetherion storage; do not introduce a database, network provider or bundled market dataset.
- Show dataset/instrument identity, source and adjustment declarations, import identity/fingerprint, observation count, date coverage, availability, quality diagnostics, readiness limitations and provenance gaps.
- Import data through the existing CSV import/admission rules. Make unsupported formats or policies explicit rather than bypassing validation.
- Display historical prices and let the user select an admitted dataset and price representation as scientific analysis input. Show the selected field, units, support and dates; do not synthesize missing observations.
- Warn that unknown availability, provider revision, adjustment semantics or source rights are not cured by successful import.

### Scientific analysis workspace

- Expose instrument/dataset, analysis endpoint and observation window, Identity/MA-2/MA-3/MA-5, removed component, spectral window, component-selection method and parameters, reconstruction method and reconstruction target.
- Keep the interface faithful to existing enum/configuration contracts; unsupported combinations are rejected or reported with the engine's explicit state/reason.
- Require an explicit Run action. Support cancellation and visibly distinguish idle, running, completed, unavailable, failed and canceled outcomes.
- Present original, smoothed/transformed, removed component, untapered/tapered residual, frequency bins, selection decisions, reconstruction, contribution arrays and restoration terms as returned by the engine.
- Show units, absolute/local observation coordinates, date labels, support, target/domain and denominator/status for metrics. Present original-domain discrepancy separately from transformed-target reconstruction fidelity.
- Show reconstruction diagnostics, first/second differences, turning-point results and endpoint metrics without recomputing them in the View or ViewModel.
- Never invent progress percentages. If the engine cannot report useful stage progress, use an indeterminate busy state and truthful status text.

### Comparison workspace

- Compare only explicitly selected configurations and retain each analysis result, including failure/unavailability.
- Show compatibility and support/domain/unit constraints before overlaying. Use the existing matched-overlap analyzer for nested-window comparisons; never treat unlike full supports as directly comparable.
- Do not automatically rank or tune configurations. Keep comparison of configuration-specific targets distinct from original-domain discrepancy.
- Allow saved experiments and export only after their versioned identity and persistence semantics are approved.

### Interactive visualization

- Use native interactive desktop chart controls as the primary chart surface; PNG output is supplementary, not the interactive data source.
- Planned interaction includes pan, zoom, reset view, cursor inspection, series visibility, observation-coordinate axes with optional date labels, and chart export.
- Support original/transformed signals, removed trend/level, reconstruction, spectrum, selected/unselected frequencies, periodic contributions, separate DC, fitted intercept, restored trend, combined reconstruction, first/second differences, turning points, endpoint detail and compatible overlays where results expose them.
- Every chart labels its representation, units, domain, support and display/omission coverage sufficiently to prevent unlike series from appearing equivalent.

### Preferences and saved configurations

- Keep ordinary desktop preferences separate from saved scientific analysis configurations. Use small versioned JSON documents under a user-local Aetherion directory only after persistence schemas are approved.
- Preferences may contain window layout, theme and last-opened workspace references; configurations contain explicit scientific settings and dataset identity references, not embedded market data.
- Do not store provider credentials in plaintext workspace files. No provider credential or secret feature is introduced by UI0.
- Preserve the existing CLI JSON, PNG and report workflows independently of desktop-specific persistence.

## Nonfunctional requirements and boundaries

- Initial desktop target is Windows. A cross-platform requirement would require revisiting the framework recommendation before UI1.
- Keep UI controls responsive while CPU-bound analysis runs; propagate cancellation and marshal all WPF control access to the dispatcher thread.
- Guard against stale completion overwriting a newer request. Dispose/cancel request scopes and chart resources on navigation and shutdown.
- Keep Analysis, Domain and TensorSpace free of WPF dependencies; keep desktop-specific packages and types out of reusable application services.
- Reuse existing import checksums, immutable artifacts, readiness and quality diagnostics; do not add a database or new provider.
- Do not bundle the admitted SPY dataset or assume redistribution rights. Unknown data availability, source provenance and market-data terms remain visible limitations.
- Keep failures explicit and logged; do not return success-shaped empty data or silently default invalid inputs.
- Preserve CLI behavior and existing scientific contracts. UI0 introduces no production code, package changes, tests or scientific campaigns.

## Initial workspace layout

```text
+----------------------------------------------------------------------------------+
| Aetherion | Dashboard | Market Data | Scientific Analysis | Comparison | ...    |
+----------------------+-------------------------------+---------------------------+
| Navigation           | Instrument / admitted dataset context                     |
|                      +----------------------+------------------------------------+
|                      | Analysis parameters  | Main chart workspace              |
|                      | window / smoothing   | native interactive plot           |
|                      | removal / spectrum   | signal, spectrum, endpoint tabs   |
|                      | selection / target   |                                    |
|                      +----------------------+------------------------------------+
|                      | Scientific metrics and availability / provenance details |
+----------------------+-----------------------------------------------------------+
| Status: Ready | Dataset: ... | Analysis: Idle | No forecast / no orders             |
+----------------------------------------------------------------------------------+
```

This is a low-fidelity direction, not a pixel specification. UI1 should implement only the shell, navigation, theme, lifecycle and status foundation. Data and scientific controls arrive in later milestones.

## Product-owner decisions still open

- Confirm Windows-only initial release versus a cross-platform desktop requirement.
- Approve or revise WPF and the initial dark-theme direction.
- Approve the minimum first-release navigation and the boundary between the initial desktop workstation and future practical investment-analysis features.
- Decide whether saved analysis configurations are sufficient for UI4 or whether full saved experiment/result identity is required.
- Confirm which market-data fields and provenance warnings must be visible by default and the acceptable behavior when provider data-use terms remain unknown.
- Approve the eventual forecasting presentation only after FD6-FD8 capabilities and separate scientific/product review; no UI0 document establishes forecast validity.
