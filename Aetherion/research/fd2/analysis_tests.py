#!/usr/bin/env python3
"""Focused FD2 numerical, evidence, and negative verifier tests."""

from __future__ import annotations

import csv
import gzip
import io
import json
import math
import shutil
import tempfile
import unittest
from pathlib import Path

from Aetherion.research.fd2 import analysis


class FD2MathematicsTests(unittest.TestCase):
	def test_trailing_widths_use_preceding_values_without_wraparound(self) -> None:
		samples = [10.0, 20.0]
		warmup = [{"value": 8.0}, {"value": 6.0}, {"value": 4.0}, {"value": 2.0}]
		self.assertEqual(analysis.trailing(samples, warmup, 1), [10.0, 20.0])
		self.assertEqual(analysis.trailing(samples, warmup, 2), [9.0, 15.0])
		self.assertEqual(analysis.trailing(samples, warmup, 3), [8.0, 38.0 / 3.0])
		self.assertEqual(analysis.trailing(samples, warmup, 5), [6.0, 9.6])

	def test_ideal_response_has_exact_ma_roots_and_dc_limit(self) -> None:
		self.assertAlmostEqual(abs(analysis.ideal_response(2, 0.5)), 0.0, delta=1e-15)
		self.assertAlmostEqual(abs(analysis.ideal_response(3, 1 / 3)), 0.0, delta=1e-15)
		self.assertAlmostEqual(abs(analysis.ideal_response(5, 0.2)), 0.0, delta=1e-15)
		self.assertAlmostEqual(abs(analysis.ideal_response(5, 0.4)), 0.0, delta=1e-15)
		for width in (1, 2, 3, 5):
			self.assertEqual(analysis.ideal_response(width, 0), 1 + 0j)

	def test_signed_negative_branch_is_not_magnitude_only(self) -> None:
		ma3 = analysis.ideal_response(3, 0.4)
		ma5 = analysis.ideal_response(5, 0.3)
		self.assertLess((ma3 * complex(math.cos(math.pi * 0.4 * 2), math.sin(math.pi * 0.4 * 2))).real, 0)
		self.assertLess((ma5 * complex(math.cos(math.pi * 0.3 * 4), math.sin(math.pi * 0.3 * 4))).real, 0)
		self.assertGreater(abs(ma3), 0)
		self.assertGreater(abs(ma5), 0)

	def test_wrapped_phase_uses_half_open_interval(self) -> None:
		import math
		self.assertAlmostEqual(analysis.wrapped_phase(2 * math.pi + 0.2), 0.2, places=14)
		self.assertEqual(analysis.wrapped_phase(math.pi), -math.pi)

	def test_fd1_illustrative_signal_has_complete_periodic_support(self) -> None:
		signal = next(item for item in analysis.controls() if item["signalId"] == "C10")
		self.assertEqual(len(signal["samples"]), 40)
		self.assertEqual([component["bin"] for component in signal["components"]], [0, 2, 10])
		self.assertAlmostEqual(signal["samples"][0], 100.0)


