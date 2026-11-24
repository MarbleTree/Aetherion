# A1 Reproducibility and Schema Evolution Design

**Status:** A1.0-A1.4 define and execute forecasts/evaluation; A1.5 adds an independent A1 specification fingerprint, versioned artifacts, local execution lifecycle, and offline CLI; A1.6 adds controlled synthetic validation and its separate versioned report. No A0 or A1 fingerprint schema changes.

## A0 compatibility boundary

A0 snapshot and experiment fingerprint algorithms, fixed schema-v1 test vectors, manifests, execution records, result artifact schema, and content exports remain unchanged. A0 artifacts continue to be read and interpreted under their existing schemas. A0's optional data-availability cutoff is an input-admission rule, not a per-origin A1 leakage guarantee. No A0 artifact may silently acquire A1 meaning.

## A1.5 versioned research identity

`A1ResearchExperimentSpecification` uses the distinct `aetherion.a1.research-spec.v1` schema and a canonical SHA-256 fingerprint. A0 snapshot content fingerprints remain inputs to, not substitutes for, the A1 identity. The v1 schema represents:

- A0 market-data snapshot content fingerprint and stable instrument identity;
- origin range/stride, explicit origin/cutoff policy, and horizon-to-target-session policy;
- training-window mode, minimum observation count, rolling lookback, missing-session behavior, and the calendar identifier/version plus expected session sequence used to validate contiguous drift history;
- model identifier/version and optional implementation metadata corresponding to the implementation actually executed;
- canonical model parameters, feature and preprocessing configuration, frequency-selection/fitting options, numerical precision/tolerance/resource policy, and optional seed;
- target-session evaluation window, selected metric definitions, directional tie convention, missing-outcome policy, and relative-metric denominator policy;
- the explicit outcome snapshot fingerprint and provenance, evaluation-as-of timestamp, and actual forecast/evaluation/numerical algorithm identities.

Canonical property/array ordering, normalized numeric/date/time rules, duplicate-property rejection, identifier format, null handling, and the fixed v1 vector are documented in [`A1_FINGERPRINT_SCHEMA_V1.md`](A1_FINGERPRINT_SCHEMA_V1.md). Execution IDs and output directories are excluded. Runtime/framework/OS details are recorded in the manifest; model/package/algorithm versions that affect results are represented in executed identity/configuration.

## Results and migrations

A1.5 persists separate versioned specification, forecast, evaluation, and metric artifacts. Forecast rows preserve failures and nullable predictions; outcomes and availability are stored only in evaluation. Readers validate structural schemas and checksums, then check semantic consistency against the canonical specification and execution record. This does not numerically recompute forecasts/evaluation or authenticate the source data. The manifest contains execution/runtime/provenance information and checksums for content artifacts. Full artifact fields and the local store's limitations are specified in [`A1_ARTIFACT_SCHEMA_V1.md`](A1_ARTIFACT_SCHEMA_V1.md).

Existing A0 readers remain available. No in-place upgrade or reinterpretation is allowed. If an export or migration is later required, implement an explicit one-way versioned adapter with documented loss/translation rules, retain the original artifact, and test that A0 fingerprints and deterministic exports remain unchanged. Do not write a new schema over an A0 artifact.

## A1.2 identity and persistence boundary

The model result and `WalkForwardResult` are immutable in-memory contracts. A1.2 does not calculate an A1 fingerprint, persist forecasts, retrieve outcomes, compute metrics, or migrate an A0 result. The A1.2 ledger remains an in-memory contract; A1.5 wraps it in separately versioned artifacts without identifying it by an A0 fingerprint. Point-in-time validity still depends on trustworthy source availability/revisions and complete provenance in supplied snapshots.

## A1.4 in-memory evaluation boundary

The completed walk-forward result now retains model configurations, snapshot/instrument/adjustment metadata, and the exact origin adjusted close used at each origin. These additions support in-memory forecast identity and point-in-time directional scoring; they do not create a persisted schema or change forecast predictions. The immutable evaluation identity includes instrument, model identifier/version and implementation metadata, canonical configuration, origin/cutoff, target, and horizon. It deliberately has no A1 experiment fingerprint.

Evaluation is deterministic for the same completed forecast ledger, compatible outcome snapshot, UTC as-of timestamp, policy, and supported runtime/numerical implementation. Records, aggregates, and diagnostics are explicitly ordered and immutable. As-of availability uses only effective bar/snapshot provenance; unknown timestamps are never inferred. A model's prediction is created before evaluation and is unaffected by changing the evaluation as-of timestamp or supplied outcome values.

The outcome snapshot must share the forecasting snapshot ID, instrument, adjustment policy, source, dataset ID/version, and adjustment metadata. A differing A0 snapshot-content fingerprint is accepted only with those compatibility checks, surfaced as a diagnostic, and compared only as content—not interpreted as an A1 identity. The explicitly supplied outcome values are used as available; A1.4 has no vintage store and cannot reconstruct prior revisions or prove that provider availability timestamps reflect historical knowledge. Directional calculations always use the origin price retained with the original forecast, never a later-snapshot replacement.

