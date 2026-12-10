#!/usr/bin/env python3
"""Focused integrity and analytical tests for the CP2.4 candidate package."""

from __future__ import annotations

import csv
import gzip
import hashlib
import json
import shutil
import tempfile
import unittest
from pathlib import Path
from unittest import mock

from Aetherion.research.cp2_4 import analysis as cp24


class CP24PackageTests(unittest.TestCase):
	@classmethod
	def setUpClass(cls) -> None:
		cls.original_root = cp24.REPO_ROOT
		cls.temp_root = Path(tempfile.mkdtemp(prefix="cp2-4-tests-"))
		cls.repo_root = cls.temp_root / "repo"
		for relative in (
			"Aetherion/research/cp2_4/analysis.py",
			"Aetherion/research/cp2_4/analysis_schema.v1.json",
			"Aetherion/research/cp2_4/analysis_tests.py",
			cp24.EXPECTATIONS_PATH,
		):
			destination = cls.repo_root / Path(relative)
			destination.parent.mkdir(parents=True, exist_ok=True)
			shutil.copyfile(cls.original_root / Path(relative), destination)
		cp24.REPO_ROOT = cls.repo_root
		cls.base_package = cls.temp_root / "valid-package"
		cls._write_valid_package(cls.base_package)
		cls.report_copy = cls.repo_root / Path(cp24.REPORT_COPY)
		cls.report_copy.parent.mkdir(parents=True, exist_ok=True)
		shutil.copyfile(cls.base_package / cp24.REPORT_FILENAME, cls.report_copy)

	@classmethod
	def tearDownClass(cls) -> None:
		cp24.REPO_ROOT = cls.original_root
		shutil.rmtree(cls.temp_root)

	@classmethod
	def _write_valid_package(cls, directory: Path) -> None:
		directory.mkdir()
		for name, header in cp24.TABLE_HEADERS.items():
			rows = cls._table_rows(name)
			cp24._write_rows(directory / name, header, rows)
		for name in cp24.CHART_NAMES:
			(directory / name).write_bytes(b"synthetic-chart-bytes")
		inventory = cp24._table_inventory(directory)
		scope = cp24._scope_rows_from_file(directory / "scope_inventory.csv.gz")
		selected_sources = [{"fixtureId": row["fixtureId"], "variantId": row["variantId"],
			"sourceChecksumSha256": row["sourceChecksumSha256"], "datasetFingerprint": row["datasetFingerprint"],
			"manifestIdentity": row["manifestIdentity"]} for row in scope]
		schema_path = cp24.RESEARCH_DIR / "analysis_schema.v1.json"
		expectation_path = cls.repo_root / Path(cp24.EXPECTATIONS_PATH)
		expectation_digest, expectation_bytes = cp24.sha256_file(expectation_path)
		material = {
			"schema": cp24.SCHEMA, "schemaVersion": 1,
			"candidateStatus": "candidate-not-architecturally-accepted",
			"implementation": {"revision": "1" * 40, "branch": "draft/A2.1.2.2a.3.3-CP2.4", "workingTree": "clean",
				"expectationsRevision": cp24.EXPECTATIONS_REVISION,
				"files": [{"path": relative, "sha256": cp24.sha256_file(cls.repo_root / Path(relative))[0],
					"bytes": cp24.sha256_file(cls.repo_root / Path(relative))[1]} for relative in (
					"Aetherion/research/cp2_4/analysis.py", "Aetherion/research/cp2_4/analysis_schema.v1.json", "Aetherion/research/cp2_4/analysis_tests.py")],
				"pythonVersion": "test", "platform": "test"},
			"analysisSchema": {"path": schema_path.name, "sha256": cp24.sha256_file(schema_path)[0], "bytes": schema_path.stat().st_size},
			"expectations": {"path": cp24.EXPECTATIONS_PATH, "revision": cp24.EXPECTATIONS_REVISION,
				"sha256": expectation_digest, "bytes": expectation_bytes},
			"acceptedInputs": {**cp24.ACCEPTED_INPUT_IDENTITIES, "verification": {"test": True}},
			"selectedExperimentInventory": scope,
			"selectedExperimentInventorySha256": hashlib.sha256(cp24.canonical_json(scope).encode("utf-8")).hexdigest(),
			"sourceEvidence": {key: {"path": file, "sha256": "a" * 64, "bytes": 1} for key, file in (
				("d01D10Manifest", "extraction_manifest.v1.json"), ("d11Manifest", "c03_agreement_manifest.v1.json"),
				("cp2_3Manifest", "analysis_manifest.v1.json"))},
			"selectedSourceIdentities": selected_sources,
			"selection": {"fixtures": list(cp24.FIXTURES), "variants": list(cp24.VARIANTS), "windows": list(cp24.WINDOWS),
				"transformations": list(cp24.TRANSFORMS), "originRule": "all accepted rows for all 23 scheduled origins; no new numerical production execution",
				"expectationsRevision": cp24.EXPECTATIONS_REVISION, "frequencyGrid": "j/512, j=0..256 plus frozen controls and exact roots",
				"frequencyUnits": "cycles per observation; angular frequency radians per observation"},
			"reconciliationTotals": dict(cp24.EXPECTED_TOTALS), "tables": inventory,
			"charts": [{"path": name, "sha256": cp24.sha256_file(directory / name)[0], "bytes": (directory / name).stat().st_size,
				"environmentDependent": True, "sourceTables": list(cp24.CHART_SOURCES[name])} for name in cp24.CHART_NAMES],
			"analyticalChecks": {"frequencyRows": 1052, "closedFormChecks": 1052, "dcChecks": 4, "exactRootChecks": 4,
				"identityChecks": 263, "unexpected": 0, "D02ConfigurationRows": 16560, "D08AggregateRows": 84240,
				"D08AAssociationRows": 1937520, "D03ScalarRows": 0, "C02Rows": 0, "C01ViewRows": 0,
				"D06RowsSummarized": 0, "D11RowsSummarized": 1,
				"finiteControlSourceRows": 1, "finiteControlEvaluated": 1, "unexpectedFiniteControl": 0},
			"resources": {"analysisElapsedSeconds": 1.0, "verificationSeconds": 1.0, "chartGenerationElapsedSeconds": 1.0,
				"tableBytes": sum(row["bytes"] for row in inventory), "tableContentBytes": sum(row["contentBytes"] for row in inventory),
				"chartBytes": sum(row["bytes"] for row in cp24._table_inventory(directory))},
		}
		material["resources"]["chartBytes"] = sum(item["bytes"] for item in material["charts"])
		identity = cp24._identity(material)
		report_text = f"Candidate `{identity}`; architectural acceptance is **not claimed**.\n"
		report_path = directory / cp24.REPORT_FILENAME
		report_path.write_bytes(report_text.encode("utf-8"))
		report_digest, report_size = cp24.sha256_file(report_path)
		manifest = {**material, "identityMaterial": material, "analysisIdentity": identity,
			"report": {"path": cp24.REPORT_FILENAME, "sha256": report_digest, "bytes": report_size,
				"copyRelativePath": cp24.REPORT_COPY, "copySha256": report_digest, "copyBytes": report_size,
				"scientificReportAssociation": identity},
			"deterministicTablesVersusPng": "deterministic tables; environment-dependent charts"}
		(directory / "analysis_manifest.v1.json").write_text(json.dumps(manifest, sort_keys=True, indent=2) + "\n", encoding="utf-8")

	@classmethod
	def _table_rows(cls, name: str):
		if name == "scope_inventory.csv.gz":
			for index, (family, variant) in enumerate((f, v) for f in cp24.FIXTURES for v in cp24.VARIANTS):
				success = 271 if index < 15 else 270
				ineligible = 98 if index < 30 else 97
				yield {"fixtureId": family, "variantId": variant, "sourceChecksumSha256": "1" * 64,
					"datasetFingerprint": f"fingerprint:{family}:{variant}", "specificationIdentity": "spec", "preflightIdentity": "preflight",
					"numericalResultIdentity": "numerical", "resultContentIdentity": "content", "aggregateEvidenceIdentity": "aggregate",
					"manifestIdentity": f"manifest:{family}:{variant}", "manifestSha256": "2" * 64,
					"scheduledOrigins": "23", "configurationSlots": "368", "eligibleConfigurations": str(success),
					"attemptedConfigurations": str(success), "successfulConfigurations": str(success),
					"ineligibleConfigurations": str(ineligible), "failedConfigurations": "0", "aggregateRecords": str(1872),
					"aggregateOriginAssociations": str(43056), "sourceExtractionIdentity": cp24.ORIGINAL_IDENTITY,
					"sourceRowNumber": str(index + 1)}
		if name == "family_profiles.csv.gz":
			yield from cp24._load_family_profiles()
			return
		if name == "source_variant_sensitivity.csv.gz":
			index = 0
			for family in cp24.FIXTURES:
				for variant in cp24.VARIANTS:
					for schedule in range(23):
						for window in cp24.WINDOWS:
							for transform in cp24.TRANSFORMS:
								ineligible = index < 4395
								index += 1
								yield {"fixtureId": family, "variantId": variant, "scheduleOrdinal": str(schedule),
									"scheduledSessionOrdinal": str(60 + schedule), "sessionDate": "2024-01-01",
									"physicalSourceRow": str(62 + schedule), "eligibleObservationCoordinate": str(60 + schedule),
									"originCutoffUtc": "2024-01-01T00:00:00+00:00", "windowIdentifier": window,
									"transformationIdentifier": transform, "configurationIndex": str(index % 16),
									"eligibilityStatus": "Excluded" if ineligible else "Eligible",
								"executionStatus": "NotAttemptedPreflightExcluded" if ineligible else "Succeeded",
								"sourceExtractionIdentity": cp24.ORIGINAL_IDENTITY}
		if name == "coverage_summary.csv.gz":
			for row in cls._table_rows("scope_inventory.csv.gz"):
				yield {"evidenceKind": "D01-experiment", "fixtureId": row["fixtureId"], "variantId": row["variantId"],
					"status": "scheduled-inventory", "evidenceJson": json.dumps(row), "sourceExtractionIdentity": cp24.ORIGINAL_IDENTITY}
			index = 0
			for mapping in cls._table_rows("source_variant_sensitivity.csv.gz"):
				index += 1
				state = "Ineligible" if mapping["eligibilityStatus"] == "Excluded" else "Succeeded"
				yield {"evidenceKind": "D02-configuration", "fixtureId": mapping["fixtureId"], "variantId": mapping["variantId"],
					"windowIdentifier": mapping["windowIdentifier"], "transformationIdentifier": mapping["transformationIdentifier"],
					"status": state, "evidenceJson": json.dumps(mapping), "sourceExtractionIdentity": cp24.ORIGINAL_IDENTITY}
			base = {"summaryStatus": "Available", "coverageDenominator": "1", "coverageNumerator": "1"}
			for index in range(84240):
				yield {"evidenceKind": "D08-aggregate", "fixtureId": "L01", "variantId": "baseline", "status": "Available",
					"numerator": "1", "denominator": "1", "evidenceJson": json.dumps(base), "sourceExtractionIdentity": cp24.ORIGINAL_IDENTITY}
			yield {"evidenceKind": "D08A-origin-association", "fixtureId": "L01", "variantId": "baseline",
				"status": "Available", "rowCount": "1937520", "sourceExtractionIdentity": cp24.ORIGINAL_IDENTITY}
		if name == "ideal_frequency_response.csv.gz":
			yield from cp24._frequency_rows()[0]
			return
		if name == "frozen_control_response.csv.gz":
			rows = []
			for family, component, period, amplitude in (("L04", "alternating period-2 component", 2, 2.0),
				("L05", "single period-20 component", 20, 4.0), ("L06", "period-18 component", 18, 3.0),
				("L06", "period-7 component", 7, 2.0), ("L10", "period-16 component", 16, 2.0),
				("L11", "period-20 component", 20, 3.0), ("L12", "period-18 component", 18, 3.0)):
				for transform, width in cp24.WIDTHS.items():
					response, phase_status, delay_status, delay, _ = cp24._frequency_response(width, 1 / period)
					rows.append({"recordType": "ideal-control", "fixtureId": family, "component": component,
						"periodObservations": str(period), "cyclesPerObservation": str(1 / period),
						"inputAmplitude": str(amplitude), "transformationIdentifier": transform, "widthObservations": str(width),
						"idealRealGain": str(response.real), "idealImaginaryGain": str(response.imag),
						"idealAmplitude": str(abs(response) * amplitude),
						"idealPhaseRadians": str(__import__("math").atan2(response.imag, response.real)) if abs(response) > 1e-12 else cp24.NULL,
						"idealPhaseDelayObservations": str(delay) if delay is not None else cp24.NULL,
						"idealPhaseStatus": phase_status, "phaseDelayStatus": delay_status})
			for family in ("L04", "L05", "L06", "L10", "L11", "L12"):
				identity = cp24.CP2_1_IDENTITY if family in {"L04", "L05", "L06"} else cp24.CP2_3_IDENTITY
				source = "CP2.1:analytical_expectation_checks.csv.gz" if identity == cp24.CP2_1_IDENTITY else "CP2.3:component_decomposition.csv.gz"
				for variant in cp24.VARIANTS:
					for window in cp24.WINDOWS:
						for transform in cp24.TRANSFORMS:
							rows.append({"recordType": "accepted-finite-window-summary", "fixtureId": family, "component": "family-level evidence",
								"transformationIdentifier": transform, "widthObservations": str(cp24.WIDTHS[transform]),
								"variantId": variant, "windowIdentifier": window, "evidenceDomain": "test-control",
								"acceptedFiniteSourceTable": source, "acceptedFiniteSourceIdentity": identity,
								"acceptedFiniteRowCount": "1", "acceptedFiniteStatusCountsJson": "{}", "acceptedFiniteDifferenceRange": "{}"})
			yield from rows
			return
		if name == "C03_agreement_summary.csv.gz":
			for predicate in ("endpoint", "stencil", "context", "numerical"):
				yield {"evidenceKind": "D11-predicate", "fixtureId": "L01", "variantId": "baseline",
					"supportRole": "pair-specific-supplementary", "predicate": predicate, "status": "Available",
					"rowCount": "1", "trueCount": "1", "falseCount": "0", "unestablishedCount": "0",
					"unavailableCount": "0", "notApplicableCount": "0", "failureCount": "0", "denominatorSum": "1",
					"pointEvidenceCountSum": "1", "sourceExtractionIdentity": cp24.D11_IDENTITY}
		return []

	def setUp(self) -> None:
		self.package = Path(tempfile.mkdtemp(prefix="cp2-4-package-") ) / "package"
		shutil.copytree(self.base_package, self.package)
		self.gate_patcher = mock.patch.object(cp24, "_verify_recorded_gate", return_value=None)
		self.gate_patcher.start()
		self.addCleanup(self.gate_patcher.stop)

	def _manifest(self) -> dict:
		return json.loads((self.package / "analysis_manifest.v1.json").read_text(encoding="utf-8"))

	def _save(self, manifest: dict, resign: bool = True, update_report: bool = True) -> None:
		material = manifest["identityMaterial"]
		if resign:
			for key in cp24.IDENTITY_MATERIAL_KEYS:
				manifest[key] = material[key]
			identity = cp24._identity(material)
			manifest["analysisIdentity"] = identity
			if update_report:
				report = self.package / cp24.REPORT_FILENAME
				content = f"Candidate `{identity}`; architectural acceptance is **not claimed**.\n".encode("utf-8")
				report.write_bytes(content)
				digest, size = cp24.sha256_file(report)
				manifest["report"].update({"sha256": digest, "bytes": size, "copySha256": digest, "copyBytes": size,
					"scientificReportAssociation": identity})
			manifest["reconciliationTotals"] = material["reconciliationTotals"]
		(self.package / "analysis_manifest.v1.json").write_text(json.dumps(manifest, sort_keys=True, indent=2) + "\n", encoding="utf-8")

	def _refresh_table_record(self, manifest: dict, name: str, refresh_decoded: bool = True) -> None:
		path = self.package / name
		record = next(row for row in manifest["identityMaterial"]["tables"] if row["path"] == name)
		record["sha256"], record["bytes"] = cp24.sha256_file(path)
		if refresh_decoded:
			with gzip.open(path, "rb") as stream:
				decoded = stream.read()
			record["contentSha256"] = hashlib.sha256(decoded).hexdigest()
			record["contentBytes"] = len(decoded)
		with gzip.open(path, "rt", encoding="utf-8", newline="") as stream:
			record["rowCount"] = sum(1 for _ in csv.DictReader(stream))

	def _rewrite_table(self, name: str, rows: list[dict], header: tuple[str, ...] | None = None) -> None:
		cp24._write_rows(self.package / name, header or cp24.TABLE_HEADERS[name], rows)

	def _verify(self) -> dict:
		return cp24._verify_package(self.package)

	def test_package_only_verification_reports_recorded_not_fresh_gate(self) -> None:
		result = self._verify()
		self.assertEqual("passed", result["packageIntegrity"])
		self.assertFalse(result["reportAssociated"])
		self.assertFalse(result["freshPrerequisiteVerificationPerformed"])
		self.assertEqual("recorded-evidence-validated-not-rerun", result["prerequisiteVerificationMode"])

	def test_complete_report_association_checks_exact_path_and_raw_bytes(self) -> None:
		result = cp24._verify_package(self.package, self.report_copy, report_associated=True)
		self.assertTrue(result["reportAssociated"])
		with self.assertRaisesRegex(ValueError, "exact manifest-bound"):
			cp24._verify_package(self.package, self.package / "wrong-report.md", report_associated=True)
		self.report_copy.write_bytes(b"different report bytes")
		with self.assertRaisesRegex(ValueError, "repository report copy raw bytes"):
			cp24._verify_package(self.package, self.report_copy, report_associated=True)

	def test_top_level_identity_material_tampering_is_rejected(self) -> None:
		manifest = self._manifest()
		manifest["candidateStatus"] = "accepted"
		self._save(manifest, resign=False)
		with self.assertRaisesRegex(ValueError, "top-level identity material"):
			self._verify()

	def test_identity_material_missing_and_extra_keys_are_rejected(self) -> None:
		for key, add in (("resources", False), ("unexpected", True)):
			with self.subTest(key=key):
				manifest = self._manifest()
				if add:
					manifest["identityMaterial"][key] = True
				else:
					del manifest["identityMaterial"][key]
				self._save(manifest, resign=False)
				with self.assertRaisesRegex(ValueError, "identity material fields"):
					self._verify()
				shutil.rmtree(self.package)
				shutil.copytree(self.base_package, self.package)

	def test_missing_extra_and_duplicate_artifact_inventory_are_rejected(self) -> None:
		(self.package / cp24.CHART_NAMES[0]).unlink()
		with self.assertRaisesRegex(ValueError, "artifact inventory"):
			self._verify()
		shutil.rmtree(self.package)
		shutil.copytree(self.base_package, self.package)
		(self.package / "unbound.txt").write_text("extra", encoding="utf-8")
		with self.assertRaisesRegex(ValueError, "extra artifacts"):
			self._verify()
		shutil.rmtree(self.package)
		shutil.copytree(self.base_package, self.package)
		manifest = self._manifest()
		manifest["identityMaterial"]["tables"][1]["path"] = manifest["identityMaterial"]["tables"][0]["path"]
		self._save(manifest)
		with self.assertRaisesRegex(ValueError, "table inventory"):
			self._verify()

	def test_raw_and_decoded_table_digest_mismatches_are_rejected(self) -> None:
		name = "family_profiles.csv.gz"
		with (self.package / name).open("ab") as stream:
			stream.write(b"tamper")
		with self.assertRaisesRegex(ValueError, "raw table digest"):
			self._verify()
		shutil.rmtree(self.package)
		shutil.copytree(self.base_package, self.package)
		manifest = self._manifest()
		path = self.package / name
		with gzip.open(path, "rt", encoding="utf-8", newline="") as stream:
			reader = csv.DictReader(stream)
			rows = list(reader)
		rows[0]["characterization"] += " altered"
		self._rewrite_table(name, rows)
		self._refresh_table_record(manifest, name, refresh_decoded=False)
		self._save(manifest)
		with self.assertRaisesRegex(ValueError, "decoded table digest"):
			self._verify()

	def test_schema_and_row_count_mismatch_are_rejected(self) -> None:
		name = "family_profiles.csv.gz"
		manifest = self._manifest()
		manifest["identityMaterial"]["tables"][1]["rowCount"] += 1
		self._save(manifest)
		with self.assertRaisesRegex(ValueError, "row count mismatch"):
			self._verify()
		shutil.rmtree(self.package)
		shutil.copytree(self.base_package, self.package)
		manifest = self._manifest()
		self._rewrite_table(name, [], header=("wrong",))
		self._refresh_table_record(manifest, name)
		self._save(manifest)
		with self.assertRaisesRegex(ValueError, "schema/header mismatch"):
			self._verify()

	def test_chart_source_binding_is_exact(self) -> None:
		manifest = self._manifest()
		manifest["identityMaterial"]["charts"][0]["sourceTables"] = ["coverage_summary.csv.gz"]
		self._save(manifest)
		with self.assertRaisesRegex(ValueError, "chart source binding"):
			self._verify()

	def test_reconciliation_and_predicate_denominator_mismatch_are_rejected(self) -> None:
		manifest = self._manifest()
		manifest["identityMaterial"]["reconciliationTotals"]["successfulConfigurations"] += 1
		self._save(manifest)
		with self.assertRaisesRegex(ValueError, "reconciliation totals"):
			self._verify()
		shutil.rmtree(self.package)
		shutil.copytree(self.base_package, self.package)
		manifest = self._manifest()
		name = "C03_agreement_summary.csv.gz"
		with gzip.open(self.package / name, "rt", encoding="utf-8", newline="") as stream:
			rows = list(csv.DictReader(stream))
		rows[0]["denominatorSum"] = "0"
		self._rewrite_table(name, rows)
		self._refresh_table_record(manifest, name)
		self._save(manifest)
		with self.assertRaisesRegex(ValueError, "predicate denominator"):
			self._verify()

	def test_unsafe_artifact_path_is_rejected(self) -> None:
		manifest = self._manifest()
		manifest["identityMaterial"]["tables"][0]["path"] = "../outside.csv.gz"
		self._save(manifest)
		with self.assertRaisesRegex(ValueError, "table inventory"):
			self._verify()

	def test_report_copy_path_and_manifest_copy_path_are_rejected(self) -> None:
		manifest = self._manifest()
		manifest["report"]["copyRelativePath"] = "Aetherion/docs/other.md"
		self._save(manifest, resign=False)
		with self.assertRaisesRegex(ValueError, "report path or identity"):
			self._verify()

	def test_fresh_prerequisite_claim_is_not_confused_with_recorded_gate(self) -> None:
		gate = {"freshPrerequisiteVerificationPerformed": False,
			"prerequisiteVerificationMode": "recorded-evidence-validated-not-rerun"}
		self.gate_patcher.stop()
		with self.assertRaisesRegex(ValueError, "freshly executed prerequisite"):
			cp24._verify_recorded_gate(gate)
		self.gate_patcher.start()

	def test_recorded_gate_validation_wraps_prerequisite_verifier_result(self) -> None:
		from Aetherion.research.cp2_3 import analysis as cp23
		result = {"d01": "recorded", "verificationSeconds": 1.0}
		gate = {"freshPrerequisiteVerificationPerformed": True,
			"prerequisiteVerificationMode": "freshly-executed-and-recorded",
			"d01D10Identity": cp24.ORIGINAL_IDENTITY, "d11Identity": cp24.D11_IDENTITY,
			"cp2_1Identity": cp24.CP2_1_IDENTITY, "cp2_1R1Identity": cp24.CP2_1_R1_IDENTITY,
			"cp2_2Identity": cp24.CP2_2_IDENTITY, "cp2_2R1Identity": cp24.CP2_2_R1_IDENTITY,
			"cp2_3Identity": cp24.CP2_3_IDENTITY, "cp2_3ManifestSha256": cp24.CP2_3_MANIFEST_SHA256,
			"gatesPassed": True, "inventoryTotals": dict(cp24.EXPECTED_TOTALS),
			"prerequisiteVerifierResult": result,
			"cp2_3Verification": {"analysisIdentity": cp24.CP2_3_IDENTITY,
				"manifestSha256": cp24.CP2_3_MANIFEST_SHA256, "verificationMode": "accepted-complete",
				"acceptedComplete": True, "repositoryReportCopyVerified": True}}
		self.gate_patcher.stop()
		try:
			with mock.patch.object(cp23, "_validate_recorded_prerequisite_verification") as validate:
				cp24._verify_recorded_gate(gate)
			validate.assert_called_once_with({"verification": result})
		finally:
			self.gate_patcher.start()

	def test_finite_control_summary_keeps_each_accepted_source_association(self) -> None:
		cp21 = self.temp_root / "cp2-1-controls"
		cp23 = self.temp_root / "cp2-3-controls"
		cp21.mkdir()
		cp23.mkdir()
		inputs = (
			(cp21 / "analytical_expectation_checks.csv.gz",
				("fixtureId", "variantId", "transformationIdentifier", "windowIdentifier", "quantity", "classification", "expected", "observed", "signedDifference", "acceptedTolerance"),
				{"fixtureId": "L04", "variantId": "baseline", "transformationIdentifier": "E01", "windowIdentifier": "W02",
					"quantity": "value", "classification": "Consistent with analytical expectation", "expected": "1",
					"observed": "1", "signedDifference": "0", "acceptedTolerance": "0.01"}),
			(cp23 / "component_decomposition.csv.gz",
				("fixtureId", "variantId", "transformationIdentifier", "windowIdentifier", "domain", "status", "actualTotal", "componentSum", "signedDifference", "acceptedTolerance"),
				{"fixtureId": "L10", "variantId": "baseline", "transformationIdentifier": "E01", "windowIdentifier": "W02",
					"domain": "component-sum", "status": "directly-consistent", "actualTotal": "2",
					"componentSum": "2", "signedDifference": "0", "acceptedTolerance": "0.01"}),
		)
		for path, fields, row in inputs:
			with gzip.open(path, "wt", encoding="utf-8", newline="") as stream:
				writer = csv.DictWriter(stream, fieldnames=fields, lineterminator="\n")
				writer.writeheader()
				writer.writerow(row)
		rows, _ = cp24._control_rows(cp21, cp23)
		sources = {row["fixtureId"]: row["acceptedFiniteSourceTable"] for row in rows
			if row["recordType"] == "accepted-finite-window-summary"}
		self.assertEqual("CP2.1:analytical_expectation_checks.csv.gz", sources["L04"])
		self.assertEqual("CP2.3:component_decomposition.csv.gz", sources["L10"])


if __name__ == "__main__":
	unittest.main()
