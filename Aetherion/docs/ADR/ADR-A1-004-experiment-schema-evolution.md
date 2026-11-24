# ADR-A1-004 — A1 experiment schema evolution

**Status:** Accepted for the A1 design; fingerprint implementation is deferred.

## Context

A0 has published fixed version-1 snapshot and experiment fingerprint semantics and result artifacts. A1 introduces origins/cutoffs, training policies, model implementation identity, preprocessing/selection, and evaluation policies that A0 does not encode.

## Decision

Preserve every A0 schema, fingerprint algorithm/vector, reader, and export meaning. Before A1 forecast execution or persistence, define a distinct versioned A1 experiment specification and fingerprint schema containing all research-relevant A1 inputs or their immutable content identities. Give A1 forecast artifacts their own explicit schema version. Reject unsupported versions and keep predictions separate from observed outcomes. Any migration must be explicit, versioned, loss-aware, and must retain the original A0 artifact.

## Alternatives

- Add A1 fields to A0 canonical JSON while keeping the v1 identifier: rejected because it silently changes identity semantics and breaks fixed vectors.
- Reuse the A0 fingerprint for a specification containing unrepresented A1 inputs: rejected because it would falsely imply complete identity.
- Rewrite old artifacts in place: rejected because it destroys original meaning and evidence.

## Consequences

A1.0 introduces only immutable contracts and documents the required future identity; it does not generate fingerprints or persist A1 results. A0 identities and deterministic content exports remain unchanged.

## Deferred questions

Finalize the canonical A1 field order/encoding, fingerprint identifier, artifact schema, and any A0-to-A1 reader/export adapter before the first A1 execution milestone.