MAE retains decimal absolute price errors and reports a compensated `double` mean; exact zero comes from the original errors. `ExactPriceValue` and matched decimal MAE fields are optional and populated only when the decimal mean is verified exact; they remain null for rounded/underflowed decimal means rather than being derived by converting a `double` back to decimal. Relative MAE uses those finite double means from identical matched model/naive forecast keys, so a positive MAE below decimal's minimum remains a positive denominator and never triggers the zero policy. RMSE converts errors to `double`, uses scaled sum-of-squares accumulation, and requires finite results. Empty cohorts and exact-zero denominators are explicit states under the versioned policy. These formulas and policies are now included in the persisted version-1 specification/artifacts. Overlapping forecast horizons remain dependent, so descriptive metrics do not establish significance or superiority.

## A1.5 execution and reproducibility boundary

The Application runner validates declared and executed identities, fingerprints the actual immutable research inputs, then reuses the A1.2 walk-forward and A1.4 evaluation coordinators. Execution lifecycle and artifact publication are separate from research identity. Completed exports omit operational timestamps/IDs. The execution store stages and validates JSON, checksums the content files, publishes the bundle, and then marks the execution completed. The local JSON backend is same-process coordinated only and does not provide a multi-file transaction or cross-process lock; an interrupted publication can leave an orphan bundle. Cancellation is propagated and cannot yield a Completed lifecycle record.

Reproducibility is bounded by the supplied snapshots/provenance, availability timestamp trust, configured calendar/closures, supported package/runtime, and floating-point implementation. Historical session date, bar-level availability, provider revision, local snapshot retrieval, and experiment execution time are distinct: per-bar availability controls origin/evaluation eligibility; missing values stay unknown; optional manifest retrieval timestamps only record when local snapshots were loaded and do not enter the fingerprint. A retrieval timestamp is not evidence of historical provider availability, and supplied revision IDs/fingerprints do not prove that the historical source vintage was preserved. No A1 workflow reconstructs historical revisions, makes unknown availability trustworthy, or promises bitwise equality across arbitrary runtimes/platforms. Repeat executions of identical data and research-relevant provenance share the A1 fingerprint despite differing local retrieval times and produce byte-equivalent research-content exports under the documented supported runtime/numerical policy, while execution IDs and lifecycle timestamps differ.

## A1.6 validation identity and repeatability

A1.6 reuses A1.5 experiment fingerprints and artifacts for six fixed synthetic scenarios; it does not change A0/A1 fingerprints or define a competing experiment identity. The separate report identifier is `aetherion.a1.controlled-validation.v1`. Scenario version, generator parameters, the `xorshift64star-v1` algorithm/default seed, model configurations, calendar, windows, missing-data policies, horizons, and evaluation-as-of are recorded in the report. Seed overrides apply only to the noise scenario.

The persisted report is an operational audit and includes report generation time, A1 execution IDs, and checksums of the four existing A1 artifacts. Since those artifacts include execution-specific metadata, checksums are not expected to match across runs. `ValidationReportSerializer.SerializeCanonicalResearchContent` omits operational timestamps, execution IDs, and artifact checksums while retaining research-relevant scenario content, A1 fingerprints, metrics, and check statuses. The integration test executes the complete default suite twice and verifies equal snapshot/A1 fingerprints and byte-identical canonical report content. This repeatability guarantee is bounded to the same supported runtime/numerical implementation.

Validation outputs are synthetic methodology evidence only. They do not authenticate a third-party historical source or prove that its supplied availability/revision metadata reflects information actually available at each historical point in time.

## A1.7.1 historical import identity and provenance

Offline historical CSV imports use the independent SHA-256 identity `aetherion.a1.historical-import.v1`. The canonical fingerprint includes the exact source-byte checksum, normalization algorithm identity `aetherion.a1.csv-importer.v1`, and all interpretation inputs that affect normalized/research content: dataset and instrument identity, source identity/format version, declared market/time zone, adjustment and volume policy/methodology, provider revision identifier, availability policy, calendar identity/version/exceptional closures, missing/duplicate/invalid-row policies, configured optional columns, and explicit close/adjusted-close equivalence. Source filename, source retrieval timestamp, import ID/time, and filesystem/config/output paths are excluded. Retrieval time is retained as provenance but never becomes per-observation historical availability. Import package checksums and operational manifest fields are not substitutes for the research fingerprint.

Packages preserve exact original CSV bytes beside the versioned import specification, deterministic normalized rows, quality report, readiness assessment, and manifest. Reads verify checksums and deterministically rerun the importer before returning artifacts. The checksum/package is not signed and cannot authenticate the original provider or prove that supplied availability/revision claims are true. A1.7.1 does not change A0 snapshot or A1 research-spec schema-v1 fingerprints/vectors.

Unknown adjustment semantics retain provider adjusted-close values for audit but leave normalized adjusted close unavailable. A `Raw` price policy does not confer meaning on a separate `AdjustedClose` column; an explicit supported adjustment policy is required, or the importer must receive the explicit close-equivalence declaration allowed by the specification. Unknown historical availability remains null. `DocumentedProviderPolicy` has no implementation in v1 and is rejected, not guessed.

Research-readiness is deliberately distinct from fingerprint reproducibility. A byte-stable, retrospectively usable dataset can still be unsuitable for point-in-time work because availability/vintage evidence is missing or later-adjusted prices may incorporate future events. Only a later, separately reviewed A1.7.2 adapter may feed normalized values into existing A0/A1 contracts, preserving provenance and enforcing A1.2 cutoff/window checks and A1.4 outcome-as-of rules. Import and export do not run forecasts.
