import copy
import datetime
import decimal
import hashlib
import gzip
import json
import math
import struct
import sys
from fractions import Fraction
from pathlib import Path
import a2_1_2_2a_2_identity_reference as cp2


MAXIMUM_EXPANDED_BYTES = 128 * 1024 * 1024
TOLERANCE_ABSOLUTE = 1e-10
TOLERANCE_RELATIVE = 1e-11
EXPECTED_POPULATION_KEYS = 57
EXPECTED_AGGREGATES = 1872
WINDOW_IDS = ("W01", "W02", "W03", "W04")
TRANSFORM_IDS = ("E01", "E02", "E03", "E04")


class EvidenceError(ValueError):
	pass


def fail(message):
	raise EvidenceError(message)


def read_evidence(path):
	with gzip.open(path, "rb") as stream:
		payload = stream.read(MAXIMUM_EXPANDED_BYTES + 1)
	if len(payload) > MAXIMUM_EXPANDED_BYTES:
		fail("expanded evidence exceeds validation bound")
	return json.loads(payload.decode("utf-8", errors="strict"))


def number(value):
	if not isinstance(value, dict) or set(value) != {"value", "bits"}:
		fail("binary64 value lacks exact value/bits representation")
	try:
		bits = int(value["bits"], 16)
		decoded = struct.unpack("<d", struct.pack("<Q", bits))[0]
	except (TypeError, ValueError, struct.error) as error:
		raise EvidenceError("invalid binary64 encoding") from error
	if not math.isfinite(decoded) or struct.pack("<d", decoded) != struct.pack("<d", float(value["value"])):
		fail("nonfinite or inconsistent binary64 value")
	return decoded


def assert_close(actual, expected, label):
	actual = number(actual) if isinstance(actual, dict) else float(actual)
	expected = float(expected)
	if not math.isfinite(actual) or not math.isfinite(expected):
		fail(label + " is nonfinite")
	if abs(actual - expected) > TOLERANCE_ABSOLUTE + TOLERANCE_RELATIVE * max(abs(actual), abs(expected)):
		fail(f"{label} differs from independent rational reference: actual={actual!r}, reference={expected!r}")


def exact_mean(values):
	return sum((Fraction.from_float(value) for value in values), Fraction()) / len(values)


def exact_rms(values):
	return math.sqrt(float(sum((Fraction.from_float(value) ** 2 for value in values), Fraction()) / len(values)))


def verify_metric(metric, expected, label):
	if metric.get("status", metric.get("state")) != "Available":
		fail(label + " metric is not available")
	if metric["value"] is None:
		fail(label + " metric has no scalar value")
	assert_close(metric["value"], expected, label)


def reference_expected_support_identity(support):
	def text(value):
		return json.dumps(value, ensure_ascii=False, separators=(",", ":"))
	def coordinate(value):
		result = format(decimal.Decimal(value).normalize(), "f")
		return "0" if result in ("-0", "") else result
	def canonical_utc(value):
		if value is None:
			return "null"
		parsed = datetime.datetime.fromisoformat(value.replace("Z", "+00:00")).astimezone(datetime.timezone.utc)
		return text(parsed.strftime("%Y-%m-%dT%H:%M:%S.") + f"{parsed.microsecond:06d}0Z")
	parts = ["{\"schema\":" + text(cp2.EXPECTED_SUPPORT_SCHEMA), "\"key\":" + text(support["supportKey"]),
		"\"role\":" + text(support["role"]), "\"domain\":" + text(support["domain"]),
		"\"configurations\":[" + ",".join(str(value) for value in support["configurationIndexes"]) + "]",
		"\"state\":" + text(support["expectedState"]),
		"\"unavailableReason\":" + ("null" if support["unavailableReasonCode"] is None else text(support["unavailableReasonCode"])),
		"\"keys\":["]
	keys = []
	for key in support["orderedKeys"]:
		operands = []
		for operand in key["orderedOperands"]:
			mapping = operand["sourceMapping"]
			operands.append("{" + ",".join((
				"\"configurationIndex\":" + str(operand["configurationIndex"]),
				"\"expectedResultSeriesLocalIndex\":" + str(operand["expectedResultSeriesLocalIndex"]),
				"\"transformedValueOperandLocalIndex\":" + str(operand["transformedValueOperandLocalIndex"]),
				"\"fittingRelativeCoordinate\":" + str(operand["fittingRelativeCoordinate"]),
				"\"expectedNumericalEvaluationCoordinate\":" + coordinate(operand["expectedNumericalEvaluationCoordinate"]),
				"\"expectedAvailabilityCoordinate\":" + str(operand["expectedAvailabilityCoordinate"]),
				"\"sourceRow\":" + str(mapping["sourceRowNumber"]),
				"\"sessionDate\":" + text(mapping["sessionDate"]),
				"\"availableAtUtc\":" + canonical_utc(mapping["availableAtUtc"]),
				"\"providerRevision\":" + ("null" if mapping["providerRevisionIdentifier"] is None else text(mapping["providerRevisionIdentifier"])),
				"\"availabilityEvidence\":" + text(mapping["availabilityEvidence"]),
			)) + "}")
		keys.append("{\"key\":" + text(key["authoritativeKey"]) + ",\"operands\":[" + ",".join(operands) + "]}")
	canonical = ",".join(parts) + ",".join(keys) + "]}"
	return cp2.EXPECTED_SUPPORT_SCHEMA + ":" + hashlib.sha256(canonical.encode("utf-8", errors="strict")).hexdigest()


