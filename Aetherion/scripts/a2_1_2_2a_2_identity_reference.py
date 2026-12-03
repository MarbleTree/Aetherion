import datetime
import copy
import hashlib
import json
import math
import struct
import sys
from pathlib import Path


EMPTY_RESULT_CONTENT_VECTOR = (
	"aetherion.a2.window-sensitivity-result-content.v1:"
	"c6c06f2400faf5b4e6c8ca0b9bfd37c642be57be79cd6c7bdfd499ac1006db10"
)
POPULATED_RESULT_CONTENT_VECTOR = (
	"aetherion.a2.window-sensitivity-result-content.v1:"
	"c5f06d20353b2e490836229c95a502132f67a04bda09027fb57c743aa5526d2d"
)
EMPTY_NUMERICAL_RESULT_VECTOR = (
	"aetherion.a2.window-sensitivity-numerical-result.v1:"
	"9a2d9ca09b64fadc78a66a2ba4e7a2fad47b053ae744d3e8aa5b188565b7b741"
)
REPORTED_EXECUTION_POLICY_VECTOR = (
	"aetherion.a2.window-sensitivity-execution-policy.v1:"
	"db382426256590217d7cd3a2ebd810fc94f3097523906bbcc1535b2fc454ea83"
)
CORRECTED_EXECUTION_POLICY_VECTOR = (
	"aetherion.a2.window-sensitivity-execution-policy.v1:"
	"8b9598f0c551ef09671c2ae32b2e332fae9c1919681ce21faf0e5f1e1643d5f3"
)
REALIZED_POPULATION_VECTOR = "aetherion.a2.window-sensitivity-realized-population.v1:b72bf9e954b8876d71a3fb70343d3d1ee607a4b0560c95fee7712661dcec187e"
PRIMITIVE_CONTRACT_VECTOR = "aetherion.test.canonical-primitives.v1:5dee94b2d3a4934c31da23fc2cb4b9e5c7c1a2626dae24eca1f92798815bb594"
EXPECTED_SUPPORT_SCHEMA = "aetherion.a2.window-common-support.v1"


class CanonicalWriter:
	def __init__(self, schema: str, maximum_fields: int = 256, maximum_bytes: int = 65_536):
		self.schema = schema
		self.payload = bytearray()
		self.trace = []
		self.maximum_fields = maximum_fields
		self.maximum_bytes = maximum_bytes
		self.append_typed("$schema", "System.String", schema)

	def append_typed(self, path: str, declared_type: str, value) -> None:
		if len(self.trace) >= self.maximum_fields:
			raise ValueError("canonical trace field limit exceeded")
		kind, payload, canonical = encode_value(declared_type, value)
		if len(self.payload) + 5 + len(payload) > self.maximum_bytes:
			raise ValueError("canonical trace byte limit exceeded")
		offset = len(self.payload)
		encoded = bytes((kind,)) + struct.pack("<i", len(payload)) + payload
		self.payload.extend(encoded)
		self.trace.append({
			"path": path,
			"declaredType": declared_type,
			"typeDiscriminator": kind,
			"byteOffset": offset,
			"payloadLength": len(payload),
			"encodedBytesHex": encoded.hex(),
			"canonicalValue": canonical,
		})

	def finish(self) -> str:
		return f"{self.schema}:{hashlib.sha256(self.payload).hexdigest()}"


