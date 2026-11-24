# A1.6 Controlled Validation Report Schema v1

## Identity and compatibility

- **Schema ID:** `aetherion.a1.controlled-validation.v1`
- **Schema version:** `1`
- **Validation specification version:** `1.0`
- **Encoding:** UTF-8 JSON, indented; dates and timestamps use invariant ISO-8601 forms; object/array output order is explicit.
- Unsupported report IDs/versions are rejected. The schema is independent of, and does not migrate, A0 or A1 fingerprint schema v1.

## Top-level properties

- `schemaId`, `schemaVersion`, `validationSpecificationVersion`
- `generatedAtUtc` (full operational report only)
- `succeeded` (true only when no check is Failed or Inconclusive)
- `scenarios` (sorted by `scenarioIdentifier`)

## Scenario identity and policy

Each scenario records its identifier/version/purpose, sorted parameter map, optional generator seed, A1 `experimentFingerprint`, execution ID (full report only), model identities/configurations, calendar identity/version, forecast/evaluation snapshot fingerprints, origin/target ranges, forecast horizons, evaluation-as-of, cutoff/training/missing-data/outcome policies, regime-change session when applicable, artifact checksums (full report only), model/horizon rows, validation checks, and separate mathematical-correctness, methodological-correctness, and observed-performance interpretations.

The A1 experiment fingerprint is the existing A1.5 identity. The report's execution ID is operational identity, not a validation fingerprint.

## Model/horizon result

For each model and trading-session horizon, `modelResults` contains:

- forecast row, successful, failed, and scoreable counts;
- available, missing, delayed/not-yet-available, unknown-availability, and invalid outcome counts;
- common-cohort count and an explicit empty-cohort reason;
- common-cohort MAE, RMSE, and directional accuracy objects (`status`, nullable finite `value`, nullable exact price value where applicable, denominator);
- `relativeMaeMatchedNaiveCohort`, retaining A1.4's original model-versus-naive matched-cohort semantics, with status, nullable value, and matched-row count;
- diagnostics.

Undefined metrics serialize with a status and JSON `null` value, never a fake zero. Non-finite JSON numbers are rejected/serialized unavailable. An empty common cohort has zero members but no metric value and is never ranked.

## Validation checks

`validationChecks` rows have `checkId`, `status`, and human-readable `detail`. Status is exactly `Passed`, `Failed`, `NotApplicable`, or `Inconclusive`. A report is unsuccessful if any required check fails or is inconclusive; `NotApplicable` is preserved, not reinterpreted as passed.

The current checks are point-in-time isolation, forecast determinism, calendar correctness, outcome eligibility, artifact integrity, cohort matching, and expected analytical baseline behavior.

## Ordering and canonical research content

Scenarios are sorted by identifier. Model results sort by model identifier/version then horizon. Checks, diagnostics/string collections, model configurations, horizons, and checksum entries use stable ordinal/numeric order. Values are finite and timestamps/numbers use invariant formatting.

The full report contains `generatedAtUtc`, execution IDs, and artifact checksums for operational audit. The canonical research-content serializer omits these operational fields/checksums and preserves the research inputs, A1 fingerprints, forecasts' aggregate results, and check outcomes. Repeated executions can therefore be compared without confusing distinct execution IDs/checksums with changed research content. Canonical validation content is distinct from the full persisted report.

## Report location and related artifacts

The CLI writes `validation-report.json` into a new output directory. The underlying A1.5 artifacts are under its `research-artifacts` child. Artifact checksums are reused and validated through the existing A1 store; this report does not replace those artifacts or their schemas.
