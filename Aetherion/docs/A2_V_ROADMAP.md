# Aetherion A2-V — Research Visualization and Market Data Integration Roadmap

**Status: A2-V.0 design prepared for architecture review; not accepted.** A2-V is a parallel workstream supporting A2 research; it does not change A2.0–A2.6 milestone numbering or authorize a new experiment. No production code, provider package, ScottPlot package, or market data is added by this design.

## Direction

The initial system is an offline, CLI-first pipeline: user-supplied Yahoo Finance Chart JSON (or an existing A1 import/normalized CSV) -> deterministic conversion -> existing historical import and validation -> one-origin replay and evaluation -> PNG, CSV, JSON, and a provenance manifest. Acquisition and conversion are separate: no Yahoo HTTP calls, API credentials, downloads, retries, or rate limits are implemented.

| Concern | A2-V design direction |
|---|---|
| Language/runtime | C# / .NET 10. |
| JSON | .NET 10 `System.Text.Json`; no additional JSON package. |
| Market data | Provider-specific converters in `Aetherion.MarketData`; Yahoo Chart JSON is first, not the integration abstraction. |
| Import/research | Existing A1.7.1 CSV importer and A1.7.2 historical research workflow/artifacts. |
| Forecasting/evaluation | Existing Aetherion model identities/versions and evaluation policies; TensorSpace remains numerical-only. |
| Visualization | `Aetherion.Visualization`, using the headless `ScottPlot` 5.x core package for PNG. No UI control package. |
| Initial host | Existing Aetherion CLI. No WPF, WinForms, Avalonia, Blazor, MVVM, or browser dependencies. |
| Output | PNG chart, forecast-comparison CSV, metrics CSV, replay JSON, conversion report, and manifest. |

## Milestones

| Milestone | Proposed deliverables | Dependencies | Acceptance gate |
|---|---|---|---|
| **A2-V.0 — Architecture and specifications** | The seven documents linked below: architecture, conversion, replay, chart, CLI, roadmap, and test plan. Technology, project graph, schemas, provenance, input/output rules, and tests are specified. | A1.7.1/A1.7.2 contracts; architecture review. | Seven documents consistent; no source or executable configuration change; reviewer accepts boundaries and resolves open decisions. |
| **A2-V.1 — Yahoo Finance JSON conversion** | A small provider/format registry, offline converter API, Yahoo daily chart JSON parser, deterministic A1-compatible CSV, and conversion report; integrate with the existing importer. | Accepted A2-V.0; verified CSV mapping; authorized local source bytes. | Conversion and importer agree on row/index/date mapping; exact original and converted hashes recorded; malformed, null, duplicate, incomplete, oversized, and unsupported inputs have explicit results; no network dependency. |
| **A2-V.2 — Historical Forecast Replay** | Single-origin, five-session replay with strict/retrospective modes, existing fixed model trio, matched evaluation, price-basis and provenance warnings, and structured result. | A2-V.1 or verified A1 import; A1.7.2 immutable artifact path. | N−5 origin and horizons 1–5 exact; future mutation leaves predictions unchanged but changes outcomes; A1.4 policies and artifacts remain unchanged. |
| **A2-V.3 — ScottPlot headless rendering** | New `Aetherion.Visualization` project; initial replay chart with actual, MA-10/MA-20, forecasts, origin and evaluation region; deterministic chart configuration and PNG output. | A2-V.2 DTO; pinned ScottPlot 5.x and approved transitive/native licensing. | No UI/desktop package; renderer works in supported CLI environments; chart semantics/config tested separately from PNG byte equality. |
| **A2-V.4 — Integrated CLI pipeline** | Offline JSON/CSV/import-to-replay workflow and conversion-only command; safely publish PNG/CSV/JSON/report/manifest outputs. | A2-V.1–V.3; approved config/output contracts. | End-to-end synthetic fixture passes; existing CLI/import/research commands remain compatible; no overwrite/network fallback; reproducible numerical outputs and verified A1 references. |
| **A2-V.5 — Comparative research visualization** | Multiple-model and configured training-window comparisons; additional research visualizations only as approved, e.g. frequency spectra, seasonal returns, residuals. | Main A2 hypotheses and approved comparison plan; authorized data. | Models use matched origins/targets/cohorts; window selection does not use final evaluation; no new method is presented as forecasting evidence without validation. |
| **A2-V.6 — Integration and research validation** | Regression, reproducibility, offline end-to-end verification, documentation, and only separately approved real-market studies. | A2-V.1–V.5; valid licenses/provenance and research approval. | All automated tests pass; no A1/A2 behavior regressions; negative results/warnings retained; external data rights confirmed before sharing. |

