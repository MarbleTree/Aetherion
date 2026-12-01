#!/usr/bin/env python3
"""Independent standard-library reference for populated A2 execution identities."""

from __future__ import annotations

import argparse
import copy
import hashlib
import json
import locale
import math
import struct
import sys
from datetime import date, datetime, timezone
from pathlib import Path
from typing import Any

LONG_MIN = -(1 << 63)
DAY_TICKS = 864_000_000_000
KNOWN_ANSWERS = {
	"executionPolicy": "aetherion.a2.execution-policy.v1:32c56a0a19a7024b11b9c9deb726792bfbdd75136503a5390158b22e3546c437",
	"numericalResult": "aetherion.a2.numerical-result.v1:c3f28a9ac1a9a64f17f612c5e7aee3519ee120288c4000683c399f6245c0ffcf",
	"resultContent": "aetherion.a2.result-content.v1:221275ed72a4e677b0e4710c83c8a3db5444b0f9c5275bd4b251016e6d1bbdd0",
}


class Writer:
	def __init__(self) -> None:
		self.data = bytearray()

	def text(self, value: str) -> None:
		encoded = value.encode("utf-8", errors="strict")
		self.i32(len(encoded))
		self.data.extend(encoded)

	def boolean(self, value: bool) -> None:
		self.data.extend(b"\x01" if value else b"\x00")

	def i32(self, value: int) -> None:
		self.data.extend(struct.pack("<i", value))

	def i64(self, value: int) -> None:
		self.data.extend(struct.pack("<q", value))

	def number(self, value: float) -> None:
		if not math.isfinite(value):
			raise ValueError("canonical binary64 rejects nonfinite values")
		self.data.extend(struct.pack("<d", 0.0 if value == 0.0 else value))

	def nullable_i32(self, value: int | None) -> None:
		self.boolean(value is not None)
		if value is not None:
			self.i32(value)

	def nullable_number(self, value: float | None) -> None:
		self.boolean(value is not None)
		if value is not None:
			self.number(float(value))

	def finish(self, schema: str) -> str:
		return f"{schema}:{hashlib.sha256(self.data).hexdigest()}"


def date_day_number(text: str) -> int:
	return (date.fromisoformat(text) - date(1, 1, 1)).days


def utc_ticks(text: str | None) -> int:
	if text is None:
		return LONG_MIN
	value = datetime.fromisoformat(text.replace("Z", "+00:00")).astimezone(timezone.utc)
	delta = value - datetime(1, 1, 1, tzinfo=timezone.utc)
	return delta.days * DAY_TICKS + delta.seconds * 10_000_000 + delta.microseconds * 10


def duration_ticks(text: str | None) -> int:
	if text is None:
		return LONG_MIN
	negative = text.startswith("-")
	value = text[1:] if negative else text
	days = 0
	if "." in value.split(":", 1)[0]:
		day_text, value = value.split(".", 1)
		days = int(day_text)
	hours, minutes, seconds_text = value.split(":")
	if "." in seconds_text:
		seconds, fraction = seconds_text.split(".", 1)
		fraction_ticks = int((fraction + "0000000")[:7])
	else:
		seconds, fraction_ticks = seconds_text, 0
	ticks = (((days * 24 + int(hours)) * 60 + int(minutes)) * 60 + int(seconds)) * 10_000_000 + fraction_ticks
	return -ticks if negative else ticks


def add_nullable_ticks(writer: Writer, value: str | None) -> None:
	writer.i64(utc_ticks(value))


def add_mapping(writer: Writer, mapping: dict[str, Any]) -> None:
	writer.i32(mapping["numericalCoordinate"])
	writer.i32(mapping["sourceRowNumber"])
	writer.i32(date_day_number(mapping["originalSessionDate"]))
	add_nullable_ticks(writer, mapping["dataAvailableAtUtc"])
	writer.text(mapping["providerRevisionIdentifier"] or "")
	writer.text(mapping["availabilityEvidence"])


