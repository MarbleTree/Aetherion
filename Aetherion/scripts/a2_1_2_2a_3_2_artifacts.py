#!/usr/bin/env python3
"""Validation-only content-addressed storage for completed segmented bundles."""

import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import stat
import sys
import uuid

import a2_1_2_2a_3_2_segmented_evidence as segmented

STATE_SCHEMA = "aetherion.a2.validation-artifact-state.v1"
REVALIDATION_SCHEMA = "aetherion.a2.validation-artifact-revalidation.v1"
REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
PILOT_REPORT_SCHEMAS = {
	("aetherion.a2.long-history-cp1-independent-pilot-validation.v1", 1),
	("aetherion.a2.long-history-cp1-independent-pilot-validation.v2", 2),
	("aetherion.a2.long-history-cp2-independent-verification.v1", 1),
}
LIFECYCLE_STATES = {"generated", "independently-verified", "failed-verification"}


class ArtifactError(ValueError):
	"""Artifact publication or state transition failed."""


def _fail(message):
	raise ArtifactError(message)


def _canonical_bytes(value):
	return json.dumps(value, ensure_ascii=False, allow_nan=False, sort_keys=True,
		separators=(",", ":")).encode("utf-8", errors="strict")


def _artifact_root(path):
	root = Path(path).expanduser().resolve()
	try:
		root.relative_to(REPOSITORY_ROOT)
	except ValueError:
		return root
	_fail("artifact root must be outside the Git repository")
	return root


def _digest_file(path):
	hasher = hashlib.sha256()
	with Path(path).open("rb") as stream:
		while True:
			chunk = stream.read(1024 * 1024)
			if not chunk:
				break
			hasher.update(chunk)
	return hasher.hexdigest()


def _bundle_inventory(bundle):
	entries = []
	for path in sorted(Path(bundle).iterdir(), key=lambda item: item.name):
		if path.is_symlink() or not path.is_file():
			_fail("completed bundle contains a non-file or symlink")
		entries.append({
			"path": path.name,
			"bytes": path.stat().st_size,
			"sha256": _digest_file(path),
		})
	return entries


def _protect_bundle(bundle):
	for path in Path(bundle).iterdir():
		path.chmod(path.stat().st_mode & ~stat.S_IWRITE)


def _identity_digest(identity):
	match = re.fullmatch(r"aetherion\.a2\.segmented-manifest\.v1:([0-9a-f]{64})", identity or "")
	if match is None:
		_fail("completed bundle has an invalid manifest identity")
	return match.group(1)


def _state_path(root, digest):
	return root / "status" / (digest + ".json")


def _read_json(path, description):
	try:
		return json.loads(Path(path).read_text(encoding="utf-8-sig"))
	except (OSError, ValueError, TypeError) as error:
		raise ArtifactError(f"{description} is unreadable or invalid JSON") from error


def _resolve_report_path(report_path):
	report = Path(report_path)
	if report.is_absolute() or report.drive or report.root or ".." in report.parts or not report.parts:
		_fail("verification report path must be repository-relative and cannot traverse outside the repository")
	candidate = REPOSITORY_ROOT.joinpath(*report.parts)
	current = REPOSITORY_ROOT
	for component in report.parts:
		current = current / component
		if current.is_symlink():
			_fail("verification report path cannot contain symlink components")
	try:
		resolved = candidate.resolve(strict=True)
		resolved.relative_to(REPOSITORY_ROOT)
	except (OSError, ValueError) as error:
		raise ArtifactError("verification report path escapes the repository or does not exist") from error
	if not resolved.is_file():
		_fail("verification report path must identify a regular repository file")
	return resolved.relative_to(REPOSITORY_ROOT).as_posix(), resolved


def _all_report_checks_pass(value):
	if isinstance(value, bool):
		return value
	if isinstance(value, dict):
		return all(_all_report_checks_pass(item) for item in value.values())
	if isinstance(value, list):
		return all(_all_report_checks_pass(item) for item in value)
	return type(value) is int and value >= 0


