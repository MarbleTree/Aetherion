#!/usr/bin/env python3
"""Restartable validation-only orchestration for the frozen long-history study."""

import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import shutil
import sys
import tempfile
import time
import uuid

import a2_1_2_2a_3_1_fixture_source as source_oracle
import a2_1_2_2a_3_1_preflight_manifest_integrity as preflight_integrity
import a2_1_2_2a_3_2_artifacts as artifacts
import a2_1_2_2a_3_2_segmented_evidence as segmented

SCHEMA = "aetherion.a2.long-history-cp2-study-inventory.v1"
SCHEMA_VERSION = 1
COMPLETION_SCHEMA = "aetherion.a2.long-history-cp2-completion.v1"
COMPLETION_VERSION = 1
VARIANTS = ("baseline", "compressed-d180", "delayed-d249")
CP1_COMPLETED = {
	("L01", "baseline"): {
		"manifest": "aetherion.a2.segmented-manifest.v1:1725be8e5086da3c92e5eca536c9cd9d6edc512fd49c918b40c88ef127be7f38",
		"report": "Aetherion/docs/evidence/A2_1_2_2A_3_2_CP1/L01_baseline_validation_report.v1.json",
		"revalidation": "Aetherion/docs/evidence/A2_1_2_2A_3_2_CP1/L01_baseline_validation_report.v2.json",
	},
	("L07", "compressed-d180"): {
		"manifest": "aetherion.a2.segmented-manifest.v1:dfe1c003765f6836b6d6c4361129564090af75cff2586db59ee9ff1d37088dd6",
		"report": "Aetherion/docs/evidence/A2_1_2_2A_3_2_CP1/L07_compressed_d180_validation_report.v1.json",
		"revalidation": "Aetherion/docs/evidence/A2_1_2_2A_3_2_CP1/L07_compressed_d180_validation_report.v2.json",
	},
	("L12", "delayed-d249"): {
		"manifest": "aetherion.a2.segmented-manifest.v1:6e14cb8f8c2c762c7e9aaafeee67cade487d935bf22ee2d44c6d89efbfb38395",
		"report": "Aetherion/docs/evidence/A2_1_2_2A_3_2_CP1/L12_delayed_d249_validation_report.v1.json",
		"revalidation": "Aetherion/docs/evidence/A2_1_2_2A_3_2_CP1/L12_delayed_d249_validation_report.v2.json",
	},
}
CP1_MEASURED_BYTES = {
	"compressedEvidence": 201_467_746,
	"expandedEvidence": 2_723_617_913,
	"productionParts": 2_742_602_779,
}
EXPECTED_REMAINING = {
	"experiments": 42,
	"scheduledOrigins": 966,
	"configurationSlots": 15_456,
	"eligibleConfigurations": 11_354,
	"aggregateRecords": 78_624,
	"aggregateOriginAssociations": 1_808_352,
}
EXPECTED_COMPLETE = {
	"experiments": 45,
	"scheduledOrigins": 1_035,
	"configurationSlots": 16_560,
	"eligibleConfigurations": 12_165,
	"aggregateRecords": 84_240,
	"aggregateOriginAssociations": 1_937_520,
}


class StudyError(ValueError):
	"""Invalid frozen inventory, completion record, or orchestration transition."""


class StudyWriterLock:
	"""Process-held exclusive ledger ownership; stale lock files do not imply ownership."""

	def __init__(self, ledger_path):
		self.ledger_path = Path(ledger_path).expanduser().resolve()
		try:
			self.ledger_path.relative_to(artifacts.REPOSITORY_ROOT.resolve())
		except ValueError:
			pass
		else:
			raise StudyError("durable study ledger must be outside the Git repository")
		self.lock_path = self.ledger_path.with_name(self.ledger_path.name + ".lock")
		self.stream = None

	def __enter__(self):
		self.lock_path.parent.mkdir(parents=True, exist_ok=True)
		self.stream = self.lock_path.open("a+b")
		self.stream.seek(0, os.SEEK_END)
		if self.stream.tell() == 0:
			self.stream.write(b"\0")
			self.stream.flush()
		self.stream.seek(0)
		try:
			if os.name == "nt":
				import msvcrt
				msvcrt.locking(self.stream.fileno(), msvcrt.LK_NBLCK, 1)
			else:
				import fcntl
				fcntl.flock(self.stream.fileno(), fcntl.LOCK_EX | fcntl.LOCK_NB)
		except OSError as error:
			self.stream.close()
			self.stream = None
			raise StudyError("another CP2 study writer owns this ledger") from error
		return self

	def __exit__(self, exception_type, exception, traceback):
		if self.stream is not None:
			try:
				if os.name == "nt":
					import msvcrt
					self.stream.seek(0)
					msvcrt.locking(self.stream.fileno(), msvcrt.LK_UNLCK, 1)
				else:
					import fcntl
					fcntl.flock(self.stream.fileno(), fcntl.LOCK_UN)
			finally:
				self.stream.close()
				self.stream = None
		return False


def _canonical_bytes(value):
	return json.dumps(value, ensure_ascii=False, allow_nan=False, sort_keys=True,
		separators=(",", ":")).encode("utf-8", errors="strict")


def _digest_bytes(value):
	return hashlib.sha256(value).hexdigest()


def _read_json(path, description):
	try:
		return json.loads(Path(path).read_text(encoding="utf-8"))
	except (OSError, UnicodeDecodeError, ValueError, TypeError) as error:
		raise StudyError(f"{description} is missing, unreadable, or invalid JSON") from error


def _write_atomic(path, value):
	path = Path(path)
	path.parent.mkdir(parents=True, exist_ok=True)
	temporary = path.with_name("." + path.name + ".partial-" + uuid.uuid4().hex)
	try:
		with temporary.open("xb") as stream:
			stream.write(_canonical_bytes(value) + b"\n")
			stream.flush()
			os.fsync(stream.fileno())
		os.replace(temporary, path)
		if os.name == "nt":
			return
		try:
			fd = os.open(path.parent, os.O_RDONLY)
		except OSError:
			return
		try:
			os.fsync(fd)
		finally:
			os.close(fd)
	finally:
		if temporary.exists():
			temporary.unlink()


def _validate_attempt_production_report(entry, production):
	attempts = entry.get("attempts", [])
	if not attempts:
		return {"attemptRelativePath": None, "fileSha256": None,
			"canonicalSha256": _digest_bytes(_canonical_bytes(production))}
	latest = attempts[-1]
	details = latest.get("details", {})
	path_value = details.get("productionRunReportPath")
	if not path_value:
		raise StudyError("study attempt does not bind its authoritative production-run report")
	attempt_root = Path(latest["path"]).resolve()
	production_path = Path(path_value).resolve(strict=True)
	try:
		relative = production_path.relative_to(attempt_root)
	except ValueError as error:
		raise StudyError("production-run report escapes the experiment attempt directory") from error
	if relative.as_posix() != "production/production-run.v1.json":
		raise StudyError("production-run report is not at the accepted attempt-relative path")
	observed = _read_json(production_path, "attempt production-run report")
	if observed != production:
		raise StudyError("attempt production-run report differs from independently verified provenance")
	return {
		"attemptRelativePath": relative.as_posix(),
		"fileSha256": _digest_bytes(production_path.read_bytes()),
		"canonicalSha256": _digest_bytes(_canonical_bytes(production)),
	}


