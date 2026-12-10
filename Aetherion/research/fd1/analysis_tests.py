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

	def test_svg_rendering_is_deterministic_and_labels_overlapping_points(self) -> None:
		with tempfile.TemporaryDirectory(prefix="fd1-svg-") as temporary:
			first = Path(temporary) / "first.svg"
			second = Path(temporary) / "second.svg"
			lines = [("M01 period-20", [0.05], [-0.157]), ("M03 period-20", [0.05], [-0.157])]
			notes = ("Repeated measurements at identical frequencies are individually labeled.",)
			analysis.make_svg(first, "Phase response", "Frequency (cycles/observation)", "Wrapped phase (radians)", lines, notes, point_labels=True)
			analysis.make_svg(second, "Phase response", "Frequency (cycles/observation)", "Wrapped phase (radians)", lines, notes, point_labels=True)
			self.assertEqual(first.read_bytes(), second.read_bytes())
			svg = first.read_text(encoding="utf-8")
			self.assertIn("M01 period-20", svg)
			self.assertIn("M03 period-20", svg)
			self.assertIn("Frequency (cycles/observation)", svg)

	def test_recomputed_reconstruction_rejects_a_recorded_passing_status(self) -> None:
		recorded_status = "passed"
		computed = analysis.reconstruction_measurements([1.0, 2.0], [0j, 0j])
		self.assertEqual(recorded_status, "passed")
		self.assertEqual(computed["status"], "failed")
		self.assertGreater(computed["maxAbsoluteError"], computed["inverseTolerance"])


