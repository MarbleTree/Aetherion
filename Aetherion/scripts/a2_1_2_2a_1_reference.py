#!/usr/bin/env python3
"""Independent A2.1.2.2a.1 identity oracle; standard library only.

The compact reference fixture uses a 2024-01-02 origin, a three-session
resolved schedule, the fixed 4x4 window/transformation matrix, generated
source-row/date/value mappings, and one expected key per support example.
``--self-check`` compares canonical encodings with frozen values. No Aetherion
or TensorSpace code is imported or executed.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import re
from datetime import date, timedelta
from decimal import Decimal
from typing import Any

CONFIG_SCHEMA = "aetherion.a2.window-sensitivity-configuration.v1"
SPEC_SCHEMA = "aetherion.a2.window-sensitivity-specification.v1"
FITTING_SCHEMA = "aetherion.a2.window-fitting-support.v1"
WARMUP_SCHEMA = "aetherion.a2.window-warmup-support.v1"
SUPPORT_SCHEMA = "aetherion.a2.window-common-support.v1"
POPULATION_SCHEMA = "aetherion.a2.window-sensitivity-population.v1"
PREFLIGHT_SCHEMA = "aetherion.a2.window-sensitivity-preflight.v1"
MATRIX_SCHEMA = "aetherion.a2.window-sensitivity-matrix.v1"
DOMAINS = ("levels", "residuals", "first-differences", "second-differences")
DOMAIN_ENUMS = {
	"levels": "Levels",
	"residuals": "EndpointAlignedResiduals",
	"first-differences": "FirstDifferences",
	"second-differences": "SecondDifferences",
}
WINDOWS = (("W01", "RollingObservationCount", 63),
		   ("W02", "RollingObservationCount", 126),
		   ("W03", "RollingObservationCount", 252),
		   ("W04", "ExpandingHistory", None))
TRANSFORMS = (("E01", "Identity", None, 0),
			  ("E02", "TrailingSimpleMovingAverage", 2, 1),
			  ("E03", "TrailingSimpleMovingAverage", 3, 2),
			  ("E04", "TrailingSimpleMovingAverage", 5, 4))


def compact_json(value: Any) -> str:
	"""Match the source encoder's insertion order, UTF-8, and compact JSON."""
	def encode(item: Any) -> str:
		if item is None:
			return "null"
		if item is True:
			return "true"
		if item is False:
			return "false"
		if isinstance(item, str):
			return json.dumps(item, ensure_ascii=False, separators=(",", ":"))
		if isinstance(item, Decimal):
			if not item:
				return "0"
			return format(item.normalize(), "f")
		if isinstance(item, int):
			return str(item)
		if isinstance(item, float):
			if not (item == item and abs(item) != float("inf")):
				raise ValueError("non-finite binary64 values are not canonical JSON")
			raw = repr(item).replace("e", "E")
			return re.sub(r"E([+-])(\d+)", lambda m: "E" + m.group(1) + m.group(2).zfill(2), raw)
		if isinstance(item, (list, tuple)):
			return "[" + ",".join(encode(element) for element in item) + "]"
		if isinstance(item, dict):
			return "{" + ",".join(encode(str(key)) + ":" + encode(val) for key, val in item.items()) + "}"
		raise TypeError(f"unsupported canonical JSON value: {type(item).__name__}")

	return encode(value)


def identity(schema: str, payload: dict[str, Any]) -> str:
	digest = hashlib.sha256(compact_json(payload).encode("utf-8", errors="strict")).hexdigest()
	return f"{schema}:{digest}"


def transformation_identity(method: str, size: int | None) -> str:
	canonical = "\n".join(("aetherion.signal-transformation-configuration.v1", "1.0", method,
						   str(size) if size is not None else "none"))
	return "aetherion.signal-transformation-configuration.v1:" + hashlib.sha256(canonical.encode()).hexdigest()


def matrix() -> list[dict[str, Any]]:
	result = []
	for wid, policy, count in WINDOWS:
		for eid, method, size, warmup in TRANSFORMS:
			config_id = identity(CONFIG_SCHEMA, {
				"schema": CONFIG_SCHEMA,
				"matrix": MATRIX_SCHEMA,
				"window": {"id": wid, "policy": policy, "fittingCount": count},
				"transformation": {"id": eid, "configurationIdentity": transformation_identity(method, size)},
			})
			result.append({"window": wid, "policy": policy, "count": count, "id": eid,
						   "method": method, "size": size, "warmup": warmup,
						   "omitted": (size - 1) if size else 0,
						   "transformationIdentity": transformation_identity(method, size),
						   "identity": config_id})
	return result


