# FD5.5-C — Practical SPY Market Data Exploration

## 1. Objective and scope

This exploratory run exercised the existing `ScientificAnalysisEngine`, scientific CLI, report writer, and ScottPlot renderer on the admitted historical SPY series. It examines smoothing (C1), trailing observation support (C2), and reconstruction/Top-K choices (C3). These are retrospective reconstructions, not out-of-sample forecasts, investment recommendations, or evidence that selected frequencies are independent physical market forces. No configuration is declared a winner.

## 2. Historical data identity and limitations

- **Dataset identity:** `SPY-Aetherion-A1.8-YahooChart-2y`; existing import ID `import-0d7d1382b85a42b7a9c90bb1a82674fe`; historical-import fingerprint `aetherion.a1.historical-import.v1:fe9d0b864f54a634491b3790ca1cc388685e04790335c84d5b6b2bf8a62f3192`.
- **Source path:** the existing record expects `../Aetherion-A1.8-local-data/SPY/SPY_Aetherion_A1_8.csv` outside the repository. Its provenance and reproducibility records are [`SPY_Aetherion_A1_8_PROVENANCE.md`](../samples/a1.8/SPY_Aetherion_A1_8_PROVENANCE.md) and [`A1_8_REPRODUCIBILITY_REPORT.md`](A1_8_REPRODUCIBILITY_REPORT.md). The external copy was absent at the start of this work; the exact admitted CSV blob was recovered from local Git history (not downloaded or reconstructed), SHA-256 verified, and restored at that external path. No replacement data was used and the CSV remains untracked.
- **Source:** user-provided Yahoo Finance daily chart-response conversion; instrument SPY ETF, NYSE Arca (`US:NYSEARCA:SPY`). The conversion's original `SPY.json` is unavailable, so the claimed conversion cannot be independently replayed.
- **Input field and units:** provider-supplied `AdjustedClose`, retained under the existing `ProviderDefined` policy; source and signal units are `USD/share`. The exact corporate-action adjustment method, source retrieval time, and historical provider revision lineage are undocumented/unknown. No volume field was analyzed.
- **Coverage:** 500 accepted observations from 2024-11-25 through 2026-11-23; the existing import record reports zero rejected rows, zero missing sessions, zero missing adjusted-close values, and 500 unknown-availability warnings. The exceptional 2025-01-09 closure is registered. No sessions were interpolated or synthesized. One 2026-11-24 row is documented as excluded because it may have been incomplete.
- **Provenance limits:** the source retrieval timestamp and per-observation availability are unknown; this is not point-in-time-verified evidence. Data-use and redistribution terms remain unconfirmed, including for derived outputs. The historical data-quality and provenance limitations are not repaired by this analysis.

## 3. Common endpoint and support

All configurations end at the same admitted observation: **2026-11-23, absolute observation coordinate 499**. Date labels are presentation metadata only; the engine uses observation-index coordinates. Absolute and local origins are 0. The nested supports are:

| Count | First coordinate | Last coordinate | Resolution (cycles/observation) |
|---:|---:|---:|---:|
| 32 | 468 | 499 | 1/32 = 0.03125 |
| 64 | 436 | 499 | 1/64 = 0.015625 |
| 128 | 372 | 499 | 1/128 = 0.0078125 |

Trailing smoothing used actual observations preceding each window (MA-2: 1; MA-3: 2; MA-5: 4). No warm-up observation was fabricated. Common controls were linear detrending, rectangular spectral window, CS1 Top-K, RM2 or RM3 as listed, and RT3 transformed-signal target. Endpoint charts display 15 observations; this changes presentation only, not analysis support.

## 4. Configuration inventory and reuse

The committed [`spy-experiment-matrix.json`](../samples/fd5.5c/spy-experiment-matrix.json) contains 11 unique configurations for 13 experiment references. Aliases avoid re-running equivalent settings:

| Experiment | References |
|---|---|
| C1 smoothing | `C1-Identity`, `C1-MA2`, `C1-MA3`, `C1-MA5` |
| C2 support | `C2-N32`, `C1-MA2` (= C2-N64), `C2-N128` |
| C3 method / K | `C3-RM2-K1`, `C1-MA2` (= C3-RM2-K3), `C3-RM2-K5`, `C3-RM3-K1`, `C3-RM3-K3`, `C3-RM3-K5` |

The CLI produced 180 chart artifacts (179 per-configuration charts and one global comparison overlay), JSON analysis results, a Markdown comparison report, and 55 pairwise comparison results. All 11 analyses were available. Of the 55 pairwise comparisons, 36 were available and 19 were explicitly unavailable because their observation supports differ; no incompatible comparison was substituted. The global compatible configuration overlay displays the nine 64-observation analyses and explicitly omits `C2-N32` and `C2-N128` (2 omitted) because their absolute supports differ. All 11 analyses remain in the local generated reports. C2 support changes are shown with separate aligned charts and matched-overlap analysis, not an incompatible overlay.

