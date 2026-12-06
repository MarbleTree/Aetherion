import copy
import calendar
import contextlib
import datetime
import decimal
import hashlib
import gzip
import json
import math
import re
import struct
import sys
from fractions import Fraction
from pathlib import Path
import a2_1_2_2a_2_identity_reference as cp2


MAXIMUM_EXPANDED_BYTES = 128 * 1024 * 1024
MAXIMUM_COMPRESSED_BYTES = 32 * 1024 * 1024
TOLERANCE_ABSOLUTE = 1e-10
TOLERANCE_RELATIVE = 1e-11
EXPECTED_POPULATION_KEYS = 57
EXPECTED_AGGREGATES = 1872
WINDOW_IDS = ("W01", "W02", "W03", "W04")
TRANSFORM_IDS = ("E01", "E02", "E03", "E04")
SCALAR_METRIC_IDENTIFIERS = (
	"aetherion.descriptive.signal.observation-count.v1",
	"aetherion.descriptive.signal.minimum.v1",
	"aetherion.descriptive.signal.maximum.v1",
	"aetherion.descriptive.signal.mean.v1",
	"aetherion.descriptive.signal.standard-deviation.population.v1",
	"aetherion.descriptive.signal.net-change.v1",
	"aetherion.descriptive.signal.mean-absolute-first-difference.v1",
	"aetherion.descriptive.signal.mean-absolute-second-difference.v1",
	"aetherion.descriptive.signal.rms-first-difference.v1",
	"aetherion.descriptive.signal.rms-second-difference.v1",
	"aetherion.descriptive.residual.mean.v1",
	"aetherion.descriptive.residual.mean-absolute.v1",
	"aetherion.descriptive.residual.rms.v1",
	"aetherion.descriptive.residual.maximum-absolute.v1",
)
C01_METRIC_IDENTIFIERS = (
	"aetherion.descriptive.comparison.roughness-ratio.v1",
	"aetherion.descriptive.comparison.roughness-reduction.v1",
	"aetherion.descriptive.comparison.net-change-difference.v1",
	"aetherion.descriptive.comparison.first-difference-direction-agreement.v1",
)
C03_METRIC_IDENTIFIER = "aetherion.descriptive.window-sensitivity.common-coordinate.mean-signed-difference.v1"
AGGREGATE_DOMAINS = ("Levels", "EndpointAlignedResiduals", "FirstDifferences", "SecondDifferences")


class EvidenceError(ValueError):
	pass


def fail(message):
	raise EvidenceError(message)


def _diagnostic_phase(diagnostics, name):
	return diagnostics.phase(name) if diagnostics is not None else contextlib.nullcontext()


def read_evidence(path):
	if Path(path).stat().st_size > MAXIMUM_COMPRESSED_BYTES:
		fail("compressed evidence exceeds validation bound")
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
		return canonical_json(value)
	def coordinate(value):
		return normalize_decimal(value)
	def utc_literal(value):
		return "null" if value is None else text(canonical_utc(value))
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
				"\"availableAtUtc\":" + utc_literal(mapping["availableAtUtc"]),
				"\"providerRevision\":" + ("null" if mapping["providerRevisionIdentifier"] is None else text(mapping["providerRevisionIdentifier"])),
				"\"availabilityEvidence\":" + text(mapping["availabilityEvidence"]),
			)) + "}")
		keys.append("{\"key\":" + text(key["authoritativeKey"]) + ",\"operands\":[" + ",".join(operands) + "]}")
	canonical = ",".join(parts) + ",".join(keys) + "]}"
	return cp2.EXPECTED_SUPPORT_SCHEMA + ":" + hashlib.sha256(canonical.encode("utf-8", errors="strict")).hexdigest()


def reference_source_endpoint_identity(metadata, mapping):
	instrument = metadata["instrument"]
	document = {
		"schema": "aetherion.a2.window-source-endpoint.v1",
		"importId": metadata["historicalImportId"],
		"importFingerprint": metadata["historicalImportFingerprint"],
		"sourceChecksum": metadata["sourceSha256"],
		"sourceIdentifier": metadata["sourceIdentifier"],
		"datasetIdentifier": metadata["datasetIdentifier"],
		"instrumentId": instrument["instrumentId"],
		"symbol": instrument["symbol"],
		"exchange": instrument["exchange"],
		"currency": instrument["currency"],
		"assetType": instrument["assetType"],
		"priceBasis": metadata["priceBasis"],
		"adjustmentPolicy": metadata["priceAdjustmentPolicy"],
		"adjustmentMethodology": metadata["providerAdjustmentMethodology"],
		"calendarIdentifier": metadata["calendarIdentifier"],
		"calendarVersion": metadata["calendarVersion"],
		"admissionMode": metadata["admissionMode"],
		"gapPolicy": metadata["gapPolicy"],
		"cutoffUtc": canonical_utc(metadata["informationCutoffUtc"]),
		"sourceRow": mapping["sourceRowNumber"],
		"sessionDate": mapping["sessionDate"],
		"availableAtUtc": canonical_utc(mapping["availableAtUtc"]),
		"providerRevision": mapping["providerRevisionIdentifier"],
		"availabilityEvidence": mapping["availabilityEvidence"],
	}
	payload = canonical_json(document).encode("utf-8", errors="strict")
	schema = "aetherion.a2.window-source-endpoint.v1"
	return schema + ":" + hashlib.sha256(payload).hexdigest()


def reference_typed_identity(schema, typed_values):
	hasher = hashlib.sha256()
	def append(declared_type, value):
		kind, payload, _ = cp2.encode_value(declared_type, value)
		hasher.update(bytes((kind,)))
		hasher.update(struct.pack("<i", len(payload)))
		hasher.update(payload)
	append("System.String", schema)
	for declared_type, value in typed_values:
		append(declared_type, value)
	return schema + ":" + hasher.hexdigest()


def numerical_result_values(evidence):
	execution = evidence["execution"]
	settings = evidence["preflight"]["specification"]["numericSettings"]
	dependency = execution["dependencyEvidence"]
	preflight_support_identities = {
		candidate["origin"]["scheduleOrdinal"]: [
			(cell["fittingSupport"]["fittingSupportIdentity"] if cell["fittingSupport"] is not None else None,
			 cell["warmupSupport"]["warmupSupportIdentity"] if cell["warmupSupport"] is not None else None)
			for cell in candidate["configurations"]]
		for candidate in evidence["preflight"]["candidates"]}
	def value(type_name, item):
		return type_name, item
	def string(item):
		return value("System.String", item)
	def integer(item):
		return value("System.Int32", item)
	def nullable_integer(item):
		return value("System.Nullable<System.Int32>", item)
	def long_integer(item):
		return value("System.Int64", item)
	def boolean(item):
		return value("System.Boolean", item)
	def double(item):
		return value("System.Double", number(item))
	def nullable_double(item):
		return value("System.Nullable<System.Double>", None if item is None else number(item))
	def enum(type_name, item, names):
		return value(type_name, names[item])
	def date(item):
		return value("System.DateOnly", item)
	def dependency_values():
		for key, type_name in (
			("sourceCommit", "System.String"), ("sourceEvidenceProvenance", "System.String"),
			("buildTimeSourceWorkingTreeClean", "System.Boolean"), ("corePackageIdentity", "System.String"),
			("corePackageArchiveSha256", "System.String"), ("coreResolvedPackageSha256", "System.String"),
			("signalProcessingPackageIdentity", "System.String"), ("signalProcessingPackageArchiveSha256", "System.String"),
			("signalProcessingResolvedPackageSha256", "System.String"),
		):
			yield value(type_name, dependency[key])
		for key in ("coreAssembly", "signalProcessingAssembly"):
			yield string(dependency[key]["assemblyIdentity"])
			yield string(dependency[key]["sha256"])
		for key in ("runtimeDescription", "processArchitecture", "operatingSystemArchitecture"):
			yield string(dependency[key])
	def append_mapping(mapping):
		yield integer(mapping["sourceRowNumber"])
		yield date(mapping["sessionDate"])
		yield string(mapping["availableAtUtc"])
		yield string(mapping["providerRevisionIdentifier"])
		yield enum("Aetherion.Analysis.Contracts.ObservationAvailabilityEvidence", mapping["availabilityEvidence"], {
			"AvailableByCutoff": 0, "RetrospectiveAvailabilityKnown": 1, "RetrospectiveAvailabilityUnknown": 2})
	def append_series(series):
		yield integer(len(series["values"]))
		yield string(series["effectiveSignalIdentity"]["value"])
		yield string(series["numericalUnit"])
		for coordinate, mapping, item in zip(series["originalFittingRelativeCoordinates"],
				series["sourceMappings"], series["values"]):
			yield integer(coordinate)
			yield from append_mapping(mapping)
			yield double(item)
	def append_diagnostic_semantics(diagnostics):
		yield integer(len(diagnostics))
		for diagnostic in diagnostics:
			yield string(diagnostic["algorithmDescriptor"]["id"])
			yield string(diagnostic["algorithmDescriptor"]["version"])
			yield string(diagnostic["effectiveOptions"])
	def append_numeric_context(context):
		yield boolean(context is not None)
		if context is None:
			return
		yield nullable_integer(context["seed"])
		yield double(context["absoluteTolerance"])
		yield double(context["relativeTolerance"])
		yield string(context["missingValuePolicy"])
		yield string(context["infiniteValuePolicy"])
	metric_state = {"Available": 0, "MathematicallyUndefined": 1, "Unavailable": 2, "CalculationFailure": 3}
	def append_comparison_metric(metric):
		yield string(metric["identifier"])
		yield enum("Aetherion.Research.Contracts.WindowSensitivityMetricState", metric["state"], metric_state)
		yield nullable_double(metric["value"])
		yield integer(metric["expectedCount"])
		yield integer(metric["realizedCount"])
		yield string(metric["unit"])
		yield string(metric["reasonCode"])
		yield nullable_integer(metric["numerator"])
		yield nullable_integer(metric["denominator"])
		yield integer(len(metric["directionContingencyCounts"]))
		for count in metric["directionContingencyCounts"]:
			yield integer(count)
		yield from append_numeric_context(metric["numericContext"])
		yield from append_diagnostic_semantics(metric["numericalDiagnostics"])
	def append_full_window_metric(metric):
		yield string(metric["metricIdentifier"])
		yield string(metric["unit"])
		yield nullable_double(metric["referenceValue"])
		yield string(metric["referenceReason"])
		yield nullable_double(metric["comparisonValue"])
		yield string(metric["comparisonReason"])
		yield nullable_double(metric["signedDifference"])
		yield string(metric["differenceReason"])
		yield enum("Aetherion.Research.Contracts.WindowSensitivityMetricState", metric["referenceState"], metric_state)
		yield enum("Aetherion.Research.Contracts.WindowSensitivityMetricState", metric["comparisonState"], metric_state)
		yield enum("Aetherion.Research.Contracts.WindowSensitivityMetricState", metric["differenceState"], metric_state)
	def append_scalar_metric(metric):
		yield string(metric["identifier"])
		yield string(metric["version"])
		yield enum("Aetherion.Analysis.Contracts.DescriptiveMetricStatus", metric["status"], {
			"Available": 0, "MathematicallyUndefined": 1, "NotRequested": 2, "NumericalExecutionFailure": 3})
		yield nullable_double(metric["value"])
		yield string(metric["numericalUnit"])
		yield string(metric["signalDomainFamilyIdentifier"])
		yield string(metric["effectiveSignalIdentity"]["value"])
		yield string(metric["reasonCode"])
		yield integer(metric["sampleCount"])
		yield integer(metric["expectedSampleCount"])
		yield nullable_integer(metric["denominator"])
		yield from append_diagnostic_semantics(metric["numericalDiagnostics"])
	def append_c03_operand(operand):
		yield integer(operand["configurationIndex"])
		yield integer(operand["resultSeriesLocalIndex"])
		yield integer(operand["transformedOperandLocalIndex"])
		yield integer(operand["fittingRelativeCoordinate"])
		yield double(operand["evaluationCoordinate"])
		yield integer(operand["availabilityCoordinate"])
		yield from append_mapping(operand["sourceMapping"])
		yield double(operand["transformedOperandValue"])
	for key, type_name in (("randomSeed", "System.Nullable<System.Int32>"),):
		yield value(type_name, settings[key])
	yield double(settings["absoluteTolerance"])
	yield double(settings["relativeTolerance"])
	yield string(settings["missingValuePolicyIdentifier"])
	yield string(settings["infiniteValuePolicyIdentifier"])
	yield from dependency_values()
	yield integer(len(execution["candidates"]))
	for candidate in execution["candidates"]:
		yield integer(candidate["origin"]["scheduleOrdinal"])
		yield date(candidate["origin"]["sessionDate"])
		yield integer(len(candidate["configurations"]))
		for cell in candidate["configurations"]:
			transformation = cell["transformation"]
			if transformation is not None:
				fitting_identity, warmup_identity = preflight_support_identities[
					candidate["origin"]["scheduleOrdinal"]][cell["configurationIndex"]]
				yield string(fitting_identity)
				yield string(warmup_identity)
				yield string(transformation["transformedSignal"]["effectiveSignalIdentity"]["value"])
				yield string(transformation["transformedSignal"]["numericalUnit"])
				yield from append_series(transformation["transformedSignal"])
				yield from append_series(transformation["residualSignal"])
				difference_series = [cell["operations"][index]["series"] for index in (2, 3)] if cell["status"] == "Succeeded" else []
				yield integer(len(difference_series))
				for series in difference_series:
					yield string(series["metricIdentifier"])
					yield integer(len(series["points"]))
					for point in series["points"]:
						yield integer(point["localNumericalIndex"])
						yield integer(point["originalFittingEndpointCoordinate"])
						yield double(point["numericalEvaluationCoordinate"])
						yield integer(point["causalAvailabilityCoordinate"])
						yield from append_mapping(point["sourceMapping"])
						yield double(point["value"])
			scalar_metrics = []
			if cell["status"] == "Succeeded":
				for operation_index in (0, 1):
					scalar_metrics.extend(cell["operations"][operation_index]["metrics"])
				for operation_index in (2, 3):
					scalar_metrics.extend(metric for metric in cell["operations"][operation_index]["metrics"] if not metric["hasSeries"])
			yield integer(len(scalar_metrics))
			for metric in scalar_metrics:
				yield from append_scalar_metric(metric)
		yield integer(len(candidate["realizedSupports"]))
		for support in candidate["realizedSupports"]:
			yield string(support["identity"])
			yield enum("Aetherion.Research.Contracts.WindowSensitivityRealizedSupportState", support["state"], {
				"Available": 0, "DefinedEmpty": 1, "UnavailableDueToExpectedSupport": 2, "UnavailableDueToConfigurationFailure": 3})
			yield integer(len(support["points"]))
			for point in support["points"]:
				yield string(point["authoritativeKey"])
				yield integer(len(point["operands"]))
				for operand in point["operands"]:
					yield double(operand["value"])
				yield integer(len(point["evaluatedValues"]))
				for evaluated in point["evaluatedValues"]:
					yield integer(evaluated["configurationIndex"])
					yield integer(evaluated["resultSeriesLocalIndex"])
					yield double(evaluated["value"])
		yield integer(len(candidate["c01Comparisons"]))
		for comparison in candidate["c01Comparisons"]:
			yield string(comparison["populationKey"])
			yield integer(len(comparison["metrics"]))
			for metric in comparison["metrics"]:
				yield from append_comparison_metric(metric)
		yield integer(len(candidate["c02Comparisons"]))
		for comparison in candidate["c02Comparisons"]:
			yield string(comparison["populationKey"])
			yield integer(len(comparison["metrics"]))
			for metric in comparison["metrics"]:
				yield from append_full_window_metric(metric)
		yield integer(len(candidate["c03Comparisons"]))
		for comparison in candidate["c03Comparisons"]:
			yield string(comparison["populationKey"])
			yield integer(len(comparison["domains"]))
			for domain in comparison["domains"]:
				yield string(domain["expectedIdentity"])
				yield string(domain["realizedIdentity"])
				yield from append_comparison_metric(domain["metric"])
				yield integer(len(domain["points"]))
				for point in domain["points"]:
					yield string(point["authoritativeKey"])
					yield string(domain["expectedIdentity"])
					yield string(domain["realizedIdentity"])
					yield double(point["leftValue"])
					yield double(point["rightValue"])
					yield double(point["signedDifference"])
					predicate = {"Unestablished": 0, "EstablishedFalse": 1, "EstablishedTrue": 2}
					for name in ("authoritativeEndpointMatch", "completeOrderedStencilMatch", "localTransformationContextMatch", "numericalAgreement"):
						yield enum("Aetherion.Research.Contracts.WindowSensitivityPredicateState", point[name], predicate)
					yield boolean(point["unexpectedExactAgreementViolation"])
					for name in ("leftOutputContextIdentities", "rightOutputContextIdentities"):
						yield integer(len(point[name]))
						for identity in point[name]:
							yield string(identity)
					yield integer(len(point["orderedOperands"]))
					for operand in point["orderedOperands"]:
						yield from append_c03_operand(operand)
	yield integer(len(execution["aggregates"]))
	for aggregate in execution["aggregates"]:
		for key in ("aggregateKey", "populationKey", "metricIdentifier"):
			yield string(aggregate[key])
		yield enum("Aetherion.Research.Contracts.WindowSensitivityAggregateValueRole", aggregate["valueRole"], {
			"CellMetric": 0, "C01Metric": 1, "C02Reference": 2, "C02Comparison": 3, "C02SignedDifference": 4, "C03MeanDifference": 5})
		yield string(aggregate["unit"])
		for key in ("expectedOrigins", "eligibleOrigins", "attemptedOrigins", "successfulOrigins", "failedOrigins",
				"excludedOrigins", "notAttemptedOrigins", "coverageNumerator", "coverageDenominator"):
			yield integer(aggregate[key])
		yield nullable_double(aggregate["coverage"])
		yield enum("Aetherion.Research.Contracts.AggregateSummaryStatus", aggregate["summaryStatus"], {
			"Available": 0, "NoDefinedValues": 1, "CalculationFailure": 2})
		for key in ("mean", "minimum", "maximum"):
			yield nullable_double(aggregate[key])
		yield integer(len(aggregate["originValues"]))
		for origin in aggregate["originValues"]:
			yield integer(origin["candidateOrdinal"])
			yield enum("Aetherion.Research.Contracts.WindowSensitivityMetricState", origin["state"], metric_state)
			yield nullable_double(origin["value"])
			yield string(origin["reasonCode"])