def add_diagnostic(writer: Writer, item: dict[str, Any]) -> None:
	descriptor = item["algorithmDescriptor"]
	writer.text(descriptor["id"])
	writer.text(descriptor["version"])
	writer.text(descriptor["capability"])
	writer.text(descriptor["requiredSamplingAssumption"])
	writer.text(descriptor["optionsSchemaVersion"])
	writer.text(descriptor["outputSchemaVersion"])
	writer.text(item["effectiveOptions"])
	writer.i32(item["workEstimateVersion"] if item["workEstimateVersion"] is not None else -(1 << 31))
	writer.i64(item["estimatedWorkUnits"] if item["estimatedWorkUnits"] is not None else LONG_MIN)
	writer.i32(item["memoryEstimateVersion"] if item["memoryEstimateVersion"] is not None else -(1 << 31))
	writer.i64(item["estimatedAdditionalMemoryBytes"] if item["estimatedAdditionalMemoryBytes"] is not None else LONG_MIN)
	writer.text(item["errorCode"] or "")
	warnings = item["warnings"] or []
	writer.i32(len(warnings))
	for warning in warnings:
		writer.text(warning["code"])


def add_diagnostics(writer: Writer, items: list[dict[str, Any]] | None) -> None:
	values = items or []
	writer.i32(len(values))
	for item in values:
		add_diagnostic(writer, item)


def add_numeric_context(writer: Writer, context: dict[str, Any] | None) -> None:
	writer.boolean(context is not None)
	if context is None:
		return
	writer.nullable_i32(context["seed"])
	writer.number(context["absoluteTolerance"])
	writer.number(context["relativeTolerance"])
	writer.i32(context["maximumWorkUnits"])
	writer.i32(context["maximumMemoryMegabytes"])
	writer.i64(duration_ticks(context["maximumWallClockTime"]))
	writer.text(context["missingValuePolicy"])
	writer.text(context["infiniteValuePolicy"])


def add_series_points(writer: Writer, series: dict[str, Any]) -> None:
	writer.text(series["metricIdentifier"])
	writer.text(series["metricVersion"])
	writer.text(series["status"])
	writer.i32(series["inputObservationCount"])
	writer.i32(series["expectedOutputCount"])
	writer.i32(series["realizedOutputCount"])
	writer.i32(series["differenceOrder"])
	writer.text(series["numericalUnit"])
	writer.text(series["signalDomainFamilyIdentifier"])
	writer.text(series["effectiveSignalIdentity"]["value"])
	expected = series["expectedCoordinateSupport"] or []
	writer.i32(len(expected))
	writer.boolean(series["expectedCoordinateSupportComplete"])
	for mapping in expected:
		add_mapping(writer, mapping)
	realized = series["realizedCoordinateSupport"] or []
	writer.i32(len(realized))
	writer.boolean(series["realizedCoordinateSupportComplete"])
	for mapping in realized:
		add_mapping(writer, mapping)
	add_diagnostics(writer, series["numericalDiagnostics"])
	writer.text(series["reasonCode"] or "")
	points = series["points"] or []
	writer.i32(len(points))
	for point in points:
		writer.i32(point["localNumericalIndex"])
		writer.i32(point["originalFittingEndpointCoordinate"])
		writer.number(point["numericalEvaluationCoordinate"])
		writer.i32(point["causalAvailabilityCoordinate"])
		writer.number(point["value"])
		add_mapping(writer, point["sourceMapping"])


def add_operation(writer: Writer, operation: dict[str, Any]) -> None:
	context = operation["numericContext"]
	writer.nullable_i32(context["seed"])
	writer.number(context["absoluteTolerance"])
	writer.number(context["relativeTolerance"])
	writer.i32(context["maximumWorkUnits"])
	writer.i32(context["maximumMemoryMegabytes"])
	writer.i64(duration_ticks(context["maximumWallClockTime"]))
	writer.text(context["missingValuePolicy"])
	writer.text(context["infiniteValuePolicy"])
	add_diagnostics(writer, operation["diagnostics"])
	series = operation["series"]
	writer.boolean(series is not None)
	if series is not None:
		add_series_points(writer, series)
	metrics = operation["metrics"] or []
	writer.i32(len(metrics))
	for metric in metrics:
		writer.text(metric["identifier"])
		writer.text(metric["version"])
		writer.text(metric["status"])
		writer.nullable_number(metric["value"])
		writer.i32(metric["sampleCount"])
		writer.i32(metric["expectedSampleCount"])
		writer.i32(metric["denominator"] if metric["denominator"] is not None else -(1 << 31))
		writer.text(metric["numericalUnit"])
		writer.text(metric["effectiveSignalIdentity"]["value"])
		writer.text(metric["reasonCode"] or "")
		actual = metric["originalCoordinateSupport"] or []
		writer.i32(len(actual))
		for mapping in actual:
			add_mapping(writer, mapping)
		expected = metric["expectedCoordinateSupport"] or []
		writer.i32(len(expected))
		writer.boolean(metric["expectedCoordinateSupportComplete"])
		for mapping in expected:
			add_mapping(writer, mapping)
		add_diagnostics(writer, metric["numericalDiagnostics"])
		series_result = metric["seriesResult"]
		writer.boolean(series_result is not None)
		if series_result is not None:
			add_series_points(writer, series_result)