## 5. C1 — Smoothing sensitivity

The selected bins were the same for all four configurations: 0.015625, 0.078125, and 0.109375 cycles/observation (periods 64, 12.8, and 9.14 observations). Energy retention is selected eligible energy / eligible energy, followed by selected energy / total spectrum energy. Reconstruction errors are against each configuration's own transformed target `S`; original-domain MAE is separately reported against the original observations `P`.

| Configuration | P–S deviation MAE / RMSE / max | Eligible / total energy retained | Target MAE / RMSE / max | Original-domain MAE / RMSE / max | Target endpoint signed / absolute error | Target endpoint slope error |
|---|---:|---:|---:|---:|---:|---:|
| Identity | 0 / 0 / 0 | 72.27% / 72.20% | 5.117 / 7.177 / 34.564 | 5.117 / 7.177 / 34.564 | +3.388 / 3.388 | -31.176 |
| MA-2 | 3.012 / 4.497 / 16.905 | 77.57% / 77.56% | 4.537 / 6.027 / 23.437 | 5.209 / 7.504 / 36.467 | +20.266 / 20.266 | -3.171 |
| MA-3 | 4.513 / 6.162 / 22.150 | 80.03% / 79.94% | 3.877 / 5.187 / 20.175 | 5.568 / 8.195 / 40.497 | +20.175 / 20.175 | +1.828 |
| MA-5 | 5.655 / 7.986 / 31.844 | 79.36% / 79.28% | 3.096 / 4.489 / 18.137 | 6.511 / 9.812 / 48.333 | +18.137 / 18.137 | +1.648 |

All values except energy are in `USD/share` (slope: `USD/share/observation`). The increasing P–S deviation confirms stronger smoothing changes the original signal more. Lower transformed-target error with longer smoothing does not imply better recovery of `P`: original-domain discrepancy rises from Identity through MA-5. Endpoint target errors and slopes also change independently of full-window error. Endpoint direction agreement was 1.0 in all four cases. First-difference MAE / direction agreement and second-difference MAE / curvature-direction agreement were: Identity 5.763 / 0.667 and 8.502 / 0.565; MA-2 3.482 / 0.730 and 4.274 / 0.548; MA-3 2.345 / 0.762 and 2.673 / 0.629; MA-5 1.444 / 0.714 and 1.549 / 0.742. Their corresponding first-/second-difference RMSE and maximum errors are retained in the locally generated `artifacts/fd5.5c-spy/results/analysis-summary.json`. Matched/missed/extra turning points were 10/16/4, 11/11/3, 11/6/2, and 11/11/2, respectively; mean matched displacement was 0.600, 0.455, 0.636, and 0.636 observations. These differences describe this support and detector tolerance, not general smoothing quality.

## 6. C2 — Observation-window sensitivity

The selected frequencies vary with support. Do not compare bin indices across window lengths; frequencies and periods below use cycles per observation and observations. Each row's transformed-target errors are for a different support and are **not a direct accuracy ranking**.

| Configuration | Selected frequency (period) | Eligible / total energy retained | Target MAE / RMSE / max | Target endpoint signed / absolute error | Target endpoint slope error |
|---|---|---:|---:|---:|---:|
| N=32 | 0.03125 (32), 0.06250 (16), 0.09375 (10.67) | 71.11% / 71.10% | 4.179 / 5.270 / 12.626 | +5.917 / 5.917 | -5.812 |
| N=64 (`C1-MA2`) | 0.015625 (64), 0.078125 (12.8), 0.109375 (9.14) | 77.57% / 77.56% | 4.537 / 6.027 / 23.437 | +20.266 / 20.266 | -3.171 |
| N=128 | 0.0078125 (128), 0.0234375 (42.67), 0.0390625 (25.6) | 59.90% / 59.89% | 6.666 / 8.991 / 42.169 | +40.778 / 40.778 | -1.391 |

Original-domain discrepancy (MAE / RMSE / max `USD/share`) was N32 6.023 / 8.014 / 24.758, N64 5.209 / 7.504 / 36.467, and N128 7.469 / 9.910 / 55.199. Full-support first-difference MAE / direction agreement and second-difference MAE / curvature-direction agreement were N32 4.422 / 0.742 and 5.950 / 0.500; N64 3.482 / 0.730 and 4.274 / 0.548; N128 3.773 / 0.543 and 3.997 / 0.468. Full RMSE and maximum dynamic errors remain in the local engine-generated JSON report. Endpoint direction agreement was 0 for N32 and 1 for N64/N128.

