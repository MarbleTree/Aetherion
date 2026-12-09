import copy
import csv
import gzip
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from types import SimpleNamespace
import unittest
import weakref
from unittest.mock import patch

SCRIPT_DIR = Path(__file__).resolve().parent
sys.path.insert(0, str(SCRIPT_DIR))
import a2_1_2_2a_3_0_populated_reference as cf1
import a2_1_2_2a_3_2_segmented_evidence as segmented
import a2_1_2_2a_3_3_extraction as extraction

FIXTURE_DIR = SCRIPT_DIR.parent / "docs" / "evidence" / "A2_1_2_2A_3_0_fixtures"


class ScientificExtractionTests(unittest.TestCase):
	def setUp(self):
		self.scratch = Path(tempfile.mkdtemp(prefix="extraction-cp1-tests-", dir=SCRIPT_DIR))
		self.bundle = self.scratch / "F02-bundle"
		self.manifest = segmented.create_bundle(FIXTURE_DIR / "F02.json.gz", self.bundle)
		self.diagnostics = extraction.ReadDiagnostics()
		self.common = segmented._read_segment(self.bundle / self.manifest["segments"][0]["name"],
			self.manifest["segments"][0], self.diagnostics)
		self.candidate_segment = segmented._read_segment(self.bundle / self.manifest["segments"][1]["name"],
			self.manifest["segments"][1], self.diagnostics)
		self.preflight, self.execution = extraction._check_candidate(self.manifest, 0, self.candidate_segment)

	def tearDown(self):
		shutil.rmtree(self.scratch, ignore_errors=True)

	def test_candidate_inventory_and_all_descriptive_metrics_are_retained(self):
		rows = extraction._d03_rows("F02", "baseline", 0,
			self.execution["origin"]["sessionDate"], self.preflight, self.execution)
		successes = sum(item["status"] == "Succeeded" for item in self.execution["configurations"])
		self.assertEqual(successes * 16, len(rows))
		self.assertEqual(16, len({row["configurationIndex"] for row in rows}))
		for index in range(16):
			self.assertEqual(16, sum(row["configurationIndex"] == index for row in rows))
		self.assertEqual(set(cf1.SCALAR_METRIC_IDENTIFIERS),
			{row["metricIdentifier"] for row in rows if row["metricKind"] == "scalar"})

	def test_rejects_missing_or_duplicate_candidate_records_and_wrong_manifest_binding(self):
		broken = copy.deepcopy(self.candidate_segment)
		broken["preflightCandidate"]["expectedSupports"].pop()
		with self.assertRaisesRegex(extraction.ExtractionError, "support inventory"):
			extraction._check_candidate(self.manifest, 0, broken)
		broken = copy.deepcopy(self.candidate_segment)
		broken["executionCandidate"]["populations"].append(
			copy.deepcopy(broken["executionCandidate"]["populations"][0]))
		with self.assertRaisesRegex(extraction.ExtractionError, "population inventory"):
			extraction._check_candidate(self.manifest, 0, broken)
		entry = {"fixtureId": "wrong-fixture", "sourceCsvSha256": "x",
			"datasetFingerprint": "x", "specificationIdentity": "x", "preflightIdentity": "x"}
		completion = {"manifestIdentity": "wrong", "executionPolicyIdentity": "wrong",
			"numericalResultIdentity": "wrong", "resultContentIdentity": "wrong",
			"aggregateEvidenceIdentity": "wrong"}
		with self.assertRaisesRegex(extraction.ExtractionError, "manifest identity"):
			extraction._validate_manifest_binding(self.manifest, entry, completion)
		entry = {"fixtureId": "F02", "variantId": "baseline",
			"sourceCsvSha256": self.common["source"]["sourceChecksumSha256"],
			"preflightIdentity": self.common["preflight"]["preflightIdentity"]}
		completion = {"executionPolicyIdentity": self.common["execution"]["executionPolicyIdentity"],
			"numericalResultIdentity": self.common["execution"]["numericalResultIdentity"],
			"resultContentIdentity": self.common["execution"]["resultContentIdentity"]}
		wrong_variant = copy.deepcopy(self.common)
		wrong_variant["fixture"]["variant"] = "wrong-variant"
		with self.assertRaisesRegex(extraction.ExtractionError, "variant"):
			extraction._validate_common_binding(wrong_variant, entry, completion)

	def test_rejects_incorrect_segment_digest(self):
		descriptor = dict(self.manifest["segments"][1])
		descriptor["sha256"] = "0" * 64
		with self.assertRaisesRegex(segmented.TransportError, "segment digest mismatch"):
			segmented._read_segment(self.bundle / descriptor["name"], descriptor)

	def test_preserves_undefined_unavailable_zero_and_exact_numeric_evidence(self):
		zero = {"value": "0", "bits": "0000000000000000"}
		metric = {"identifier": "test.metric", "hasSeries": False, "value": zero,
			"status": "Defined", "reasonCode": None, "numericalUnit": "unit"}
		row = extraction._metric_row("L01", "baseline", 0, "2024-01-01", "W01", "E01", 0, 0,
			metric, False)
		self.assertEqual('{"bits":"0000000000000000","value":"0"}', row["valueJson"])
		self.assertEqual("Defined", row["status"])
		self.assertEqual("0", extraction._csv_value(0))
		self.assertEqual(r"\N", extraction._csv_value(None))
		self.assertEqual('"1.00"', extraction.canonical_json("1.00"))
		self.assertEqual("3FB999999999999A", extraction._number_bits(0.1).upper())
		self.assertEqual("Undefined", extraction._metric_row("L01", "baseline", 0, "d", "W01", "E01", 0, 0,
			{**metric, "value": None, "status": "Undefined", "reasonCode": "NoSupport"}, False)["status"])
		self.assertEqual("Unavailable", extraction._metric_row("L01", "baseline", 0, "d", "W01", "E01", 0, 0,
			{**metric, "value": None, "status": "Unavailable", "reasonCode": "NotEligible"}, False)["status"])

	def test_c01_c02_c03_keep_distinct_roles_and_measurement_domains(self):
		c01 = extraction._d04_rows("L01", "baseline", 0, self.execution)
		c02 = extraction._d05_rows("L01", "baseline", 0, self.execution)
		c03 = extraction._d06_rows("L01", "baseline", 0, self.execution)
		self.assertEqual(48, len(c01))
		self.assertTrue(all(row["populationRole"] == "pair-specific-supplementary" for row in c01))
		self.assertTrue(all(row["referenceWindow"] == "W02" for row in c02))
		self.assertEqual(168, len(c02))
		self.assertEqual(96, len(c03))
		self.assertEqual({False, True}, {row["primary"] for row in c03})
		self.assertEqual({"pair-specific-supplementary", "matrix-wide-primary-all-16"},
			{row["supportRole"] for row in c03})
		self.assertTrue(all(row["referenceWindow"] == "W02" for row in c03))

	def test_population_and_aggregate_associations_match_accepted_inventory(self):
		coverage = {}
		population_rows = extraction._d07_rows("L01", "baseline", 0, self.preflight,
			self.execution, coverage)
		self.assertEqual(57, len(population_rows))
		self.assertEqual(set(extraction._accepted_population_keys()), {row["populationKey"] for row in population_rows})
		writers = [extraction._writer(self.scratch, "D08"), extraction._writer(self.scratch, "D08A")]
		try:
			aggregates = segmented._read_segment(self.bundle / self.manifest["segments"][-1]["name"],
				self.manifest["segments"][-1], self.diagnostics)["aggregates"]
			population_keys = {row["populationKey"] for row in cf1.accepted_aggregate_inventory()}
			count, associations = extraction._d08_rows("L01", "baseline", aggregates, [0],
				population_keys, [writer[1] for writer in writers])
			self.assertEqual(1872, count)
			self.assertEqual(1872, associations)
			broken = copy.deepcopy(aggregates)
			broken[0]["populationKey"] = "P-MATRIX16-REALIZED"
			with self.assertRaisesRegex(extraction.ExtractionError, "association"):
				extraction._d08_rows("L01", "baseline", broken, [0], population_keys,
					[writer[1] for writer in writers])
		finally:
			for stream, _ in writers:
				stream.close()

	def test_selective_signal_and_common_coordinate_retrieval(self):
		config = self.preflight["configurations"][0]["configuration"]
		actual = self.execution["configurations"][0]
		for mode in ("original-fitting", "external-warmup", "transformed-levels", "residuals",
				"first-differences", "second-differences", "source-mappings", "transformation-context"):
			result = extraction._select_signal_evidence(mode, config,
				self.preflight["configurations"][0], actual, None, None, None)
			self.assertIsNotNone(result, mode)
		operands = extraction._select_signal_evidence("common-coordinate-operands", config,
			self.preflight["configurations"][0], self.execution, "W01", "E01", "Levels")
		self.assertTrue(operands)
		self.assertTrue(all(item["alternateWindow"] == "W01" for item in operands))
		self.assertEqual({False, True}, {item["primary"] for item in operands})
		ineligible = extraction._select_signal_evidence("first-differences", config, {},
			{"status": "NotEligible", "operations": []}, None, None, None)
		self.assertEqual({"status": "NotEligible", "series": None}, ineligible)

	def test_event_annotations_and_event_relative_origins_are_frozen(self):
		sessions = [{"ordinal": index, "sessionDate": f"session-{index}"} for index in range(517)]
		common = {"source": {"scheduledSessions": sessions, "observations": [
			{"sessionDate": "session-249", "availableAtUtc": "2024-03-01T00:00:00Z"}]}}
		annotations = extraction._family_annotations("L12", "delayed-d249", common)
		self.assertEqual([150, 163, 249], [row["scheduledEventOrdinal"] for row in annotations[1:]])
		self.assertEqual("2024-03-01T00:00:00Z", annotations[-1]["availableAtUtc"])
		compressed = extraction._family_annotations("L01", "compressed-d180", common)
		self.assertEqual(180, compressed[-1]["scheduledEventOrdinal"])
		candidates = [{"sessionDate": "session-149"}, {"sessionDate": "session-150"},
			{"sessionDate": "session-151"}]
		relative = extraction._event_relative_origins(candidates, sessions, 150, -1, 1)
		self.assertEqual([-1, 0, 1], [row["eventRelativeOffset"] for row in relative])

	def test_csv_serialization_and_manifest_basis_are_deterministic(self):
		outputs = []
		for name in ("first", "second"):
			stage = self.scratch / name
			stage.mkdir()
			stream, writer = extraction._writer(stage, "D04")
			row = {field: None for field in extraction.DATASET_COLUMNS["D04"]}
			row.update({"fixtureId": "L01", "variantId": "baseline", "valueJson": "0", "status": "Defined"})
			extraction._write_row(writer, extraction.DATASET_COLUMNS["D04"], row)
			stream.close()
			outputs.append((stage / extraction.DATASET_FILES["D04"]).read_bytes())
		self.assertEqual(outputs[0], outputs[1])
		basis = {"schema": extraction.SCHEMA, "schemaVersion": extraction.SCHEMA_VERSION,
			"files": [{"sha256": extraction.sha256_bytes(outputs[0]), "rows": 1}]}
		reordered_basis = {"files": basis["files"], "schemaVersion": basis["schemaVersion"],
			"schema": basis["schema"]}
		self.assertEqual(extraction.canonical_json(basis), extraction.canonical_json(reordered_basis))
		self.assertEqual(outputs[0], outputs[1])

	def test_interrupted_extraction_does_not_publish_partial_output(self):
		output = self.scratch / "partial-output"
		def interrupted(stage):
			(stage / "partial.csv").write_text("incomplete\n", encoding="utf-8")
			raise extraction.ExtractionError("simulated interruption")
		with self.assertRaisesRegex(extraction.ExtractionError, "simulated interruption"):
			extraction._publish_transaction(output, interrupted, (self.scratch / "unrelated",))
		self.assertFalse(output.exists())
		self.assertEqual([], list(self.scratch.glob(".partial-output.staging-*")))

	def test_candidate_segments_are_loaded_and_released_sequentially(self):
		class WeakDict(dict):
			pass
		manifest = {"candidates": [{"scheduleOrdinal": index} for index in range(3)],
			"segments": [{"name": f"segment-{index}"} for index in range(5)]}
		references = []
		visited = []
		def load_segment(path, descriptor, diagnostics):
			if references:
				self.assertIsNone(references[-1]())
			segment = WeakDict({"scheduleOrdinal": len(references)})
			references.append(weakref.ref(segment))
			return segment
		def visit(ordinal, candidate_meta, segment):
			self.assertEqual(ordinal, candidate_meta["scheduleOrdinal"])
			self.assertEqual(ordinal, segment["scheduleOrdinal"])
			visited.append(ordinal)
		with patch.object(segmented, "_read_segment", side_effect=load_segment):
			extraction._visit_candidate_segments(self.bundle, manifest, self.diagnostics, visit)
		self.assertEqual([0, 1, 2], visited)
		self.assertIsNone(references[-1]())

	def test_c03_agreement_predicates_are_independent_and_denominators_are_exact(self):
		preflight = copy.deepcopy(self.preflight)
		execution = copy.deepcopy(self.execution)
		comparison = execution["c03Comparisons"][0]
		domain = next(item for item in comparison["domains"] if item["points"])
		point = domain["points"][0]
		point["authoritativeEndpointMatch"] = "EstablishedFalse"
		point["completeOrderedStencilMatch"] = "Unestablished"
		point["localTransformationContextMatch"] = "EstablishedFalse"
		point["numericalAgreement"] = "EstablishedTrue"
		rows = extraction._c03_agreement_rows(self.manifest, preflight, execution, 0,
			self.manifest["segments"][1], "baseline")
		row = next(item for item in rows if item["expectedSupportIdentity"] == domain["expectedIdentity"]
			and item["realizedSupportIdentity"] == domain["realizedIdentity"])
		denominator = len(domain["points"])
		self.assertEqual(96, len(rows))
		self.assertEqual(denominator, row["pointEvidenceCount"])
		self.assertEqual(denominator, row["endpointDenominator"])
		self.assertEqual(1, row["endpointFalseCount"])
		self.assertEqual(denominator - 1, row["endpointTrueCount"])
		self.assertEqual(1, row["stencilUnestablishedCount"])
		self.assertEqual(1, row["contextFalseCount"])
		self.assertEqual(denominator, row["numericalTrueCount"])
		self.assertEqual(denominator, row["numericalDenominator"])
		self.assertNotEqual(row["contextFalseCount"], row["numericalFalseCount"])

	def test_c03_defined_empty_and_unavailable_support_statuses_remain_distinct(self):
		for realized_state, metric_state, reason, count_field in (
				("DefinedEmpty", "MathematicallyUndefined", "undefined.empty-common-support", "NotApplicable"),
				("UnavailableDueToExpectedSupport", "Unavailable", "expected_support_unavailable", "Unavailable")):
			preflight = copy.deepcopy(self.preflight)
			execution = copy.deepcopy(self.execution)
			comparison = execution["c03Comparisons"][0]
			domain = comparison["domains"][0]
			expected = extraction._unique_identity_record(preflight["expectedSupports"],
				"expectedSupportIdentity", domain["expectedIdentity"], "expected")
			realized = extraction._unique_identity_record(execution["realizedSupports"],
				"identity", domain["realizedIdentity"], "realized")
			expected["orderedKeys"] = []
			expected["expectedState"] = "DefinedEmpty" if realized_state == "DefinedEmpty" else "Unavailable"
			expected["unavailableReasonCode"] = reason if realized_state != "DefinedEmpty" else None
			realized["points"] = []
			realized["state"] = realized_state
			realized["unavailableReasonCode"] = reason if realized_state != "DefinedEmpty" else None
			domain["points"] = []
			domain["expectedCount"] = 0
			domain["metric"]["expectedCount"] = 0
			domain["metric"]["realizedCount"] = 0
			domain["metric"]["state"] = metric_state
			domain["metric"]["reasonCode"] = reason
			rows = extraction._c03_agreement_rows(self.manifest, preflight, execution, 0,
				self.manifest["segments"][1], "baseline")
			row = next(item for item in rows if item["expectedSupportIdentity"] == domain["expectedIdentity"]
				and item["realizedSupportIdentity"] == domain["realizedIdentity"])
			self.assertEqual(realized_state, row["realizedSupportState"])
			self.assertEqual(metric_state, row["metricStatus"])
			self.assertEqual(reason, row["metricReason"])
			self.assertEqual(0, row["endpointDenominator"])
			self.assertEqual(1, row["endpoint" + count_field + "Count"])
			self.assertEqual(1, row["numerical" + count_field + "Count"])

	def test_c03_pair_and_matrix_roles_and_serialized_rows_are_deterministic(self):
		rows = extraction._c03_agreement_rows(self.manifest, self.preflight, self.execution, 0,
			self.manifest["segments"][1], "baseline")
		self.assertEqual({"pair-specific-supplementary", "matrix-wide-primary-all-16"},
			{row["supportRole"] for row in rows})
		self.assertEqual({False, True}, {row["primary"] for row in rows})
		outputs = []
		for name in ("agreement-first", "agreement-second"):
			path = self.scratch / name
			with path.open("w", encoding="utf-8", newline="") as stream:
				writer = csv.writer(stream, lineterminator="\n", quoting=csv.QUOTE_MINIMAL)
				writer.writerow(extraction.C03_AGREEMENT_COLUMNS)
				for row in rows:
					extraction._write_row(writer, extraction.C03_AGREEMENT_COLUMNS, row)
			outputs.append(path.read_bytes())
		self.assertEqual(outputs[0], outputs[1])

	def test_selective_query_rejects_invalid_identifiers_and_event_bounds(self):
		manifest = copy.deepcopy(self.manifest)
		valid = ("common-coordinate-operands", 0, "W01", "E01", "Levels", None, None, None)
		with self.assertRaisesRegex(extraction.ExtractionError, "unknown training-window"):
			extraction._validate_query_parameters(valid[0], valid[1], manifest, self.common,
				"W99", valid[3], valid[4], None, None, None)
		with self.assertRaisesRegex(extraction.ExtractionError, "unknown transformation"):
			extraction._validate_query_parameters(valid[0], valid[1], manifest, self.common,
				valid[2], "E99", valid[4], None, None, None)
		with self.assertRaisesRegex(extraction.ExtractionError, "unknown C03 comparison domain"):
			extraction._validate_query_parameters(valid[0], valid[1], manifest, self.common,
				valid[2], valid[3], "unknown", None, None, None)
		with self.assertRaisesRegex(extraction.ExtractionError, "alternate window"):
			extraction._validate_query_parameters(valid[0], valid[1], manifest, self.common,
				"W02", valid[3], valid[4], None, None, None)
		with self.assertRaisesRegex(extraction.ExtractionError, "origin schedule ordinal"):
			extraction._validate_query_parameters("original-fitting", 23, manifest, self.common,
				None, None, None, None, None, None)
		sessions = [{"ordinal": index, "sessionDate": f"session-{index}"} for index in range(517)]
		common = {"fixture": {"variant": "delayed-d249"}, "source": {"scheduledSessions": sessions, "observations": [
			{"sessionDate": "session-249", "availableAtUtc": "2024-01-01T00:00:00Z"}]}}
		event_manifest = {"fixture": {"id": "L12"}, "candidates": manifest["candidates"]}
		extraction._validate_query_parameters("event-origins", None, event_manifest, common,
			None, None, None, 249, -249, 267)
		with self.assertRaisesRegex(extraction.ExtractionError, "frozen event annotation"):
			extraction._validate_query_parameters("event-origins", None, event_manifest, common,
				None, None, None, 248, None, None)
		with self.assertRaisesRegex(extraction.ExtractionError, "outside the frozen schedule"):
			extraction._validate_query_parameters("event-origins", None, event_manifest, common,
				None, None, None, 249, None, 268)
		with self.assertRaisesRegex(extraction.ExtractionError, "start exceeds"):
			extraction._validate_query_parameters("event-origins", None, event_manifest, common,
				None, None, None, 249, 1, 0)

	def test_c03_query_keeps_populated_support_state_and_point_predicates(self):
		config = self.preflight["configurations"][0]["configuration"]
		result = extraction._select_signal_evidence("common-coordinate-operands", config,
			self.preflight["configurations"][0], self.execution, "W01", "E01", "Levels",
			self.execution, self.preflight)
		self.assertTrue(result)
		self.assertEqual({"Available"}, {item["supportEvidence"]["realized"]["state"] for item in result})
		self.assertTrue(all(item["points"] for item in result))

	def test_c03_query_keeps_valid_unavailable_and_defined_empty_states(self):
		for realized_state, metric_state, reason in (
				("UnavailableDueToExpectedSupport", "Unavailable", "expected_support_unavailable"),
				("DefinedEmpty", "MathematicallyUndefined", "undefined.empty-common-support")):
			preflight = copy.deepcopy(self.preflight)
			execution = copy.deepcopy(self.execution)
			for comparison in execution["c03Comparisons"]:
				if comparison["alternateWindow"] != "W01" or comparison["transformation"] != "E01":
					continue
				for domain in comparison["domains"]:
					if domain["domain"] != "Levels":
						continue
					expected = extraction._unique_identity_record(preflight["expectedSupports"],
						"expectedSupportIdentity", domain["expectedIdentity"], "expected")
					realized = extraction._unique_identity_record(execution["realizedSupports"],
						"identity", domain["realizedIdentity"], "realized")
					expected["orderedKeys"] = []
					expected["expectedState"] = "Unavailable" if metric_state == "Unavailable" else "DefinedEmpty"
					expected["unavailableReasonCode"] = reason if metric_state == "Unavailable" else None
					realized["points"] = []
					realized["state"] = realized_state
					realized["unavailableReasonCode"] = reason if metric_state == "Unavailable" else None
					domain["points"] = []
					domain["expectedCount"] = 0
					domain["metric"]["expectedCount"] = 0
					domain["metric"]["realizedCount"] = 0
					domain["metric"]["state"] = metric_state
					domain["metric"]["reasonCode"] = reason
			config = preflight["configurations"][0]["configuration"]
			result = extraction._select_signal_evidence("common-coordinate-operands", config,
				preflight["configurations"][0], execution, "W01", "E01", "Levels", execution, preflight)
			self.assertEqual({realized_state},
				{item["supportEvidence"]["realized"]["state"] for item in result})
			self.assertEqual({metric_state}, {item["metric"]["state"] for item in result})
			self.assertEqual({reason}, {item["metric"]["reasonCode"] for item in result})
			self.assertTrue(all(not item["points"] for item in result))