def reference_numerical_result_identity(evidence):
	return reference_typed_identity(
		"aetherion.a2.window-sensitivity-numerical-result.v1", numerical_result_values(evidence))


def verify_numerical_trace_prefix(evidence):
	trace = evidence["execution"]["numericalIdentityTrace"]
	if trace is None:
		return
	if trace["identity"] != evidence["execution"]["numericalResultIdentity"]:
		fail("bounded production identity trace reports a different observed identity")
	fields = trace["fields"]
	def expected_values():
		yield "System.String", "aetherion.a2.window-sensitivity-numerical-result.v1"
		yield from numerical_result_values(evidence)
	values = expected_values()
	encoded_length = 0
	expected_index = 0
	for relative_index, field in enumerate(fields):
		target_index = field.get("fieldIndex", relative_index)
		while expected_index < target_index:
			try:
				next(values)
			except StopIteration as error:
				raise EvidenceError("production numerical identity trace starts beyond independently generated fields") from error
			expected_index += 1
		try:
			declared_type, item = next(values)
		except StopIteration as error:
			raise EvidenceError("production numerical identity trace exceeds independently generated fields") from error
		kind, payload, _ = cp2.encode_value(declared_type, item)
		encoded = bytes((kind,)) + struct.pack("<i", len(payload)) + payload
		if (field["declaredType"] != declared_type or field["typeDiscriminator"] != kind
				or field["payloadLength"] != len(payload) or field["encodedBytesHex"] != encoded.hex()):
			fail(f"independent numerical identity field differs from bounded production trace at index {target_index}")
		encoded_length += len(encoded)
		expected_index += 1
	if encoded_length != trace["encodedLength"]:
		fail("production numerical identity trace encoded length differs from its fields")
	if not trace["fieldsTruncated"]:
		try:
			next(values)
		except StopIteration:
			pass
		else:
			fail("complete production numerical identity trace omitted independent fields")


def result_content_values(evidence):
	execution = evidence["execution"]
	preflight_candidates = evidence["preflight"]["candidates"]
	def value(type_name, item):
		return type_name, item
	def string(item):
		return value("System.String", item)
	def integer(item):
		return value("System.Int32", item)
	def nullable_integer(item):
		return value("System.Nullable<System.Int32>", item)
	def long_integer(item):
		return value("System.Int64", item)
	def boolean(item):
		return value("System.Boolean", item)
	def enum(type_name, item, names):
		return value(type_name, names[item])
	def time_span_ticks(text):
		if text is None:
			return 0
		match = re.fullmatch(r"(?P<sign>-)?(?:(?P<days>\d+)\.)?(?P<hours>\d{1,2}):(?P<minutes>\d{2}):(?P<seconds>\d{2})(?:\.(?P<fraction>\d{1,7}))?", text)
		if match is None:
			fail("effective wall-clock duration has an unsupported format")
		days = int(match.group("days") or 0)
		seconds = (((days * 24 + int(match.group("hours"))) * 60 + int(match.group("minutes"))) * 60
			+ int(match.group("seconds")))
		ticks = seconds * 10_000_000 + int((match.group("fraction") or "").ljust(7, "0"))
		return -ticks if match.group("sign") else ticks
	def numeric_context(context):
		yield boolean(context is not None)
		if context is None:
			return
		yield value("System.Nullable<System.Int32>", context["seed"])
		yield value("System.Double", number(context["absoluteTolerance"]))
		yield value("System.Double", number(context["relativeTolerance"]))
		yield string(context["missingValuePolicy"])
		yield string(context["infiniteValuePolicy"])
	def numeric_context_content(context):
		yield from numeric_context(context)
		yield long_integer(context["maximumWorkUnits"] if context is not None else 0)
		yield integer(context["maximumMemoryMegabytes"] if context is not None else 0)
		yield boolean(context is not None and context["maximumWallClockTime"] is not None)
		if context is not None and context["maximumWallClockTime"] is not None:
			yield long_integer(time_span_ticks(context["maximumWallClockTime"]))
	def diagnostics(items):
		yield integer(len(items))
		for diagnostic in items:
			yield string(diagnostic["algorithmDescriptor"]["id"])
			yield string(diagnostic["algorithmDescriptor"]["version"])
			yield string(diagnostic["effectiveOptions"])
			yield nullable_integer(diagnostic["workEstimateVersion"])
			yield value("System.Nullable<System.Double>", None if diagnostic["estimatedWorkUnits"] is None else float(diagnostic["estimatedWorkUnits"]))
			yield nullable_integer(diagnostic["memoryEstimateVersion"])
			yield value("System.Nullable<System.Double>", None if diagnostic["estimatedAdditionalMemoryBytes"] is None else float(diagnostic["estimatedAdditionalMemoryBytes"]))
			yield string(diagnostic["errorCode"])
			yield string(diagnostic["errorMessage"])
			yield integer(len(diagnostic["warnings"]))
			for warning in diagnostic["warnings"]:
				yield string(warning["code"])
				yield string(warning["message"])
	yield string(execution["numericalResultIdentity"])
	yield enum("Aetherion.Research.Contracts.WindowSensitivityExecutionLifecycleStatus", execution["status"], {
		"Completed": 0, "CompletedWithFailures": 1, "Failed": 2})
	yield integer(len(execution["candidates"]))
	if len(preflight_candidates) != len(execution["candidates"]):
		fail("result-content preflight/execution candidate inventories differ")
	for preflight_candidate, candidate in zip(preflight_candidates, execution["candidates"]):
		if preflight_candidate["origin"] != candidate["origin"]:
			fail("result-content candidate association differs")
		expected_support_counts = {item["supportKey"]: len(item["orderedKeys"])
			for item in preflight_candidate["expectedSupports"]}
		yield integer(len(candidate["realizedSupports"]))
		for support in candidate["realizedSupports"]:
			yield string(support["expectedSupportIdentity"])
			yield enum("Aetherion.Research.Contracts.WindowExpectedSupportState", support["expectedState"], {
				"Available": 0, "DefinedEmpty": 1, "Unavailable": 2})
			if support["expectedSupportKey"] not in expected_support_counts:
				fail("result-content support is missing from its associated preflight candidate")
			yield integer(expected_support_counts[support["expectedSupportKey"]])
			yield string(support["identity"])
			yield enum("Aetherion.Research.Contracts.WindowSensitivityRealizedSupportState", support["state"], {
				"Available": 0, "DefinedEmpty": 1, "UnavailableDueToExpectedSupport": 2, "UnavailableDueToConfigurationFailure": 3})
			yield integer(len(support["points"]))
			yield string(support["unavailableReasonCode"])
		yield integer(len(candidate["populations"]))
		for population in candidate["populations"]:
			yield string(population["populationKey"])
			yield enum("Aetherion.Research.Contracts.WindowSensitivityPopulationExecutionState", population["state"], {
				"Ineligible": 0, "NotAttempted": 1, "Succeeded": 2, "Failed": 3})
			yield boolean(population["eligible"])
			yield string(population["realizedPopulationIdentity"])
		yield integer(len(candidate["configurations"]))
		for cell in candidate["configurations"]:
			yield string(cell["combinedConfigurationIdentity"])
			yield enum("Aetherion.Research.Contracts.WindowSensitivityCellExecutionStatus", cell["status"], {
				"NotAttemptedPreflightExcluded": 0, "NotAttemptedExecutionStopped": 1, "Succeeded": 2, "Failed": 3})
			yield string(cell["failureCode"])
			yield integer(len(cell["diagnosticCodes"]))
			for diagnostic in cell["diagnosticCodes"]:
				yield string(diagnostic)
			yield integer(len(cell["warningCodes"]))
			for warning in cell["warningCodes"]:
				yield string(warning)
			scalar_metrics = []
			if cell["status"] == "Succeeded":
				for operation_index in (0, 1):
					scalar_metrics.extend(cell["operations"][operation_index]["metrics"])
				for operation_index in (2, 3):
					scalar_metrics.extend(metric for metric in cell["operations"][operation_index]["metrics"] if not metric["hasSeries"])
			yield integer(len(scalar_metrics))
			for metric in scalar_metrics:
				yield from diagnostics(metric["numericalDiagnostics"])
		yield integer(len(candidate["c01Comparisons"]))
		for comparison in candidate["c01Comparisons"]:
			yield integer(len(comparison["metrics"]))
			for metric in comparison["metrics"]:
				yield from numeric_context_content(metric["numericContext"])
				yield from diagnostics(metric["numericalDiagnostics"])
		yield integer(len(candidate["c03Comparisons"]))
		for comparison in candidate["c03Comparisons"]:
			yield integer(len(comparison["domains"]))
			for domain in comparison["domains"]:
				yield from numeric_context_content(domain["metric"]["numericContext"])
				yield from diagnostics(domain["metric"]["numericalDiagnostics"])
	yield integer(len(execution["aggregates"]))
	for aggregate in execution["aggregates"]:
		yield string(aggregate["aggregateKey"])
		for key in ("expectedOrigins", "eligibleOrigins", "attemptedOrigins", "successfulOrigins", "definedOrigins",
				"undefinedOrigins", "unavailableOrigins"):
			yield integer(aggregate[key])
		yield enum("Aetherion.Research.Contracts.AggregateSummaryStatus", aggregate["summaryStatus"], {
			"Available": 0, "NoDefinedValues": 1, "CalculationFailure": 2})
		yield string(aggregate["summaryFailureCode"])
		yield from diagnostics(aggregate["numericalDiagnostics"])
	yield integer(len(execution["failureCodes"]))
	for failure in execution["failureCodes"]:
		yield string(failure)
	yield integer(len(execution["numericalOperations"]))
	for operation in execution["numericalOperations"]:
		yield integer(operation["candidateOrdinal"])
		yield nullable_integer(operation["configurationIndex"])
		yield string(operation["evidenceKey"])
		yield enum("Aetherion.Research.Contracts.WindowSensitivityNumericalOperationKind", operation["operation"], {
			"ConfigurationTransformation": 0, "SignalMetrics": 1, "ResidualMetrics": 2, "FirstDifferenceMetrics": 3,
			"SecondDifferenceMetrics": 4, "C01MatchedIdentityRms": 5, "C03SupplementaryMean": 6,
			"C03PrimaryMean": 7, "AggregateStatistics": 8, "C01MatchedAlternateRms": 9})
		yield enum("Aetherion.Research.Contracts.WindowSensitivityNumericalOperationStatus", operation["status"], {
			"NotAttempted": 0, "AttemptedSucceeded": 1, "AttemptedFailed": 2})
		yield boolean(operation["adapterInvoked"])
		yield integer(operation["tensorSpaceOperationReservations"])
		yield nullable_integer(operation["tensorSpaceOperationAttemptsObserved"])
		yield integer(operation["diagnosticReferenceOccurrences"])
		yield integer(operation["warningReferenceOccurrences"])