def reference_realized_support_identity(support, expected_identity):
	states = {"Available": 0, "DefinedEmpty": 1, "UnavailableDueToExpectedSupport": 2, "UnavailableDueToConfigurationFailure": 3}
	fields = [
		{"path": "expectedSupportIdentity", "declaredType": "System.String", "value": expected_identity},
		{"path": "state", "declaredType": "Aetherion.Research.Contracts.WindowSensitivityRealizedSupportState", "value": states[support["state"]]},
		{"path": "unavailableReasonCode", "declaredType": "System.String", "value": support["unavailableReasonCode"]},
		{"path": "points.Count", "declaredType": "System.Int32", "value": len(support["points"])},
	]
	for point_index, point in enumerate(support["points"]):
		prefix = f"points[{point_index}]"
		fields.extend([
			{"path": prefix + ".authoritativeKey", "declaredType": "System.String", "value": point["authoritativeKey"]},
			{"path": prefix + ".operands.Count", "declaredType": "System.Int32", "value": len(point["operands"])},
		])
		for operand_index, operand in enumerate(point["operands"]):
			path = f"{prefix}.operands[{operand_index}]"
			fields.extend([
				{"path": path + ".configurationIndex", "declaredType": "System.Int32", "value": operand["configurationIndex"]},
				{"path": path + ".localIndex", "declaredType": "System.Int32", "value": operand["localIndex"]},
				{"path": path + ".value", "declaredType": "System.Double", "value": number(operand["value"])},
			])
		fields.append({"path": prefix + ".evaluatedValues.Count", "declaredType": "System.Int32", "value": len(point["evaluatedValues"])})
		for value_index, value in enumerate(point["evaluatedValues"]):
			path = f"{prefix}.evaluatedValues[{value_index}]"
			fields.extend([
				{"path": path + ".configurationIndex", "declaredType": "System.Int32", "value": value["configurationIndex"]},
				{"path": path + ".resultSeriesLocalIndex", "declaredType": "System.Int32", "value": value["resultSeriesLocalIndex"]},
				{"path": path + ".value", "declaredType": "System.Double", "value": number(value["value"])},
			])
	writer = cp2.CanonicalWriter("aetherion.a2.window-realized-support.v1", maximum_fields=65_536, maximum_bytes=8 * 1024 * 1024)
	for field in fields:
		writer.append_typed(field["path"], field["declaredType"], field["value"])
	return writer.finish()


def reference_population_identity(specification_identity, ordinal, session_date, population_key, eligible):
	schema = "aetherion.a2.window-sensitivity-population.v1"
	document = {"schema": schema, "specificationIdentity": specification_identity, "candidateOrdinal": ordinal,
		"candidateSession": session_date, "populationKey": population_key, "expectedEligible": eligible}
	return schema + ":" + hashlib.sha256(json.dumps(document, ensure_ascii=False, separators=(",", ":")).encode("utf-8")).hexdigest()


def reference_execution_policy_identity(evidence):
	specification = evidence["preflight"]["specification"]
	numeric = specification["numericSettings"]
	dependency = evidence["execution"]["dependencyEvidence"]
	policy = evidence["execution"]["effectiveExecutionResourcePolicy"]
	numeric_fields = [
		("absoluteTolerance", "System.Double", number(numeric["absoluteTolerance"])),
		("relativeTolerance", "System.Double", number(numeric["relativeTolerance"])),
		("randomSeed", "System.Nullable<System.Int32>", numeric["randomSeed"]),
		("missingValuePolicyIdentifier", "System.String", numeric["missingValuePolicyIdentifier"]),
		("infiniteValuePolicyIdentifier", "System.String", numeric["infiniteValuePolicyIdentifier"]),
		("maximumWorkUnits", "System.Int64", numeric["maximumWorkUnits"]),
		("maximumMemoryBytes", "System.Int64", numeric["maximumMemoryBytes"]),
		("effectiveMaximumMemoryBytes", "System.Int64", numeric["effectiveMaximumMemoryBytes"]),
		("maximumExecutionMilliseconds", "System.Int64", numeric["maximumExecutionMilliseconds"]),
	]
	dependency_fields = []
	for key, declared_type in (
		("sourceCommit", "System.String"), ("sourceEvidenceProvenance", "System.String"),
		("buildTimeSourceWorkingTreeClean", "System.Boolean"), ("corePackageIdentity", "System.String"),
		("corePackageArchiveSha256", "System.String"), ("coreResolvedPackageSha256", "System.String"),
		("signalProcessingPackageIdentity", "System.String"), ("signalProcessingPackageArchiveSha256", "System.String"),
		("signalProcessingResolvedPackageSha256", "System.String"),
	):
		dependency_fields.append((key, declared_type, dependency[key]))
	for key in ("coreAssembly", "signalProcessingAssembly"):
		dependency_fields.extend(((key + ".AssemblyIdentity", "System.String", dependency[key]["assemblyIdentity"]),
			(key + ".Sha256", "System.String", dependency[key]["sha256"])))
	for key in ("runtimeDescription", "processArchitecture", "operatingSystemArchitecture"):
		dependency_fields.append((key, "System.String", dependency[key]))
	resource_types = {
		"maximumConfigurationAttempts": "System.Int32", "maximumAdapterInvocations": "System.Int32",
		"maximumTensorSpaceOperations": "System.Int32", "maximumRetainedSeriesValues": "System.Int64",
		"maximumReconstructedPreparationEntries": "System.Int64", "maximumComparisonRecords": "System.Int32",
		"maximumComparisonPoints": "System.Int64", "maximumC01MatchedPoints": "System.Int64",
		"maximumC03PairSpecificPoints": "System.Int64", "maximumC03PrimaryPoints": "System.Int64",
		"maximumAggregateRecords": "System.Int32", "maximumAggregateOriginSlots": "System.Int64",
		"maximumDiagnosticReferences": "System.Int64", "maximumWarningReferences": "System.Int64",
		"maximumAuthoritativePreflightRevalidationEntries": "System.Int64", "maximumFittingSnapshotDecimalValues": "System.Int64",
		"maximumWarmupDecimalValues": "System.Int64", "maximumRetainedOriginalSeriesValues": "System.Int64",
		"maximumRealizedSupportRecords": "System.Int64", "maximumRealizedSupportPointRecords": "System.Int64",
		"maximumRealizedSupportOperandOccurrences": "System.Int64", "maximumSourceMappingReferenceOccurrences": "System.Int64",
		"maximumMetricRecords": "System.Int64", "maximumComparisonMetricRecords": "System.Int64",
		"maximumC02MetricRecords": "System.Int64", "maximumC02ScalarValueOccurrences": "System.Int64",
		"maximumScalarValueOccurrences": "System.Int64", "maximumC03ComparisonOperandOccurrences": "System.Int64",
		"maximumC03PrimaryPairOperandOccurrences": "System.Int64", "maximumC03MeanRecords": "System.Int64",
		"maximumC01MatchedRmsOperations": "System.Int32", "maximumLocalTransformationContextIdentityCalculations": "System.Int64",
		"maximumC01RmsScratchValueOccurrences": "System.Int64", "maximumPeakTemporarySupportIndexOperandEntries": "System.Int32",
		"maximumPeakC01RmsScratchValues": "System.Int32", "maximumPeakC01RmsScratchEntries": "System.Int32",
		"maximumPeakC01DirectionScratchEntries": "System.Int32", "maximumPeakC03MeanScratchValues": "System.Int32",
		"maximumPeakAggregateScratchEntries": "System.Int32", "maximumIdentityEncodingBufferBytes": "System.Int32",
	}
	resource_fields = [(key, declared_type, policy[key]) for key, declared_type in resource_types.items()]
	fixture = {
		"specificationIdentity": specification["specificationIdentity"],
		"preflightIdentity": evidence["preflight"]["preflightIdentity"],
		"numericSettings": [
			{"path": "numericSettings." + key, "declaredType": declared_type, "value": value}
			for key, declared_type, value in numeric_fields
		],
		"dependencyEvidence": [
			{"path": "dependencyEvidence." + key, "declaredType": declared_type, "value": value}
			for key, declared_type, value in dependency_fields
		],
		"resourcePolicy": [
			{"path": "resourcePolicy." + key, "declaredType": declared_type, "value": value}
			for key, declared_type, value in resource_fields
		],
	}
	identity, _ = cp2.reference_trace_identity(
		"aetherion.a2.window-sensitivity-execution-policy.v1",
		cp2.execution_policy_fields(fixture, "sequential-candidate-major-window-major-transformation-major-v1"))
	return identity


