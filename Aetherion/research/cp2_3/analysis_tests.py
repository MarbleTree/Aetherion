import unittest
from decimal import Decimal

from Aetherion.research.cp2_3 import analysis as cp23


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
