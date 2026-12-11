#!/usr/bin/env python3
"""Focused FD2 numerical, evidence, and negative verifier tests."""

from __future__ import annotations

import csv
import copy
import gzip
import io
import json
import math
import re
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
		for width, frequency in ((2, 0.5), (3, 1 / 3), (5, 0.2), (5, 0.4)):
			self.assertTrue(analysis.is_exact_response_root(width, frequency))
			self.assertLessEqual(abs(analysis.raw_ideal_response(width, frequency)), analysis.ROOT_TOLERANCE)
			self.assertEqual(analysis.ideal_response(width, frequency), 0j)
			self.assertEqual(analysis.ideal_signed_response(width, frequency), 0.0)
		for width in (1, 2, 3, 5):
			self.assertEqual(analysis.ideal_response(width, 0), 1 + 0j)
		self.assertEqual(analysis.ideal_response(1, 0.5), 1 + 0j)

	def test_near_root_frequency_is_not_canonicalized_as_exact_root(self) -> None:
		for width, root in ((2, 0.5), (3, 1 / 3), (5, 0.2), (5, 0.4)):
			near = math.nextafter(root, 0.0)
			self.assertFalse(analysis.is_exact_response_root(width, near))
			self.assertNotEqual(analysis.ideal_response(width, near), 0j)
			self.assertEqual(analysis.ideal_response(width, near), analysis.raw_ideal_response(width, near))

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
	def verify_unpinned(package: Path, report_copy: Path | None = None):
		return analysis.verify_package(package, report_copy, expected_identity=None, expected_manifest_sha256=None)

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
		self.assertFalse(result["acceptedComplete"])
		self.assertTrue(result["acceptedPackageIdentityPinned"])
		self.assertTrue(result["acceptedManifestDigestPinned"])
		self.assertTrue(result["repositoryReportCopyVerified"])
		self.assertEqual(result["seriesCount"], 52)
		self.assertEqual(result["fixtureCoordinateCount"], 120)
		self.assertEqual(result["fixtureCoordinateRows"], 480)

	def test_accepted_complete_pins_identity_manifest_and_exact_report(self) -> None:
		result = analysis.verify_package(self.package, analysis.REPORT_COPY, accepted_complete=True)
		self.assertEqual(result["verificationMode"], "accepted-complete")
		self.assertTrue(result["acceptedComplete"])
		self.assertTrue(result["acceptedReportPinned"])
		with self.assertRaisesRegex(ValueError, "pinned accepted identity"):
			analysis.verify_package(self.package, analysis.REPORT_COPY, accepted_complete=True, expected_identity="wrong")
		with self.assertRaisesRegex(ValueError, "pinned accepted manifest digest"):
			analysis.verify_package(self.package, analysis.REPORT_COPY, accepted_complete=True, expected_manifest_sha256="0" * 64)
		with self.assertRaisesRegex(ValueError, "exact accepted report copy"):
			analysis.verify_package(self.package, accepted_complete=True)
		with self.assertRaisesRegex(ValueError, "exact accepted report copy"):
			analysis.verify_package(self.package, self.package / "FD2_SCIENTIFIC_REPORT_R1.md", accepted_complete=True)

	def test_root_phase_is_unavailable_and_measured_residual_is_retained(self) -> None:
		with gzip.open(self.package / "response_metrics.csv.gz", "rt", encoding="utf-8", newline="") as stream:
			rows = list(csv.DictReader(stream))
		roots = [row for row in rows if row["rootStatus"] != "not-applicable"]
		self.assertEqual(len(roots), 4)
		for row in roots:
			self.assertEqual((row["idealGainReal"], row["idealGainImaginary"], row["idealSignedRealGain"], row["idealAmplitude"]), ("0", "0", "0", "0"))
			self.assertEqual(row["idealPhaseRadians"], analysis.NULL)
			self.assertNotEqual(row["idealRootNumericalResidual"], analysis.NULL)
			self.assertNotEqual(row["measuredGainAmplitude"], analysis.NULL)
			self.assertEqual(row["measuredGainPhaseRadians"], analysis.NULL)
			self.assertEqual(row["phaseStatus"], "unavailable-output-unresolved")
			self.assertEqual(row["rootStatus"], "passed")

	def test_historical_provenance_missing_empty_duplicate_and_invalid_associations_are_rejected(self) -> None:
		valid = analysis.implementation_provenance(analysis.ACCEPTED_IMPLEMENTATION_REVISION)
		valid["branch"] = "draft/FD2"
		analysis.verify_implementation_provenance(valid)
		cases = []
		missing = copy.deepcopy(valid)
		missing["codeFiles"].pop()
		cases.append(missing)
		empty = copy.deepcopy(valid)
		empty["tensorSpaceFiles"] = []
		cases.append(empty)
		duplicate = copy.deepcopy(valid)
		duplicate["codeFiles"][1]["path"] = duplicate["codeFiles"][0]["path"]
		cases.append(duplicate)
		invalid = copy.deepcopy(valid)
		invalid["tensorSpaceFiles"][0]["revision"] = "not-a-commit"
		cases.append(invalid)
		for provenance in cases:
			with self.subTest(provenance=provenance), self.assertRaises(ValueError):
				analysis.verify_implementation_provenance(provenance)
		expectation = analysis.historical_blob(analysis.EXPECTATIONS_REVISION, analysis.EXPECTATIONS_RELATIVE)
		record = {"path": analysis.EXPECTATIONS_RELATIVE, "revision": analysis.EXPECTATIONS_REVISION,
			"sha256": analysis.sha256(expectation), "bytes": len(expectation)}
		analysis.verify_expectations_association(record)
		for field, value in (("path", "../expectations.md"), ("revision", "not-a-commit"), ("sha256", "0" * 64)):
			invalid_record = copy.deepcopy(record)
			invalid_record[field] = value
			with self.subTest(expectationField=field), self.assertRaises(ValueError):
				analysis.verify_expectations_association(invalid_record)

	def test_response_inventory_duplicate_and_missing_combinations_are_rejected(self) -> None:
		for mutate in (
			lambda rows: rows[1].update(method=rows[0]["method"]),
			lambda rows: rows[0].update(component="not-frozen"),
		):
			temporary, package = self.copy_case()
			with temporary:
				self.rewrite_table(package, "response_metrics.csv.gz", mutate)
				with self.assertRaisesRegex(ValueError, "analytical response primary-key"):
					self.verify_unpinned(package)

	def test_cp24_reference_error_is_recomputed_from_accepted_operands(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			def mutate(rows):
				row = next(item for item in rows if item["cp24Reference"] != analysis.NULL)
				row["cp24ReferenceAbsoluteError"] = "0.125"
			self.rewrite_table(package, "response_metrics.csv.gz", mutate)
			with self.assertRaisesRegex(ValueError, "CP2.4 reference association or independently recomputed operand error"):
				self.verify_unpinned(package)

	def test_cp24_reference_association_and_response_operands_are_recomputed(self) -> None:
		for field, replacement, message in (
			("cp24Reference", "{}", "CP2.4 reference association"),
			("inputCoefficientReal", "12345", "response coefficient operands"),
		):
			temporary, package = self.copy_case()
			with temporary:
				def mutate(rows):
					row = next(item for item in rows if item["cp24Reference"] != analysis.NULL)
					row[field] = replacement
				self.rewrite_table(package, "response_metrics.csv.gz", mutate)
				with self.assertRaisesRegex(ValueError, message):
					self.verify_unpinned(package)

	def test_manifest_inventory_duplicate_and_missing_records_are_rejected(self) -> None:
		for change in ("duplicate", "missing"):
			temporary, package = self.copy_case()
			with temporary:
				manifest = json.loads((package / "analysis_manifest.v1.json").read_text(encoding="utf-8"))
				tables = manifest["identityMaterial"]["inventory"]["tables"]
				if change == "duplicate":
					tables[1] = copy.deepcopy(tables[0])
				else:
					tables.pop()
				self.write_manifest(package, manifest)
				with self.assertRaisesRegex(ValueError, "table inventory"):
					self.verify_unpinned(package)

	def test_identity_material_tampering_is_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			path = package / "analysis_manifest.v1.json"
			manifest = json.loads(path.read_text(encoding="utf-8"))
			manifest["identityMaterial"]["candidateStatus"] = "accepted"
			path.write_text(json.dumps(manifest), encoding="utf-8")
			with self.assertRaisesRegex(ValueError, "identity material"):
				self.verify_unpinned(package)

	def test_missing_and_extra_artifacts_are_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			(package / "matched_waveforms.svg").unlink()
			with self.assertRaisesRegex(ValueError, "missing or extra"):
				self.verify_unpinned(package)
		temporary, package = self.copy_case()
		with temporary:
			(package / "unexpected.txt").write_text("extra", encoding="utf-8")
			with self.assertRaisesRegex(ValueError, "missing or extra"):
				self.verify_unpinned(package)

	def test_raw_table_digest_mismatch_is_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			path = package / "series_metrics.csv.gz"
			raw = bytearray(path.read_bytes())
			raw[-1] ^= 0x01
			path.write_bytes(raw)
			with self.assertRaisesRegex((ValueError, OSError), "raw table digest"):
				self.verify_unpinned(package)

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
				self.verify_unpinned(package)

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
				self.verify_unpinned(package)

	def test_chart_source_association_mismatch_is_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			manifest = json.loads((package / "analysis_manifest.v1.json").read_text(encoding="utf-8"))
			material = manifest["identityMaterial"]
			chart = next(row for row in material["inventory"]["charts"] if row["path"] == "matched_waveforms.svg")
			chart["sources"] = ["fixture_coordinates.csv.gz"]
			self.write_manifest(package, manifest)
			with self.assertRaisesRegex(ValueError, "chart-source association"):
				self.verify_unpinned(package)

	def test_nonfinite_numeric_table_value_is_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			def mutate(rows):
				rows[0]["outputValue"] = "NaN"
			self.rewrite_table(package, "series_samples.csv.gz", mutate)
			with self.assertRaisesRegex(ValueError, "non-finite"):
				self.verify_unpinned(package)

	def test_inconsistent_energy_acceptance_status_is_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			self.rewrite_table(package, "series_metrics.csv.gz", lambda rows: rows[0].update(acceptanceStatus="failed"))
			with self.assertRaisesRegex(ValueError, "status is not independently derived"):
				self.verify_unpinned(package)

	def test_scientifically_failed_status_is_rejected_even_when_recorded_failed(self) -> None:
		with self.assertRaisesRegex(ValueError, "independently recomputed energy check failed"):
			analysis.require_candidate_check_passed("energy", "failed", "failed")

	def test_incorrect_manifest_summary_is_rejected_after_identity_rebinding(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			manifest = json.loads((package / "analysis_manifest.v1.json").read_text(encoding="utf-8"))
			old_identity = manifest["analysisIdentity"]
			manifest["identityMaterial"]["analysisSummary"]["maximumResponseError"] += 1.0
			self.write_manifest(package, manifest)
			manifest = json.loads((package / "analysis_manifest.v1.json").read_text(encoding="utf-8"))
			report_path = package / manifest["report"]["path"]
			report = report_path.read_bytes().replace(old_identity.encode(), manifest["analysisIdentity"].encode())
			report_path.write_bytes(report)
			manifest["report"].update(sha256=analysis.sha256(report), bytes=len(report))
			(package / "analysis_manifest.v1.json").write_text(json.dumps(manifest, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False) + "\n", encoding="utf-8", newline="\n")
			with self.assertRaisesRegex(ValueError, "summary does not independently reconcile"):
				self.verify_unpinned(package)

	def test_overflowed_manifest_json_number_is_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			path = package / "analysis_manifest.v1.json"
			text = path.read_text(encoding="utf-8")
			text, count = re.subn(r'("maximumResponseError"\s*:\s*)[0-9.eE+-]+', r"\g<1>1e10000", text, count=1)
			self.assertEqual(count, 1)
			path.write_text(text, encoding="utf-8", newline="\n")
			with self.assertRaisesRegex(ValueError, "non-finite or overflowed manifest number"):
				self.verify_unpinned(package)

	def test_unsafe_artifact_path_is_rejected(self) -> None:
		for value in ("../outside.csv", "C:/outside.csv", "nested\\file.csv", "./normalized.csv", None):
			with self.subTest(path=value), self.assertRaisesRegex(ValueError, "unsafe FD2 artifact path"):
				analysis.safe_artifact_path(value)

	def test_report_copy_wrong_path_and_changed_bytes_are_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			with self.assertRaisesRegex(ValueError, "exact repository report-copy path/bytes"):
				self.verify_unpinned(package, package / "FD2_SCIENTIFIC_REPORT_R1.md")
			report = package / "FD2_SCIENTIFIC_REPORT_R1.md"
			report.write_bytes(report.read_bytes() + b"tamper")
			with self.assertRaisesRegex(ValueError, "package report copy digest"):
				self.verify_unpinned(package)

	def test_fixture_support_tampering_is_rejected(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			def mutate(rows):
				rows[0]["scheduledSessionOrdinal"] = "399"
			self.rewrite_table(package, "fixture_coordinates.csv.gz", mutate)
			with self.assertRaisesRegex(ValueError, "fixture coordinate primary-key"):
				self.verify_unpinned(package)

	def test_fixture_warmup_must_match_accepted_source_csv(self) -> None:
		temporary, package = self.copy_case()
		with temporary:
			def mutate(rows):
				row = next(item for item in rows if item["transformation"] == "trailing_ma2" and item["scheduledSessionOrdinal"] == "400")
				row["warmupValues"] = "999999"
			self.rewrite_table(package, "fixture_coordinates.csv.gz", mutate)
			with self.assertRaisesRegex(ValueError, "warm-up provenance differs from accepted source CSV"):
				self.verify_unpinned(package)


if __name__ == "__main__":
	unittest.main()