def _regular_tree_bytes(root):
	total = 0
	for directory, names, filenames in os.walk(root, followlinks=False):
		for name in names:
			if (Path(directory) / name).is_symlink():
				raise StudyError("artifact root contains a symlink during disk-space planning")
		for name in filenames:
			path = Path(directory) / name
			if path.is_symlink() or not path.is_file():
				raise StudyError("artifact root contains a non-regular file during disk-space planning")
			total += path.stat().st_size
	return total


def _entry_key(entry):
	return entry["fixtureId"], entry["variantId"]


def _expected_order():
	return [(f"L{fixture:02d}", variant) for fixture in range(1, 16) for variant in VARIANTS]


def build_inventory(source_directory, preflight_directory):
	"""Verify accepted frozen inputs and derive the exact 45-entry study inventory."""
	source_directory = Path(source_directory).resolve()
	preflight_directory = Path(preflight_directory).resolve()
	source_oracle.verify_bundle(source_directory)
	frozen_path = source_directory / "long_history_frozen_fixture_manifest.v1.json"
	source_manifest_path = source_directory / "long_history_source_manifest.v1.json"
	preparation_path = preflight_directory / "preparation_validation_report.v1.json"
	frozen_bytes = frozen_path.read_bytes()
	source_manifest_bytes = source_manifest_path.read_bytes()
	frozen = _read_json(frozen_path, "frozen fixture manifest")
	preparation = _read_json(preparation_path, "accepted preparation report")
	if frozen.get("schema") != "aetherion.a2.long-history-frozen-fixture-manifest.v1" \
			or frozen.get("schemaVersion") != 1 or frozen.get("numericalStudyExecuted") is not False:
		raise StudyError("frozen source manifest schema, version, or pre-study marker is invalid")
	if preparation.get("schema") != "aetherion.a2.long-history-preparation-validation-report.v1" \
			or preparation.get("variantCount") != 45 or preparation.get("candidateCountPerVariant") != 23 \
			or preparation.get("numericalStudyExecuted") is not False:
		raise StudyError("accepted preflight report schema or inventory is invalid")
	if _digest_bytes(source_manifest_bytes) != frozen.get("sourceManifestSha256"):
		raise StudyError("frozen source generator manifest digest differs")
	preflight_counts = preflight_integrity.verify(source_directory, preflight_directory)
	if preflight_counts[:2] != (45, 1_035):
		raise StudyError("read-only frozen preflight integrity did not verify all 45 admissions and 1,035 origin segments")

	frozen_entries = {_entry_key(item): item for item in frozen.get("sources", [])}
	preflight_entries = {(item["fixtureId"], item["variantId"]): item
		for item in preparation.get("results", [])}
	if len(frozen_entries) != 45 or len(preflight_entries) != 45 \
			or set(frozen_entries) != set(_expected_order()) or set(preflight_entries) != set(_expected_order()):
		raise StudyError("frozen source/preflight inventory is missing, duplicated, or unexpected")

	entries = []
	for key in _expected_order():
		frozen_entry = frozen_entries[key]
		preflight_entry = preflight_entries[key]
		candidates = frozen_entry.get("candidates")
		if not isinstance(candidates, list) or len(candidates) != 23:
			raise StudyError(f"{key[0]}/{key[1]} frozen candidate inventory must contain 23 origins")
		eligible_count = sum(len(item.get("eligibleConfigurations", [])) for item in candidates)
		if (preflight_entry.get("candidateCount") != 23
				or preflight_entry.get("eligibleCellCount") != eligible_count
				or frozen_entry.get("specificationIdentity") != preflight_entry.get("specificationIdentity")
				or frozen_entry.get("preflightIdentity") != preflight_entry.get("preflightIdentity")
				or frozen_entry.get("sourceCsvSha256") != preflight_entry.get("sourceCsvSha256")
				or frozen_entry.get("importId") != preflight_entry.get("importId")
				or frozen_entry.get("datasetFingerprint") != preflight_entry.get("datasetFingerprint")):
			raise StudyError(f"{key[0]}/{key[1]} source, preflight, or eligibility bindings conflict")
		if [item.get("scheduledOrdinal") for item in candidates] != [62 + 21 * i for i in range(22)] + [511]:
			raise StudyError(f"{key[0]}/{key[1]} scheduled-origin inventory differs from the frozen schedule")
		entries.append({
			"fixtureId": key[0],
			"variantId": key[1],
			"sourceCsvSha256": frozen_entry["sourceCsvSha256"],
			"importId": frozen_entry["importId"],
			"datasetFingerprint": frozen_entry["datasetFingerprint"],
			"specificationIdentity": frozen_entry["specificationIdentity"],
			"preflightIdentity": frozen_entry["preflightIdentity"],
			"observationCount": frozen_entry["observationCount"],
			"candidateCount": len(candidates),
			"configurationSlots": len(candidates) * 16,
			"eligibleConfigurationCount": eligible_count,
			"aggregateCount": 1_872,
			"aggregateOriginAssociationCount": 1_872 * len(candidates),
		})

	pilot_keys = set(CP1_COMPLETED)
	remaining = [entry for entry in entries if _entry_key(entry) not in pilot_keys]
	totals = {
		"experiments": len(remaining),
		"scheduledOrigins": sum(entry["candidateCount"] for entry in remaining),
		"configurationSlots": sum(entry["configurationSlots"] for entry in remaining),
		"eligibleConfigurations": sum(entry["eligibleConfigurationCount"] for entry in remaining),
		"aggregateRecords": sum(entry["aggregateCount"] for entry in remaining),
		"aggregateOriginAssociations": sum(entry["aggregateOriginAssociationCount"] for entry in remaining),
	}
	if totals != EXPECTED_REMAINING:
		raise StudyError(f"derived remaining inventory differs from the accepted structural inventory: {totals}")
	return {
		"schema": "aetherion.a2.long-history-cp2-experiment-inventory.v1",
		"schemaVersion": 1,
		"sourceManifestSha256": _digest_bytes(source_manifest_bytes),
		"frozenManifestSha256": _digest_bytes(frozen_bytes),
		"preflightValidationReportSha256": _digest_bytes(preparation_path.read_bytes()),
		"frozenIntegrity": {
			"sourceVariants": preflight_counts[0],
			"originSegments": preflight_counts[1],
			"compressedPreflightBytes": preflight_counts[2],
			"expandedPreflightBytes": preflight_counts[3],
			"freshSemanticPreflightCount": 0,
			"freshSemanticPreflightLimitation": "The accepted 45-request semantic preflight report is historical; each experiment receives a fresh authoritative and independent preflight before execution.",
		},
		"experiments": entries,
		"cp1CompletedExperiments": [
			{"fixtureId": fixture, "variantId": variant, "manifestIdentity": CP1_COMPLETED[(fixture, variant)]["manifest"]}
			for fixture, variant in _expected_order() if (fixture, variant) in pilot_keys
		],
		"remainingTotals": totals,
	}