def specification_payload(include_terminal: bool = True) -> dict[str, Any]:
	cells = matrix()
	schedule = [date(2024, 1, 2), date(2024, 1, 4)] + ([date(2024, 1, 5)] if include_terminal else [])
	return {
		"canonicalization": "a2-json-v1",
		"schema": SPEC_SCHEMA,
		"schemaVersion": 1,
		"source": {
			"importId": "import-00000000000000000000000000000000",
			"contentFingerprint": "aetherion.a1.historical-import.v1:" + "a" * 64,
			"sourceChecksum": "b" * 64,
			"instrumentId": "US:NYSE:TEST", "symbol": "TEST", "exchange": "NYSE", "currency": "USD",
			"assetType": "Equity", "sourceIdentifier": "test-source", "datasetIdentifier": "test-dataset",
			"priceBasis": "NormalizedAdjustedClose", "adjustmentPolicy": "SplitAdjusted",
			"adjustmentMethodology": None, "availabilityPolicy": "UnknownHistoricalAvailability",
			"historicalEvidenceIndependentlyVerified": False, "sourceRevision": None, "sourceRetrievedAtUtc": None,
		},
		"admission": {
			"mode": "Retrospective", "cutoffPolicy": "aetherion.a2.retrospective-null-cutoff.v1",
			"gapPolicy": "CompressEligibleObservations", "acceptQualityWarnings": True,
			"calendarIdentifier": "us-equity", "calendarVersion": "1.0", "exceptionalClosures": [],
		},
		"schedulePolicy": {"startInclusive": "2024-01-02", "endInclusive": "2024-01-05",
						   "scheduledSessionStride": 2, "sourceHistoryEndInclusive": "2024-01-05",
						   "includeTerminalScheduledOrigin": include_terminal},
		"resolvedCandidates": [{"ordinal": i, "sessionDate": d.isoformat()} for i, d in enumerate(schedule)],
		"configurationMatrix": [{"window": c["window"], "id": c["id"], "combinedIdentity": c["identity"],
								  "transformationIdentity": c["transformationIdentity"], "rollingWarmup": c["warmup"],
								  "expandingOmittedPrefix": c["omitted"]} for c in cells],
		"admissionRules": {"expandingExperimentalMinimum": 256, "rollingCountsAreExact": True,
						   "expandingHistoryIsNotCropped": True},
		"inventories": {
			"metrics": [
				"aetherion.descriptive.signal.observation-count.v1", "aetherion.descriptive.signal.minimum.v1",
				"aetherion.descriptive.signal.maximum.v1", "aetherion.descriptive.signal.mean.v1",
				"aetherion.descriptive.signal.standard-deviation.population.v1", "aetherion.descriptive.signal.net-change.v1",
				"aetherion.descriptive.signal.first-difference.v1", "aetherion.descriptive.signal.second-difference.v1",
				"aetherion.descriptive.signal.mean-absolute-first-difference.v1",
				"aetherion.descriptive.signal.mean-absolute-second-difference.v1",
				"aetherion.descriptive.signal.rms-first-difference.v1", "aetherion.descriptive.signal.rms-second-difference.v1",
				"aetherion.descriptive.residual.mean.v1", "aetherion.descriptive.residual.mean-absolute.v1",
				"aetherion.descriptive.residual.rms.v1", "aetherion.descriptive.residual.maximum-absolute.v1",
				"aetherion.descriptive.comparison.roughness-ratio.v1", "aetherion.descriptive.comparison.roughness-reduction.v1",
				"aetherion.descriptive.comparison.net-change-difference.v1",
				"aetherion.descriptive.comparison.first-difference-direction-agreement.v1",
				"aetherion.descriptive.window-sensitivity.full-window.signed-difference.v1",
				"aetherion.descriptive.window-sensitivity.common-coordinate.signed-difference.v1",
			],
			"comparisonFamilies": ["C01", "C02", "C03"], "populationKeys": population_keys(),
			"supportDomains": ["levels", "endpoint-aligned-residuals", "first-differences", "second-differences"],
			"supportMatching": "verified-source-endpoint-and-ordered-stencil-identity-v1",
		},
		"numericContext": {"seed": 17, "absoluteTolerance": 1e-10, "relativeTolerance": 1e-8,
						   "missingValuePolicy": "tensorspace.core.data.missing-value-policy.reject-missing.v1",
						   "infiniteValuePolicy": "tensorspace.core.data.infinite-value-policy.reject-infinity.v1"},
		"executionPolicy": {
			"identifier": "aetherion.a2.window-sensitivity-deterministic-execution.v1",
			"candidateOrder": "scheduled-date-then-scheduled-ordinal", "cellOrder": "window-major-then-transformation-major",
			"parallelism": 1,
			"operationBudget": {"maximumWorkUnits": 10000, "maximumMemoryBytes": 2097152,
								"maximumExecutionMilliseconds": 1000},
			"diagnosticReferenceLimit": 100000, "warningReferenceLimit": 1000000,
		},
		"dependency": {"sourceCommit": "499e2dff34637386bdea82663d0871fe08fe6392",
					   "corePackage": "TensorSpace.Core/1.0.0",
					   "signalProcessingPackage": "TensorSpace.SignalProcessing/1.0.0"},
		"resources": {
			"maximumCandidateOrigins": 3, "maximumExpandingFittingObservations": 600,
			"maximumConfigurationRecords": 48, "maximumFittingSnapshots": 1024,
			"maximumFittingMappingValueEntries": 266496, "maximumWarmupMappingValueEntries": 5376,
			"maximumOriginPopulationRecords": 14592, "maximumExpectedSupportStates": 22528,
			"maximumExpectedSupportOperandOccurrences": 12609536, "maximumDiagnosticReferenceOccurrences": 100000,
			"maximumWarningReferenceOccurrences": 1000000, "maximumScheduledSessions": 25000,
			"maximumCalendarDateTraversal": 36600, "maximumPreparedObservations": 100000,
			"maximumTemporaryPreparationMappingValueEntries": 1071360,
		},
	}


