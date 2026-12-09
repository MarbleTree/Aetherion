import hashlib
import json
import math
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import analysis


class MathematicalControlTests(unittest.TestCase):
	def test_constant_signal_is_preserved_by_every_sma_width(self):
		for width in (1, 2, 3, 5):
			self.assertEqual(100.0, analysis.sma_value([100.0] * width, width))

	def test_linear_sma_level_has_expected_displacement(self):
		self.assertEqual(106.125, analysis.linear_sma_level(100.0, 0.25, 25.0, 2))
		self.assertEqual(106.0, analysis.linear_sma_level(100.0, 0.25, 25.0, 3))
		self.assertEqual(105.75, analysis.linear_sma_level(100.0, 0.25, 25.0, 5))
		self.assertEqual(173.875, analysis.linear_sma_level(180.0, -0.25, 25.0, 2))

	def test_alternating_sma_even_cancellation_and_odd_attenuation(self):
		self.assertEqual(120.0, analysis.alternating_sma_level(120.0, 2.0, 11, 2))
		self.assertAlmostEqual(120.0 - 2.0 / 3.0, analysis.alternating_sma_level(120.0, 2.0, 11, 3))
		self.assertAlmostEqual(120.0 - 2.0 / 5.0, analysis.alternating_sma_level(120.0, 2.0, 11, 5))

	def test_periodic_response_has_expected_gain_and_phase_delay(self):
		gain, phase = analysis.frequency_response(20, 3)
		self.assertAlmostEqual(abs(math.sin(3 * math.pi / 20) / (3 * math.sin(math.pi / 20))), gain)
		self.assertAlmostEqual(-2 * math.pi / 20, phase)
		self.assertEqual((1.0, 0.0), analysis.frequency_response(20, 1))
		for period in (18, 7):
			for width in (2, 3, 5):
				gain, phase = analysis.frequency_response(period, width)
				omega = 2 * math.pi / period
				expected = abs(math.sin(width * omega / 2) / (width * math.sin(omega / 2)))
				self.assertAlmostEqual(expected, gain)
				self.assertAlmostEqual(-omega * (width - 1) / 2, phase)
		self.assertEqual({"E01": 1, "E02": 2, "E03": 3, "E04": 5}, analysis.TRANSFORM_WIDTHS)

	def test_theoretical_controls_cover_l05_and_both_l06_components(self):
		rows = analysis._theoretical_control_table()
		periodic = [row for row in rows if row["fixtureId"] in ("L05", "L06")]
		self.assertEqual({("L05", "20"), ("L06", "18"), ("L06", "7")},
						 {(row["fixtureId"], row["periodObservations"]) for row in periodic})
		self.assertEqual(9, len(periodic))
		self.assertEqual({"2", "3", "5"}, {row["smaWidthObservations"] for row in periodic})

	def test_contiguous_formula_requires_only_the_complete_local_tail(self):
		rows = [{"scheduledSessionOrdinal": str(value)} for value in (177, 179, 181, 182, 183)]
		self.assertTrue(analysis._contiguous_tail(rows, 3))
		self.assertFalse(analysis._contiguous_tail(rows, 5))

	def test_sma_rejects_insufficient_support(self):
		with self.assertRaises(ValueError):
			analysis.sma_value([1.0], 2)