def _validate_completion_evidence(entry, state, artifact_root, report_reference=None,
		expected_manifest=None):
	verification_state = state.get("verificationState")
	if verification_state not in ("generated", "independently-verified"):
		raise StudyError("failed or ungenerated artifact cannot be recognized as complete")
	identity = state.get("manifestIdentity")
	if expected_manifest is not None and identity != expected_manifest:
		raise StudyError("artifact manifest identity conflicts with the expected CP1 pilot binding")
	stored_reference = state.get("verificationReport")
	if verification_state == "independently-verified":
		if report_reference is not None and stored_reference != report_reference:
			raise StudyError("completion report reference differs from the promoted artifact binding")
		report_reference = stored_reference
	elif stored_reference is not None or report_reference is None:
		raise StudyError("generated evidence requires a proposed independent report reference")
	if (not isinstance(report_reference, dict) or set(report_reference) != {"path", "sha256"}
			or not isinstance(report_reference["path"], str)
			or not isinstance(report_reference["sha256"], str)):
		raise StudyError("independent report reference is malformed")
	relative_path, report_path = artifacts._resolve_report_path(report_reference["path"])
	if relative_path != report_reference["path"] or _digest_bytes(report_path.read_bytes()) != report_reference["sha256"]:
		raise StudyError("independent report digest or repository path differs from its binding")
	report = _read_json(report_path, "independent report")
	bundle = Path(artifact_root).resolve() / state["bundleRelativePath"]
	manifest, common = artifacts._load_bundle_manifest_and_common(bundle, identity)
	if artifacts._validate_independent_report(relative_path, manifest, common) != report_reference:
		raise StudyError("independent report schema, scientific identity, or digest differs from its artifact binding")
	identities = manifest["identities"]
	expected_report = {
		"fixtureId": entry["fixtureId"],
		"variantId": entry["variantId"],
		"sourceCsvSha256": entry["sourceCsvSha256"],
		"specificationIdentity": entry["specificationIdentity"],
		"preflightIdentity": entry["preflightIdentity"],
		"executionPolicyIdentity": identities["executionPolicy"],
		"numericalResultIdentity": identities["numericalResult"],
		"resultContentIdentity": identities["resultContent"],
		"aggregateEvidenceIdentity": identities["aggregate"],
		"experimentManifestIdentity": identity,
		"experimentIdentity": identities["experiment"],
		"candidateCount": entry["candidateCount"],
		"configurationSlotCount": entry["configurationSlots"],
		"eligibleConfigurationCount": entry["eligibleConfigurationCount"],
		"aggregateCount": entry["aggregateCount"],
		"aggregateOriginAssociationCount": entry["aggregateOriginAssociationCount"],
	}
	if not isinstance(report, dict) or any(report.get(name) != value for name, value in expected_report.items()):
		raise StudyError("independent report source, fixture, population, or scientific identity conflicts with the frozen inventory")
	production = report.get("productionRun")
	if (not isinstance(production, dict)
			or production.get("schema") not in (
				"aetherion.a2.long-history-cp1-production-run.v1",
				"aetherion.a2.long-history-cp2-production-run.v1")
			or production.get("schemaVersion") != 1
			or production.get("completeStudyExecuted") is not False):
		raise StudyError("independent report lacks accepted production-run provenance")
	expected_production = {
		"fixtureId": entry["fixtureId"],
		"variantId": entry["variantId"],
		"sourceCsvSha256": entry["sourceCsvSha256"],
		"importId": entry["importId"],
		"datasetFingerprint": entry["datasetFingerprint"],
		"specificationIdentity": entry["specificationIdentity"],
		"preflightIdentity": entry["preflightIdentity"],
		"executionPolicyIdentity": identities["executionPolicy"],
		"numericalResultIdentity": identities["numericalResult"],
		"resultContentIdentity": identities["resultContent"],
		"configurationSlots": entry["configurationSlots"],
		"eligibleConfigurationCount": entry["eligibleConfigurationCount"],
		"aggregateCount": entry["aggregateCount"],
		"aggregateOriginAssociationCount": entry["aggregateOriginAssociationCount"],
	}
	if any(production.get(name) != value for name, value in expected_production.items()):
		raise StudyError("production-run source, identity, or structural inventory differs from the frozen experiment")
	counts = {
		"candidateCount": report.get("candidateCount"),
		"configurationSlotCount": report.get("configurationSlotCount"),
		"eligibleConfigurationCount": report.get("eligibleConfigurationCount"),
		"attemptedConfigurationCount": report.get("attemptedConfigurationCount"),
		"successfulConfigurationCount": report.get("successfulConfigurationCount"),
		"failedConfigurationCount": report.get("failedConfigurationCount", production.get("failedConfigurationCount")),
		"aggregateCount": report.get("aggregateCount"),
		"aggregateOriginAssociationCount": report.get("aggregateOriginAssociationCount"),
	}
	production_counts = {
		"candidateCount": production.get("scheduledOriginCount"),
		"configurationSlotCount": production.get("configurationSlots"),
		"eligibleConfigurationCount": production.get("eligibleConfigurationCount"),
		"attemptedConfigurationCount": production.get("attemptedConfigurationCount"),
		"successfulConfigurationCount": production.get("successfulConfigurationCount"),
		"failedConfigurationCount": production.get("failedConfigurationCount"),
		"aggregateCount": production.get("aggregateCount"),
		"aggregateOriginAssociationCount": production.get("aggregateOriginAssociationCount"),
	}
	if (any(type(value) is not int or value < 0 for value in counts.values())
			or counts != production_counts
			or counts["candidateCount"] != entry["candidateCount"]
			or counts["configurationSlotCount"] != entry["configurationSlots"]
			or counts["eligibleConfigurationCount"] != entry["eligibleConfigurationCount"]
			or counts["attemptedConfigurationCount"] != counts["eligibleConfigurationCount"]
			or counts["successfulConfigurationCount"] != counts["eligibleConfigurationCount"]
			or counts["failedConfigurationCount"] != 0
			or counts["aggregateCount"] != entry["aggregateCount"]
			or counts["aggregateOriginAssociationCount"] != entry["aggregateOriginAssociationCount"]):
		raise StudyError("independently derived configuration outcomes or aggregate inventories do not reconcile")
	if production.get("numericalOperationEvidenceCount") != report.get("numericalOperationEvidenceCount"):
		raise StudyError("production and independent numerical-operation inventories differ")
	dependency = production.get("dependencyEvidence")
	execution_evidence = common.get("execution")
	bundle_dependency = (execution_evidence.get("dependencyEvidence")
		if isinstance(execution_evidence, dict) else None)
	dependency_hashes = (
		"corePackageArchiveSha256", "coreResolvedPackageSha256",
		"signalProcessingPackageArchiveSha256", "signalProcessingResolvedPackageSha256")
	if (not isinstance(dependency, dict)
			or not isinstance(bundle_dependency, dict)
			or any(not isinstance(dependency.get(name), str) or not dependency[name]
				for name in ("corePackageIdentity", "signalProcessingPackageIdentity", "sourceCommit",
					"runtimeDescription", "processArchitecture", "operatingSystemArchitecture"))
			or any(re.fullmatch(r"[0-9a-f]{64}", dependency.get(name, "")) is None
				for name in dependency_hashes)):
		raise StudyError("production dependency provenance is missing or malformed")
	for assembly_name in ("coreAssembly", "signalProcessingAssembly"):
		assembly = dependency.get(assembly_name)
		if (not isinstance(assembly, dict) or not assembly.get("assemblyIdentity")
				or re.fullmatch(r"[0-9a-f]{64}", assembly.get("sha256", "")) is None):
			raise StudyError("production dependency assembly provenance is missing or malformed")
	if (any(bundle_dependency.get(name) != value for name, value in dependency.items())
			or bundle_dependency.get("buildTimeSourceWorkingTreeClean") is not True
			or not isinstance(bundle_dependency.get("sourceEvidenceProvenance"), str)
			or not bundle_dependency["sourceEvidenceProvenance"]):
		raise StudyError("production dependency provenance differs from the independently bundled execution evidence")
	production_binding = _validate_attempt_production_report(entry, production)
	return {
		"schema": COMPLETION_SCHEMA,
		"schemaVersion": COMPLETION_VERSION,
		"fixtureId": entry["fixtureId"],
		"variantId": entry["variantId"],
		"sourceCsvSha256": entry["sourceCsvSha256"],
		"specificationIdentity": entry["specificationIdentity"],
		"preflightIdentity": entry["preflightIdentity"],
		"executionPolicyIdentity": identities["executionPolicy"],
		"numericalResultIdentity": identities["numericalResult"],
		"resultContentIdentity": identities["resultContent"],
		"aggregateEvidenceIdentity": identities["aggregate"],
		"manifestIdentity": identity,
		"bundleContentSha256": state["bundleContentSha256"],
		"bundleInventory": state["bundleInventory"],
		"verificationReport": report_reference,
		"observedOutcome": counts,
		"dependencyProvenance": bundle_dependency,
		"productionRunBinding": production_binding,
	}


