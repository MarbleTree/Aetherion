#!/usr/bin/env python3
"""Focused tests for validation-only content-addressed artifact storage."""

import json
from pathlib import Path
import shutil
import sys
import stat
import tempfile
import unittest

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

	def tearDown(self):
		for path in self.root.rglob("*") if self.root.exists() else ():
			if path.is_file():
				path.chmod(path.stat().st_mode | stat.S_IWRITE)
		self.temporary.cleanup()

	def candidate(self, name):
		path = self.staging / name
		segmented.create_bundle(FIXTURE, path)
		return path

	def test_publish_is_content_addressed_and_verification_state_is_explicit(self):
		candidate = self.candidate("first")
		published = artifacts.publish_bundle(candidate, self.root)
		self.assertEqual("generated", published["verificationState"])
		bundle = self.root / published["bundleRelativePath"]
		self.assertTrue(all(not (path.stat().st_mode & stat.S_IWRITE) for path in bundle.iterdir()))
		identity = published["manifestIdentity"]
		state = artifacts.verify_artifact(self.root, identity)
		self.assertEqual("generated", state["verificationState"])
		verified = artifacts.record_verification_state(
			self.root, identity, "independently-verified", report_path=Path("README.md"))
		self.assertEqual("independently-verified", verified["verificationState"])
		self.assertEqual(64, len(verified["verificationReport"]["sha256"]))
		self.assertEqual("independently-verified", artifacts.verify_artifact(self.root, identity)["verificationState"])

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
				self.root, published["manifestIdentity"], "independently-verified", report_path=Path("README.md"))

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
			artifacts._artifact_root(SCRIPT_DIR.parent.parent)


if __name__ == "__main__":
	unittest.main()