def encode_value(declared_type: str, value) -> tuple[int, bytes, str]:
	if value is None:
		return 0, b"", "null"
	if declared_type == "System.String":
		return 1, value.encode("utf-8", errors="strict"), value
	if declared_type in ("System.Int32", "System.Nullable<System.Int32>"):
		return 2, struct.pack("<i", value), str(value)
	if declared_type == "System.Int64":
		return 3, struct.pack("<q", value), str(value)
	if declared_type == "System.Boolean":
		if not isinstance(value, bool):
			raise ValueError("Boolean values must be typed explicitly")
		return 4, bytes((1 if value else 0,)), "true" if value else "false"
	if declared_type in ("System.Double", "System.Nullable<System.Double>"):
		if not math.isfinite(value):
			raise ValueError("identity doubles must be finite")
		canonical = 0.0 if value == 0.0 else value
		canonical_text = format(canonical, ".17g").replace("e", "E")
		return 5, struct.pack("<d", canonical), canonical_text
	if (declared_type.startswith("enum:")
			or declared_type in (
				"Aetherion.Research.Contracts.WindowSensitivityExecutionLifecycleStatus",
				"Aetherion.Research.Contracts.WindowSensitivityPopulationExecutionState",
				"Aetherion.Research.Contracts.WindowSensitivityRealizedSupportState",
				"Aetherion.Research.Contracts.WindowSensitivityMetricState",
				"Aetherion.Research.Contracts.WindowSensitivityPredicateState",
				"Aetherion.Research.Contracts.WindowSensitivityAggregateValueRole",
				"Aetherion.Research.Contracts.AggregateSummaryStatus",
				"Aetherion.Research.Contracts.WindowExpectedSupportState",
				"Aetherion.Research.Contracts.WindowSensitivityCellExecutionStatus",
				"Aetherion.Research.Contracts.WindowSensitivityNumericalOperationKind",
				"Aetherion.Research.Contracts.WindowSensitivityNumericalOperationStatus",
				"Aetherion.Analysis.Contracts.DescriptiveMetricStatus",
				"Aetherion.Analysis.Contracts.ObservationAvailabilityEvidence")):
		if isinstance(value, dict):
			return 6, struct.pack("<i", value["numericValue"]), f"{value['name']} ({value['numericValue']})"
		return 6, struct.pack("<i", value), str(value)
	if declared_type == "System.DateOnly":
		day = datetime.date.fromisoformat(value).toordinal() - 1
		return 7, struct.pack("<i", day), value
	raise ValueError(f"unsupported declared type: {declared_type}")


def reference_trace_identity(schema: str, fields: list[dict]) -> tuple[str, list[dict]]:
	writer = CanonicalWriter(schema)
	for field in fields:
		writer.append_typed(field["path"], field["declaredType"], field["value"])
	return writer.finish(), writer.trace


def execution_policy_fields(fixture: dict, ordering_identifier: str) -> list[dict]:
	return [
		{"path": "specification.SpecificationIdentity", "declaredType": "System.String", "value": fixture["specificationIdentity"]},
		{"path": "preflightIdentity", "declaredType": "System.String", "value": fixture["preflightIdentity"]},
		*fixture["numericSettings"],
		*fixture["dependencyEvidence"],
		*fixture["resourcePolicy"],
		{"path": "executionOrderingIdentifier", "declaredType": "System.String", "value": ordering_identifier},
	]


def expected_support_identity(case: dict) -> str:
	keys = []
	for key in case["expectedKeys"]:
		operands = []
		for operand in key["operands"]:
			mapping = operand["sourceMapping"]
			operands.append({
				"configurationIndex": operand["configurationIndex"],
				"expectedResultSeriesLocalIndex": operand["expectedResultSeriesLocalIndex"],
				"transformedValueOperandLocalIndex": operand["transformedValueOperandLocalIndex"],
				"fittingRelativeCoordinate": operand["fittingRelativeCoordinate"],
				"expectedNumericalEvaluationCoordinate": operand["expectedNumericalEvaluationCoordinate"],
				"expectedAvailabilityCoordinate": operand["expectedAvailabilityCoordinate"],
				"sourceRow": mapping["sourceRow"],
				"sessionDate": mapping["sessionDate"],
				"availableAtUtc": mapping["availableAtUtc"],
				"providerRevision": mapping["providerRevision"],
				"availabilityEvidence": mapping["availabilityEvidence"],
			})
		keys.append({"key": key["authoritativeKey"], "operands": operands})
	document = {
		"schema": EXPECTED_SUPPORT_SCHEMA,
		"key": case["supportKey"],
		"role": case["role"],
		"domain": case["domain"],
		"configurations": case["configurationIndexes"],
		"state": case["expectedState"],
		"unavailableReason": case["expectedUnavailableReason"],
		"keys": keys,
	}
	canonical = json.dumps(document, ensure_ascii=False, separators=(",", ":"))
	return f"{EXPECTED_SUPPORT_SCHEMA}:{hashlib.sha256(canonical.encode('utf-8', errors='strict')).hexdigest()}"