def reference_specification_identity(evidence):
	request = evidence["specificationRequest"]
	resolved = evidence["preflight"]["specification"]
	source = request["source"]
	instrument = source["instrument"]
	def text(value):
		return json.dumps(value, ensure_ascii=False, separators=(",", ":"))
	def utc(value):
		if value is None:
			return None
		parsed = datetime.datetime.fromisoformat(value.replace("Z", "+00:00")).astimezone(datetime.timezone.utc)
		return parsed.strftime("%Y-%m-%dT%H:%M:%S.") + f"{parsed.microsecond:06d}0Z"
	def raw_number(value):
		decimal_value = decimal.Decimal(str(value)).normalize()
		return format(decimal_value, "f")
	class RawNumber:
		def __init__(self, value):
			self.value = raw_number(value)
	def dump(value):
		if isinstance(value, RawNumber):
			return value.value
		if value is None:
			return "null"
		if isinstance(value, bool):
			return "true" if value else "false"
		if isinstance(value, str):
			return text(value)
		if isinstance(value, int):
			return str(value)
		if isinstance(value, list):
			return "[" + ",".join(dump(item) for item in value) + "]"
		if isinstance(value, dict):
			return "{" + ",".join(text(key) + ":" + dump(item) for key, item in value.items()) + "}"
		fail("unsupported specification JSON type")
	metric_ids = [
		"aetherion.descriptive.signal.observation-count.v1", "aetherion.descriptive.signal.minimum.v1",
		"aetherion.descriptive.signal.maximum.v1", "aetherion.descriptive.signal.mean.v1",
		"aetherion.descriptive.signal.standard-deviation.population.v1", "aetherion.descriptive.signal.net-change.v1",
		"aetherion.descriptive.signal.first-difference.v1", "aetherion.descriptive.signal.second-difference.v1",
		"aetherion.descriptive.signal.mean-absolute-first-difference.v1", "aetherion.descriptive.signal.mean-absolute-second-difference.v1",
		"aetherion.descriptive.signal.rms-first-difference.v1", "aetherion.descriptive.signal.rms-second-difference.v1",
		"aetherion.descriptive.residual.mean.v1", "aetherion.descriptive.residual.mean-absolute.v1",
		"aetherion.descriptive.residual.rms.v1", "aetherion.descriptive.residual.maximum-absolute.v1",
		"aetherion.descriptive.comparison.roughness-ratio.v1", "aetherion.descriptive.comparison.roughness-reduction.v1",
		"aetherion.descriptive.comparison.net-change-difference.v1", "aetherion.descriptive.comparison.first-difference-direction-agreement.v1",
		"aetherion.descriptive.window-sensitivity.full-window.signed-difference.v1",
		"aetherion.descriptive.window-sensitivity.common-coordinate.signed-difference.v1",
	]
	resolved_candidates = [{"ordinal": candidate["origin"]["scheduleOrdinal"], "sessionDate": candidate["origin"]["sessionDate"]}
		for candidate in evidence["preflight"]["candidates"]]
	matrix = [{
		"window": cell["windowIdentifier"], "id": cell["experimentIdentifier"],
		"combinedIdentity": cell["combinedConfigurationIdentity"], "transformationIdentity": cell["transformationIdentity"],
		"rollingWarmup": cell["requiredRollingWarmup"], "expandingOmittedPrefix": cell["expectedExpandingOmittedPrefix"],
	} for cell in resolved["matrix"]]
	numeric = resolved["numericSettings"]
	schedule = request["originSchedule"]
	policy = resolved["resourcePolicy"]
	resource_keys = (
		"maximumCandidateOrigins", "maximumExpandingFittingObservations", "maximumConfigurationRecords", "maximumFittingSnapshots",
		"maximumFittingMappingValueEntries", "maximumWarmupMappingValueEntries", "maximumOriginPopulationRecords",
		"maximumExpectedSupportStates", "maximumExpectedSupportOperandOccurrences", "maximumDiagnosticReferenceOccurrences",
		"maximumWarningReferenceOccurrences", "maximumScheduledSessions", "maximumCalendarDateTraversal",
		"maximumPreparedObservations", "maximumTemporaryPreparationMappingValueEntries",
	)
	document = {
		"canonicalization": "a2-json-v1", "schema": "aetherion.a2.window-sensitivity-specification.v1", "schemaVersion": 1,
		"source": {
			"importId": source["historicalImportId"], "contentFingerprint": source["contentFingerprint"],
			"sourceChecksum": source["sourceChecksumSha256"], "instrumentId": instrument["instrumentId"],
			"symbol": instrument["symbol"], "exchange": instrument["exchange"], "currency": instrument["currency"],
			"assetType": instrument["assetType"], "sourceIdentifier": source["sourceIdentifier"],
			"datasetIdentifier": source["datasetIdentifier"], "priceBasis": source["priceBasisIdentifier"],
			"adjustmentPolicy": source["priceAdjustmentPolicy"], "adjustmentMethodology": source["adjustmentMethodology"],
			"availabilityPolicy": source["availabilityPolicyIdentifier"],
			"historicalEvidenceIndependentlyVerified": source["historicalEvidenceIndependentlyVerified"],
			"sourceRevision": source["sourceRevisionIdentifier"], "sourceRetrievedAtUtc": utc(source["sourceRetrievedAtUtc"]),
		},
		"admission": {
			"mode": request["admissionMode"], "cutoffPolicy": request["originCutoffPolicyIdentifier"],
			"gapPolicy": request["missingSessionPolicy"], "acceptQualityWarnings": request["acceptQualityWarnings"],
			"calendarIdentifier": request["calendarIdentifier"], "calendarVersion": request["calendarVersion"],
			"exceptionalClosures": request["exceptionalCalendarClosures"],
		},
		"schedulePolicy": {
			"startInclusive": schedule["startDateInclusive"], "endInclusive": schedule["endDateInclusive"],
			"scheduledSessionStride": schedule["scheduledSessionStride"], "sourceHistoryEndInclusive": schedule["sourceHistoryEndInclusive"],
			"includeTerminalScheduledOrigin": schedule["includeTerminalScheduledOrigin"],
		},
		"resolvedCandidates": resolved_candidates,
		"configurationMatrix": matrix,
		"admissionRules": {"expandingExperimentalMinimum": 256, "rollingCountsAreExact": True, "expandingHistoryIsNotCropped": True},
		"inventories": {
			"metrics": metric_ids, "comparisonFamilies": ["C01", "C02", "C03"],
			"populationKeys": [item["populationKey"] for item in evidence["preflight"]["candidates"][0]["populations"]],
			"supportDomains": ["levels", "endpoint-aligned-residuals", "first-differences", "second-differences"],
			"supportMatching": "verified-source-endpoint-and-ordered-stencil-identity-v1",
		},
		"numericContext": {
			"seed": numeric["randomSeed"], "absoluteTolerance": RawNumber(number(numeric["absoluteTolerance"])),
			"relativeTolerance": RawNumber(number(numeric["relativeTolerance"])),
			"missingValuePolicy": numeric["missingValuePolicyIdentifier"], "infiniteValuePolicy": numeric["infiniteValuePolicyIdentifier"],
		},
		"executionPolicy": {
			"identifier": "aetherion.a2.window-sensitivity-deterministic-execution.v1",
			"candidateOrder": "scheduled-date-then-scheduled-ordinal", "cellOrder": "window-major-then-transformation-major", "parallelism": 1,
			"operationBudget": {"maximumWorkUnits": numeric["maximumWorkUnits"], "maximumMemoryBytes": numeric["maximumMemoryBytes"],
				"maximumExecutionMilliseconds": numeric["maximumExecutionMilliseconds"]},
			"diagnosticReferenceLimit": policy["maximumDiagnosticReferenceOccurrences"],
			"warningReferenceLimit": policy["maximumWarningReferenceOccurrences"],
		},
		"dependency": {
			"sourceCommit": request["numericalDependency"]["sourceCommit"],
			"corePackage": request["numericalDependency"]["corePackageIdentity"],
			"signalProcessingPackage": request["numericalDependency"]["signalProcessingPackageIdentity"],
		},
		"resources": {key: policy[key] for key in resource_keys},
	}
	schema = "aetherion.a2.window-sensitivity-specification.v1"
	return schema + ":" + hashlib.sha256(dump(document).encode("utf-8", errors="strict")).hexdigest()