def add_aggregate(writer: Writer, aggregate: dict[str, Any]) -> None:
	for field in ("populationIdentifier", "metricIdentifier", "numericalUnit"):
		writer.text(aggregate[field])
	for field in (
		"expectedOriginCount", "eligibleOriginCount", "attemptedOriginCount", "successfulOriginCount",
		"preflightExcludedOriginCount", "eligibleNotAttemptedOriginCount", "attemptedFailedOriginCount",
		"definedMetricCount", "undefinedMetricCount", "successfulUnavailableMetricCount", "coverageNumerator",
		"coverageDenominator",
	):
		writer.i32(aggregate[field])
	writer.text(aggregate["summaryStatus"])
	writer.text(aggregate["summaryFailureCode"] or "")
	add_numeric_context(writer, aggregate["numericContext"])
	add_diagnostics(writer, aggregate["numericalDiagnostics"])
	for field in ("mean", "minimum", "maximum"):
		writer.nullable_number(aggregate[field])


def add_transformation(writer: Writer, transformation: dict[str, Any]) -> None:
	metadata = transformation["metadata"]
	for field in ("configurationSchemaIdentifier", "configurationSchemaVersion", "configurationIdentity"):
		writer.text(metadata[field])
	descriptor = metadata["algorithmDescriptor"]
	writer.text(descriptor["id"])
	writer.text(metadata["algorithmImplementationVersion"])
	writer.text(metadata["optionsSchemaVersion"])
	writer.text(metadata["outputSchemaVersion"])
	writer.text(metadata["effectiveOptions"])
	writer.text(metadata["endpointAlignmentConvention"])
	writer.boolean(metadata["isCausal"])
	writer.nullable_number(metadata["theoreticalGroupDelaySamples"])
	writer.text(metadata["numericalUnit"])
	transformed = transformation["transformedSignal"]
	residual = transformation["residualSignal"]
	writer.text(transformed["effectiveSignalIdentity"]["value"])
	writer.text(residual["effectiveSignalIdentity"]["value"])
	add_diagnostics(writer, metadata["executionDiagnostics"])
	for series in (transformed, residual):
		values = series["values"]
		mappings = series["sourceMappings"]
		if len(values) != len(mappings):
			raise ValueError("transformation value/mapping length mismatch")
		writer.i32(len(values))
		for value, mapping in zip(values, mappings, strict=True):
			writer.number(value)
			add_mapping(writer, mapping)


def add_assembly(writer: Writer, assembly: dict[str, Any]) -> None:
	writer.text(assembly["assemblyIdentity"])
	writer.text(assembly["sha256"])


def add_comparison_metric(writer: Writer, metric: dict[str, Any]) -> None:
	writer.text(metric["identifier"])
	writer.i32(metric["version"])
	writer.text(metric["status"])
	writer.nullable_number(metric["value"])
	writer.i32(metric["expectedSupport"])
	writer.i32(metric["realizedSupport"])
	writer.text(metric["numericalUnit"])
	writer.text(metric["reasonCode"] or "")
	writer.i32(metric["numerator"] if metric["numerator"] is not None else -(1 << 31))
	writer.i32(metric["denominator"] if metric["denominator"] is not None else -(1 << 31))
	counts = metric["directionContingencyCounts"]
	writer.boolean(counts is not None)
	if counts is not None:
		for count in counts:
			writer.i32(count)
	policy = metric["directionPolicy"]
	if policy is not None:
		writer.text(policy["identifier"])
		writer.i32(policy["version"])
		writer.number(policy["absoluteTolerance"])
		writer.number(policy["relativeTolerance"])