def reference_result_content_identity(evidence):
	return reference_typed_identity(
		"aetherion.a2.window-sensitivity-result-content.v1", result_content_values(evidence))


def verify_result_content_trace_prefix(evidence):
	trace = evidence["execution"]["resultContentIdentityTrace"]
	if trace is None:
		return
	if trace["identity"] != evidence["execution"]["resultContentIdentity"]:
		fail("bounded production result-content trace reports a different observed identity")
	def expected_values():
		yield "System.String", "aetherion.a2.window-sensitivity-result-content.v1"
		yield from result_content_values(evidence)
	values = expected_values()
	encoded_length = 0
	for index, field in enumerate(trace["fields"]):
		try:
			declared_type, item = next(values)
		except StopIteration as error:
			raise EvidenceError("production result-content trace exceeds independently generated fields") from error
		kind, payload, _ = cp2.encode_value(declared_type, item)
		encoded = bytes((kind,)) + struct.pack("<i", len(payload)) + payload
		if (field["declaredType"] != declared_type or field["typeDiscriminator"] != kind
				or field["payloadLength"] != len(payload) or field["encodedBytesHex"] != encoded.hex()):
			fail(f"independent result-content field differs from bounded production trace at index {index}")
		encoded_length += len(encoded)
	if encoded_length != trace["encodedLength"]:
		fail("production result-content trace encoded length differs from its fields")
	if not trace["fieldsTruncated"]:
		try:
			next(values)
		except StopIteration:
			pass
		else:
			fail("complete production result-content trace omitted independent fields")


def reference_source_stencil_identity(domain, endpoint_identities):
	schema = "aetherion.a2.window-source-stencil.v1"
	payload = canonical_json({"schema": schema, "domain": domain, "endpoints": endpoint_identities})
	return schema + ":" + hashlib.sha256(payload.encode("utf-8", errors="strict")).hexdigest()


def expected_support_definitions():
	definitions = []
	for window_index, window in enumerate(WINDOW_IDS):
		for transformation_index, transformation in enumerate(TRANSFORM_IDS[1:], start=1):
			for domain in ("levels", "residuals", "first-differences"):
				definitions.append((f"C01-{window}-E01-{transformation}-{domain}", "C01Pair", {
					"levels": "Levels", "residuals": "EndpointAlignedResiduals", "first-differences": "FirstDifferences"
				}[domain], [window_index * 4, window_index * 4 + transformation_index]))
	for window_index in (0, 2, 3):
		window = WINDOW_IDS[window_index]
		for transformation_index, transformation in enumerate(TRANSFORM_IDS):
			for domain in ("levels", "residuals", "first-differences", "second-differences"):
				definitions.append((f"C03-{window}-W02-{transformation}-{domain}", "C03Pair", {
					"levels": "Levels", "residuals": "EndpointAlignedResiduals", "first-differences": "FirstDifferences",
					"second-differences": "SecondDifferences"
				}[domain], [window_index * 4 + transformation_index, 4 + transformation_index]))
	for domain in ("levels", "residuals", "first-differences", "second-differences"):
		definitions.append((f"ALL16-{domain}", "Complete16Matrix", {
			"levels": "Levels", "residuals": "EndpointAlignedResiduals", "first-differences": "FirstDifferences",
			"second-differences": "SecondDifferences"
		}[domain], list(range(16))))
	if len(definitions) != 88 or len({item[0] for item in definitions}) != 88:
		fail("independent expected-support definition inventory is invalid")
	return definitions


def generate_expected_support_membership(candidate):
	cells = candidate["configurations"]
	observed = candidate["expectedSupports"]
	definitions = expected_support_definitions()
	if len(observed) != len(definitions):
		fail("expected-support inventory differs from independent fixed definitions")
	generated = []
	for definition, actual in zip(definitions, observed):
		support_key, role, domain, configuration_indexes = definition
		if (actual["supportKey"], actual["role"], actual["domain"], actual["configurationIndexes"]) != (
				support_key, role, domain, configuration_indexes):
			fail("expected-support key, role, domain, or configuration order differs from independent definition")
		if any(cells[index]["eligibilityStatus"] != "Eligible" for index in configuration_indexes):
			generated.append({"supportKey": support_key, "role": role, "domain": domain,
				"configurationIndexes": configuration_indexes, "expectedState": "Unavailable",
				"unavailableReasonCode": "required_configuration_ineligible", "orderedKeys": []})
			continue
		width = {"Levels": 1, "EndpointAlignedResiduals": 1, "FirstDifferences": 2, "SecondDifferences": 3}[domain]
		configuration_indexes_to_points = []
		for configuration_index in configuration_indexes:
			cell = cells[configuration_index]
			snapshot = cell["fittingSupport"]
			metadata = snapshot["metadata"]
			point_index = {}
			point_count = max(0, cell["expectedOutputLength"] - width + 1)
			for result_index in range(point_count):
				endpoint_coordinate = cell["expectedOmittedPrefix"] + result_index + width - 1
				evaluation_offset = {"FirstDifferences": decimal.Decimal("0.5"),
					"SecondDifferences": decimal.Decimal(1)}.get(domain, decimal.Decimal(0))
				evaluation_coordinate = normalize_decimal(decimal.Decimal(endpoint_coordinate) - evaluation_offset)
				operands = []
				endpoint_identities = []
				for stencil_index in range(width):
					operand_local_index = result_index + stencil_index
					fitting_coordinate = cell["expectedOmittedPrefix"] + operand_local_index
					mapping = snapshot["fittingMappings"][fitting_coordinate]
					endpoint_identities.append(reference_source_endpoint_identity(metadata, mapping))
					operands.append({
						"configurationIndex": configuration_index,
						"expectedResultSeriesLocalIndex": result_index,
						"transformedValueOperandLocalIndex": operand_local_index,
						"fittingRelativeCoordinate": fitting_coordinate,
						"expectedNumericalEvaluationCoordinate": evaluation_coordinate,
						"expectedAvailabilityCoordinate": endpoint_coordinate,
						"sourceMapping": mapping,
					})
				authoritative_key = reference_source_stencil_identity(domain, endpoint_identities)
				if authoritative_key in point_index:
					fail("independent expected-support source stencil is duplicated")
				point_index[authoritative_key] = {"authoritativeKey": authoritative_key, "orderedOperands": operands}
			configuration_indexes_to_points.append(point_index)
		common_keys = sorted(set(configuration_indexes_to_points[0]).intersection(
			*(set(point_index) for point_index in configuration_indexes_to_points[1:])))
		ordered_keys = [{"authoritativeKey": key, "orderedOperands": [
			operand for point_index in configuration_indexes_to_points for operand in point_index[key]["orderedOperands"]
		]} for key in common_keys]
		generated.append({"supportKey": support_key, "role": role, "domain": domain,
			"configurationIndexes": configuration_indexes,
			"expectedState": "Available" if ordered_keys else "DefinedEmpty",
			"unavailableReasonCode": None, "orderedKeys": ordered_keys})
	return generated


def reference_preflight_identity(evidence):
	preflight = evidence["preflight"]
	candidate_documents = []
	for candidate in preflight["candidates"]:
		generated_supports = generate_expected_support_membership(candidate)
		cells = []
		for cell in candidate["configurations"]:
			fitting = cell["fittingSupport"]
			warmup = cell["warmupSupport"]
			diagnostics = cell["diagnosticCodes"]
			warnings = cell["warningCodes"]
			if len(diagnostics) >= 64 or len(warnings) >= 64:
				fail("preflight diagnostic truncation cannot be independently inferred from this bounded fixture")
			cells.append({
				"configuration": cell["configuration"]["combinedConfigurationIdentity"],
				"status": cell["eligibilityStatus"],
				"preparationStatus": cell["preparationStatusCode"],
				"exclusion": cell["exclusionReasonCode"],
				"admittedCount": cell["admittedFittingObservationCount"],
				"fittingSupportIdentity": fitting["fittingSupportIdentity"] if fitting is not None else None,
				"warmupSupportIdentity": warmup["warmupSupportIdentity"] if warmup is not None else None,
				"expectedOutputLength": cell["expectedOutputLength"],
				"omittedPrefix": cell["expectedOmittedPrefix"],
				"diagnosticsTruncated": cell["diagnosticCodesTruncated"],
				"warningsTruncated": cell["warningCodesTruncated"],
				"diagnostics": diagnostics,
				"warnings": warnings,
			})
		populations = [{"key": population["populationKey"], "eligible": population["eligible"]}
			for population in candidate["populations"]]
		expected_support_records = [{
			"key": support["supportKey"],
			"identity": reference_expected_support_identity(generated),
		} for support, generated in zip(candidate["expectedSupports"], generated_supports)]
		candidate_documents.append({
			"ordinal": candidate["origin"]["scheduleOrdinal"],
			"date": candidate["origin"]["sessionDate"],
			"cutoffUtc": canonical_utc(candidate["informationCutoffUtc"]),
			"cells": cells,
			"populations": populations,
			"expectedSupports": expected_support_records,
		})
	retention_fields = (
		"candidateRecords", "configurationRecords", "fittingSnapshots", "fittingMappingValueEntries",
		"warmupMappingValueEntries", "originPopulationRecords", "expectedSupportStates",
		"fittingSnapshotReferences", "fittingDecimalValueEntries", "fittingSourceMappingReferences",
		"warmupDecimalValueEntries", "warmupSourceMappingReferences", "prospectiveTargetMappingReferences",
		"expectedSupportPointObjects", "expectedSupportKeyReferences", "expectedSupportOperandOccurrences",
		"expectedSupportSourceMappingReferences", "expectedSupportConfigurationIndexReferences",
		"diagnosticReferenceOccurrences", "warningReferenceOccurrences", "temporaryPreparationMappingValueEntries",
		"temporaryPreparationDecimalValueEntries", "temporaryPreparationSourceMappingReferences",
		"temporarySupportIndexOperandOccurrences",
	)
	def retention_document(key):
		return {name: preflight[key][name] for name in retention_fields}
	document = {
		"schema": "aetherion.a2.window-sensitivity-preflight.v1",
		"specificationIdentity": preflight["specification"]["specificationIdentity"],
		"candidates": candidate_documents,
		"expectedRetention": retention_document("expectedRetentionCounts"),
		"actualRetention": retention_document("actualRetentionCounts"),
	}
	payload = canonical_json(document).encode("utf-8", errors="strict")
	schema = "aetherion.a2.window-sensitivity-preflight.v1"
	return schema + ":" + hashlib.sha256(payload).hexdigest()


def verify_expected_support_membership(candidate):
	generated = generate_expected_support_membership(candidate)
	for expected, actual in zip(generated, candidate["expectedSupports"]):
		if (expected["expectedState"] != actual["expectedState"]
				or expected["unavailableReasonCode"] != actual["unavailableReasonCode"]
				or expected["orderedKeys"] != actual["orderedKeys"]):
			fail("expected-support membership differs from independent source mapping/stencil reconstruction")
	return generated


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
	return schema + ":" + hashlib.sha256(canonical_json(document).encode("utf-8", errors="strict")).hexdigest()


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


def reference_specification_canonical_json(evidence):
	request = evidence["specificationRequest"]
	resolved = evidence["preflight"]["specification"]
	source = request["source"]
	instrument = source["instrument"]
	def text(value):
		return canonical_json(value)
	def utc(value):
		return canonical_utc(value)
	def raw_number(value):
		return repr(float(value)).replace("e", "E")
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
	return dump(document)


def reference_specification_identity(evidence):
	schema = "aetherion.a2.window-sensitivity-specification.v1"
	canonical = reference_specification_canonical_json(evidence)
	return schema + ":" + hashlib.sha256(canonical.encode("utf-8", errors="strict")).hexdigest()