def _completion_from_verified_artifact(entry, state, artifact_root, expected_manifest=None,
		report_reference=None):
	if state.get("verificationState") != "independently-verified" and report_reference is None:
		raise StudyError("generated or failed artifact cannot be recognized as complete")
	return _validate_completion_evidence(entry, state, artifact_root, report_reference, expected_manifest)


class StudyLedger:
	"""Durable, atomic per-experiment lifecycle inventory stored outside Git."""

	TRANSITIONS = {
		"pending": {"in-progress"},
		"in-progress": {"generated", "failed", "interrupted"},
		"generated": {"independently-verified", "failed", "interrupted"},
		"interrupted": {"in-progress"},
		"failed": set(),
		"independently-verified": set(),
	}

	def __init__(self, path, inventory):
		self.path = Path(path).expanduser().resolve()
		self.inventory = inventory
		try:
			self.path.relative_to(artifacts.REPOSITORY_ROOT.resolve())
		except ValueError:
			pass
		else:
			raise StudyError("durable study ledger must be outside the Git repository")
		self.inventory_digest = _digest_bytes(_canonical_bytes(inventory))
		if self.path.exists():
			self.data = _read_json(self.path, "durable study ledger")
			self._validate()
		else:
			self.data = self._new_ledger()
			self._persist()

	def _new_ledger(self):
		experiments = []
		for entry in self.inventory["experiments"]:
			experiments.append({
				**entry,
				"state": "pending",
				"attempts": [],
				"completion": None,
			})
		return {
			"schema": SCHEMA,
			"schemaVersion": SCHEMA_VERSION,
			"studyIdentity": self.inventory_digest,
			"sourceManifestSha256": self.inventory["sourceManifestSha256"],
			"frozenManifestSha256": self.inventory["frozenManifestSha256"],
			"experiments": experiments,
			"createdUtc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
		}

	def _validate(self):
		if (self.data.get("schema") != SCHEMA or self.data.get("schemaVersion") != SCHEMA_VERSION
				or self.data.get("studyIdentity") != self.inventory_digest):
			raise StudyError("durable study ledger schema, version, or frozen inventory identity differs")
		experiments = self.data.get("experiments")
		if not isinstance(experiments, list) or len(experiments) != 45:
			raise StudyError("durable study ledger must contain exactly 45 unique experiments")
		keys = [_entry_key(item) for item in experiments]
		if len(set(keys)) != 45 or keys != [_entry_key(item) for item in self.inventory["experiments"]]:
			raise StudyError("durable study ledger contains duplicate, missing, reordered, or unexpected experiments")
		for item, expected in zip(experiments, self.inventory["experiments"]):
			if any(item.get(field) != value for field, value in expected.items()):
				raise StudyError("durable study ledger experiment identity differs from the frozen inventory")
			state = item.get("state")
			if state not in self.TRANSITIONS:
				raise StudyError("durable study ledger contains an invalid lifecycle state")
			if state == "independently-verified" and not isinstance(item.get("completion"), dict):
				raise StudyError("verified completion lacks its required bound completion record")
			if state != "independently-verified" and item.get("completion") is not None:
				raise StudyError("unverified lifecycle state cannot contain a completion record")
			if not isinstance(item.get("attempts"), list):
				raise StudyError("experiment attempt history is malformed")

	def _persist(self):
		_write_atomic(self.path, self.data)

	def experiment(self, fixture_id, variant_id):
		matches = [item for item in self.data["experiments"]
			if (item["fixtureId"], item["variantId"]) == (fixture_id, variant_id)]
		if len(matches) != 1:
			raise StudyError("experiment is absent or duplicated in the durable inventory")
		return matches[0]

	def begin(self, fixture_id, variant_id, attempt_path, resume=False):
		item = self.experiment(fixture_id, variant_id)
		state = item["state"]
		if state == "interrupted" and not resume:
			raise StudyError("interrupted evidence requires the explicit resume procedure")
		if "in-progress" not in self.TRANSITIONS[state]:
			raise StudyError(f"cannot start an experiment from lifecycle state {state}")
		item["state"] = "in-progress"
		item["attempts"].append({
			"attemptId": uuid.uuid4().hex,
			"path": str(Path(attempt_path).resolve()),
			"state": "in-progress",
			"resumed": bool(resume),
			"startedUtc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
		})
		self._persist()
		return item["attempts"][-1]

	def transition(self, fixture_id, variant_id, new_state, details=None):
		item = self.experiment(fixture_id, variant_id)
		old_state = item["state"]
		if new_state not in self.TRANSITIONS[old_state]:
			raise StudyError(f"invalid lifecycle transition {old_state} -> {new_state}")
		if new_state == "independently-verified":
			raise StudyError("verified completion can only be published with a validated artifact/report binding")
		item["state"] = new_state
		if item["attempts"]:
			item["attempts"][-1]["state"] = new_state
			if details:
				item["attempts"][-1].setdefault("details", {}).update(details)
			item["attempts"][-1]["finishedUtc"] = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())
		self._persist()

	def record_generated(self, fixture_id, variant_id, artifact_state, artifact_root):
		item = self.experiment(fixture_id, variant_id)
		if item["state"] != "in-progress":
			raise StudyError("generated state requires an in-progress attempt and a verified generated artifact")
		artifact_state = artifacts.verify_artifact_bindings(artifact_root, artifact_state.get("manifestIdentity"))
		if artifact_state.get("verificationState") != "generated":
			raise StudyError("generated state requires an in-progress attempt and a verified generated artifact")
		if artifact_state.get("manifestIdentity") is None or artifact_state.get("bundleContentSha256") is None:
			raise StudyError("generated artifact is missing manifest/content identity bindings")
		self.transition(fixture_id, variant_id, "generated", {
			"manifestIdentity": artifact_state["manifestIdentity"],
			"bundleContentSha256": artifact_state["bundleContentSha256"],
		})

	def update_attempt_details(self, fixture_id, variant_id, **details):
		item = self.experiment(fixture_id, variant_id)
		if not item["attempts"] or item["state"] not in ("in-progress", "generated"):
			raise StudyError("attempt details require an active or generated experiment")
		item["attempts"][-1].setdefault("details", {}).update(details)
		self._persist()

	def publish_completion(self, fixture_id, variant_id, artifact_state, artifact_root):
		item = self.experiment(fixture_id, variant_id)
		if item["state"] not in ("generated", "in-progress"):
			raise StudyError("completion publication requires generated evidence or a running recovery verification")
		artifact_state = artifacts.verify_artifact_bindings(
			artifact_root, artifact_state.get("manifestIdentity"))
		if artifact_state.get("verificationState") != "independently-verified":
			raise StudyError("study completion requires an independently verified artifact state")
		completion = _completion_from_verified_artifact(item, artifact_state, artifact_root=artifact_root)
		if item["completion"] is not None and item["completion"] != completion:
			raise StudyError("conflicting completion record already exists; historical evidence is preserved")
		item["completion"] = completion
		item["state"] = "independently-verified"
		if item["attempts"]:
			item["attempts"][-1]["state"] = "independently-verified"
			item["attempts"][-1]["finishedUtc"] = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())
		self._persist()
		return completion

	def verify_completed(self, artifact_root, full_transport=False, preverified_artifacts=None):
		verify_artifact = artifacts.verify_artifact if full_transport else artifacts.verify_artifact_bindings
		preverified_artifacts = preverified_artifacts or {}
		for item in self.data["experiments"]:
			if item["state"] != "independently-verified":
				continue
			completion = item["completion"]
			state = preverified_artifacts.get(_entry_key(item))
			if state is None:
				state = verify_artifact(artifact_root, completion["manifestIdentity"])
			observed = _completion_from_verified_artifact(item, state, artifact_root=artifact_root)
			if observed != completion:
				raise StudyError(f"{item['fixtureId']}/{item['variantId']} completion evidence conflicts with its artifact/report")
		return sum(item["state"] == "independently-verified" for item in self.data["experiments"])

	def seed_cp1_completions(self, verified_pilots, artifact_root):
		"""Bind accepted CP1 outcomes into a new ledger without rerunning them."""
		for key, artifact_state in verified_pilots.items():
			item = self.experiment(*key)
			if item["state"] == "independently-verified":
				completion = _completion_from_verified_artifact(item, artifact_state,
					expected_manifest=CP1_COMPLETED[key]["manifest"], artifact_root=artifact_root)
				if item["completion"] != completion:
					raise StudyError("existing CP1 completion record conflicts with its verified artifact/report")
				continue
			if item["state"] != "pending" or item["completion"] is not None:
				raise StudyError("CP1 artifact conflicts with a non-pending completion inventory entry")
			item["completion"] = _completion_from_verified_artifact(item, artifact_state,
				expected_manifest=CP1_COMPLETED[key]["manifest"], artifact_root=artifact_root)
			item["state"] = "independently-verified"
		self._persist()

	def mark_interrupted_attempts(self):
		changed = False
		for item in self.data["experiments"]:
			if item["state"] == "in-progress":
				item["state"] = "interrupted"
				if item["attempts"]:
					item["attempts"][-1]["state"] = "interrupted"
					item["attempts"][-1]["interruptedUtc"] = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())
				changed = True
		if changed:
			self._persist()

	def first_incomplete(self):
		return next((item for item in self.data["experiments"]
			if item["state"] != "independently-verified"), None)