class DerivedIntegrityTests(unittest.TestCase):
	def setUp(self):
		self.scratch = Path(tempfile.mkdtemp(prefix="extraction-r1-integrity-", dir=SCRIPT_DIR))

	def tearDown(self):
		shutil.rmtree(self.scratch, ignore_errors=True)

	def _dataset_fixture(self, name):
		root = self.scratch / name
		root.mkdir()
		entries = []
		counts = {}
		sizes = {}
		for dataset, filename in extraction.DATASET_FILES.items():
			path = root / filename
			with path.open("w", encoding="utf-8", newline="") as stream:
				csv.writer(stream, lineterminator="\n").writerow(extraction.DATASET_COLUMNS[dataset])
			entries.append({"path": filename, "sha256": extraction.file_sha256(path),
				"bytes": path.stat().st_size, "rowCount": 0})
			counts[filename] = 0
			sizes[filename] = path.stat().st_size
		(root / "extraction_manifest.v1.json").write_text("{}\n", encoding="utf-8")
		(root / "extraction_report.v1.json").write_text("{}\n", encoding="utf-8")
		return root, {"outputFiles": entries}, {
			"datasetRowCounts": counts, "resourceObservations": {"derivedDatasetSizes": sizes}}

	def test_dataset_integrity_uses_logical_csv_records_and_accepts_a_valid_inventory(self):
		root, manifest, report = self._dataset_fixture("valid")
		filename = extraction.DATASET_FILES["D01"]
		path = root / filename
		with path.open("a", encoding="utf-8", newline="") as stream:
			writer = csv.writer(stream, lineterminator="\n")
			row = [""] * len(extraction.DATASET_COLUMNS["D01"])
			row[0] = "L01\nembedded"
			writer.writerow(row)
		entry = manifest["outputFiles"][0]
		entry["sha256"] = extraction.file_sha256(path)
		entry["bytes"] = path.stat().st_size
		entry["rowCount"] = 1
		report["datasetRowCounts"][filename] = 1
		report["resourceObservations"]["derivedDatasetSizes"][filename] = path.stat().st_size
		verified = extraction._validate_dataset_directory(root, manifest, report)
		self.assertEqual(11, len(verified))
		self.assertEqual(1, next(item["rowCount"] for item in verified if item["path"] == filename))

	def test_dataset_integrity_rejects_modified_missing_unexpected_and_invalid_path_entries(self):
		root, manifest, report = self._dataset_fixture("modified")
		path = root / extraction.DATASET_FILES["D01"]
		data = path.read_bytes()
		path.write_bytes(data[:-2] + b"X\n")
		with self.assertRaisesRegex(extraction.ExtractionError, "SHA-256"):
			extraction._validate_dataset_directory(root, manifest, report)

		root, manifest, report = self._dataset_fixture("missing")
		(root / extraction.DATASET_FILES["D01"]).unlink()
		with self.assertRaisesRegex(extraction.ExtractionError, "missing or unexpected"):
			extraction._validate_dataset_directory(root, manifest, report)

		root, manifest, report = self._dataset_fixture("unexpected")
		(root / "unexpected.csv").write_text("x\n", encoding="utf-8")
		with self.assertRaisesRegex(extraction.ExtractionError, "missing or unexpected"):
			extraction._validate_dataset_directory(root, manifest, report)

		root, manifest, report = self._dataset_fixture("path")
		manifest["outputFiles"][0]["path"] = "..\\D01_experiment_inventory.csv"
		with self.assertRaisesRegex(extraction.ExtractionError, "filenames"):
			extraction._validate_dataset_directory(root, manifest, report)

		root, manifest, report = self._dataset_fixture("unexpected-inventory")
		manifest["outputFiles"][-1]["path"] = "unexpected.csv"
		with self.assertRaisesRegex(extraction.ExtractionError, "filenames"):
			extraction._validate_dataset_directory(root, manifest, report)

	def test_dataset_integrity_rejects_wrong_digest_size_count_header_and_duplicate_entry(self):
		root, manifest, report = self._dataset_fixture("digest")
		manifest["outputFiles"][0]["sha256"] = "0" * 64
		with self.assertRaisesRegex(extraction.ExtractionError, "SHA-256"):
			extraction._validate_dataset_directory(root, manifest, report)

		root, manifest, report = self._dataset_fixture("size")
		manifest["outputFiles"][0]["bytes"] += 1
		with self.assertRaisesRegex(extraction.ExtractionError, "byte size"):
			extraction._validate_dataset_directory(root, manifest, report)

		root, manifest, report = self._dataset_fixture("count")
		filename = manifest["outputFiles"][0]["path"]
		manifest["outputFiles"][0]["rowCount"] = 1
		report["datasetRowCounts"][filename] = 1
		with self.assertRaisesRegex(extraction.ExtractionError, "logical CSV record count"):
			extraction._validate_dataset_directory(root, manifest, report)

		root, manifest, report = self._dataset_fixture("header")
		filename = manifest["outputFiles"][0]["path"]
		path = root / filename
		path.write_text("wrong,header\n", encoding="utf-8", newline="")
		manifest["outputFiles"][0]["sha256"] = extraction.file_sha256(path)
		manifest["outputFiles"][0]["bytes"] = path.stat().st_size
		report["resourceObservations"]["derivedDatasetSizes"][filename] = path.stat().st_size
		with self.assertRaisesRegex(extraction.ExtractionError, "CSV header"):
			extraction._validate_dataset_directory(root, manifest, report)

		root, manifest, report = self._dataset_fixture("duplicate")
		manifest["outputFiles"].append(dict(manifest["outputFiles"][0]))
		with self.assertRaisesRegex(extraction.ExtractionError, "missing or duplicate"):
			extraction._validate_dataset_directory(root, manifest, report)

	def test_output_path_rejects_symlink_or_junction_ancestors(self):
		path = self.scratch / "outside.csv"
		original = Path.is_symlink
		def marked_symlink(candidate):
			return candidate == path or original(candidate)
		with patch.object(Path, "is_symlink", marked_symlink):
			with self.assertRaisesRegex(extraction.ExtractionError, "symlink or junction"):
				extraction._reject_symlink_components(path)

	def test_historical_extractor_provenance_is_valid_with_a_newer_verifier(self):
		provenance_path = SCRIPT_DIR.parent / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "historical_extraction_provenance.v1.json"
		provenance = json.loads(provenance_path.read_text(encoding="utf-8"))
		compact_path = SCRIPT_DIR.parent / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "derived_extraction_manifest.v1.json"
		compact = json.loads(compact_path.read_text(encoding="utf-8"))
		self.assertNotEqual(compact["implementationSha256"], extraction._implementation_digest())
		self.assertEqual(compact["extractionIdentity"], provenance["originalExtractionIdentity"])
		extraction._verify_historical_provenance(provenance, extraction.artifacts.REPOSITORY_ROOT)

	def _full_verification_fixture(self, tamper=None):
		root = self.scratch / ("full-" + (tamper or "valid"))
		root.mkdir()
		compact_path = root / "compact.json"
		provenance_path = root / "historical-provenance.json"
		output = root / "complete"
		output.mkdir()
		ledger_path = root / "ledger.json"
		ledger_path.write_text("{}\n", encoding="utf-8")
		schema_path = root / "schema.json"
		schema_path.write_text("{}\n", encoding="utf-8")
		keys = [(f"L{family:02}", variant) for family in range(1, 16)
			for variant in ("baseline", "compressed-d180", "delayed-d249")]
		inventory = {"experiments": [{"fixtureId": key[0], "variantId": key[1]} for key in keys]}
		ledger_data = {"studyIdentity": "accepted-study"}
		ledger = SimpleNamespace(data=ledger_data)
		input_inventory = [{"fixtureId": key[0], "variantId": key[1],
			"segments": [{"sha256": "a" * 64}]} for key in keys]
		output_files = [{"path": filename, "sha256": "0" * 64, "bytes": 0, "rowCount": 0}
			for filename in extraction.DATASET_FILES.values()]
		manifest = {
			"schema": extraction.SCHEMA, "schemaVersion": extraction.SCHEMA_VERSION,
			"implementationSha256": "historical-implementation",
			"schemaSha256": extraction.file_sha256(schema_path),
			"acceptedLedgerSha256": extraction.LEDGER_SHA256,
			"acceptedStudyIdentity": "accepted-study",
			"inputManifestInventory": input_inventory,
			"extractionParameters": {"experimentOrder": [list(key) for key in keys]},
			"outputFiles": output_files, "selectiveAccess": {},
		}
		report = {
			"schema": "aetherion.a2.long-history-scientific-extraction-report.v1",
			"schemaVersion": 1,
			"selectedExperiments": [list(key) for key in keys],
			"reconciledCounts": extraction.EXPECTED_TOTALS,
			"fullStudyExpectedCounts": extraction.EXPECTED_TOTALS,
			"datasetRowCounts": {filename: 0 for filename in extraction.DATASET_FILES.values()},
			"resourceObservations": {"derivedDatasetSizes": {filename: 0
				for filename in extraction.DATASET_FILES.values()}},
		}
		manifest["extractionIdentity"] = extraction.SCHEMA + ":" + extraction.sha256_bytes(
			extraction.canonical_json({key: value for key, value in manifest.items()
				if key not in ("extractionIdentity", "selectiveAccess")}).encode("utf-8"))
		report["extractionIdentity"] = manifest["extractionIdentity"]
		manifest_path = output / "extraction_manifest.v1.json"
		report_path = output / "extraction_report.v1.json"
		manifest_path.write_text(extraction.canonical_json(manifest) + "\n", encoding="utf-8")
		report_path.write_text(extraction.canonical_json(report) + "\n", encoding="utf-8")
		compact = {
			"schema": "aetherion.a2.long-history-scientific-extraction-compact-manifest.v1",
			"schemaVersion": 1, "extractionIdentity": manifest["extractionIdentity"],
			"implementationSha256": "historical-implementation", "schemaSha256": extraction.file_sha256(schema_path),
			"acceptedInput": {"ledgerSha256": extraction.LEDGER_SHA256,
				"studyIdentity": "accepted-study", "experimentCount": 45,
				"inputManifestInventorySha256": extraction.sha256_bytes(
					extraction.canonical_json(input_inventory).encode("utf-8")),
				"inputSegmentDescriptorCount": 45,
				"fullExternalManifestSha256": extraction.file_sha256(manifest_path),
				"fullExternalManifestBytes": manifest_path.stat().st_size},
			"outputs": output_files,
			"fullExternalReport": {"path": "extraction_report.v1.json",
				"sha256": extraction.file_sha256(report_path), "bytes": report_path.stat().st_size},
		}
		compact_path.write_text(extraction.canonical_json(compact) + "\n", encoding="utf-8")
		if tamper == "identity":
			manifest["extractionIdentity"] = "invalid"
			manifest_path.write_text(extraction.canonical_json(manifest) + "\n", encoding="utf-8")
		elif tamper == "study":
			manifest["acceptedStudyIdentity"] = "wrong-study"
			manifest["extractionIdentity"] = extraction.SCHEMA + ":" + extraction.sha256_bytes(
				extraction.canonical_json({key: value for key, value in manifest.items()
					if key not in ("extractionIdentity", "selectiveAccess")}).encode("utf-8"))
			report["extractionIdentity"] = manifest["extractionIdentity"]
			manifest_path.write_text(extraction.canonical_json(manifest) + "\n", encoding="utf-8")
			report_path.write_text(extraction.canonical_json(report) + "\n", encoding="utf-8")
			compact["extractionIdentity"] = manifest["extractionIdentity"]
			compact["acceptedInput"]["fullExternalManifestSha256"] = extraction.file_sha256(manifest_path)
			compact["acceptedInput"]["fullExternalManifestBytes"] = manifest_path.stat().st_size
			compact["fullExternalReport"]["sha256"] = extraction.file_sha256(report_path)
			compact["fullExternalReport"]["bytes"] = report_path.stat().st_size
			compact_path.write_text(extraction.canonical_json(compact) + "\n", encoding="utf-8")
		elif tamper == "inventory":
			manifest["inputManifestInventory"][0]["manifestIdentity"] = "unexpected"
			manifest["extractionIdentity"] = extraction.SCHEMA + ":" + extraction.sha256_bytes(
				extraction.canonical_json({key: value for key, value in manifest.items()
					if key not in ("extractionIdentity", "selectiveAccess")}).encode("utf-8"))
			report["extractionIdentity"] = manifest["extractionIdentity"]
			manifest_path.write_text(extraction.canonical_json(manifest) + "\n", encoding="utf-8")
			report_path.write_text(extraction.canonical_json(report) + "\n", encoding="utf-8")
			compact["extractionIdentity"] = manifest["extractionIdentity"]
			compact["acceptedInput"]["fullExternalManifestSha256"] = extraction.file_sha256(manifest_path)
			compact["acceptedInput"]["fullExternalManifestBytes"] = manifest_path.stat().st_size
			compact["fullExternalReport"]["sha256"] = extraction.file_sha256(report_path)
			compact["fullExternalReport"]["bytes"] = report_path.stat().st_size
			compact_path.write_text(extraction.canonical_json(compact) + "\n", encoding="utf-8")
		elif tamper == "report":
			report["extractionIdentity"] = "wrong-extraction"
			report_path.write_text(extraction.canonical_json(report) + "\n", encoding="utf-8")
			compact["fullExternalReport"]["sha256"] = extraction.file_sha256(report_path)
			compact["fullExternalReport"]["bytes"] = report_path.stat().st_size
			compact_path.write_text(extraction.canonical_json(compact) + "\n", encoding="utf-8")
		provenance = {
			"schema": "aetherion.a2.long-history-extraction-historical-provenance.v1",
			"schemaVersion": 1, "originalExtractionIdentity": compact["extractionIdentity"],
			"implementationSha256": compact["implementationSha256"],
			"schemaSha256": compact["schemaSha256"],
		}
		provenance_path.write_text(extraction.canonical_json(provenance) + "\n", encoding="utf-8")
		return (root, output, ledger_path, schema_path, compact_path, provenance_path,
			inventory, ledger, input_inventory)

	def _run_full_verification_fixture(self, tamper=None):
		(root, output, ledger_path, schema_path, compact_path, provenance_path, inventory, ledger,
			input_inventory) = self._full_verification_fixture(tamper)
		real_file_sha256 = extraction.file_sha256
		def file_sha256(path):
			if Path(path).resolve() == ledger_path.resolve():
				return extraction.LEDGER_SHA256
			return real_file_sha256(path)
		verified_files = json.loads((output / "extraction_manifest.v1.json").read_text(
			encoding="utf-8"))["outputFiles"]
		with patch.object(extraction.artifacts, "REPOSITORY_ROOT", root), \
				patch.object(extraction, "_schema_path", return_value=schema_path), \
				patch.object(extraction, "_validate_schema", return_value=extraction.file_sha256(schema_path)), \
				patch.object(extraction, "_historical_provenance_path", return_value=provenance_path), \
				patch.object(extraction, "_verify_historical_provenance"), \
				patch.object(extraction, "validate_inputs", return_value=(inventory, ledger, extraction.LEDGER_SHA256)), \
				patch.object(extraction, "_manifest_inventory", return_value=input_inventory), \
				patch.object(extraction, "_validate_dataset_directory", return_value=verified_files), \
				patch.object(extraction, "file_sha256", side_effect=file_sha256):
			return extraction.verify_derived_evidence(output, root, root, root, ledger_path, compact_path)

	def test_valid_full_manifest_verification_and_canonical_identity_rejection(self):
		result = self._run_full_verification_fixture()
		self.assertEqual(extraction.EXPECTED_TOTALS["experiments"], result["experimentCount"])
		self.assertEqual(11, result["datasetCount"])
		with self.assertRaisesRegex(extraction.ExtractionError, "canonical identity"):
			self._run_full_verification_fixture("identity")

	def test_full_manifest_verification_rejects_wrong_accepted_study_association(self):
		with self.assertRaisesRegex(extraction.ExtractionError, "accepted study identity association"):
			self._run_full_verification_fixture("study")

	def test_full_manifest_verification_rejects_wrong_input_inventory_and_report_binding(self):
		with self.assertRaisesRegex(extraction.ExtractionError, "input manifest inventory"):
			self._run_full_verification_fixture("inventory")
		with self.assertRaisesRegex(extraction.ExtractionError, "extraction report"):
			self._run_full_verification_fixture("report")


