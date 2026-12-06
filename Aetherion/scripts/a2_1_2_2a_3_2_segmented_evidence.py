#!/usr/bin/env python3
"""Deterministic segmented transport for accepted CF1 semantic evidence.

The verifier exposes origin candidates through a lazy sequence backed by a one-origin
cache, so it never reconstructs a full candidate tree or concatenates segment payloads.
It also retains the common segment, the full aggregate inventory, and compact identity,
population, and summary state required by the accepted CF1 verifier. Compressed and
expanded segment sizes remain bounded at 32 MiB and 128 MiB; these logical bounds are
not a total-process-memory guarantee.
"""

import argparse
import gzip
import hashlib
import json
from collections.abc import Sequence
from pathlib import Path
import sys
import zlib

import a2_1_2_2a_3_0_populated_reference as cf1

MANIFEST_FILE = "manifest.json"
MANIFEST_SCHEMA = "aetherion.a2.segmented-semantic-evidence-manifest.v1"
EVIDENCE_SCHEMA = "aetherion.a2.window-sensitivity-semantic-evidence.v1"
MAX_COMPRESSED_BYTES = 32 * 1024 * 1024
MAX_EXPANDED_BYTES = 128 * 1024 * 1024
READ_CHUNK_BYTES = 64 * 1024
ORIGIN_ROLE = "origin"


class TransportError(ValueError):
	"""Invalid segmented transport, manifest, or evidence."""


def _fail(message):
	raise TransportError(message)


def _canonical_bytes(value):
	return json.dumps(value, ensure_ascii=False, allow_nan=False, sort_keys=True,
					  separators=(",", ":")).encode("utf-8", errors="strict")


def _digest(value):
	return hashlib.sha256(_canonical_bytes(value)).hexdigest()


def _identity(schema, value):
	return schema + ":" + _digest(value)


def _aggregate_inventory(evidence):
	aggregates = evidence["execution"]["aggregates"]
	accepted = cf1.accepted_aggregate_inventory()
	observed_keys = [row["aggregateKey"] for row in aggregates]
	accepted_keys = [row["aggregateKey"] for row in accepted]
	if observed_keys != accepted_keys:
		_fail("aggregate key inventory differs from the accepted CF1 inventory")
	return {
		"count": len(aggregates),
		"keysSha256": _digest(accepted),
		"recordsSha256": _digest(aggregates),
	}


def _candidate_inventory(evidence):
	preflight = evidence["preflight"]["candidates"]
	execution = evidence["execution"]["candidates"]
	if len(preflight) != len(execution):
		_fail("preflight/execution candidate count mismatch while creating transport")
	result = []
	for expected, actual in zip(preflight, execution):
		ordinal = expected["origin"]["scheduleOrdinal"]
		if expected["origin"] != actual["origin"]:
			_fail("preflight/execution candidate association differs")
		configurations = [
			{"index": index, "windowIdentifier": cell["configuration"]["windowIdentifier"],
			 "experimentIdentifier": cell["configuration"]["experimentIdentifier"]}
			for index, cell in enumerate(expected["configurations"])
		]
		result.append({"scheduleOrdinal": ordinal,
					   "sessionDate": expected["origin"]["sessionDate"],
					   "configurations": configurations})
	return result


def _experiment_identity(manifest):
	return _identity("aetherion.a2.segmented-cf1-experiment.v1", {
		"schema": manifest["schema"],
		"schemaVersion": manifest["schemaVersion"],
		"fixture": manifest["fixture"],
		"source": manifest["source"],
		"specificationIdentity": manifest["specificationIdentity"],
		"candidates": manifest["candidates"],
		"aggregateInventory": manifest["aggregateInventory"],
		"identities": {key: value for key, value in manifest["identities"].items()
						if key != "experiment"},
		"segments": manifest["segments"],
	})