def recognize_cp1_pilots(inventory, artifact_root, repository_root=None):
	"""Verify existing CP1 reports/bundles; never execute or regenerate their numerics."""
	repository_root = Path(repository_root or artifacts.REPOSITORY_ROOT).resolve()
	by_key = {_entry_key(entry): entry for entry in inventory["experiments"]}
	completed = {}
	for key, binding in CP1_COMPLETED.items():
		entry = by_key[key]
		state = artifacts.verify_artifact(artifact_root, binding["manifest"])
		if state.get("verificationState") != "independently-verified":
			raise StudyError(f"{key[0]}/{key[1]} CP1 artifact is not independently verified")
		for relative_path in (binding["report"], binding["revalidation"]):
			report = _read_json(repository_root.joinpath(*Path(relative_path).parts), "historical CP1 report")
			if (report.get("fixtureId"), report.get("variantId")) != key:
				raise StudyError("CP1 historical report fixture/variant association differs")
			if (report.get("sourceCsvSha256") != entry["sourceCsvSha256"]
					or report.get("specificationIdentity") != entry["specificationIdentity"]
					or report.get("preflightIdentity") != entry["preflightIdentity"]
					or report.get("experimentManifestIdentity") != binding["manifest"]
					or report.get("cf1ScientificVerificationPassed") is not True):
				raise StudyError("CP1 historical report does not bind to accepted frozen inputs and successful verification")
		completed[key] = state
	return completed


def verify_study(source_directory, preflight_directory, artifact_root, ledger_path):
	"""Verify a fully completed ledger and every bundle without executing experiments."""
	with StudyWriterLock(ledger_path):
		inventory = build_inventory(source_directory, preflight_directory)
		cp1 = recognize_cp1_pilots(inventory, artifact_root, artifacts.REPOSITORY_ROOT.resolve())
		ledger_path = Path(ledger_path).expanduser().resolve()
		if not ledger_path.is_file():
			raise StudyError("study verification requires an existing durable completion ledger")
		ledger = StudyLedger(ledger_path, inventory)
		verified_count = ledger.verify_completed(artifact_root, full_transport=True,
			preverified_artifacts=cp1)
		for key, artifact_state in cp1.items():
			item = ledger.experiment(*key)
			completion = _completion_from_verified_artifact(item, artifact_state,
				expected_manifest=CP1_COMPLETED[key]["manifest"], artifact_root=artifact_root)
			if item["state"] != "independently-verified" or item["completion"] != completion:
				raise StudyError(f"{key[0]}/{key[1]} CP1 completion is absent or conflicts with its verified artifact")
		if verified_count != len(inventory["experiments"]) or ledger.first_incomplete() is not None:
			raise StudyError("study verification found missing or incomplete experiment completion records")
		structural = {
			"experiments": len(inventory["experiments"]),
			"scheduledOrigins": sum(item["candidateCount"] for item in inventory["experiments"]),
			"configurationSlots": sum(item["configurationSlots"] for item in inventory["experiments"]),
			"eligibleConfigurations": sum(item["eligibleConfigurationCount"] for item in inventory["experiments"]),
			"aggregateRecords": sum(item["aggregateCount"] for item in inventory["experiments"]),
			"aggregateOriginAssociations": sum(item["aggregateOriginAssociationCount"]
				for item in inventory["experiments"]),
		}
		if structural != EXPECTED_COMPLETE:
			raise StudyError(f"verified complete inventory differs from the accepted structural totals: {structural}")
		observed_outcomes = {
			name: sum(item["completion"]["observedOutcome"][name] for item in ledger.data["experiments"])
			for name in ("attemptedConfigurationCount", "successfulConfigurationCount", "failedConfigurationCount")
		}
		return {
			"complete": True,
			"verifiedExperiments": verified_count,
			"structuralInventory": structural,
			"observedConfigurationOutcomes": observed_outcomes,
			"ledgerSha256": _digest_bytes(ledger_path.read_bytes()),
		}


def _gate_a_tooling_paths(repository_root):
	paths = {path.relative_to(repository_root).as_posix()
		for path in (repository_root / "Aetherion" / "scripts").glob("a2_1_2_2a_*.py")}
	paths.add("scripts/Verify-TensorSpaceT5.ps1")
	validation_project = repository_root / "Aetherion" / "tools" / "Aetherion.ScientificValidation"
	paths.update(path.relative_to(repository_root).as_posix()
		for pattern in ("*.cs", "*.csproj") for path in validation_project.glob(pattern))
	paths.add(".gitattributes")
	return sorted(paths)


def _managed_assembly_name(assembly_path):
	if os.name != "nt":
		raise StudyError("Gate A managed assembly identity verification requires Windows PowerShell")
	quoted_path = str(assembly_path).replace("'", "''")
	result = subprocess.run(["powershell", "-NoProfile", "-NonInteractive", "-Command",
		f"[System.Reflection.AssemblyName]::GetAssemblyName('{quoted_path}').Name"],
		check=False, capture_output=True, text=True)
	if result.returncode:
		raise StudyError("cannot read the built scientific-validation assembly identity")
	return result.stdout.strip()