def population_keys() -> list[str]:
	keys = [f"P-IND-{w[0]}-{t[0]}" for w in WINDOWS for t in TRANSFORMS]
	keys += [f"P-C01-{w[0]}-FOURWAY" for w in WINDOWS]
	keys += [f"P-C01-{w[0]}-E01-{t[0]}" for w in WINDOWS for t in TRANSFORMS[1:]]
	keys += [f"P-C02-{w}-W02-{t[0]}" for w in ("W01", "W03", "W04") for t in TRANSFORMS]
	keys += [f"P-C03-{w}-W02-{t[0]}" for w in ("W01", "W03", "W04") for t in TRANSFORMS]
	return keys + ["P-MATRIX16-REALIZED"]


def support_keys() -> list[tuple[str, str, list[int]]]:
	entries = []
	for wid, _, _ in WINDOWS:
		wi = int(wid[-1]) - 1
		for ti, (eid, _, _, _) in enumerate(TRANSFORMS[1:], start=1):
			for domain in DOMAINS[:3]:
				entries.append((f"C01-{wid}-E01-{eid}-{domain}", "C01Pair", [wi * 4, wi * 4 + ti]))
	for wid in ("W01", "W03", "W04"):
		wi = int(wid[-1]) - 1
		for ti, (eid, _, _, _) in enumerate(TRANSFORMS):
			for domain in DOMAINS:
				entries.append((f"C03-{wid}-W02-{eid}-{domain}", "C03Pair", [wi * 4 + ti, 4 + ti]))
	for domain in DOMAINS:
		entries.append((f"ALL16-{domain}", "Complete16Matrix", list(range(16))))
	return entries


def support_domain(key: str) -> str:
	return next(domain for domain in DOMAINS if key.endswith("-" + domain))


def iso_utc(day: date, hour: int = 20, minute: int = 0) -> str:
	return f"{day.isoformat()}T{hour:02d}:{minute:02d}:00.0000000Z"


def mapping_evidence(row: int, day: date, available: str | None,
					 revision: str | None, evidence: str) -> dict[str, Any]:
	return {"sourceRow": row, "sessionDate": day.isoformat(), "availableAtUtc": available,
			"providerRevision": revision, "availabilityEvidence": evidence}


def operand(config: int, result_local: int, transformed_local: int, fitting_relative: int,
			eval_coordinate: Decimal | int, causal_coordinate: int, mapping: dict[str, Any]) -> dict[str, Any]:
	return {
		"configurationIndex": config,
		"expectedResultSeriesLocalIndex": result_local,
		"transformedValueOperandLocalIndex": transformed_local,
		"fittingRelativeCoordinate": fitting_relative,
		"expectedNumericalEvaluationCoordinate": eval_coordinate,
		"expectedAvailabilityCoordinate": causal_coordinate,
		**mapping,
	}


def support_identity(key: str, role: str, domain: str, configs: list[int], state: str,
					 unavailable: str | None, points: list[dict[str, Any]]) -> str:
	return identity(SUPPORT_SCHEMA, {
		"schema": SUPPORT_SCHEMA, "key": key, "role": role, "domain": DOMAIN_ENUMS[domain],
		"configurations": configs, "state": state, "unavailableReason": unavailable, "keys": points,
	})