def _manifest_identity(manifest):
	return _identity("aetherion.a2.segmented-manifest.v1",
					 {key: value for key, value in manifest.items()
					  if key != "manifestIdentity"})


def reseal_manifest(manifest):
	"""Recompute envelope hashes after deliberate offline manifest edits."""
	manifest["identities"]["experiment"] = _experiment_identity(manifest)
	manifest["manifestIdentity"] = _manifest_identity(manifest)
	return manifest


def _write_gzip(path, payload):
	compressed = gzip.compress(payload, compresslevel=9, mtime=0)
	if len(compressed) > MAX_COMPRESSED_BYTES:
		_fail("compressed segment exceeds 32 MiB validation bound")
	if len(payload) > MAX_EXPANDED_BYTES:
		_fail("expanded segment exceeds 128 MiB validation bound")
	path.write_bytes(compressed)
	return {"name": path.name, "compressedBytes": len(compressed),
			"expandedBytes": len(payload), "sha256": hashlib.sha256(payload).hexdigest()}


def create_bundle(source_path, bundle_path):
	"""Split one accepted monolithic fixture into common, per-origin, and aggregate segments."""
	source_path = Path(source_path)
	bundle_path = Path(bundle_path)
	evidence = cf1.read_evidence(source_path)
	if evidence.get("schema") != EVIDENCE_SCHEMA or evidence.get("schemaVersion") != 1:
		_fail("unsupported CF1 semantic evidence schema")
	if bundle_path.exists() and any(bundle_path.iterdir()):
		_fail("destination exists and is not empty")
	bundle_path.mkdir(parents=True, exist_ok=True)

	common = {key: evidence[key] for key in (
		"schema", "schemaVersion", "fixture", "source", "specificationRequest")}
	common["preflight"] = {key: value for key, value in evidence["preflight"].items()
		if key != "candidates"}
	common["execution"] = {key: value for key, value in evidence["execution"].items()
		if key not in ("candidates", "aggregates")}
	preflight_candidates = evidence["preflight"]["candidates"]
	execution_candidates = evidence["execution"]["candidates"]
	aggregates = evidence["execution"]["aggregates"]
	descriptors = []

	descriptors.append(_write_gzip(bundle_path / "0000-common.json.gz", _canonical_bytes(common)))
	for expected, actual in zip(preflight_candidates, execution_candidates):
		ordinal = expected["origin"]["scheduleOrdinal"]
		payload = {"scheduleOrdinal": ordinal, "preflightCandidate": expected,
				   "executionCandidate": actual}
		name = f"{ordinal + 1:04d}-origin-{ordinal:06d}.json.gz"
		descriptors.append(_write_gzip(bundle_path / name, _canonical_bytes(payload)))
	descriptors.append(_write_gzip(bundle_path / "9999-aggregates.json.gz",
								   _canonical_bytes({"aggregates": aggregates})))

	candidates = _candidate_inventory(evidence)
	fixture = evidence["fixture"]
	source = evidence["source"]
	manifest = {
		"manifestSchema": MANIFEST_SCHEMA,
		"schema": evidence["schema"],
		"schemaVersion": evidence["schemaVersion"],
		"fixture": {"id": fixture["id"], "sourceCsvSha256": fixture["sourceCsvSha256"]},
		"source": {"importId": source["importId"],
				   "sourceFingerprint": source["sourceFingerprint"],
				   "sourceChecksumSha256": source["sourceChecksumSha256"]},
		"specificationIdentity": evidence["preflight"]["specification"]["specificationIdentity"],
		"candidates": candidates,
		"segments": descriptors,
		"aggregateInventory": _aggregate_inventory(evidence),
		"identities": {
			"specification": evidence["preflight"]["specification"]["specificationIdentity"],
			"preflight": evidence["preflight"]["preflightIdentity"],
			"executionPolicy": evidence["execution"]["executionPolicyIdentity"],
			"numericalResult": evidence["execution"]["numericalResultIdentity"],
			"resultContent": evidence["execution"]["resultContentIdentity"],
			"aggregate": _identity("aetherion.a2.segmented-aggregate-evidence.v1",
									_aggregate_inventory(evidence)),
			"experiment": None,
		},
	}
	reseal_manifest(manifest)
	(bundle_path / MANIFEST_FILE).write_bytes(_canonical_bytes(manifest) + b"\n")
	return manifest