def _validate_implementation_provenance(implementation, repository_root, expected_paths=None):
	if not isinstance(implementation, dict):
		raise StudyError("Gate A report lacks tested implementation provenance")
	tested_revision = implementation.get("testedSourceRevision")
	if not isinstance(tested_revision, str) or re.fullmatch(r"[0-9a-f]{40,64}", tested_revision) is None:
		raise StudyError("Gate A tested source revision is malformed")
	tooling_digests = implementation.get("toolingSha256")
	paths = expected_paths if expected_paths is not None else _gate_a_tooling_paths(repository_root)
	if not isinstance(tooling_digests, dict) or set(tooling_digests) != set(paths):
		raise StudyError("Gate A tooling inventory differs from the tested implementation")
	def git_output(*arguments):
		result = subprocess.run(["git", "-C", str(repository_root), *arguments],
			check=False, capture_output=True, text=True)
		if result.returncode:
			raise StudyError(f"cannot verify Gate A implementation revision with git {arguments[0]}")
		return result.stdout.strip()
	for relative in paths:
		path = repository_root.joinpath(*Path(relative).parts)
		try:
			committed = subprocess.check_output(["git", "-C", str(repository_root), "cat-file", "blob",
				f"{tested_revision}:{relative}"])
		except subprocess.CalledProcessError as error:
			raise StudyError(f"Gate A tested tooling file is missing at its source revision: {relative}") from error
		if not path.is_file() or _digest_bytes(committed) != tooling_digests[relative]:
			raise StudyError(f"Gate A tested tooling digest differs: {relative}")

	build = implementation.get("releaseBuild")
	if (not isinstance(build, dict) or build.get("passed") is not True
			or build.get("configuration") != "Release"
			or build.get("warnings") != 0 or build.get("errors") != 0
			or build.get("sourceRevision") != tested_revision):
		raise StudyError("Gate A Release build evidence is missing, stale, or unsuccessful")
	assembly = implementation.get("scientificValidationAssembly")
	assembly_relative = "Aetherion/tools/Aetherion.ScientificValidation/bin/Release/net10.0/Aetherion.ScientificValidation.dll"
	if (not isinstance(assembly, dict) or assembly.get("path") != assembly_relative
			or assembly.get("identity") != "Aetherion.ScientificValidation"):
		raise StudyError("Gate A scientific-validation assembly identity or path differs")
	assembly_path = repository_root.joinpath(*Path(assembly_relative).parts)
	if (not assembly_path.is_file()
			or _digest_bytes(assembly_path.read_bytes()) != assembly.get("sha256")):
		raise StudyError("Gate A scientific-validation assembly is missing, stale, or has a different digest")
	if _managed_assembly_name(assembly_path) != assembly["identity"]:
		raise StudyError("Gate A scientific-validation assembly metadata differs from its recorded identity")
	tensor = implementation.get("tensorSpaceT5Verification")
	if (not isinstance(tensor, dict) or tensor.get("passed") is not True
			or tensor.get("verifierPath") != "scripts/Verify-TensorSpaceT5.ps1"):
		raise StudyError("Gate A TensorSpace T5 verification provenance is missing or unsuccessful")
	tensor_path = Path(tensor.get("evidencePath", ""))
	if (not tensor_path.is_absolute() or not tensor_path.is_file()
			or _digest_bytes(tensor_path.read_bytes()) != tensor.get("evidenceSha256")):
		raise StudyError("Gate A TensorSpace T5 evidence is missing or has a different digest")

	current_revision = git_output("rev-parse", "HEAD")
	ancestor = subprocess.run(["git", "-C", str(repository_root), "merge-base", "--is-ancestor",
		tested_revision, current_revision], check=False, capture_output=True, text=True)
	if ancestor.returncode:
		raise StudyError("Gate A tested source revision is not an ancestor of the current revision")
	post_test_changes = git_output("diff", "--name-only", tested_revision + ".." + current_revision).splitlines()
	if any(not (path.startswith("Aetherion/docs/") or path.startswith("docs/")
			or path == "Aetherion/migration-log.md")
			for path in post_test_changes):
		raise StudyError("non-documentation source changes exist after the tested Gate A revision")
	if git_output("status", "--porcelain"):
		raise StudyError("Gate A implementation verification requires a clean working tree")
	return tested_revision


def _validate_gate_a_report(path):
	path = Path(path).resolve()
	try:
		path.relative_to(artifacts.REPOSITORY_ROOT.resolve())
	except ValueError as error:
		raise StudyError("Gate A report must be committed inside the repository") from error
	report = _read_json(path, "Gate A verification report")
	if (report.get("schema") != "aetherion.a2.long-history-cp2-gate-a-r1.v1"
			or report.get("schemaVersion") != 1 or report.get("passed") is not True
			or report.get("startingCommit") != "5ac3d3c4a9782aa350ac8cf377c7bb7c7dba4a47"
			or report.get("remainingNumericalExperimentsStarted") is not False):
		raise StudyError("Gate A report is missing, unsuccessful, or not bound to the accepted baseline")
	tested_revision = _validate_implementation_provenance(
		report.get("implementationProvenance"), artifacts.REPOSITORY_ROOT.resolve())
	return {"path": path.relative_to(artifacts.REPOSITORY_ROOT).as_posix(),
		"sha256": _digest_bytes(path.read_bytes()), "testedSourceRevision": tested_revision}


def _run(command, cwd):
	result = subprocess.run(command, cwd=cwd, check=False, text=True, capture_output=True)
	if result.stdout:
		print(result.stdout, end="")
	if result.stderr:
		print(result.stderr, file=sys.stderr, end="")
	if result.returncode:
		raise subprocess.CalledProcessError(result.returncode, command, result.stdout, result.stderr)
	return result


def _repository_report_path(report_directory, entry, attempt_id):
	root = Path(report_directory).resolve()
	try:
		root.relative_to(artifacts.REPOSITORY_ROOT.resolve())
	except ValueError as error:
		raise StudyError("independent reports must be retained inside the repository") from error
	return root / f"{entry['fixtureId']}_{entry['variantId']}_{attempt_id}.v1.json"