def points_for(key: str, role: str, domain: str, configs: list[int], gap: bool = False,
			   strict_delayed: bool = False) -> list[dict[str, Any]]:
	endpoint = 7
	stencil_width = {
		"levels": 1, "residuals": 1, "first-differences": 2, "second-differences": 3,
	}[domain]
	result_local = endpoint - stencil_width + 1
	eval_domain: Decimal | int = {
		"levels": endpoint, "residuals": endpoint,
		"first-differences": Decimal(endpoint) - Decimal("0.5"),
		"second-differences": endpoint - 1,
	}[domain]
	points = []
	source_keys = (("source:2024-02-01:7", "source:2024-02-04:10") if gap else
				   ("source:2024-02-01:7", "source:2024-02-02:8"))
	for pindex, source_key in enumerate(source_keys):
		ops = []
		for config in configs:
			gap_offset = 2 if gap and pindex else 0
			date_value = date(2024, 2, 1) + timedelta(days=endpoint + pindex + gap_offset)
			row = (100 if gap else 1) + endpoint + pindex + gap_offset
			evidence = "AvailableByCutoff" if role == "C03Pair" or strict_delayed else "RetrospectiveAvailabilityKnown"
			available_date = date_value + timedelta(days=1 if strict_delayed else 0)
			available = iso_utc(available_date, 1 if strict_delayed else (21 if evidence == "AvailableByCutoff" else 20))
			for tap in range(stencil_width):
				transformed_local = result_local + tap
				fitting_coordinate = transformed_local
				source_date = date_value - timedelta(days=endpoint - transformed_local)
				ops.append(operand(config, result_local, transformed_local, fitting_coordinate, eval_domain,
								   endpoint, mapping_evidence(row - (endpoint - transformed_local), source_date, available,
																"rev-delayed" if evidence == "AvailableByCutoff" else None,
																evidence)))
		points.append({"key": source_key, "operands": ops})
	return points


def fitting_identity(window_index: int, strict_delayed: bool = False, compressed_gap: bool = False) -> str:
	wid, policy, requested = WINDOWS[window_index]
	count = requested if requested is not None else 256
	start = date(2023, 1, 3)
	evidence = "AvailableByCutoff" if strict_delayed else "RetrospectiveAvailabilityKnown"
	metadata = {
		"importId": "import-00000000000000000000000000000000",
		"importFingerprint": "aetherion.a1.historical-import.v1:" + "a" * 64,
		"sourceChecksum": "b" * 64, "sourceIdentifier": "test-source", "datasetIdentifier": "test-dataset",
		"providerRevisionIdentifier": "rev-delayed" if strict_delayed else "provider-r1",
		"sourceRetrievedAtUtc": iso_utc(date(2024, 1, 1)), "instrumentId": "US:NYSE:TEST", "symbol": "TEST",
		"exchange": "NYSE", "currency": "USD", "assetType": "Equity", "priceBasis": "NormalizedAdjustedClose",
		"adjustmentPolicy": "SplitAdjusted", "adjustmentMethodology": None,
		"availabilityPolicy": "VerifiedHistoricalAvailability", "declaredMarket": "NYSE",
		"declaredTimeZoneId": "America/New_York", "historicalEvidenceIndependentlyVerified": True,
		"calendarIdentifier": "us-equity", "calendarVersion": "1.0", "exceptionalClosures": [],
		"admissionMode": "StrictPointInTime" if strict_delayed else "Retrospective",
		"gapPolicy": "CompressEligibleObservations" if compressed_gap else "Reject",
		"origin": "2024-01-02", "cutoffUtc": "2024-01-02T21:00:00.0000000Z" if strict_delayed else None,
		"fittingCount": count, "fittingStart": start.isoformat(),
	}
	rows = []
	for i in range(count):
		d = start + timedelta(days=i + (1 if compressed_gap and i >= 10 else 0))
		coord = i
		row = i + 1 + (1 if compressed_gap and i >= 10 else 0)
		available = iso_utc(d + timedelta(days=1) if strict_delayed else d, 1 if strict_delayed else 21)
		evidence_i = evidence
		if not strict_delayed:
			evidence_i = "RetrospectiveAvailabilityKnown"
		rows.append({"coordinate": coord, "sourceRow": row, "date": d.isoformat(),
					 "value": Decimal("100.00") + Decimal(i) / Decimal(10),
					 "availableAtUtc": available, "providerRevision": "rev-delayed" if strict_delayed else "provider-r1",
					 "availabilityEvidence": evidence_i})
	targets = [{"horizon": h, "coordinate": count + h - 1,
				"date": (start + timedelta(days=count + h - 1)).isoformat()} for h in range(1, 6)]
	return identity(FITTING_SCHEMA, {
		"schema": FITTING_SCHEMA,
		"window": {"id": wid, "policy": policy, "requestedCount": requested},
		"metadata": metadata,
		"fitting": rows,
		"targets": targets,
	})