def reference_fitting_support_canonical_payload(cell):
	configuration = cell["configuration"]
	support = cell["fittingSupport"]
	metadata = support["metadata"]
	window = configuration["window"]
	document = {
		"schema": "aetherion.a2.window-fitting-support.v1",
		"window": {
			"id": window["identifier"],
			"policy": window["policy"],
			"requestedCount": window["fittingCount"],
		},
		"metadata": {
			"importId": metadata["historicalImportId"],
			"importFingerprint": metadata["historicalImportFingerprint"],
			"sourceChecksum": metadata["sourceSha256"],
			"sourceIdentifier": metadata["sourceIdentifier"],
			"datasetIdentifier": metadata["datasetIdentifier"],
			"providerRevisionIdentifier": metadata["providerRevisionIdentifier"],
			"sourceRetrievedAtUtc": canonical_utc(metadata["sourceRetrievedAtUtc"]),
			"instrumentId": metadata["instrument"]["instrumentId"],
			"symbol": metadata["instrument"]["symbol"],
			"exchange": metadata["instrument"]["exchange"],
			"currency": metadata["currency"],
			"assetType": metadata["instrument"]["assetType"],
			"priceBasis": metadata["priceBasis"],
			"adjustmentPolicy": metadata["priceAdjustmentPolicy"],
			"adjustmentMethodology": metadata["providerAdjustmentMethodology"],
			"availabilityPolicy": metadata["availabilityPolicyIdentifier"],
			"declaredMarket": metadata["declaredMarket"],
			"declaredTimeZoneId": metadata["declaredTimeZoneId"],
			"historicalEvidenceIndependentlyVerified": metadata["historicalEvidenceIndependentlyVerified"],
			"calendarIdentifier": metadata["calendarIdentifier"],
			"calendarVersion": metadata["calendarVersion"],
			"exceptionalClosures": metadata["exceptionalCalendarClosures"],
			"admissionMode": metadata["admissionMode"],
			"gapPolicy": metadata["gapPolicy"],
			"origin": metadata["originSession"],
			"cutoffUtc": canonical_utc(metadata["informationCutoffUtc"]),
			"fittingCount": metadata["effectiveFittingObservationCount"],
			"fittingStart": metadata["fittingStartSession"],
		},
		"fitting": [
			{
				"coordinate": mapping["numericalCoordinate"],
				"sourceRow": mapping["sourceRowNumber"],
				"date": mapping["sessionDate"],
				"value": RawDecimal(value),
				"availableAtUtc": canonical_utc(mapping["availableAtUtc"]),
				"providerRevision": mapping["providerRevisionIdentifier"],
				"availabilityEvidence": mapping["availabilityEvidence"],
			}
			for value, mapping in zip(support["fittingValues"], support["fittingMappings"])
		],
		"targets": [
			{"horizon": target["horizon"], "coordinate": target["numericalCoordinate"], "date": target["targetSession"]}
			for target in support["targets"]
		],
	}
	return canonical_json(document)


def reference_fitting_support_identity(cell):
	payload = reference_fitting_support_canonical_payload(cell).encode("utf-8", errors="strict")
	return "aetherion.a2.window-fitting-support.v1:" + hashlib.sha256(payload).hexdigest()


def compare_fitting_support_canonical_payload(cell, production_path):
	reference = reference_fitting_support_canonical_payload(cell).encode("utf-8", errors="strict")
	with Path(production_path).open("rb") as stream:
		production = stream.read(65_537)
	if len(reference) > 65_536 or len(production) > 65_536:
		fail("fitting-support diagnostic payload exceeded 65,536 bytes")
	if production == reference:
		return None, production, reference
	limit = min(len(reference), len(production))
	offset = next((index for index in range(limit) if reference[index] != production[index]), limit)
	if production[:offset] + b"}" + production[offset:] != reference:
		fail(f"fitting-support payload has a divergence beyond one metadata terminator; first byte offset {offset}")
	boundary = b'"fittingStart":"' + cell["fittingSupport"]["metadata"]["fittingStartSession"].encode("ascii") + b'"'
	if reference.find(boundary) + len(boundary) != offset:
		fail(f"single-byte divergence at {offset} does not follow metadata.fittingStart")
	return offset, production, reference


def reference_warmup_support_identity(fitting_identity, warmup):
	document = {
		"schema": "aetherion.a2.window-warmup-support.v1",
		"fittingSupportIdentity": fitting_identity,
		"warmup": [
			{
				"coordinate": mapping["numericalCoordinate"],
				"sourceRow": mapping["sourceRowNumber"],
				"date": mapping["sessionDate"],
				"value": RawDecimal(value),
				"availableAtUtc": canonical_utc(mapping["availableAtUtc"]),
				"providerRevision": mapping["providerRevisionIdentifier"],
				"availabilityEvidence": mapping["availabilityEvidence"],
			}
			for value, mapping in zip(warmup["values"], warmup["mappings"])
		],
	}
	return "aetherion.a2.window-warmup-support.v1:" + hashlib.sha256(
		canonical_json(document).encode("utf-8", errors="strict")).hexdigest()


class RawDecimal:
	def __init__(self, value):
		self.value = normalize_decimal(value)


def normalize_decimal(value):
	parsed = decimal.Decimal(str(value))
	if not parsed.is_finite():
		fail("nonfinite decimal in canonical JSON")
	sign, raw_digits, exponent = parsed.as_tuple()
	digits = list(raw_digits)
	if not any(digits):
		return "0"
	while digits[-1] == 0:
		digits.pop()
		exponent += 1
	digit_text = "".join(str(digit) for digit in digits)
	if exponent >= 0:
		length = len(digit_text) + exponent + sign
		if length > 8192:
			fail("canonical decimal exceeds the supported number length")
		result = digit_text + ("0" * exponent)
	else:
		scale = -exponent
		integer_digits = len(digit_text) - scale
		length = (1 if sign else 0) + (len(digit_text) + 1 if integer_digits > 0 else 2 + scale)
		if length > 8192:
			fail("canonical decimal exceeds the supported number length")
		if integer_digits > 0:
			result = digit_text[:integer_digits] + "." + digit_text[integer_digits:]
		else:
			result = "0." + ("0" * -integer_digits) + digit_text
	return ("-" if sign else "") + result


def canonical_json(value):
	def quote(text):
		parts = ['"']
		for character in text:
			ordinal = ord(character)
			if character == '"':
				parts.append('\\"')
			elif character == "\\":
				parts.append("\\\\")
			elif ordinal < 32:
				parts.append(f"\\u00{ordinal:02x}")
			else:
				parts.append(character)
		parts.append('"')
		return "".join(parts)
	def dump(item):
		if isinstance(item, RawDecimal):
			return item.value
		if item is None:
			return "null"
		if isinstance(item, bool):
			return "true" if item else "false"
		if isinstance(item, str):
			return quote(item)
		if isinstance(item, int):
			return str(item)
		if isinstance(item, list):
			return "[" + ",".join(dump(entry) for entry in item) + "]"
		if isinstance(item, dict):
			return "{" + ",".join(dump(key) + ":" + dump(entry) for key, entry in item.items()) + "}"
		fail("unsupported canonical JSON value")
	return dump(value)


def canonical_utc(value):
	if value is None:
		return None
	match = re.fullmatch(r"(\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2})(?:\.(\d{1,7}))?(Z|[+-]\d{2}:\d{2})", value)
	if match is None:
		fail("UTC timestamp does not use a supported ISO-8601 offset form")
	fraction = (match.group(2) or "").ljust(7, "0")
	zone = "+00:00" if match.group(3) == "Z" else match.group(3)
	parsed = datetime.datetime.fromisoformat(match.group(1) + "." + fraction[:6] + zone)
	utc = parsed.astimezone(datetime.timezone.utc)
	return utc.strftime("%Y-%m-%dT%H:%M:%S.") + f"{utc.microsecond:06d}{fraction[6]}Z"


def verify_canonicalization_contract():
	with decimal.localcontext() as context:
		context.prec = 4
		decimal_cases = {
			"1234567890123456789012345.6700": "1234567890123456789012345.67",
			"1.2300E-5": "0.0000123",
			"1E+3": "1000",
			"-0.000": "0",
		}
		for source, expected in decimal_cases.items():
			if normalize_decimal(source) != expected:
				fail("exact decimal canonicalization contract failed")
	if canonical_json({"null": None, "empty": "", "unicode": "é", "controls": "\u0000\u001f\n\t"}) != (
		'{"null":null,"empty":"","unicode":"é","controls":"\\u0000\\u001f\\u000a\\u0009"}'):
		fail("canonical string/null escaping contract failed")
	if canonical_utc("2024-01-01T01:02:03.1234567+02:30") != "2023-12-31T22:32:03.1234567Z":
		fail("seven-digit UTC timestamp canonicalization contract failed")
	for value in (0.0, -0.0, 1e-10, 1.2345678901234567, 1e20):
		if struct.pack("<d", float(repr(value))) != struct.pack("<d", value):
			fail("binary64 round-trip canonicalization contract failed")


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
			expected_support = next((support for support in preflight_candidate["expectedSupports"]
				if support["expectedSupportIdentity"] == domain["expectedIdentity"]), None)
			realized_support = next((support for support in candidate["realizedSupports"]
				if support["identity"] == domain["realizedIdentity"]), None)
			if expected_support is None or realized_support is None:
				fail("C03 domain does not reference its expected and realized support evidence")
			for point in points:
				left = number(point["leftValue"])
				right = number(point["rightValue"])
				assert_close(point["signedDifference"], left - right, "C03 signed point difference")
				operands = point["orderedOperands"]
				expected_point = next((item for item in expected_support["orderedKeys"]
					if item["authoritativeKey"] == point["authoritativeKey"]), None)
				realized_point = next((item for item in realized_support["points"]
					if item["authoritativeKey"] == point["authoritativeKey"]), None)
				if expected_point is None or realized_point is None:
					fail("C03 point does not belong to its referenced support")
				expected_operands = [operand for configuration_index in (point["leftConfigurationIndex"], point["rightConfigurationIndex"])
					for operand in expected_point["orderedOperands"] if operand["configurationIndex"] == configuration_index]
				if len(operands) != len(expected_operands):
					fail("C03 operand inventory differs from its designated pair stencil")
				for actual_operand, expected_operand in zip(operands, expected_operands):
					if (actual_operand["configurationIndex"] != expected_operand["configurationIndex"]
							or actual_operand["resultSeriesLocalIndex"] != expected_operand["expectedResultSeriesLocalIndex"]
							or actual_operand["transformedOperandLocalIndex"] != expected_operand["transformedValueOperandLocalIndex"]
							or actual_operand["fittingRelativeCoordinate"] != expected_operand["fittingRelativeCoordinate"]
							or number(actual_operand["evaluationCoordinate"]) != float(decimal.Decimal(expected_operand["expectedNumericalEvaluationCoordinate"]))
							or actual_operand["availabilityCoordinate"] != expected_operand["expectedAvailabilityCoordinate"]
							or actual_operand["sourceMapping"] != expected_operand["sourceMapping"]):
						fail("C03 designated pair operand mapping or coordinate differs from expected stencil")
					support_operand = next((item for item in realized_point["operands"]
						if item["configurationIndex"] == expected_operand["configurationIndex"]
						and item["localIndex"] == expected_operand["transformedValueOperandLocalIndex"]), None)
					if support_operand is None or number(actual_operand["transformedOperandValue"]) != number(support_operand["value"]):
						fail("C03 designated pair numerical operand differs from realized support")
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


def reference_local_transformation_context_identity(evidence, preflight_candidate, execution_candidate, configuration_index, operand):
	preflight_cell = preflight_candidate["configurations"][configuration_index]
	if execution_candidate["origin"] != preflight_candidate["origin"]:
		fail("local transformation context candidate association differs")
	execution_cell = execution_candidate["configurations"][configuration_index]
	if execution_cell["transformation"] is None:
		fail("local transformation context references an unavailable configuration")
	transformation = execution_cell["transformation"]
	numeric = execution_cell["operations"][0]["numericContext"]
	metadata = transformation["metadata"]
	options = json.loads(metadata["effectiveOptions"])
	method = preflight_cell["configuration"]["transformation"]["method"]
	input_count = 1 if method == "Identity" else options["windowSize"]
	last_coordinate = operand["fittingRelativeCoordinate"]
	first_coordinate = last_coordinate - input_count + 1
	fitting = preflight_cell["fittingSupport"]
	warmup = preflight_cell["warmupSupport"]
	values_by_coordinate = {mapping["numericalCoordinate"]: decimal.Decimal(value)
		for value, mapping in zip(fitting["fittingValues"], fitting["fittingMappings"])}
	values_by_coordinate.update({mapping["numericalCoordinate"]: decimal.Decimal(value)
		for value, mapping in zip(warmup["values"], warmup["mappings"])})
	coordinates = list(range(first_coordinate, last_coordinate + 1))
	if any(coordinate not in values_by_coordinate for coordinate in coordinates):
		fail("local context input exceeds exact fitting/warm-up snapshots")
	dependency = evidence["execution"]["dependencyEvidence"]
	fields = [
		("transformationConfigurationIdentity", "System.String", preflight_cell["configuration"]["transformation"]["configurationIdentity"]),
		("effectiveOptions", "System.String", metadata["effectiveOptions"]),
		("numericalUnit", "System.String", transformation["transformedSignal"]["numericalUnit"]),
		("seed", "System.Nullable<System.Int32>", numeric["seed"]),
		("absoluteTolerance", "System.Double", number(numeric["absoluteTolerance"])),
		("relativeTolerance", "System.Double", number(numeric["relativeTolerance"])),
		("missingValuePolicy", "System.String", numeric["missingValuePolicy"]),
		("infiniteValuePolicy", "System.String", numeric["infiniteValuePolicy"]),
	]
	for key, declared_type in (
		("sourceCommit", "System.String"), ("sourceEvidenceProvenance", "System.String"),
		("buildTimeSourceWorkingTreeClean", "System.Boolean"), ("corePackageIdentity", "System.String"),
		("corePackageArchiveSha256", "System.String"), ("coreResolvedPackageSha256", "System.String"),
		("signalProcessingPackageIdentity", "System.String"), ("signalProcessingPackageArchiveSha256", "System.String"),
		("signalProcessingResolvedPackageSha256", "System.String"),
	):
		fields.append(("dependency." + key, declared_type, dependency[key]))
	for key in ("coreAssembly", "signalProcessingAssembly"):
		fields.extend((("dependency." + key + ".assemblyIdentity", "System.String", dependency[key]["assemblyIdentity"]),
			("dependency." + key + ".sha256", "System.String", dependency[key]["sha256"])))
	for key in ("runtimeDescription", "processArchitecture", "operatingSystemArchitecture"):
		fields.append(("dependency." + key, "System.String", dependency[key]))
	fields.append(("requiredInputCount", "System.Int32", input_count))
	for coordinate in coordinates:
		value = float(values_by_coordinate[coordinate])
		bits = struct.unpack("<q", struct.pack("<d", value))[0]
		fields.append((f"requiredInputValues[{coordinate}]", "System.Int64", bits))
	writer = cp2.CanonicalWriter("aetherion.a2.window-local-transformation-context.v1", maximum_fields=256, maximum_bytes=65_536)
	for path, declared_type, value in fields:
		writer.append_typed(path, declared_type, value)
	return writer.finish()