The existing FD5.4 window-sensitivity analyzer compared reconstructions on their shared absolute-coordinate overlap. N32/N64 shared coordinates 468–499 (32 observations): first-difference MAE was 4.422 vs 4.615, second-difference MAE 5.950 vs 6.026, and target endpoint errors 5.917 vs 20.266; the signed endpoint-error difference was 14.350. N64/N128 shared 436–499 (64): first differences 3.482 vs 4.405, second differences 4.274 vs 4.363, endpoint errors 20.266 vs 40.778, signed-error difference 20.512. N32/N128 shared 468–499 (32): first differences 4.422 vs 5.908, second differences 5.950 vs 6.045, endpoint errors 5.917 vs 40.778, signed-error difference 34.862. The signed differences are analyzer outputs for the matched overlap; they do not make full-support metrics directly comparable.

## 7. C3 — Reconstruction and Top-K sensitivity

The selected frequency groups were: K=1, 0.015625 (period 64); K=3, 0.015625/0.078125/0.109375 (64/12.8/9.14); K=5, 0.015625/0.046875/0.078125/0.109375/0.1875 (64/21.33/12.8/9.14/5.33). RM2 and RM3 used the same selected frequencies for each K.

| K | Eligible / total energy retained | RM2 target MAE / RMSE / max | Original-domain MAE / RMSE / max | First-difference MAE / direction agreement | Second-difference MAE / direction agreement | Matched / missed / extra turns | Target endpoint signed / absolute error; slope error; direction agreement |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 57.98% / 57.97% | 5.926 / 8.248 / 32.759 | 6.681 / 9.453 / 45.789 | 4.224 / 0.571 | 4.329 / 0.484 | 2 / 20 / 0 | +28.546 / 28.546; -4.212; 0 |
| 3 | 77.57% / 77.56% | 4.537 / 6.027 / 23.437 | 5.209 / 7.504 / 36.467 | 3.482 / 0.730 | 4.274 / 0.548 | 11 / 11 / 3 | +20.266 / 20.266; -3.171; 1 |
| 5 | 84.13% / 84.12% | 3.671 / 5.070 / 20.506 | 4.257 / 6.666 / 33.536 | 2.903 / 0.778 | 3.848 / 0.710 | 15 / 7 / 0 | +14.470 / 14.470; -6.035; 0 |

Errors are in `USD/share` except slopes (`USD/share/observation`); turning displacements are observations. RM3 pointwise and dynamic metrics match the corresponding RM2 results to floating-point residuals. RM2/RM3 original-domain discrepancy MAE/RMSE/max is K1 6.681 / 9.453 / 45.789, K3 5.209 / 7.504 / 36.467, K5 4.257 / 6.666 / 33.536. As K increases, the selected eligible energy and transformed-target pointwise fidelity improve on this finite sample, but endpoint slope/direction do not improve monotonically. This is a descriptive complexity/fidelity tradeoff, not automatic model selection.

RM2 inverse reconstruction and RM3 harmonic refitting were effectively identical at each matched K within floating-point residuals. Their maximum absolute pointwise differences were 2.27e-13 (K=1), 2.27e-13 (K=3), and 3.41e-13 `USD/share` (K=5). RM3 fits were all available and full rank: parameter count/rank 3/3, 7/7, and 11/11; condition numbers were approximately 1.0; residual RMS was 8.248, 6.027, and 5.070 `USD/share`. The existing reject-ill-conditioning policy was used; no frequency substitution or regularization occurred, and no fit failed. Fitted intercept and restored trend contributions remain separately classified from periodic components and DC.

## 8. Endpoint behavior

All runs share the final date/coordinate, but their endpoint target errors and slopes depend on the smoothing, support, and selected reconstruction. For example, C1 MA-2 has a target endpoint error of +20.266 `USD/share` and signed slope error -3.171 `USD/share/observation`; C2 N32 has +5.917 and -5.812; C2 N128 has +40.778 and -1.391. C3 RM2 endpoints move from +28.546 at K=1 to +14.470 at K=5 while signed slope errors are -4.212, -3.171, and -6.035 for K=1/3/5. These are endpoint reconstruction fidelity measures against the declared transformed target, not future-price errors.

## 9. Representative charts

The retained set below was generated from the completed engine results and existing renderer. C2 charts remain separate by support; the N64 endpoint chart is the shared C1-MA2 result. The selected C1/C3 overlays filter the already-computed compatible results; the stock CLI's one global comparison chart/report is also in the full local output.

### C1 smoothing