def _verify_and_complete(ledger, entry, attempt, artifact_root, source_directory,
		preflight_directory, report_directory, repository_root):
	fixture_id, variant_id = entry["fixtureId"], entry["variantId"]
	details = attempt.get("details", {})
	identity = details.get("manifestIdentity")
	production_report = Path(details.get("productionRunReportPath", ""))
	if not identity or not production_report.is_file():
		raise StudyError("generated artifact recovery lacks a bound manifest or production-run report")
	artifact_state = artifacts.verify_artifact_bindings(artifact_root, identity)
	if artifact_state.get("verificationState") == "independently-verified":
		try:
			ledger.publish_completion(fixture_id, variant_id, artifact_state, artifact_root)
		except (StudyError, artifacts.ArtifactError, OSError, KeyError, TypeError) as error:
			if ledger.experiment(fixture_id, variant_id)["state"] in ("generated", "in-progress"):
				ledger.transition(fixture_id, variant_id, "failed", {
					"failureCode": "cp2.verified-artifact-completion-reconciliation-failed",
					"failure": str(error),
				})
			raise
		return artifact_state
	if artifact_state.get("verificationState") != "generated":
		raise StudyError("resume refuses an artifact with failed or conflicting verification state")
	bundle = Path(artifact_root).resolve() / artifact_state["bundleRelativePath"]
	report_path = _repository_report_path(report_directory, entry, attempt["attemptId"])
	if report_path.exists():
		report_path = _repository_report_path(report_directory, entry,
			attempt["attemptId"] + "-resume-" + uuid.uuid4().hex)
	relative_report_path = report_path.relative_to(repository_root).as_posix()
	try:
		_run([sys.executable, "-B", "Aetherion/scripts/a2_1_2_2a_3_2_pilot_reference.py",
			"verify-experiment", str(source_directory), str(preflight_directory), str(bundle),
			str(production_report), "--report", str(report_path)], repository_root)
	except subprocess.CalledProcessError:
		ledger.transition(fixture_id, variant_id, "failed", {
			"failureCode": "cp2.independent-scientific-verification-failed",
			"productionRunReportPath": str(production_report),
		})
		artifacts.record_verification_state(artifact_root, identity, "failed-verification",
			failure_code="cp2.independent-scientific-verification-failed")
		raise
	report_reference = {"path": relative_report_path,
		"sha256": _digest_bytes(report_path.read_bytes())}
	try:
		_completion_from_verified_artifact(ledger.experiment(fixture_id, variant_id), artifact_state,
			artifact_root, report_reference=report_reference)
	except (StudyError, artifacts.ArtifactError, OSError, KeyError, TypeError) as error:
		artifacts.record_verification_state(artifact_root, identity, "failed-verification",
			failure_code="cp2.completion-reconciliation-failed", transport_verified=True)
		ledger.transition(fixture_id, variant_id, "failed", {
			"failureCode": "cp2.completion-reconciliation-failed",
			"failure": str(error),
			"independentReportPath": relative_report_path,
		})
		raise
	artifacts.record_verification_state(artifact_root, identity, "independently-verified",
		report_path=relative_report_path, transport_verified=True)
	verified_state = artifacts.verify_artifact_bindings(artifact_root, identity)
	ledger.publish_completion(fixture_id, variant_id, verified_state, artifact_root)
	return verified_state


def _process_experiment(ledger, entry, artifact_root, source_directory,
		preflight_directory, report_directory, repository_root, resume=False):
	fixture_id, variant_id = entry["fixtureId"], entry["variantId"]
	item = ledger.experiment(fixture_id, variant_id)
	if item["state"] == "generated":
		attempt = item["attempts"][-1]
		return _verify_and_complete(ledger, entry, attempt, artifact_root,
			source_directory, preflight_directory, report_directory, repository_root)
	if item["state"] == "independently-verified":
		return None
	if item["state"] == "failed":
		raise StudyError(f"{fixture_id}/{variant_id} has a failed historical attempt; architectural disposition is required")
	previous_attempt = item["attempts"][-1] if item["attempts"] else None
	if item["state"] == "interrupted" and resume and previous_attempt:
		previous_root = Path(previous_attempt["path"])
		production_report = previous_root / "production" / "production-run.v1.json"
		if production_report.is_file():
			production = _read_json(production_report, "interrupted production-run evidence")
			if (production.get("fixtureId"), production.get("variantId"),
					production.get("sourceCsvSha256"), production.get("specificationIdentity"),
					production.get("preflightIdentity")) != (
					fixture_id, variant_id, entry["sourceCsvSha256"],
					entry["specificationIdentity"], entry["preflightIdentity"]):
				raise StudyError("interrupted production evidence conflicts with frozen source/specification/preflight bindings")
			parts = previous_root / "production" / "parts"
			if parts.is_dir() and any(parts.iterdir()):
				candidate = Path(artifact_root).resolve() / "staging" / ("resume-" + previous_attempt["attemptId"])
				if candidate.exists():
					segmented.verify_bundle(candidate)
				else:
					candidate.parent.mkdir(parents=True, exist_ok=True)
					_run([sys.executable, "-B", "Aetherion/scripts/a2_1_2_2a_3_2_segmented_evidence.py",
						"create-parts", str(parts), str(candidate)], repository_root)
				segmented.verify_bundle(candidate)
				published = artifacts.publish_bundle(candidate, artifact_root)
				ledger.begin(fixture_id, variant_id, previous_root, resume=True)
				try:
					ledger.update_attempt_details(fixture_id, variant_id,
						productionRunReportPath=str(production_report),
						manifestIdentity=published["manifestIdentity"])
					artifact_state = artifacts.verify_artifact_bindings(
						artifact_root, published["manifestIdentity"])
					if artifact_state.get("verificationState") == "generated":
						ledger.record_generated(fixture_id, variant_id, artifact_state, artifact_root)
					elif artifact_state.get("verificationState") != "independently-verified":
						raise StudyError("resume refuses an artifact with failed or conflicting verification state")
					attempt = ledger.experiment(fixture_id, variant_id)["attempts"][-1]
					return _verify_and_complete(ledger, entry, attempt, artifact_root,
						source_directory, preflight_directory, report_directory, repository_root)
				except KeyboardInterrupt:
					if ledger.experiment(fixture_id, variant_id)["state"] in ("in-progress", "generated"):
						ledger.transition(fixture_id, variant_id, "interrupted", {
							"attemptDirectoryPreserved": str(previous_root),
						})
					raise
				except (subprocess.CalledProcessError, StudyError, artifacts.ArtifactError,
					OSError, ValueError) as error:
					state = ledger.experiment(fixture_id, variant_id)["state"]
					if state in ("in-progress", "generated"):
						ledger.transition(fixture_id, variant_id, "failed", {
							"failureType": type(error).__name__,
							"failure": str(error),
							"attemptDirectoryPreserved": str(previous_root),
						})
					raise
		# Preserve an incomplete prior attempt and use a distinct directory for recovery.
	attempt_id = uuid.uuid4().hex
	attempt_path = Path(artifact_root).resolve() / "study" / "attempts" / f"{fixture_id}-{variant_id}-{attempt_id}"
	attempt = ledger.begin(fixture_id, variant_id, attempt_path, resume=resume)
	attempt_path.mkdir(parents=True, exist_ok=False)
	work_root = attempt_path / "work"
	production_root = attempt_path / "production"
	try:
		command = ["dotnet", "run", "--project", "Aetherion/tools/Aetherion.ScientificValidation/Aetherion.ScientificValidation.csproj",
			"-c", "Release", "--no-build", "--no-restore", "--", "long-history-experiment",
			str(source_directory), str(work_root), str(production_root), fixture_id, variant_id]
		_run(command, repository_root)
		production_report = production_root / "production-run.v1.json"
		production = _read_json(production_report, "CP2 production-run report")
		if (production.get("fixtureId"), production.get("variantId"),
				production.get("sourceCsvSha256"), production.get("specificationIdentity"),
				production.get("preflightIdentity")) != (
				fixture_id, variant_id, entry["sourceCsvSha256"],
				entry["specificationIdentity"], entry["preflightIdentity"]):
			raise StudyError("fresh production output conflicts with frozen source/specification/preflight bindings")
		ledger.update_attempt_details(fixture_id, variant_id,
			productionRunReportPath=str(production_report))
		candidate = Path(artifact_root).resolve() / "staging" / ("cp2-" + attempt_id)
		candidate.parent.mkdir(parents=True, exist_ok=True)
		_run([sys.executable, "-B", "Aetherion/scripts/a2_1_2_2a_3_2_segmented_evidence.py",
			"create-parts", str(production_root / "parts"), str(candidate)], repository_root)
		segmented.verify_bundle(candidate)
		published = artifacts.publish_bundle(candidate, artifact_root)
		ledger.update_attempt_details(fixture_id, variant_id,
			manifestIdentity=published["manifestIdentity"],
			bundleContentSha256=published["bundleContentSha256"])
		artifact_state = artifacts.verify_artifact_bindings(artifact_root, published["manifestIdentity"])
		ledger.record_generated(fixture_id, variant_id, artifact_state, artifact_root)
		attempt = ledger.experiment(fixture_id, variant_id)["attempts"][-1]
		return _verify_and_complete(ledger, entry, attempt, artifact_root,
			source_directory, preflight_directory, report_directory, repository_root)
	except KeyboardInterrupt:
		if ledger.experiment(fixture_id, variant_id)["state"] in ("in-progress", "generated"):
			ledger.transition(fixture_id, variant_id, "interrupted", {
				"attemptDirectoryPreserved": str(attempt_path),
			})
		raise
	except (subprocess.CalledProcessError, StudyError, OSError, ValueError) as error:
		state = ledger.experiment(fixture_id, variant_id)["state"]
		if state in ("in-progress", "generated"):
			ledger.transition(fixture_id, variant_id, "failed", {
				"failureType": type(error).__name__,
				"failure": str(error),
				"attemptDirectoryPreserved": str(attempt_path),
			})
		raise


