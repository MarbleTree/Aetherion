import csv
import gzip
import hashlib
import json
import tempfile
import unittest
from pathlib import Path

from Aetherion.research.cp2_2 import analysis as cp2


class CP2PointOneTwoTests(unittest.TestCase):
	def test_isolated_impulse_sma_response_is_a_over_width(self):
		self.assertEqual([cp2.impulse_response(12, 3, n) for n in range(-1, 5)],
						 [0.0, 4.0, 4.0, 4.0, 0.0, 0.0])

	def test_persistent_step_transition_and_completion(self):
		self.assertEqual([cp2.step_response(8, 4, n) for n in range(-1, 5)],
						 [0.0, 2.0, 4.0, 6.0, 8.0, 8.0])

	def test_piecewise_linear_reversal_turning_rule_includes_flat_plateau(self):
		self.assertEqual(cp2.reversal_turning_interval(1), (150, 150))
		self.assertEqual(cp2.reversal_turning_interval(2), (150, 151))
		self.assertEqual(cp2.reversal_turning_interval(3), (151, 151))
		self.assertEqual(cp2.reversal_turning_interval(5), (152, 152))
		self.assertEqual(cp2.turning_rule([(149, 2.0), (150, 3.0), (151, 3.0), (152, 2.0)]),
						 (150, 150, 151))

	def test_trend_and_level_shift_are_separately_decomposed(self):
		result = cp2.trend_shift_components(210, [206, 207, 208, 209, 210], 5)
		self.assertAlmostEqual(result["trendLevel"], 130.4)
		self.assertAlmostEqual(result["trendLag"], -0.1)
		self.assertAlmostEqual(result["shiftLevel"], 1.2)
		self.assertAlmostEqual(result["trendResidual"], 0.1)
		self.assertAlmostEqual(result["shiftResidual"], 4.8)

	def test_event_origin_selection_uses_actual_scheduled_origins(self):
		origins = [{"fixtureId": "L07", "variantId": "baseline", "scheduleOrdinal": str(i),
					"scheduledSessionOrdinal": str(50 + i * 20)} for i in range(5)]
		annotations = [{"fixtureId": "L07", "variantId": "baseline", "eventType": "transient-shock",
						"scheduledEventOrdinal": "110", "availableAtUtc": "2022-01-01T22:00:00+00:00"}]
		selected = cp2.select_event_origins(origins, annotations)
		self.assertEqual(selected[("L07", "baseline")], {2, 3, 4})
		terminal_case = [{"fixtureId": "L09", "variantId": "baseline", "scheduleOrdinal": str(i),
			"scheduledSessionOrdinal": str(value)} for i, value in enumerate((146, 167, 398, 511))]
		turning_event = [{"fixtureId": "L09", "variantId": "baseline", "eventType": "slope-reversal",
			"scheduledEventOrdinal": "150", "availableAtUtc": "2022-01-01T22:00:00+00:00"}]
		selection = cp2._event_selection_by_annotation(terminal_case, turning_event)
		self.assertIn(3, selection[(('L09', 'baseline'), 'slope-reversal', '150')])

	def test_frozen_event_annotations_are_exact_and_variant_scoped(self):
		rows = []
		for fixture in cp2.FIXTURES:
			for variant in cp2.VARIANTS:
				for ordinal, date, event_type, magnitude, unit, persistent in cp2.FROZEN_EVENTS[fixture]:
					rows.append({"fixtureId": fixture, "variantId": variant, "eventType": event_type,
						"scheduledEventOrdinal": str(ordinal), "eventDate": date, "eventMagnitude": magnitude,
						"eventMagnitudeUnit": unit, "persistentBoundary": str(persistent).lower(),
						"annotationSource": "frozen fixture formula"})
				if variant == "compressed-d180":
					rows.append({"fixtureId": fixture, "variantId": variant,
						"eventType": "missing-scheduled-observation", "scheduledEventOrdinal": "180",
						"eventDate": "2022-09-21", "eventMagnitude": cp2.NULL,
						"eventMagnitudeUnit": cp2.NULL, "persistentBoundary": "false",
						"annotationSource": "frozen compressed-d180 variant definition"})
				if variant == "delayed-d249":
					rows.append({"fixtureId": fixture, "variantId": variant,
						"eventType": "delayed-availability", "scheduledEventOrdinal": "249",
						"eventDate": "2022-12-29", "eventMagnitude": cp2.NULL,
						"eventMagnitudeUnit": cp2.NULL, "persistentBoundary": "false",
						"annotationSource": "frozen delayed-d249 source definition"})
		cp2.validate_frozen_annotations(rows)
		rows[0]["eventMagnitude"] = "41"
		with self.assertRaisesRegex(ValueError, "frozen family"):
			cp2.validate_frozen_annotations(rows)

	def test_fitting_window_retention_is_distinct_from_sma_response_end(self):
		self.assertTrue(cp2.retained_in_window(150, 212, 63))
		self.assertFalse(cp2.retained_in_window(150, 213, 63))
		self.assertTrue(cp2.retained_in_window(150, 400, None))
		self.assertEqual(150 + 5 - 1, 154)
		self.assertEqual(150 + 5, 155)

	def test_event_boundary_brackets_use_actual_origins_and_keep_availability_separate(self):
		context = []
		for schedule, session in enumerate((146, 167, 209, 230)):
			available = session >= 150
			retained = available and session < 213
			context.append({"fixtureId": "L08", "variantId": "baseline",
				"eventType": "persistent-level-shift", "eventOrdinal": "150", "eventDate": "2022-08-09",
				"eventAvailableUtc": "2022-08-09T22:00:00+00:00", "analysisScheduleOrdinal": str(schedule),
				"analysisSessionOrdinal": str(session), "eventAvailableAtCutoff": str(available).lower(),
				"eventInFittingWindow": str(retained).lower(), "windowIdentifier": "W01",
				"transformationIdentifier": "E01", "D10SourceRow": "7"})
		bracket = cp2._event_boundary_brackets(context)[0]
		self.assertEqual(bracket["fittingExitCoordinate"], "213")
		self.assertEqual(bracket["exitBeforeSessionOrdinal"], "209")
		self.assertEqual(bracket["exitBeforeRetained"], "true")
		self.assertEqual(bracket["exitAfterSessionOrdinal"], "230")
		self.assertEqual(bracket["exitAfterRetained"], "false")
		self.assertEqual(bracket["firstAvailableSessionOrdinal"], "167")
		self.assertEqual(bracket["lastUnavailableSessionOrdinal"], "146")
		self.assertEqual(bracket["originDenominator"], "4")

	def test_all_origin_metric_ranges_include_ineligible_origins_in_coverage(self):
		d02 = [{"fixtureId": "L07", "variantId": "baseline", "windowIdentifier": "W02",
			"transformationIdentifier": "E01", "scheduleOrdinal": str(ordinal),
			"eligibilityStatus": "Ineligible" if ordinal == 22 else "Eligible",
			"executionStatus": "NotAttemptedPreflightExcluded" if ordinal == 22 else "Succeeded"}
			for ordinal in range(23)]
		d03 = [{"fixtureId": "L07", "variantId": "baseline", "windowIdentifier": "W02",
			"transformationIdentifier": "E01", "metricIdentifier": "population-sd", "unit": "source-value",
			"scheduleOrdinal": str(ordinal), "valueJson": json.dumps(float(ordinal)),
			"status": "Available", "realizedCount": "126"} for ordinal in range(22)]
		result = cp2._origin_ranges(d03, d02)[0]
		self.assertEqual(result["scheduledOriginRows"], "23")
		self.assertEqual(result["definedOriginCount"], "22")
		self.assertAlmostEqual(float(result["coverage"]), 22 / 23)
		self.assertEqual(result["statusCountsJson"], '{"Available":22,"Ineligible":1}')

	def test_compressed_gap_is_not_treated_as_contiguous_derivative_context(self):
		self.assertEqual(cp2.source_coordinate(179, "compressed-d180"), (181, 179))
		self.assertEqual(cp2.source_coordinate(180, "compressed-d180"), (None, None))
		self.assertEqual(cp2.source_coordinate(181, "compressed-d180"), (182, 180))
		self.assertFalse(cp2._is_contiguous([178, 179, 181]))
		self.assertTrue(cp2._is_contiguous([178, 179, 180]))

	def test_delayed_observation_availability_obeys_origin_cutoff(self):
		rows = [{"sessionDate": "2023-01-03", "scheduledSessionOrdinal": 249,
				 "availableAtUtc": "2023-01-03T23:00:00Z"}]
		self.assertEqual(cp2._available_source_rows(rows, "2023-01-03T22:00:00+00:00"), [])
		self.assertEqual(cp2._available_source_rows(rows, "2023-02-02T22:00:00+00:00"), rows)

	def test_event_source_waveform_preserves_compressed_gap_and_delayed_value(self):
		context = [{"fixtureId": "L07", "variantId": "compressed-d180", "eventType": "transient-shock",
			"eventOrdinal": "171", "eventDate": "2022-09-08", "windowIdentifier": "W02",
			"transformationIdentifier": "E01", "eventAvailableAtCutoff": "true",
			"analysisSessionOrdinal": "172", "analysisScheduleOrdinal": "8",
			"originCutoffUtc": "2022-09-08T22:00:00+00:00"}]
		sources = {("L07", "compressed-d180"): [
			{"scheduledSessionOrdinal": coordinate, "sessionDate": f"2022-09-{coordinate - 150:02d}",
			 "physicalSourceRow": coordinate + 2, "value": float(coordinate),
			 "availableAtUtc": "2022-09-07T22:00:00+00:00"} for coordinate in range(160, 180)] + [
			{"scheduledSessionOrdinal": 181, "sessionDate": "2022-09-18", "physicalSourceRow": 182,
			 "value": 181.0, "availableAtUtc": "2022-09-09T22:00:00+00:00"}]}
		rows = cp2._event_source_waveforms(context, sources)
		by_coordinate = {int(row["scheduledCoordinate"]): row for row in rows}
		self.assertEqual(by_coordinate[180]["status"], "missing-scheduled-support")
		self.assertEqual(by_coordinate[180]["eligibleObservationCoordinate"], cp2.NULL)
		self.assertEqual(by_coordinate[181]["status"], "unavailable-at-origin-cutoff")
		self.assertEqual(by_coordinate[181]["sourceValue"], cp2.NULL)

	def test_event_fitting_warmup_operand_and_derivative_membership_are_distinct(self):
		config = {"fixtureId": "L07", "variantId": "baseline", "scheduleOrdinal": "0",
			"scheduledSessionOrdinal": "6", "sessionDate": "d6", "originCutoffUtc": "2022-01-08T22:00:00+00:00",
			"windowIdentifier": "W02", "transformationIdentifier": "E03", "eligibilityStatus": "Eligible",
			"executionStatus": "Succeeded", "fittingStartSession": "d2", "fittingEndSession": "d6",
			"warmupStartSession": "d4", "warmupEndSession": "d6", "_sourceRowNumber": "10"}
		annotation = {"fixtureId": "L07", "variantId": "baseline", "eventType": "transient-shock",
			"scheduledEventOrdinal": "2", "eventDate": "d2", "eventMagnitude": "40",
			"eventMagnitudeUnit": "source-value", "persistentBoundary": "false", "_sourceRowNumber": "20"}
		sources = [{"sessionDate": f"d{i}", "scheduledSessionOrdinal": i, "physicalSourceRow": i + 2,
			"value": 130.0 + (40.0 if i == 2 else 0.0), "availableAtUtc": "2022-01-08T22:00:00+00:00",
			"providerRevisionIdentifier": "rev"} for i in range(7)]
		rows = cp2._event_context_rows([config], [annotation], {("L07", "baseline"): sources},
			{f"d{i}": i for i in range(7)})
		self.assertEqual(len(rows), 1)
		self.assertEqual(rows[0]["eventInFittingWindow"], "true")
		self.assertEqual(rows[0]["eventInExternalWarmup"], "false")
		self.assertEqual(rows[0]["eventInCurrentEndpointTransformationOperands"], "false")
		self.assertEqual(rows[0]["eventInFirstDifferenceDerivativeContext"], "false")
		self.assertEqual(rows[0]["eventInSecondDifferenceDerivativeContext"], "true")

	def test_waveform_check_retains_derivative_stencil_coverage(self):
		config = {"transformationIdentifier": "E03", "windowIdentifier": "W02",
			"configurationStatus": "Succeeded"}
		origin = {"scheduleOrdinal": "8", "scheduledSessionOrdinal": "171", "sessionDate": "2022-09-07"}
		check = cp2._check_record("L07", "baseline", {"eventType": "transient-shock",
			"scheduledEventOrdinal": "170"}, origin, config, "FirstDifferences", 171,
			"2022-09-07", 0.25, 0.25, "0", "test source", [149, 150, 151, 152])
		self.assertEqual(check["supportNumerator"], "4")
		self.assertEqual(check["supportDenominator"], "4")
		self.assertEqual(check["supportCoverage"], "1")

	def test_transient_profile_reports_attenuation_and_complete_difference_edges(self):
		checks = []
		for domain, value in (("Levels", 130 + 40 / 3), ("EndpointAlignedResiduals", 40 * 2 / 3),
			("FirstDifferences", 40 / 3), ("SecondDifferences", 40 / 3)):
			checks.append({"fixtureId": "L07", "variantId": "baseline", "eventType": "transient-shock",
				"eventOrdinal": "150", "eventMagnitude": "40", "analysisScheduleOrdinal": "8",
				"windowIdentifier": "W02", "transformationIdentifier": "E03", "scheduledCoordinate": "150",
				"domain": domain, "operandContinuity": "contiguous", "actual": repr(value),
				"unit": "source-value", "supportNumerator": "4", "supportDenominator": "4",
				"supportCoverage": "1"})
		source = [{"fixtureId": "L07", "variantId": "baseline", "eventType": "transient-shock",
			"eventOrdinal": "150", "analysisScheduleOrdinal": "8"}]
		profile = cp2._transient_response_profile(checks, source)
		self.assertEqual(len(profile), 4)
		self.assertTrue(all(row["status"] == "directly-consistent" for row in profile))
		levels = next(row for row in profile if row["domain"] == "Levels")
		self.assertAlmostEqual(float(levels["actualEventContribution"]), 40 / 3)
		self.assertAlmostEqual(float(levels["idealEventContribution"]), 40 / 3)

	def test_step_profile_distinguishes_local_completion_from_historical_retention(self):
		checks = []
		for domain, value in (("Levels", 120 + 8 / 3), ("EndpointAlignedResiduals", 8 * 2 / 3),
			("FirstDifferences", 8 / 3), ("SecondDifferences", 8 / 3)):
			checks.append({"fixtureId": "L08", "variantId": "baseline", "eventType": "persistent-level-shift",
				"eventOrdinal": "150", "eventMagnitude": "8", "analysisScheduleOrdinal": "8",
				"windowIdentifier": "W02", "transformationIdentifier": "E03", "scheduledCoordinate": "150",
				"domain": domain, "operandContinuity": "contiguous", "actual": repr(value),
				"unit": "source-value", "supportNumerator": "4", "supportDenominator": "4",
				"supportCoverage": "1"})
		source = [{"fixtureId": "L08", "variantId": "baseline", "eventType": "persistent-level-shift",
			"eventOrdinal": "150", "analysisScheduleOrdinal": "8"}]
		profile = cp2._step_response_profile(checks, source)
		self.assertEqual(len(profile), 4)
		self.assertTrue(all(row["status"] == "directly-consistent" for row in profile))
		self.assertEqual({row["localResponseCompletionCoordinate"] for row in profile}, {"152"})

	def test_c01_primary_join_never_substitutes_pair_specific_member(self):
		d04 = [{"fixtureId": "L07", "variantId": "baseline", "scheduleOrdinal": "22",
			"populationRole": "pair-specific-supplementary", "populationKey": "pair-key",
			"sharedPrimaryPopulationKey": "primary-key", "windowIdentifier": "W02",
			"transformationIdentifier": "E02", "metricIdentifier": "ratio", "valueJson": "0.5",
			"status": "Available", "expectedCount": "5", "realizedCount": "5"}]
		member = {"fixtureId": "L07", "variantId": "baseline", "scheduleOrdinal": "22",
			"populationKey": "primary-key", "supportRole": "complete-fourway-primary",
			"expectedEligible": "false", "realizedMember": "false", "realizedState": "Excluded",
			"expectedPopulationIdentity": "", "realizedPopulationIdentity": ""}
		primary = cp2.cp21._c01_population_view(d04, [member], "complete-fourway-primary")[0]
		supplementary = cp2.cp21._c01_population_view(d04, [member], "pair-specific-supplementary")[0]
		self.assertEqual(primary["viewValueJson"], cp2.NULL)
		self.assertEqual(primary["viewStatus"], "Unavailable")
		self.assertEqual(supplementary["viewValueJson"], "0.5")
		self.assertEqual(primary["viewPopulationKey"], "primary-key")
		self.assertEqual(supplementary["viewPopulationKey"], "pair-key")

	def test_d11_summaries_do_not_pool_different_support_identities(self):
		common = {"fixtureId": "L07", "variantId": "baseline", "scheduleOrdinal": "5", "sessionDate": "2022-01-01",
			"referenceWindow": "W02", "alternateWindow": "W01", "transformationIdentifier": "E01",
			"comparisonDomain": "Levels", "supportRole": "pair-specific-supplementary", "populationKey": "pair",
			"expectedSupportIdentity": "expected", "realizedSupportIdentity": "realized",
			"endpointTrueCount": "1", "endpointFalseCount": "0", "endpointUnestablishedCount": "0",
			"endpointDenominator": "1", "endpointUnavailableCount": "0", "endpointNotApplicableCount": "0",
			"endpointFailureCount": "0", "stencilTrueCount": "1", "stencilFalseCount": "0",
			"stencilUnestablishedCount": "0", "stencilDenominator": "1", "stencilUnavailableCount": "0",
			"stencilNotApplicableCount": "0", "stencilFailureCount": "0", "contextTrueCount": "1",
			"contextFalseCount": "0", "contextUnestablishedCount": "0", "contextDenominator": "1",
			"contextUnavailableCount": "0", "contextNotApplicableCount": "0", "contextFailureCount": "0",
			"numericalTrueCount": "1", "numericalFalseCount": "0", "numericalUnestablishedCount": "0",
			"numericalDenominator": "1", "numericalUnavailableCount": "0", "numericalNotApplicableCount": "0",
			"numericalFailureCount": "0"}
		rows = [dict(common), {**common, "realizedSupportIdentity": "other-support"}]
		summary = cp2._d11_summary(rows)
		self.assertEqual(len([r for r in summary if r["predicate"] == "endpoint"]), 2)
		self.assertTrue(all(r["denominator"] == "1" for r in summary if r["predicate"] == "endpoint"))

	def test_deterministic_gzip_table_and_chart_association(self):
		rows = [{"a": "1", "b": "two"}, {"a": "2", "b": "three"}]
		with tempfile.TemporaryDirectory() as directory:
			first, second = Path(directory) / "one.csv.gz", Path(directory) / "two.csv.gz"
			self.assertEqual(cp2._write_csv_gz(first, rows), 2)
			self.assertEqual(cp2._write_csv_gz(second, rows), 2)
			self.assertEqual(first.read_bytes(), second.read_bytes())
		cp2.validate_chart_associations([{"path": "a.png", "sourceTables": ["one.csv.gz"]}], {"one.csv.gz"})
		with self.assertRaises(ValueError):
			cp2.validate_chart_associations([{"path": "a.png", "sourceTables": ["missing.csv.gz"]}], {"one.csv.gz"})

	def test_modified_pinned_input_is_rejected(self):
		with tempfile.TemporaryDirectory() as directory:
			path = Path(directory) / "source.csv"
			path.write_text("accepted", encoding="utf-8")
			digest = hashlib.sha256(b"accepted").hexdigest()
			cp2.verify_pinned_file(path, digest, 8)
			path.write_text("modified", encoding="utf-8")
			with self.assertRaisesRegex(ValueError, "pinned input"):
				cp2.verify_pinned_file(path, digest, 8)

	def test_manifest_validation_and_table_corruption_rejection(self):
		with tempfile.TemporaryDirectory() as directory:
			root = Path(directory)
			table_path = root / "table.csv.gz"
			cp2._write_csv_gz(table_path, [{"value": "1"}])
			table_inventory = cp2._table_inventory(root, [table_path.name])
			chart_path = root / "chart.png"
			chart_path.write_bytes(b"not-a-rendered-png")
			chart_digest, chart_size = cp2.sha256_file(chart_path)
			report_path = root / "report.md"
			report_path.write_text("report", encoding="utf-8")
			report_digest, report_size = cp2.sha256_file(report_path)
			material = {"fixture": "L07"}
			schema_digest, schema_bytes = cp2.sha256_file(cp2.RESEARCH_DIR / "analysis_schema.v1.json")
			manifest = {"schema": cp2.SCHEMA, "schemaVersion": 1,
				"acceptedInputs": {"originalExtractionIdentity": cp2.ORIGINAL_IDENTITY,
					"d11ExtractionIdentity": cp2.D11_IDENTITY, "cp2_1AnalysisIdentity": cp2.CP2_1_IDENTITY,
					"cp2_1R1Identity": cp2.CP2_1_R1_IDENTITY},
				"analysisSchema": {"path": "analysis_schema.v1.json", "sha256": schema_digest, "bytes": schema_bytes},
				"tables": table_inventory, "charts": [{"path": chart_path.name, "sha256": chart_digest,
					"bytes": chart_size, "sourceTables": [table_path.name]}],
				"report": {"path": report_path.name, "sha256": report_digest, "bytes": report_size},
				"identityMaterial": material, "analysisIdentity": cp2._manifest_identity({"identityMaterial": material})}
			(root / "analysis_manifest.v1.json").write_text(json.dumps(manifest), encoding="utf-8")
			self.assertTrue(cp2._verify_package(root)["acceptedInputsVerified"])
			table_path.write_bytes(b"corrupt")
			with self.assertRaisesRegex(ValueError, "table digest"):
				cp2._verify_package(root)

	def test_interrupted_publication_leaves_no_partial_destination(self):
		with tempfile.TemporaryDirectory() as directory:
			output = Path(directory) / "published"
			def fail(staging):
				(staging / "partial.txt").write_text("partial", encoding="utf-8")
				raise RuntimeError("simulated interruption")
			with self.assertRaisesRegex(RuntimeError, "interruption"):
				cp2._publish_new_directory(output, fail)
			self.assertFalse(output.exists())
			self.assertEqual(list(Path(directory).glob(".published.staging-*")), [])


if __name__ == "__main__":
	unittest.main()
