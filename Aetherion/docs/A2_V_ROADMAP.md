# Aetherion A2-V — Research Visualization and Market Data Integration Roadmap

**Status: A2-V.0 architecture accepted; A2-V.1 R1 accepted; A2-V.2 R1 accepted; A2-V.3 implemented and review requested.** A2-V is a parallel workstream supporting A2 research; it does not change A2.0–A2.6 milestone numbering or authorize a new experiment. A2-V.3 uses only synthetic fixtures and introduces no acquisition or provider dependency.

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
| **A2-V.2 — Historical Forecast Replay (R1 accepted)** | Immutable request/result DTOs and single-origin, five-session orchestration; verified A1.7.1 import and A1.7.2 fixed trio/evaluation/artifact path; internal config/dataset consistency boundary; authoritative training metadata; explicit display/warm-up availability; effective-model-config replay fingerprint. | Accepted baseline `587114201ce98ca78002a0b07f1acee05014b173`. | Calendar origins/targets, leakage isolation, A1 equivalence, missing outcomes, authoritative training metadata, display independence, provenance, deterministic identity, and verified artifact references. |
| **A2-V.3 — ScottPlot headless rendering (R1 refinement; review requested)** | `Aetherion.Visualization`; renderer-independent session chart data, decimal SMA-10/20, styled fixed-trio forecasts, readable compact annotations, responsive date ticks, staged no-overwrite PNG output, separated package/runtime metadata, and synthetic manual-inspection images. | A2-V.2 R1; ScottPlot `5.1.59`; Windows x64/.NET 10 headless runtime verified. | Default 1600×900 and minimum 640×480 images; semantic gaps, isolated/failed forecasts, SMA origin anchor, metadata distinctions and checksums are tested. Other RIDs remain unverified; human visual inspection is still required. |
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

The selected dependency is **ScottPlot 5.x core**, centrally pinned to `5.1.59`; its package exposes `net10.0` and declares MIT. The restored graph is SkiaSharp/SkiaSharp.HarfBuzz `3.119.0` and HarfBuzzSharp `8.3.1.1`, plus SkiaSharp.NativeAssets.Linux.NoDependencies/macOS/Win32 `3.119.0` and HarfBuzzSharp.NativeAssets.Linux/macOS/Win32 `8.3.1.1`. NuGet metadata for managed/native packages declares MIT. ScottPlot's package includes third-party notices; deployment must preserve applicable license/notice files. The relevant package metadata and notices were inspected; application distribution still requires bundling those notices.

Actual `Plot.SavePng` rendering was built and smoke-tested on Windows x64/.NET 10 without a window or display server. No Linux, macOS, or published/container RID was tested. The Linux no-dependencies package still requires standard C runtime/loader libraries; font fallback is OS-dependent and unpinned. No cross-platform PNG byte-stability claim is made. Render results record package versions, OS/runtime/RID and font configuration.

A2-V.3 R1 renders a concise title/subtitle and prominent integrity warning; detailed source, training, model, and fingerprint metadata remains in the structured result. Date-label density follows image width and visible session count while exact target ordinals/dates remain in chart data. Package versions are taken from the runtime dependency graph (`.deps.json`); managed assembly versions, native asset package versions, and native runtime versions are reported separately. Native runtime versions are `unavailable` unless exposed by a queryable API. Minimum dimensions are 640×480. Three synthetic default/minimum/gap-and-failed-forecast images are generated and byte-verified, but visual acceptance is pending human inspection because the available image viewer cannot read image bytes.

References: [ScottPlot 5.1.59 on NuGet](https://www.nuget.org/packages/ScottPlot/5.1.59), [ScottPlot console quickstart](https://scottplot.net/quickstart/console/), [ScottPlot license](https://github.com/ScottPlot/ScottPlot/blob/main/LICENSE), [SkiaSharp license](https://github.com/mono/SkiaSharp/blob/main/LICENSE.md), [SkiaSharp Linux native asset requirements](https://www.nuget.org/packages/SkiaSharp.NativeAssets.Linux.NoDependencies/3.119.0), [HarfBuzzSharp Linux native assets](https://www.nuget.org/packages/HarfBuzzSharp.NativeAssets.Linux/8.3.1.1), and [Microsoft `JsonDocument` .NET 10 API](https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsondocument?view=net-10.0).

## Accepted review decisions and remaining findings

- **V0-R1 (implemented):** validate source timestamp ordering before completion filtering; reject out-of-order input; support exactly one explicit last-completed-session date or terminal-row exclusion; terminal exclusion is user-declared, not evidence that remaining rows are complete.
- **V0-R2 (implemented):** reject missing, null, malformed, or unrepresentable timestamps with source-array index; never silently exclude them. Aligned blank price/volume values remain available for the existing importer.
- **V0-R3 (implemented):** exact decimal parsing without intermediate floating point or rounding, deterministic invariant CSV bytes, explicit input/output/depth/row/diagnostic limits, and failure results without partial CSV.
- **V0-R4 (implemented in A2-V.2):** resolve the default origin by five scheduled calendar sessions before the final admitted observation; preserve missing target dates and reject ineligible origins.
- **V0-R5 (implemented):** display context is 90 scheduled historical sessions through origin plus five evaluation sessions and requested pre-display SMA warm-up; missing observations remain gaps.
- **V0-R6 (renderer behavior verified):** deterministic replay/chart data are separate from operational metadata; rendering stages PNG and does not mutate immutable A1 artifacts, including on no-overwrite/cancellation failures. Complete bundle publication remains A2-V.4.

A2-V.1 conversion and A2-V.2 R1 replay are accepted. A2-V.3 adds only presentation and renderer-boundary code; no parallel model engine or A1 schema was introduced. A2-V.4 orchestration/publication is deferred. Forecasting/evaluation remain outside conversion and rendering.

The A1.7.2 v1 run requires exactly naive, drift, and harmonic models. First replay runs all three and can control chart visibility without changing the research run. Training-window comparisons use separate identical-origin configurations/runs and matched outcomes; do not weaken A1.7.2 v1 or introduce tuning. SMA-10/SMA-20 are trailing, chart-only calculations independent of display range and forecast inputs.

## Integrity and stop gate

- Strict point-in-time and retrospective admission stay separate. Yahoo data without genuine historical availability/revision evidence is retrospective; a retrieval timestamp or completed-session cutoff is not availability evidence.
- Preserve source JSON hash, generated CSV hash, conversion report, A1 import ID/fingerprint, A1 research run ID/fingerprint, and output artifact hashes in an additive A2-V manifest. Do not change A0/A1 schemas or fingerprints.
- Use only locally supplied data the user is authorized to process. The former A1.8 SPY CSV remains outside Git and its redistribution rights remain unconfirmed; do not use it as a committed fixture or commit provider data/derived datasets.
- A2-V remains separate from A2 numerical experiments. No A1.8 results, model parameters, TensorSpace code, provider acquisition, UI, database, or trading feature changes.

**Stop:** Stop after A2-V.3 and request review. Do not begin A2-V.4 before review.