def _validate_independent_report(report_path, manifest, common):
	relative_path, resolved_path = _resolve_report_path(report_path)
	report = _read_json(resolved_path, "independent validation report")
	if not isinstance(report, dict):
		_fail("independent validation report is not a JSON object")
	if (type(report.get("schemaVersion")) is not int
			or (report.get("schema"), report.get("schemaVersion")) not in PILOT_REPORT_SCHEMAS):
		_fail("verification report schema or version is not a recognized independent pilot report")
	if (report.get("cf1ScientificVerificationPassed") is not True
			or report.get("preflightIndependentlyRecomputed") is not True
			or report.get("sourceAndCandidateEvidenceMatchedFrozenInputs") is not True
			or not isinstance(report.get("fixtureConformance"), dict)
			or not report["fixtureConformance"]
			or not _all_report_checks_pass(report["fixtureConformance"])):
		_fail("verification report does not record successful independent scientific verification")
	identities = manifest["identities"]
	expected = {
		"fixtureId": manifest["fixture"]["id"],
		"variantId": common["fixture"].get("variant"),
		"specificationIdentity": identities["specification"],
		"preflightIdentity": identities["preflight"],
		"executionPolicyIdentity": identities["executionPolicy"],
		"numericalResultIdentity": identities["numericalResult"],
		"resultContentIdentity": identities["resultContent"],
		"aggregateEvidenceIdentity": identities["aggregate"],
		"experimentManifestIdentity": manifest["manifestIdentity"],
		"experimentIdentity": identities["experiment"],
	}
	if any(report.get(field) != value for field, value in expected.items()):
		_fail("verification report fixture, variant, manifest, or scientific identity differs from the completed bundle")
	return {"path": relative_path, "sha256": _digest_file(resolved_path)}


def _load_bundle_manifest_and_common(bundle, identity):
	manifest = segmented._read_manifest(Path(bundle) / segmented.MANIFEST_FILE)
	if manifest.get("manifestIdentity") != identity:
		_fail("completed bundle manifest identity differs from the artifact state")
	common_descriptor = manifest["segments"][0]
	common = segmented._read_segment(Path(bundle) / common_descriptor["name"], common_descriptor)
	if common.get("fixture", {}).get("id") != manifest.get("fixture", {}).get("id"):
		_fail("completed bundle common fixture differs from its manifest")
	return manifest, common


def _validate_report_reference(reference, manifest, common):
	if (not isinstance(reference, dict) or set(reference) != {"path", "sha256"}
			or not isinstance(reference.get("sha256"), str)
			or re.fullmatch(r"[0-9a-f]{64}", reference["sha256"]) is None):
		_fail("artifact verification report reference is malformed")
	normalized = _validate_independent_report(reference["path"], manifest, common)
	if normalized != reference:
		_fail("recorded independent verification report digest or path differs")
	return normalized


def _validate_state(root, state, identity, bundle, manifest, common, inventory):
	if not isinstance(state, dict):
		_fail("artifact state is not a JSON object")
	if state.get("schema") != STATE_SCHEMA or type(state.get("schemaVersion")) is not int \
			or state.get("schemaVersion") != 1 or state.get("manifestIdentity") != identity:
		_fail("artifact state schema, version, or manifest identity is invalid")
	digest = _identity_digest(identity)
	if state.get("bundleRelativePath") != "bundles/" + digest:
		_fail("artifact state points outside its identity-derived bundle location")
	if state.get("bundleInventory") != inventory:
		_fail("artifact relative inventory or physical digest differs")
	content_digest = hashlib.sha256(_canonical_bytes(inventory)).hexdigest()
	if state.get("bundleContentSha256") != content_digest:
		_fail("artifact bundle inventory digest differs from its recorded value")
	if not Path(bundle).is_dir() or manifest.get("manifestIdentity") != identity:
		_fail("artifact bundle is missing or bound to another manifest identity")
	verification_state = state.get("verificationState")
	if not isinstance(verification_state, str) or verification_state not in LIFECYCLE_STATES:
		_fail("artifact has an invalid lifecycle state")
	report_reference = state.get("verificationReport")
	failure_code = state.get("failureCode")
	if verification_state == "generated":
		if report_reference is not None or failure_code is not None:
			_fail("generated artifact cannot contain verification evidence or a failure code")
	elif verification_state == "independently-verified":
		if failure_code is not None:
			_fail("independently verified artifact cannot retain a failure code")
		_validate_report_reference(report_reference, manifest, common)
	else:
		if report_reference is not None or not isinstance(failure_code, str) or not failure_code.strip():
			_fail("failed-verification state requires a failure code and cannot claim a report")
	return content_digest


def _revalidation_directory(root, digest):
	return Path(root) / "revalidations" / digest


