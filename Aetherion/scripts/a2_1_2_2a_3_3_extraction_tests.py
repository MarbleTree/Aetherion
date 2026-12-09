import copy
import csv
import gzip
import json
from pathlib import Path
import shutil
import sys
import tempfile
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


if __name__ == "__main__":
	unittest.main()