def add_comparison(writer: Writer, comparison: dict[str, Any]) -> None:
	writer.text(comparison["population"])
	writer.i32(comparison["candidateOrdinal"])
	writer.i32(date_day_number(comparison["originSession"]))
	writer.i64(utc_ticks(comparison["informationCutoffUtc"]))
	writer.text(comparison["fittingSupportIdentity"])
	writer.text(comparison["originExperimentIdentifier"])
	writer.text(comparison["transformedExperimentIdentifier"])
	supports = comparison["supports"]
	writer.i32(len(supports))
	for support in supports:
		writer.text(support["domain"])
		writer.i32(support["expectedCount"])
		writer.text(support["numericalUnit"])
		coordinates = support["coordinates"]
		writer.i32(len(coordinates))
		for coordinate in coordinates:
			writer.i32(coordinate["originalEndpointCoordinate"])
			writer.i32(coordinate["referenceLocalNumericalIndex"])
			writer.i32(coordinate["transformedLocalNumericalIndex"])
			writer.number(coordinate["referenceEvaluationCoordinate"])
			writer.number(coordinate["transformedEvaluationCoordinate"])
			writer.i32(coordinate["referenceCausalAvailabilityCoordinate"])
			writer.i32(coordinate["transformedCausalAvailabilityCoordinate"])
			add_mapping(writer, coordinate["reference"])
	metrics = comparison["metrics"]
	writer.i32(len(metrics))
	for metric in metrics:
		add_comparison_metric(writer, metric)


def policy_identity(data: dict[str, Any]) -> str:
	spec, cohort, limits = data["specification"], data["cohort"], data["limits"]
	numeric, direction = spec["numericSettings"], spec["directionClassificationPolicy"]
	writer = Writer()
	writer.text("aetherion.a2.execution-policy.v1")
	writer.text(spec["specificationIdentity"])
	writer.text(cohort["cohortIdentity"])
	writer.text(spec["cohortPolicyIdentifier"])
	writer.i32(spec["cohortPolicyVersion"])
	writer.text(spec["deterministicResultPolicyIdentifier"])
	writer.i32(spec["deterministicResultPolicyVersion"])
	writer.text(direction["identifier"])
	writer.i32(direction["version"])
	writer.number(direction["absoluteTolerance"])
	writer.number(direction["relativeTolerance"])
	writer.nullable_i32(numeric["randomSeed"])
	writer.number(numeric["absoluteTolerance"])
	writer.number(numeric["relativeTolerance"])
	writer.text(numeric["missingValuePolicyIdentifier"])
	writer.text(numeric["infiniteValuePolicyIdentifier"])
	writer.i64(numeric["maximumWorkUnits"])
	writer.i64(numeric["maximumMemoryBytes"])
	writer.i64(numeric["effectiveMaximumMemoryBytes"])
	writer.i64(numeric["maximumExecutionMilliseconds"])
	for field in (
		"maximumConfigurationAttempts", "maximumNumericalAdapterInvocations", "maximumRetainedNumericalSeriesValues",
		"maximumRetainedCoordinateMappings", "maximumRetainedMetricRecords", "maximumRetainedComparisonRecords",
		"maximumRetainedMatchedCoordinatePairs", "maximumRetainedDiagnosticRecords",
		"maximumRetainedDiagnosticSummaryReferences",
	):
		writer.i32(limits[field])
	writer.i64(limits["maximumRetainedDiagnosticWarningReferences"])
	writer.i32(limits["maximumWarningsPerDiagnostic"])
	writer.i32(limits["maximumRetainedAggregates"])
	return writer.finish("aetherion.a2.execution-policy.v1")