def verify_cell(cell):
	if cell["status"] != "Succeeded":
		fail("expected successful cell")
	transformation = cell["transformation"]
	if transformation is None:
		fail("successful cell has no transformation evidence")
	transformed = [number(value) for value in transformation["transformedSignal"]["values"]]
	residual = [number(value) for value in transformation["residualSignal"]["values"]]
	if not transformed or len(transformed) != len(residual):
		fail("transformed/residual series length mismatch")
	operations = cell["operations"]
	if len(operations) != 4 or any(operation is None or not operation["succeeded"] for operation in operations):
		fail("successful cell must expose four completed metric operations")
	metrics = [metric for operation in operations for metric in operation["metrics"]]
	if len(metrics) != 16 or len({metric["identifier"] for metric in metrics}) != 16:
		fail("successful cell must expose sixteen unique metric records")
	def indexed(operation):
		return {metric["identifier"].removesuffix(".v1").rsplit(".", 1)[-1]: metric for metric in operation["metrics"]}
	signal_metrics = indexed(operations[0])
	residual_metrics = indexed(operations[1])
	first_metrics = indexed(operations[2])
	second_metrics = indexed(operations[3])
	for key, expected in (
		("observation-count", len(transformed)),
		("minimum", min(transformed)),
		("maximum", max(transformed)),
		("mean", exact_mean(transformed)),
		("population", math.sqrt(float(exact_mean([(value - float(exact_mean(transformed))) ** 2 for value in transformed])))),
		("net-change", transformed[-1] - transformed[0]),
	):
		verify_metric(signal_metrics[key], expected, key)
	residual_expectations = {
		"mean": exact_mean(residual),
		"mean-absolute": exact_mean([abs(value) for value in residual]),
		"rms": exact_rms(residual),
		"maximum-absolute": max(abs(value) for value in residual),
	}
	for key, expected in residual_expectations.items():
		verify_metric(residual_metrics[key], expected, "residual." + key)
	first = [transformed[index] - transformed[index - 1] for index in range(1, len(transformed))]
	second = [first[index] - first[index - 1] for index in range(1, len(first))]
	for order, values in (("first-difference", first), ("second-difference", second)):
		series_operation = operations[2 if order == "first-difference" else 3]
		series = series_operation["series"]
		if series is None or series["differenceOrder"] != (1 if order == "first-difference" else 2):
			fail(order + " series has incorrect derivative stencil")
		actual_points = [number(point["value"]) for point in series["points"]]
		if len(actual_points) != len(values):
			fail(order + " point count differs")
		for index, (actual, expected) in enumerate(zip(actual_points, values)):
			assert_close(actual, expected, f"{order}[{index}]")
		metric_set = first_metrics if order == "first-difference" else second_metrics
		verify_metric(metric_set["mean-absolute-" + order], exact_mean([abs(value) for value in values]), order + ".mean-absolute")
		verify_metric(metric_set["rms-" + order], exact_rms(values), order + ".rms")