def realized_support_fields(case: dict) -> list[dict]:
	fields = [
		{"path": "expectedSupportIdentity", "declaredType": "System.String", "value": expected_support_identity(case)},
		{"path": "state", "declaredType": "Aetherion.Research.Contracts.WindowSensitivityRealizedSupportState", "value": case["realizedState"]},
		{"path": "unavailableReasonCode", "declaredType": "System.String", "value": case["realizedReason"]},
		{"path": "points.Count", "declaredType": "System.Int32", "value": len(case["points"])},
	]
	for point_index, point in enumerate(case["points"]):
		prefix = f"points[{point_index}]"
		fields.extend([
			{"path": prefix + ".authoritativeKey", "declaredType": "System.String", "value": point["authoritativeKey"]},
			{"path": prefix + ".operands.Count", "declaredType": "System.Int32", "value": len(point["operands"])},
		])
		for operand_index, operand in enumerate(point["operands"]):
			operand_prefix = f"{prefix}.operands[{operand_index}]"
			fields.extend([
				{"path": operand_prefix + ".configurationIndex", "declaredType": "System.Int32", "value": operand["configurationIndex"]},
				{"path": operand_prefix + ".localIndex", "declaredType": "System.Int32", "value": operand["localIndex"]},
				{"path": operand_prefix + ".value", "declaredType": "System.Double", "value": operand["value"]},
			])
		fields.append({"path": prefix + ".evaluatedValues.Count", "declaredType": "System.Int32", "value": len(point["evaluatedValues"])})
		for value_index, value in enumerate(point["evaluatedValues"]):
			value_prefix = f"{prefix}.evaluatedValues[{value_index}]"
			fields.extend([
				{"path": value_prefix + ".configurationIndex", "declaredType": "System.Int32", "value": value["configurationIndex"]},
				{"path": value_prefix + ".resultSeriesLocalIndex", "declaredType": "System.Int32", "value": value["resultSeriesLocalIndex"]},
				{"path": value_prefix + ".value", "declaredType": "System.Double", "value": value["value"]},
			])
	return fields


def realized_population_fields(fixture: dict) -> list[dict]:
	population = fixture["realizedPopulation"]
	return [
		{"path": "expectedPopulationIdentity", "declaredType": "System.String", "value": population["expectedPopulationIdentity"]},
		{"path": "populationKey", "declaredType": "System.String", "value": population["populationKey"]},
		{"path": "expectedEligible", "declaredType": "System.Boolean", "value": population["expectedEligible"]},
		{"path": "membershipState", "declaredType": "Aetherion.Research.Contracts.WindowSensitivityPopulationExecutionState", "value": population["membershipState"]},
		{"path": "realizedMember", "declaredType": "System.Boolean", "value": population["membershipState"]["numericValue"] == 2},
	]


def primitive_contract_trace() -> tuple[str, list[dict]]:
	writer = CanonicalWriter("aetherion.test.canonical-primitives.v1")
	fields = [
		("nullableString", "System.String", None),
		("emptyString", "System.String", ""),
		("nullableInt32Null", "System.Nullable<System.Int32>", None),
		("nullableInt32Zero", "System.Nullable<System.Int32>", 0),
		("nullableDoubleNull", "System.Nullable<System.Double>", None),
		("nullableDoubleZero", "System.Nullable<System.Double>", 0.0),
		("int32One", "System.Int32", 1),
		("int64One", "System.Int64", 1),
		("booleanTrue", "System.Boolean", True),
		("lifecycleEnumZero", "Aetherion.Research.Contracts.WindowSensitivityExecutionLifecycleStatus", {"name": "Completed", "numericValue": 0}),
		("integerZero", "System.Int32", 0),
		("nonAsciiString", "System.String", "é"),
		("dateOnlyMinimum", "System.DateOnly", "0001-01-01"),
		("dateOnlyMaximum", "System.DateOnly", "9999-12-31"),
		("negativeZeroDouble", "System.Double", -0.0),
	]
	for path, declared_type, value in fields:
		writer.append_typed(path, declared_type, value)
	return writer.finish(), writer.trace