class EvidenceHandlingTests(unittest.TestCase):
	def test_d09_chart_event_markers_follow_d10_variant_and_session_mapping(self):
		annotations = [
			{"fixtureId": "L04", "variantId": "compressed-d180", "eventType": "missing-scheduled-observation",
			 "scheduledEventOrdinal": "180", "eventDate": "2022-09-21"},
			{"fixtureId": "L04", "variantId": "delayed-d249", "eventType": "delayed-availability",
			 "scheduledEventOrdinal": "249", "eventDate": "2022-12-29"},
		]
		date_to_ordinal = {"2022-09-21": 180, "2022-12-29": 249}
		self.assertEqual([(180, "D180 missing scheduled observation", "--")],
						 analysis._variant_event_markers("L04", "compressed-d180", annotations, date_to_ordinal))
		self.assertEqual([(249, "D249 delayed availability", "-.")],
						 analysis._variant_event_markers("L04", "delayed-d249", annotations, date_to_ordinal))
		self.assertEqual([], analysis._variant_event_markers("L04", "baseline", annotations, date_to_ordinal))
		with self.assertRaisesRegex(ValueError, "date/ordinal mismatch"):
			analysis._variant_event_markers("L04", "compressed-d180", annotations, {"2022-09-21": 179})

	def test_schema_provenance_binds_historical_hash_and_committed_bytes_separately(self):
		compact = {"schemaSha256": analysis.extraction.HISTORICAL_SCHEMA_SHA256}
		d11_summary = {"schemaIdentity": {
			"schemaSha256": analysis.extraction.C03_ACCEPTED_SCHEMA_SHA256}}
		original_path = Path("derived_extraction_schema.v1.json")
		d11_path = Path("c03_agreement_schema.v1.json")
		def digest_for(path):
			if path == original_path:
				return analysis.extraction.COMMITTED_SCHEMA_SHA256, 4096
			return analysis.extraction.C03_COMMITTED_SCHEMA_SHA256, 2048
		with patch("analysis.sha256_file", side_effect=digest_for), \
				patch.object(analysis.extraction, "_validate_schema",
							 return_value=analysis.extraction.HISTORICAL_SCHEMA_SHA256), \
				patch.object(analysis.extraction, "_validate_c03_schema",
							 return_value=analysis.extraction.C03_ACCEPTED_SCHEMA_SHA256):
			self.assertEqual((analysis.extraction.COMMITTED_SCHEMA_SHA256,
						  analysis.extraction.C03_COMMITTED_SCHEMA_SHA256),
						 analysis._verify_schema_associations(compact, d11_summary, original_path, d11_path))
			compact["schemaSha256"] = analysis.extraction.COMMITTED_SCHEMA_SHA256
			with self.assertRaisesRegex(ValueError, "historical schema association"):
				analysis._verify_schema_associations(compact, d11_summary, original_path, d11_path)
			compact["schemaSha256"] = analysis.extraction.HISTORICAL_SCHEMA_SHA256
			d11_summary["schemaIdentity"]["schemaSha256"] = analysis.extraction.C03_COMMITTED_SCHEMA_SHA256
			with self.assertRaisesRegex(ValueError, "D11 compact manifest historical schema association"):
				analysis._verify_schema_associations(compact, d11_summary, original_path, d11_path)

	def test_exact_selected_fixture_variant_matrix(self):
		selected = analysis._selected_keys()
		self.assertEqual(18, len(selected))
		self.assertEqual({(f"L{i:02}", v) for i in range(1, 7) for v in analysis.VARIANTS}, selected)
		self.assertEqual("L04-compressed-d180.csv", analysis._source_filename("L04", "compressed-d180"))
		with self.assertRaisesRegex(ValueError, "unsupported accepted source variant"):
			analysis._source_filename("L04", "compressed-D180")

	def test_manifest_association_comes_from_d01_inventory(self):
		rows = [{"fixtureId": "L01", "variantId": "baseline", "manifestIdentity": "manifest-1"}]
		self.assertEqual({("L01", "baseline"): "manifest-1"}, analysis._manifest_identity_map(rows))
		with self.assertRaisesRegex(ValueError, "manifest identities are missing or duplicated"):
			analysis._manifest_identity_map(rows + rows)

	def test_selected_inventory_totals_reconcile_and_reject_a_changed_count(self):
		rows = []
		for fixture in analysis.FIXTURES:
			for variant in analysis.VARIANTS:
				rows.append({"scheduledOrigins": "23", "configurationSlots": "368",
					"eligibleConfigurations": "271" if variant == "baseline" else "270",
					"attemptedConfigurations": "271" if variant == "baseline" else "270",
					"successfulConfigurations": "271" if variant == "baseline" else "270",
					"ineligibleConfigurations": "97" if variant == "baseline" else "98",
					"failedConfigurations": "0", "aggregateRecords": "1872",
					"aggregateOriginAssociations": "43056"})
		totals = analysis._validate_scope_totals(rows)
		self.assertEqual(414, totals["scheduledOrigins"])
		self.assertEqual(775008, totals["aggregateOriginAssociations"])
		rows[0]["eligibleConfigurations"] = "272"
		with self.assertRaisesRegex(ValueError, "totals differ"):
			analysis._validate_scope_totals(rows)

	def test_d02_inventory_requires_sixteen_configurations_at_each_scheduled_origin(self):
		rows = [{"scheduleOrdinal": str(ordinal)} for ordinal in range(23) for _ in range(16)]
		analysis._validate_origin_configuration_inventory(rows, ("L01", "baseline"))
		with self.assertRaisesRegex(ValueError, "D02 origin/configuration inventory is incomplete"):
			analysis._validate_origin_configuration_inventory(rows[:-1], ("L01", "baseline"))

	def test_expectation_controls_reuse_untransformed_fitting_series(self):
		level_index = {("L01", "baseline", "W01", "E01", "original-fitting"): [{"value": "100"}]}
		self.assertEqual([{"value": "100"}],
					 analysis._raw_fitting_series(level_index, "L01", "baseline", "W01"))

	def test_direction_contingency_reports_exact_matching_and_total_counts(self):
		self.assertEqual("113/125", analysis._direction_contingency_count_label(
			{"directionContingencyJson": "[59,6,0,0,0,0,0,6,54]"}))
		self.assertEqual("NA", analysis._direction_contingency_count_label(
			{"directionContingencyJson": "[]"}))
		with self.assertRaisesRegex(ValueError, "3-by-3 count matrix"):
			analysis._direction_contingency_count_label({"directionContingencyJson": "[1,2]"})

	def test_d03_origin_ranges_use_all_origins_and_keep_status_and_source_rows(self):
		metrics = (analysis.METRIC_MEAN, analysis.METRIC_SD, analysis.METRIC_RMS_D1,
			analysis.METRIC_RMS_D2, analysis.METRIC_NET_CHANGE)
		rows = []
		origins = []
		for fixture, variant in analysis._selected_keys():
			for ordinal in range(23):
				excluded = (fixture, variant) == ("L01", "baseline") and ordinal < 3
				origins.append({"fixtureId": fixture, "variantId": variant, "windowIdentifier": "W02",
					"transformationIdentifier": "E01", "scheduleOrdinal": str(ordinal),
					"eligibilityStatus": "Excluded" if excluded else "Eligible",
					"executionStatus": "NotAttemptedPreflightExcluded" if excluded else "Succeeded",
					"_sourceRowNumber": str(ordinal + 1)})
			for metric in metrics:
				for ordinal in range(23):
					if (fixture, variant) == ("L01", "baseline") and ordinal < 3:
						continue
					undefined = (fixture, variant, metric, ordinal) == (
						"L01", "baseline", analysis.METRIC_MEAN, 22)
					rows.append({"fixtureId": fixture, "variantId": variant, "windowIdentifier": "W02",
						"transformationIdentifier": "E01", "metricIdentifier": metric,
						"scheduleOrdinal": str(ordinal), "valueJson": r"\N" if undefined else
							json.dumps({"value": str(ordinal)}), "status": "Undefined" if undefined else "Available",
						"unit": "source unit", "_sourceRowNumber": str(ordinal + 1)})
		summary = analysis._make_origin_range_table(rows, origins)
		self.assertEqual(90, len(summary))
		selected = next(row for row in summary if row["fixtureId"] == "L01" and
			row["variantId"] == "baseline" and row["metricIdentifier"] == analysis.METRIC_MEAN)
		self.assertEqual(("3.0", "21.0", "19", "23"),
					 (selected["minimumValue"], selected["maximumValue"], selected["validOriginCount"],
					  selected["scheduledOriginCount"]))
		self.assertEqual({"Available": 19, "Ineligible": 3, "Undefined": 1},
					 json.loads(selected["statusCountsJson"]))
		self.assertEqual(23, len(json.loads(selected["sourceRowsJson"])))
		with self.assertRaisesRegex(ValueError, "successful D02 configuration lacks D03 metric"):
			analysis._make_origin_range_table(rows[:-1], origins)

	def test_defined_zero_is_not_undefined_or_unavailable(self):
		self.assertEqual(0.0, analysis.accepted_float('{"value":"0","bits":"0000000000000000"}', "Defined"))
		self.assertIsNone(analysis.accepted_float('{"value":"0","bits":"0000000000000000"}', "Undefined"))
		self.assertIsNone(analysis.accepted_float(r"\N", "Unavailable"))

	def test_modified_input_digest_is_rejected(self):
		with tempfile.TemporaryDirectory() as temp:
			path = Path(temp) / "input.csv"
			path.write_bytes(b"accepted\n")
			digest = hashlib.sha256(path.read_bytes()).hexdigest()
			analysis._assert_digest(path, digest, 9)
			path.write_bytes(b"modified\n")
			with self.assertRaisesRegex(ValueError, "digest/size mismatch"):
				analysis._assert_digest(path, digest, 9)

	def test_d11_predicate_denominator_is_exact_and_roles_remain_separate(self):
		base = {
			"fixtureId": "L04", "variantId": "baseline", "referenceWindow": "W02", "alternateWindow": "W01",
			"transformationIdentifier": "E01", "comparisonDomain": "Levels", "populationKey": "P-test",
			"expectedSupportIdentity": "expected", "metricStatus": "Available",
		}
		rows = []
		for role, true_count in (("matrix-wide-primary-all-16", 2), ("pair-specific-supplementary", 1)):
			row = {**base, "supportRole": role}
			for predicate in ("endpoint", "stencil", "context", "numerical"):
				row.update({f"{predicate}Denominator": "3", f"{predicate}TrueCount": str(true_count),
							f"{predicate}FalseCount": str(3 - true_count), f"{predicate}UnestablishedCount": "0",
							f"{predicate}UnavailableCount": "0", f"{predicate}NotApplicableCount": "0",
							f"{predicate}FailureCount": "0"})
			rows.append(row)
		summary = analysis._aggregate_d11(rows)
		self.assertEqual(2, len(summary))
		self.assertEqual({"matrix-wide-primary-all-16", "pair-specific-supplementary"},
						 {row["supportRole"] for row in summary})
		self.assertEqual({"3"}, {row["endpointDenominator"] for row in summary})
		rows[0]["numericalTrueCount"] = "3"
		with self.assertRaisesRegex(ValueError, "do not reconcile"):
			analysis._aggregate_d11(rows)

	def test_deterministic_csv_bytes(self):
		rows = [{"fixtureId": "L01", "value": "0", "status": "Defined"},
				{"fixtureId": "L02", "value": r"\N", "status": "Unavailable"}]
		with tempfile.TemporaryDirectory() as temp:
			first = Path(temp) / "first.csv"
			second = Path(temp) / "second.csv"
			analysis._write_csv(first, rows)
			analysis._write_csv(second, rows)
			self.assertEqual(first.read_bytes(), second.read_bytes())
			self.assertIn(b"\\N", first.read_bytes())
			self.assertTrue(first.read_bytes().endswith(b"\n"))

	def test_deterministic_gzip_csv_binds_decoded_csv_content(self):
		rows = [{"fixtureId": "L01", "value": "0"}, {"fixtureId": "L02", "value": r"\N"}]
		with tempfile.TemporaryDirectory() as temp:
			first = Path(temp) / "first.csv.gz"
			second = Path(temp) / "second.csv.gz"
			analysis._write_csv(first, rows)
			analysis._write_csv(second, rows)
			self.assertEqual(first.read_bytes(), second.read_bytes())
			with analysis.gzip.open(first, "rb") as stream:
				content = stream.read()
			self.assertEqual(b"fixtureId,value\nL01,0\nL02,\\N\n", content)
			self.assertEqual((hashlib.sha256(content).hexdigest(), len(content)),
						 analysis._gzip_content_digest(first))

	def test_interrupted_publication_never_exposes_partial_destination(self):
		with tempfile.TemporaryDirectory() as temp:
			target = Path(temp) / "accepted-analysis"
			def interrupted(staging):
				(staging / "partial.csv").write_text("partial", encoding="utf-8")
				raise RuntimeError("simulated interruption")
			with self.assertRaisesRegex(RuntimeError, "simulated interruption"):
				analysis.run_atomic_publication(target, interrupted)
			self.assertFalse(target.exists())
			self.assertEqual([], list(Path(temp).glob(".accepted-analysis.staging-*")))

	def test_failed_analysis_verification_rolls_back_both_published_destinations(self):
		with tempfile.TemporaryDirectory() as temp:
			root = Path(temp)
			staging = root / ".staging"
			staging.mkdir()
			(staging / "report.md").write_bytes(b"report")
			output = root / "analysis"
			report_copy = root / "report.md"
			with patch("analysis.verify_analysis_output", side_effect=ValueError("verification failed")):
				with self.assertRaisesRegex(ValueError, "verification failed"):
					analysis._publish_analysis_and_report(staging, output, report_copy, b"report")
			self.assertFalse(output.exists())
			self.assertFalse(report_copy.exists())

	def test_failed_atomic_rename_cleans_staging_and_keeps_destination_absent(self):
		with tempfile.TemporaryDirectory() as temp:
			target = Path(temp) / "accepted-analysis"
			def complete(staging):
				(staging / "complete.csv").write_text("complete", encoding="utf-8")
			with patch("analysis.os.replace", side_effect=OSError("simulated publication failure")):
				with self.assertRaisesRegex(OSError, "simulated publication failure"):
					analysis.run_atomic_publication(target, complete)
			self.assertFalse(target.exists())
			self.assertEqual([], list(Path(temp).glob(".accepted-analysis.staging-*")))

	def test_analysis_manifest_binds_chart_to_existing_machine_table(self):
		with tempfile.TemporaryDirectory() as temp:
			output = Path(temp)
			source = output / "source.csv"
			chart = output / "chart.png"
			report = output / "report.md"
			source.write_bytes(b"source\n")
			chart.write_bytes(b"png")
			report.write_bytes(b"report\n")
			schema_path = Path(analysis.__file__).resolve().parent / "analysis_schema.v1.json"
			schema_digest, schema_bytes = analysis.sha256_file(schema_path)
			manifest = {
				"schema": analysis.ANALYSIS_SCHEMA, "schemaVersion": 1,
				"acceptedInputs": {"originalExtractionIdentity": analysis.EXPECTED_ORIGINAL_IDENTITY,
								   "d11ExtractionIdentity": analysis.EXPECTED_D11_IDENTITY},
				"analysisSchema": {"path": "analysis_schema.v1.json", "sha256": schema_digest, "bytes": schema_bytes},
				"deterministicTables": [{"path": "source.csv", "sha256": analysis.sha256_file(source)[0], "bytes": source.stat().st_size}],
				"charts": [{"path": "chart.png", "sha256": analysis.sha256_file(chart)[0], "bytes": chart.stat().st_size,
							"sourceTables": ["source.csv"]}],
				"report": {"path": "report.md", "sha256": analysis.sha256_file(report)[0], "bytes": report.stat().st_size},
			}
			identity = analysis._analysis_identity(manifest)
			manifest["analysisIdentity"] = identity
			manifest["report"]["scientificReportAssociation"] = identity
			(output / "analysis_manifest.v1.json").write_text(json.dumps(manifest), encoding="utf-8")
			self.assertEqual(identity, analysis.verify_analysis_output(output)["analysisIdentity"])
			source.write_bytes(b"modified\n")
			with self.assertRaisesRegex(ValueError, "digest/size mismatch"):
				analysis.verify_analysis_output(output)
			source.write_bytes(b"source\n")
			manifest["charts"][0]["sourceTables"] = ["missing.csv"]
			(output / "analysis_manifest.v1.json").write_text(json.dumps(manifest), encoding="utf-8")
			with self.assertRaisesRegex(ValueError, "source-table association"):
				analysis.verify_analysis_output(output)

	def test_output_manifest_detects_modified_chart_or_table(self):
		with tempfile.TemporaryDirectory() as temp:
			path = Path(temp) / "artifact"
			path.write_bytes(b"original")
			digest = hashlib.sha256(path.read_bytes()).hexdigest()
			path.write_bytes(b"changed")
			with self.assertRaisesRegex(ValueError, "digest/size mismatch"):
				analysis._assert_digest(path, digest, 8)


if __name__ == "__main__":
	unittest.main()