def verify_transformation(preflight_cell, cell):
	if cell["status"] != "Succeeded":
		return
	fitting = preflight_cell["fittingSupport"]["fittingValues"]
	warmup = preflight_cell["warmupSupport"]["values"]
	original = [float(decimal.Decimal(value)) for value in fitting]
	prior = [float(decimal.Decimal(value)) for value in warmup]
	series = cell["transformation"]["transformedSignal"]
	coordinates = series["originalFittingRelativeCoordinates"]
	transformed = [number(value) for value in series["values"]]
	metadata = cell["transformation"]["metadata"]
	identifier = cell["experimentIdentifier"]
	if identifier == "E01":
		expected = [original[coordinate] for coordinate in coordinates]
	else:
		options = json.loads(metadata["effectiveOptions"])
		window_size = options["windowSize"]
		inputs = prior + original
		expected = []
		for coordinate in coordinates:
			end = len(prior) + coordinate + 1
			start = end - window_size
			if start < 0:
				fail("causal SMA does not have the declared warm-up support")
			window = inputs[start:end]
			if len(window) != window_size:
				fail("causal SMA window has incomplete operands")
			expected.append(float(sum((Fraction.from_float(value) for value in window), Fraction()) / window_size))
	if coordinates != list(range(metadata["firstFittingRelativeOutputCoordinate"], len(original))):
		fail("transformation output coordinates differ from expected fitted support")
	if len(transformed) != len(expected):
		fail("transformation output count differs from independent reconstruction")
	for index, (actual, reference) in enumerate(zip(transformed, expected)):
		assert_close(actual, reference, f"{identifier} transformed[{index}]")
	residual = [number(value) for value in cell["transformation"]["residualSignal"]["values"]]
	for index, (coordinate, actual) in enumerate(zip(coordinates, residual)):
		assert_close(actual, original[coordinate] - transformed[index], f"{identifier} residual[{index}]")
	if len(cell["transformation"]["omittedFittingPrefixCoordinates"]) != coordinates[0]:
		fail("transformation omitted-prefix evidence differs from output coordinates")


def metric_value(cell, identifier):
	for operation in cell["operations"]:
		for metric in operation["metrics"]:
			if metric["identifier"] == identifier:
				return metric
	return None