def warmup_identity(fitting_id: str, required: int = 4) -> str:
	warmup = []
	start = date(2023, 1, 3)
	for i in range(required):
		d = start - timedelta(days=required - i)
		warmup.append({"coordinate": i - required, "sourceRow": i + 1, "date": d.isoformat(),
					   "value": Decimal("99.0") + Decimal(i) / Decimal(10),
					   "availableAtUtc": iso_utc(d, 20), "providerRevision": "provider-r1",
					   "availabilityEvidence": "RetrospectiveAvailabilityKnown"})
	return identity(WARMUP_SCHEMA, {"schema": WARMUP_SCHEMA, "fittingSupportIdentity": fitting_id,
									"warmup": warmup})


def expected_support_vectors() -> dict[str, str]:
	result = {}
	entries = support_keys()
	for key, role, configs in entries:
		domain = support_domain(key)
		result[key] = support_identity(key, role, domain, configs, "Available", None,
									   points_for(key, role, domain, configs))
	key = "C01-W01-E01-E02-levels"
	result["defined-empty"] = support_identity(key, "C01Pair", "levels", [0, 1], "DefinedEmpty", None, [])
	result["unavailable"] = support_identity(key, "C01Pair", "levels", [0, 1], "Unavailable",
											   "required_configuration_ineligible", [])
	result["compressed-gap"] = support_identity(key, "C01Pair", "levels", [0, 1], "Available", None,
												  points_for(key, "C01Pair", "levels", [0, 1], gap=True))
	result["strict-delayed"] = support_identity(key, "C01Pair", "levels", [0, 1], "Available", None,
												  points_for(key, "C01Pair", "levels", [0, 1], strict_delayed=True))
	omitted_key = "C01-W04-E01-E04-levels-omitted-prefix"
	omitted_mapping = mapping_evidence(5, date(2023, 1, 7), "2023-01-08T01:00:00.0000000Z",
									   "provider-r1", "RetrospectiveAvailabilityKnown")
	omitted_point = [{"key": "source:2023-01-07:5", "operands": [
		operand(12, 0, 0, 4, 4, 4, omitted_mapping),
		operand(15, 0, 0, 4, 4, 4, omitted_mapping),
	]}]
	result["expanding-omitted-prefix"] = support_identity(
		omitted_key, "C01Pair", "levels", [12, 15], "Available", None, omitted_point)
	return result


def preflight_identity(spec_id: str, supports: dict[str, str]) -> str:
	cells = []
	for c in matrix():
		wi = int(c["window"][-1]) - 1
		fitting_id = fitting_identity(wi)
		cells.append({"configuration": c["identity"], "status": "Eligible", "preparationStatus": "prepared",
					  "exclusion": None, "admittedCount": (c["count"] if c["count"] is not None else 256),
					  "fittingSupportIdentity": fitting_id,
					  "warmupSupportIdentity": warmup_identity(fitting_id, c["warmup"] if wi < 3 else 0),
					  "expectedOutputLength": (c["count"] if c["count"] is not None else 256) - c["omitted"],
					  "omittedPrefix": c["omitted"], "diagnosticsTruncated": False,
					  "warningsTruncated": False, "diagnostics": [], "warnings": []})
	populations = [{"key": k, "eligible": True} for k in population_keys()]
	all_supports = []
	for key, _, _ in support_keys():
		all_supports.append({"key": key, "identity": supports[key]})
	candidate = {"ordinal": 0, "date": "2024-01-02", "cutoffUtc": None, "cells": cells,
				 "populations": populations, "expectedSupports": all_supports}
	support_points = sum(
		len(points)
		for key, role, configs in support_keys()
		for points in (points_for(key, role, support_domain(key), configs),)
	)
	support_operands = sum(
		sum(len(point["operands"]) for point in points)
		for key, role, configs in support_keys()
		for points in (points_for(key, role, support_domain(key), configs),)
	)
	retention = {"candidateRecords": 1, "configurationRecords": 16, "fittingSnapshots": 4,
				 "fittingMappingValueEntries": 697, "warmupMappingValueEntries": 21,
				 "originPopulationRecords": 57, "expectedSupportStates": 88,
				 "fittingSnapshotReferences": 16, "fittingDecimalValueEntries": 697,
				 "fittingSourceMappingReferences": 697, "warmupDecimalValueEntries": 21,
				 "warmupSourceMappingReferences": 21, "prospectiveTargetMappingReferences": 20,
				 "expectedSupportPointObjects": support_points, "expectedSupportKeyReferences": support_points,
				 "expectedSupportOperandOccurrences": support_operands,
				 "expectedSupportSourceMappingReferences": support_operands,
				 "expectedSupportConfigurationIndexReferences": support_operands,
				 "diagnosticReferenceOccurrences": 0, "warningReferenceOccurrences": 0,
				 "temporaryPreparationMappingValueEntries": 2809,
				 "temporaryPreparationDecimalValueEntries": 2809,
				 "temporaryPreparationSourceMappingReferences": 2809,
				 "temporarySupportIndexOperandOccurrences": 0}
	return identity(PREFLIGHT_SCHEMA, {"schema": PREFLIGHT_SCHEMA, "specificationIdentity": spec_id,
									  "candidates": [candidate], "expectedRetention": retention,
									  "actualRetention": retention})