def verify_local_context_identities(evidence, preflight_candidate, execution_candidate, diagnostics=None):
	for comparison in execution_candidate["c03Comparisons"]:
		for domain in comparison["domains"]:
			for point in domain["points"]:
				for configuration_index, observed_identities in (
					(point["leftConfigurationIndex"], point["leftOutputContextIdentities"]),
					(point["rightConfigurationIndex"], point["rightOutputContextIdentities"]),
				):
					operands = [item for item in point["orderedOperands"] if item["configurationIndex"] == configuration_index]
					if len(operands) != len(observed_identities):
						fail("local context identity count differs from ordered C03 operands")
					for operand, observed in zip(operands, observed_identities):
						with _diagnostic_phase(diagnostics, "localContextIdentityVerification"):
							expected = reference_local_transformation_context_identity(
								evidence, preflight_candidate, execution_candidate, configuration_index, operand)
						if expected != observed:
							fail("local transformation-context identity differs from independent semantic reconstruction")
				left_contexts = point["leftOutputContextIdentities"]
				right_contexts = point["rightOutputContextIdentities"]
				context_match = ("Unestablished" if any(identity is None for identity in left_contexts + right_contexts)
					else "EstablishedTrue" if left_contexts == right_contexts else "EstablishedFalse")
				if point["localTransformationContextMatch"] != context_match:
					fail("C03 local-context match predicate differs from exact identity comparison")
				if point["authoritativeEndpointMatch"] != "EstablishedTrue" or point["completeOrderedStencilMatch"] != "EstablishedTrue":
					fail("C03 endpoint or ordered-stencil predicate is not established by exact support evidence")
				left_value = number(point["leftValue"])
				right_value = number(point["rightValue"])
				if context_match == "EstablishedTrue":
					agreement = "EstablishedTrue" if struct.pack("<d", left_value) == struct.pack("<d", right_value) else "EstablishedFalse"
				else:
					numeric = execution_candidate["configurations"][point["leftConfigurationIndex"]]["operations"][0]["numericContext"]
					tolerance = number(numeric["absoluteTolerance"]) + number(numeric["relativeTolerance"]) * max(abs(left_value), abs(right_value))
					agreement = "EstablishedTrue" if math.isfinite(abs(left_value - right_value)) and math.isfinite(tolerance) and abs(left_value - right_value) <= tolerance else "EstablishedFalse"
				if point["numericalAgreement"] != agreement:
					fail("C03 numerical agreement predicate differs from exact/tolerant reference rule")
				if point["unexpectedExactAgreementViolation"] != (context_match == "EstablishedTrue" and agreement != "EstablishedTrue"):
					fail("C03 unexpected exact-agreement predicate is inconsistent")


def accepted_population_definitions():
	definitions = []
	for window_index, window in enumerate(WINDOW_IDS):
		for transform_index, transform in enumerate(TRANSFORM_IDS):
			definitions.append((f"P-IND-{window}-{transform}", (window_index * 4 + transform_index,)))
	for window_index, window in enumerate(WINDOW_IDS):
		definitions.append((f"P-C01-{window}-FOURWAY", tuple(range(window_index * 4, window_index * 4 + 4))))
	for window_index, window in enumerate(WINDOW_IDS):
		for transform in TRANSFORM_IDS[1:]:
			transform_index = TRANSFORM_IDS.index(transform)
			definitions.append((f"P-C01-{window}-E01-{transform}", (window_index * 4, window_index * 4 + transform_index)))
	for prefix in ("C02", "C03"):
		for window_index in (0, 2, 3):
			window = WINDOW_IDS[window_index]
			for transform_index, transform in enumerate(TRANSFORM_IDS):
				definitions.append((f"P-{prefix}-{window}-W02-{transform}",
					(window_index * 4 + transform_index, 4 + transform_index)))
	definitions.append(("P-MATRIX16-REALIZED", tuple(range(16))))
	if len(definitions) != EXPECTED_POPULATION_KEYS or len({key for key, _ in definitions}) != EXPECTED_POPULATION_KEYS:
		fail("independent accepted population inventory definition is invalid")
	return definitions


def reference_realized_population_identity(population_identity, population_key, eligible, state):
	state_values = {"Ineligible": 0, "NotAttempted": 1, "Succeeded": 2, "Failed": 3}
	if state not in state_values:
		fail("population execution state is not a declared lifecycle value")
	fields = cp2.realized_population_fields({"realizedPopulation": {
		"expectedPopulationIdentity": population_identity,
		"populationKey": population_key,
		"expectedEligible": eligible,
		"membershipState": {"name": state, "numericValue": state_values[state]},
	}})
	return cp2.reference_trace_identity("aetherion.a2.window-sensitivity-realized-population.v1", fields)[0]


def verify_population_membership(evidence):
	preflight = evidence["preflight"]
	execution = evidence["execution"]
	if len(preflight["candidates"]) != len(execution["candidates"]):
		fail("population membership candidate inventories differ")
	specification_identity = preflight["specification"]["specificationIdentity"]
	definitions = accepted_population_definitions()
	result = {}
	for preflight_candidate, execution_candidate in zip(preflight["candidates"], execution["candidates"]):
		if preflight_candidate["origin"] != execution_candidate["origin"]:
			fail("population membership candidate schedule association differs")
		ordinal = preflight_candidate["origin"]["scheduleOrdinal"]
		if ordinal in result:
			fail("population membership candidate ordinal is duplicated")
		preflight_cells = preflight_candidate["configurations"]
		execution_cells = execution_candidate["configurations"]
		if len(preflight_cells) != 16 or len(execution_cells) != 16:
			fail("population membership requires the fixed sixteen-cell matrix")
		eligibility = []
		for index, (preflight_cell, execution_cell) in enumerate(zip(preflight_cells, execution_cells)):
			window_index, transform_index = divmod(index, 4)
			if (preflight_cell["configuration"]["windowIdentifier"] != WINDOW_IDS[window_index]
					or preflight_cell["configuration"]["experimentIdentifier"] != TRANSFORM_IDS[transform_index]
					or execution_cell["configurationIndex"] != index
					or execution_cell["windowIdentifier"] != WINDOW_IDS[window_index]
					or execution_cell["experimentIdentifier"] != TRANSFORM_IDS[transform_index]):
				fail("population membership configuration index differs from the accepted matrix")
			if execution_cell["status"] not in ("Succeeded", "Failed", "NotAttempted", "Unavailable", "NotAttemptedPreflightExcluded"):
				fail("population membership references an unsupported configuration lifecycle state")
			eligibility.append(preflight_cell["eligibilityStatus"] == "Eligible")
		preflight_populations = preflight_candidate["populations"]
		execution_populations = execution_candidate["populations"]
		keys = [key for key, _ in definitions]
		if ([item["populationKey"] for item in preflight_populations] != keys
				or [item["populationKey"] for item in execution_populations] != keys):
			fail("population key inventory, uniqueness, or canonical order differs from accepted protocol")
		candidate_result = {}
		for (key, required_indexes), preflight_population, execution_population in zip(
				definitions, preflight_populations, execution_populations):
			eligible = all(eligibility[index] for index in required_indexes)
			if preflight_population["eligible"] != eligible or execution_population["eligible"] != eligible:
				fail("population expected eligibility differs from required configuration membership")
			state = "Ineligible" if not eligible else (
				"Succeeded" if all(execution_cells[index]["status"] == "Succeeded" for index in required_indexes) else "Failed")
			population_identity = reference_population_identity(
				specification_identity, ordinal, preflight_candidate["origin"]["sessionDate"], key, eligible)
			if (preflight_population["populationIdentity"] != population_identity
					or execution_population["populationIdentity"] != population_identity):
				fail("expected population identity differs from independently derived membership")
			if execution_population["state"] != state or execution_population["realizedMember"] != (state == "Succeeded"):
				fail("population realized state or membership differs from required configuration outcomes")
			realized_identity = reference_realized_population_identity(population_identity, key, eligible, state)
			if execution_population["realizedPopulationIdentity"] != realized_identity:
				fail("realized population identity differs from independently derived membership")
			candidate_result[key] = {
				"eligible": eligible,
				"state": state,
				"realizedMember": state == "Succeeded",
				"populationIdentity": population_identity,
				"realizedPopulationIdentity": realized_identity,
				"requiredConfigurationIndexes": required_indexes,
			}
		result[ordinal] = candidate_result
	return result


def accepted_aggregate_inventory():
	rows = []
	for role_index in range(3):
		for configuration_index in range(16):
			window_index = configuration_index // 4
			population_key = (
				f"P-IND-{WINDOW_IDS[window_index]}-{TRANSFORM_IDS[configuration_index % 4]}" if role_index == 0
				else f"P-C01-{WINDOW_IDS[window_index]}-FOURWAY" if role_index == 1
				else "P-MATRIX16-REALIZED")
			for metric in SCALAR_METRIC_IDENTIFIERS:
				rows.append({
					"aggregateKey": f"cell.{role_index}.{configuration_index}.{metric}",
					"populationKey": population_key,
					"metricIdentifier": metric,
					"valueRole": "CellMetric",
					"family": "cell",
					"configurationIndex": configuration_index,
				})
	for window_index, window in enumerate(WINDOW_IDS):
		for transform_index in range(1, 4):
			comparison_index = window_index * 3 + transform_index - 1
			pair_population = f"P-C01-{window}-E01-{TRANSFORM_IDS[transform_index]}"
			for metric in C01_METRIC_IDENTIFIERS:
				for population_key in (f"P-C01-{window}-FOURWAY", pair_population):
					rows.append({
						"aggregateKey": f"c01.{comparison_index}.{population_key}.{metric}",
						"populationKey": population_key,
						"metricIdentifier": metric,
						"valueRole": "C01Metric",
						"family": "c01",
						"groupIndex": comparison_index,
						"comparisonPopulationKey": pair_population,
					})
	group_index = 0
	for window_index in (0, 2, 3):
		window = WINDOW_IDS[window_index]
		for transform_index, transform in enumerate(TRANSFORM_IDS):
			pair_population = f"P-C02-{window}-W02-{transform}"
			for population_key in (pair_population, "P-MATRIX16-REALIZED"):
				for metric in SCALAR_METRIC_IDENTIFIERS:
					for role in ("C02Reference", "C02Comparison", "C02SignedDifference"):
						rows.append({
							"aggregateKey": f"c02.{population_key}.{group_index}.{metric}.{role}",
							"populationKey": population_key,
							"metricIdentifier": metric,
							"valueRole": role,
							"family": "c02",
							"groupIndex": group_index,
							"comparisonPopulationKey": pair_population,
							"alternateWindow": window,
							"transformation": transform,
						})
			group_index += 1
	group_index = 0
	for window_index in (0, 2, 3):
		window = WINDOW_IDS[window_index]
		for transform_index, transform in enumerate(TRANSFORM_IDS):
			pair_population = f"P-C03-{window}-W02-{transform}"
			for population_key in (pair_population, "P-MATRIX16-REALIZED"):
				for domain in AGGREGATE_DOMAINS:
					rows.append({
						"aggregateKey": f"c03.{population_key}.{group_index}.{domain}",
						"populationKey": population_key,
						"metricIdentifier": C03_METRIC_IDENTIFIER,
						"valueRole": "C03MeanDifference",
						"family": "c03",
						"groupIndex": group_index,
						"comparisonPopulationKey": pair_population,
						"alternateWindow": window,
						"transformation": transform,
						"domain": domain,
					})
			group_index += 1
	if len(rows) != EXPECTED_AGGREGATES or len({row["aggregateKey"] for row in rows}) != EXPECTED_AGGREGATES:
		fail("independent accepted aggregate inventory definition is invalid")
	return rows


def verify_aggregate_inventory(aggregates, inventory):
	if len(aggregates) != EXPECTED_AGGREGATES:
		fail("aggregate inventory does not contain exactly 1,872 rows")
	keys = [aggregate["aggregateKey"] for aggregate in aggregates]
	if len(set(keys)) != EXPECTED_AGGREGATES:
		fail("aggregate key inventory contains duplicates")
	for index, (aggregate, expected) in enumerate(zip(aggregates, inventory)):
		if aggregate["aggregateKey"] != expected["aggregateKey"]:
			fail(f"aggregate key inventory or canonical order differs at row {index}")
		if aggregate["populationKey"] != expected["populationKey"]:
			fail(f"aggregate population association differs from accepted inventory at row {index}")
		if aggregate["metricIdentifier"] != expected["metricIdentifier"]:
			fail(f"aggregate metric identifier differs from accepted inventory at row {index}")
		if aggregate["valueRole"] != expected["valueRole"]:
			fail(f"aggregate value role differs from accepted inventory at row {index}")


