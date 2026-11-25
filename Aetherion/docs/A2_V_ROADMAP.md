# Aetherion A2-V — Research Visualization and Market Data Integration Roadmap

**Status: A2-V.0 architecture accepted; A2-V.1 R1 accepted; A2-V.2 R1 implementation complete and awaiting review.** A2-V is a parallel workstream supporting A2 research; it does not change A2.0–A2.6 milestone numbering or authorize a new experiment. A2-V.2 adds no provider package, ScottPlot package, or market data.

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
| **A2-V.0 — Architecture and specifications (accepted)** | Seven documents specify architecture, conversion, replay, chart, CLI, roadmap, and tests. Accepted as an offline, CLI-first design; implementation refinements are recorded below. | A1.7.1/A1.7.2 contracts; architecture review. | Accepted with V0-R1 through R3 refinements for timestamp ordering/completion, invalid timestamps, and exact numeric/resource limits. |
| **A2-V.1 — Yahoo Finance JSON conversion (accepted)** | Provider-independent conversion contracts and explicit registry in existing `Aetherion.MarketData`; offline Yahoo daily Chart JSON converter; deterministic A1-compatible CSV and versioned report; synthetic tests exercise the existing A1.7.1 importer workflow/store. R1 hardens diagnostics, early oversized-input rejection/checksum reporting, and normalized registry identifiers. | Accepted A2-V.0; verified CSV mapping; synthetic source bytes. | Exact source/output hashes for admitted input; explicit unavailable source checksum on oversized rejection; metadata/mappings, timestamp order, completion policy, limits, sanitized bounded diagnostics, fatal diagnostic retention, and failure publication; no network, new project, or provider dependency. See the [conversion specification](A2_V_DATA_CONVERSION_SPECIFICATION.md) and [test plan](A2_V_TEST_PLAN.md). |
| **A2-V.2 — Historical Forecast Replay (R1 implemented; review pending)** | Immutable request/result DTOs and single-origin, five-session orchestration; verified A1.7.1 import and A1.7.2 fixed trio/evaluation/artifact path; internal config/dataset consistency boundary; authoritative training metadata; explicit display/warm-up availability; effective-model-config replay fingerprint. | Accepted A2-V.1 R1 baseline `ac8f85b0e77c933e9be1a5b639749e586a65b83f`; A2-V.2 review baseline `92ecf458d1acf4e493156b0c5f29f4d97c939e00`. | Calendar N−5/default and explicit origins, targets 1–5, future-price isolation, A1 forecast equivalence, missing outcomes, training metadata/execution agreement, display independence, provenance, deterministic replay identity, and verified artifact references. |
| **A2-V.3 — ScottPlot headless rendering** | New `Aetherion.Visualization` project; initial replay chart with actual, MA-10/MA-20, forecasts, origin and evaluation region; deterministic chart configuration and PNG output. | A2-V.2 DTO; pinned ScottPlot 5.x and approved transitive/native licensing. | No UI/desktop package; renderer works in supported CLI environments; chart semantics/config tested separately from PNG byte equality. |
| **A2-V.4 — Integrated CLI pipeline** | Offline JSON/CSV/import-to-replay workflow and conversion-only command; safely publish PNG/CSV/JSON/report/manifest outputs. | A2-V.1–V.3; approved config/output contracts. | End-to-end synthetic fixture passes; existing CLI/import/research commands remain compatible; no overwrite/network fallback; reproducible numerical outputs and verified A1 references. Verify consistency among conversion report, exact generated CSV bytes/checksum, and historical import configuration, including instrument, exchange, timezone, adjustment policy, availability policy, and source retrieval metadata. Perform bounded file reads before allocating the full CLI input. |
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

## Accepted review decisions and remaining findings

- **V0-R1 (implemented):** validate source timestamp ordering before completion filtering; reject out-of-order input; support exactly one explicit last-completed-session date or terminal-row exclusion; terminal exclusion is user-declared, not evidence that remaining rows are complete.
- **V0-R2 (implemented):** reject missing, null, malformed, or unrepresentable timestamps with source-array index; never silently exclude them. Aligned blank price/volume values remain available for the existing importer.
- **V0-R3 (implemented):** exact decimal parsing without intermediate floating point or rounding, deterministic invariant CSV bytes, explicit input/output/depth/row/diagnostic limits, and failure results without partial CSV.
- **V0-R4 (implemented in A2-V.2):** resolve the default origin by five scheduled calendar sessions before the final admitted observation; preserve missing target dates and reject ineligible origins.
- **V0-R5 (implemented in A2-V.2 replay DTO):** default renderer-independent display context is 90 historical sessions through origin plus five evaluation sessions, with available pre-display history for SMA warm-up.
- **V0-R6 (partially implemented; publication deferred):** replay DTO separates deterministic content from operational run IDs/timestamps. A2-V.3 must preserve immutable A1 artifacts if rendering fails.

A2-V.1 conversion is accepted. A2-V.2 composes verified A1.7.1 imports with A1.7.2 replay/evaluation; no parallel model engine or A1 schema was introduced. A2-V.3 rendering and A2-V.4 CLI orchestration remain gated on review and are not implemented. Forecasting/evaluation remain outside conversion.

The A1.7.2 v1 run requires exactly naive, drift, and harmonic models. First replay runs all three and can control chart visibility without changing the research run. Training-window comparisons use separate identical-origin configurations/runs and matched outcomes; do not weaken A1.7.2 v1 or introduce tuning. SMA-10/SMA-20 are trailing, chart-only calculations independent of display range and forecast inputs.

## Integrity and stop gate

- Strict point-in-time and retrospective admission stay separate. Yahoo data without genuine historical availability/revision evidence is retrospective; a retrieval timestamp or completed-session cutoff is not availability evidence.
- Preserve source JSON hash, generated CSV hash, conversion report, A1 import ID/fingerprint, A1 research run ID/fingerprint, and output artifact hashes in an additive A2-V manifest. Do not change A0/A1 schemas or fingerprints.
- Use only locally supplied data the user is authorized to process. The former A1.8 SPY CSV remains outside Git and its redistribution rights remain unconfirmed; do not use it as a committed fixture or commit provider data/derived datasets.
- A2-V remains separate from A2 numerical experiments. No A1.8 results, model parameters, TensorSpace code, provider acquisition, UI, database, or trading feature changes.

**Stop:** Stop after A2-V.2 and request review. Do not begin A2-V.3 without approval.
