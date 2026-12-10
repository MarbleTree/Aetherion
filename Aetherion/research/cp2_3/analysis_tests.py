import copy
import csv
import gzip
import hashlib
import json
import tempfile
import unittest
from decimal import Decimal
from pathlib import Path
from unittest.mock import patch

from Aetherion.research.cp2_3 import analysis as cp23


class CP2ThreeVerifierTests(unittest.TestCase):
	TABLES = (
		"scope_inventory.csv.gz", "analytical_waveform_checks.csv.gz", "analytical_check_summary.csv.gz",
		"component_decomposition.csv.gz", "L12_event_response_waveforms.csv.gz",
	)
	HEADERS = {
		"scope_inventory.csv.gz": ["fixtureId", "variantId", "sourceChecksumSha256", "datasetFingerprint",
			"manifestIdentity", "scheduledOrigins", "configurationSlots", "eligibleConfigurations",
			"attemptedConfigurations", "successfulConfigurations", "ineligibleConfigurations",
			"failedConfigurations", "aggregateRecords", "aggregateOriginAssociations"],
		"analytical_waveform_checks.csv.gz": ["fixtureId", "variantId", "windowIdentifier",
			"transformationIdentifier", "domain", "classification"],
		"analytical_check_summary.csv.gz": ["fixtureId", "variantId", "windowIdentifier",
			"transformationIdentifier", "domain", "expected", "evaluated", "directlyConsistent",
			"qualifiedConsistent", "notApplicable", "unavailable", "unexpected"],
		"component_decomposition.csv.gz": ["status"],
		"L12_event_response_waveforms.csv.gz": ["status"],
	}
	SCOPE_ROW = {
		"fixtureId": "L10", "variantId": "baseline", "sourceChecksumSha256": "a" * 64,
		"datasetFingerprint": "synthetic-dataset-fingerprint", "manifestIdentity": "synthetic-source-manifest-v1",
		"scheduledOrigins": "1", "configurationSlots": "1", "eligibleConfigurations": "1",
		"attemptedConfigurations": "1", "successfulConfigurations": "1", "ineligibleConfigurations": "0",
		"failedConfigurations": "0", "aggregateRecords": "1", "aggregateOriginAssociations": "1",
	}

	def setUp(self):
		self.expected_totals = {
			"experiments": 1, "scheduledOrigins": 1, "configurationSlots": 1,
			"eligibleConfigurations": 1, "attemptedConfigurations": 1, "successfulConfigurations": 1,
			"ineligibleConfigurations": 0, "failedConfigurations": 0, "aggregateRecords": 1,
			"aggregateOriginAssociations": 1,
		}
		header_hashes = {name: hashlib.sha256(cp23.canonical_json(header).encode("utf-8")).hexdigest()
			for name, header in self.HEADERS.items()}
		self._patch("TABLE_NAMES", self.TABLES)
		self._patch("TABLE_ROW_COUNTS", {name: 1 for name in self.TABLES})
		self._patch("TABLE_HEADER_SHA256", header_hashes)
		self._patch("CHART_NAMES", ("synthetic.png",))
		self._patch("CHART_SOURCES", {"synthetic.png": ["analytical_waveform_checks.csv.gz"]})
		self._patch("FIXTURES", ("L10",))
		self._patch("VARIANTS", ("baseline",))
		self._patch("WINDOWS", ("W01",))
		self._patch("TRANSFORMS", ("E01",))
		self._patch("EXPECTED_TOTALS", self.expected_totals)
		self._temporary_roots = []

	def _patch(self, name, value):
		patcher = patch.object(cp23, name, value)
		patcher.start()
		self.addCleanup(patcher.stop)

	def _new_package(self):
		temporary = tempfile.TemporaryDirectory()
		self.addCleanup(temporary.cleanup)
		root = Path(temporary.name)
		package = root / "package"
		package.mkdir()
		research = root / "research"
		research.mkdir()
		expectation_path = root / cp23.EXPECTATIONS_PATH
		expectation_path.parent.mkdir(parents=True)
		expectation_path.write_bytes(b"synthetic frozen expectations\n")
		self._patch("REPO_ROOT", root)
		self._patch("RESEARCH_DIR", research)
		schema = {
			"schema": "aetherion.a2.long-history-cp2-3-mixed-irregular-analysis.v1",
			"schemaVersion": 1, "identitySchema": cp23.IDENTITY_SCHEMA,
			"acceptedInputs": cp23.ACCEPTED_INPUT_IDENTITIES,
			"tables": list(self.TABLES), "charts": ["synthetic.png"],
		}
		schema_path = research / "analysis_schema.v1.json"
		schema_path.write_text(json.dumps(schema, sort_keys=True), encoding="utf-8")

		waveform = {"fixtureId": "L10", "variantId": "baseline", "windowIdentifier": "W01",
			"transformationIdentifier": "E01", "domain": "Levels", "classification": "directly-consistent"}
		summary = {"fixtureId": "L10", "variantId": "baseline", "windowIdentifier": "W01",
			"transformationIdentifier": "E01", "domain": "Levels", "expected": "1", "evaluated": "1",
			"directlyConsistent": "1", "qualifiedConsistent": "0", "notApplicable": "0",
			"unavailable": "0", "unexpected": "0"}
		rows_by_table = {
			"scope_inventory.csv.gz": [self.SCOPE_ROW],
			"analytical_waveform_checks.csv.gz": [waveform],
			"analytical_check_summary.csv.gz": [summary],
			"component_decomposition.csv.gz": [{"status": "directly-consistent"}],
			"L12_event_response_waveforms.csv.gz": [{"status": "directly-consistent"}],
		}
		table_records = []
		for name in self.TABLES:
			plain = (",".join(self.HEADERS[name]) + "\n").encode("utf-8")
			if rows_by_table[name]:
				from io import StringIO
				buffer = StringIO(newline="")
				writer = csv.DictWriter(buffer, fieldnames=self.HEADERS[name], lineterminator="\n")
				writer.writeheader()
				writer.writerows(rows_by_table[name])
				plain = buffer.getvalue().encode("utf-8")
			compressed = gzip.compress(plain, mtime=0)
			(package / name).write_bytes(compressed)
			table_records.append({"path": name, "sha256": hashlib.sha256(compressed).hexdigest(),
				"bytes": len(compressed), "contentSha256": hashlib.sha256(plain).hexdigest(),
				"contentBytes": len(plain), "rowCount": len(rows_by_table[name])})
		chart_bytes = b"synthetic PNG fixture"
		(package / "synthetic.png").write_bytes(chart_bytes)
		chart = {"path": "synthetic.png", "sha256": hashlib.sha256(chart_bytes).hexdigest(),
			"bytes": len(chart_bytes), "environmentDependent": True,
			"sourceTables": ["analytical_waveform_checks.csv.gz"]}

		dataset_rows = [{"path": f"D01_synthetic_{i}.csv", "sha256": f"{i:064x}",
			"rowCount": 1 if i < 10 else 2617580,
			"bytes": 1 if i < 10 else 1509068508} for i in range(11)]
		verification = {
			"d01": {
				"acceptedLedgerSha256": "1" * 64, "acceptedStudyIdentity": "synthetic-study-identity",
			"datasetBytes": 1509068518, "datasetCount": 11, "datasetRows": 2617590,
				"datasets": dataset_rows, "elapsedSeconds": 1.0, "experimentCount": 45,
				"inputManifestCount": 45, "inputSegmentDescriptorCount": 1125,
				"peakObservedWorkingSetBytes": 1, "readOnly": True,
				"verificationImplementationSha256": "2" * 64,
				"verificationSchema": "aetherion.a2.long-history-scientific-extraction-verification.v1",
				"verificationSchemaVersion": 1, "verifiedExtractionIdentity": cp23.ORIGINAL_IDENTITY,
			},
			"d11": {
				"acceptedComplete": True, "acceptedD06RowsReconciled": 99360,
				"agreementExtractionIdentity": cp23.D11_IDENTITY, "datasetBytes": 73246551,
				"derivationImplementationSha256": "3" * 64, "elapsedSeconds": 1.0,
				"originalExtractionIdentity": cp23.ORIGINAL_IDENTITY, "readOnly": True, "rowCount": 99360,
				"selectedExperimentCount": 45, "verificationImplementationSha256": "4" * 64,
				"verificationMode": "accepted-complete",
				"verificationSchema": "aetherion.a2.long-history-c03-agreement-verification.v1",
			},
			"cp2_1": {"acceptedInputsVerified": True, "analysisIdentity": cp23.CP2_1_IDENTITY,
				"chartCount": 11, "tableCount": 20},
			"cp2_1_r1": {"acceptedComplete": True, "chartCount": 2,
				"refinementIdentity": cp23.CP2_1_R1_IDENTITY, "tableCount": 6},
			"cp2_2": {"acceptedInputsVerified": True, "analysisIdentity": cp23.CP2_2_IDENTITY,
				"chartCount": 12, "expectedChecks": 2893122, "tableCount": 25, "unexpectedChecks": 0},
			"cp2_2_r1": {"acceptedComplete": True, "chartCount": 5,
				"identityVerification": "accepted-package", "refinementIdentity": cp23.CP2_2_R1_IDENTITY,
				"tableCount": 7, "transientCellCount": 60},
			"verificationSeconds": 1.0,
		}
		accepted_inputs = {**cp23.ACCEPTED_INPUT_IDENTITIES, "verification": verification}
		selected_sources = [{"fixtureId": "L10", "variantId": "baseline",
			"sourceChecksumSha256": self.SCOPE_ROW["sourceChecksumSha256"],
			"datasetFingerprint": self.SCOPE_ROW["datasetFingerprint"],
			"manifestIdentity": self.SCOPE_ROW["manifestIdentity"]}]
		resources = {"verificationSeconds": 1.0, "analysisElapsedSeconds": 1.0,
			"chartGenerationElapsedSeconds": 1.0, "d09QueryCalls": 0, "d09SegmentReads": 0,
			"peakObservedWorkingSetBytes": 1,
			"tableBytes": sum(record["bytes"] for record in table_records),
			"tableContentBytes": sum(record["contentBytes"] for record in table_records),
			"chartBytes": len(chart_bytes), "outputStorageConfigurable": True}
		material = {
			"schema": cp23.SCHEMA, "schemaVersion": 1,
			"implementation": {"revision": "1" * 40, "branch": "draft/A2.1.2.2a.3.3-CP2.3",
				"workingTree": "clean", "expectationsRevision": cp23.EXPECTATIONS_REVISION,
				"files": [{"path": name, "sha256": "5" * 64, "bytes": 1} for name in (
					"Aetherion/research/cp2_3/analysis.py", "Aetherion/research/cp2_3/analysis_schema.v1.json",
					"Aetherion/research/cp2_3/analysis_tests.py")], "pythonVersion": "3.synthetic", "platform": "synthetic"},
			"analysisSchema": {"path": schema_path.name, "sha256": hashlib.sha256(schema_path.read_bytes()).hexdigest(),
				"bytes": schema_path.stat().st_size},
			"expectations": {"path": cp23.EXPECTATIONS_PATH, "revision": cp23.EXPECTATIONS_REVISION,
				"sha256": hashlib.sha256(expectation_path.read_bytes()).hexdigest(), "bytes": expectation_path.stat().st_size},
			"acceptedInputs": accepted_inputs,
			"selectedExperimentInventory": [self.SCOPE_ROW],
			"selectedExperimentInventorySha256": hashlib.sha256(
				cp23.canonical_json([self.SCOPE_ROW]).encode("utf-8")).hexdigest(),
			"sourceEvidence": {
				"frozenFixtureManifest": {"path": "long_history_frozen_fixture_manifest.v1.json", "sha256": "6" * 64, "bytes": 1},
				"boundSourceManifest": {"path": "long_history_source_manifest.v1.json", "sha256": "7" * 64, "bytes": 1},
				"sessionCalendar": {"path": "long_history_session_dates.txt", "sha256": "8" * 64, "bytes": 1},
			},
			"selectedSourceIdentities": selected_sources,
			"selection": {"fixtures": ["L10"], "variants": ["baseline"], "windows": ["W01"],
				"transformations": ["E01"],
				"originRule": "all 23 scheduled origins in accepted tables; bounded D09 terminal, event, and actual boundary origins",
				"eventResponseCells": 24, "toleranceAbsolute": cp23.TOL_ABS, "toleranceRelative": cp23.TOL_REL},
			"reconciliationTotals": self.expected_totals, "tables": table_records, "charts": [chart],
			"analyticalChecks": {"waveformExpected": 1, "waveformEvaluated": 1, "unexpected": 0,
				"componentDecompositionRows": 1, "componentUnexpected": 0,
				"eventResponseRows": 1, "eventUnexpected": 0}, "resources": resources,
		}
		manifest = {**copy.deepcopy(material), "identityMaterial": material,
			"analysisIdentity": cp23._identity(material),
			"report": {"path": cp23.REPORT_FILENAME, "sha256": "0" * 64, "bytes": 1,
				"copyRelativePath": f"Aetherion/docs/{cp23.REPORT_FILENAME}", "copySha256": "0" * 64,
				"copyBytes": 1, "scientificReportAssociation": ""},
			"deterministicTablesVersusPng": "table content is deterministic; PNG byte encoding is environment-dependent"}
		self._finalize_package(package, root, manifest)
		return root, package, root / "Aetherion" / "docs" / cp23.REPORT_FILENAME

	def _finalize_package(self, package, root, manifest):
		material = manifest["identityMaterial"]
		for key in cp23.IDENTITY_MATERIAL_KEYS:
			manifest[key] = copy.deepcopy(material[key])
		manifest["analysisIdentity"] = cp23._identity(material)
		report_text = f"# Synthetic verifier report\n\n**Analysis identity:** `{manifest['analysisIdentity']}`\n"
		report_path = package / cp23.REPORT_FILENAME
		report_path.write_text(report_text, encoding="utf-8", newline="\n")
		report_bytes = report_path.read_bytes()
		digest = hashlib.sha256(report_bytes).hexdigest()
		manifest["report"].update({"path": cp23.REPORT_FILENAME, "sha256": digest, "bytes": len(report_bytes),
			"copyRelativePath": f"Aetherion/docs/{cp23.REPORT_FILENAME}", "copySha256": digest,
			"copyBytes": len(report_bytes), "scientificReportAssociation": manifest["analysisIdentity"]})
		copy_path = root / "Aetherion" / "docs" / cp23.REPORT_FILENAME
		copy_path.parent.mkdir(parents=True, exist_ok=True)
		copy_path.write_bytes(report_bytes)
		(package / "analysis_manifest.v1.json").write_text(json.dumps(manifest, sort_keys=True), encoding="utf-8")

	def _verify_synthetic_package(self, package, report_copy=None, accepted_complete=False):
		manifest_path = package / "analysis_manifest.v1.json"
		manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
		return cp23._verify_package(package, report_copy, accepted_complete,
			expected_identity=manifest["analysisIdentity"],
			expected_manifest_sha256=hashlib.sha256(manifest_path.read_bytes()).hexdigest())

	def test_package_only_and_accepted_complete_status_are_distinct(self):
		root, package, report_copy = self._new_package()
		package_result = self._verify_synthetic_package(package)
		self.assertEqual(package_result["verificationMode"], "package-only")
		self.assertFalse(package_result["acceptedComplete"])
		self.assertFalse(package_result["repositoryReportCopyVerified"])
		self.assertTrue(package_result["recordedPrerequisiteVerificationValidated"])
		self.assertFalse(package_result["freshPrerequisiteVerificationPerformed"])
		self.assertEqual(package_result["identityVerification"], "accepted-package")
		self.assertTrue(package_result["acceptedPackageIdentityPinned"])
		self.assertTrue(package_result["acceptedManifestDigestPinned"])
		complete_result = self._verify_synthetic_package(package, report_copy, accepted_complete=True)
		self.assertEqual(complete_result["verificationMode"], "accepted-complete")
		self.assertTrue(complete_result["acceptedComplete"])
		self.assertTrue(complete_result["repositoryReportCopyVerified"])
		self.assertFalse(complete_result["freshPrerequisiteVerificationPerformed"])

	def test_accepted_complete_requires_report_copy(self):
		_, package, _ = self._new_package()
		with self.assertRaisesRegex(ValueError, "requires the manifest-bound report copy"):
			self._verify_synthetic_package(package, accepted_complete=True)

	def test_pinned_accepted_package_identity_and_manifest_digest_are_enforced(self):
		_, package, _ = self._new_package()
		manifest_path = package / "analysis_manifest.v1.json"
		manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
		with self.assertRaisesRegex(ValueError, "accepted-package identity mismatch"):
			cp23._verify_package(package, expected_identity=cp23.ACCEPTED_CP2_3_IDENTITY,
				expected_manifest_sha256=None)
		with self.assertRaisesRegex(ValueError, "accepted-package manifest SHA-256 mismatch"):
			cp23._verify_package(package, expected_identity=manifest["analysisIdentity"],
				expected_manifest_sha256=cp23.ACCEPTED_CP2_3_MANIFEST_SHA256)

	def test_top_level_identity_must_match_identity_material(self):
		_, package, _ = self._new_package()
		manifest_path = package / "analysis_manifest.v1.json"
		manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
		manifest["acceptedInputs"]["cp2_1AnalysisIdentity"] = "inconsistent"
		manifest_path.write_text(json.dumps(manifest), encoding="utf-8")
		with self.assertRaisesRegex(ValueError, "top-level acceptedInputs differs"):
			self._verify_synthetic_package(package)

	def test_missing_or_malformed_identity_material_is_rejected(self):
		for mutation in ("missing", "malformed"):
			with self.subTest(mutation=mutation):
				_, package, _ = self._new_package()
				manifest_path = package / "analysis_manifest.v1.json"
				manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
				if mutation == "missing":
					del manifest["identityMaterial"]["selection"]
					manifest_path.write_text(json.dumps(manifest), encoding="utf-8")
					error = "identity material fields are missing"
				else:
					manifest["identityMaterial"]["selection"] = []
					self._finalize_package(package, package.parent, manifest)
					error = "selection contract fields are missing"
				with self.assertRaisesRegex(ValueError, error):
					self._verify_synthetic_package(package)

	def test_missing_or_altered_report_copy_is_rejected(self):
		for alter in ("missing", "altered"):
			with self.subTest(alter=alter):
				_, package, report_copy = self._new_package()
				if alter == "missing":
					report_copy.unlink()
				else:
					report_copy.write_bytes(report_copy.read_bytes() + b"altered")
				with self.assertRaisesRegex(ValueError, "report-copy raw-byte identity mismatch"):
					self._verify_synthetic_package(package, report_copy, accepted_complete=True)

	def test_incorrect_report_copy_association_is_rejected(self):
		root, package, report_copy = self._new_package()
		manifest_path = package / "analysis_manifest.v1.json"
		manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
		manifest["report"]["copyRelativePath"] = "Aetherion/docs/elsewhere.md"
		manifest_path.write_text(json.dumps(manifest), encoding="utf-8")
		with self.assertRaisesRegex(ValueError, "report associations are inconsistent"):
			self._verify_synthetic_package(package, report_copy, accepted_complete=True)

	def test_duplicate_table_and_chart_entries_are_rejected(self):
		for inventory in ("tables", "charts"):
			with self.subTest(inventory=inventory):
				_, package, _ = self._new_package()
				manifest_path = package / "analysis_manifest.v1.json"
				manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
				manifest["identityMaterial"][inventory].append(copy.deepcopy(manifest["identityMaterial"][inventory][0]))
				self._finalize_package(package, package.parent, manifest)
				with self.assertRaisesRegex(ValueError, "inventory is incomplete|inventory is missing, duplicated"):
					self._verify_synthetic_package(package)

	def test_missing_required_artifact_is_rejected(self):
		_, package, _ = self._new_package()
		manifest_path = package / "analysis_manifest.v1.json"
		manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
		manifest["identityMaterial"]["tables"].pop()
		self._finalize_package(package, package.parent, manifest)
		with self.assertRaisesRegex(ValueError, "table inventory is incomplete"):
			self._verify_synthetic_package(package)

	def test_invalid_table_path_and_header_are_rejected(self):
		for mutation in ("path", "header"):
			with self.subTest(mutation=mutation):
				_, package, _ = self._new_package()
				manifest_path = package / "analysis_manifest.v1.json"
				manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
				if mutation == "path":
					manifest["identityMaterial"]["tables"][0]["path"] = "../scope_inventory.csv.gz"
					self._finalize_package(package, package.parent, manifest)
					error = "table inventory is missing, duplicated, or out of schema order"
				else:
					table_path = package / "scope_inventory.csv.gz"
					plain = gzip.decompress(table_path.read_bytes())
					first_line, remaining = plain.split(b"\n", 1)
					changed_header = b"variantId,fixtureId," + first_line.split(b",", 2)[2]
					changed_plain = changed_header + b"\n" + remaining
					compressed = gzip.compress(changed_plain, mtime=0)
					table_path.write_bytes(compressed)
					record = manifest["identityMaterial"]["tables"][0]
					record.update({"sha256": hashlib.sha256(compressed).hexdigest(), "bytes": len(compressed),
						"contentSha256": hashlib.sha256(changed_plain).hexdigest(), "contentBytes": len(changed_plain)})
					resources = manifest["identityMaterial"]["resources"]
					resources["tableBytes"] = sum(item["bytes"] for item in manifest["identityMaterial"]["tables"])
					resources["tableContentBytes"] = sum(item["contentBytes"] for item in manifest["identityMaterial"]["tables"])
					self._finalize_package(package, package.parent, manifest)
					error = "table schema/header mismatch"
				with self.assertRaisesRegex(ValueError, error):
					self._verify_synthetic_package(package)

	def test_invalid_chart_source_association_is_rejected(self):
		_, package, _ = self._new_package()
		manifest_path = package / "analysis_manifest.v1.json"
		manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
		manifest["identityMaterial"]["charts"][0]["sourceTables"] = ["missing.csv.gz"]
		self._finalize_package(package, package.parent, manifest)
		with self.assertRaisesRegex(ValueError, "chart source association"):
			self._verify_synthetic_package(package)

	def test_incorrect_artifact_digest_and_row_count_are_rejected(self):
		for field, value, message in (("sha256", "0" * 64, "table raw digest/size mismatch"),
									  ("rowCount", 2, "structural table count differs")):
			with self.subTest(field=field):
				_, package, _ = self._new_package()
				manifest_path = package / "analysis_manifest.v1.json"
				manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
				manifest["identityMaterial"]["tables"][0][field] = value
				self._finalize_package(package, package.parent, manifest)
				with self.assertRaisesRegex(ValueError, message):
					self._verify_synthetic_package(package)

	def test_missing_or_inconsistent_prerequisite_verification_is_rejected(self):
		for mutation in ("missing", "inconsistent"):
			with self.subTest(mutation=mutation):
				_, package, _ = self._new_package()
				manifest_path = package / "analysis_manifest.v1.json"
				manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
				if mutation == "missing":
					del manifest["identityMaterial"]["acceptedInputs"]["verification"]["d01"]
				else:
					manifest["identityMaterial"]["acceptedInputs"]["verification"]["d11"]["acceptedD06RowsReconciled"] = 0
				self._finalize_package(package, package.parent, manifest)
				with self.assertRaises(ValueError):
					self._verify_synthetic_package(package)

	def test_inconsistent_analytical_verification_summary_is_rejected(self):
		_, package, _ = self._new_package()
		manifest_path = package / "analysis_manifest.v1.json"
		manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
		manifest["identityMaterial"]["analyticalChecks"]["unexpected"] = 1
		self._finalize_package(package, package.parent, manifest)
		with self.assertRaisesRegex(ValueError, "analytical verification summary differs"):
			self._verify_synthetic_package(package)