def _metric_result(metric, state_field, value_field, reason_field):
	state_map = {
		"Available": "Available",
		"MathematicallyUndefined": "MathematicallyUndefined",
		"Unavailable": "Unavailable",
		"CalculationFailure": "CalculationFailure",
		"NumericalExecutionFailure": "CalculationFailure",
	}
	if metric is None:
		return "Unavailable", None, "metric_not_retained"
	state = state_map.get(metric.get(state_field))
	if state is None:
		fail("aggregate source metric has an unknown state")
	value = metric.get(value_field)
	reason = metric.get(reason_field)
	if state == "Available":
		if value is None:
			fail("aggregate source metric is Available without a value")
	else:
		if value is not None:
			fail("aggregate source metric has a value for a non-Available state")
		if state == "MathematicallyUndefined" and reason is None:
			reason = "undefined"
		elif state == "CalculationFailure" and reason is None:
			reason = "numerical_failure"
		elif state == "Unavailable" and reason is None:
			reason = "metric_unavailable"
	return state, value, reason


def _aggregate_source_value(candidate, descriptor):
	family = descriptor["family"]
	metric_identifier = descriptor["metricIdentifier"]
	if family == "cell":
		configuration_index = descriptor["configurationIndex"]
		cell = candidate["configurations"][configuration_index]
		if cell["status"] != "Succeeded":
			return "Unavailable", None, cell.get("failureCode") or "cell_not_successful"
		metric = metric_value(cell, metric_identifier)
		result = _metric_result(metric, "status", "value", "reasonCode")
		if metric is None:
			return result
		if result[1] is None and result[0] == "Unavailable" and metric.get("reasonCode") is None:
			return result[0], result[1], "metric_unavailable"
		return result
	if family == "c01":
		comparison = candidate["c01Comparisons"][descriptor["groupIndex"]]
		if comparison["populationKey"] != descriptor["comparisonPopulationKey"]:
			fail("aggregate C01 source comparison is associated with the wrong pair")
		matches = [item for item in comparison["metrics"] if item["identifier"] == metric_identifier]
		if len(matches) != 1:
			fail("aggregate C01 source metric is missing or duplicated")
		return _metric_result(matches[0], "state", "value", "reasonCode")
	if family == "c02":
		comparison = candidate["c02Comparisons"][descriptor["groupIndex"]]
		if (comparison["populationKey"] != descriptor["comparisonPopulationKey"]
				or comparison["alternateWindow"] != descriptor["alternateWindow"]
				or comparison["transformation"] != descriptor["transformation"]):
			fail("aggregate C02 source comparison group or role association differs")
		matches = [item for item in comparison["metrics"] if item["metricIdentifier"] == metric_identifier]
		if len(matches) != 1:
			fail("aggregate C02 source metric is missing or duplicated")
		metric = matches[0]
		fields = {
			"C02Reference": ("referenceState", "referenceValue", "referenceReason"),
			"C02Comparison": ("comparisonState", "comparisonValue", "comparisonReason"),
			"C02SignedDifference": ("differenceState", "signedDifference", "differenceReason"),
		}
		return _metric_result(metric, *fields[descriptor["valueRole"]])
	if family == "c03":
		is_primary = descriptor["populationKey"] == "P-MATRIX16-REALIZED"
		comparison_index = descriptor["groupIndex"] * 2 + int(is_primary)
		comparison = candidate["c03Comparisons"][comparison_index]
		if (comparison["populationKey"] != descriptor["populationKey"]
				or comparison["alternateWindow"] != descriptor["alternateWindow"]
				or comparison["transformation"] != descriptor["transformation"]
				or comparison["primary"] != is_primary):
			fail("aggregate C03 source comparison primary/supplementary association differs")
		domains = [item for item in comparison["domains"] if item["domain"] == descriptor["domain"]]
		if len(domains) != 1 or domains[0]["metric"]["identifier"] != metric_identifier:
			fail("aggregate C03 source domain or metric association differs")
		return _metric_result(domains[0]["metric"], "state", "value", "reasonCode")
	fail("aggregate source family is not part of the accepted inventory")


def verify_aggregate_operands(evidence, population_model, inventory):
	execution = evidence["execution"]
	aggregates = execution["aggregates"]
	candidate_count = len(execution["candidates"])
	if candidate_count < 1:
		fail("aggregate candidate inventory is empty")
	accumulators = [{
		"eligible": 0, "successful": 0, "failed": 0, "defined": 0, "undefined": 0,
		"unavailable": 0, "sum": Fraction(), "minimum": None, "maximum": None,
	} for _ in inventory]
	previous_ordinal = None
	for candidate_index, candidate in enumerate(execution["candidates"]):
		ordinal = candidate["origin"]["scheduleOrdinal"]
		if previous_ordinal is not None and ordinal <= previous_ordinal:
			fail("aggregate candidate inventory is not unique and canonically ordered")
		previous_ordinal = ordinal
		for aggregate_index, (aggregate, descriptor) in enumerate(zip(aggregates, inventory)):
			origin_values = aggregate["originValues"]
			if len(origin_values) != candidate_count:
				fail("aggregate candidate associations are missing or duplicated")
			origin_value = origin_values[candidate_index]
			if origin_value["candidateOrdinal"] != ordinal:
				fail("aggregate candidate associations are missing, duplicated, or out of order")
			population = population_model[ordinal][descriptor["populationKey"]]
			state, value, reason = _aggregate_source_value(candidate, descriptor)
			if not population["eligible"]:
				state, value, reason = "Unavailable", None, "population_ineligible"
			elif population["state"] != "Succeeded":
				state, value, reason = "Unavailable", None, "population_execution_failed"
			if origin_value["state"] != state or origin_value.get("reasonCode") != reason:
				fail(f"aggregate origin value state/reason differs from selected candidate-level evidence ({descriptor['aggregateKey']})")
			if state == "Available":
				if origin_value.get("value") is None or value is None:
					fail("aggregate Available origin lacks its selected scientific value")
				source_value = number(value)
				assert_close(origin_value["value"], source_value, "aggregate origin value provenance")
				accumulator = accumulators[aggregate_index]
				accumulator["defined"] += 1
				accumulator["sum"] += Fraction.from_float(source_value)
				accumulator["minimum"] = source_value if accumulator["minimum"] is None else min(accumulator["minimum"], source_value)
				accumulator["maximum"] = source_value if accumulator["maximum"] is None else max(accumulator["maximum"], source_value)
			elif origin_value.get("value") is not None or value is not None:
				fail("aggregate non-Available origin carries a numeric value")
			accumulator = accumulators[aggregate_index]
			if population["eligible"]:
				accumulator["eligible"] += 1
				if population["state"] == "Succeeded":
					accumulator["successful"] += 1
				elif population["state"] == "Failed":
					accumulator["failed"] += 1
			if state == "MathematicallyUndefined":
				accumulator["undefined"] += 1
			elif state in ("Unavailable", "CalculationFailure"):
				accumulator["unavailable"] += 1

	for aggregate, descriptor, accumulator in zip(aggregates, inventory, accumulators):
		defined_count = accumulator["defined"]
		eligible_count = accumulator["eligible"]
		counts = {
			"expectedOrigins": candidate_count,
			"eligibleOrigins": eligible_count,
			"attemptedOrigins": eligible_count,
			"successfulOrigins": accumulator["successful"],
			"failedOrigins": accumulator["failed"],
			"excludedOrigins": candidate_count - eligible_count,
			"notAttemptedOrigins": 0,
			"definedOrigins": defined_count,
			"undefinedOrigins": accumulator["undefined"],
			"unavailableOrigins": accumulator["unavailable"],
			"coverageNumerator": defined_count,
			"coverageDenominator": candidate_count,
		}
		if any(aggregate[field] != expected for field, expected in counts.items()):
			fail(f"aggregate denominators differ from independent population/source model ({descriptor['aggregateKey']})")
		coverage = defined_count / candidate_count
		assert_close(aggregate["coverage"], coverage, "aggregate coverage from verified source operands")
		if defined_count:
			if aggregate["summaryStatus"] != "Available" or aggregate["summaryFailureCode"] is not None:
				fail("aggregate summary status does not match defined verified origin values")
			assert_close(aggregate["mean"], accumulator["sum"] / defined_count, "aggregate mean from verified source operands")
			assert_close(aggregate["minimum"], accumulator["minimum"], "aggregate minimum from verified source operands")
			assert_close(aggregate["maximum"], accumulator["maximum"], "aggregate maximum from verified source operands")
		elif (aggregate["summaryStatus"] != "NoDefinedValues" or aggregate["summaryFailureCode"] is not None
				or any(aggregate.get(field) is not None for field in ("mean", "minimum", "maximum"))):
			fail("aggregate without defined verified operands has fabricated summary values")


def verify_population_and_aggregate_evidence(evidence, diagnostics=None):
	with _diagnostic_phase(diagnostics, "populationVerification"):
		population_model = verify_population_membership(evidence)
	with _diagnostic_phase(diagnostics, "aggregateVerification"):
		inventory = accepted_aggregate_inventory()
		verify_aggregate_inventory(evidence["execution"]["aggregates"], inventory)
		verify_aggregate_operands(evidence, population_model, inventory)
	return population_model


def nyse_holidays(first_year, last_year):
	def observed(year, month, day):
		value = datetime.date(year, month, day)
		if value.weekday() == calendar.SATURDAY:
			return value - datetime.timedelta(days=1)
		if value.weekday() == calendar.SUNDAY:
			return value + datetime.timedelta(days=1)
		return value
	def nth_weekday(year, month, weekday, ordinal):
		first = datetime.date(year, month, 1)
		return first + datetime.timedelta(days=(weekday - first.weekday()) % 7 + 7 * (ordinal - 1))
	def last_weekday(year, month, weekday):
		last = datetime.date(year, month, calendar.monthrange(year, month)[1])
		return last - datetime.timedelta(days=(last.weekday() - weekday) % 7)
	def easter_sunday(year):
		a = year % 19
		b, c = divmod(year, 100)
		d, e = divmod(b, 4)
		f = (b + 8) // 25
		g = (b - f + 1) // 3
		h = (19 * a + b - d - g + 15) % 30
		i, k = divmod(c, 4)
		l = (32 + 2 * e + 2 * i - h - k) % 7
		m = (a + 11 * h + 22 * l) // 451
		month = (h + l - 7 * m + 114) // 31
		day = (h + l - 7 * m + 114) % 31 + 1
		return datetime.date(year, month, day)
	holidays = set()
	for year in range(first_year - 1, last_year + 2):
		holidays.add(observed(year, 1, 1))
		holidays.add(nth_weekday(year, 1, calendar.MONDAY, 3))
		holidays.add(nth_weekday(year, 2, calendar.MONDAY, 3))
		holidays.add(easter_sunday(year) - datetime.timedelta(days=2))
		holidays.add(last_weekday(year, 5, calendar.MONDAY))
		if year >= 2022:
			holidays.add(observed(year, 6, 19))
		holidays.add(observed(year, 7, 4))
		holidays.add(nth_weekday(year, 9, calendar.MONDAY, 1))
		holidays.add(nth_weekday(year, 11, calendar.THURSDAY, 4))
		holidays.add(observed(year, 12, 25))
	return holidays


