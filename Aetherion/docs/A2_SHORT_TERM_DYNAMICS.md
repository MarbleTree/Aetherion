# A2 Short-Term Dynamics and Local Signal Characterization

**Status: Candidate research methods only.** A2.0 selects no method for implementation and makes no new signal or forecast claim.

The owner-confirmed product requirement makes smoothing, descriptive/spectral analysis, curve fitting and forecasting independently selectable. The initial proposed transformation experiment set is E01 raw adjusted close (control), E02 causal trailing SMA-2 (primary hypothesis), E03 SMA-3 and E04 SMA-5. SMA-2 is not a proven winner or default. The contract, warm-up, target-domain and compatibility proposals are in [A2_MODULAR_ANALYSIS_DESIGN.md](A2_MODULAR_ANALYSIS_DESIGN.md).

## Question and hypotheses

The descriptive question is whether local financial series contain measurable, stable structure over short training segments. The predictive question—kept separate—is whether any predeclared feature improves 1–5-session forecasts on later unseen outcomes.

| Hypothesis | Measurable test | Possible negative result |
|---|---|---|
| A predeclared transform reduces trend-dominated spectral artifacts. | Compare raw levels, first differences, simple returns, and log returns on identical trailing segments; record detrending and peak changes. | Peaks are unchanged, disappear, or are transform/window artifacts; no transform is consistently preferable. |
| A local spectral component is stable over adjacent windows. | Compare peak frequency, amplitude, phase, rank, and residual diagnostics across fixed-length trailing windows and independent instruments. | Frequency/amplitude/phase vary materially, peaks are absent, or estimates fail conditioning checks. |
| A stable descriptive component has forecast value. | Freeze the feature on training data, then test an explicitly specified forecasting model against naive/drift on the same future origin/target cohort and later holdout. | No matched-cohort MAE/RMSE improvement, poor coverage, or no repeat across instruments/periods. |

Finding a peak is not evidence for the third hypothesis. The same observations cannot be used both to discover and confirm a feature.

## Candidate methods

1. **Price-level and return views:** report which series is analyzed. Price levels are often trending and nonstationary. First differences and simple/log returns answer different questions; record exact formulas, treatment of nonpositive values, and session gaps. Do not compare unlike units without an explicit normalization.
2. **Detrending:** fit any mean/linear trend on the training segment only. Report results with and without detrending. A detrended spectrum describes residual variation under that procedure; detrending may remove genuine low-frequency behavior and is not neutral.
3. **Fourier spectrum and peaks:** use TensorSpace public sampled-series, spectral-estimation, windowing, and peak-detection contracts where appropriate. Freeze window type/convention, frequency range, ranking metric, and maximum candidates. Report the full diagnostic context, not only the best peak.
4. **Windowed analysis:** repeat the same predeclared procedure on fixed trailing segments; do not center windows across the forecast origin or use future observations. Compare local peak frequency, component amplitude/phase, and residual metrics descriptively.
5. **Fixed-frequency harmonic fits:** may characterize a predeclared component using existing TensorSpace public harmonic fitting. A fit on an in-sample segment is not a forecast test. A2.1 retains the existing 0.05 cycles/session model settings without tuning.

For the SMA experiments use `SMA_k[t] = mean(P[t-k+1..t])`, aligned to the newest included eligible observation. The first `k-1` values are unavailable; do not backfill, center, shift, or interpolate. Retain raw values and residuals. The proposed comparison permits up to `k-1` eligible, pre-origin warm-up observations before the nominal model-fit interval and reports them separately; this policy must be approved/frozen before experiments. Missing sessions remain metadata and are never synthetic samples. Evaluate a forecast of the smoothed signal against the matching transformed target; actual-price movement is a separate, explicitly mapped outcome.

These are candidates, not an approved production analysis pipeline. A2.0 does not add FFT code, a new estimator, preprocessing in a forecast model, or a TensorSpace API.

## Sampling and numerical limitations

Use trading-session index as the sample coordinate for daily exchange data; calendar gaps are not additional observations. Exceptional market closures follow the declared calendar. Missing expected sessions remain gaps and are never interpolated for a spectrum. If the sampling sequence is not uniform under the declared coordinate, reject or explicitly change the analysis plan rather than silently pretending it is uniform.

For `N` equally spaced observations with unit sample interval, nominal Fourier-bin spacing is approximately `1/N` cycles per trading session, and the Nyquist frequency is `0.5` cycles/session. Short windows have coarser frequency resolution. A 63-session window cannot sharply distinguish nearby low frequencies; annual-scale cycles require much longer records. Window functions reduce some spectral leakage while changing amplitude and effective resolution. Record the convention and compare only like-for-like setups.

Aliasing can make high-frequency behavior appear at a lower frequency when sampling is insufficient. Daily close sampling cannot resolve intraday cycles. A frequency estimate near a boundary, DC, or Nyquist needs explicit handling and is not automatically a meaningful economic cycle. Multiple peak searches create selection bias; record every tested range/option and use new data for confirmation.

## Nonstationarity, leakage, and uncertainty

Financial price levels, volatility, and correlation structures can change. One global spectrum can average across distinct regimes and conceal change. Repeated local windows can instead produce unstable estimates. Quantify uncertainty/sensitivity across window lengths, start/end choices fixed in advance, instruments, and years; do not report false precision from a single peak estimate.

For any time-forward use, estimate detrending, centering, scaling, candidate frequencies, and thresholds only from data available through the origin under the declared mode. No full-series preprocessing, bidirectional smoothing, final-holdout peak selection, future adjustment vintage claims, or label derived from future outcomes. Retrospective dates do not prove historical availability.

A2.0 does not assert a null model or significance test as universally valid. Surrogate/phase-randomized series may be considered later only with a documented exchangeability assumption, dependence treatment, and multiple-search correction. A peak that exceeds a chosen descriptive threshold can still be unstable and nonpredictive.

## Evaluation boundary

Descriptive outputs may include sample count, transform, window, frequency grid, peak candidates, fit diagnostics, residual summary, and across-window stability. They must be labeled descriptive and must not be added as forecast results in A1 ledgers. Predictive testing requires a separate preregistered hypothesis, unchanged baseline models, identical origin/target matched cohorts, coverage/failure reporting, and a later untouched holdout. An unfavorable result is retained; no peak or transform is tuned on that holdout.