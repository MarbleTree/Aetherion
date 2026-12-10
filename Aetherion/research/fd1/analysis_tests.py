#!/usr/bin/env python3
"""Focused FD1 mathematical and evidence-verifier tests."""

from __future__ import annotations

import gzip
import csv
import io
import json
import math
import shutil
import tempfile
import unittest
from pathlib import Path

from Aetherion.research.fd1 import analysis


class FD1MathematicsTests(unittest.TestCase):
	def test_direct_dft_recovers_complex_cosine_coefficient(self) -> None:
		count, bin_index, amplitude, phase = 40, 2, 3.0, 0.37
		samples = [amplitude * math.cos(2 * math.pi * bin_index * n / count + phase) for n in range(count)]
		expected = amplitude * count / 2 * complex(math.cos(phase), math.sin(phase))
		self.assertLessEqual(abs(analysis.direct_dft(samples)[bin_index] - expected), 1e-11)

	def test_wrapped_phase_difference_uses_half_open_interval(self) -> None:
		import math
		self.assertAlmostEqual(analysis.wrapped_phase(2 * math.pi + 0.2), 0.2, places=14)
		self.assertAlmostEqual(analysis.wrapped_phase(math.pi), -math.pi, places=14)

	def test_zero_signal_phase_is_unresolved(self) -> None:
		amplitude, phase, status = analysis.amplitude_phase(0j, 16, 0, 1e-12)
		self.assertEqual(amplitude, 0)
		self.assertIsNone(phase)
		self.assertEqual(status, "unresolved")