def numerical_identity(data: dict[str, Any]) -> str:
	spec, result = data["specification"], data["result"]
	evidence, numeric = result["dependencyEvidence"], spec["numericSettings"]
	writer = Writer()
	writer.text("aetherion.a2.numerical-result.v1")
	writer.text(spec["specificationIdentity"])
	for field in (
		"sourceCommit", "sourceEvidenceProvenance", "buildTimeSourceWorkingTreeClean", "corePackageIdentity",
		"corePackageArchiveSha256", "coreResolvedPackageSha256", "signalProcessingPackageIdentity",
		"signalProcessingPackageArchiveSha256", "signalProcessingResolvedPackageSha256",
	):
		value = evidence[field]
		writer.boolean(value) if isinstance(value, bool) else writer.text(value)
	add_assembly(writer, evidence["coreAssembly"])
	add_assembly(writer, evidence["signalProcessingAssembly"])
	for field in ("runtimeDescription", "processArchitecture", "operatingSystemArchitecture"):
		writer.text(evidence[field])
	writer.nullable_i32(numeric["randomSeed"])
	writer.number(numeric["absoluteTolerance"])
	writer.number(numeric["relativeTolerance"])
	writer.text(numeric["missingValuePolicyIdentifier"])
	writer.text(numeric["infiniteValuePolicyIdentifier"])
	candidates = result["candidates"]
	writer.i32(len(candidates))
	for candidate in candidates:
		preflight = candidate["preflight"]
		writer.i32(preflight["candidateOrdinal"])
		writer.i32(date_day_number(preflight["scheduledOriginDate"]))
		writer.i64(utc_ticks(preflight["informationCutoffUtc"]))
		configurations = candidate["configurations"]
		writer.i32(len(configurations))
		for config in configurations:
			cp = config["preflight"]
			writer.text(cp["experimentIdentifier"])
			writer.text(config["status"])
			writer.text(cp["fittingSupportIdentity"] or "")
			writer.text(cp["warmupSupportIdentity"] or "")
			transformation = config["transformation"]
			writer.boolean(transformation is not None)
			if transformation is not None:
				add_transformation(writer, transformation)
			diagnostics = config["transformationDiagnostics"] or []
			writer.i32(len(diagnostics))
			for diagnostic in diagnostics:
				writer.text(diagnostic["code"])
				writer.text(diagnostic["severity"])
			operations = config["operations"]
			writer.i32(len(operations))
			for operation in operations:
				writer.text(operation["operation"])
				add_operation(writer, operation["result"])
	aggregates = result["aggregates"]
	writer.i32(len(aggregates))
	for aggregate in aggregates:
		add_aggregate(writer, aggregate)
	return writer.finish("aetherion.a2.numerical-result.v1")


def content_identity(data: dict[str, Any], policy: str, numerical: str) -> str:
	result = data["result"]
	writer = Writer()
	writer.text("aetherion.a2.result-content.v1")
	writer.text(result["status"])
	writer.text(result["cohort"]["cohortIdentity"])
	writer.text(policy)
	writer.text(numerical)
	candidates = result["candidates"]
	writer.i32(len(candidates))
	for candidate in candidates:
		preflight = candidate["preflight"]
		writer.i32(preflight["candidateOrdinal"])
		writer.boolean(preflight["commonCohortMember"])
		configurations = candidate["configurations"]
		writer.i32(len(configurations))
		for config in configurations:
			cp = config["preflight"]
			writer.text(cp["experimentIdentifier"])
			writer.text(cp["eligibilityStatus"])
			writer.text(config["status"])
			codes = config["diagnosticCodes"] or []
			writer.i32(len(codes))
			for code in codes:
				writer.text(code)
			operations = config["operations"]
			writer.i32(len(operations))
			for operation in operations:
				operation_result = operation["result"]
				writer.text(operation["operation"])
				writer.boolean(operation_result["succeeded"])
				writer.text(operation_result["errorCode"] or "")
				add_diagnostics(writer, operation_result["diagnostics"])
	comparisons = result["comparisons"]
	writer.i32(len(comparisons))
	for comparison in comparisons:
		add_comparison(writer, comparison)
	aggregates = result["aggregates"]
	writer.i32(len(aggregates))
	for aggregate in aggregates:
		add_aggregate(writer, aggregate)
	coverage = result["coverage"]
	for field in (
		"scheduledCandidateCount", "commonCohortEligibleCount", "primaryRealizedOriginCount",
		"attemptedConfigurationCount", "primaryComparisonCount", "supplementaryComparisonCount",
	):
		writer.i32(coverage[field])
	configurations = coverage["configurations"]
	writer.i32(len(configurations))
	for item in configurations:
		writer.text(item["experimentIdentifier"])
		for field in (
			"expectedOriginCount", "eligibleOriginCount", "attemptedOriginCount", "successfulOriginCount",
			"failedOriginCount", "preflightExcludedOriginCount",
		):
			writer.i32(item[field])
	codes = result["failureCodes"] or []
	writer.i32(len(codes))
	for code in codes:
		writer.text(code)
	return writer.finish("aetherion.a2.result-content.v1")