def _read_revalidation_records(root, digest, identity, content_digest, manifest, common):
	revalidation_root = Path(root) / "revalidations"
	if revalidation_root.is_symlink():
		_fail("artifact revalidation history root cannot be a symlink")
	if revalidation_root.exists() and not revalidation_root.is_dir():
		_fail("artifact revalidation history root is not a directory")
	directory = _revalidation_directory(root, digest)
	if directory.is_symlink():
		_fail("artifact revalidation history path is not a regular directory")
	if not directory.exists():
		return []
	if not directory.is_dir():
		_fail("artifact revalidation history path is not a regular directory")
	reports = []
	seen_digests = set()
	for path in sorted(directory.iterdir(), key=lambda item: item.name):
		if path.is_symlink() or not path.is_file() or path.suffix != ".json":
			_fail("artifact revalidation history contains a non-file or symlink")
		try:
			record_bytes = path.read_bytes()
			record_digest = hashlib.sha256(record_bytes).hexdigest()
			record = json.loads(record_bytes.decode("utf-8-sig"))
		except (OSError, UnicodeDecodeError, ValueError) as error:
			raise ArtifactError("artifact revalidation record is unreadable or invalid") from error
		if path.name != record_digest + ".json":
			_fail("artifact revalidation record content-address does not match its bytes")
		if not isinstance(record, dict):
			_fail("artifact revalidation record is not a JSON object")
		if (record.get("schema") != REVALIDATION_SCHEMA
				or type(record.get("schemaVersion")) is not int or record["schemaVersion"] != 1
				or record.get("manifestIdentity") != identity
				or record.get("bundleContentSha256") != content_digest):
			_fail("artifact revalidation record schema or bundle binding is invalid")
		report = _validate_report_reference(record.get("verificationReport"), manifest, common)
		if report["sha256"] in seen_digests:
			_fail("artifact revalidation history duplicates a report digest")
		seen_digests.add(report["sha256"])
		reports.append(report)
	return reports


def _write_state(path, value):
	path.parent.mkdir(parents=True, exist_ok=True)
	temporary = path.with_name("." + path.name + ".partial-" + uuid.uuid4().hex)
	try:
		temporary.write_bytes(_canonical_bytes(value) + b"\n")
		os.replace(temporary, path)
	finally:
		if temporary.exists():
			temporary.unlink()


def publish_bundle(candidate_bundle, artifact_root):
	root = _artifact_root(artifact_root)
	candidate = Path(candidate_bundle).expanduser().resolve()
	staging_root = (root / "staging").resolve()
	try:
		candidate.relative_to(staging_root)
	except ValueError as error:
		raise ArtifactError("candidate bundle must be staged inside the configured artifact root") from error
	transport_result = segmented.verify_bundle(candidate)
	manifest = segmented._read_manifest(candidate / segmented.MANIFEST_FILE)
	identity = manifest["manifestIdentity"]
	digest = _identity_digest(identity)
	new_inventory = _bundle_inventory(candidate)
	new_content_digest = hashlib.sha256(_canonical_bytes(new_inventory)).hexdigest()
	root.mkdir(parents=True, exist_ok=True)
	bundle_root = root / "bundles"
	bundle_root.mkdir(parents=True, exist_ok=True)
	destination = bundle_root / digest
	if destination.exists():
		segmented.verify_bundle(destination)
		existing_manifest = segmented._read_manifest(destination / segmented.MANIFEST_FILE)
		existing_inventory = _bundle_inventory(destination)
		existing_content_digest = hashlib.sha256(_canonical_bytes(existing_inventory)).hexdigest()
		if existing_manifest["manifestIdentity"] != identity or existing_content_digest != new_content_digest:
			_fail("existing content-addressed identity has conflicting bundle content")
		if candidate.exists():
			shutil.rmtree(candidate)
	else:
		try:
			os.rename(candidate, destination)
		except OSError:
			if not destination.exists():
				raise
			segmented.verify_bundle(destination)
			existing_inventory = _bundle_inventory(destination)
			if hashlib.sha256(_canonical_bytes(existing_inventory)).hexdigest() != new_content_digest:
				_fail("concurrent content-addressed publication produced conflicting bundle content")
		new_inventory = _bundle_inventory(destination)
		new_content_digest = hashlib.sha256(_canonical_bytes(new_inventory)).hexdigest()
	_protect_bundle(destination)

	state_path = _state_path(root, digest)
	if state_path.exists():
		state = _read_json(state_path, "existing artifact state")
		if not isinstance(state, dict):
			_fail("existing artifact state is not a JSON object")
		if state.get("manifestIdentity") != identity or state.get("bundleContentSha256") != new_content_digest:
			_fail("existing artifact status conflicts with the completed bundle")
		existing_manifest, common = _load_bundle_manifest_and_common(destination, identity)
		inventory = _bundle_inventory(destination)
		_validate_state(root, state, identity, destination, existing_manifest, common, inventory)
		revalidations = _read_revalidation_records(root, digest, identity, new_content_digest,
			existing_manifest, common)
		if state["verificationState"] != "independently-verified" and revalidations:
			_fail("only independently verified artifacts may have revalidation reports")
	else:
		state = {
			"schema": STATE_SCHEMA,
			"schemaVersion": 1,
			"manifestIdentity": identity,
			"bundleRelativePath": "bundles/" + digest,
			"bundleContentSha256": new_content_digest,
			"bundleInventory": new_inventory,
			"verificationState": "generated",
			"verificationReport": None,
			"failureCode": None,
		}
		_write_state(state_path, state)
	return {
		"fixtureId": transport_result["fixtureId"],
		"manifestIdentity": identity,
		"bundleRelativePath": "bundles/" + digest,
		"verificationState": state["verificationState"],
		"bundleContentSha256": new_content_digest,
		"bundleInventory": new_inventory,
	}