def numerical_result_fields(fixture: dict) -> list[dict]:
	return [
		fixture["numericSettings"][2],
		fixture["numericSettings"][0],
		fixture["numericSettings"][1],
		fixture["numericSettings"][3],
		fixture["numericSettings"][4],
		*fixture["dependencyEvidence"],
		{"path": "candidates.Count", "declaredType": "System.Int32", "value": fixture["candidateCount"]},
		{"path": "aggregates.Count", "declaredType": "System.Int32", "value": fixture["aggregateCount"]},
	]


def legacy_empty_result_content_identity() -> str:
	schema = "aetherion.a2.window-sensitivity-result-content.v1"
	fields = b"".join((
		bytes((1,)) + struct.pack("<i", len(schema.encode())) + schema.encode(),
		bytes((1,)) + struct.pack("<i", len(b"aetherion.test.numerical.v1:fixture-empty")) + b"aetherion.test.numerical.v1:fixture-empty",
		bytes((6,)) + struct.pack("<i", 4) + struct.pack("<i", 0),
		bytes((2,)) + struct.pack("<i", 4) + struct.pack("<i", 0),
		bytes((2,)) + struct.pack("<i", 4) + struct.pack("<i", 0),
		bytes((2,)) + struct.pack("<i", 4) + struct.pack("<i", 0),
		bytes((2,)) + struct.pack("<i", 4) + struct.pack("<i", 0),
	))
	return f"{schema}:{hashlib.sha256(fields).hexdigest()}"


def legacy_populated_result_content_identity() -> str:
	schema = "aetherion.a2.window-sensitivity-result-content.v1"
	text = lambda value: bytes((1,)) + struct.pack("<i", len(value.encode("utf-8"))) + value.encode("utf-8")
	integer = lambda value: bytes((2,)) + struct.pack("<i", 4) + struct.pack("<i", value)
	enum = lambda value: bytes((6,)) + struct.pack("<i", 4) + struct.pack("<i", value)
	boolean = lambda value: bytes((4,)) + struct.pack("<i", 1) + bytes((1 if value else 0,))
	null = bytes((0,)) + struct.pack("<i", 0)
	fields = b"".join((
		text(schema), text("aetherion.test.numerical.v1:fixture-populated"), enum(0),
		integer(0), integer(0), integer(0), integer(1), integer(-1), null,
		text("fixture.aggregate.mean"), enum(8), enum(1), boolean(True), integer(1), null, integer(0), integer(0),
	))
	return f"{schema}:{hashlib.sha256(fields).hexdigest()}"


def primitive_contract_checks() -> None:
	assert encode_value("System.String", None)[:2] == (0, b"")
	assert encode_value("System.String", "")[:2] == (1, b"")
	assert encode_value("System.Nullable<System.Int32>", None)[:2] == (0, b"")
	assert encode_value("System.Nullable<System.Int32>", 0)[:2] == (2, struct.pack("<i", 0))
	assert encode_value("System.Nullable<System.Double>", None)[:2] == (0, b"")
	assert encode_value("System.Nullable<System.Double>", 0.0)[:2] == (5, struct.pack("<d", 0.0))
	assert encode_value("System.Int32", 1)[:2] != encode_value("System.Int64", 1)[:2]
	assert encode_value("System.Boolean", True)[:2] != encode_value("System.Int32", 1)[:2]
	assert encode_value("enum:WindowSensitivityExecutionLifecycleStatus", 0)[:2] != encode_value("System.Int32", 0)[:2]
	assert encode_value("System.String", "é")[1] == b"\xc3\xa9"
	try:
		encode_value("System.String", "\ud800")
	except UnicodeEncodeError:
		pass
	else:
		raise AssertionError("invalid Unicode surrogate was accepted")
	assert encode_value("System.DateOnly", "0001-01-01")[1] == struct.pack("<i", 0)
	assert encode_value("System.DateOnly", "9999-12-31")[1] == struct.pack("<i", 3_652_058)
	assert encode_value("System.Double", 0.0)[1] == encode_value("System.Double", -0.0)[1]
	for invalid in (math.inf, -math.inf, math.nan):
		try:
			encode_value("System.Double", invalid)
		except ValueError:
			pass
		else:
			raise AssertionError("non-finite identity double was accepted")