def _reject_duplicate_keys(pairs):
	result = {}
	for key, value in pairs:
		if key in result:
			_fail("duplicate JSON object key in segment")
		result[key] = value
	return result


def _reject_constant(value):
	_fail("non-standard JSON numeric constant in segment: " + value)


def _read_manifest(path):
	path = Path(path)
	try:
		size = path.stat().st_size
	except OSError as error:
		raise TransportError("manifest is missing or unreadable") from error
	if size > 4 * 1024 * 1024:
		_fail("manifest exceeds 4 MiB validation bound")
	try:
		manifest = json.loads(path.read_text(encoding="utf-8"),
							  object_pairs_hook=_reject_duplicate_keys,
							  parse_constant=_reject_constant)
	except (UnicodeError, json.JSONDecodeError) as error:
		raise TransportError("manifest is not strict UTF-8 JSON") from error
	if not isinstance(manifest, dict) or manifest.get("manifestSchema") != MANIFEST_SCHEMA:
		_fail("unsupported segmented evidence manifest")
	if manifest.get("manifestIdentity") != _manifest_identity(manifest):
		_fail("manifest identity digest mismatch")
	return manifest


def _validate_manifest_shape(manifest):
	expected_keys = {"manifestSchema", "schema", "schemaVersion", "fixture", "source",
					 "specificationIdentity", "candidates", "segments", "aggregateInventory",
					 "identities", "manifestIdentity"}
	if set(manifest) != expected_keys:
		_fail("manifest has missing or unexpected fields")
	if manifest["schema"] != EVIDENCE_SCHEMA or manifest["schemaVersion"] != 1:
		_fail("manifest binds an unsupported CF1 schema")
	if not isinstance(manifest["segments"], list) or not manifest["segments"]:
		_fail("manifest has no segment inventory")
	candidates = manifest["candidates"]
	if not isinstance(candidates, list) or not candidates:
		_fail("manifest has no ordered candidate inventory")
	ordinals = [item.get("scheduleOrdinal") for item in candidates if isinstance(item, dict)]
	if len(ordinals) != len(candidates) or len(set(ordinals)) != len(ordinals):
		_fail("candidate schedule ordinals are missing or duplicated")
	if ordinals != sorted(ordinals):
		_fail("candidate inventory is reordered")
	for candidate in candidates:
		configs = candidate.get("configurations")
		if not isinstance(configs, list) or [item.get("index") for item in configs] != list(range(16)):
			_fail("candidate configuration inventory is missing, duplicated, or reordered")
	names = [entry.get("name") for entry in manifest["segments"] if isinstance(entry, dict)]
	expected_names = ["0000-common.json.gz"]
	expected_names.extend(f"{ordinal + 1:04d}-origin-{ordinal:06d}.json.gz" for ordinal in ordinals)
	expected_names.append("9999-aggregates.json.gz")
	if len(names) != len(manifest["segments"]) or names != expected_names:
		_fail("segment inventory is missing, duplicated, unexpected, or reordered")
	if len(set(names)) != len(names):
		_fail("duplicate segment name")
	for entry in manifest["segments"]:
		if set(entry) != {"name", "compressedBytes", "expandedBytes", "sha256"}:
			_fail("segment descriptor has missing or unexpected fields")
		if (not isinstance(entry["compressedBytes"], int) or entry["compressedBytes"] < 0
				or not isinstance(entry["expandedBytes"], int) or entry["expandedBytes"] < 0
				or not isinstance(entry["sha256"], str) or len(entry["sha256"]) != 64):
			_fail("invalid segment byte count or digest")
	if manifest["identities"].keys() != {"specification", "preflight", "executionPolicy",
										  "numericalResult", "resultContent", "aggregate", "experiment"}:
		_fail("identity inventory has missing or unexpected fields")
	if manifest["identities"]["experiment"] != _experiment_identity(manifest):
		_fail("complete experiment identity mismatch")