class FD2VerifierTests(unittest.TestCase):
	@classmethod
	def setUpClass(cls) -> None:
		cls.package = analysis.OUTPUT_DIR
		if not (cls.package / "analysis_manifest.v1.json").is_file():
			raise AssertionError("Build the FD2 candidate package before running verifier tests")

	def copy_case(self):
		temporary = tempfile.TemporaryDirectory(prefix="fd2-verifier-")
		package = Path(temporary.name) / "package"
		shutil.copytree(self.package, package)
		return temporary, package

	@staticmethod
	def write_manifest(package: Path, manifest: dict) -> None:
		material = manifest["identityMaterial"]
		identity = f"{analysis.IDENTITY_SCHEMA}:{analysis.sha256(analysis.canonical_json(material))}"
		manifest.update(material)
		manifest["identityMaterial"] = material
		manifest["analysisIdentity"] = identity
		path = package / "analysis_manifest.v1.json"
		path.write_text(json.dumps(manifest, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False) + "\n", encoding="utf-8", newline="\n")

	@classmethod
	def rewrite_table(cls, package: Path, name: str, mutate, update_decoded_digest: bool = True) -> None:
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
		manifest = json.loads((package / "analysis_manifest.v1.json").read_text(encoding="utf-8"))
		table = next(row for row in manifest["identityMaterial"]["inventory"]["tables"] if row["path"] == name)
		table.update(sha256=analysis.sha256(raw), bytes=len(raw))
		if update_decoded_digest:
			table.update(contentSha256=analysis.sha256(content), contentBytes=len(content))
		cls.write_manifest(package, manifest)

	def test_current_package_passes_bound_verification(self) -> None:
		result = analysis.verify_package(self.package, analysis.REPORT_COPY)
		self.assertEqual(result["packageIntegrity"], "passed")
		self.assertEqual(result["verificationMode"], "package-only; accepted prerequisites validated as recorded evidence, not rerun")
		self.assertTrue(result["repositoryReportCopyVerified"])
		self.assertEqual(result["seriesCount"], 52)
		self.assertEqual(result["fixtureCoordinateCount"], 120)
		self.assertEqual(result["fixtureCoordinateRows"], 480)

	def test_identity_material_tampering_is_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			path = package / "analysis_manifest.v1.json"
			manifest = json.loads(path.read_text(encoding="utf-8"))
			manifest["identityMaterial"]["candidateStatus"] = "accepted"
			path.write_text(json.dumps(manifest), encoding="utf-8")
			with self.assertRaisesRegex(ValueError, "identity material"):
				analysis.verify_package(package)

	def test_missing_and_extra_artifacts_are_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			(package / "matched_waveforms.svg").unlink()
			with self.assertRaisesRegex(ValueError, "missing or extra"):
				analysis.verify_package(package)
		temporary, package = self.copy_case()
		with temporary:
			(package / "unexpected.txt").write_text("extra", encoding="utf-8")
			with self.assertRaisesRegex(ValueError, "missing or extra"):
				analysis.verify_package(package)

	def test_raw_table_digest_mismatch_is_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			path = package / "series_metrics.csv.gz"
			raw = bytearray(path.read_bytes())
			raw[-1] ^= 0x01
			path.write_bytes(raw)
			with self.assertRaisesRegex((ValueError, OSError), "raw table digest"):
				analysis.verify_package(package)

	def test_decoded_table_digest_mismatch_is_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			path = package / "input_inventory.csv.gz"
			content = gzip.decompress(path.read_bytes()) + b"#tamper\n"
			raw = gzip.compress(content, compresslevel=9, mtime=0)
			path.write_bytes(raw)
			manifest = json.loads((package / "analysis_manifest.v1.json").read_text(encoding="utf-8"))
			table = next(row for row in manifest["identityMaterial"]["inventory"]["tables"] if row["path"] == path.name)
			table.update(sha256=analysis.sha256(raw), bytes=len(raw))
			self.write_manifest(package, manifest)
			with self.assertRaisesRegex(ValueError, "decoded table digest"):
				analysis.verify_package(package)

	def test_malformed_table_header_is_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			self.rewrite_table(package, "input_inventory.csv.gz", lambda rows: None)
			path = package / "input_inventory.csv.gz"
			content = gzip.decompress(path.read_bytes()).replace(b"signalId", b"wrongId", 1)
			raw = gzip.compress(content, compresslevel=9, mtime=0)
			path.write_bytes(raw)
			manifest = json.loads((package / "analysis_manifest.v1.json").read_text(encoding="utf-8"))
			table = next(row for row in manifest["identityMaterial"]["inventory"]["tables"] if row["path"] == path.name)
			table.update(sha256=analysis.sha256(raw), bytes=len(raw), contentSha256=analysis.sha256(content), contentBytes=len(content))
			self.write_manifest(package, manifest)
			with self.assertRaisesRegex(ValueError, "schema/header"):
				analysis.verify_package(package)

	def test_chart_source_association_mismatch_is_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			manifest = json.loads((package / "analysis_manifest.v1.json").read_text(encoding="utf-8"))
			material = manifest["identityMaterial"]
			chart = next(row for row in material["inventory"]["charts"] if row["path"] == "matched_waveforms.svg")
			chart["sources"] = ["fixture_coordinates.csv.gz"]
			self.write_manifest(package, manifest)
			with self.assertRaisesRegex(ValueError, "chart-source association"):
				analysis.verify_package(package)

	def test_nonfinite_numeric_table_value_is_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			def mutate(rows):
				rows[0]["outputValue"] = "NaN"
			self.rewrite_table(package, "series_samples.csv.gz", mutate)
			with self.assertRaisesRegex(ValueError, "non-finite"):
				analysis.verify_package(package)

	def test_inconsistent_energy_acceptance_status_is_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			self.rewrite_table(package, "series_metrics.csv.gz", lambda rows: rows[0].update(acceptanceStatus="failed"))
			with self.assertRaisesRegex(ValueError, "status is not independently derived"):
				analysis.verify_package(package)

	def test_unsafe_artifact_path_is_rejected(self) -> None:
		for value in ("../outside.csv", "C:/outside.csv", "nested\\file.csv", "./normalized.csv"):
			with self.subTest(path=value), self.assertRaisesRegex(ValueError, "unsafe FD2 artifact path"):
				analysis.safe_artifact_path(value)

	def test_report_copy_wrong_path_and_changed_bytes_are_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			with self.assertRaisesRegex(ValueError, "exact repository report-copy path/bytes"):
				analysis.verify_package(package, package / "FD2_SCIENTIFIC_REPORT_R1.md")
			report = package / "FD2_SCIENTIFIC_REPORT_R1.md"
			report.write_bytes(report.read_bytes() + b"tamper")
			with self.assertRaisesRegex(ValueError, "package report copy digest"):
				analysis.verify_package(package)

	def test_fixture_support_tampering_is_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			def mutate(rows):
				rows[0]["scheduledSessionOrdinal"] = "399"
			self.rewrite_table(package, "fixture_coordinates.csv.gz", mutate)
			with self.assertRaisesRegex(ValueError, "fixture support/inventory"):
				analysis.verify_package(package)


if __name__ == "__main__":
	unittest.main()