def realized_population_mutation_checks(fixture: dict, baseline_identity: str) -> None:
	population = fixture["realizedPopulation"]
	for mutation in (
		{**population, "populationKey": "P-C02-W03-W02-E01"},
		{**population, "expectedEligible": False, "membershipState": {"name": "Ineligible", "numericValue": 0}},
		{**population, "membershipState": {"name": "Succeeded", "numericValue": 2}},
	{**population, "expectedPopulationIdentity": "aetherion.a2.window-sensitivity-population.v1:1111111111111111111111111111111111111111111111111111111111111111"},
	):
		identity, _ = reference_trace_identity(
			"aetherion.a2.window-sensitivity-realized-population.v1",
			realized_population_fields({"realizedPopulation": mutation}))
		if identity == baseline_identity:
			raise AssertionError("realized-population identity ignored a bound semantic field")


def realized_support_mutation_checks(fixture: dict) -> None:
	base = fixture["realizedSupportCases"][0]
	baseline, _ = reference_trace_identity(
		"aetherion.a2.window-realized-support.v1", realized_support_fields(base))
	mutations = []
	changed_value = copy.deepcopy(base)
	changed_value["points"][0]["operands"][0]["value"] = 1.5
	changed_value["points"][0]["evaluatedValues"][0]["value"] = 1.5
	mutations.append(changed_value)
	changed_index = copy.deepcopy(base)
	changed_index["points"][0]["operands"][0]["configurationIndex"] = 1
	changed_index["points"][0]["evaluatedValues"][0]["configurationIndex"] = 1
	mutations.append(changed_index)
	changed_expected = copy.deepcopy(base)
	changed_expected["expectedKeys"][0]["authoritativeKey"] = "k002"
	mutations.append(changed_expected)
	changed_mapping = copy.deepcopy(base)
	changed_mapping["expectedKeys"][0]["operands"][0]["sourceMapping"]["sourceRow"] = 8
	mutations.append(changed_mapping)
	for mutation in mutations:
		identity, _ = reference_trace_identity(
			"aetherion.a2.window-realized-support.v1", realized_support_fields(mutation))
		if identity == baseline:
			raise AssertionError("realized-support identity ignored a bound value, operand index, or expected support field")
	multi_point = copy.deepcopy(base)
	second_expected = copy.deepcopy(base["expectedKeys"][0])
	second_expected["authoritativeKey"] = "k002"
	multi_point["expectedKeys"].append(second_expected)
	second_point = copy.deepcopy(base["points"][0])
	second_point["authoritativeKey"] = "k002"
	second_point["operands"][0]["localIndex"] = 1
	second_point["evaluatedValues"][0]["resultSeriesLocalIndex"] = 1
	second_point["operands"][0]["value"] = 2.5
	second_point["evaluatedValues"][0]["value"] = 2.5
	multi_point["points"].append(second_point)
	ordered, _ = reference_trace_identity("aetherion.a2.window-realized-support.v1", realized_support_fields(multi_point))
	multi_point["points"].reverse()
	reversed, _ = reference_trace_identity("aetherion.a2.window-realized-support.v1", realized_support_fields(multi_point))
	if ordered == reversed:
		raise AssertionError("realized-support identity ignored point ordering")