def verify_comparisons(candidate, preflight_candidate):
	configurations = candidate["configurations"]
	for comparison in candidate["c02Comparisons"]:
		parts = comparison["populationKey"].split("-")
		if len(parts) != 5:
			fail("malformed C02 population association")
		reference_window, comparison_window, transformation = parts[2:]
		left = next((cell for cell in configurations if cell["windowIdentifier"] == reference_window and cell["experimentIdentifier"] == transformation), None)
		right = next((cell for cell in configurations if cell["windowIdentifier"] == comparison_window and cell["experimentIdentifier"] == transformation), None)
		for metric in comparison["metrics"]:
			left_metric = metric_value(left, metric["metricIdentifier"]) if left and left["status"] == "Succeeded" else None
			right_metric = metric_value(right, metric["metricIdentifier"]) if right and right["status"] == "Succeeded" else None
			if left_metric and right_metric and left_metric["value"] is not None and right_metric["value"] is not None:
				assert_close(metric["referenceValue"], number(right_metric["value"]), "C02 reference operand")
				assert_close(metric["comparisonValue"], number(left_metric["value"]), "C02 comparison operand")
				assert_close(metric["signedDifference"], number(left_metric["value"]) - number(right_metric["value"]), "C02 signed difference")
	for comparison in candidate["c03Comparisons"]:
		for domain in comparison["domains"]:
			points = domain["points"]
			for point in points:
				left = number(point["leftValue"])
				right = number(point["rightValue"])
				assert_close(point["signedDifference"], left - right, "C03 signed point difference")
				operands = point["orderedOperands"]
				left_operands = [operand for operand in operands if operand["configurationIndex"] == point["leftConfigurationIndex"]]
				right_operands = [operand for operand in operands if operand["configurationIndex"] == point["rightConfigurationIndex"]]
				if not left_operands or not right_operands:
					fail("C03 designated pair operands are missing")
			if points and domain["metric"]["state"] == "Available":
				assert_close(domain["metric"]["value"], exact_mean([number(point["signedDifference"]) for point in points]), "C03 per-origin mean")
	for comparison in candidate["c01Comparisons"]:
		supports = {support["supportKey"]: support for support in comparison["supports"]}
		realized = {support["expectedSupportKey"]: support for support in candidate["realizedSupports"]}
		expected_supports = {support["supportKey"]: support for support in preflight_candidate["expectedSupports"]}
		first_difference = next((item for item in supports.values() if item["domain"] == "FirstDifferences"), None)
		level_support = next((item for item in supports.values() if item["domain"] == "Levels"), None)
		if first_difference is None or level_support is None:
			continue
		first_points = realized[first_difference["supportKey"]]["points"]
		left_diff = [number(point["evaluatedValues"][0]["value"]) for point in first_points]
		right_diff = [number(point["evaluatedValues"][1]["value"]) for point in first_points]
		by_id = {metric["identifier"]: metric for metric in comparison["metrics"]}
		ratio_id = "aetherion.descriptive.comparison.roughness-ratio.v1"
		reduction_id = "aetherion.descriptive.comparison.roughness-reduction.v1"
		if left_diff and exact_rms(left_diff) != 0:
			ratio = exact_rms(right_diff) / exact_rms(left_diff)
			verify_metric(by_id[ratio_id], ratio, "C01 matched-support roughness ratio")
			verify_metric(by_id[reduction_id], 1 - ratio, "C01 matched-support roughness reduction")
		level_key = level_support["supportKey"]
		level_points = realized[level_key]["points"]
		expected_level = expected_supports[level_key]
		ordered_dates = {key["authoritativeKey"]: min(operand["sourceMapping"]["sessionDate"] for operand in key["orderedOperands"])
			for key in expected_level["orderedKeys"]}
		level_points = sorted(level_points, key=lambda point: ordered_dates[point["authoritativeKey"]])
		if level_points:
			population_parts = comparison["populationKey"].split("-")
			window_id, left_transform, right_transform = population_parts[2:]
			left_index = next(index for index, cell in enumerate(configurations) if cell["windowIdentifier"] == window_id and cell["experimentIdentifier"] == left_transform)
			right_index = next(index for index, cell in enumerate(configurations) if cell["windowIdentifier"] == window_id and cell["experimentIdentifier"] == right_transform)
			def value_for(point, configuration_index):
				return number(next(item["value"] for item in point["evaluatedValues"] if item["configurationIndex"] == configuration_index))
			left_change = value_for(level_points[-1], left_index) - value_for(level_points[0], left_index)
			right_change = value_for(level_points[-1], right_index) - value_for(level_points[0], right_index)
			assert_close(by_id["aetherion.descriptive.comparison.net-change-difference.v1"]["value"],
				right_change - left_change, "C01 matched-support net-change difference")
		if left_diff:
			contingency = [0] * 9
			for left_value, right_value in zip(left_diff, right_diff):
				left_direction = (left_value > 0) - (left_value < 0)
				right_direction = (right_value > 0) - (right_value < 0)
				contingency[(left_direction + 1) * 3 + right_direction + 1] += 1
			numerator = sum(contingency[index * 4] for index in range(3))
			direction = by_id["aetherion.descriptive.comparison.first-difference-direction-agreement.v1"]
			if direction["state"] == "Available":
				if direction["directionContingencyCounts"] != contingency or direction["numerator"] != numerator or direction["denominator"] != len(left_diff):
					fail("C01 direction contingency counts differ")
				verify_metric(direction, numerator / len(left_diff), "C01 direction agreement")