def verify_source_schedule_and_preparation(evidence, source_rows):
	source = evidence["source"]
	scheduled_sessions = source["scheduledSessions"]
	if not scheduled_sessions:
		fail("authoritative scheduled-session evidence is empty")
	first_date = datetime.date.fromisoformat(scheduled_sessions[0]["sessionDate"])
	last_date = datetime.date.fromisoformat(scheduled_sessions[-1]["sessionDate"])
	holidays = nyse_holidays(first_date.year, last_date.year)
	closures = {datetime.date.fromisoformat(value) for value in source["exceptionalClosures"]}
	expected_sessions = []
	current = first_date
	while current <= last_date:
		if current.weekday() < 5 and current not in holidays and current not in closures:
			expected_sessions.append(current.isoformat())
		current += datetime.timedelta(days=1)
	if [item["sessionDate"] for item in scheduled_sessions] != expected_sessions:
		fail("scheduled sessions differ from independent NYSE calendar reconstruction")
	if [item["ordinal"] for item in scheduled_sessions] != list(range(len(scheduled_sessions))):
		fail("scheduled-session ordinals are not unique and contiguous")
	date_to_ordinal = {item["sessionDate"]: item["ordinal"] for item in scheduled_sessions}
	schedule = evidence["specificationRequest"]["originSchedule"]
	if schedule["startDateInclusive"] not in date_to_ordinal or schedule["endDateInclusive"] not in date_to_ordinal:
		fail("declared origin schedule endpoints are not authoritative sessions")
	start = date_to_ordinal[schedule["startDateInclusive"]]
	end = date_to_ordinal[schedule["endDateInclusive"]]
	stride = schedule["scheduledSessionStride"]
	if stride < 1 or end < start:
		fail("declared origin schedule bounds or stride are invalid")
	session_indexes = list(range(start, end + 1, stride))
	if schedule["includeTerminalScheduledOrigin"] and session_indexes[-1] != end:
		session_indexes.append(end)
	if session_indexes != evidence["fixture"]["scheduledOrdinals"]:
		fail("declared fixture origins differ from independent schedule selection")
	expected_candidates = [(ordinal, scheduled_sessions[session_index]["sessionDate"])
		for ordinal, session_index in enumerate(session_indexes)]
	observed_candidates = [(candidate["origin"]["scheduleOrdinal"], candidate["origin"]["sessionDate"])
		for candidate in evidence["preflight"]["candidates"]]
	if observed_candidates != expected_candidates:
		fail("authoritative candidate schedule differs from independent stride reconstruction")
	request = evidence["specificationRequest"]
	for candidate in evidence["preflight"]["candidates"]:
		origin_date = datetime.date.fromisoformat(candidate["origin"]["sessionDate"])
		cutoff = datetime.datetime.fromisoformat(candidate["informationCutoffUtc"].replace("Z", "+00:00")).astimezone(datetime.timezone.utc)
		available_rows = []
		for row in source["observations"]:
			row_date = datetime.date.fromisoformat(row["sessionDate"])
			if row_date > origin_date:
				continue
			available_at = row["availableAtUtc"]
			if available_at is not None and datetime.datetime.fromisoformat(available_at.replace("Z", "+00:00")).astimezone(datetime.timezone.utc) > cutoff:
				continue
			available_rows.append(row)
		for cell in candidate["configurations"]:
			configuration = cell["configuration"]
			window = configuration["window"]
			transformation = configuration["transformation"]
			window_size = transformation["windowSize"] or 1
			required_warmup = window_size - 1 if window["policy"] == "RollingObservationCount" and transformation["method"] != "Identity" else 0
			if window["policy"] == "RollingObservationCount":
				fitting_count = window["fittingCount"]
				fitting_rows = available_rows[-fitting_count:] if len(available_rows) >= fitting_count else []
				prior_rows = available_rows[:-fitting_count] if fitting_rows else []
				eligible = bool(fitting_rows) and len(prior_rows) >= required_warmup
				warmup_rows = prior_rows[-required_warmup:] if eligible and required_warmup else []
				omitted_prefix = 0
			else:
				eligible = len(available_rows) >= 256
				fitting_rows = available_rows if eligible else []
				warmup_rows = []
				omitted_prefix = window_size - 1 if transformation["method"] != "Identity" else 0
			if (cell["eligibilityStatus"] == "Eligible") != eligible:
				fail("configuration eligibility differs from independent source admission/fitting rules")
			if not eligible:
				if cell["fittingSupport"] is not None or cell["warmupSupport"] is not None:
					fail("ineligible configuration retained fitting or warm-up support")
				continue
			support = cell["fittingSupport"]
			warmup = cell["warmupSupport"]
			if not support or not warmup:
				fail("eligible configuration omitted fitting or warm-up support")
			if len(support["fittingValues"]) != len(fitting_rows) or cell["admittedFittingObservationCount"] != len(fitting_rows):
				fail("admitted fitting support count differs from independent source selection")
			for index, (value, mapping, row) in enumerate(zip(support["fittingValues"], support["fittingMappings"], fitting_rows)):
				if (decimal.Decimal(value) != decimal.Decimal(row["adjustedClose"])
						or mapping["numericalCoordinate"] != index
						or mapping["sourceRowNumber"] != row["sourceRowNumber"]
						or mapping["sessionDate"] != row["sessionDate"]
						or mapping["availableAtUtc"] != row["availableAtUtc"]
						or mapping["providerRevisionIdentifier"] != row["providerRevisionId"]
						or mapping["availabilityEvidence"] != "AvailableByCutoff"):
					fail("fitting snapshot value or source mapping differs from independent admission")
			if len(warmup["values"]) != len(warmup_rows):
				fail("warm-up support count differs from independently required history")
			for index, (value, mapping, row) in enumerate(zip(warmup["values"], warmup["mappings"], warmup_rows)):
				if (decimal.Decimal(value) != decimal.Decimal(row["adjustedClose"])
						or mapping["numericalCoordinate"] != index - len(warmup_rows)
						or mapping["sourceRowNumber"] != row["sourceRowNumber"]
						or mapping["sessionDate"] != row["sessionDate"]
						or mapping["availableAtUtc"] != row["availableAtUtc"]
						or mapping["providerRevisionIdentifier"] != row["providerRevisionId"]
						or mapping["availabilityEvidence"] != "AvailableByCutoff"):
					fail("warm-up value or source mapping differs from independent admission")
			if cell["expectedOutputLength"] != len(fitting_rows) - omitted_prefix or cell["expectedOmittedPrefix"] != omitted_prefix:
				fail("expected transformed output length/prefix differs from independent window rules")


def verify_fitting_and_warmup_identities(evidence):
	for candidate in evidence["preflight"]["candidates"]:
		for cell in candidate["configurations"]:
			if cell["eligibilityStatus"] != "Eligible":
				continue
			fitting_identity = reference_fitting_support_identity(cell)
			if fitting_identity != cell["fittingSupport"]["fittingSupportIdentity"]:
				fail("fitting-support identity differs from independent semantic reconstruction")
			if cell["warmupSupport"]["fittingSupportIdentity"] != fitting_identity:
				fail("warm-up fitting-support identity reference is not independently reconstructed")
			warmup_identity = reference_warmup_support_identity(fitting_identity, cell["warmupSupport"])
			if warmup_identity != cell["warmupSupport"]["warmupSupportIdentity"]:
				fail("warm-up support identity differs from independent semantic reconstruction")


def verify_fixture(evidence, diagnostics=None):
	if diagnostics is not None:
		diagnostics.set_phase("semanticVerification")
	if evidence.get("schema") != "aetherion.a2.window-sensitivity-semantic-evidence.v1" or evidence.get("schemaVersion") != 1:
		fail("unsupported evidence schema")
	preflight = evidence["preflight"]
	execution = evidence["execution"]
	failure_fixture = evidence["fixture"]["id"] in ("F04", "F04-late")
	expected_lifecycle = "CompletedWithFailures" if failure_fixture else "Completed"
	if preflight["status"] != "Completed" or execution["status"] != expected_lifecycle:
		fail("fixture lifecycle differs from its declared success/failure mode")
	with _diagnostic_phase(diagnostics, "identityVerification"):
		if reference_specification_identity(evidence) != preflight["specification"]["specificationIdentity"]:
			fail("specification identity differs from independent semantic reconstruction")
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
	if len(preflight["candidates"]) != len(execution["candidates"]):
		fail("preflight/execution candidate count mismatch")
	source_rows = {row["sourceRowNumber"]: row for row in evidence["source"]["observations"]}
	if len(source_rows) != evidence["source"]["observationCount"]:
		fail("source row identifiers are missing or duplicated")
	for index, row in enumerate(evidence["source"]["observations"], start=2):
		if row["sourceRowNumber"] != index:
			fail("source row ordinal differs from imported file order")
	with _diagnostic_phase(diagnostics, "semanticVerification"):
		verify_source_schedule_and_preparation(evidence, source_rows)
	with _diagnostic_phase(diagnostics, "identityVerification"):
		verify_fitting_and_warmup_identities(evidence)
	verify_population_and_aggregate_evidence(evidence, diagnostics)
	with _diagnostic_phase(diagnostics, "identityVerification"):
		if reference_execution_policy_identity(evidence) != execution["executionPolicyIdentity"]:
			fail("execution-policy identity differs from independent semantic reconstruction")
		independent_preflight_identity = reference_preflight_identity(evidence)
		if (independent_preflight_identity != preflight["preflightIdentity"]
				or independent_preflight_identity != execution["preflightIdentity"]):
			fail("preflight identity differs from independent complete semantic reconstruction")
		independent_numerical_result_identity = reference_numerical_result_identity(evidence)
		if independent_numerical_result_identity != execution["numericalResultIdentity"]:
			fail("numerical-result identity differs from independent typed binary reconstruction")
		verify_result_content_trace_prefix(evidence)
		if reference_result_content_identity(evidence) != execution["resultContentIdentity"]:
			fail("result-content identity differs from independent typed binary reconstruction")
		verify_numerical_trace_prefix(evidence)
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
	if diagnostics is not None:
		diagnostics.set_phase("semanticVerification")
	for expected, actual in zip(preflight["candidates"], execution["candidates"]):
		if expected["origin"] != actual["origin"]:
			fail("candidate schedule/order mismatch")
		ordinal = expected["origin"]["scheduleOrdinal"]
		seen_origins.append(ordinal)
		verify_mappings(expected, actual["informationCutoffUtc"])
		verify_mappings(actual, actual["informationCutoffUtc"])
		generated_expected_supports = verify_expected_support_membership(expected)
		if len(expected["configurations"]) != 16 or len(actual["configurations"]) != 16:
			fail("configuration inventory is not sixteen records")
		if [(cell["configuration"]["windowIdentifier"], cell["configuration"]["experimentIdentifier"]) for cell in expected["configurations"]] != [(window, transform) for window in WINDOW_IDS for transform in TRANSFORM_IDS]:
			fail("configuration order or inventory differs")
		failed_configuration_indexes = set()
		for preflight_cell, cell in zip(expected["configurations"], actual["configurations"]):
			if preflight_cell["configuration"]["windowIdentifier"] != cell["windowIdentifier"] or preflight_cell["configuration"]["experimentIdentifier"] != cell["experimentIdentifier"]:
				fail("execution configuration does not match preflight")
			if preflight_cell["eligibilityStatus"] == "Eligible":
				if cell["status"] == "Succeeded":
					verify_cell(cell)
					verify_transformation(preflight_cell, cell)
				elif cell["status"] == "Failed" and failure_fixture:
					failed_configuration_indexes.add(cell["configurationIndex"])
					if not cell["failureCode"] or cell["transformation"] is not None or any(operation is not None for operation in cell["operations"]):
						fail("failed configuration retains success-shaped numerical evidence")
				else:
					fail("eligible configuration has an unsupported execution state")
			elif cell["status"] not in ("Unavailable", "NotAttempted", "NotAttemptedPreflightExcluded", "Failed"):
				fail("ineligible configuration has impossible execution state")
		if failure_fixture:
			if len(failed_configuration_indexes) != 1:
				fail("failure fixture must contain exactly one failed eligible configuration")
			failed_index = next(iter(failed_configuration_indexes))
			failed_operations = [operation for operation in execution["numericalOperations"]
				if operation["candidateOrdinal"] == ordinal and operation["configurationIndex"] == failed_index]
			if evidence["fixture"]["id"] == "F04":
				expected_operation_states = ["AttemptedFailed", "NotAttempted", "NotAttempted", "NotAttempted", "NotAttempted"]
				failure_code = "controlled_recoverable_transformation_failure"
			else:
				expected_operation_states = ["AttemptedSucceeded", "AttemptedSucceeded", "AttemptedFailed", "NotAttempted", "NotAttempted"]
				failure_code = "cf1_controlled_recoverable_descriptive_failure"
			if [operation["status"] for operation in failed_operations] != expected_operation_states:
				fail("failure fixture operation history does not preserve successful, failed and not-attempted stages")
			if any(not operation["adapterInvoked"] for operation in failed_operations[:expected_operation_states.index("AttemptedFailed") + 1]):
				fail("failure fixture lacks adapter invocation evidence for attempted operations")
			failed_cell = actual["configurations"][failed_index]
			if (failure_code not in (failed_cell["failureCode"] or "")
					and not any(failure_code in code for code in failed_cell["diagnosticCodes"])):
				fail("failure fixture diagnostic is missing")
			for expected_support, realized_support in zip(expected["expectedSupports"], actual["realizedSupports"]):
				if failed_index in expected_support["configurationIndexes"]:
					if (realized_support["state"] != "UnavailableDueToConfigurationFailure"
							or realized_support["unavailableReasonCode"] != "required_configuration_execution_failed"
							or realized_support["points"]):
						fail("F04 failed configuration contributed to realized support")
				if any(operand["configurationIndex"] == failed_index
						for point in realized_support["points"] for operand in point["operands"]):
					fail("F04 failed configuration operand appears in realized support")
			failed_population_keys = {population["populationKey"] for population in actual["populations"] if population["state"] == "Failed"}
			for comparison in actual["c01Comparisons"]:
				if comparison["populationKey"] in failed_population_keys and any(metric["state"] != "Unavailable" for metric in comparison["metrics"]):
					fail("F04 failed population produced an available C01 comparison")
			for comparison in actual["c02Comparisons"]:
				if comparison["populationKey"] in failed_population_keys and any(
					metric["comparisonState"] != "Unavailable" or metric["differenceState"] != "Unavailable"
					for metric in comparison["metrics"]):
					fail("F04 failed population produced an available C02 comparison operand")
			for comparison in actual["c03Comparisons"]:
				if comparison["populationKey"] in failed_population_keys and any(
					domain["metric"]["state"] != "Unavailable" or domain["points"]
					for domain in comparison["domains"]):
					fail("F04 failed population produced an available C03 comparison")
		if len(expected["expectedSupports"]) != 88 or len(actual["realizedSupports"]) != 88:
			fail("comparison support inventory is not complete")
		for generated_support, expected_support, realized_support in zip(
				generated_expected_supports, expected["expectedSupports"], actual["realizedSupports"]):
			reconstructed_expected_support = reference_expected_support_identity(generated_support)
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
		verify_comparisons(actual, expected)
		verify_local_context_identities(evidence, expected, actual, diagnostics)
	for previous, current in zip(seen_origins, seen_origins[1:]):
		if current <= previous:
			fail("candidate origins are not strictly ordered")
	return len(seen_origins), sum(cell["status"] == "Succeeded" for candidate in execution["candidates"] for cell in candidate["configurations"])


def binary64_evidence_value(value):
	encoded = struct.pack("<d", float(value))
	bits = struct.unpack("<Q", encoded)[0]
	return {"value": repr(float(value)), "bits": f"{bits:016X}"}


def refresh_execution_identities(evidence):
	execution = evidence["execution"]
	execution["numericalResultIdentity"] = reference_numerical_result_identity(evidence)
	execution["resultContentIdentity"] = reference_result_content_identity(evidence)