def compare_production_trace(production_path: Path, reference_traces: dict) -> None:
	production = json.loads(production_path.read_text(encoding="utf-8"))
	for family in ("numericalResult", "executionPolicy"):
		if family not in production:
			continue
		actual = production[family]
		reference_key = "numerical" if family == "numericalResult" else "correctedPolicy"
		expected_identity, expected_fields = reference_traces[reference_key]
		if actual["identity"] != expected_identity:
			raise SystemExit(f"{family}: identity differs: production={actual['identity']} reference={expected_identity}")
		if actual["encodedLength"] != sum(5 + field["payloadLength"] for field in expected_fields):
			raise SystemExit(f"{family}: encoded length differs")
		actual_fields = actual["fields"]
		if len(actual_fields) != len(expected_fields):
			raise SystemExit(f"{family}: field count differs: production={len(actual_fields)} reference={len(expected_fields)}")
		for index, (actual_field, expected_field) in enumerate(zip(actual_fields, expected_fields)):
			mapping = {
				"FieldPath": "path",
				"DeclaredType": "declaredType",
				"TypeDiscriminator": "typeDiscriminator",
				"ByteOffset": "byteOffset",
				"PayloadLength": "payloadLength",
				"EncodedBytesHex": "encodedBytesHex",
				"CanonicalValue": "canonicalValue",
			}
			mismatch = next((name for name, reference_name in mapping.items()
				if actual_field[name[0].lower() + name[1:]] != expected_field[reference_name]), None)
			if mismatch is not None:
				production_hex = actual_field["encodedBytesHex"]
				reference_hex = expected_field["encodedBytesHex"]
				first_byte = next((offset for offset, pair in enumerate(zip(bytes.fromhex(production_hex), bytes.fromhex(reference_hex))) if pair[0] != pair[1]), None)
				absolute_offset = None if first_byte is None else actual_field["byteOffset"] + first_byte
				raise SystemExit(
					f"{family}: first divergent field {index} {actual_field['fieldPath']} ({mismatch}); "
					f"field offset={actual_field['byteOffset']}, first differing byte offset={absolute_offset}")
		print(f"{family}: {len(actual_fields)} typed fields and {actual['encodedLength']} bytes match; identity={actual['identity']}")
	for support_name, actual in production.get("realizedSupports", {}).items():
		expected_identity, expected_fields = reference_traces["support:" + support_name]
		expected_length = sum(5 + field["payloadLength"] for field in expected_fields)
		if (actual["identity"] != expected_identity or len(actual["fields"]) != len(expected_fields)
				or actual["encodedLength"] != expected_length):
			raise SystemExit(f"realized support {support_name}: identity, field count, or encoded length differs")
		for index, (actual_field, expected_field) in enumerate(zip(actual["fields"], expected_fields)):
			mapping = {
				"fieldPath": "path",
				"declaredType": "declaredType",
				"typeDiscriminator": "typeDiscriminator",
				"byteOffset": "byteOffset",
				"payloadLength": "payloadLength",
				"encodedBytesHex": "encodedBytesHex",
				"canonicalValue": "canonicalValue",
			}
			mismatch = next((field_name for field_name, reference_name in mapping.items()
				if actual_field[field_name] != expected_field[reference_name]), None)
			if mismatch is not None:
				first_byte = next((offset for offset, pair in enumerate(zip(bytes.fromhex(actual_field["encodedBytesHex"]), bytes.fromhex(expected_field["encodedBytesHex"]))) if pair[0] != pair[1]), None)
				absolute_offset = None if first_byte is None else actual_field["byteOffset"] + first_byte
				raise SystemExit(f"realized support {support_name}: first divergent field {index} ({mismatch}), byte offset {absolute_offset}")
		print(f"realized support {support_name}: {len(actual['fields'])} typed fields and {actual['encodedLength']} bytes match; identity={actual['identity']}")