def verify_fixture(evidence):
	if evidence.get("schema") != "aetherion.a2.window-sensitivity-semantic-evidence.v1" or evidence.get("schemaVersion") != 1:
		fail("unsupported evidence schema")
	preflight = evidence["preflight"]
	execution = evidence["execution"]
	if preflight["status"] != "Completed" or execution["status"] != "Completed":
		fail("fixture lifecycle is not successful")
	if execution["preflightIdentity"] != preflight["preflightIdentity"]:
		fail("execution/preflight identity mismatch")
	dependency = execution["dependencyEvidence"]
	declared_dependency = evidence["specificationRequest"]["numericalDependency"]
	dependency_pairs = (
		("sourceCommit", "sourceCommit"),
		("corePackageIdentity", "corePackageIdentity"),
		("signalProcessingPackageIdentity", "signalProcessingPackageIdentity"),
		("corePackageArchiveSha256", "corePackageArchiveSha256"),
		("signalProcessingPackageArchiveSha256", "signalProcessingPackageArchiveSha256"),
		("coreAssembly", "coreAssemblySha256"),
		("signalProcessingAssembly", "signalProcessingAssemblySha256"),
	)
	for observed, declared in dependency_pairs:
		actual_value = dependency[observed]["sha256"] if observed.endswith("Assembly") else dependency[observed]
		if actual_value != declared_dependency[declared]:
			fail("observed numerical dependency differs from declared baseline")
	if (dependency["coreResolvedPackageSha256"] != dependency["corePackageArchiveSha256"]
			or dependency["signalProcessingResolvedPackageSha256"] != dependency["signalProcessingPackageArchiveSha256"]):
		fail("resolved package content differs from archived dependency")
	if reference_execution_policy_identity(evidence) != execution["executionPolicyIdentity"]:
		fail("execution-policy identity differs from independent semantic reconstruction")
	if len(preflight["candidates"]) != len(execution["candidates"]):
		fail("preflight/execution candidate count mismatch")
	if len(execution["aggregates"]) != EXPECTED_AGGREGATES:
		fail("aggregate inventory is not 1,872 records")
	source_rows = {row["sourceRowNumber"]: row for row in evidence["source"]["observations"]}
	if len(source_rows) != evidence["source"]["observationCount"]:
		fail("source row identifiers are missing or duplicated")
	for index, row in enumerate(evidence["source"]["observations"], start=2):
		if row["sourceRowNumber"] != index:
			fail("source row ordinal differs from imported file order")
	def verify_mappings(node, cutoff=None):
		if isinstance(node, dict):
			if {"sourceRowNumber", "sessionDate", "availableAtUtc"}.issubset(node):
				row = source_rows.get(node["sourceRowNumber"])
				if row is None or row["sessionDate"] != node["sessionDate"]:
					fail("mapping source row/session date mismatch")
				if row["availableAtUtc"] != node["availableAtUtc"] or row["providerRevisionId"] != node["providerRevisionIdentifier"]:
					fail("mapping availability/revision evidence mismatch")
				if (cutoff is not None and node["availableAtUtc"] is not None
						and datetime.datetime.fromisoformat(node["availableAtUtc"].replace("Z", "+00:00"))
						> datetime.datetime.fromisoformat(cutoff.replace("Z", "+00:00"))):
					fail("mapping violates candidate availability cutoff")
			for value in node.values():
				verify_mappings(value, cutoff)
		elif isinstance(node, list):
			for value in node:
				verify_mappings(value, cutoff)
	seen_origins = []
	for expected, actual in zip(preflight["candidates"], execution["candidates"]):
		if expected["origin"] != actual["origin"]:
			fail("candidate schedule/order mismatch")
		ordinal = expected["origin"]["scheduleOrdinal"]
		seen_origins.append(ordinal)
		verify_mappings(expected, actual["informationCutoffUtc"])
		verify_mappings(actual, actual["informationCutoffUtc"])
		if len(expected["populations"]) != EXPECTED_POPULATION_KEYS or len(actual["populations"]) != EXPECTED_POPULATION_KEYS:
			fail("population inventory is not 57 records")
		if len(expected["configurations"]) != 16 or len(actual["configurations"]) != 16:
			fail("configuration inventory is not sixteen records")
		population_keys = [population["populationKey"] for population in expected["populations"]]
		if len(set(population_keys)) != EXPECTED_POPULATION_KEYS:
			fail("duplicate population key")
		specification_identity = preflight["specification"]["specificationIdentity"]
		for expected_population, realized_population in zip(expected["populations"], actual["populations"]):
			if expected_population["populationKey"] != realized_population["populationKey"]:
				fail("preflight/execution population key mismatch")
			population_identity = reference_population_identity(
				specification_identity, ordinal, expected["origin"]["sessionDate"],
				expected_population["populationKey"], expected_population["eligible"])
			if population_identity != expected_population["populationIdentity"] or population_identity != realized_population["populationIdentity"]:
				fail("expected population identity differs from independent reconstruction")
			population_states = {"Ineligible": 0, "NotAttempted": 1, "Succeeded": 2, "Failed": 3}
			population_fields = cp2.realized_population_fields({"realizedPopulation": {
				"expectedPopulationIdentity": population_identity,
				"populationKey": expected_population["populationKey"],
				"expectedEligible": expected_population["eligible"],
				"membershipState": {"name": realized_population["state"], "numericValue": population_states[realized_population["state"]]},
			}})
			realized_population_identity, _ = cp2.reference_trace_identity(
				"aetherion.a2.window-sensitivity-realized-population.v1", population_fields)
			if realized_population_identity != realized_population["realizedPopulationIdentity"]:
				fail("realized population identity differs from independent reconstruction")
		if [(cell["configuration"]["windowIdentifier"], cell["configuration"]["experimentIdentifier"]) for cell in expected["configurations"]] != [(window, transform) for window in WINDOW_IDS for transform in TRANSFORM_IDS]:
			fail("configuration order or inventory differs")
		for preflight_cell, cell in zip(expected["configurations"], actual["configurations"]):
			if preflight_cell["configuration"]["windowIdentifier"] != cell["windowIdentifier"] or preflight_cell["configuration"]["experimentIdentifier"] != cell["experimentIdentifier"]:
				fail("execution configuration does not match preflight")
			if preflight_cell["eligibilityStatus"] == "Eligible":
				verify_cell(cell)
				verify_transformation(preflight_cell, cell)
			elif cell["status"] not in ("Unavailable", "NotAttempted", "NotAttemptedPreflightExcluded", "Failed"):
				fail("ineligible configuration has impossible execution state")
		if len(expected["expectedSupports"]) != 88 or len(actual["realizedSupports"]) != 88:
			fail("comparison support inventory is not complete")
		for expected_support, realized_support in zip(expected["expectedSupports"], actual["realizedSupports"]):
			reconstructed_expected_support = reference_expected_support_identity(expected_support)
			if reconstructed_expected_support != expected_support["expectedSupportIdentity"] or reconstructed_expected_support != realized_support["expectedSupportIdentity"]:
				fail("expected support identity differs from independent semantic reconstruction")
			reconstructed_realized_support = reference_realized_support_identity(realized_support, reconstructed_expected_support)
			if reconstructed_realized_support != realized_support["identity"]:
				fail("realized support identity differs from independent semantic reconstruction")
		if [support["supportKey"] for support in expected["expectedSupports"]] != [support["expectedSupportKey"] for support in actual["realizedSupports"]]:
			fail("expected/realized support order or membership differs")
		if len(actual["c01Comparisons"]) != 12 or len(actual["c02Comparisons"]) != 12 or len(actual["c03Comparisons"]) != 24:
			fail("comparison family inventory differs")
		for support in actual["realizedSupports"]:
			if support["state"] == "Available":
				expected_support = next(item for item in expected["expectedSupports"] if item["supportKey"] == support["expectedSupportKey"])
				if [point["authoritativeKey"] for point in support["points"]] != [key["authoritativeKey"] for key in expected_support["orderedKeys"]]:
					fail("realized support keys differ from expected ordered stencil")
				for point, expected_point in zip(support["points"], expected_support["orderedKeys"]):
					if not point["authoritativeKey"] or not point["operands"]:
						fail("available support point lacks ordered operands")
					operands = expected_point["orderedOperands"]
					if len(point["operands"]) != len(operands):
						fail("realized support operand count differs from expected stencil")
					for realized, expected_operand in zip(point["operands"], operands):
						if (realized["configurationIndex"] != expected_operand["configurationIndex"]
								or realized["localIndex"] != expected_operand["transformedValueOperandLocalIndex"]):
							fail("realized support operand index differs from expected stencil")
					unique_configs = list(dict.fromkeys(operand["configurationIndex"] for operand in operands))
					if len(point["evaluatedValues"]) != len(unique_configs):
						fail("evaluated support value count differs from configuration set")
					for evaluated, configuration_index in zip(point["evaluatedValues"], unique_configs):
						expected_index = next(operand["expectedResultSeriesLocalIndex"] for operand in operands if operand["configurationIndex"] == configuration_index)
						if evaluated["configurationIndex"] != configuration_index or evaluated["resultSeriesLocalIndex"] != expected_index:
							fail("evaluated support index differs from expected result series")
		for population in actual["populations"]:
			if population["realizedMember"] != (population["state"] == "Succeeded"):
				fail("population membership state contradicts realized membership")
		verify_comparisons(actual, expected)
	for previous, current in zip(seen_origins, seen_origins[1:]):
		if current <= previous:
			fail("candidate origins are not strictly ordered")
	for aggregate in execution["aggregates"]:
		values = aggregate["originValues"]
		if len(values) != aggregate["expectedOrigins"]:
			fail("aggregate origin values disagree with expected denominator")
		defined = [number(item["value"]) for item in values if item["state"] == "Available" and item["value"] is not None]
		if len(defined) != aggregate["definedOrigins"]:
			fail("aggregate defined denominator mismatch")
		if defined:
			assert_close(aggregate["mean"], exact_mean(defined), "aggregate mean")
			assert_close(aggregate["minimum"], min(defined), "aggregate minimum")
			assert_close(aggregate["maximum"], max(defined), "aggregate maximum")
		elif aggregate["summaryStatus"] == "Available":
			fail("aggregate claims available summary without values")
	return len(seen_origins), sum(cell["status"] == "Succeeded" for candidate in execution["candidates"] for cell in candidate["configurations"])


