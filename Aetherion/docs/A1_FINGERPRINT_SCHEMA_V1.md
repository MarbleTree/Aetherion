# A1 Fingerprint Schema v1

**Identifier:** `aetherion.a1.research-spec.v1`

**Digest:** SHA-256 over canonical UTF-8 bytes, lower-case hexadecimal, prefixed with the identifier and a colon.

This is a new schema. A0 canonical bytes and fixed vectors are unchanged.

## Canonicalization rules

1. The top-level property order is exactly the order specified in [`A1_RESEARCH_EXPERIMENT_SPECIFICATION.md`](A1_RESEARCH_EXPERIMENT_SPECIFICATION.md). Nested walk-forward and evaluation properties also have explicit implementation order.
2. The canonical document is compact JSON encoded as UTF-8 without a BOM. Hash the exact bytes; do not hash an indented artifact wrapper.
3. Object properties in caller-provided canonical configurations are sorted ordinally by property name. Duplicate JSON properties and non-object model/calendar configurations are rejected. Array order is preserved for semantically ordered values; model identities and exceptional closure dates are explicitly sorted. Forecast horizon and metric order is the order in the validated versioned contracts.
4. Every nullable optional schema field is emitted, as either a JSON value or explicit `null`; it is never omitted. Unknown fields in the versioned CLI configuration are rejected.
5. Integers use ordinary base-10 JSON integer notation. Configuration numbers are parsed and emitted in normalized invariant JSON form; equivalent numeric spellings such as `0.0500` and `0.05` canonicalize identically. JSON strings use the `Utf8JsonWriter` escaping rules.
6. Dates use `yyyy-MM-dd`. Evaluation timestamps are required to be UTC and use `yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'`.
7. Models are sorted by model identifier, model version, canonical implementation metadata (null sorts as an empty sort key), canonical configuration JSON, then nullable seed. The seed itself is serialized as a number or explicit `null`.
8. Time series and session observations are not sorted by the A1 fingerprint layer. Their A0 snapshot content fingerprint preserves content/session order. Calendar exceptions are a set and are sorted before serialization.
9. SHA-256 uses the bytes of the exact canonical JSON. Fingerprint value format is `aetherion.a1.research-spec.v1:<64 lower-case hex characters>`.

The canonical configuration parser rejects duplicate object property names recursively, normalizes object property order and numeric values, and preserves arrays. Version-1 outer configuration validation rejects both unknown and duplicate fields. No serializer is allowed to insert execution ID, timestamps, output path, or display name into the fingerprint input.

## Fixed test vector

The following exact canonical JSON is fixed by `A1ResearchExperimentSpecificationTests.CanonicalSpecification_HasFixedVersionOneFingerprint`:

```json
{"fingerprintSchema":"aetherion.a1.research-spec.v1","specificationSchemaVersion":1,"instrumentId":"US:NYSE:TEST","marketDataFingerprint":"aetherion.snapshot.sha256.v1:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","adjustmentPolicy":"SplitAdjusted","sourceId":"fixture-source","datasetId":"fixture-dataset","datasetVersion":"v1","providerAdjustmentDescription":null,"calendarIdentifier":"NYSE","calendarVersion":"1","calendarConfiguration":{"closures":["2024-01-15"],"name":"NYSE"},"sessionPolicyVersion":"us-equity-session-policy.v1","walkForward":{"schemaVersion":1,"originStartSession":"2024-01-02","originEndSession":"2024-03-29","originStrideTradingSessions":1,"forecastHorizons":[1,5],"cutoffPolicy":"OriginAdjustedCloseAvailableAtUtc","trainingWindow":{"schemaVersion":1,"mode":"Expanding","minimumObservationCount":2,"maximumLookbackTradingSessions":null,"missingSessionBehavior":"RejectWindow"}},"models":[{"modelIdentifier":"baseline.drift","modelVersion":"1.0","implementationMetadata":null,"configuration":{},"seed":null},{"modelIdentifier":"baseline.naive","modelVersion":"1.0","implementationMetadata":null,"configuration":{},"seed":null}],"evaluationSchemaVersion":1,"evaluationAsOfUtc":"2024-04-01T00:00:00.0000000Z","evaluationPolicy":{"targetWindowStartSession":"2024-01-01","targetWindowEndSession":"2024-03-29","metrics":["MeanAbsoluteError","RootMeanSquaredError","DirectionalAccuracy","RelativeMaeVsNaive"],"missingOutcomePolicy":"RetainAsUnscored","directionalAccuracyTiePolicy":"CountAsIncorrect","relativeMetricDenominatorPolicy":"MarkUndefinedWhenNaiveMaeIsZero"},"outcomeSnapshotFingerprint":"aetherion.snapshot.sha256.v1:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","outcomeSourceId":"fixture-source","outcomeDatasetId":"fixture-dataset","outcomeDatasetVersion":"v1","outcomeAdjustmentMetadata":null,"algorithmIdentities":{"aetherion.evaluation":"1","aetherion.walkforward":"1"}}
```

Expected SHA-256: `346abab490cd073dd6d2f63c127170989fdb543a5021e525aee6d6811ad7c551`
Expected fingerprint: `aetherion.a1.research-spec.v1:346abab490cd073dd6d2f63c127170989fdb543a5021e525aee6d6811ad7c551`

Tests also verify model and object-property ordering, culture independence, and representative research input changes. Do not update this vector to accommodate an implementation change; a semantic schema change requires a new version and vector.