def refresh_preflight_and_execution_identities(evidence):
	preflight = evidence["preflight"]
	execution = evidence["execution"]
	preflight_identity = reference_preflight_identity(evidence)
	preflight["preflightIdentity"] = preflight_identity
	execution["preflightIdentity"] = preflight_identity
	execution["executionPolicyIdentity"] = reference_execution_policy_identity(evidence)
	refresh_execution_identities(evidence)


def refresh_aggregate_summary(aggregate):
	values = [number(item["value"]) for item in aggregate["originValues"] if item["state"] == "Available"]
	if not values:
		return
	aggregate["mean"] = binary64_evidence_value(exact_mean(values))
	aggregate["minimum"] = binary64_evidence_value(min(values))
	aggregate["maximum"] = binary64_evidence_value(max(values))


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
	results = [
		changed("corrupted specification identity input", lambda e: e["preflight"]["specification"]["numericSettings"].__setitem__("absoluteTolerance", {"value": "0.0000000002", "bits": "3DEB7CDFD9D7BDBB"})),
		changed("incorrect fitting-support digest", lambda e: e["preflight"]["candidates"][0]["configurations"][0]["fittingSupport"].__setitem__("fittingSupportIdentity", "aetherion.a2.window-fitting-support.v1:" + "0" * 64)),
		changed("incorrect warm-up-support digest", lambda e: e["preflight"]["candidates"][0]["configurations"][1]["warmupSupport"].__setitem__("warmupSupportIdentity", "aetherion.a2.window-warmup-support.v1:" + "0" * 64)),
		changed("incorrect nested identity reference", lambda e: e["preflight"]["candidates"][0]["configurations"][1]["warmupSupport"].__setitem__("fittingSupportIdentity", "aetherion.a2.window-fitting-support.v1:" + "0" * 64)),
		changed("incorrect preflight digest", lambda e: e["preflight"].__setitem__("preflightIdentity", "aetherion.a2.window-sensitivity-preflight.v1:" + "0" * 64)),
		changed("incorrect numerical-result digest", lambda e: e["execution"].__setitem__("numericalResultIdentity", "aetherion.a2.window-sensitivity-numerical-result.v1:" + "0" * 64)),
		changed("incorrect result-content digest", lambda e: e["execution"].__setitem__("resultContentIdentity", "aetherion.a2.window-sensitivity-result-content.v1:" + "0" * 64)),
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
		changed("incorrect local transformation-context identity", lambda e: e["execution"]["candidates"][0]["c03Comparisons"][0]["domains"][0]["points"][0]["leftOutputContextIdentities"].__setitem__(0, "corrupt")),
		changed("incorrect context-match predicate", lambda e: e["execution"]["candidates"][0]["c03Comparisons"][0]["domains"][0]["points"][0].__setitem__("localTransformationContextMatch", "EstablishedFalse")),
		changed("incorrect C03 primary operand membership", lambda e: next(comparison for comparison in e["execution"]["candidates"][0]["c03Comparisons"] if comparison["primary"])["domains"][0]["points"][0]["orderedOperands"][0].__setitem__("configurationIndex", 99)),
		changed("nonfinite numerical value", lambda e: e["execution"]["candidates"][0]["configurations"][0]["transformation"]["transformedSignal"]["values"].__setitem__(0, {"value": "NaN", "bits": "7FF8000000000000"})),
		changed("invalid canonical type", lambda e: e["execution"]["candidates"][0]["configurations"][0]["transformation"]["transformedSignal"]["values"].__setitem__(0, "not-a-binary64")),
	]
	def fabricated_support_membership():
		fabricated = copy.deepcopy(evidence)
		candidate = fabricated["preflight"]["candidates"][0]
		support = candidate["expectedSupports"][0]
		operand = support["orderedKeys"][0]["orderedOperands"][0]
		operand["sourceMapping"]["sourceRowNumber"] += 1
		support["expectedSupportIdentity"] = reference_expected_support_identity(support)
		fabricated["execution"]["candidates"][0]["realizedSupports"][0]["expectedSupportIdentity"] = support["expectedSupportIdentity"]
		try:
			verify_expected_support_membership(candidate)
		except EvidenceError:
			return "hash-consistent fabricated expected-support membership"
		raise AssertionError("independently generated support accepted hash-consistent fabricated membership")
	results.append(fabricated_support_membership())
	def semantic_changed(label, mutate, expected_reason):
		copy_evidence = copy.deepcopy(evidence)
		mutate(copy_evidence)
		try:
			verify_population_and_aggregate_evidence(copy_evidence)
		except (EvidenceError, KeyError, IndexError, TypeError) as error:
			if expected_reason not in str(error):
				raise AssertionError(f"{label} rejected for an unexpected reason: {error}") from error
			return f"{label} (semantic rejection: {expected_reason})"
		raise AssertionError("semantic corruption was accepted: " + label)

	def set_wrong_aggregate_value(copy_evidence, aggregate, wrong_value):
		origin_value = aggregate["originValues"][0]
		origin_value["value"] = binary64_evidence_value(wrong_value)
		refresh_aggregate_summary(aggregate)
		refresh_execution_identities(copy_evidence)

	def wrong_configuration_operand(copy_evidence):
		aggregate = next(item for item in copy_evidence["execution"]["aggregates"]
			if item["aggregateKey"] == "cell.0.0." + SCALAR_METRIC_IDENTIFIERS[3])
		candidate = copy_evidence["execution"]["candidates"][0]
		wrong = metric_value(candidate["configurations"][1], aggregate["metricIdentifier"])
		if wrong is None or wrong.get("status") != "Available" or number(wrong["value"]) == number(aggregate["originValues"][0]["value"]):
			fail("wrong-configuration corruption could not select a distinct available operand")
		set_wrong_aggregate_value(copy_evidence, aggregate, number(wrong["value"]))

	def wrong_comparison_role(copy_evidence):
		inventory = accepted_aggregate_inventory()
		by_key = {item["aggregateKey"]: item for item in inventory}
		aggregate = next(item for item in copy_evidence["execution"]["aggregates"]
			if by_key[item["aggregateKey"]]["family"] == "c02"
			and by_key[item["aggregateKey"]]["valueRole"] == "C02Reference"
			and item["originValues"][0]["state"] == "Available")
		candidate = copy_evidence["execution"]["candidates"][0]
		wrong_descriptor = dict(by_key[aggregate["aggregateKey"]])
		wrong_descriptor["valueRole"] = "C02Comparison"
		state, wrong_value, _ = _aggregate_source_value(candidate, wrong_descriptor)
		if state != "Available" or number(wrong_value) == number(aggregate["originValues"][0]["value"]):
			fail("wrong-comparison-role corruption could not select a distinct available operand")
		set_wrong_aggregate_value(copy_evidence, aggregate, number(wrong_value))

	def duplicate_aggregate_replacing_missing(copy_evidence):
		aggregates = copy_evidence["execution"]["aggregates"]
		aggregates[0] = copy.deepcopy(aggregates[1])
		refresh_execution_identities(copy_evidence)

	def incorrect_population_eligibility(copy_evidence):
		preflight = copy_evidence["preflight"]
		execution = copy_evidence["execution"]
		preflight_population = preflight["candidates"][0]["populations"][0]
		execution_population = execution["candidates"][0]["populations"][0]
		preflight_population["eligible"] = False
		execution_population["eligible"] = False
		population_identity = reference_population_identity(
			preflight["specification"]["specificationIdentity"],
			preflight["candidates"][0]["origin"]["scheduleOrdinal"],
			preflight["candidates"][0]["origin"]["sessionDate"],
			preflight_population["populationKey"], False)
		preflight_population["populationIdentity"] = population_identity
		execution_population["populationIdentity"] = population_identity
		execution_population["state"] = "Ineligible"
		execution_population["realizedMember"] = False
		execution_population["realizedPopulationIdentity"] = reference_realized_population_identity(
			population_identity, execution_population["populationKey"], False, "Ineligible")
		refresh_preflight_and_execution_identities(copy_evidence)

	def incorrect_realized_population_membership(copy_evidence):
		population = copy_evidence["execution"]["candidates"][0]["populations"][0]
		population["state"] = "Failed"
		population["realizedMember"] = False
		population["realizedPopulationIdentity"] = reference_realized_population_identity(
			population["populationIdentity"], population["populationKey"], population["eligible"], "Failed")
		refresh_execution_identities(copy_evidence)

	def incorrect_aggregate_population_association(copy_evidence):
		copy_evidence["execution"]["aggregates"][0]["populationKey"] = "P-IND-W01-E02"
		refresh_execution_identities(copy_evidence)

	results.extend([
		semantic_changed("incorrect aggregate origin value with consistent statistics", lambda e: set_wrong_aggregate_value(
			e, e["execution"]["aggregates"][0], 999.0), "aggregate origin value provenance differs"),
		semantic_changed("aggregate operand from wrong configuration", wrong_configuration_operand,
			"aggregate origin value provenance differs"),
		semantic_changed("aggregate operand from wrong C02 comparison role", wrong_comparison_role,
			"aggregate origin value provenance differs"),
		semantic_changed("duplicate aggregate replacing missing key at count 1,872", duplicate_aggregate_replacing_missing,
			"aggregate key inventory contains duplicates"),
		semantic_changed("incorrect population eligibility", incorrect_population_eligibility,
			"population expected eligibility differs from required configuration membership"),
		semantic_changed("incorrect realized population membership", incorrect_realized_population_membership,
			"population realized state or membership differs from required configuration outcomes"),
		semantic_changed("incorrect aggregate population association", incorrect_aggregate_population_association,
			"aggregate population association differs from accepted inventory"),
	])
	return results


def failure_mutations(evidence):
	if evidence["fixture"]["id"] not in ("F04", "F04-late"):
		fail("failure mutations require an F04 failure fixture")
	def changed(label, mutate):
		copy_evidence = copy.deepcopy(evidence)
		mutate(copy_evidence)
		try:
			verify_fixture(copy_evidence)
		except (EvidenceError, KeyError, IndexError, TypeError):
			return label
		raise AssertionError("corruption was accepted: " + label)
	if evidence["fixture"]["id"] == "F04-late":
		missing_partial = lambda e: e["execution"]["numericalOperations"].__delitem__(next(
			index for index, operation in enumerate(e["execution"]["numericalOperations"])
			if operation["status"] == "AttemptedSucceeded"))
		missing_partial_label = "missing successful partial operation evidence"
	else:
		missing_partial = lambda e: e["execution"]["numericalOperations"].__delitem__(next(
			index for index, operation in enumerate(e["execution"]["numericalOperations"])
			if operation["status"] == "AttemptedFailed"))
		missing_partial_label = "missing failed operation evidence"
	return [
		changed(missing_partial_label, missing_partial),
		changed("failed configuration included in aggregate", lambda e: next(
			aggregate for aggregate in e["execution"]["aggregates"] if aggregate["failedOrigins"] > 0
		)["originValues"][0].update({"state": "Available", "value": {"value": "1", "bits": "3FF0000000000000"}})),
	]


def main():
	if len(sys.argv) < 2 or len(sys.argv) > 4:
		raise SystemExit("usage: python a2_1_2_2a_3_0_populated_reference.py <evidence.json.gz> [--self-check | --write-fitting-canonical <path> | --compare-fitting-canonical <production-path>]")
	verify_canonicalization_contract()
	path = Path(sys.argv[1])
	evidence = read_evidence(path)
	origins, cells = verify_fixture(evidence)
	print(f"{evidence['fixture']['id']}: origins={origins}; successfulCells={cells}; aggregates={len(evidence['execution']['aggregates'])}; numerical/structural verification passed")
	if len(sys.argv) >= 3:
		if sys.argv[2] == "--write-fitting-canonical":
			if len(sys.argv) != 4 or evidence["fixture"]["id"] != "F02":
				raise SystemExit("--write-fitting-canonical requires F02 evidence and an output path")
			cell = evidence["preflight"]["candidates"][0]["configurations"][0]
			payload = reference_fitting_support_canonical_payload(cell).encode("utf-8", errors="strict")
			if len(payload) > 65_536:
				fail("independent fitting-support diagnostic exceeded 65,536 bytes")
			Path(sys.argv[3]).write_bytes(payload)
			print(f"independent F02 W01 fitting-support canonical bytes={len(payload)}; diagnostic written")
			return 0
		if sys.argv[2] == "--compare-fitting-canonical":
			if len(sys.argv) != 4 or evidence["fixture"]["id"] != "F02":
				raise SystemExit("--compare-fitting-canonical requires F02 evidence and a production diagnostic path")
			cell = evidence["preflight"]["candidates"][0]["configurations"][0]
			offset, production, reference = compare_fitting_support_canonical_payload(cell, sys.argv[3])
			production_hash = hashlib.sha256(production).hexdigest()
			reference_hash = hashlib.sha256(reference).hexdigest()
			if offset is None:
				print(f"productionBytes={len(production)} referenceBytes={len(reference)} byteComparison=exact fieldInventory=valid")
			else:
				print(f"productionBytes={len(production)} referenceBytes={len(reference)} firstDivergentByte={offset} field=metadata.fittingStart/metadata-object-terminator")
			print(f"productionSHA256={production_hash} referenceSHA256={reference_hash}")
			if offset is None:
				print("corrected production canonical payload matches the independent semantic payload byte-for-byte")
			else:
				print("historical root cause: production omitted the closing brace for metadata before the fitting array; inserting that single delimiter makes every byte match")
			return 0
		if len(sys.argv) != 3:
			raise SystemExit("unknown option")
		if sys.argv[2] != "--self-check":
			raise SystemExit("unknown option")
		if evidence["fixture"]["id"] in ("F04", "F04-late"):
			failure_results = failure_mutations(evidence)
			print(f"failure-evidence mutations rejected={len(failure_results)}: " + ", ".join(failure_results))
		else:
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