def record_verification_state(artifact_root, identity, state_name, report_path=None, failure_code=None,
		transport_verified=False):
	if state_name not in ("independently-verified", "failed-verification"):
		_fail("verification state must be independently-verified or failed-verification")
	if (state_name == "independently-verified") != (report_path is not None):
		_fail("successful verification requires a report; failed verification must not claim one")
	if (state_name == "failed-verification") != (failure_code is not None):
		_fail("failed verification requires an explicit failure code")
	root = _artifact_root(artifact_root)
	digest = _identity_digest(identity)
	state_path = _state_path(root, digest)
	if not state_path.is_file():
		_fail("generated artifact state is missing")
	state = _read_json(state_path, "artifact state")
	if not isinstance(state, dict):
		_fail("artifact state is not a JSON object")
	if (state.get("schema") != STATE_SCHEMA or type(state.get("schemaVersion")) is not int
			or state.get("schemaVersion") != 1 or state.get("manifestIdentity") != identity):
		_fail("artifact state schema, version, or manifest identity is invalid")
	if state.get("bundleRelativePath") != "bundles/" + digest:
		_fail("artifact state points outside its identity-derived bundle location")
	bundle = root / state["bundleRelativePath"]
	if transport_verified:
		verify_artifact_bindings(root, identity)
	else:
		segmented.verify_bundle(bundle)
	inventory = _bundle_inventory(bundle)
	manifest, common = _load_bundle_manifest_and_common(bundle, identity)
	_validate_state(root, state, identity, bundle, manifest, common, inventory)
	if state.get("verificationState") != "generated":
		_fail("verification state transition is allowed only from generated")
	if _read_revalidation_records(root, digest, identity, state["bundleContentSha256"], manifest, common):
		_fail("generated artifact cannot have revalidation history")
	if report_path is not None:
		state["verificationReport"] = _validate_independent_report(report_path, manifest, common)
	else:
		state["verificationReport"] = None
	state["verificationState"] = state_name
	state["failureCode"] = failure_code
	_write_state(state_path, state)
	return state


def _verify_artifact(artifact_root, identity, verify_transport):
	root = _artifact_root(artifact_root)
	digest = _identity_digest(identity)
	state_path = _state_path(root, digest)
	if not state_path.is_file():
		_fail("artifact state is missing")
	state = _read_json(state_path, "artifact state")
	if not isinstance(state, dict):
		_fail("artifact state is not a JSON object")
	if state.get("bundleRelativePath") != "bundles/" + digest:
		_fail("artifact state points outside its identity-derived bundle location")
	bundle = root / state["bundleRelativePath"]
	if verify_transport:
		segmented.verify_bundle(bundle)
	inventory = _bundle_inventory(bundle)
	manifest, common = _load_bundle_manifest_and_common(bundle, identity)
	_validate_state(root, state, identity, bundle, manifest, common, inventory)
	revalidations = _read_revalidation_records(root, digest, identity,
		state["bundleContentSha256"], manifest, common)
	if state["verificationState"] != "independently-verified" and revalidations:
		_fail("only independently verified artifacts may have revalidation reports")
	state["revalidationReports"] = revalidations
	return state