class FD1VerifierTests(unittest.TestCase):
	@classmethod
	def setUpClass(cls) -> None:
		cls.package = analysis.RESULTS_DIR
		if not (cls.package / "analysis_manifest.v1.json").is_file():
			raise AssertionError("Build the committed FD1 package before running verifier tests")

	def _copy_case(self):
		temporary = tempfile.TemporaryDirectory(prefix="fd1-verifier-")
		root = Path(temporary.name)
		package = root / "package"
		shutil.copytree(self.package, package)
		repo = root / "repo"
		evidence = repo / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_1_source_fixtures"
		evidence.mkdir(parents=True)
		source = analysis.FIXTURE_DIR
		for name in [pin["file"] for pin in analysis.FIXTURE_PINS.values()] + [
			"long_history_frozen_fixture_manifest.v1.json", "long_history_source_manifest.v1.json", "long_history_session_dates.txt"]:
			shutil.copyfile(source / name, evidence / name)
		report = repo / Path(analysis.REPORT_COPY)
		report.parent.mkdir(parents=True)
		shutil.copyfile(analysis.REPORT_PATH, report)
		return temporary, package, repo

	@staticmethod
	def _rewrite_identity(package: Path, change) -> None:
		path = package / "analysis_manifest.v1.json"
		manifest = json.loads(path.read_text(encoding="utf-8"))
		material = manifest["identityMaterial"]
		change(material)
		identity = f"{analysis.IDENTITY_SCHEMA}:{analysis.sha256(analysis.canonical_json(material))}"
		manifest.update(material)
		manifest["identityMaterial"] = material
		manifest["analysisIdentity"] = identity
		manifest["report"]["scientificReportAssociation"] = identity
		path.write_text(json.dumps(manifest, ensure_ascii=False, sort_keys=True, indent=2) + "\n", encoding="utf-8", newline="\n")

	def _assert_invalid(self, package: Path, repo: Path, message: str) -> None:
		with self.assertRaisesRegex((ValueError, OSError, json.JSONDecodeError), message):
			analysis.verify_package(package, repo_root=repo, git_root=analysis.REPO_ROOT)

	def _rewrite_table(self, package: Path, name: str, mutate) -> None:
		path = package / name
		decoded = gzip.decompress(path.read_bytes()).decode("utf-8")
		reader = csv.DictReader(io.StringIO(decoded, newline=""))
		rows = list(reader)
		mutate(rows)
		output = io.StringIO(newline="")
		writer = csv.DictWriter(output, fieldnames=reader.fieldnames, lineterminator="\n")
		writer.writeheader()
		writer.writerows(rows)
		content = output.getvalue().encode("utf-8")
		raw = gzip.compress(content, compresslevel=9, mtime=0)
		path.write_bytes(raw)

		def update(material):
			record = next(item for item in material["tables"] if item["path"] == name)
			record.update(sha256=analysis.sha256(raw), bytes=len(raw), contentSha256=analysis.sha256(content), contentBytes=len(content))
		self._rewrite_identity(package, update)

	def test_current_package_passes_bound_verification(self) -> None:
		result = analysis.verify_package(self.package)
		self.assertEqual(result["packageIntegrity"], "passed")
		self.assertTrue(result["reportAssociated"])
		self.assertEqual(result["verificationMode"], "package-only-with-manifest-bound-report-copy")

	def test_identity_material_tampering_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			path = package / "analysis_manifest.v1.json"
			manifest = json.loads(path.read_text(encoding="utf-8"))
			manifest["identityMaterial"]["candidateStatus"] = "accepted"
			path.write_text(json.dumps(manifest), encoding="utf-8")
			self._assert_invalid(package, repo, "identity material")

	def test_missing_and_extra_artifacts_are_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			(package / "control_inputs.csv.gz").unlink()
			self._assert_invalid(package, repo, "missing, extra, or nested")
		temporary, package, repo = self._copy_case()
		with temporary:
			(package / "unbound.txt").write_text("extra", encoding="utf-8")
			self._assert_invalid(package, repo, "missing, extra, or nested")

	def test_raw_table_digest_mismatch_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			path = package / "control_inputs.csv.gz"
			path.write_bytes(path.read_bytes() + b"x")
			self._assert_invalid(package, repo, "raw table digest")

	def test_decoded_table_digest_mismatch_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			self._rewrite_identity(package, lambda material: material["tables"][0].update(contentSha256="0" * 64))
			self._assert_invalid(package, repo, "decoded table digest")

	def test_table_schema_mismatch_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			path = package / "control_inputs.csv.gz"
			decoded = gzip.decompress(path.read_bytes()).decode("utf-8")
			decoded = decoded.replace("seriesId,signalKind", "wrongId,signalKind", 1).encode("utf-8")
			path.write_bytes(gzip.compress(decoded, compresslevel=9, mtime=0))
			raw = path.read_bytes()
			def update(material):
				material["tables"][0].update(sha256=analysis.sha256(raw), bytes=len(raw),
					contentSha256=analysis.sha256(decoded), contentBytes=len(decoded))
			self._rewrite_identity(package, update)
			self._assert_invalid(package, repo, "schema/header mismatch")

	def test_chart_source_association_mismatch_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			self._rewrite_identity(package, lambda material: material["charts"][0].update(sourceTables=["unexpected.csv.gz"]))
			self._assert_invalid(package, repo, "chart-source association")

	def test_unsafe_artifact_path_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			self._rewrite_identity(package, lambda material: material["tables"][0].update(path="../control_inputs.csv.gz"))
			self._assert_invalid(package, repo, "table inventory")

	def test_report_copy_bytes_mismatch_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			path = repo / Path(analysis.REPORT_COPY)
			path.write_bytes(path.read_bytes() + b"tamper")
			self._assert_invalid(package, repo, "report-copy bytes")

	def test_fixture_value_mismatch_is_rejected_after_digest_rebinding(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			def corrupt(rows):
				rows[0]["ma2Value"] = str(float(rows[0]["ma2Value"]) + 0.25)
			self._rewrite_table(package, "fixture_demo.csv.gz", corrupt)
			self._assert_invalid(package, repo, "fixture value/warm-up mismatch")

	def test_fresh_historical_prerequisite_verification_misreport_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			self._rewrite_identity(package, lambda material: material["acceptedPrerequisites"]["historicalPrerequisiteVerification"].update(
				freshPrerequisiteVerificationPerformed=True))
			self._assert_invalid(package, repo, "verification mode is misreported")


if __name__ == "__main__":
	unittest.main()