def verify(data: dict[str, Any]) -> dict[str, str]:
	if data["schema"] != "aetherion.a2.populated-identity-fixture.v1":
		raise ValueError("unexpected populated fixture schema")
	result = data["result"]
	if result["status"] != "Completed" or len(result["candidates"]) != 1:
		raise ValueError("fixture must contain one completed candidate")
	primary = [item for item in result["comparisons"] if item["population"] == "PrimaryRealizedCohort"]
	if result["coverage"]["primaryRealizedOriginCount"] != 1 or len(primary) != 3 or len(result["aggregates"]) != 80:
		raise ValueError("fixture must contain one complete four-way realized origin and three comparisons")
	evidence = result["dependencyEvidence"]
	if (evidence["sourceCommit"], evidence["runtimeDescription"], evidence["processArchitecture"], evidence["operatingSystemArchitecture"]) != (
		"499e2dff34637386bdea82663d0871fe08fe6392", ".NET 10.0.15", "X64", "X64"
	):
		raise ValueError("the known-answer fixture requires its recorded T5 provenance and runtime inputs")
	fixed_packages = {
		"corePackageIdentity": "TensorSpace.Core/1.0.0",
		"corePackageArchiveSha256": "b6ec08f72388552a85ae23bc85ae2c05e2f86142417ff421ae5927d5760fe74f",
		"coreResolvedPackageSha256": "b6ec08f72388552a85ae23bc85ae2c05e2f86142417ff421ae5927d5760fe74f",
		"signalProcessingPackageIdentity": "TensorSpace.SignalProcessing/1.0.0",
		"signalProcessingPackageArchiveSha256": "a486d219c990be2a7fd2b562dc003b6ac326ce5608558b1782abc059f739e642",
		"signalProcessingResolvedPackageSha256": "a486d219c990be2a7fd2b562dc003b6ac326ce5608558b1782abc059f739e642",
	}
	if not evidence["buildTimeSourceWorkingTreeClean"] or evidence["sourceEvidenceProvenance"] != "aetherion.tensorspace.accepted-build-baseline.inherited.v1":
		raise ValueError("the known-answer fixture requires the accepted clean-source evidence provenance")
	if any(evidence[field] != expected for field, expected in fixed_packages.items()):
		raise ValueError("the known-answer fixture requires the approved T5 package archive identities")
	fixed_assemblies = {
		"coreAssembly": ("TensorSpace.Core, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null", "d8aac149904e9634299d1e8a69f982fc65c13f3989cebef225caa506f0620525"),
		"signalProcessingAssembly": ("TensorSpace.SignalProcessing, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null", "3923a46537755c9d260e3b6be28d357b697f9f76a719a88891a74b2469e9c3d7"),
	}
	if any((evidence[field]["assemblyIdentity"], evidence[field]["sha256"]) != expected for field, expected in fixed_assemblies.items()):
		raise ValueError("the known-answer fixture requires the approved package-derived assembly identities")
	policy = policy_identity(data)
	numerical = numerical_identity(data)
	content = content_identity(data, policy, numerical)
	actual = {
		"executionPolicy": result["executionPolicyIdentity"]["value"],
		"numericalResult": result["numericalResultIdentity"]["value"],
		"resultContent": result["resultContentIdentity"]["value"],
	}
	expected = {"executionPolicy": policy, "numericalResult": numerical, "resultContent": content}
	if actual != expected:
		raise AssertionError(f"independent identity vectors differ: actual={actual} expected={expected}")
	if expected != KNOWN_ANSWERS:
		raise AssertionError(f"populated known-answer vectors changed: actual={expected} expected={KNOWN_ANSWERS}")
	return expected


