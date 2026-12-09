import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from Aetherion.research.cp2_2 import analysis as cp2
from Aetherion.research.cp2_2 import refinement_r1 as r1


class CP2PointTwoR1Tests(unittest.TestCase):
	def _config(self, eligible=False):
		return {"eligibilityStatus": "Eligible" if eligible else "Ineligible",
			"executionStatus": "Succeeded" if eligible else "NotAttemptedPreflightExcluded"}

	def _synthetic_transient_inventory(self):
		summaries, waveforms = [], []
		for fixture in ("L07", "L15"):
			for ordinal, date, event_type, amplitude, unit, _ in cp2.FROZEN_EVENTS[fixture]:
				if event_type != "transient-shock":
					continue
				for variant in cp2.VARIANTS:
					for transform in cp2.TRANSFORMS:
						width = cp2.WIDTHS[transform]
						count = 4 * (width + 3)
						summaries.append({"fixtureId": fixture, "variantId": variant, "eventOrdinal": str(ordinal),
							"transformationIdentifier": transform, "disposition": "evaluated", "profileRowCount": str(count)})
						for domain in r1.DOMAINS:
							for coordinate in range(ordinal - 1, ordinal + width + 2):
								waveforms.append({"fixtureId": fixture, "variantId": variant, "eventOrdinal": str(ordinal),
									"transformationIdentifier": transform, "domain": domain, "scheduledCoordinate": str(coordinate),
									"windowIdentifier": "W02", "supportRole": "R1-eligible-W02-complete-event-response",
									"status": "directly-consistent"})
		return summaries, waveforms

	def _synthetic_event_sources(self):
		rows = [{"variantId": "baseline", "eventType": "transient-shock", "eventOrdinal": "150",
			"analysisSessionOrdinal": "150", "status": "Available", "scheduledCoordinate": "150",
			"eligibleObservationCoordinate": "150", "eventAvailableUtc": cp2.NULL, "originCutoffUtc": cp2.NULL},
			{"variantId": "compressed-d180", "eventType": "missing-scheduled-observation", "eventOrdinal": "180",
			"analysisSessionOrdinal": "181", "status": "Available", "scheduledCoordinate": "181",
			"eligibleObservationCoordinate": "180", "eventAvailableUtc": cp2.NULL, "originCutoffUtc": cp2.NULL}]
		for session, mapping in (("251", (cp2.NULL, "249", "250")), ("252", ("249", "250", "251"))):
			cutoff = "2023-01-03T22:00:00+00:00" if session == "251" else "2023-01-04T22:00:00+00:00"
			for coordinate, eligible in zip((249, 250, 251), mapping):
				rows.append({"variantId": "delayed-d249", "eventType": "delayed-availability", "eventOrdinal": "249",
					"analysisSessionOrdinal": session, "scheduledCoordinate": str(coordinate),
					"eventAvailableUtc": "2023-01-03T23:00:00Z", "originCutoffUtc": cutoff,
					"eligibleObservationCoordinate": eligible,
					"status": "delayed-unavailable-at-origin-cutoff" if eligible == cp2.NULL else "Available"})
		return rows

	def _write_synthetic_manifest(self, root):
		summaries, waveforms = self._synthetic_transient_inventory()
		table_data = {name: [{"value": "1"}] for name in r1.TABLE_NAMES}
		table_data["r1_transient_event_response.csv.gz"] = summaries
		table_data["r1_transient_response_waveforms.csv.gz"] = waveforms
		table_data["r1_event_source_waveforms.csv.gz"] = self._synthetic_event_sources()
		tables = r1._table_inventory(root, table_data)
		charts = []
		for index, (name, sources) in enumerate(r1.CHART_SOURCE_ASSOCIATIONS):
			path = root / name
			path.write_bytes(f"png-{index}".encode("ascii"))
			digest, size = cp2.sha256_file(path)
			charts.append({"path": name, "sha256": digest, "bytes": size, "sourceTables": list(sources)})
		report_path = root / r1.REPORT_FILENAME
		report_path.write_text("accepted report\n", encoding="utf-8")
		report_digest, report_size = cp2.sha256_file(report_path)
		schema = r1.CP2_RESEARCH_DIR / "refinement_r1_schema.v1.json"
		schema_digest, schema_size = cp2.sha256_file(schema)
		accepted_gate = {"d01ExperimentCount": 45, "d01DerivedRecordCount": 2617590,
			"d11AcceptedComplete": True, "d11RowCount": 99360,
			"d11D06AssociationsReconciled": 99360, "d01Identity": cp2.ORIGINAL_IDENTITY,
			"d11Identity": cp2.D11_IDENTITY}
		accepted_inputs = {"originalExtractionIdentity": cp2.ORIGINAL_IDENTITY,
			"d11ExtractionIdentity": cp2.D11_IDENTITY,
			"cp2_1AnalysisIdentity": r1.CP2_1_ANALYSIS_IDENTITY,
			"cp2_1R1Identity": r1.CP2_1_R1_IDENTITY,
			"cp2_1PackageManifestSha256": "a" * 64,
			"cp2_1R1ManifestSha256": "b" * 64,
			"originalCP2_2ManifestSha256": "c" * 64,
			"acceptedEvidenceGate": accepted_gate}
		policy = {"path": r1.R1_EXPECTATIONS_PATH, "revision": r1.R1_EXPECTATIONS_REVISION,
			"window": "W02", "originOrder": "earliest actual scheduled origin per event/variant/transformation",
			"requiredRelativeCoordinates": "-1 through m+1 inclusive", "requiredDomains": list(r1.DOMAINS),
			"supplementaryView": "L15 s=80 W01 separately labeled"}
		implementation = {"branch": "draft/A2.1.2.2a.3.3-CP2.2", "revision": "d" * 40,
			"workingTree": "clean", "predeclaredPolicyRevision": r1.R1_EXPECTATIONS_REVISION,
			"files": [{"path": name, "sha256": "e" * 64, "bytes": 100} for name in r1.IMPLEMENTATION_PATHS],
			"pythonVersion": "test", "platform": "test"}
		selection = {"transientEventTransformationCellCount": 60,
			"transientDispositionCounts": {"evaluated": 60}, "selectedD09OriginCount": 58,
			"l09SelectedOriginCount": 37,
			"coordinateMappingPolicy": "cutoff-admitted complete ordered source observations indexed from zero",
			"coordinateMappingVerification": {"baselineIdentityRows": 1, "compressedMappedRows": 1,
				"delayedPreAdmissionOrigin": "251", "delayedPostAdmissionOrigin": "252"}}
		material = {"schema": r1.R1_SCHEMA, "schemaVersion": 1,
			"startingRevision": r1.R1_STARTING_REVISION, "startingWorkingTree": "clean",
			"r1Schema": {"path": schema.name, "sha256": schema_digest, "bytes": schema_size},
			"originalCP2_2AnalysisIdentity": r1.ORIGINAL_ANALYSIS_IDENTITY,
			"acceptedInputs": accepted_inputs, "frozenExpectationsRevision": cp2.EXPECTATIONS_REVISION,
			"refinedSelectionPolicy": policy, "implementation": implementation, "selection": selection,
			"tables": tables,
			"chartAssociations": [{"path": chart["path"], "sourceTables": chart["sourceTables"]} for chart in charts],
			"plottingDependencyVersions": {"matplotlib": "test"},
			"deterministicTablesVersusPng": "table content is deterministic; PNG byte encoding is environment-dependent"}
		manifest = {"schema": r1.R1_SCHEMA, "schemaVersion": 1,
			"refinementIdentity": "", "identityMaterial": material,
			"originalAnalysisIdentity": r1.ORIGINAL_ANALYSIS_IDENTITY,
			"originalCP2_2AnalysisPackage": {"identity": r1.ORIGINAL_ANALYSIS_IDENTITY,
				"manifestSha256": accepted_inputs["originalCP2_2ManifestSha256"],
				"preserved": True, "historicalWaveformCheckCount": 2893122},
			"acceptedInputs": accepted_inputs,
			"acceptedEvidenceVerification": {
				"d01": {"experimentCount": 45, "datasetRows": 2617590,
					"verifiedExtractionIdentity": cp2.ORIGINAL_IDENTITY},
				"d11": {"acceptedComplete": True, "rowCount": 99360,
					"acceptedD06RowsReconciled": 99360, "agreementExtractionIdentity": cp2.D11_IDENTITY}},
			"cp2_1AnalysisIdentity": r1.CP2_1_ANALYSIS_IDENTITY,
			"cp2_1R1Identity": r1.CP2_1_R1_IDENTITY,
			"expectations": {"path": r1.EXPECTED_FROZEN_EXPECTATIONS_PATH,
				"revision": cp2.EXPECTATIONS_REVISION},
			"refinedSelectionPolicy": policy, "implementation": implementation, "selection": selection,
			"r1Schema": material["r1Schema"], "tables": tables, "charts": charts,
			"report": {"path": report_path.name, "sha256": report_digest, "bytes": report_size,
				"copyRelativePath": "Aetherion/docs/" + r1.REPORT_FILENAME,
				"copySha256": report_digest, "copyBytes": report_size}, "resources": {}}
		manifest["refinementIdentity"] = r1._manifest_identity(manifest)
		(root / "r1_manifest.v1.json").write_text(json.dumps(manifest), encoding="utf-8")
		return json.loads(json.dumps(manifest))

	def _event_checks(self, event, transform="E01", omit=None):
		width = cp2.WIDTHS[transform]
		amplitude = float(event["eventMagnitude"])
		baseline = 100.0
		checks = []
		for domain in r1.DOMAINS:
			for coordinate in range(int(event["scheduledEventOrdinal"]) - 1,
								int(event["scheduledEventOrdinal"]) + width + 2):
				if (domain, coordinate) == omit:
					continue
				relative = coordinate - int(event["scheduledEventOrdinal"])
				contribution = r1._ideal_impulse_contribution(amplitude, width, relative, domain)
				actual = baseline + contribution if domain == "Levels" else contribution
				stencil = 0 if domain in ("Levels", "EndpointAlignedResiduals") else (1 if domain == "FirstDifferences" else 2)
				denominator = width + stencil
				operands = list(range(coordinate - denominator + 1, coordinate + 1))
				checks.append({"windowIdentifier": "W02", "transformationIdentifier": transform,
					"domain": domain, "scheduledCoordinate": str(coordinate), "actual": format(actual, ".17g"),
					"measurementStatus": "directly-consistent", "supportNumerator": str(denominator),
					"supportDenominator": str(denominator), "operandScheduledOrdinals": ";".join(map(str, operands)),
					"operandContinuity": "contiguous", "transformationContextSha256": "a" * 64,
					"acceptedD09ManifestIdentity": "accepted-d01", "unit": r1.DOMAIN_UNITS[domain],
					"supportReason": "complete"})
		return checks

	def test_transient_selection_skips_ineligible_and_incomplete_origins(self):
		event = {"fixtureId": "L15", "variantId": "baseline", "eventType": "transient-shock",
			"scheduledEventOrdinal": "80", "eventDate": "2022-04-01", "eventMagnitude": "30",
			"eventMagnitudeUnit": "source-value"}
		source = {"sessionDate": event["eventDate"], "scheduledSessionOrdinal": 80,
			"availableAtUtc": "2022-04-01T20:00:00Z", "value": "130", "physicalSourceRow": "81"}
		origins = [{"fixtureId": "L15", "variantId": "baseline", "scheduleOrdinal": str(schedule),
			"scheduledSessionOrdinal": str(session), "originCutoffUtc": "2022-04-02T00:00:00Z"}
			for schedule, session in enumerate((79, 81, 82))]
		configs = {}
		for schedule in range(3):
			configs[("L15", "baseline"), str(schedule)] = {
				(window, transform): self._config(eligible=(schedule > 0 and transform == "E01"))
				for window in cp2.WINDOWS for transform in cp2.TRANSFORMS}
		data = {"sources": {("L15", "baseline"): [source]},
			"D01": [{"fixtureId": "L15", "variantId": "baseline", "manifestIdentity": "accepted-d01"}],
			"dateToOrdinal": {event["eventDate"]: 80}}
		def waveform_records(key, origin, selected_event, response, source_rows, date_map, config_rows):
			if origin["scheduleOrdinal"] == "1":
				checks = self._event_checks(selected_event, omit=("SecondDifferences", 79))
			else:
				checks = self._event_checks(selected_event)
			return checks, [], []
		with patch.object(r1, "_query_accepted_context", return_value={}), \
			patch.object(cp2, "_waveform_records", side_effect=waveform_records):
			profiles, summaries, candidates = r1._select_transient_profiles([event], data,
				{("L15", "baseline"): origins}, configs, Path("unused"), Path("unused"), {},
				{"queryCalls": 0, "segmentReads": 0}, "W02", "principal")
		selected = next(row for row in summaries if row["transformationIdentifier"] == "E01")
		self.assertEqual(selected["analysisScheduleOrdinal"], "2")
		self.assertEqual(selected["disposition"], "evaluated")
		self.assertEqual(next(row["candidateDisposition"] for row in candidates
			if row["analysisScheduleOrdinal"] == "0" and row["transformationIdentifier"] == "E01"),
			"skipped-ineligible-origin")
		self.assertEqual(next(row["candidateDisposition"] for row in candidates
			if row["analysisScheduleOrdinal"] == "1" and row["transformationIdentifier"] == "E01"),
			"incomplete-response-support")
		self.assertEqual(len([row for row in profiles if row["transformationIdentifier"] == "E01"]), 16)
		self.assertEqual(len(summaries), 4)

	def test_origin_maps_expose_schedule_lookup_and_sorted_actual_origin_sequence(self):
		rows = [{"fixtureId": "L15", "variantId": "baseline", "scheduleOrdinal": schedule,
			"scheduledSessionOrdinal": session, "sessionDate": str(session), "originCutoffUtc": "2022-04-02T00:00:00Z",
			"windowIdentifier": "W02", "transformationIdentifier": "E01"}
			for schedule, session in (("1", "81"), ("0", "79"))]
		origin_by_schedule, _, ordered = r1._origin_maps(rows)
		self.assertEqual(origin_by_schedule[("L15", "baseline")]["0"]["scheduledSessionOrdinal"], "79")
		self.assertEqual([row["scheduleOrdinal"] for row in ordered[("L15", "baseline")]], ["0", "1"])

	def test_transient_chart_uses_complete_response_profile_support_role(self):
		rows = []
		for fixture, events in cp2.FROZEN_EVENTS.items():
			for ordinal, date, event_type, amplitude, _, _ in events:
				if event_type != "transient-shock":
					continue
				for transform in cp2.TRANSFORMS:
					for domain in r1.DOMAINS:
						rows.append({"fixtureId": fixture, "variantId": "baseline", "eventOrdinal": str(ordinal),
							"eventDate": date, "eventAmplitude": amplitude, "supportRole": "R1-eligible-W02-complete-event-response",
							"domain": domain, "transformationIdentifier": transform, "eventRelativeCoordinate": "0",
							"actualEventContribution": "0", "expectedEventContribution": "0"})
		with tempfile.TemporaryDirectory() as temp_dir:
			path = Path(temp_dir) / "transient.png"
			chart = r1._render_transient_chart(rows, "baseline", path)
			self.assertTrue(path.is_file())
			self.assertEqual(chart["sourceTables"], ["r1_transient_event_response.csv.gz",
				"r1_transient_response_waveforms.csv.gz"])

	def test_c02_chart_renders_every_transformation_with_authoritative_styles(self):
		rows = [{"fixtureId": fixture, "variantId": "baseline", "alternateWindow": alternate,
			"transformationIdentifier": transform,
			"metricIdentifier": "aetherion.descriptive.signal.standard-deviation.population.v1",
			"scheduleOrdinal": "0", "signedDifferenceJson": '{"value":"1"}', "differenceStatus": "Available"}
			for fixture in cp2.FIXTURES for alternate in ("W01", "W03", "W04")
			for transform in cp2.TRANSFORMS]
		summaries = [{"metricUnit": "USD/normalized-adjusted-close"}]
		original_subplots = r1.plt.subplots
		captured = {}
		def capture_subplots(*args, **kwargs):
			figure, axes = original_subplots(*args, **kwargs)
			captured["axes"] = axes
			return figure, axes
		with tempfile.TemporaryDirectory() as temp_dir, patch.object(r1.plt, "subplots", side_effect=capture_subplots):
			r1._render_c02_chart(rows, summaries, Path(temp_dir) / "c02.png")
		self.assertEqual(len(captured["axes"][0].lines), 13)

	def test_publication_reads_report_from_moved_output_and_verifies_copy(self):
		with tempfile.TemporaryDirectory() as temp_dir:
			root = Path(temp_dir)
			staging, output, report_copy = root / "staging", root / "output", root / "report.md"
			staging.mkdir()
			(staging / r1.REPORT_FILENAME).write_bytes(b"complete report")
			with patch.object(r1, "verify_r1_output", return_value={"verified": True}) as verify:
				result = r1._publish_r1_output(staging, output, report_copy)
				self.assertEqual(result, {"verified": True})
				self.assertEqual((output / r1.REPORT_FILENAME).read_bytes(), b"complete report")
				self.assertEqual(report_copy.read_bytes(), b"complete report")
				verify.assert_called_once_with(output, report_copy, expected_identity=None)

	def test_publication_failure_removes_partial_output_and_report_copy(self):
		with tempfile.TemporaryDirectory() as temp_dir:
			root = Path(temp_dir)
			staging, output, report_copy = root / "staging", root / "output", root / "report.md"
			staging.mkdir()
			(staging / r1.REPORT_FILENAME).write_bytes(b"complete report")
			with patch.object(r1, "verify_r1_output", side_effect=RuntimeError("verification failed")):
				with self.assertRaisesRegex(RuntimeError, "verification failed"):
					r1._publish_r1_output(staging, output, report_copy)
			self.assertFalse(output.exists())
			self.assertFalse(report_copy.exists())

	def test_missing_transient_source_creates_explicit_unavailable_profiles(self):
		event = {"fixtureId": "L15", "variantId": "baseline", "eventType": "transient-shock",
			"scheduledEventOrdinal": "80", "eventDate": "2022-04-01", "eventMagnitude": "30",
			"eventMagnitudeUnit": "source-value"}
		origin = {"fixtureId": "L15", "variantId": "baseline", "scheduleOrdinal": "0",
			"scheduledSessionOrdinal": "83", "originCutoffUtc": "2022-04-02T00:00:00Z"}
		configs = {(('L15', 'baseline'), '0'): {
			(window, transform): self._config(True)
			for window in cp2.WINDOWS for transform in cp2.TRANSFORMS}}
		data = {"sources": {("L15", "baseline"): []},
			"D01": [{"fixtureId": "L15", "variantId": "baseline", "manifestIdentity": "accepted-d01"}],
			"dateToOrdinal": {event["eventDate"]: 80}}
		with patch.object(r1, "_query_accepted_context", side_effect=AssertionError("must not query D09")):
			profiles, summaries, candidates = r1._select_transient_profiles([event], data,
				{("L15", "baseline"): [origin]}, configs, Path("unused"), Path("unused"), {},
				{"queryCalls": 0, "segmentReads": 0}, "W02", "principal")
		self.assertEqual({row["disposition"] for row in summaries}, {"unavailable"})
		self.assertEqual(len(summaries), 4)
		self.assertEqual(len(profiles), sum(4 * (cp2.WIDTHS[transform] + 3) for transform in cp2.TRANSFORMS))
		self.assertTrue(all(row["status"] == "unavailable" for row in profiles))
		self.assertEqual({row["candidateDisposition"] for row in candidates}, {"unavailable-event-source"})

	def test_unexpected_accepted_waveform_blocks_transient_selection(self):
		row = {"windowIdentifier": "W02", "transformationIdentifier": "E01", "domain": "Levels",
			"scheduledCoordinate": "79", "actual": "1", "measurementStatus": "unexpected"}
		with self.assertRaisesRegex(ValueError, "unexpected accepted D09"):
			r1._response_rows([row], "L15", "baseline", {"scheduledEventOrdinal": "80"},
				"accepted-d01", "W02", "E01")

	def _d05(self, unit="USD/normalized-adjusted-close", status="Available", value="1"):
		metric = "aetherion.descriptive.signal.standard-deviation.population.v1"
		defined = status == "Available"
		alternate_value = 10 + float(value)
		return {"fixtureId": "L07", "variantId": "baseline", "metricIdentifier": metric,
			"transformationIdentifier": "E01", "referenceWindow": "W02", "alternateWindow": "W03",
			"scheduleOrdinal": "0", "differenceStatus": status,
			"signedDifferenceJson": json.dumps({"value": value}) if defined else cp2.NULL,
			"referenceStatus": "Available" if defined else "Unavailable",
			"alternateStatus": "Available" if defined else "Unavailable",
			"referenceValueJson": json.dumps({"value": 10}) if defined else cp2.NULL,
			"alternateValueJson": json.dumps({"value": alternate_value}) if defined else cp2.NULL,
			"unit": unit,
			"metricEvidenceJson": json.dumps({"metricIdentifier": metric, "unit": unit,
				"referenceState": "Available", "comparisonState": "Available", "differenceState": "Available",
				"referenceValue": {"value": "10"}, "comparisonValue": {"value": str(alternate_value)},
				"signedDifference": {"value": value}}) if defined else cp2.NULL,
			"_sourceRowNumber": "7"}

	def test_c02_unit_comes_from_defined_evidence_not_unavailable_first_row(self):
		unavailable = self._d05("unitless", "Unavailable")
		defined = self._d05()
		defined["scheduleOrdinal"] = "1"
		row = r1._c02_unit_summaries([unavailable, defined])[0]
		self.assertEqual(row["metricUnit"], "USD/normalized-adjusted-close")
		self.assertEqual(row["differenceUnit"], "USD/normalized-adjusted-close")
		self.assertEqual(row["definedCount"], "1")
		self.assertEqual(row["scheduledOriginDenominator"], "2")
		self.assertEqual(row["originalUnavailableUnitCountsJson"], '{"unitless":1}')

	def test_c02_rejects_inconsistent_defined_units(self):
		first = self._d05()
		second = self._d05("other-signal-unit", value="2")
		second["scheduleOrdinal"] = "1"
		with self.assertRaisesRegex(ValueError, "inconsistent defined C02 units"):
			r1._c02_unit_summaries([first, second])

	def test_c02_explicitly_reports_group_without_defined_observations(self):
		row = r1._c02_unit_summaries([self._d05("unitless", "Unavailable")])[0]
		self.assertEqual(row["summaryStatus"], "no-defined-observations")
		self.assertEqual(row["metricUnit"], cp2.NULL)
		self.assertEqual(row["definedCount"], "0")
		self.assertEqual(row["scheduledOriginDenominator"], "1")

	def _turning_check(self, coordinate, value, width=2):
		operands = list(range(coordinate - width + 1, coordinate + 1))
		return {"scheduledCoordinate": str(coordinate), "actual": str(value),
			"operandScheduledOrdinals": ";".join(map(str, operands)), "operandContinuity": "contiguous",
			"supportNumerator": str(width), "supportDenominator": str(width),
			"measurementStatus": "directly-consistent"}

	def test_turning_point_requires_each_internal_coordinate(self):
		checks = [self._turning_check(c, v) for c, v in ((149, 1), (151, 3), (152, 1))]
		result = r1._turning_measurement(checks, 150, 151, 2, True)
		self.assertEqual(result["status"], "unavailable")
		self.assertIn("150", result["reason"])
		self.assertEqual(result["presentCoordinates"], [149, 151, 152])

	def test_turning_point_requires_complete_transformation_context(self):
		checks = [self._turning_check(c, v) for c, v in ((149, 1), (150, 3), (151, 3), (152, 1))]
		result = r1._turning_measurement(checks, 150, 151, 2, False)
		self.assertEqual(result["status"], "unavailable")
		self.assertIn("transformation context", result["reason"])

	def test_turning_point_records_earliest_coordinate_and_full_plateau(self):
		checks = [self._turning_check(c, v) for c, v in ((149, 1), (150, 3), (151, 3), (152, 1))]
		result = r1._turning_measurement(checks, 150, 151, 2, True)
		self.assertEqual((result["status"], result["selected"], result["plateauStart"], result["plateauEnd"]),
			("evaluated", 150, 150, 151))
		self.assertEqual(result["peak"], 3.0)

	def test_turning_point_qualifies_noncontiguous_complete_operands(self):
		checks = [self._turning_check(c, v) for c, v in ((149, 1), (150, 3), (151, 3), (152, 1))]
		checks[0]["operandScheduledOrdinals"] = "147;149"
		result = r1._turning_measurement(checks, 150, 151, 2, True)
		self.assertEqual(result["status"], "qualified")

	def test_turning_coordinates_and_signal_levels_have_distinct_units(self):
		units = r1._turning_unit_metadata("source-value")
		self.assertEqual(units["turningCoordinateUnit"], "scheduled-session-coordinate")
		self.assertEqual(units["turningCoordinateDisplacementUnit"], "scheduled-session-coordinate")
		self.assertEqual(units["peakLevelUnit"], "source-value")
		self.assertEqual(units["peakLevelDisplacementUnit"], "source-value")
		self.assertEqual(len({units[key] for key in (
			"turningCoordinateMetricIdentifier", "turningCoordinateDisplacementMetricIdentifier",
			"peakLevelMetricIdentifier", "peakLevelDisplacementMetricIdentifier")}), 4)

	def _source_rows(self, variant):
		rows = []
		for coordinate in range(252):
			if variant == "compressed-d180" and coordinate == 180:
				continue
			available = "2022-01-01T00:00:00Z"
			if variant == "delayed-d249" and coordinate == 249:
				available = "2023-01-03T23:00:00Z"
			rows.append({"scheduledSessionOrdinal": coordinate, "availableAtUtc": available,
				"sessionDate": f"2022-01-{coordinate % 28 + 1:02d}", "value": 100 + coordinate / 10,
				"physicalSourceRow": coordinate + 1})
		return rows

	def test_cutoff_coordinate_maps_baseline_compressed_and_delayed_variants(self):
		cutoff_before = "2023-01-03T22:00:00+00:00"
		cutoff_after = "2023-01-04T22:00:00+00:00"
		baseline = r1._admitted_coordinate_map(self._source_rows("baseline"), cutoff_before)
		compressed = r1._admitted_coordinate_map(self._source_rows("compressed-d180"), cutoff_before)
		delayed_before = r1._admitted_coordinate_map(self._source_rows("delayed-d249"), cutoff_before)
		delayed_after = r1._admitted_coordinate_map(self._source_rows("delayed-d249"), cutoff_after)
		self.assertEqual((baseline[250], baseline[251]), (250, 251))
		self.assertEqual((compressed[250], compressed[251]), (249, 250))
		self.assertEqual((delayed_before[250], delayed_before[251]), (249, 250))
		self.assertEqual((delayed_after[249], delayed_after[250], delayed_after[251]), (249, 250, 251))
		self.assertEqual(r1._source_row_disposition(None, 180, "compressed-d180", cutoff_before, compressed),
			("missing-scheduled-support", cp2.NULL, cp2.NULL))
		self.assertEqual(r1._source_row_disposition(self._source_rows("delayed-d249")[249], 249,
			"delayed-d249", cutoff_before, delayed_before)[0], "delayed-unavailable-at-origin-cutoff")

	def test_event_source_table_uses_origin_cutoff_and_never_assigns_unavailable_index(self):
		sources = self._source_rows("delayed-d249")
		origins = [
			{"scheduleOrdinal": "0", "scheduledSessionOrdinal": "251", "originCutoffUtc": "2023-01-03T22:00:00+00:00"},
			{"scheduleOrdinal": "1", "scheduledSessionOrdinal": "252", "originCutoffUtc": "2023-01-04T22:00:00+00:00"},
			{"scheduleOrdinal": "2", "scheduledSessionOrdinal": "260", "originCutoffUtc": "2023-01-12T22:00:00+00:00"},
		]
		data = {"D10": [{"fixtureId": "L07", "variantId": "delayed-d249", "eventType": "delayed-availability",
			"scheduledEventOrdinal": "249", "eventDate": "2023-01-03", "eventMagnitude": cp2.NULL,
			"eventMagnitudeUnit": cp2.NULL, "availableAtUtc": "2023-01-03T23:00:00Z"}],
			"sources": {("L07", "delayed-d249"): sources}, "dates": [str(i) for i in range(260)]}
		origin_by_schedule = {origin["scheduleOrdinal"]: origin for origin in origins}
		rows = r1._event_source_waveforms(data, [], {("L07", "delayed-d249"): origin_by_schedule},
			{("L07", "delayed-d249"): origins})
		before = {(row["analysisSessionOrdinal"], row["scheduledCoordinate"]): row for row in rows
			if row["analysisSessionOrdinal"] == "251"}
		after = {(row["analysisSessionOrdinal"], row["scheduledCoordinate"]): row for row in rows
			if row["analysisSessionOrdinal"] == "252"}
		self.assertEqual(before[("251", "249")]["status"], "delayed-unavailable-at-origin-cutoff")
		self.assertEqual(before[("251", "249")]["eligibleObservationCoordinate"], cp2.NULL)
		self.assertEqual((before[("251", "250")]["eligibleObservationCoordinate"],
			before[("251", "251")]["eligibleObservationCoordinate"]), ("249", "250"))
		self.assertEqual((after[("252", "249")]["eligibleObservationCoordinate"],
			after[("252", "250")]["eligibleObservationCoordinate"],
			after[("252", "251")]["eligibleObservationCoordinate"]), ("249", "250", "251"))

	def test_all_60_transient_cells_require_an_explicit_disposition_and_full_profile(self):
		summaries, waveforms = self._synthetic_transient_inventory()
		inventory = r1._validate_transient_inventory(summaries, waveforms)
		self.assertEqual(inventory["cellCount"], 60)
		self.assertEqual(inventory["dispositionCounts"], {"evaluated": 60})
		with self.assertRaisesRegex(ValueError, "inventory differs"):
			r1._validate_transient_inventory(summaries[:-1], waveforms)
		with self.assertRaisesRegex(ValueError, "support inventory differs"):
			r1._validate_transient_inventory(summaries, waveforms[:-1])

	def test_mapping_validator_checks_identity_compression_and_delayed_admission(self):
		result = r1._validate_event_source_mappings(self._synthetic_event_sources())
		self.assertEqual(result["delayedPreAdmissionOrigin"], "251")
		self.assertEqual(result["delayedPostAdmissionOrigin"], "252")
		rows = self._synthetic_event_sources()
		rows[0]["eligibleObservationCoordinate"] = "149"
		with self.assertRaisesRegex(ValueError, "baseline eligible-coordinate"):
			r1._validate_event_source_mappings(rows)

	def test_table_content_digest_is_deterministic(self):
		rows = [{"fixtureId": "L15", "value": "30"}, {"fixtureId": "L07", "value": "10"}]
		with tempfile.TemporaryDirectory() as temporary:
			first = Path(temporary) / "first"
			second = Path(temporary) / "second"
			first.mkdir()
			second.mkdir()
			one = r1._table_inventory(first, {"table.csv.gz": rows})[0]
			two = r1._table_inventory(second, {"table.csv.gz": rows})[0]
		self.assertEqual(one["contentSha256"], two["contentSha256"])
		self.assertEqual(one["contentBytes"], two["contentBytes"])
		self.assertEqual(one["rowCount"], 2)

	def test_r1_manifest_verifies_internal_consistency_and_rejects_modified_chart(self):
		with tempfile.TemporaryDirectory() as temporary:
			root = Path(temporary)
			manifest = self._write_synthetic_manifest(root)
			verified = r1.verify_r1_output(root, expected_identity=None)
			self.assertEqual(verified["tableCount"], len(r1.TABLE_NAMES))
			self.assertEqual(verified["chartCount"], len(r1.CHART_SOURCE_ASSOCIATIONS))
			self.assertEqual(verified["identityVerification"], "internal-consistency")
			(root / manifest["charts"][0]["path"]).write_bytes(b"modified")
			with self.assertRaisesRegex(ValueError, "chart digest mismatch"):
				r1.verify_r1_output(root, expected_identity=None)

	def test_modified_table_with_updated_top_digests_but_unchanged_identity_material_is_rejected(self):
		with tempfile.TemporaryDirectory() as temporary:
			root = Path(temporary)
			manifest = self._write_synthetic_manifest(root)
			accepted_identity = manifest["refinementIdentity"]
			name = "r1_transient_selection_candidates.csv.gz"
			replacement = root / "replacement"
			replacement.mkdir()
			updated_record = r1._table_inventory(replacement, {name: [{"value": "modified"}]})[0]
			(root / name).write_bytes((replacement / name).read_bytes())
			manifest["tables"] = [updated_record if row["path"] == name else row for row in manifest["tables"]]
			self.assertEqual(manifest["refinementIdentity"], accepted_identity)
			self.assertEqual(next(row for row in manifest["tables"] if row["path"] == name), updated_record)
			self.assertNotEqual(manifest["tables"], manifest["identityMaterial"]["tables"])
			(root / "r1_manifest.v1.json").write_text(json.dumps(manifest), encoding="utf-8")
			with self.assertRaisesRegex(ValueError, "ordered table records differ"):
				r1.verify_r1_output(root, expected_identity=None)

	def test_divergent_table_metadata_between_identity_and_manifest_is_rejected(self):
		with tempfile.TemporaryDirectory() as temporary:
			root = Path(temporary)
			manifest = self._write_synthetic_manifest(root)
			manifest["tables"][0]["rowCount"] += 1
			(root / "r1_manifest.v1.json").write_text(json.dumps(manifest), encoding="utf-8")
			with self.assertRaisesRegex(ValueError, "ordered table records differ"):
				r1.verify_r1_output(root, expected_identity=None)

	def test_inconsistent_chart_source_association_is_rejected(self):
		with tempfile.TemporaryDirectory() as temporary:
			root = Path(temporary)
			manifest = self._write_synthetic_manifest(root)
			manifest["charts"][0]["sourceTables"] = [r1.TABLE_NAMES[0]]
			(root / "r1_manifest.v1.json").write_text(json.dumps(manifest), encoding="utf-8")
			with self.assertRaisesRegex(ValueError, "chart path, digest, or source association"):
				r1.verify_r1_output(root, expected_identity=None)

	def test_inconsistent_selection_or_implementation_provenance_is_rejected(self):
		for field in ("selection", "implementation", "schema", "policy", "dependencies", "evidence-gate"):
			with self.subTest(field=field), tempfile.TemporaryDirectory() as temporary:
				root = Path(temporary)
				manifest = self._write_synthetic_manifest(root)
				if field == "selection":
					manifest[field]["selectedD09OriginCount"] += 1
					error = "selection inventory differs"
				elif field == "implementation":
					manifest[field]["revision"] = "f" * 40
					error = "implementation provenance differs"
				elif field == "schema":
					manifest["r1Schema"]["sha256"] = "f" * 64
					error = "schema association differs"
				elif field == "policy":
					manifest["refinedSelectionPolicy"]["window"] = "W01"
					error = "refined selection policy differs"
				elif field == "dependencies":
					manifest["acceptedInputs"]["cp2_1R1Identity"] = "unexpected"
					error = "accepted dependencies differ"
				else:
					manifest["acceptedEvidenceVerification"]["d11"]["acceptedComplete"] = False
					error = "accepted-evidence records differ"
				(root / "r1_manifest.v1.json").write_text(json.dumps(manifest), encoding="utf-8")
				with self.assertRaisesRegex(ValueError, error):
					r1.verify_r1_output(root, expected_identity=None)

	def test_duplicate_or_missing_table_and_chart_inventory_entries_are_rejected(self):
		mutations = (
			("duplicate-table", lambda manifest: manifest["tables"].__setitem__(-1, manifest["tables"][0])),
			("missing-table", lambda manifest: manifest["tables"].pop()),
			("duplicate-chart", lambda manifest: manifest["charts"].__setitem__(-1, manifest["charts"][0])),
			("missing-chart", lambda manifest: manifest["charts"].pop()),
			("duplicate-implementation-file", lambda manifest: (
				manifest["identityMaterial"]["implementation"]["files"].__setitem__(-1,
					manifest["identityMaterial"]["implementation"]["files"][0]),
				manifest["implementation"].__setitem__("files",
					manifest["identityMaterial"]["implementation"]["files"]))),
			("missing-implementation-file", lambda manifest: (
				manifest["identityMaterial"]["implementation"]["files"].pop(),
				manifest["implementation"].__setitem__("files",
					manifest["identityMaterial"]["implementation"]["files"]))),
		)
		for label, mutate in mutations:
			with self.subTest(label=label), tempfile.TemporaryDirectory() as temporary:
				root = Path(temporary)
				manifest = self._write_synthetic_manifest(root)
				mutate(manifest)
				(root / "r1_manifest.v1.json").write_text(json.dumps(manifest), encoding="utf-8")
				with self.assertRaises(ValueError):
					r1.verify_r1_output(root, expected_identity=None)

	def test_unexpected_identity_is_not_accepted_as_the_committed_r1_package(self):
		with tempfile.TemporaryDirectory() as temporary:
			root = Path(temporary)
			self._write_synthetic_manifest(root)
			with self.assertRaisesRegex(ValueError, "accepted-package identity mismatch"):
				r1.verify_r1_output(root)


if __name__ == "__main__":
	unittest.main()
