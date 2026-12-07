#!/usr/bin/env python3
"""Bounded recovery and lifecycle tests for CP2 study orchestration."""

import json
from pathlib import Path
import shutil
import sys
import tempfile
import unittest
from unittest.mock import patch

SCRIPT_DIR = Path(__file__).resolve().parent
sys.path.insert(0, str(SCRIPT_DIR))
import a2_1_2_2a_3_2_artifacts as artifacts
import a2_1_2_2a_3_2_study as study


class StudyOrchestrationTests(unittest.TestCase):
	def setUp(self):
		self.temporary = tempfile.TemporaryDirectory(prefix="a2-cp2-study-tests-")
		self.root = Path(self.temporary.name)
		self.repository = self.root / "repository"
		self.repository.mkdir()
		self.external = self.root / "external"
		self.external.mkdir()
		self.repository_patcher = patch.object(artifacts, "REPOSITORY_ROOT", self.repository)
		self.repository_patcher.start()
		self.inventory = self._inventory()
		self.ledger_path = self.external / "study-inventory.v1.json"
		self.ledger = study.StudyLedger(self.ledger_path, self.inventory)

	def tearDown(self):
		self.repository_patcher.stop()
		self.temporary.cleanup()

	@staticmethod
	def _inventory():
		entries = []
		for fixture in range(1, 16):
			for variant in study.VARIANTS:
				entries.append({
					"fixtureId": f"L{fixture:02d}",
					"variantId": variant,
					"sourceCsvSha256": f"{fixture:02x}" * 32,
					"importId": f"import-{fixture}-{variant}",
					"datasetFingerprint": f"fingerprint-{fixture}-{variant}",
					"specificationIdentity": f"specification-{fixture}-{variant}",
					"preflightIdentity": f"preflight-{fixture}-{variant}",
					"observationCount": 512,
					"candidateCount": 23,
					"configurationSlots": 368,
					"eligibleConfigurationCount": 271,
					"aggregateCount": 1872,
					"aggregateOriginAssociationCount": 43056,
				})
		return {
			"schema": "aetherion.a2.long-history-cp2-experiment-inventory.v1",
			"schemaVersion": 1,
			"sourceManifestSha256": "a" * 64,
			"frozenManifestSha256": "b" * 64,
			"preflightValidationReportSha256": "c" * 64,
			"experiments": entries,
		}

	@staticmethod
	def _completion(identity="aetherion.a2.segmented-manifest.v1:" + "1" * 64):
		return {"manifestIdentity": identity, "fixtureId": "L01", "variantId": "baseline"}

	def test_interrupted_execution_requires_explicit_resume_and_preserves_history(self):
		first = self.ledger.begin("L01", "baseline", self.external / "attempt-1")
		self.ledger.transition("L01", "baseline", "interrupted", {"reason": "process-stop"})
		with self.assertRaisesRegex(study.StudyError, "explicit resume"):
			self.ledger.begin("L01", "baseline", self.external / "attempt-2")
		second = self.ledger.begin("L01", "baseline", self.external / "attempt-2", resume=True)
		item = self.ledger.experiment("L01", "baseline")
		self.assertEqual(2, len(item["attempts"]))
		self.assertEqual(first["attemptId"], item["attempts"][0]["attemptId"])
		self.assertTrue(item["attempts"][1]["resumed"])
		self.assertNotEqual(first["attemptId"], second["attemptId"])

	def test_interrupted_export_keeps_attempt_directory_and_does_not_claim_generated(self):
		attempt_path = self.external / "parts-partial"
		attempt_path.mkdir()
		(attempt_path / "origin-00.part").write_bytes(b"partial")
		self.ledger.begin("L01", "baseline", attempt_path)
		self.ledger.transition("L01", "baseline", "interrupted", {"phase": "direct-export"})
		self.assertTrue((attempt_path / "origin-00.part").exists())
		self.assertEqual("interrupted", self.ledger.experiment("L01", "baseline")["state"])

	def test_generated_bundle_cannot_be_published_as_scientifically_verified(self):
		self.ledger.begin("L01", "baseline", self.external / "attempt")
		generated = {"verificationState": "generated", "manifestIdentity": "manifest", "bundleContentSha256": "d" * 64}
		with patch.object(artifacts, "verify_artifact_bindings", return_value=generated):
			self.ledger.record_generated("L01", "baseline", generated, self.external)
		with self.assertRaisesRegex(study.StudyError, "cannot be recognized as complete"):
			self.ledger.publish_completion("L01", "baseline", generated, self.external)
		self.assertEqual("generated", self.ledger.experiment("L01", "baseline")["state"])

	def test_interrupted_completion_publication_leaves_durable_generated_state(self):
		self.ledger.begin("L01", "baseline", self.external / "attempt")
		generated = {"verificationState": "generated", "manifestIdentity": "manifest", "bundleContentSha256": "d" * 64}
		with patch.object(artifacts, "verify_artifact_bindings", return_value=generated):
			self.ledger.record_generated("L01", "baseline", generated, self.external)
		verified = {"verificationState": "independently-verified", "manifestIdentity": "manifest",
			"bundleContentSha256": "e" * 64, "bundleInventory": [], "verificationReport": {"path": "r", "sha256": "f" * 64}}
		with patch.object(study, "_completion_from_verified_artifact", return_value=self._completion()), \
				patch.object(study, "_write_atomic", side_effect=OSError("publication interrupted")):
			with self.assertRaisesRegex(OSError, "publication interrupted"):
				self.ledger.publish_completion("L01", "baseline", verified, self.external)
		reloaded = study.StudyLedger(self.ledger_path, self.inventory)
		self.assertEqual("generated", reloaded.experiment("L01", "baseline")["state"])
		self.assertIsNone(reloaded.experiment("L01", "baseline")["completion"])

	def test_incorrect_scientific_identity_is_not_accepted_by_completion_binding(self):
		entry = self.inventory["experiments"][0]
		state = {"verificationState": "independently-verified", "manifestIdentity": "manifest",
			"bundleRelativePath": "bundles/test", "bundleContentSha256": "e" * 64,
			"bundleInventory": [], "verificationReport": {"path": "r", "sha256": "f" * 64}}
		manifest = {"identities": {"executionPolicy": "policy", "numericalResult": "expected",
			"resultContent": "content", "aggregate": "aggregate"}}
		with patch.object(study, "_read_json", return_value={
			"fixtureId": entry["fixtureId"], "variantId": entry["variantId"],
			"sourceCsvSha256": entry["sourceCsvSha256"], "specificationIdentity": entry["specificationIdentity"],
			"preflightIdentity": entry["preflightIdentity"], "experimentManifestIdentity": "manifest",
			"executionPolicyIdentity": "policy", "numericalResultIdentity": "wrong",
			"resultContentIdentity": "content", "aggregateEvidenceIdentity": "aggregate"}), \
			patch.object(study.artifacts, "_load_bundle_manifest_and_common", return_value=(manifest, {})), \
			patch.object(study.artifacts, "_validate_independent_report", return_value=state["verificationReport"]), \
			patch.object(study.Path, "read_bytes", return_value=b"report"):
			state["verificationReport"]["sha256"] = study._digest_bytes(b"report")
			with self.assertRaisesRegex(study.StudyError, "binding conflicts"):
				study._completion_from_verified_artifact(entry, state, self.external)

	def test_incorrect_fixture_or_variant_association_is_rejected(self):
		entry = self.inventory["experiments"][0]
		state = {"verificationState": "independently-verified", "manifestIdentity": "manifest",
			"bundleRelativePath": "bundles/test", "bundleContentSha256": "e" * 64, "bundleInventory": [],
			"verificationReport": {"path": "reports/report.json", "sha256": "f" * 64}}
		report = {"fixtureId": "L02", "variantId": "compressed-d180"}
		with patch.object(study, "_read_json", return_value=report), \
				patch.object(study.Path, "read_bytes", return_value=b"report"), \
				patch.object(study.artifacts, "_load_bundle_manifest_and_common", return_value=({}, {})), \
				patch.object(study.artifacts, "_validate_independent_report", return_value=state["verificationReport"]):
			state["verificationReport"]["sha256"] = study._digest_bytes(b"report")
			with self.assertRaisesRegex(study.StudyError, "binding conflicts"):
				study._completion_from_verified_artifact(entry, state, self.external)

	def test_missing_or_modified_report_is_rejected_before_completion(self):
		entry = self.inventory["experiments"][0]
		report_path = self.repository / "report.json"
		state = {"verificationState": "independently-verified", "manifestIdentity": "manifest",
			"bundleRelativePath": "bundles/test", "bundleContentSha256": "e" * 64, "bundleInventory": [],
			"verificationReport": {"path": "report.json", "sha256": "f" * 64}}
		with self.assertRaises(study.StudyError):
			study._completion_from_verified_artifact(entry, state, self.external)
		report_path.write_text("{}", encoding="utf-8")
		with patch.object(artifacts, "REPOSITORY_ROOT", self.repository):
			observed = study._completion_from_verified_artifact
			with self.assertRaisesRegex(study.StudyError, "digest"):
				observed(entry, state, self.external)

	def test_ledger_rejects_duplicate_experiment_completion_records(self):
		data = json.loads(self.ledger_path.read_text(encoding="utf-8"))
		data["experiments"].append(dict(data["experiments"][0]))
		self.ledger_path.write_text(json.dumps(data), encoding="utf-8")
		with self.assertRaisesRegex(study.StudyError, "exactly 45"):
			study.StudyLedger(self.ledger_path, self.inventory)

	def test_conflicting_completion_cannot_replace_historical_record(self):
		self.ledger.begin("L01", "baseline", self.external / "attempt")
		verified = {"verificationState": "independently-verified", "manifestIdentity": "manifest",
			"bundleContentSha256": "e" * 64, "bundleInventory": [], "verificationReport": {"path": "r", "sha256": "f" * 64}}
		with patch.object(study, "_completion_from_verified_artifact", return_value=self._completion()):
			self.ledger.publish_completion("L01", "baseline", verified, self.external)
			with self.assertRaisesRegex(study.StudyError, "completion publication"):
				self.ledger.publish_completion("L01", "baseline", verified, self.external)
		self.assertEqual("independently-verified", self.ledger.experiment("L01", "baseline")["state"])

	def test_resume_starts_at_first_incomplete_after_multiple_verified_experiments(self):
		verified = {"verificationState": "independently-verified", "manifestIdentity": "manifest",
			"bundleContentSha256": "e" * 64, "bundleInventory": [], "verificationReport": {"path": "r", "sha256": "f" * 64}}
		with patch.object(study, "_completion_from_verified_artifact", return_value=self._completion()):
			for fixture in ("L01", "L02", "L03"):
				self.ledger.begin(fixture, "baseline", self.external / fixture)
				self.ledger.publish_completion(fixture, "baseline", verified, self.external)
		self.assertEqual(("L01", "compressed-d180"),
			(study._entry_key(self.ledger.first_incomplete())[0], study._entry_key(self.ledger.first_incomplete())[1]))

	def test_scientific_failure_stops_before_subsequent_experiment(self):
		report_path = self.repository / "gate-a.json"
		report_path.write_text(json.dumps({
			"schema": "aetherion.a2.long-history-cp2-gate-a.v1", "schemaVersion": 1,
			"passed": True, "startingCommit": "5ac3d3c4a9782aa350ac8cf377c7bb7c7dba4a47",
			"remainingNumericalExperimentsStarted": False}), encoding="utf-8")
		calls = []
		root = self.external / "artifacts"
		root.mkdir()
		with patch.object(study, "build_inventory", return_value=self.inventory), \
				patch.object(study, "recognize_cp1_pilots", return_value={}), \
				patch.object(study.StudyLedger, "seed_cp1_completions"), \
				patch.object(study.StudyLedger, "verify_completed", return_value=0), \
				patch.object(study, "_process_experiment", side_effect=lambda *args, **kwargs: (calls.append(args[1]["fixtureId"]),
					(_ for _ in ()).throw(study.StudyError("scientific verification failed")))):
			with self.assertRaisesRegex(study.StudyError, "scientific verification failed"):
				study.run_study(self.root, self.root, root, self.external / "gate-b-ledger.json",
					report_path, self.repository / "reports")
		self.assertEqual(["L01"], calls)

	def test_completion_inventory_rejects_missing_or_corrupted_artifact_before_skip(self):
		self.ledger.begin("L01", "baseline", self.external / "attempt")
		generated = {
			"verificationState": "generated", "manifestIdentity": "aetherion.a2.segmented-manifest.v1:" + "1" * 64,
			"bundleContentSha256": "d" * 64}
		with patch.object(artifacts, "verify_artifact_bindings", return_value=generated):
			self.ledger.record_generated("L01", "baseline", generated, self.external)
		self.assertEqual("generated", self.ledger.first_incomplete()["state"])
		with self.assertRaisesRegex(study.StudyError, "cannot be recognized as complete"):
			self.ledger.publish_completion("L01", "baseline", {
				"verificationState": "generated", "manifestIdentity": "aetherion.a2.segmented-manifest.v1:" + "1" * 64,
				"bundleContentSha256": "d" * 64}, self.external)


if __name__ == "__main__":
	unittest.main()