class CP2ThreeAnalysisTests(unittest.TestCase):
	def test_frozen_component_formulas_reconstruct_known_rows(self):
		expected = {
			"L10": (Decimal("136.414214"), {"baseline": Decimal(120), "trend": Decimal("15.00"),
					"periodic": Decimal("1.414214")}),
			"L11": (Decimal("130.930000"), {"baseline": Decimal(125), "irregular": Decimal("5.93")}),
			"L12": (Decimal("138.868076"), {"baseline": Decimal(110), "trend": Decimal("12.00"),
					"periodic": Decimal("2.598076"), "irregular": Decimal("2.27"), "event150": Decimal(12)}),
			"L13": (Decimal("139.21"), {"baseline": Decimal(140), "irregular": Decimal("-0.79")}),
		}
		for fixture, (total, components) in expected.items():
			actual = cp23._component_values(fixture, 150)
			self.assertEqual(actual, {name: components.get(name, Decimal(0)) for name in cp23.COMPONENTS})
			self.assertEqual(sum(actual.values(), Decimal(0)), total)

	def test_deterministic_irregular_components_are_bounded_and_fixture_scoped(self):
		sequences = {
			"L11": cp23._xorshift_values(0xD1D1D1D1, 512, 2001, 1000),
			"L12": cp23._xorshift_values(0x1D0A11CE, 512, 2001, 1000),
			"L13": cp23._xorshift_values(0xA21D1D1D, 512, 601, 300),
		}
		bounds = {"L11": 1000, "L12": 1000, "L13": 300}
		for fixture, values in sequences.items():
			self.assertEqual(len(values), 512)
			self.assertTrue(all(-bounds[fixture] <= value <= bounds[fixture] for value in values))
			for ordinal in (0, 149, 511):
				self.assertEqual(cp23._component_values(fixture, ordinal)["irregular"],
								 Decimal(values[ordinal]) / 100)

	def test_source_coordinate_mapping_preserves_compressed_gap_and_delayed_row(self):
		self.assertEqual(cp23.source_mapping(179, "compressed-d180"), (181, 179))
		self.assertEqual(cp23.source_mapping(180, "compressed-d180"), (None, None))
		self.assertEqual(cp23.source_mapping(181, "compressed-d180"), (182, 180))
		self.assertEqual(cp23.source_mapping(249, "delayed-d249"), (251, 249))
		self.assertEqual(cp23.source_mapping(249, "baseline"), (251, 249))

	def test_frozen_event_annotations_match_accepted_d10_event_types(self):
		dates = [f"date-{ordinal}" for ordinal in range(300)]
		rows = []
		for fixture in cp23.FIXTURES:
			for variant in cp23.VARIANTS:
				if variant == "compressed-d180":
					rows.append({"fixtureId": fixture, "variantId": variant,
						"eventType": "missing-scheduled-observation", "scheduledEventOrdinal": "180",
						"eventDate": dates[180], "eventMagnitude": cp23.NULL,
						"eventMagnitudeUnit": cp23.NULL,
						"annotationSource": "frozen compressed-d180 variant definition"})
				if variant == "delayed-d249":
					rows.append({"fixtureId": fixture, "variantId": variant,
						"eventType": "delayed-availability", "scheduledEventOrdinal": "249",
						"eventDate": dates[249], "eventMagnitude": cp23.NULL,
						"eventMagnitudeUnit": cp23.NULL,
						"annotationSource": "frozen delayed-d249 source definition"})
				if fixture == "L12":
					for ordinal, magnitude in ((150, "12"), (163, "-8")):
						rows.append({"fixtureId": fixture, "variantId": variant,
							"eventType": "additive-shock", "scheduledEventOrdinal": str(ordinal),
							"eventDate": dates[ordinal], "eventMagnitude": magnitude,
							"eventMagnitudeUnit": "source-value", "annotationSource": "frozen fixture formula"})
		validated = cp23._validate_annotations(rows, dates)
		self.assertEqual(len(validated), 14)
		self.assertEqual(sum(row["eventType"] == "additive-shock" for row in validated), 6)

	def test_ideal_periodic_response_has_declared_delay_and_identity(self):
		rows = cp23._periodic_reference_rows()
		by_key = {(row["fixtureId"], row["transformationIdentifier"]): row for row in rows}
		self.assertEqual(len(rows), 12)
		self.assertEqual(float(by_key[("L10", "E01")]["idealAmplitudeMultiplier"]), 1.0)
		self.assertEqual(float(by_key[("L10", "E01")]["idealPhaseDelayObservations"]), 0.0)
		self.assertAlmostEqual(float(by_key[("L11", "E04")]["idealPhaseDelayObservations"]), 2.0)
		self.assertLess(float(by_key[("L10", "E04")]["idealAmplitudeMultiplier"]), 1.0)

	def test_linear_component_exact_trailing_mean_displacement(self):
		for slope in (Decimal("0.10"), Decimal("0.08")):
			for width in (2, 3, 5):
				operands = [Decimal(100) + slope * ordinal for ordinal in range(10 - width + 1, 11)]
				sma = sum(operands, Decimal(0)) / width
				endpoint = Decimal(100) + slope * 10
				self.assertEqual(sma - endpoint, -slope * Decimal(width - 1) / 2)
				self.assertEqual(endpoint - sma, slope * Decimal(width - 1) / 2)

	def test_impulse_component_response_is_distinct_by_domain(self):
		self.assertEqual(cp23._ideal_impulse(12.0, 3, 0, "Levels"), 4.0)
		self.assertEqual(cp23._ideal_impulse(12.0, 3, 0, "EndpointAlignedResiduals"), 8.0)
		self.assertEqual(cp23._ideal_impulse(12.0, 3, 0, "FirstDifferences"), 4.0)
		self.assertEqual(cp23._ideal_impulse(12.0, 3, 0, "SecondDifferences"), 4.0)
		self.assertEqual(cp23._ideal_impulse(12.0, 3, 3, "Levels"), 0.0)

	def test_actual_origin_bracketing_never_invents_an_origin(self):
		origins = [{"scheduleOrdinal": str(i), "scheduledSessionOrdinal": str(value)}
				   for i, value in enumerate((140, 167, 209, 230))]
		brackets = cp23._bracket_origins(origins, 180)
		self.assertEqual([(row["scheduleOrdinal"], side) for row, side in brackets],
						 [("1", "predecessor"), ("2", "successor")])
		self.assertEqual(cp23._bracket_origins(origins, 167), [(origins[1], "at")])

	def test_numeric_tolerance_is_not_replaced_by_source_rounding_bound(self):
		actual, expected = 100.0, 100.0 + 1.01e-8
		tolerance = cp23.TOL_ABS + cp23.TOL_REL * max(abs(actual), abs(expected))
		self.assertGreater(tolerance, 0)
		self.assertGreater(abs(actual - expected), tolerance)
		self.assertGreater(0.500001e-6, tolerance)

	def test_component_row_records_additive_reference_and_exact_tolerance(self):
		origin = {"scheduleOrdinal": "4", "scheduledSessionOrdinal": "20"}
		terms = {"baseline": 3.0, "trend": 0.25, "periodic": -0.5,
				 "irregular": 0.75, "event150": 0.0, "event163": 0.0}
		actual = sum(terms.values()) + 1e-12
		row = cp23._component_row(("L12", "baseline"), origin, "W02", "E03", "Levels",
			20, "date", actual, terms, [18, 19, 20], "test exact operands")
		self.assertEqual(row["status"], "directly-consistent")
		self.assertEqual(float(row["componentSum"]), sum(terms.values()))
		self.assertEqual(row["operandScheduledOrdinals"], "18;19;20")
		self.assertEqual(row["scheduledStencilContiguous"], "true")

	def test_interaction_classification_requires_contiguous_scheduled_support(self):
		base = {"fixtureId": "L10", "variantId": "compressed-d180", "analysisScheduleOrdinal": "9",
			"windowIdentifier": "W02", "transformationIdentifier": "E01", "domain": "FirstDifferences",
			"scheduledCoordinate": "181", "operandScheduledOrdinals": "179;181",
			"periodicComponent": "0.25", "actualTotal": "0.35", "scheduledStencilContiguous": "false"}
		rows = cp23._interaction_rows([base])
		self.assertEqual(len(rows), 1)
		self.assertEqual(rows[0]["periodicDirectionRelativeToTrend"], "not-compared-noncontiguous-support")
		self.assertEqual(rows[0]["totalTransformedDirection"], "up")

	def test_structural_inventory_matches_frozen_protocol(self):
		self.assertEqual(cp23.EXPECTED_TOTALS, {
			"experiments": 12, "scheduledOrigins": 276, "configurationSlots": 4416,
			"eligibleConfigurations": 3244, "attemptedConfigurations": 3244,
			"successfulConfigurations": 3244, "ineligibleConfigurations": 1172,
			"failedConfigurations": 0, "aggregateRecords": 22464,
			"aggregateOriginAssociations": 516672,
		})
		self.assertEqual(len(cp23.FIXTURES) * len(cp23.VARIANTS), cp23.EXPECTED_TOTALS["experiments"])
		self.assertEqual(len(cp23.WINDOWS) * len(cp23.TRANSFORMS) * cp23.EXPECTED_TOTALS["scheduledOrigins"],
						 cp23.EXPECTED_TOTALS["configurationSlots"])

	def test_expected_source_digest_inventory_is_complete(self):
		self.assertEqual(len(cp23.SOURCE_DIGESTS), 12)
		self.assertEqual(set(cp23.SOURCE_DIGESTS),
						 {(fixture, variant) for fixture in cp23.FIXTURES for variant in cp23.VARIANTS})


if __name__ == "__main__":
	unittest.main()