def mutations(evidence):
	def changed(label, mutate):
		copy_evidence = copy.deepcopy(evidence)
		mutate(copy_evidence)
		try:
			verify_fixture(copy_evidence)
		except (EvidenceError, KeyError, IndexError, TypeError):
			return label
		raise AssertionError("corruption was accepted: " + label)

	first = evidence["execution"]["candidates"][0]
	return [
		changed("changed numerical value", lambda e: e["execution"]["candidates"][0]["configurations"][0]["transformation"]["transformedSignal"]["values"].__setitem__(0, {"value": "999", "bits": "408F380000000000"})),
		changed("missing configuration", lambda e: e["execution"]["candidates"][0]["configurations"].pop()),
		changed("duplicate configuration", lambda e: e["execution"]["candidates"][0]["configurations"].__setitem__(1, copy.deepcopy(e["execution"]["candidates"][0]["configurations"][0]))),
		changed("incorrect fitting mapping", lambda e: e["preflight"]["candidates"][0]["configurations"][0]["fittingSupport"]["fittingMappings"][0].__setitem__("sourceRowNumber", -1)),
		changed("incorrect warm-up mapping", lambda e: e["preflight"]["candidates"][0]["configurations"][1]["warmupSupport"]["mappings"][0].__setitem__("sourceRowNumber", -1)),
		changed("wrong source row", lambda e: e["source"]["observations"][0].__setitem__("sourceRowNumber", -1)),
		changed("wrong session date", lambda e: e["source"]["observations"][0].__setitem__("sessionDate", "1900-01-01")),
		changed("incorrect availability cutoff", lambda e: e["execution"]["candidates"][0].__setitem__("informationCutoffUtc", "1900-01-01T00:00:00Z")),
		changed("changed support order", lambda e: e["execution"]["candidates"][0]["realizedSupports"].reverse()),
		changed("incorrect operand index", lambda e: e["execution"]["candidates"][0]["realizedSupports"][0]["points"][0]["operands"][0].__setitem__("localIndex", -1)),
		changed("wrong derivative stencil", lambda e: e["execution"]["candidates"][0]["configurations"][0]["operations"][2]["series"].__setitem__("differenceOrder", 2)),
		changed("incorrect population membership", lambda e: e["execution"]["candidates"][0]["populations"][0].__setitem__("realizedMember", not first["populations"][0]["realizedMember"])),
		changed("missing comparison", lambda e: e["execution"]["candidates"][0]["c01Comparisons"].pop()),
		changed("changed metric status", lambda e: e["execution"]["candidates"][0]["configurations"][0]["operations"][0]["metrics"][0].__setitem__("status", "Undefined")),
		changed("incorrect aggregate denominator", lambda e: e["execution"]["aggregates"][0].__setitem__("expectedOrigins", -1)),
		changed("missing aggregate", lambda e: e["execution"]["aggregates"].pop()),
		changed("changed operation outcome", lambda e: e["execution"]["candidates"][0]["configurations"][0]["operations"][0].__setitem__("succeeded", False)),
		changed("changed dependency evidence", lambda e: e["execution"]["dependencyEvidence"].__setitem__("sourceCommit", "corrupt")),
		changed("nonfinite numerical value", lambda e: e["execution"]["candidates"][0]["configurations"][0]["transformation"]["transformedSignal"]["values"].__setitem__(0, {"value": "NaN", "bits": "7FF8000000000000"})),
		changed("invalid canonical type", lambda e: e["execution"]["candidates"][0]["configurations"][0]["transformation"]["transformedSignal"]["values"].__setitem__(0, "not-a-binary64")),
	]


def main():
	if len(sys.argv) < 2 or len(sys.argv) > 3:
		raise SystemExit("usage: python a2_1_2_2a_3_0_populated_reference.py <evidence.json.gz> [--self-check]")
	path = Path(sys.argv[1])
	evidence = read_evidence(path)
	origins, cells = verify_fixture(evidence)
	print(f"{evidence['fixture']['id']}: origins={origins}; successfulCells={cells}; aggregates={len(evidence['execution']['aggregates'])}; numerical/structural verification passed")
	if len(sys.argv) == 3:
		if sys.argv[2] != "--self-check":
			raise SystemExit("unknown option")
		results = mutations(evidence)
		print(f"corruption mutations rejected={len(results)}: " + ", ".join(results))
		changed_budget = copy.deepcopy(evidence)
		changed_budget["execution"]["effectiveExecutionResourcePolicy"]["maximumConfigurationAttempts"] -= 1
		if reference_execution_policy_identity(changed_budget) == reference_execution_policy_identity(evidence):
			fail("execution-policy identity ignored operational budget")
		print("operational execution-policy budget mutation changes independently reconstructed policy identity")
	return 0


if __name__ == "__main__":
	raise SystemExit(main())