- [C1 smoothing comparison](FD5_5C_Demo/c1-smoothing-comparison.png)
- [C1 MA-2 original and smoothed signal](FD5_5C_Demo/c1-ma2-signal.png)

### C2 support sensitivity

- [N=32 spectrum](FD5_5C_Demo/c2-n32-spectrum.png) · [N=32 endpoint](FD5_5C_Demo/c2-n32-endpoint.png)
- [N=64 endpoint (shared C1-MA2)](FD5_5C_Demo/c2-n64-endpoint.png)
- [N=128 spectrum](FD5_5C_Demo/c2-n128-spectrum.png) · [N=128 endpoint](FD5_5C_Demo/c2-n128-endpoint.png)

### C3 reconstruction and components

- [C3 reconstruction and selection comparison](FD5_5C_Demo/c3-reconstruction-selection-comparison.png)
- [RM2 K=5 component, bin 12](FD5_5C_Demo/c3-rm2-k5-component-bin12.png) · [combined reconstruction](FD5_5C_Demo/c3-rm2-k5-combined.png)
- [first differences](FD5_5C_Demo/c3-rm2-k5-first-differences.png) · [turning points](FD5_5C_Demo/c3-rm2-k5-turning-points.png) · [endpoint](FD5_5C_Demo/c3-rm2-k5-endpoint.png)

All five requested chart families were emitted in the full run. The complete engine-generated `analysis-summary.json` and `comparison-summary.md` remain in the ignored local `artifacts/fd5.5c-spy/results/` directory; they include every per-configuration maximum error, dynamic metric and denominator, endpoint metric, RM3 diagnostic, and pairwise availability reason. The committed report retains the concise values needed to interpret the representative charts without committing the full generated output collection. PNG signatures and dimensions were checked. The session image reader could not load image bytes, so visual readability inspection remains outstanding.

## 10. Scientific limitations

This is one instrument, one endpoint, one approximately two-year sample, and a small predeclared configuration matrix. Historical availability and retrieval provenance are unknown, the adjusted-close methodology is not independently verified, and source redistribution terms remain unconfirmed. Full-support metrics for different N are not directly comparable; target metrics across smoothing settings refer to different transformed targets. Matched-overlap summaries mitigate but do not eliminate support effects. Retrospective reconstruction does not evaluate out-of-sample prediction, and spectral components should not be read as separately established causal or physical market forces.

## 11. Questions for future investigation

- How sensitive are these observations to longer, provenance-reviewed data and additional predeclared endpoints/regimes?
- Which representations and support-aware overlays best communicate target-vs-original discrepancy without implying identical domains?
- How should endpoint sensitivity, selected-component stability, and uncertainty be represented before any forecasting experiment?
- What separately approved, genuinely out-of-sample protocol would be required to test predictive value?

## 12. Implications for FD6 and desktop UI

The desktop experience should expose configuration, target/domain, support, units, availability, and omitted-chart coverage alongside every view; it should distinguish transformed-target fidelity from original-domain discrepancy and show restored trend/intercept separately from periodic terms. FD6 forecasting must be a separate, explicitly authorized out-of-sample investigation with time-aware availability controls; none of these retrospective curves or metrics establishes forecasting accuracy. The approved next development direction is UI0 architecture/technology selection and FD6 wave extrapolation/forecasting; their later implementation may proceed in parallel. WPF, Avalonia, and other appropriate .NET desktop choices remain open for UI0. Neither track is started here.

## Reproduction

From the repository root, with the exact admitted CSV at its external path:

```powershell
python .\Aetherion\scripts\prepare_fd55c_spy_cli_config.py --source ..\Aetherion-A1.8-local-data\SPY\SPY_Aetherion_A1_8.csv --output .\artifacts\fd5.5c-spy\scientific-analysis.json

dotnet run --project .\Aetherion\src\Aetherion.Cli\Aetherion.Cli.csproj -- scientific run --config .\artifacts\fd5.5c-spy\scientific-analysis.json --output-dir .\artifacts\fd5.5c-spy\reproduction-results --charts signal,frequency,waves,dynamics,endpoint,comparison --endpoint-length 15
```

The preparation script validates exact source hash, headers, dates, row count, finite positive `AdjustedClose`, and actual preceding warm-up availability. It emits the fixed 11-configuration CLI input without modifying the source CSV. The full generated input/results are local artifacts under `artifacts/fd5.5c-spy/` and are intentionally not committed; the matrix, adapter, concise report, and representative charts are committed. The two experiment-filtered overlays are retained outputs from the existing renderer over the already-computed analyses; the stock CLI's default comparison output is the compatible nine-configuration overlay with the two incompatible supports explicitly reported as omitted.
