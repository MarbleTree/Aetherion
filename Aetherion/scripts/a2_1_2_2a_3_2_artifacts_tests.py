#!/usr/bin/env python3
"""Focused tests for validation-only content-addressed artifact storage."""

import json
from pathlib import Path
import shutil
import sys
import stat
import subprocess
import tempfile
import unittest
from unittest.mock import patch

import a2_1_2_2a_3_0_populated_reference as cf1
import a2_1_2_2a_3_2_artifacts as artifacts
import a2_1_2_2a_3_2_segmented_evidence as segmented

SCRIPT_DIR = Path(__file__).resolve().parent
FIXTURE = SCRIPT_DIR.parent / "docs" / "evidence" / "A2_1_2_2A_3_0_fixtures" / "F01.json.gz"


class ArtifactStoreTests(unittest.TestCase):
	def setUp(self):
		self.temporary = tempfile.TemporaryDirectory(prefix="a2-cp1-artifacts-")
		self.root = Path(self.temporary.name) / "artifact-root"
		self.staging = self.root / "staging"
		self.staging.mkdir(parents=True)
		self.repository = Path(self.temporary.name) / "repository"
		self.repository.mkdir()
		self.repository_patcher = patch.object(artifacts, "REPOSITORY_ROOT", self.repository)
		self.repository_patcher.start()

	def tearDown(self):
		for path in self.root.rglob("*") if self.root.exists() else ():
			if path.is_file():
				path.chmod(path.stat().st_mode | stat.S_IWRITE)
		self.repository_patcher.stop()
		self.temporary.cleanup()

	def candidate(self, name):
		path = self.staging / name
		segmented.create_bundle(FIXTURE, path)
		return path

	def _report_for_bundle(self, published, **overrides):
		bundle = self.root / published["bundleRelativePath"]
		manifest = segmented._read_manifest(bundle / segmented.MANIFEST_FILE)
		common_descriptor = manifest["segments"][0]
		common = segmented._read_segment(bundle / common_descriptor["name"], common_descriptor)
		report = {
			"schema": "aetherion.a2.long-history-cp1-independent-pilot-validation.v1",
			"schemaVersion": 1,
			"fixtureId": manifest["fixture"]["id"],
			"variantId": common["fixture"].get("variant"),
			"specificationIdentity": manifest["identities"]["specification"],
			"preflightIdentity": manifest["identities"]["preflight"],
			"executionPolicyIdentity": manifest["identities"]["executionPolicy"],
			"numericalResultIdentity": manifest["identities"]["numericalResult"],
			"resultContentIdentity": manifest["identities"]["resultContent"],
			"aggregateEvidenceIdentity": manifest["identities"]["aggregate"],
			"experimentManifestIdentity": manifest["manifestIdentity"],
			"experimentIdentity": manifest["identities"]["experiment"],
			"preflightIndependentlyRecomputed": True,
			"sourceAndCandidateEvidenceMatchedFrozenInputs": True,
			"cf1ScientificVerificationPassed": True,
			"fixtureConformance": {"syntheticCheckPassed": True},
		}
		report.update(overrides)
		report_index = len(list((self.repository / "reports").glob("*.json")))
		relative_path = Path("reports") / (published["fixtureId"] + "-" + str(report_index) + ".json")
		path = self.repository / relative_path
		path.parent.mkdir(parents=True, exist_ok=True)
		path.write_text(json.dumps(report, sort_keys=True), encoding="utf-8")
		return relative_path, path

	def test_publish_is_content_addressed_and_verification_state_is_explicit(self):
		candidate = self.candidate("first")
		published = artifacts.publish_bundle(candidate, self.root)
		self.assertEqual("generated", published["verificationState"])
		bundle = self.root / published["bundleRelativePath"]
		self.assertTrue(all(not (path.stat().st_mode & stat.S_IWRITE) for path in bundle.iterdir()))
		identity = published["manifestIdentity"]
		state = artifacts.verify_artifact(self.root, identity)
		self.assertEqual("generated", state["verificationState"])
		report_relative_path, _ = self._report_for_bundle(published)
		verified = artifacts.record_verification_state(
			self.root, identity, "independently-verified", report_path=report_relative_path)
		self.assertEqual("independently-verified", verified["verificationState"])
		self.assertEqual(64, len(verified["verificationReport"]["sha256"]))
		self.assertEqual("independently-verified", artifacts.verify_artifact(self.root, identity)["verificationState"])
		self.assertEqual([], artifacts.verify_artifact(self.root, identity)["revalidationReports"])

	def test_reuse_requires_exact_physical_content_for_existing_identity(self):
		first = self.candidate("first")
		published = artifacts.publish_bundle(first, self.root)
		conflict = self.candidate("conflict")
		common_segment = conflict / "0000-common.json.gz"
		content = bytearray(common_segment.read_bytes())
		content[4:8] = b"\x01\x00\x00\x00"
		common_segment.write_bytes(content)
		self.assertEqual(published["manifestIdentity"], segmented._read_manifest(conflict / "manifest.json")["manifestIdentity"])
		with self.assertRaisesRegex(artifacts.ArtifactError, "conflicting bundle content"):
			artifacts.publish_bundle(conflict, self.root)

	def test_corrupt_existing_bundle_is_not_replaced_or_reused(self):
		first = self.candidate("first")
		published = artifacts.publish_bundle(first, self.root)
		identity_digest = published["manifestIdentity"].split(":", 1)[1]
		existing = self.root / "bundles" / identity_digest / "0000-common.json.gz"
		existing.chmod(existing.stat().st_mode | stat.S_IWRITE)
		content = bytearray(existing.read_bytes())
		content[-1] ^= 0x40
		existing.write_bytes(content)
		candidate = self.candidate("again")
		with self.assertRaises(segmented.TransportError):
			artifacts.publish_bundle(candidate, self.root)
		self.assertTrue(candidate.exists())

	def test_failed_verification_is_recorded_without_claiming_success(self):
		published = artifacts.publish_bundle(self.candidate("first"), self.root)
		state = artifacts.record_verification_state(
			self.root, published["manifestIdentity"], "failed-verification", failure_code="test.semantic-rejection")
		self.assertEqual("failed-verification", state["verificationState"])
		self.assertEqual("test.semantic-rejection", state["failureCode"])
		with self.assertRaisesRegex(artifacts.ArtifactError, "only from generated"):
			artifacts.record_verification_state(
				self.root, published["manifestIdentity"], "independently-verified", report_path=Path("reports/unused.json"))

	def test_artifact_status_cannot_redirect_bundle_resolution(self):
		published = artifacts.publish_bundle(self.candidate("first"), self.root)
		digest = published["manifestIdentity"].split(":", 1)[1]
		state_path = self.root / "status" / (digest + ".json")
		state = json.loads(state_path.read_text(encoding="utf-8"))
		state["bundleRelativePath"] = "../../outside"
		state_path.write_text(json.dumps(state), encoding="utf-8")
		with self.assertRaisesRegex(artifacts.ArtifactError, "identity-derived bundle location"):
			artifacts.verify_artifact(self.root, published["manifestIdentity"])

	def test_artifact_root_must_be_outside_repository(self):
		with self.assertRaisesRegex(artifacts.ArtifactError, "outside the Git repository"):
			artifacts._artifact_root(self.repository)

	def test_unrelated_report_cannot_be_associated_with_a_valid_bundle(self):
		published = artifacts.publish_bundle(self.candidate("first"), self.root)
		report_path, _ = self._report_for_bundle(published, fixtureId="F99")
		with self.assertRaisesRegex(artifacts.ArtifactError, "fixture, variant, manifest"):
			artifacts.record_verification_state(self.root, published["manifestIdentity"],
				"independently-verified", report_path=report_path)

	def test_report_with_incorrect_variant_is_rejected(self):
		published = artifacts.publish_bundle(self.candidate("first"), self.root)
		report_path, _ = self._report_for_bundle(published, variantId="unrelated-variant")
		with self.assertRaisesRegex(artifacts.ArtifactError, "fixture, variant, manifest"):
			artifacts.record_verification_state(self.root, published["manifestIdentity"],
				"independently-verified", report_path=report_path)

	def test_report_with_incorrect_manifest_identity_is_rejected(self):
		published = artifacts.publish_bundle(self.candidate("first"), self.root)
		report_path, _ = self._report_for_bundle(published,
			experimentManifestIdentity="aetherion.a2.segmented-manifest.v1:" + "0" * 64)
		with self.assertRaisesRegex(artifacts.ArtifactError, "fixture, variant, manifest"):
			artifacts.record_verification_state(self.root, published["manifestIdentity"],
				"independently-verified", report_path=report_path)

	def test_report_with_incorrect_scientific_identity_is_rejected(self):
		published = artifacts.publish_bundle(self.candidate("first"), self.root)
		report_path, _ = self._report_for_bundle(published,
			numericalResultIdentity="aetherion.a2.window-sensitivity-numerical-result.v1:" + "0" * 64)
		with self.assertRaisesRegex(artifacts.ArtifactError, "scientific identity"):
			artifacts.record_verification_state(self.root, published["manifestIdentity"],
				"independently-verified", report_path=report_path)

	def test_report_without_successful_independent_verification_is_rejected(self):
		published = artifacts.publish_bundle(self.candidate("first"), self.root)
		report_path, _ = self._report_for_bundle(published, cf1ScientificVerificationPassed=False)
		with self.assertRaisesRegex(artifacts.ArtifactError, "does not record successful"):
			artifacts.record_verification_state(self.root, published["manifestIdentity"],
				"independently-verified", report_path=report_path)

	def test_report_with_non_boolean_conformance_claim_is_rejected(self):
		published = artifacts.publish_bundle(self.candidate("first"), self.root)
		report_path, _ = self._report_for_bundle(published,
			fixtureConformance={"syntheticCheckPassed": "yes"})
		with self.assertRaisesRegex(artifacts.ArtifactError, "does not record successful"):
			artifacts.record_verification_state(self.root, published["manifestIdentity"],
				"independently-verified", report_path=report_path)

	def test_verification_fails_if_recorded_report_is_modified(self):
		published = artifacts.publish_bundle(self.candidate("first"), self.root)
		report_relative_path, report_path = self._report_for_bundle(published)
		artifacts.record_verification_state(self.root, published["manifestIdentity"],
			"independently-verified", report_path=report_relative_path)
		report_path.write_text(report_path.read_text(encoding="utf-8") + " ", encoding="utf-8")
		with self.assertRaisesRegex(artifacts.ArtifactError, "digest or path differs"):
			artifacts.verify_artifact(self.root, published["manifestIdentity"])

	def test_verification_fails_if_recorded_report_is_missing(self):
		published = artifacts.publish_bundle(self.candidate("first"), self.root)
		report_relative_path, report_path = self._report_for_bundle(published)
		artifacts.record_verification_state(self.root, published["manifestIdentity"],
			"independently-verified", report_path=report_relative_path)
		report_path.unlink()
		with self.assertRaisesRegex(artifacts.ArtifactError, "escapes the repository or does not exist"):
			artifacts.verify_artifact(self.root, published["manifestIdentity"])

	def test_invalid_artifact_lifecycle_state_is_rejected(self):
		published = artifacts.publish_bundle(self.candidate("first"), self.root)
		digest = published["manifestIdentity"].split(":", 1)[1]
		state_path = self.root / "status" / (digest + ".json")
		state = json.loads(state_path.read_text(encoding="utf-8"))
		state["verificationState"] = "silently-promoted"
		state_path.write_text(json.dumps(state), encoding="utf-8")
		with self.assertRaisesRegex(artifacts.ArtifactError, "invalid lifecycle state"):
			artifacts.verify_artifact(self.root, published["manifestIdentity"])

	def test_verification_report_path_cannot_escape_repository(self):
		published = artifacts.publish_bundle(self.candidate("first"), self.root)
		with self.assertRaisesRegex(artifacts.ArtifactError, "repository-relative"):
			artifacts.record_verification_state(self.root, published["manifestIdentity"],
				"independently-verified", report_path=Path("../outside.json"))

	def test_verification_report_path_cannot_escape_through_a_symlink(self):
		published = artifacts.publish_bundle(self.candidate("first"), self.root)
		report_directory = self.repository / "reports"
		report_directory.mkdir(parents=True, exist_ok=True)
		link = report_directory / "outside.json"
		is_symlink = Path.is_symlink
		with patch.object(Path, "is_symlink", lambda path: path == link or is_symlink(path)):
			with self.assertRaisesRegex(artifacts.ArtifactError, "symlink components"):
				artifacts.record_verification_state(self.root, published["manifestIdentity"],
					"independently-verified", report_path=Path("reports/outside.json"))

	def test_revalidation_appends_without_replacing_the_original_report(self):
		published = artifacts.publish_bundle(self.candidate("first"), self.root)
		identity = published["manifestIdentity"]
		first_path, first_file = self._report_for_bundle(published)
		state = artifacts.record_verification_state(self.root, identity,
			"independently-verified", report_path=first_path)
		second_path, second_file = self._report_for_bundle(published,
			schema="aetherion.a2.long-history-cp1-independent-pilot-validation.v2",
			schemaVersion=2)
		self.assertTrue(first_file.exists() and second_file.exists())
		original_reference = dict(state["verificationReport"])
		revalidation = artifacts.record_revalidation_report(self.root, identity, second_path)
		self.assertEqual(original_reference, revalidation["originalVerificationReportPreserved"])
		verified = artifacts.verify_artifact(self.root, identity)
		self.assertEqual(original_reference, verified["verificationReport"])
		self.assertEqual([second_path.as_posix()], [item["path"] for item in verified["revalidationReports"]])

	def test_evidence_attributes_preserve_checksum_bytes_with_autocrlf_enabled(self):
		with tempfile.TemporaryDirectory(prefix="a2-evidence-checkout-") as temporary:
			root = Path(temporary)
			source = root / "source"
			checkout = root / "checkout"
			source.mkdir()
			subprocess.run(["git", "init", "--quiet", str(source)], check=True, capture_output=True)
			subprocess.run(["git", "-C", str(source), "config", "user.name", "Evidence Test"], check=True)
			subprocess.run(["git", "-C", str(source), "config", "user.email", "evidence-test@example.invalid"], check=True)
			repository_root = Path(__file__).resolve().parents[2]
			(source / ".gitattributes").write_bytes((repository_root / ".gitattributes").read_bytes())
			report_relative = Path("Aetherion/docs/evidence/A2_1_2_2A_3_2_CP1/report.v1.json")
			bundle_relative = Path("Aetherion/docs/evidence/A2_1_2_2A_3_0_fixtures/F01.json.gz")
			frozen_csv_relative = Path("Aetherion/docs/evidence/A2_1_2_2A_3_1_source_fixtures/L01.csv")
			report_bytes = b'{"evidence":"bound"}\n'
			bundle_bytes = b"\x1f\x8b\x08\x00\r\n\xff\x00compressed-evidence"
			frozen_csv_bytes = b"date,value\r\n2030-01-01,1.25\r\n"
			for relative, content in ((report_relative, report_bytes),
					(bundle_relative, bundle_bytes), (frozen_csv_relative, frozen_csv_bytes)):
				path = source / relative
				path.parent.mkdir(parents=True, exist_ok=True)
				path.write_bytes(content)
			subprocess.run(["git", "-C", str(source), "add", "--all"], check=True, capture_output=True)
			subprocess.run(["git", "-C", str(source), "commit", "--quiet", "-m",
				"seed evidence\n\nCo-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>"],
				check=True, capture_output=True)
			subprocess.run(["git", "-c", "core.autocrlf=true", "clone", "--quiet", str(source), str(checkout)],
				check=True, capture_output=True)
			self.assertEqual(b"true\n", subprocess.check_output(
				["git", "-C", str(checkout), "config", "--get", "core.autocrlf"]))

			for relative, expected in ((report_relative, report_bytes),
					(bundle_relative, bundle_bytes), (frozen_csv_relative, frozen_csv_bytes)):
				actual = (checkout / relative).read_bytes()
				committed = subprocess.check_output(["git", "-C", str(checkout), "cat-file", "blob",
					f"HEAD:{relative.as_posix()}"])
				self.assertEqual(expected, committed)
				self.assertEqual(committed, actual)
			self.assertIn(b": eol: lf\n", subprocess.check_output(["git", "-C", str(checkout),
				"check-attr", "eol", "--", report_relative.as_posix()]))


if __name__ == "__main__":
	unittest.main()