def _run_study_locked(source_directory, preflight_directory, artifact_root, ledger_path,
		gate_a_report, report_directory, stop_after_experiment=None, resume=False):
	repository_root = Path(artifacts.REPOSITORY_ROOT).resolve()
	gate_a_binding = _validate_gate_a_report(gate_a_report)
	inventory = build_inventory(source_directory, preflight_directory)
	cp1 = recognize_cp1_pilots(inventory, artifact_root, repository_root)
	ledger = StudyLedger(ledger_path, inventory)
	ledger.seed_cp1_completions(cp1, artifact_root)
	verified_before = ledger.verify_completed(artifact_root)
	ledger.mark_interrupted_attempts()
	first = ledger.first_incomplete()
	if first is None:
		return {"verified": verified_before, "remaining": 0, "complete": True}
	free_before = shutil.disk_usage(Path(artifact_root).resolve()).free
	scale = EXPECTED_REMAINING["experiments"] / len(CP1_COMPLETED)
	planning_estimate = {
		"compressedEvidenceBytes": int(CP1_MEASURED_BYTES["compressedEvidence"] * scale),
		"temporaryStagingCompressedBytes": int(CP1_MEASURED_BYTES["compressedEvidence"] * scale),
		"expandedEvidenceBytes": int(CP1_MEASURED_BYTES["expandedEvidence"] * scale),
		"productionPartsBytes": int(CP1_MEASURED_BYTES["productionParts"] * scale),
	}
	planning_estimate["combinedRetainedBytes"] = (
		planning_estimate["compressedEvidenceBytes"] + planning_estimate["productionPartsBytes"])
	planning_estimate["estimatedPeakWithTemporaryStagingBytes"] = (
		planning_estimate["combinedRetainedBytes"] + planning_estimate["temporaryStagingCompressedBytes"])
	existing_artifacts = _regular_tree_bytes(Path(artifact_root).resolve())
	print(f"Gate B disk preflight: freeBytes={free_before}; existingArtifactRootBytes={existing_artifacts}; "
		f"CP1 measured={json.dumps(CP1_MEASURED_BYTES, sort_keys=True)}; "
		f"remainingPlanningEstimate={json.dumps(planning_estimate, sort_keys=True)}; "
		"filesystem overhead and retained work-store size are unmeasured; estimate is planning-only and not a proven minimum.")
	if free_before < planning_estimate["estimatedPeakWithTemporaryStagingBytes"]:
		raise StudyError("available disk space is below the measured-evidence planning estimate; Gate B did not start")
	remaining = [entry for entry in inventory["experiments"]
		if (entry["fixtureId"], entry["variantId"]) not in CP1_COMPLETED]
	processed = 0
	for entry in remaining:
		state = ledger.experiment(entry["fixtureId"], entry["variantId"])["state"]
		if state == "independently-verified":
			continue
		if state == "failed":
			raise StudyError(f"{entry['fixtureId']}/{entry['variantId']} has failed evidence; architectural disposition is required")
		_process_experiment(ledger, entry, artifact_root, source_directory,
			preflight_directory, report_directory, repository_root, resume=resume)
		processed += 1
		if stop_after_experiment is not None and processed >= stop_after_experiment:
			break
	verified_total = sum(item["state"] == "independently-verified" for item in ledger.data["experiments"])
	return {"verified": verified_total, "processedThisInvocation": processed,
		"nextIncomplete": None if ledger.first_incomplete() is None else
			f"{ledger.first_incomplete()['fixtureId']}/{ledger.first_incomplete()['variantId']}",
		"complete": ledger.first_incomplete() is None,
		"gateAReport": gate_a_binding,
		"freeBytesAfter": shutil.disk_usage(Path(artifact_root).resolve()).free}


def run_study(source_directory, preflight_directory, artifact_root, ledger_path,
		gate_a_report, report_directory, stop_after_experiment=None, resume=False):
	with StudyWriterLock(ledger_path):
		return _run_study_locked(source_directory, preflight_directory, artifact_root,
			ledger_path, gate_a_report, report_directory, stop_after_experiment, resume)


def main(argv=None):
	parser = argparse.ArgumentParser(description=__doc__)
	subparsers = parser.add_subparsers(dest="command", required=True)
	inventory_parser = subparsers.add_parser("inventory", help="verify frozen inputs and derive the 45-experiment inventory")
	inventory_parser.add_argument("source_directory", type=Path)
	inventory_parser.add_argument("preflight_directory", type=Path)
	inventory_parser.add_argument("--output", type=Path, required=True)
	verify_parser = subparsers.add_parser("verify", help="verify a complete study ledger and every artifact without executing")
	verify_parser.add_argument("source_directory", type=Path)
	verify_parser.add_argument("preflight_directory", type=Path)
	verify_parser.add_argument("artifact_root", type=Path)
	verify_parser.add_argument("ledger_path", type=Path)
	run_parser = subparsers.add_parser("run", help="start or explicitly resume Gate B sequential execution")
	run_parser.add_argument("source_directory", type=Path)
	run_parser.add_argument("preflight_directory", type=Path)
	run_parser.add_argument("artifact_root", type=Path)
	run_parser.add_argument("ledger_path", type=Path)
	run_parser.add_argument("gate_a_report", type=Path)
	run_parser.add_argument("report_directory", type=Path)
	run_parser.add_argument("--stop-after-experiment", type=int)
	run_parser.add_argument("--resume", action="store_true")
	args = parser.parse_args(argv)
	try:
		if args.command == "inventory":
			inventory = build_inventory(args.source_directory, args.preflight_directory)
			args.output.parent.mkdir(parents=True, exist_ok=True)
			_write_atomic(args.output, inventory)
			result = {"experiments": len(inventory["experiments"]),
				"remaining": inventory["remainingTotals"], "output": str(args.output)}
		elif args.command == "verify":
			result = verify_study(args.source_directory, args.preflight_directory,
				args.artifact_root, args.ledger_path)
		else:
			if args.stop_after_experiment is not None and args.stop_after_experiment < 1:
				raise StudyError("--stop-after-experiment must be a positive count")
			result = run_study(args.source_directory, args.preflight_directory,
				args.artifact_root, args.ledger_path, args.gate_a_report,
				args.report_directory, args.stop_after_experiment, args.resume)
		print(json.dumps(result, indent=2))
		return 0
	except (OSError, KeyError, TypeError, ValueError, source_oracle.FixtureVerificationError,
		subprocess.CalledProcessError) as error:
		print(f"CP2 study inventory verification failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())