class FD1VerifierTests(unittest.TestCase):
	@classmethod
	def setUpClass(cls) -> None:
		cls.package = analysis.CORRECTED_RESULTS_DIR
		if not (cls.package / "analysis_manifest.v1.json").is_file():
			raise AssertionError("Build the accepted FD1 package before running verifier tests")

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
		manifest = json.loads((package / "analysis_manifest.v1.json").read_text(encoding="utf-8"))
		report_relative = Path(*Path(manifest["report"]["path"]).parts)
		report = repo / report_relative
		report.parent.mkdir(parents=True)
		shutil.copyfile(analysis.REPO_ROOT / report_relative, report)
		self.current_report_path = report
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
			analysis.verify_package(package, repo_root=repo, git_root=analysis.REPO_ROOT,
				expected_identity=None, expected_manifest_sha256=None)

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
		self.assertTrue(result["acceptedPackageIdentityPinned"])
		self.assertTrue(result["acceptedManifestDigestPinned"])

	def test_accepted_complete_verification_requires_exact_pins_and_report(self) -> None:
		result = analysis.verify_package(self.package, accepted_complete=True, report_copy=analysis.REPORT_PATH)
		self.assertTrue(result["acceptedComplete"])
		self.assertEqual(result["verificationMode"], "accepted-complete")
		self.assertTrue(result["repositoryReportCopyVerified"])

	def test_accepted_identity_pin_rejects_another_candidate_identity(self) -> None:
		with self.assertRaisesRegex(ValueError, "accepted-package identity mismatch"):
			analysis.verify_package(self.package, expected_identity=analysis.ORIGINAL_ANALYSIS_IDENTITY)

	def test_accepted_manifest_pin_rejects_another_digest(self) -> None:
		with self.assertRaisesRegex(ValueError, "accepted-package manifest SHA-256 mismatch"):
			analysis.verify_package(self.package, expected_manifest_sha256=analysis.ORIGINAL_MANIFEST_SHA256)

	def test_accepted_complete_rejects_unpinned_identity_or_manifest(self) -> None:
		with self.assertRaisesRegex(ValueError, "requires the pinned accepted identity and manifest digest"):
			analysis.verify_package(self.package, accepted_complete=True, report_copy=analysis.REPORT_PATH,
				expected_identity=None)

	def test_accepted_complete_rejects_a_nonaccepted_report_copy_path(self) -> None:
		with self.assertRaisesRegex(ValueError, "exact accepted R1 report copy"):
			analysis.verify_package(self.package, accepted_complete=True, report_copy=analysis.ORIGINAL_REPORT_PATH)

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
			path = self.current_report_path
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

	def test_non_finite_samples_are_rejected_after_digest_and_identity_rebinding(self) -> None:
		for value in ("NaN", "Infinity", "-Infinity"):
			with self.subTest(value=value):
				temporary, package, repo = self._copy_case()
				with temporary:
					self._rewrite_table(package, "control_inputs.csv.gz", lambda rows: rows[0].update(inputValue=value))
					self._assert_invalid(package, repo, "non-finite FD1 numerical evidence")

	def test_non_finite_complex_coefficients_are_rejected_after_digest_rebinding(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			self._rewrite_table(package, "complex_spectra.csv.gz", lambda rows: rows[0].update(real="-Infinity"))
			self._assert_invalid(package, repo, "non-finite FD1 numerical evidence")

	def test_non_finite_manifest_values_are_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			path = package / "analysis_manifest.v1.json"
			text = path.read_text(encoding="utf-8")
			text = text.replace('"maxParsevalError": 2.3283064365386963e-10', '"maxParsevalError": 1e999', 1)
			path.write_text(text, encoding="utf-8", newline="\n")
			self._assert_invalid(package, repo, "non-finite FD1 numerical manifest field")

	def test_missing_historical_implementation_file_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			self._rewrite_identity(package, lambda material: material["implementation"]["codeFiles"].pop())
			self._assert_invalid(package, repo, "provenance inventory")

	def test_empty_historical_implementation_inventory_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			self._rewrite_identity(package, lambda material: material["implementation"].update(tensorSpaceFiles=[]))
			self._assert_invalid(package, repo, "provenance inventory")

	def test_duplicate_historical_implementation_path_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			def duplicate(material):
				files = material["implementation"]["codeFiles"]
				files[1] = dict(files[0])
			self._rewrite_identity(package, duplicate)
			self._assert_invalid(package, repo, "provenance inventory")

	def test_invalid_historical_implementation_association_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			self._rewrite_identity(package, lambda material: material["implementation"].update(tensorSpaceSourceRevision="not-a-commit"))
			self._assert_invalid(package, repo, "commit identity is invalid")

	def test_unsafe_historical_implementation_path_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			self._rewrite_identity(package, lambda material: material["implementation"]["codeFiles"][0].update(path="../outside.py"))
			self._assert_invalid(package, repo, "FD1 provenance path")

	def test_historical_dependency_association_mismatch_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			self._rewrite_identity(package, lambda material: material["implementation"].update(fftBackend="unrelated FFT"))
			self._assert_invalid(package, repo, "implementation/dependency provenance association mismatch")

	def test_historical_file_digest_mismatch_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			self._rewrite_identity(package, lambda material: material["implementation"]["codeFiles"][0].update(sha256="0" * 64))
			self._assert_invalid(package, repo, "historical source provenance mismatch")

	def test_reconstruction_metric_inconsistency_is_rejected(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			self._rewrite_table(package, "reconstruction_metrics.csv.gz", lambda rows: rows[0].update(energyAbsoluteError="0.25"))
			self._assert_invalid(package, repo, "reconstruction metric mismatch")

	def test_frozen_reconstruction_tolerance_declaration_cannot_be_rebound(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			self._rewrite_identity(package, lambda material: material["selection"]["tolerances"].update(
				coefficientAndInverseAbs="1e-8"))
			self._assert_invalid(package, repo, "tolerance declaration mismatch")

	def test_reconstruction_status_is_derived_not_trusted(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			self._rewrite_table(package, "reconstruction_metrics.csv.gz", lambda rows: rows[0].update(status="failed"))
			self._assert_invalid(package, repo, "independently recomputed reconstruction acceptance failed")

	def test_report_copy_uses_the_package_bound_path(self) -> None:
		temporary, package, repo = self._copy_case()
		with temporary:
			self.assertEqual(analysis.verify_package(package, repo_root=repo, git_root=analysis.REPO_ROOT)["packageIntegrity"], "passed")

	def test_original_candidate_and_tables_remain_pinned(self) -> None:
		analysis._verify_original_candidate_preserved([], corrected=False)
		self.assertEqual(analysis.file_identity(analysis.RESULTS_DIR / "analysis_manifest.v1.json")[0], analysis.ORIGINAL_MANIFEST_SHA256)
		result = analysis.verify_package(analysis.RESULTS_DIR,
			expected_identity=analysis.ORIGINAL_ANALYSIS_IDENTITY,
			expected_manifest_sha256=analysis.ORIGINAL_MANIFEST_SHA256)
		self.assertEqual(result["analysisIdentity"], analysis.ORIGINAL_ANALYSIS_IDENTITY)

	@unittest.skipUnless((analysis.CORRECTED_RESULTS_DIR / "analysis_manifest.v1.json").is_file(), "build corrected FD1 package first")
	def test_corrected_package_preserves_tables_and_chart_semantics(self) -> None:
		result = analysis.verify_package(analysis.CORRECTED_RESULTS_DIR)
		self.assertEqual(result["chartCount"], 7)
		self.assertEqual(result["tableCount"], 7)
		manifest = json.loads((analysis.CORRECTED_RESULTS_DIR / "analysis_manifest.v1.json").read_text(encoding="utf-8"))
		chart_names = [record["path"] for record in manifest["charts"]]
		self.assertEqual(chart_names, list(analysis.CHART_SOURCES))
		for name in chart_names:
			self.assertTrue((analysis.CORRECTED_RESULTS_DIR / name).read_bytes().startswith(b'<svg xmlns="http://www.w3.org/2000/svg"'))


if __name__ == "__main__":
	unittest.main()