def _read_segment(path, descriptor):
	path = Path(path)
	try:
		size = path.stat().st_size
	except OSError as error:
		raise TransportError("missing segment: " + path.name) from error
	if not path.is_file() or path.is_symlink():
		_fail("segment is not a regular file: " + path.name)
	if size > MAX_COMPRESSED_BYTES:
		_fail("compressed segment exceeds 32 MiB validation bound")
	if size != descriptor["compressedBytes"]:
		_fail("compressed segment size differs from manifest: " + path.name)

	inflater = zlib.decompressobj(16 + zlib.MAX_WBITS)
	expanded = bytearray()
	compressed_count = 0
	try:
		with path.open("rb") as stream:
			while True:
				chunk = stream.read(READ_CHUNK_BYTES)
				if not chunk:
					break
				compressed_count += len(chunk)
				if compressed_count > MAX_COMPRESSED_BYTES:
					_fail("compressed segment exceeds 32 MiB validation bound")
				if inflater.eof:
					_fail("trailing or concatenated gzip data in segment")
				pending = chunk
				while pending:
					remaining = MAX_EXPANDED_BYTES - len(expanded)
					output = inflater.decompress(pending, remaining + 1)
					expanded.extend(output)
					if len(expanded) > MAX_EXPANDED_BYTES:
						_fail("expanded segment exceeds 128 MiB validation bound")
					if inflater.unused_data:
						_fail("trailing or concatenated gzip data in segment")
					pending = inflater.unconsumed_tail
		if not inflater.eof:
			_fail("truncated gzip segment")
		tail = inflater.flush()
		expanded.extend(tail)
		if len(expanded) > MAX_EXPANDED_BYTES:
			_fail("expanded segment exceeds 128 MiB validation bound")
	except zlib.error as error:
		raise TransportError("invalid or truncated gzip segment: " + path.name) from error

	if len(expanded) != descriptor["expandedBytes"]:
		_fail("expanded segment size differs from manifest: " + path.name)
	if hashlib.sha256(expanded).hexdigest() != descriptor["sha256"]:
		_fail("segment digest mismatch: " + path.name)
	try:
		return json.loads(expanded.decode("utf-8", errors="strict"),
						  object_pairs_hook=_reject_duplicate_keys,
						  parse_constant=_reject_constant)
	except (UnicodeError, json.JSONDecodeError) as error:
		raise TransportError("segment is not strict UTF-8 JSON: " + path.name) from error


def _expected_segment_files(bundle_path, descriptors):
	expected = {MANIFEST_FILE} | {entry["name"] for entry in descriptors}
	actual = set()
	for child in Path(bundle_path).iterdir():
		if child.is_file() or child.is_symlink():
			actual.add(child.name)
		else:
			_fail("unexpected directory in evidence bundle: " + child.name)
	if actual != expected:
		missing = sorted(expected - actual)
		unexpected = sorted(actual - expected)
		if missing:
			_fail("missing segment or manifest file: " + ", ".join(missing))
		_fail("unexpected segment file: " + ", ".join(unexpected))