# Frozen independent known answers. Deliberately separate from generation inputs.
EXPECTED: dict[str, str] = {
	"configuration.W01-E01": "aetherion.a2.window-sensitivity-configuration.v1:9c1d04d1884137f1023c72f27c1f3e811e96c86f99626399c53986e1003a0338",
	"configuration.W01-E02": "aetherion.a2.window-sensitivity-configuration.v1:b48a94b54e489ac9e15ee449dc093f072fbd6ad0d526ac882a284f45ef71b1e5",
	"configuration.W01-E03": "aetherion.a2.window-sensitivity-configuration.v1:a172b61c41d4a296f9e782a6a3ee1f5ef8623191339db5b5daba65e075987c59",
	"configuration.W01-E04": "aetherion.a2.window-sensitivity-configuration.v1:9990c122dc6a62da3088cf6e29d4d1ef4a2353130b2f15d832614a8235b5bf1a",
	"configuration.W02-E01": "aetherion.a2.window-sensitivity-configuration.v1:3590fd77f41976c81f57a6d15bd45e1ff2ed16319ed832736f994a57f5f71996",
	"configuration.W02-E02": "aetherion.a2.window-sensitivity-configuration.v1:fbc0d78f3a7b1cb5e606d53bf624b588728b497c9d1fc4aa756e4da38d14f54e",
	"configuration.W02-E03": "aetherion.a2.window-sensitivity-configuration.v1:4c5b476de801038d862a85c6f78c2a0f7313645238d17fc06530c7a75ca92961",
	"configuration.W02-E04": "aetherion.a2.window-sensitivity-configuration.v1:085aa9f4ba3caa65ef144267e424edbe8e3057381c59932847d7c214ba7be2e5",
	"configuration.W03-E01": "aetherion.a2.window-sensitivity-configuration.v1:9215816edd317cb90dd4c562bf3839d683c538bcfe96c2db4dc5a81dc059110b",
	"configuration.W03-E02": "aetherion.a2.window-sensitivity-configuration.v1:9492e4acc255e2496940b3697331cc77347d9adf27c7899d274300bad42d310e",
	"configuration.W03-E03": "aetherion.a2.window-sensitivity-configuration.v1:45fc1eb6ec6a8272beccf70cec3539054d8d7e2ea8fd98e7df92da404ada1f54",
	"configuration.W03-E04": "aetherion.a2.window-sensitivity-configuration.v1:5988d8f0f75a63ad0d0bc2cf4fb0f51db7ff95e1a7ad868076ac5e8d87690b9f",
	"configuration.W04-E01": "aetherion.a2.window-sensitivity-configuration.v1:352419f0c97bcbe485587e8639b290de81aa3e1e7a959f129a18ffb5d514ddb9",
	"configuration.W04-E02": "aetherion.a2.window-sensitivity-configuration.v1:8aa249959f0ae4df383a6f84ec2cdb3c89aefc5a0619163bf4b0ad44ecb3c9c0",
	"configuration.W04-E03": "aetherion.a2.window-sensitivity-configuration.v1:61d7fc31374abd0dc7277111ef742c5ab9e593c570a2718098294fd6e27193f0",
	"configuration.W04-E04": "aetherion.a2.window-sensitivity-configuration.v1:418580417afc48542ee5cb8bb5e615da34dda426df13e2c7e9d51446945f0116",
	"specification.resolved": "aetherion.a2.window-sensitivity-specification.v1:0f8e68a91e99466cafc9c3cd09c0c4f1d46b8a8aedf8fe8145acbe59da88db67",
	"specification.without-terminal": "aetherion.a2.window-sensitivity-specification.v1:507451792c762bc63da299caaa3769f957d1fe2188bfcf05e22c15c40eb2e05e",
	"population.matrix16": "aetherion.a2.window-sensitivity-population.v1:f8f15ab0775d16ac634993a0d3e740344390b76762cc3ed20328c03e39c68005",
	"fitting.W01": "aetherion.a2.window-fitting-support.v1:3a88e68488257b2c9815bb37bfbf0d4ec645657440469033c1369150867dd4f8",
	"fitting.W02": "aetherion.a2.window-fitting-support.v1:e6e36675aaea36cca235b0a5c61baf013d47789a8bce88d5e9bb128ca815d934",
	"fitting.W03": "aetherion.a2.window-fitting-support.v1:4c38a92f31152eb053b9c81742cbc197c3e7090fbaed0bf21897e86447a6c0f2",
	"fitting.W04": "aetherion.a2.window-fitting-support.v1:6842e9c68e969d6ad52d681e45ed6e2b6bab8da7dd3718f3666766f4fa0438d0",
	"fitting.strict-delayed-W02": "aetherion.a2.window-fitting-support.v1:f49e30c250bc8f8fb4298b3c0ca658dcca74c335f51eb2dac9cd18a80c41f38b",
	"fitting.compressed-gap-W02": "aetherion.a2.window-fitting-support.v1:cc3e9520b06b4780c099b2731b4fac003746e06d6b6ac56576f8861083afdabb",
	"warmup.W03-E04": "aetherion.a2.window-warmup-support.v1:dc24557a44d079a12a60c782857f7d9ac6875395120c1e0f55f8468504c126bd",
	"preflight.completed": "aetherion.a2.window-sensitivity-preflight.v1:cb3ee7bb6cb04f6d06525c02093707635791f1cec63b258b870d4233e4150b58",
	"support.C01-W01-E01-E02-levels": "aetherion.a2.window-common-support.v1:c0b6148b2a0f5594caffb5407397ef71716c9e785d0d90aeecd8a1e69517ed35",
	"support.C01-W01-E01-E02-residuals": "aetherion.a2.window-common-support.v1:dfa4ac79a93e2ec05ca1927f6d44bb97c60e581010f96ac4f08d041dfee90b38",
	"support.C01-W01-E01-E02-first-differences": "aetherion.a2.window-common-support.v1:3fcc9487016b8365d8993a197f956554b9e3704767771248792ef74888a99364",
	"support.C03-W01-W02-E01-levels": "aetherion.a2.window-common-support.v1:8999e63a32f7ec7f15c8ab6af085c624b4a9de3b91c776283805cc785763a93d",
	"support.C03-W01-W02-E01-residuals": "aetherion.a2.window-common-support.v1:447426cb83f136fde373802a4ef10f12d5b00d6cff9d409b39299c04a66f4b2b",
	"support.C03-W01-W02-E01-first-differences": "aetherion.a2.window-common-support.v1:80e4c92c5a27431cb29a57a5a88d98b25dba3486c16d05686304d740348544e6",
	"support.C03-W01-W02-E01-second-differences": "aetherion.a2.window-common-support.v1:40a9ed85f8659e291870f2ae5c5fa8d954e70106fa995ffcea6312089be78421",
	"support.ALL16-levels": "aetherion.a2.window-common-support.v1:a2a467a31953f9d86ef402c4a85fd5eb37e9270c6258bfcc5b393c66018271c8",
	"support.ALL16-residuals": "aetherion.a2.window-common-support.v1:b78c57e159ab53e194466b8441835b2bd819bf2849e68b21f3fc527bea98a3af",
	"support.ALL16-first-differences": "aetherion.a2.window-common-support.v1:0149f2c31857284e4f21a0b1d61c8e78b7bf6c6e0811c6f1bb3bd5d844856e8e",
	"support.ALL16-second-differences": "aetherion.a2.window-common-support.v1:30de21997cb37fee66446938fdb109015f7a0360ca4ac5b28fa0d44734c8549f",
	"support.defined-empty": "aetherion.a2.window-common-support.v1:e8cad00f8f6249c2607f78ad36c3ea395c0329ca29bc0a6132be479a92fe0677",
	"support.unavailable": "aetherion.a2.window-common-support.v1:0e6fe3c598677646d1ae047a2016be15bf9aa31bcb3c2269de1e557608348b21",
	"support.compressed-gap": "aetherion.a2.window-common-support.v1:5dd89f4d1edd8e08a99b4c172cc1b0fd74cf778e7200e1420362b4cdee83c59e",
	"support.strict-delayed": "aetherion.a2.window-common-support.v1:11166191da0715f36e22f1c72c0d990b7ce1f4fd13713e483badc32156e3f73a",
	"support.expanding-omitted-prefix": "aetherion.a2.window-common-support.v1:dc13b1bdcca72cecc159a2e4cdddd029f59832a251a5b27b61907bf55f112e40",
}