def self_checks(data: dict[str, Any], baseline: dict[str, str]) -> None:
	zero = Writer()
	zero.number(-0.0)
	positive = Writer()
	positive.number(0.0)
	assert zero.data == positive.data
	utf8 = Writer()
	utf8.text("λ")
	assert utf8.data == b"\x02\x00\x00\x00\xce\xbb"
	for value in (float("nan"), float("inf"), float("-inf")):
		try:
			Writer().number(value)
			raise AssertionError(f"nonfinite value {value!r} was accepted")
		except ValueError:
			pass
	a, b = Writer(), Writer()
	a.text("ab")
	a.text("c")
	b.text("a")
	b.text("bc")
	assert a.data != b.data

	original_locale = locale.setlocale(locale.LC_NUMERIC)
	try:
		encoded_by_locale = []
		for numeric_locale in ("C", ""):
			locale.setlocale(locale.LC_NUMERIC, numeric_locale)
			writer = Writer()
			writer.text("λ")
			writer.number(1234.5)
			writer.i64(123456789)
			encoded_by_locale.append(bytes(writer.data))
		assert encoded_by_locale[0] == encoded_by_locale[1]
	finally:
		locale.setlocale(locale.LC_NUMERIC, original_locale)

	changed = copy.deepcopy(data)
	changed["result"]["candidates"][0]["configurations"][0]["transformation"]["transformedSignal"]["values"][0] += 0.125
	assert numerical_identity(changed) != baseline["numericalResult"]
	changed = copy.deepcopy(data)
	changed["result"]["candidates"][0]["configurations"][0]["transformation"]["transformedSignal"]["sourceMappings"][0]["numericalCoordinate"] += 1
	assert numerical_identity(changed) != baseline["numericalResult"]
	changed = copy.deepcopy(data)
	changed["result"]["coverage"]["primaryRealizedOriginCount"] += 1
	assert content_identity(changed, baseline["executionPolicy"], baseline["numericalResult"]) != baseline["resultContent"]
	changed = copy.deepcopy(data)
	changed["result"]["candidates"][0]["configurations"][0]["status"] = "Failed"
	assert numerical_identity(changed) != baseline["numericalResult"]
	assert content_identity(changed, baseline["executionPolicy"], baseline["numericalResult"]) != baseline["resultContent"]
	for field in ("runtimeDescription", "processArchitecture", "operatingSystemArchitecture"):
		changed = copy.deepcopy(data)
		changed["result"]["dependencyEvidence"][field] += "-mutated"
		assert numerical_identity(changed) != baseline["numericalResult"]
	changed = copy.deepcopy(data)
	changed["result"]["operationalRunIdentity"] = "different-run-id"
	assert verify_without_asserting(data, changed) == baseline
	changed = copy.deepcopy(data)
	changed["result"]["operationalStartedAtUtc"] = "2030-01-02T03:04:05.0000000+00:00"
	changed["result"]["operationalCompletedAtUtc"] = "2030-01-02T03:04:06.0000000+00:00"
	changed["result"]["operationalElapsedMilliseconds"] = 987.654
	assert verify_without_asserting(data, changed) == baseline
	changed = copy.deepcopy(data)
	changed["result"]["dependencyEvidence"]["coreAssembly"]["location"] += "-different-path"
	changed["result"]["dependencyEvidence"]["signalProcessingAssembly"]["location"] += "-different-path"
	assert verify_without_asserting(data, changed) == baseline

	for field, value in (
		("absoluteTolerance", data["specification"]["numericSettings"]["absoluteTolerance"] * 2.0),
		("relativeTolerance", data["specification"]["numericSettings"]["relativeTolerance"] * 2.0),
		("randomSeed", 12345),
		("missingValuePolicyIdentifier", "mutated-missing-policy"),
		("infiniteValuePolicyIdentifier", "mutated-infinite-policy"),
	):
		changed = copy.deepcopy(data)
		changed["specification"]["numericSettings"][field] = value
		assert numerical_identity(changed) != baseline["numericalResult"], f"numerical setting {field} was not identity-sensitive"
		assert policy_identity(changed) != baseline["executionPolicy"], f"numerical setting {field} was not policy-sensitive"

	changed = copy.deepcopy(data)
	changed["limits"]["maximumConfigurationAttempts"] += 1
	changed_policy = policy_identity(changed)
	assert changed_policy != baseline["executionPolicy"]
	assert numerical_identity(changed) == baseline["numericalResult"]
	assert content_identity(changed, changed_policy, baseline["numericalResult"]) != baseline["resultContent"]


def verify_without_asserting(original: dict[str, Any], changed: dict[str, Any]) -> dict[str, str]:
	del original
	policy = policy_identity(changed)
	numerical = numerical_identity(changed)
	return {
		"executionPolicy": policy,
		"numericalResult": numerical,
		"resultContent": content_identity(changed, policy, numerical),
	}


def main() -> int:
	parser = argparse.ArgumentParser()
	parser.add_argument("fixture_json", type=Path)
	args = parser.parse_args()
	data = json.loads(args.fixture_json.read_text(encoding="utf-8"))
	vectors = verify(data)
	self_checks(data, vectors)
	for name, value in vectors.items():
		print(f"{name}={value}")
	print("Production-generated populated identity vectors match the frozen known answers.")
	print("Independent reference-encoder canonicalization, exclusion, and sensitivity mutations passed; these mutations do not test production identity behavior.")
	return 0


if __name__ == "__main__":
	try:
		raise SystemExit(main())
	except Exception as error:
		print(f"A2.1.2.1d identity reference failure: {error}", file=sys.stderr)
		raise