class _CandidatePairStore:
	"""Load and validate one candidate pair at a time for CF1's sequence consumers."""

	def __init__(self, bundle_path, descriptors, candidates):
		self.bundle_path = Path(bundle_path)
		self.descriptors = descriptors
		self.candidates = candidates
		self.cached_index = None
		self.cached_pair = None

	def get(self, index):
		if index == self.cached_index:
			return self.cached_pair
		descriptor = self.descriptors[index + 1]
		candidate_meta = self.candidates[index]
		segment = _read_segment(self.bundle_path / descriptor["name"], descriptor)
		if not isinstance(segment, dict) or set(segment) != {
				"scheduleOrdinal", "preflightCandidate", "executionCandidate"}:
			_fail("origin segment has missing or unexpected fields")
		ordinal = candidate_meta["scheduleOrdinal"]
		if segment["scheduleOrdinal"] != ordinal:
			_fail("origin segment is associated with the wrong candidate")
		preflight_candidate = segment["preflightCandidate"]
		execution_candidate = segment["executionCandidate"]
		if (preflight_candidate.get("origin", {}).get("scheduleOrdinal") != ordinal
				or execution_candidate.get("origin", {}).get("scheduleOrdinal") != ordinal):
			_fail("candidate payload has incorrect origin association")
		if (preflight_candidate["origin"].get("sessionDate") != candidate_meta["sessionDate"]
				or execution_candidate["origin"].get("sessionDate") != candidate_meta["sessionDate"]):
			_fail("candidate payload has incorrect scheduled-date association")
		observed_configs = [{"index": config_index,
			"windowIdentifier": config["configuration"]["windowIdentifier"],
			"experimentIdentifier": config["configuration"]["experimentIdentifier"]}
			for config_index, config in enumerate(preflight_candidate["configurations"])]
		if observed_configs != candidate_meta["configurations"]:
			_fail("candidate configuration association differs from manifest")
		self.cached_index = index
		self.cached_pair = (preflight_candidate, execution_candidate)
		return self.cached_pair


class _CandidateSequence(Sequence):
	"""Read-only lazy view over one side of the origin segments."""

	def __init__(self, store, side):
		self.store = store
		self.side = side

	def __len__(self):
		return len(self.store.candidates)

	def __getitem__(self, index):
		if isinstance(index, slice):
			return [self[item] for item in range(*index.indices(len(self)))]
		if index < 0:
			index += len(self)
		if index < 0 or index >= len(self):
			raise IndexError(index)
		return self.store.get(index)[self.side]