def vectors() -> dict[str, str]:
	configs = matrix()
	spec = identity(SPEC_SCHEMA, specification_payload())
	without_terminal = identity(SPEC_SCHEMA, specification_payload(False))
	fit_ids = [fitting_identity(i) for i in range(4)]
	strict_fit = fitting_identity(1, strict_delayed=True)
	gap_fit = fitting_identity(1, compressed_gap=True)
	supports = expected_support_vectors()
	result = {f"configuration.{c['window']}-{c['id']}": c["identity"] for c in configs}
	result.update({"specification.resolved": spec, "specification.without-terminal": without_terminal,
				   "population.matrix16": identity(POPULATION_SCHEMA, {
					   "schema": POPULATION_SCHEMA, "specificationIdentity": spec, "candidateOrdinal": 0,
					   "candidateSession": "2024-01-02", "populationKey": "P-MATRIX16-REALIZED",
					   "expectedEligible": True}),
				   "fitting.W01": fit_ids[0], "fitting.W02": fit_ids[1],
				   "fitting.W03": fit_ids[2], "fitting.W04": fit_ids[3],
				   "fitting.strict-delayed-W02": strict_fit, "fitting.compressed-gap-W02": gap_fit,
				   "warmup.W03-E04": warmup_identity(fit_ids[2]),
				   "preflight.completed": preflight_identity(spec, supports)})
	result.update({f"support.{k}": v for k, v in supports.items()})
	return result