Milestones are conditional; this roadmap makes no timing or experiment-completion claim. Desktop and web applications, APIs, automated acquisition, additional providers, brokerage connections, and trading remain future work.

## Required A2-V.0 documents

1. [Roadmap](A2_V_ROADMAP.md)
2. [Research visualization and integration architecture](A2_V0_ARCHITECTURE.md)
3. [Market data conversion specification](A2_V_DATA_CONVERSION_SPECIFICATION.md)
4. [Historical replay specification](A2_V_REPLAY_SPECIFICATION.md)
5. [Chart specification](A2_V_CHART_SPECIFICATION.md)
6. [CLI specification](A2_V_CLI_SPECIFICATION.md)
7. [Test plan](A2_V_TEST_PLAN.md)

## ScottPlot and package review

The selected design direction is the **ScottPlot 5.x core package**, not WPF/WinForms controls. The inspected NuGet release is `ScottPlot 5.1.59` (reviewed 2026-11-24); its package metadata lists a native `net10.0` target, and its console quickstart demonstrates `new ScottPlot.Plot()` followed by `SavePng(...)` without a UI host. The ScottPlot source license is MIT. Its package graph includes SkiaSharp and HarfBuzz components/native assets; validate the full transitive/native/font license and notice inventory for each published runtime before shipping.

Headless rendering uses the core package; it does not require a windowing system. Runtime-specific native assets still matter. The inspected Linux no-dependencies SkiaSharp native package excludes Fontconfig but requires standard Linux runtime libraries (`libpthread`, `libdl`, `libm`, `libc`, and the ELF loader); font availability and target-specific assets must be tested in the deployment image. Windows/macOS/RID publishing also requires a runtime matrix check. No local rendering benchmark or PNG byte-stability claim was made. Pin ScottPlot centrally (proposed initial pin `5.1.59`) and record ScottPlot/SkiaSharp/HarfBuzz, runtime, operating system, and font/render settings in the output manifest.

References: [ScottPlot 5.1.59 on NuGet](https://www.nuget.org/packages/ScottPlot/5.1.59), [ScottPlot console quickstart](https://scottplot.net/quickstart/console/), [ScottPlot license](https://github.com/ScottPlot/ScottPlot/blob/main/LICENSE), [SkiaSharp license](https://github.com/mono/SkiaSharp/blob/main/LICENSE.md), [SkiaSharp Linux native asset requirements](https://www.nuget.org/packages/SkiaSharp.NativeAssets.Linux.NoDependencies/3.119.0), [HarfBuzzSharp Linux native assets](https://www.nuget.org/packages/HarfBuzzSharp.NativeAssets.Linux/8.3.1.1), and [Microsoft `JsonDocument` .NET 10 API](https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsondocument?view=net-10.0).

## A2-V.1 implementation proposal

After architecture review, start with the converter in `Aetherion.MarketData`, keeping acquisition absent. Produce A1.7.1-compatible CSV and an additive conversion report that records original JSON and output CSV hashes, row diagnostics, mappings, and conversion version. Import only through existing A1.7.1 validation/storage. Then reuse A1.7.2 for the one-origin, five-horizon forecast/evaluation and create a separate replay result. Render using `Aetherion.Visualization` with ScottPlot and orchestrate through `Aetherion.Cli`; keep forecasting/evaluation out of conversion, rendering, and CLI code.

The A1.7.2 v1 run requires exactly naive, drift, and harmonic models. First replay runs all three and can control chart visibility without changing the research run. Training-window comparisons use separate identical-origin configurations/runs and matched outcomes; do not weaken A1.7.2 v1 or introduce tuning. SMA-10/SMA-20 are trailing, chart-only calculations independent of display range and forecast inputs.

## Integrity and stop gate

- Strict point-in-time and retrospective admission stay separate. Yahoo data without genuine historical availability/revision evidence is retrospective; a retrieval timestamp or completed-session cutoff is not availability evidence.
- Preserve source JSON hash, generated CSV hash, conversion report, A1 import ID/fingerprint, A1 research run ID/fingerprint, and output artifact hashes in an additive A2-V manifest. Do not change A0/A1 schemas or fingerprints.
- Use only locally supplied data the user is authorized to process. The former A1.8 SPY CSV remains outside Git and its redistribution rights remain unconfirmed; do not use it as a committed fixture or commit provider data/derived datasets.
- A2-V remains separate from A2 numerical experiments. No A1.8 results, model parameters, TensorSpace code, provider acquisition, UI, database, or trading feature changes.

**Stop:** A2-V.0 remains pending architecture review. Do not begin A2-V.1 without acceptance.