class SchemaCheckoutIntegrityTests(unittest.TestCase):
	def setUp(self):
		self.scratch = Path(tempfile.mkdtemp(prefix="extraction-schema-checkout-", dir=SCRIPT_DIR))
		self.evidence_root = SCRIPT_DIR.parent / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1"

	def tearDown(self):
		shutil.rmtree(self.scratch, ignore_errors=True)

	def test_historical_crlf_identities_and_committed_lf_checkouts_are_valid(self):
		provenance = extraction._read_json_object(extraction._historical_provenance_path())
		extraction._verify_historical_provenance(provenance, extraction.artifacts.REPOSITORY_ROOT)
		self.assertEqual(extraction.HISTORICAL_SCHEMA_SHA256, extraction._validate_schema())
		self.assertEqual(extraction.C03_ACCEPTED_SCHEMA_SHA256, extraction._validate_c03_schema())
		for path in (extraction._schema_path(), extraction._c03_schema_path()):
			content = path.read_bytes()
			self.assertIn(b"\n", content)
			self.assertNotIn(b"\r", content)

	def test_historical_schema_digest_mismatch_is_rejected_for_d01_and_d11(self):
		provenance = extraction._read_json_object(extraction._historical_provenance_path())
		provenance["schemaSha256"] = "0" * 64
		with self.assertRaisesRegex(extraction.ExtractionError, "historical schema checkout digest"):
			extraction._verify_historical_provenance(provenance, extraction.artifacts.REPOSITORY_ROOT)
		provenance = extraction._read_json_object(extraction._historical_provenance_path())
		provenance["schemaSource"]["gitBlobObjectId"] = "0" * 40
		with self.assertRaisesRegex(extraction.ExtractionError, "historical extraction schema provenance"):
			extraction._verify_historical_provenance(provenance, extraction.artifacts.REPOSITORY_ROOT)
		with patch.object(extraction, "C03_ACCEPTED_SCHEMA_SHA256", "0" * 64):
			with self.assertRaisesRegex(extraction.ExtractionError, "historical C03 agreement schema digest"):
				extraction._validate_c03_schema()

	def test_incorrect_committed_schema_identity_is_rejected_for_d01_and_d11(self):
		with patch.object(extraction, "HISTORICAL_SCHEMA_BLOB", "0" * 40):
			with self.assertRaisesRegex(extraction.ExtractionError, "Git object identity"):
				extraction._validate_schema()
		with patch.object(extraction, "C03_SCHEMA_BLOB", "0" * 40):
			with self.assertRaisesRegex(extraction.ExtractionError, "Git object identity"):
				extraction._validate_c03_schema()

	def test_modified_or_unexpected_working_tree_bytes_are_rejected_for_both_schemas(self):
		for name, path_getter, validator in (
			("d01", extraction._schema_path, extraction._validate_schema),
			("d11", extraction._c03_schema_path, extraction._validate_c03_schema),
		):
			original_path = path_getter()
			original_bytes = original_path.read_bytes()
			for variant, modified_bytes in (
				("modified", original_bytes + b"\n"),
				("unexpected-crlf", original_bytes.replace(b"\n", b"\r\n")),
			):
				modified_path = self.scratch / f"{name}-{variant}.json"
				modified_path.write_bytes(modified_bytes)
				with patch.object(extraction, "_schema_path" if name == "d01" else "_c03_schema_path",
						return_value=modified_path):
					with self.assertRaisesRegex(extraction.ExtractionError, "working-tree bytes"):
						validator()

	def test_fresh_checkouts_honor_lf_policy_with_autocrlf_on_and_off(self):
		source = self.scratch / "source"
		script_destination = source / "Aetherion" / "scripts"
		evidence_destination = source / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1"
		script_destination.mkdir(parents=True)
		evidence_destination.mkdir(parents=True)
		shutil.copy2(extraction.artifacts.REPOSITORY_ROOT / ".gitattributes", source / ".gitattributes")
		for script in SCRIPT_DIR.glob("*.py"):
			shutil.copy2(script, script_destination / script.name)
		for schema_name in ("derived_extraction_schema.v1.json", "c03_agreement_schema.v1.json"):
			shutil.copy2(self.evidence_root / schema_name, evidence_destination / schema_name)
		subprocess.run(["git", "init", str(source)], check=True, capture_output=True)
		subprocess.run(["git", "-C", str(source), "add", "."], check=True, capture_output=True)
		subprocess.run(["git", "-C", str(source), "-c", "user.name=Schema Test",
			"-c", "user.email=schema-test@example.invalid", "commit", "-m", "schema fixture"],
			check=True, capture_output=True)
		for autocrlf in ("true", "false"):
			checkout = self.scratch / ("checkout-" + autocrlf)
			subprocess.run(["git", "-c", f"core.autocrlf={autocrlf}", "clone", "--local",
				"--no-hardlinks", "--config", f"core.autocrlf={autocrlf}", str(source), str(checkout)],
				check=True, capture_output=True)
			validation = (
				"import sys; from pathlib import Path; "
				"sys.path.insert(0, str(Path('Aetherion') / 'scripts')); "
				"import a2_1_2_2a_3_3_extraction as e; "
				"print(e._validate_schema()); print(e._validate_c03_schema())")
			result = subprocess.run([sys.executable, "-B", "-c", validation], cwd=checkout,
				check=True, capture_output=True, text=True)
			self.assertEqual([extraction.HISTORICAL_SCHEMA_SHA256,
				extraction.C03_ACCEPTED_SCHEMA_SHA256], result.stdout.splitlines())