def verify_artifact(artifact_root, identity):
	"""Verify transport, content-addressed inventory, lifecycle, and report bindings."""
	return _verify_artifact(artifact_root, identity, verify_transport=True)


def verify_artifact_bindings(artifact_root, identity):
	"""Recheck every physical digest and report binding after full transport/science verification."""
	return _verify_artifact(artifact_root, identity, verify_transport=False)


def record_revalidation_report(artifact_root, identity, report_path):
	root = _artifact_root(artifact_root)
	state = verify_artifact(root, identity)
	if state["verificationState"] != "independently-verified":
		_fail("revalidation requires an artifact already in independently-verified state")
	digest = _identity_digest(identity)
	bundle = root / state["bundleRelativePath"]
	manifest, common = _load_bundle_manifest_and_common(bundle, identity)
	report_reference = _validate_independent_report(report_path, manifest, common)
	if any(item["sha256"] == report_reference["sha256"] for item in state["revalidationReports"]):
		_fail("this independent report digest is already recorded as a revalidation")
	record = {
		"schema": REVALIDATION_SCHEMA,
		"schemaVersion": 1,
		"manifestIdentity": identity,
		"bundleContentSha256": state["bundleContentSha256"],
		"verificationReport": report_reference,
	}
	record_bytes = _canonical_bytes(record) + b"\n"
	record_digest = hashlib.sha256(record_bytes).hexdigest()
	revalidation_root = root / "revalidations"
	if revalidation_root.is_symlink():
		_fail("artifact revalidation history root cannot be a symlink")
	revalidation_root.mkdir(parents=True, exist_ok=True)
	record_directory = _revalidation_directory(root, digest)
	record_directory.mkdir(parents=True, exist_ok=True)
	if record_directory.is_symlink():
		_fail("artifact revalidation history path cannot be a symlink")
	record_path = record_directory / (record_digest + ".json")
	try:
		file_descriptor = os.open(record_path, os.O_CREAT | os.O_EXCL | os.O_WRONLY, 0o444)
	except FileExistsError as error:
		raise ArtifactError("revalidation record already exists; historical evidence was not overwritten") from error
	with os.fdopen(file_descriptor, "wb") as stream:
		stream.write(record_bytes)
		stream.flush()
		os.fsync(stream.fileno())
	return {
		"manifestIdentity": identity,
		"bundleContentSha256": state["bundleContentSha256"],
		"recordRelativePath": record_path.relative_to(root).as_posix(),
		"recordSha256": record_digest,
		"verificationReport": report_reference,
		"originalVerificationReportPreserved": state["verificationReport"],
	}


def main(argv=None):
	parser = argparse.ArgumentParser(description=__doc__)
	subparsers = parser.add_subparsers(dest="command", required=True)
	publish_parser = subparsers.add_parser("publish", help="publish a completed staged bundle by manifest identity")
	publish_parser.add_argument("candidate_bundle", type=Path)
	publish_parser.add_argument("--artifact-root", type=Path, required=True)
	state_parser = subparsers.add_parser("record-verification", help="record the independent verification state")
	state_parser.add_argument("identity")
	state_parser.add_argument("--artifact-root", type=Path, required=True)
	state_parser.add_argument("--state", choices=("independently-verified", "failed-verification"), required=True)
	state_parser.add_argument("--report", type=Path)
	state_parser.add_argument("--failure-code")
	verify_parser = subparsers.add_parser("verify", help="verify the published bundle and relative inventory")
	verify_parser.add_argument("identity")
	verify_parser.add_argument("--artifact-root", type=Path, required=True)
	revalidation_parser = subparsers.add_parser("record-revalidation", help="append a new report without replacing historical verification evidence")
	revalidation_parser.add_argument("identity")
	revalidation_parser.add_argument("--artifact-root", type=Path, required=True)
	revalidation_parser.add_argument("--report", type=Path, required=True)
	args = parser.parse_args(argv)
	try:
		if args.command == "publish":
			result = publish_bundle(args.candidate_bundle, args.artifact_root)
		elif args.command == "record-verification":
			result = record_verification_state(args.artifact_root, args.identity, args.state,
				report_path=args.report, failure_code=args.failure_code)
		elif args.command == "record-revalidation":
			result = record_revalidation_report(args.artifact_root, args.identity, args.report)
		else:
			result = verify_artifact(args.artifact_root, args.identity)
		print(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2))
		return 0
	except (ArtifactError, segmented.TransportError, OSError, KeyError, TypeError, ValueError) as error:
		print(f"validation artifact operation failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())