def main() -> int:
	if len(sys.argv) > 3 or (len(sys.argv) == 2 and sys.argv[1] not in ("--self-check", "--trace")):
		raise SystemExit("usage: python a2_1_2_2a_2_identity_reference.py [--self-check|--trace|--compare-trace <production-trace.json>]")
	if len(sys.argv) == 3 and sys.argv[1] != "--compare-trace":
		raise SystemExit("usage: python a2_1_2_2a_2_identity_reference.py [--self-check|--trace|--compare-trace <production-trace.json>]")
	fixture_path = Path(__file__).with_name("a2_1_2_2a_2_identity_diagnostic_inputs.json")
	fixture = json.loads(fixture_path.read_text(encoding="utf-8"))
	primitive_contract_checks()
	empty_content = legacy_empty_result_content_identity()
	populated_content = legacy_populated_result_content_identity()
	numerical, numerical_trace = reference_trace_identity(
		"aetherion.a2.window-sensitivity-numerical-result.v1", numerical_result_fields(fixture))
	old_policy, old_policy_trace = reference_trace_identity(
		"aetherion.a2.window-sensitivity-execution-policy.v1",
		execution_policy_fields(fixture, fixture["reportedProduction"]["executionPolicyOrderingIdentifier"]))
	corrected_policy, corrected_policy_trace = reference_trace_identity(
		"aetherion.a2.window-sensitivity-execution-policy.v1",
		execution_policy_fields(fixture, fixture["correctedExecutionOrderingIdentifier"]))
	primitive_identity, primitive_trace = primitive_contract_trace()
	realized_population, realized_population_trace = reference_trace_identity(
		"aetherion.a2.window-sensitivity-realized-population.v1",
		realized_population_fields(fixture))
	realized_supports = {}
	for support_case in fixture["realizedSupportCases"]:
		support_identity, support_trace = reference_trace_identity(
			"aetherion.a2.window-realized-support.v1",
			realized_support_fields(support_case))
		realized_supports[support_case["name"]] = (support_identity, support_trace)
	if len(sys.argv) == 3:
		trace_references = {"numerical": (numerical, numerical_trace), "correctedPolicy": (corrected_policy, corrected_policy_trace)}
		trace_references.update({"support:" + name: trace for name, trace in realized_supports.items()})
		compare_production_trace(Path(sys.argv[2]), trace_references)
		return 0
	if empty_content != EMPTY_RESULT_CONTENT_VECTOR or populated_content != POPULATED_RESULT_CONTENT_VECTOR:
		raise SystemExit("result-content known-answer mismatch")
	if (numerical != EMPTY_NUMERICAL_RESULT_VECTOR
			or old_policy != REPORTED_EXECUTION_POLICY_VECTOR
			or corrected_policy != CORRECTED_EXECUTION_POLICY_VECTOR):
		raise SystemExit("empty execution identity known-answer mismatch")
	if realized_population != REALIZED_POPULATION_VECTOR:
		raise SystemExit("realized-population known-answer mismatch")
	realized_population_mutation_checks(fixture, realized_population)
	realized_support_mutation_checks(fixture)
	if primitive_identity != PRIMITIVE_CONTRACT_VECTOR:
		raise SystemExit("primitive canonical known-answer mismatch")
	for support_case in fixture["realizedSupportCases"]:
		expected_support = expected_support_identity(support_case)
		if expected_support != support_case["expectedKnownAnswer"]:
			raise SystemExit(f"expected-support known-answer mismatch: {support_case['name']}")
		known_answer = support_case["knownAnswer"]
		if realized_supports[support_case["name"]][0] != known_answer:
			raise SystemExit(f"realized-support known-answer mismatch: {support_case['name']}")
	print(f"empty-result-content={empty_content}")
	print(f"populated-result-content={populated_content}")
	print(f"empty-numerical-result={numerical}")
	print(f"reported-execution-policy={old_policy}")
	print(f"corrected-execution-policy={corrected_policy}")
	print(f"primitive-contract={primitive_identity}")
	print(f"realized-population={realized_population}")
	for name, (identity, _) in realized_supports.items():
		print(f"realized-support-{name}={identity}")
	print("primitive canonical contract checks passed")
	if len(sys.argv) == 2 and sys.argv[1] == "--trace":
		print(json.dumps({"numerical": numerical_trace, "reportedPolicy": old_policy_trace, "correctedPolicy": corrected_policy_trace, "realizedPopulation": realized_population_trace, "realizedSupports": {name: trace for name, (_, trace) in realized_supports.items()}, "primitive": primitive_trace}, indent=2))
	return 0


if __name__ == "__main__":
	raise SystemExit(main())