def verify_bundle(bundle_path):
	"""Incrementally verify segments with the accepted CF1 semantic reference."""
	bundle_path = Path(bundle_path)
	manifest = _read_manifest(bundle_path / MANIFEST_FILE)
	_validate_manifest_shape(manifest)
	_expected_segment_files(bundle_path, manifest["segments"])

	descriptors = manifest["segments"]
	common = _read_segment(bundle_path / descriptors[0]["name"], descriptors[0])
	if not isinstance(common, dict) or set(common) != set(("schema", "schemaVersion", "fixture", "source",
			"specificationRequest", "preflight", "execution")):
		_fail("common segment has missing or unexpected evidence sections")
	preflight_keys = set(common["preflight"])
	execution_keys = set(common["execution"])
	if "candidates" in preflight_keys or {"candidates", "aggregates"} & execution_keys:
		_fail("common segment contains fields reserved for origin/aggregate segments")
	if not isinstance(common["preflight"], dict) or not isinstance(common["execution"], dict):
		_fail("common segment preflight/execution sections are invalid")
	evidence = common
	store = _CandidatePairStore(bundle_path, descriptors, manifest["candidates"])
	evidence["preflight"]["candidates"] = _CandidateSequence(store, 0)
	evidence["execution"]["candidates"] = _CandidateSequence(store, 1)

	aggregate_descriptor = descriptors[-1]
	aggregate_segment = _read_segment(bundle_path / aggregate_descriptor["name"],
									  aggregate_descriptor)
	if not isinstance(aggregate_segment, dict) or set(aggregate_segment) != {"aggregates"}:
		_fail("aggregate segment has missing or unexpected fields")
	evidence["execution"]["aggregates"] = aggregate_segment["aggregates"]

	fixture = evidence["fixture"]
	source = evidence["source"]
	if manifest["fixture"] != {"id": fixture["id"], "sourceCsvSha256": fixture["sourceCsvSha256"]}:
		_fail("fixture binding differs from reconstructed evidence")
	if manifest["source"] != {"importId": source["importId"],
			"sourceFingerprint": source["sourceFingerprint"],
			"sourceChecksumSha256": source["sourceChecksumSha256"]}:
		_fail("source binding differs from reconstructed evidence")
	if manifest["specificationIdentity"] != evidence["preflight"]["specification"]["specificationIdentity"]:
		_fail("specification binding differs from reconstructed evidence")

	computed_aggregate_inventory = _aggregate_inventory(evidence)
	if computed_aggregate_inventory != manifest["aggregateInventory"]:
		_fail("aggregate inventory or origin-operand identity differs from manifest")
	identities = manifest["identities"]
	actual_identities = {
		"specification": evidence["preflight"]["specification"]["specificationIdentity"],
		"preflight": evidence["preflight"]["preflightIdentity"],
		"executionPolicy": evidence["execution"]["executionPolicyIdentity"],
		"numericalResult": evidence["execution"]["numericalResultIdentity"],
		"resultContent": evidence["execution"]["resultContentIdentity"],
		"aggregate": _identity("aetherion.a2.segmented-aggregate-evidence.v1",
								computed_aggregate_inventory),
	}
	for name, value in actual_identities.items():
		if identities[name] != value:
			_fail(name + " identity differs from reconstructed CF1 evidence")

	origins, cells = cf1.verify_fixture(evidence)
	expected_candidates = _candidate_inventory(evidence)
	if expected_candidates != manifest["candidates"]:
		_fail("ordered candidate/configuration inventory differs from verified evidence")
	# The reference reconstructs all existing CF1 identities, aggregate operands and
	# means, source mappings, operation history, and complete result identity here.
	return {"fixtureId": fixture["id"], "origins": origins, "successfulCells": cells,
			"aggregateCount": len(evidence["execution"]["aggregates"]),
			"numericalOperationCount": len(evidence["execution"]["numericalOperations"]),
			"identities": actual_identities,
			"experimentIdentity": manifest["identities"]["experiment"]}


def main(argv=None):
	parser = argparse.ArgumentParser(
		description="Create or incrementally verify deterministic segmented CF1 semantic evidence.",
		epilog=("Examples: python a2_1_2_2a_3_2_segmented_evidence.py create "
				"<fixture.json.gz> <bundle-dir>; python a2_1_2_2a_3_2_segmented_evidence.py "
				"verify <bundle-dir>. Verification uses the accepted CF1 reference and does not "
				"run the L01-L15 study."))
	subparsers = parser.add_subparsers(dest="command", required=True)
	create_parser = subparsers.add_parser("create", help="segment a monolithic CF1 fixture")
	create_parser.add_argument("source", type=Path, help="accepted monolithic .json.gz fixture")
	create_parser.add_argument("bundle", type=Path, help="new or empty destination directory")
	verify_parser = subparsers.add_parser("verify", help="verify a segmented fixture bundle")
	verify_parser.add_argument("bundle", type=Path, help="directory containing manifest.json and segments")
	args = parser.parse_args(argv)
	try:
		if args.command == "create":
			manifest = create_bundle(args.source, args.bundle)
			print(f"created {manifest['fixture']['id']} bundle: origins={len(manifest['candidates'])} "
				  f"segments={len(manifest['segments'])} experimentIdentity="
				  f"{manifest['identities']['experiment']}")
		else:
			result = verify_bundle(args.bundle)
			print(f"{result['fixtureId']}: origins={result['origins']}; "
				  f"successfulCells={result['successfulCells']}; aggregates={result['aggregateCount']}; "
				  f"incremental segmented CF1 verification passed")
		return 0
	except (TransportError, cf1.EvidenceError, OSError, KeyError, TypeError, IndexError) as error:
		print(f"segmented evidence verification failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())