class C03CommittedVerificationTests(unittest.TestCase):
	def setUp(self):
		self.scratch = Path(tempfile.mkdtemp(prefix="extraction-c03-accepted-", dir=SCRIPT_DIR))
		self.evidence_root = SCRIPT_DIR.parent / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1"

	def tearDown(self):
		shutil.rmtree(self.scratch, ignore_errors=True)

	def _binding_fixture(self):
		compact_summary = json.loads((self.evidence_root / "c03_agreement_manifest_summary.v1.json").read_text(
			encoding="utf-8"))
		report_summary = json.loads((self.evidence_root / "c03_agreement_report_summary.v1.json").read_text(
			encoding="utf-8"))
		original_compact = json.loads((self.evidence_root / "derived_extraction_manifest.v1.json").read_text(
			encoding="utf-8"))
		selected = [(f"L{family:02}", variant) for family in range(1, 16)
			for variant in ("baseline", "compressed-d180", "delayed-d249")]
		manifest = {
			"agreementExtractionIdentity": extraction.C03_ACCEPTED_COMPLETE_IDENTITY,
			"originalExtractionIdentity": extraction.C03_ACCEPTED_ORIGINAL_IDENTITY,
			"originalExternalManifestSha256": original_compact["acceptedInput"]["fullExternalManifestSha256"],
			"acceptedLedgerSha256": extraction.LEDGER_SHA256,
			"acceptedStudyIdentity": compact_summary["acceptedInput"]["studyIdentity"],
			"derivationImplementationSha256": extraction.C03_ACCEPTED_DERIVATION_SHA256,
			"schemaSha256": extraction.C03_ACCEPTED_SCHEMA_SHA256,
			"selectedExperiments": [list(item) for item in selected],
			"inputManifestInventory": [],
			"outputFiles": copy.deepcopy(compact_summary["outputFiles"]),
		}
		manifest["report"] = copy.deepcopy(compact_summary["externalReport"])
		report = {
			"schema": "aetherion.a2.long-history-c03-agreement-extraction-report.v1",
			"schemaVersion": 1,
			"agreementExtractionIdentity": extraction.C03_ACCEPTED_COMPLETE_IDENTITY,
			"selectedExperiments": [list(item) for item in selected],
			"rowCount": extraction.C03_ACCEPTED_ROWS,
			"datasetBytes": extraction.C03_ACCEPTED_DATASET_BYTES,
			"acceptedD06RowsReconciled": extraction.C03_ACCEPTED_ROWS,
		}
		output_entry = copy.deepcopy(compact_summary["outputFiles"][0])
		original_inventory = original_compact["acceptedInput"]
		return {
			"manifest": manifest,
			"report": report,
			"output_entry": output_entry,
			"compact_summary": compact_summary,
			"report_summary": report_summary,
			"external_manifest_sha256": extraction.C03_ACCEPTED_MANIFEST_SHA256,
			"external_manifest_bytes": extraction.C03_ACCEPTED_MANIFEST_BYTES,
			"external_report_sha256": extraction.C03_ACCEPTED_REPORT_SHA256,
			"external_report_bytes": extraction.C03_ACCEPTED_REPORT_BYTES,
			"selected": selected,
			"accepted_order": selected,
			"schema_digest": extraction.C03_ACCEPTED_SCHEMA_SHA256,
			"input_manifest_inventory_sha256": original_inventory["inputManifestInventorySha256"],
			"input_segment_count": original_inventory["inputSegmentDescriptorCount"],
			"expected_rows": extraction.C03_ACCEPTED_ROWS,
			"original_compact": original_compact,
		}

	def _validate(self, fixture):
		return extraction._validate_c03_accepted_complete_binding(**fixture)

	def test_committed_complete_manifest_and_report_binding_passes(self):
		self._validate(self._binding_fixture())

	def test_unrecognized_committed_manifest_summary_version_is_rejected(self):
		fixture = self._binding_fixture()
		fixture["compact_summary"]["schemaVersion"] = 2
		with self.assertRaisesRegex(extraction.ExtractionError, "manifest summary schema or version"):
			self._validate(fixture)

	def test_internally_consistent_but_nonaccepted_identity_is_rejected(self):
		fixture = self._binding_fixture()
		manifest = fixture["manifest"]
		manifest["derivationImplementationSha256"] = "f" * 64
		basis = {key: value for key, value in manifest.items()
			if key not in ("agreementExtractionIdentity", "report")}
		manifest["agreementExtractionIdentity"] = extraction.C03_AGREEMENT_SCHEMA + ":" + extraction.sha256_bytes(
			extraction.canonical_json(basis).encode("utf-8"))
		fixture["report"]["agreementExtractionIdentity"] = manifest["agreementExtractionIdentity"]
		self.assertEqual(manifest["agreementExtractionIdentity"],
			extraction.C03_AGREEMENT_SCHEMA + ":" + extraction.sha256_bytes(
				extraction.canonical_json(basis).encode("utf-8")))
		with self.assertRaisesRegex(extraction.ExtractionError, "accepted complete extraction"):
			self._validate(fixture)

	def test_external_manifest_digest_must_match_committed_summary(self):
		fixture = self._binding_fixture()
		fixture["external_manifest_sha256"] = "0" * 64
		with self.assertRaisesRegex(extraction.ExtractionError, "external C03 manifest digest"):
			self._validate(fixture)

	def test_external_report_digest_must_match_committed_summary(self):
		fixture = self._binding_fixture()
		fixture["external_report_sha256"] = "0" * 64
		with self.assertRaisesRegex(extraction.ExtractionError, "external C03 report digest"):
			self._validate(fixture)

	def test_dataset_digest_association_must_match_committed_summary(self):
		fixture = self._binding_fixture()
		fixture["output_entry"]["sha256"] = "0" * 64
		with self.assertRaisesRegex(extraction.ExtractionError, "dataset digest, size, or row count"):
			self._validate(fixture)

	def test_historical_derivation_provenance_must_match_without_current_digest_equality(self):
		fixture = self._binding_fixture()
		fixture["manifest"]["derivationImplementationSha256"] = "0" * 64
		with self.assertRaisesRegex(extraction.ExtractionError, "historical derivation or schema provenance"):
			self._validate(fixture)
		self.assertNotEqual(extraction.C03_ACCEPTED_DERIVATION_SHA256, extraction._implementation_digest())

	def test_complete_verification_rejects_incomplete_experiment_inventory(self):
		fixture = self._binding_fixture()
		fixture["selected"] = fixture["selected"][:-1]
		with self.assertRaisesRegex(extraction.ExtractionError, "complete experiment inventory"):
			self._validate(fixture)

	def test_representative_output_requires_explicit_internal_consistency_mode(self):
		output = self.scratch / "representative"
		output.mkdir()
		dataset_path = output / extraction.C03_AGREEMENT_DATASET
		with dataset_path.open("w", encoding="utf-8", newline="") as stream:
			csv.writer(stream, lineterminator="\n").writerow(extraction.C03_AGREEMENT_COLUMNS)
		input_inventory = [{"fixtureId": "L01", "variantId": "baseline", "segments": []}]
		inventory = {"experiments": [{"fixtureId": "L01", "variantId": "baseline", "candidateCount": 0}]}
		ledger = SimpleNamespace(data={"studyIdentity": "66e634c14a1a52f5efe729baf667e12491360d764df4f74b27eb6c4e256673b9"})
		original_compact = json.loads((self.evidence_root / "derived_extraction_manifest.v1.json").read_text(
			encoding="utf-8"))
		selected = [["L01", "baseline"]]
		report = {
			"schema": "aetherion.a2.long-history-c03-agreement-extraction-report.v1",
			"schemaVersion": 1,
			"agreementExtractionIdentity": "pending",
			"selectedExperiments": selected,
			"rowCount": 0,
			"datasetBytes": dataset_path.stat().st_size,
			"acceptedD06RowsReconciled": 0,
		}
		manifest = {
			"schema": extraction.C03_AGREEMENT_SCHEMA,
			"schemaVersion": extraction.C03_AGREEMENT_SCHEMA_VERSION,
			"originalExtractionIdentity": extraction.C03_ACCEPTED_ORIGINAL_IDENTITY,
			"originalExternalManifestSha256": original_compact["acceptedInput"]["fullExternalManifestSha256"],
			"acceptedLedgerSha256": extraction.LEDGER_SHA256,
			"acceptedStudyIdentity": ledger.data["studyIdentity"],
			"derivationImplementationSha256": "representative-derivation",
			"schemaSha256": extraction._validate_c03_schema(),
			"selectedExperiments": selected,
			"inputManifestInventory": input_inventory,
			"extractionParameters": {},
			"outputFiles": [{"path": extraction.C03_AGREEMENT_DATASET,
				"sha256": extraction.file_sha256(dataset_path), "bytes": dataset_path.stat().st_size, "rowCount": 0}],
		}
		manifest["agreementExtractionIdentity"] = extraction.C03_AGREEMENT_SCHEMA + ":" + extraction.sha256_bytes(
			extraction.canonical_json(manifest).encode("utf-8"))
		report["agreementExtractionIdentity"] = manifest["agreementExtractionIdentity"]
		report_path = output / "c03_agreement_report.v1.json"
		report_path.write_text(extraction.canonical_json(report) + "\n", encoding="utf-8")
		manifest["report"] = {"path": report_path.name, "sha256": extraction.file_sha256(report_path),
			"bytes": report_path.stat().st_size}
		(output / "c03_agreement_manifest.v1.json").write_text(
			extraction.canonical_json(manifest) + "\n", encoding="utf-8")
		args = (output, self.scratch / "original", self.scratch, self.scratch,
			self.scratch, self.scratch / "ledger.json")
		with patch.object(extraction, "_verify_derived_evidence",
				return_value={"verifiedExtractionIdentity": extraction.C03_ACCEPTED_ORIGINAL_IDENTITY}), \
			patch.object(extraction, "validate_inputs", return_value=(inventory, ledger, extraction.LEDGER_SHA256)), \
			patch.object(extraction, "_manifest_inventory", return_value=input_inventory), \
			patch.object(extraction, "_reconcile_c03_with_d06", return_value=0):
			with self.assertRaisesRegex(extraction.ExtractionError, "accepted complete extraction"):
				extraction._verify_c03_agreement_evidence(*args)
			result = extraction._verify_c03_agreement_evidence(*args,
				verification_mode="internal-consistency")
		self.assertFalse(result["acceptedComplete"])
		self.assertEqual("internal-consistency", result["verificationMode"])
		self.assertEqual(1, result["selectedExperimentCount"])


if __name__ == "__main__":
	unittest.main()
