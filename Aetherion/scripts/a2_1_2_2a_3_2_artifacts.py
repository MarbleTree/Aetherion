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
REPOSITORY_ROOT = Path(__file__).resolve().parents[2]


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
		state = json.loads(state_path.read_text(encoding="utf-8"))
		if state.get("manifestIdentity") != identity or state.get("bundleContentSha256") != new_content_digest:
			_fail("existing artifact status conflicts with the completed bundle")
		if state.get("verificationState") not in ("generated", "independently-verified", "failed-verification"):
			_fail("existing artifact has an unknown verification state")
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


def record_verification_state(artifact_root, identity, state_name, report_path=None, failure_code=None):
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
	state = json.loads(state_path.read_text(encoding="utf-8"))
	if state.get("schema") != STATE_SCHEMA or state.get("manifestIdentity") != identity:
		_fail("artifact state is malformed or bound to another manifest identity")
	if state.get("bundleRelativePath") != "bundles/" + digest:
		_fail("artifact state points outside its identity-derived bundle location")
	if state.get("verificationState") != "generated":
		_fail("verification state transition is allowed only from generated")
	bundle = root / state["bundleRelativePath"]
	if _bundle_inventory(bundle) != state.get("bundleInventory"):
		_fail("published artifact differs from its recorded relative inventory")
	if report_path is not None:
		report = Path(report_path)
		if report.is_absolute() or ".." in report.parts or report.is_symlink() or not report.is_file():
			_fail("verification report path must be a regular repository-relative file")
		state["verificationReport"] = {
			"path": report.as_posix(),
			"sha256": _digest_file(report),
		}
	else:
		state["verificationReport"] = None
	state["verificationState"] = state_name
	state["failureCode"] = failure_code
	_write_state(state_path, state)
	return state


def verify_artifact(artifact_root, identity):
	root = _artifact_root(artifact_root)
	digest = _identity_digest(identity)
	state_path = _state_path(root, digest)
	if not state_path.is_file():
		_fail("artifact state is missing")
	state = json.loads(state_path.read_text(encoding="utf-8"))
	if state.get("schema") != STATE_SCHEMA or state.get("manifestIdentity") != identity:
		_fail("artifact state is malformed or bound to another identity")
	if state.get("bundleRelativePath") != "bundles/" + digest:
		_fail("artifact state points outside its identity-derived bundle location")
	bundle = root / state["bundleRelativePath"]
	segmented.verify_bundle(bundle)
	if _bundle_inventory(bundle) != state.get("bundleInventory"):
		_fail("artifact relative inventory or physical digest differs")
	return state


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
	args = parser.parse_args(argv)
	try:
		if args.command == "publish":
			result = publish_bundle(args.candidate_bundle, args.artifact_root)
		elif args.command == "record-verification":
			result = record_verification_state(args.artifact_root, args.identity, args.state,
				report_path=args.report, failure_code=args.failure_code)
		else:
			result = verify_artifact(args.artifact_root, args.identity)
		print(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2))
		return 0
	except (ArtifactError, segmented.TransportError, OSError, KeyError, TypeError, ValueError) as error:
		print(f"validation artifact operation failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())