def self_check(print_vectors: bool = False) -> int:
	actual = vectors()
	if print_vectors:
		for name, value in actual.items():
			print(f'{name} = "{value}"')
		return 0
	if not EXPECTED:
		print("ERROR: frozen EXPECTED vector table is empty; run --print-vectors during maintenance.")
		return 2
	failures = []
	for name, expected in EXPECTED.items():
		found = actual.get(name)
		if found != expected:
			failures.append((name, expected, found))
	if failures:
		for name, expected, found in failures:
			print(f"FAIL {name}: expected {expected}; computed {found}")
		return 1
	assert len([name for name in actual if name.startswith("configuration.")]) == 16
	assert len([name for name in actual if name.startswith("support.C01-")]) == 36
	assert len([name for name in actual if name.startswith("support.C03-")]) == 48
	assert len([name for name in actual if name.startswith("support.ALL16-")]) == 4
	assert len(set(actual[f"fitting.{w}"] for w in ("W01", "W02", "W03", "W04"))) == 4
	assert actual["specification.resolved"] != actual["specification.without-terminal"]
	configs = matrix()
	assert configs[2]["transformationIdentity"] == configs[10]["transformationIdentity"]
	assert configs[2]["identity"] != configs[10]["identity"]
	assert len(support_keys()) == 88
	first_difference_operand = points_for("fixture", "C01Pair", "first-differences", [0])[0]["operands"][0]
	assert first_difference_operand["expectedResultSeriesLocalIndex"] == 6
	assert first_difference_operand["transformedValueOperandLocalIndex"] == 6
	assert first_difference_operand["expectedNumericalEvaluationCoordinate"] == Decimal("6.5")
	assert first_difference_operand["expectedAvailabilityCoordinate"] == 7
	second_stencil_operand = points_for("fixture", "C01Pair", "first-differences", [0])[0]["operands"][1]
	assert second_stencil_operand["expectedResultSeriesLocalIndex"] == 6
	assert second_stencil_operand["transformedValueOperandLocalIndex"] == 7
	assert second_stencil_operand["fittingRelativeCoordinate"] == 7
	assert second_stencil_operand["expectedNumericalEvaluationCoordinate"] == Decimal("6.5")
	assert second_stencil_operand["expectedAvailabilityCoordinate"] == 7
	omitted_operand = expected_support_vectors()["expanding-omitted-prefix"]
	assert omitted_operand == actual["support.expanding-omitted-prefix"]
	print(f"PASS: {len(EXPECTED)} frozen identities; 16 configurations, 88 populated supports, and all requested sensitivity checks.")
	return 0


def main() -> int:
	parser = argparse.ArgumentParser(description=__doc__)
	mode = parser.add_mutually_exclusive_group(required=True)
	mode.add_argument("--self-check", action="store_true", help="compare generated identities with frozen vectors")
	mode.add_argument("--print-vectors", action="store_true", help="print generated identities for vector maintenance")
	args = parser.parse_args()
	return self_check(args.print_vectors)


if __name__ == "__main__":
	raise SystemExit(main())
