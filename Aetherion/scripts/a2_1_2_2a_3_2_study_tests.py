#!/usr/bin/env python3
"""Bounded recovery and lifecycle tests for CP2 study orchestration."""

import json
from contextlib import contextmanager
import hashlib
from pathlib import Path
import shutil
import sys
import subprocess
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

	@contextmanager
	def _completion_fixture(self, **report_overrides):
		entry = self.inventory["experiments"][0]
		identity = "aetherion.a2.segmented-manifest.v1:" + "1" * 64
		identities = {
			"specification": entry["specificationIdentity"],
			"preflight": entry["preflightIdentity"],
			"executionPolicy": "execution-policy-identity",
			"numericalResult": "numerical-result-identity",
			"resultContent": "result-content-identity",
			"aggregate": "aggregate-evidence-identity",
			"experiment": "experiment-identity",
		}
		manifest = {"manifestIdentity": identity, "fixture": {"id": entry["fixtureId"]},
			"identities": identities}
		dependency = {
			"corePackageIdentity": "TensorSpace.Core/1.0.0",
			"corePackageArchiveSha256": "a" * 64,
			"coreResolvedPackageSha256": "b" * 64,
			"signalProcessingPackageIdentity": "TensorSpace.SignalProcessing/1.0.0",
			"signalProcessingPackageArchiveSha256": "c" * 64,
			"signalProcessingResolvedPackageSha256": "d" * 64,
			"coreAssembly": {"assemblyIdentity": "TensorSpace.Core", "sha256": "e" * 64},
			"signalProcessingAssembly": {"assemblyIdentity": "TensorSpace.SignalProcessing", "sha256": "f" * 64},
			"sourceCommit": "1" * 40,
			"runtimeDescription": ".NET 10",
			"processArchitecture": "X64",
			"operatingSystemArchitecture": "X64",
		}
		bundle_dependency = {**dependency,
			"buildTimeSourceWorkingTreeClean": True,
			"sourceEvidenceProvenance": "aetherion.tensorspace.accepted-build-baseline.inherited.v1"}
		common = {"fixture": {"variant": entry["variantId"]},
			"execution": {"dependencyEvidence": bundle_dependency}}
		production = {
			"schema": "aetherion.a2.long-history-cp2-production-run.v1",
			"schemaVersion": 1,
			"completeStudyExecuted": False,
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
			"scheduledOriginCount": 23,
			"configurationSlots": entry["configurationSlots"],
			"eligibleConfigurationCount": entry["eligibleConfigurationCount"],
			"attemptedConfigurationCount": entry["eligibleConfigurationCount"],
			"successfulConfigurationCount": entry["eligibleConfigurationCount"],
			"failedConfigurationCount": 0,
			"aggregateCount": entry["aggregateCount"],
			"aggregateOriginAssociationCount": entry["aggregateOriginAssociationCount"],
			"numericalOperationEvidenceCount": 16,
			"dependencyEvidence": dependency,
		}
		report = {
			"schema": "aetherion.a2.long-history-cp2-independent-verification.v1",
			"schemaVersion": 1,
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
			"candidateCount": 23,
			"configurationSlotCount": entry["configurationSlots"],
			"eligibleConfigurationCount": entry["eligibleConfigurationCount"],
			"attemptedConfigurationCount": entry["eligibleConfigurationCount"],
			"successfulConfigurationCount": entry["eligibleConfigurationCount"],
			"failedConfigurationCount": 0,
			"aggregateCount": entry["aggregateCount"],
			"aggregateOriginAssociationCount": entry["aggregateOriginAssociationCount"],
			"numericalOperationEvidenceCount": 16,
			"preflightIndependentlyRecomputed": True,
			"sourceAndCandidateEvidenceMatchedFrozenInputs": True,
			"cf1ScientificVerificationPassed": True,
			"fixtureConformance": {"syntheticConformance": True},
			"productionRun": production,
		}
		report.update(report_overrides)
		report_path = self.repository / "reports" / "report.v1.json"
		report_path.parent.mkdir(parents=True, exist_ok=True)
		self._write_report(report_path, report)
		state = {
			"verificationState": "independently-verified",
			"manifestIdentity": identity,
			"bundleRelativePath": "bundles/test",
			"bundleContentSha256": "2" * 64,
			"bundleInventory": [{"path": "manifest.json", "bytes": 1, "sha256": "3" * 64}],
			"verificationReport": {
				"path": "reports/report.v1.json",
				"sha256": study._digest_bytes(report_path.read_bytes()),
			},
		}
		with patch.object(artifacts, "_load_bundle_manifest_and_common", return_value=(manifest, common)):
			yield entry, state, report, report_path, production

	@staticmethod
	def _write_report(path, report):
		path.write_text(json.dumps(report, sort_keys=True), encoding="utf-8")

	@staticmethod
	def _refresh_report_reference(state, report_path):
		state["verificationReport"]["sha256"] = study._digest_bytes(report_path.read_bytes())

	def _prepare_generated_attempt(self, production, manifest_identity):
		attempt_path = self.external / "attempt-L01-baseline"
		production_path = attempt_path / "production" / "production-run.v1.json"
		production_path.parent.mkdir(parents=True, exist_ok=True)
		self._write_report(production_path, production)
		self.ledger.begin("L01", "baseline", attempt_path)
		self.ledger.update_attempt_details("L01", "baseline",
			productionRunReportPath=str(production_path), manifestIdentity=manifest_identity)
		generated = {"verificationState": "generated", "manifestIdentity": manifest_identity,
			"bundleContentSha256": "2" * 64}
		with patch.object(artifacts, "verify_artifact_bindings", return_value=generated):
			self.ledger.record_generated("L01", "baseline", generated, self.external)
		return self.ledger.experiment("L01", "baseline")["attempts"][-1]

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

	def test_writer_lock_rejects_competing_process_and_recovers_after_termination(self):
		self.ledger.begin("L01", "baseline", self.external / "active-attempt")
		code = (
			"import sys,time; sys.path.insert(0,sys.argv[1]); "
			"from a2_1_2_2a_3_2_study import StudyWriterLock; "
			"lock=StudyWriterLock(sys.argv[2]); lock.__enter__(); "
			"print('locked', flush=True); time.sleep(60)"
		)
		process = subprocess.Popen([sys.executable, "-B", "-c", code,
			str(SCRIPT_DIR), str(self.ledger_path)], stdout=subprocess.PIPE,
			stderr=subprocess.PIPE, text=True)
		try:
			self.assertEqual("locked\n", process.stdout.readline())
			with self.assertRaisesRegex(study.StudyError, "another CP2 study writer"):
				with study.StudyWriterLock(self.ledger_path):
					self.fail("competing writer unexpectedly acquired the ledger")
			with self.assertRaisesRegex(study.StudyError, "another CP2 study writer"):
				study.run_study(self.root, self.root, self.external / "artifacts",
					self.ledger_path, self.repository / "missing-gate-a.json", self.repository / "reports")
			reloaded = study.StudyLedger(self.ledger_path, self.inventory)
			self.assertEqual("in-progress", reloaded.experiment("L01", "baseline")["state"])
		finally:
			process.terminate()
			process.wait(timeout=10)
			process.stdout.close()
			process.stderr.close()
		with study.StudyWriterLock(self.ledger_path):
			self.assertEqual("in-progress", self.ledger.experiment("L01", "baseline")["state"])
			self.ledger.mark_interrupted_attempts()
			self.assertEqual("interrupted", self.ledger.experiment("L01", "baseline")["state"])
			resumed = self.ledger.begin("L01", "baseline", self.external / "resumed-attempt", resume=True)
			self.assertTrue(resumed["resumed"])

	def test_writer_lock_releases_after_normal_exit_and_exception(self):
		with self.assertRaisesRegex(RuntimeError, "interrupted invocation"):
			with study.StudyWriterLock(self.ledger_path):
				raise RuntimeError("interrupted invocation")
		with study.StudyWriterLock(self.ledger_path):
			pass

	def test_gate_a_provenance_accepts_tested_revision_with_docs_only_followup(self):
		root, implementation, tested_revision = self._gate_a_provenance_fixture()
		with patch.object(study, "_managed_assembly_name", return_value="Aetherion.ScientificValidation"):
			self.assertEqual(tested_revision,
				study._validate_implementation_provenance(implementation, root, ["tool.py"]))

	def test_gate_a_provenance_rejects_different_implementation_or_executable(self):
		root, implementation, _ = self._gate_a_provenance_fixture()
		with patch.object(study, "_managed_assembly_name", return_value="Aetherion.ScientificValidation"):
			wrong_tooling = json.loads(json.dumps(implementation))
			wrong_tooling["toolingSha256"]["tool.py"] = "0" * 64
			with self.assertRaisesRegex(study.StudyError, "tooling digest differs"):
				study._validate_implementation_provenance(wrong_tooling, root, ["tool.py"])
			wrong_assembly = json.loads(json.dumps(implementation))
			wrong_assembly["scientificValidationAssembly"]["sha256"] = "0" * 64
			with self.assertRaisesRegex(study.StudyError, "assembly is missing, stale"):
				study._validate_implementation_provenance(wrong_assembly, root, ["tool.py"])

	def test_successful_gate_a_report_rejects_mismatched_tested_executable(self):
		root, implementation, _ = self._gate_a_provenance_fixture()
		report_path = root / "Aetherion" / "docs" / "evidence" / "gate-a-r1.json"
		report_path.parent.mkdir(parents=True, exist_ok=True)
		report = {
			"schema": "aetherion.a2.long-history-cp2-gate-a-r1.v1",
			"schemaVersion": 1,
			"passed": True,
			"startingCommit": "5ac3d3c4a9782aa350ac8cf377c7bb7c7dba4a47",
			"remainingNumericalExperimentsStarted": False,
			"implementationProvenance": implementation,
		}
		self._write_report(report_path, report)
		subprocess.run(["git", "-C", str(root), "add", "Aetherion/docs/evidence/gate-a-r1.json"],
			check=True, capture_output=True, text=True)
		subprocess.run(["git", "-C", str(root), "commit", "-m",
			"verification report\n\nCo-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>"],
			check=True, capture_output=True, text=True)
		with patch.object(artifacts, "REPOSITORY_ROOT", root), \
				patch.object(study, "_gate_a_tooling_paths", return_value=["tool.py"]), \
				patch.object(study, "_managed_assembly_name", return_value="Aetherion.ScientificValidation"):
			self.assertEqual("Aetherion/docs/evidence/gate-a-r1.json",
				study._validate_gate_a_report(report_path)["path"])
			report["implementationProvenance"]["scientificValidationAssembly"]["sha256"] = "0" * 64
			self._write_report(report_path, report)
			with self.assertRaisesRegex(study.StudyError, "assembly is missing, stale"):
				study._validate_gate_a_report(report_path)

	def _gate_a_provenance_fixture(self):
		root = self.root / "provenance-repository"
		root.mkdir()
		assembly_path = root / "Aetherion" / "tools" / "Aetherion.ScientificValidation" / "bin" / "Release" / "net10.0" / "Aetherion.ScientificValidation.dll"
		assembly_path.parent.mkdir(parents=True)
		assembly_path.write_bytes(b"synthetic-assembly")
		(root / "tool.py").write_bytes(b"tested tooling\n")
		tensor_path = self.external / "tensor-verification.json"
		tensor_path.write_bytes(b"accepted TensorSpace evidence")
		for arguments in (
			("init", "-b", "main"),
			("config", "user.email", "cp2-test@example.invalid"),
			("config", "user.name", "CP2 test"),
			("add", "."),
			("commit", "-m", "tested implementation\n\nCo-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>"),
		):
			subprocess.run(["git", "-C", str(root), *arguments], check=True,
				capture_output=True, text=True)
		tested_revision = subprocess.check_output(["git", "-C", str(root), "rev-parse", "HEAD"], text=True).strip()
		(root / "docs").mkdir()
		(root / "docs" / "note.md").write_text("Documentation-only followup\n", encoding="utf-8")
		(root / "Aetherion").mkdir(exist_ok=True)
		(root / "Aetherion" / "migration-log.md").write_text("Documentation-only migration note\n", encoding="utf-8")
		subprocess.run(["git", "-C", str(root), "add", "docs", "Aetherion/migration-log.md"],
			check=True, capture_output=True, text=True)
		subprocess.run(["git", "-C", str(root), "commit", "-m",
			"documentation followup\n\nCo-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>"],
			check=True, capture_output=True, text=True)
		implementation = {
			"testedSourceRevision": tested_revision,
			"toolingSha256": {"tool.py": hashlib.sha256(b"tested tooling\n").hexdigest()},
			"releaseBuild": {"passed": True, "configuration": "Release", "warnings": 0,
				"errors": 0, "sourceRevision": tested_revision},
			"scientificValidationAssembly": {
				"path": "Aetherion/tools/Aetherion.ScientificValidation/bin/Release/net10.0/Aetherion.ScientificValidation.dll",
				"identity": "Aetherion.ScientificValidation",
				"sha256": hashlib.sha256(b"synthetic-assembly").hexdigest(),
			},
			"tensorSpaceT5Verification": {"passed": True,
				"verifierPath": "scripts/Verify-TensorSpaceT5.ps1",
				"evidencePath": str(tensor_path),
				"evidenceSha256": hashlib.sha256(tensor_path.read_bytes()).hexdigest()},
		}
		return root, implementation, tested_revision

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
		with patch.object(artifacts, "verify_artifact_bindings", return_value=generated), \
				self.assertRaisesRegex(study.StudyError, "requires an independently verified artifact state"):
			self.ledger.publish_completion("L01", "baseline", generated, self.external)
		self.assertEqual("generated", self.ledger.experiment("L01", "baseline")["state"])

	def test_interrupted_completion_publication_leaves_durable_generated_state(self):
		self.ledger.begin("L01", "baseline", self.external / "attempt")
		generated = {"verificationState": "generated", "manifestIdentity": "manifest", "bundleContentSha256": "d" * 64}
		with patch.object(artifacts, "verify_artifact_bindings", return_value=generated):
			self.ledger.record_generated("L01", "baseline", generated, self.external)
		verified = {"verificationState": "independently-verified", "manifestIdentity": "manifest",
			"bundleContentSha256": "e" * 64, "bundleInventory": [], "verificationReport": {"path": "r", "sha256": "f" * 64}}
		with patch.object(artifacts, "verify_artifact_bindings", return_value=verified), \
				patch.object(study, "_completion_from_verified_artifact", return_value=self._completion()), \
				patch.object(study, "_write_atomic", side_effect=OSError("publication interrupted")):
			with self.assertRaisesRegex(OSError, "publication interrupted"):
				self.ledger.publish_completion("L01", "baseline", verified, self.external)
		reloaded = study.StudyLedger(self.ledger_path, self.inventory)
		self.assertEqual("generated", reloaded.experiment("L01", "baseline")["state"])
		self.assertIsNone(reloaded.experiment("L01", "baseline")["completion"])
		with patch.object(artifacts, "verify_artifact_bindings", return_value=verified), \
				patch.object(study, "_completion_from_verified_artifact", return_value=self._completion()):
			reloaded.publish_completion("L01", "baseline", verified, self.external)
		self.assertEqual("independently-verified", reloaded.experiment("L01", "baseline")["state"])

	def test_incorrect_scientific_identity_is_not_accepted_by_completion_binding(self):
		with self._completion_fixture(numericalResultIdentity="wrong") as (entry, state, _, _, _):
			with self.assertRaisesRegex(artifacts.ArtifactError, "scientific identity differs"):
				study._completion_from_verified_artifact(entry, state, self.external)

	def test_incorrect_fixture_or_variant_association_is_rejected(self):
		with self._completion_fixture(fixtureId="L02") as (entry, state, _, _, _):
			with self.assertRaisesRegex(artifacts.ArtifactError, "fixture, variant"):
				study._completion_from_verified_artifact(entry, state, self.external)

	def test_missing_or_modified_report_is_rejected_before_completion(self):
		with self._completion_fixture() as (entry, state, _, report_path, _):
			report_path.unlink()
			with self.assertRaisesRegex(artifacts.ArtifactError, "does not exist"):
				study._completion_from_verified_artifact(entry, state, self.external)
			report_path.write_text("{}", encoding="utf-8")
			with self.assertRaisesRegex(study.StudyError, "digest or repository path"):
				study._completion_from_verified_artifact(entry, state, self.external)

	def test_invalid_outcome_counts_are_rejected_before_completion(self):
		with self._completion_fixture() as (entry, state, report, report_path, production):
			report["failedConfigurationCount"] = 1
			report["successfulConfigurationCount"] -= 1
			production["failedConfigurationCount"] = 1
			production["successfulConfigurationCount"] -= 1
			self._write_report(report_path, report)
			self._refresh_report_reference(state, report_path)
			with self.assertRaisesRegex(study.StudyError, "configuration outcomes"):
				study._completion_from_verified_artifact(entry, state, self.external)

	def test_cp1_v1_failed_count_fallback_is_bound_to_production_report(self):
		with self._completion_fixture() as (entry, state, report, report_path, _):
			del report["failedConfigurationCount"]
			self._write_report(report_path, report)
			self._refresh_report_reference(state, report_path)
			completion = study._completion_from_verified_artifact(entry, state, self.external)
			self.assertEqual(0, completion["observedOutcome"]["failedConfigurationCount"])

	def test_recovery_rejects_already_verified_artifact_with_invalid_outcomes(self):
		with self._completion_fixture() as (entry, state, report, report_path, production):
			report["failedConfigurationCount"] = 1
			report["successfulConfigurationCount"] -= 1
			production["failedConfigurationCount"] = 1
			production["successfulConfigurationCount"] -= 1
			self._write_report(report_path, report)
			self._refresh_report_reference(state, report_path)
			attempt = self._prepare_generated_attempt(production, state["manifestIdentity"])
			with patch.object(artifacts, "verify_artifact_bindings", return_value=state), \
					patch.object(study, "_run", side_effect=AssertionError("recovery reran numerical execution")):
				with self.assertRaisesRegex(study.StudyError, "configuration outcomes"):
					study._verify_and_complete(self.ledger, entry, attempt, self.external,
						self.root, self.root, self.repository / "reports", self.repository)
			self.assertEqual("failed", self.ledger.experiment("L01", "baseline")["state"])
			self.assertIsNone(self.ledger.experiment("L01", "baseline")["completion"])

	def test_recovery_completes_promoted_artifact_without_repeating_numerical_execution(self):
		with self._completion_fixture() as (entry, state, _, _, production):
			attempt = self._prepare_generated_attempt(production, state["manifestIdentity"])
			with patch.object(artifacts, "verify_artifact_bindings", return_value=state), \
					patch.object(study, "_run", side_effect=AssertionError("recovery reran numerical execution")):
				result = study._verify_and_complete(self.ledger, entry, attempt, self.external,
					self.root, self.root, self.repository / "reports", self.repository)
			self.assertEqual("independently-verified", result["verificationState"])
			self.assertEqual("independently-verified",
				self.ledger.experiment("L01", "baseline")["state"])
			self.assertEqual(271,
				self.ledger.experiment("L01", "baseline")["completion"]["observedOutcome"]["successfulConfigurationCount"])

	def test_interrupted_attempt_recovers_already_promoted_artifact_without_rerun(self):
		with self._completion_fixture() as (entry, state, _, _, production):
			attempt_root = self.external / "interrupted-attempt"
			parts = attempt_root / "production" / "parts"
			parts.mkdir(parents=True)
			(parts / "part-000.json").write_bytes(b"preserved-part")
			production_path = attempt_root / "production" / "production-run.v1.json"
			self._write_report(production_path, production)
			first = self.ledger.begin("L01", "baseline", attempt_root)
			self.ledger.update_attempt_details("L01", "baseline",
				productionRunReportPath=str(production_path), manifestIdentity=state["manifestIdentity"])
			self.ledger.transition("L01", "baseline", "interrupted", {"reason": "process-termination"})
			candidate = self.external / "staging" / ("resume-" + first["attemptId"])
			candidate.mkdir(parents=True)
			published = {"manifestIdentity": state["manifestIdentity"]}
			with patch.object(study.segmented, "verify_bundle"), \
					patch.object(artifacts, "publish_bundle", return_value=published), \
					patch.object(artifacts, "verify_artifact_bindings", return_value=state), \
					patch.object(study, "_run", side_effect=AssertionError("recovery reran numerical execution")):
				result = study._process_experiment(self.ledger, entry, self.external,
					self.root, self.root, self.repository / "reports", self.repository, resume=True)
			self.assertEqual("independently-verified", result["verificationState"])
			item = self.ledger.experiment("L01", "baseline")
			self.assertEqual(["interrupted", "independently-verified"],
				[attempt["state"] for attempt in item["attempts"]])

	def test_incorrect_aggregate_inventory_is_rejected_before_completion(self):
		with self._completion_fixture() as (entry, state, report, report_path, production):
			report["aggregateOriginAssociationCount"] -= 1
			production["aggregateOriginAssociationCount"] -= 1
			self._write_report(report_path, report)
			self._refresh_report_reference(state, report_path)
			with self.assertRaisesRegex(study.StudyError, "population, or scientific identity"):
				study._completion_from_verified_artifact(entry, state, self.external)

	def test_production_dependency_provenance_must_match_bundled_execution_evidence(self):
		with self._completion_fixture() as (entry, state, report, report_path, production):
			production["dependencyEvidence"]["sourceCommit"] = "2" * 40
			self._write_report(report_path, report)
			self._refresh_report_reference(state, report_path)
			with self.assertRaisesRegex(study.StudyError, "differs from the independently bundled"):
				study._completion_from_verified_artifact(entry, state, self.external)

	def test_unexpected_configuration_failure_stops_completion(self):
		with self._completion_fixture() as (entry, state, report, report_path, production):
			report["failedConfigurationCount"] = 1
			report["successfulConfigurationCount"] -= 1
			production["failedConfigurationCount"] = 1
			production["successfulConfigurationCount"] -= 1
			self._write_report(report_path, report)
			self._refresh_report_reference(state, report_path)
			with self.assertRaisesRegex(study.StudyError, "configuration outcomes"):
				study._completion_from_verified_artifact(entry, state, self.external)

	def test_ledger_rejects_duplicate_experiment_completion_records(self):
		data = json.loads(self.ledger_path.read_text(encoding="utf-8"))
		data["experiments"].append(dict(data["experiments"][0]))
		self.ledger_path.write_text(json.dumps(data), encoding="utf-8")
		with self.assertRaisesRegex(study.StudyError, "exactly 45"):
			study.StudyLedger(self.ledger_path, self.inventory)

	def test_conflicting_completion_cannot_replace_historical_record(self):
		self.ledger.begin("L01", "baseline", self.external / "attempt")
		verified = {"verificationState": "independently-verified",
			"manifestIdentity": "aetherion.a2.segmented-manifest.v1:" + "1" * 64,
			"bundleContentSha256": "e" * 64, "bundleInventory": [], "verificationReport": {"path": "r", "sha256": "f" * 64}}
		with patch.object(artifacts, "verify_artifact_bindings", return_value=verified), \
				patch.object(study, "_completion_from_verified_artifact",
					side_effect=[self._completion(), {**self._completion(), "conflict": True}]):
			self.ledger.publish_completion("L01", "baseline", verified, self.external)
			with self.assertRaisesRegex(study.StudyError, "completion publication"):
				self.ledger.publish_completion("L01", "baseline", verified, self.external)
		self.assertEqual("independently-verified", self.ledger.experiment("L01", "baseline")["state"])

	def test_resume_starts_at_first_incomplete_after_multiple_verified_experiments(self):
		verified = {"verificationState": "independently-verified",
			"manifestIdentity": "aetherion.a2.segmented-manifest.v1:" + "1" * 64,
			"bundleContentSha256": "e" * 64, "bundleInventory": [], "verificationReport": {"path": "r", "sha256": "f" * 64}}
		with patch.object(artifacts, "verify_artifact_bindings", return_value=verified), \
				patch.object(study, "_completion_from_verified_artifact", return_value=self._completion()):
			for fixture in ("L01", "L02", "L03"):
				self.ledger.begin(fixture, "baseline", self.external / fixture)
				self.ledger.publish_completion(fixture, "baseline", verified, self.external)
		self.assertEqual(("L01", "compressed-d180"),
			(study._entry_key(self.ledger.first_incomplete())[0], study._entry_key(self.ledger.first_incomplete())[1]))

	def test_verify_command_is_read_only_and_refuses_incomplete_study(self):
		original = self.ledger_path.read_bytes()
		with patch.object(study, "build_inventory", return_value=self.inventory), \
				patch.object(study, "recognize_cp1_pilots", return_value={}), \
				patch.object(study, "_process_experiment", side_effect=AssertionError("verification executed an experiment")):
			with self.assertRaisesRegex(study.StudyError, "missing or incomplete"):
				study.verify_study(self.root, self.root, self.external, self.ledger_path)
		self.assertEqual(original, self.ledger_path.read_bytes())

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
				patch.object(study, "_validate_gate_a_report", return_value={"path": "gate-a.json", "sha256": "a" * 64}), \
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
		with patch.object(artifacts, "verify_artifact_bindings", return_value=generated), \
				self.assertRaisesRegex(study.StudyError, "requires an independently verified artifact state"):
			self.ledger.publish_completion("L01", "baseline", {
				"verificationState": "generated", "manifestIdentity": "aetherion.a2.segmented-manifest.v1:" + "1" * 64,
				"bundleContentSha256": "d" * 64}, self.external)


if __name__ == "__main__":
	unittest.main()
