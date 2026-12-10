#!/usr/bin/env python3
"""Research-only descriptive characterization of accepted CP2.3 signal evidence."""

from __future__ import annotations

import argparse
import cmath
import csv
import datetime as dt
import gzip
import hashlib
import json
import math
import os
import platform
import shutil
import subprocess
import sys
import tempfile
import time
from collections import Counter, defaultdict
from decimal import Decimal, ROUND_HALF_EVEN
from pathlib import Path, PurePosixPath

REPO_ROOT = Path(__file__).resolve().parents[3]
RESEARCH_DIR = Path(__file__).resolve().parent
CP1_DIR = REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1"
CP2_1_DIR = REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP2_1"
CP2_1_R1_DIR = REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP2_1_R1"
CP2_2_DIR = REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP2_2" / "analysis_v1"
EXPECTATIONS_PATH = "Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_3/PREDECLARED_EXPECTATIONS_V1.md"
EXPECTATIONS_REVISION = "cff0aa55bf0f86c650c5b86aad8031987c25abc8"
SCHEMA = "aetherion.a2.long-history-cp2-3-mixed-irregular-manifest.v1"
IDENTITY_SCHEMA = "aetherion.a2.long-history-cp2-3-mixed-irregular.v1"
ACCEPTED_CP2_3_IDENTITY = "aetherion.a2.long-history-cp2-3-mixed-irregular.v1:d5468b79589d70571e23d56bf85b145a95f9b52a0cf8cbcc60f3993d628b870b"
ACCEPTED_CP2_3_MANIFEST_SHA256 = "b5d856577d2f50183a5c2b307547860a7fde9b2a2175de2ca2cd7058dd8c535e"
ORIGINAL_IDENTITY = "aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118"
D11_IDENTITY = "aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d"
CP2_1_IDENTITY = "aetherion.a2.long-history-cp2-1-analysis.v1:0af4b0e013bbde31874d991dd4f9bce946305237d22c6bc98eb19ad045835c98"
CP2_1_R1_IDENTITY = "aetherion.a2.long-history-cp2-1-refinement.v1:1b5de3c934c663904521445609d9308206979f6400e63398a02e1a365002991e"
CP2_2_IDENTITY = "aetherion.a2.long-history-cp2-2-local-dynamics.v1:251c584b7d514a948a2e56cdabf406d6f3215d37c345dd871c29fec590100364"
CP2_2_R1_IDENTITY = "aetherion.a2.long-history-cp2-2-refinement.v1:39b4b2b13da8852c8a2a12faecf9850ffebc2f7795be9e27093a7c8ca9a9d195"
FIXTURES = ("L10", "L11", "L12", "L13")
VARIANTS = ("baseline", "compressed-d180", "delayed-d249")
WINDOWS = ("W01", "W02", "W03", "W04")
TRANSFORMS = ("E01", "E02", "E03", "E04")
WIDTHS = {"E01": 1, "E02": 2, "E03": 3, "E04": 5}
WINDOW_LENGTHS = {"W01": 63, "W02": 126, "W03": 252, "W04": None}
TOL_ABS = 1e-10
TOL_REL = 1e-11
NULL = r"\N"
EXPECTED_TOTALS = {
	"experiments": 12, "scheduledOrigins": 276, "configurationSlots": 4416,
	"eligibleConfigurations": 3244, "attemptedConfigurations": 3244,
	"successfulConfigurations": 3244, "ineligibleConfigurations": 1172,
	"failedConfigurations": 0, "aggregateRecords": 22464,
	"aggregateOriginAssociations": 516672,
}
EXPECTED_SOURCE_MANIFEST_SHA256 = "707ed89d9c4bf32232cbe62b42bde983ab0be0258a72d4f711a8a8a22f907aaa"
EXPECTED_SOURCE_MANIFEST_BYTES = 10037842
EXPECTED_BOUND_SOURCE_MANIFEST_SHA256 = "de2cf7ed9319b7a614a9dc9ab8ffcb782683f8030aa09c27698d9ffc7bcaae65"
SOURCE_DIGESTS = {
	("L10", "baseline"): "898b8c0b7346ee70b851336f67af0ca428d92a0689e6695fb2c5c36ac32b21c1",
	("L10", "compressed-d180"): "aa862d834de69eac9d112810c0356b3a01f653afbe58c2c65965dd43c948cfb5",
	("L10", "delayed-d249"): "437efdd8468a41cda3be2fcdc288f021bda8d4218d5267c5663daa4e4c5c41a5",
	("L11", "baseline"): "ad3413a6962af02dcf6853237376f268153adaeca706578a309e73c3d0e526be",
	("L11", "compressed-d180"): "f8655a9507288461caa1f2fa1896ee0c2f5a8a10ee9029a6d94f30b285a0c76c",
	("L11", "delayed-d249"): "c3740d5effe2244e7ec1ca723e7039421b342d89605d7cc16b33396b283037d8",
	("L12", "baseline"): "0ad97b52fa9cf508883c7a286e3808469e82b28a033cba87c53e1beb7e23583c",
	("L12", "compressed-d180"): "9f0fff4fb1b7f93cbe2d86df217a0ad99459400a60c33dd5c1f22e36e5977b71",
	("L12", "delayed-d249"): "764525ea0a5628cf3bf2e7a37bedbfd4291e302f4a1f811eeefea24ad33a8144",
	("L13", "baseline"): "70613003243a66dfe36ce9edd3dd00368c305e1bde6f7b8311949e6cb8557469",
	("L13", "compressed-d180"): "78aa1c344344cb9faea6fcdb1f10ff026d747d4d1e9a9831d29951a5fb506dc9",
	("L13", "delayed-d249"): "85a83772c3067e5300c29654c83c5e4ac24d6ad6b9a8c61b4a86fabb7950d38a",
}
TABLES = {
	"D01": "D01_experiment_inventory.csv",
	"D02": "D02_origin_configuration_inventory.csv",
	"D03": "D03_descriptive_metric_observations.csv",
	"D04": "D04_transformation_comparisons.csv",
	"D05": "D05_training_window_comparisons.csv",
	"D06": "D06_common_coordinate_comparisons.csv",
	"D07": "D07_population_membership.csv",
	"D07C": "D07_population_coverage.csv",
	"D08": "D08_aggregate_evidence.csv",
	"D08A": "D08_aggregate_origin_associations.csv",
	"D10": "D10_frozen_event_annotations.csv",
}
D11_FILE = "D11_c03_agreement_predicates.csv"
REPORT_FILENAME = "A2_1_2_2A_3_3_CP2_3_MIXED_AND_IRREGULAR_SIGNALS.md"
DOMAINS = ("Levels", "EndpointAlignedResiduals", "FirstDifferences", "SecondDifferences")
COMPONENTS = ("baseline", "trend", "periodic", "irregular", "event150", "event163")
L12_EVENT_ANNOTATION_TYPE = "additive-shock"
TABLE_NAMES = (
	"scope_inventory.csv.gz", "origin_inventory.csv.gz", "configuration_inventory.csv.gz",
	"all_origin_metric_values.csv.gz", "all_origin_metric_ranges.csv.gz",
	"C01_population_associations.csv.gz", "C02_training_window_comparisons.csv.gz",
	"D06_C03_common_coordinates.csv.gz", "D07_selected_membership.csv.gz",
	"D07C_population_coverage.csv.gz", "D08_selected_aggregates.csv.gz",
	"D08A_aggregate_origin_associations.csv.gz", "D10_selected_annotations.csv.gz",
	"source_variant_mappings.csv.gz", "source_component_references.csv.gz",
	"ideal_periodic_response.csv.gz", "selected_d09_origins.csv.gz",
	"d09_selection_candidates.csv.gz", "analytical_waveform_checks.csv.gz",
	"analytical_check_summary.csv.gz", "component_decomposition.csv.gz", "component_interactions.csv.gz",
	"L12_event_response_selection.csv.gz", "L12_event_response_waveforms.csv.gz",
	"D11_selected_agreement.csv.gz", "D11_agreement_summary.csv.gz",
	"transformation_context_associations.csv.gz",
)
CHART_NAMES = (
	"source_components_by_fixture_variant.png", "terminal_transformed_levels_and_residuals.png",
	"L12_event_component_levels.png", "L12_event_component_differences.png",
	"C01_roughness_and_direction.png", "C02_window_sensitivity.png",
	"C03_common_coordinate_differences.png", "source_variant_mapping_boundaries.png",
)
TABLE_ROW_COUNTS = {
	"scope_inventory.csv.gz": 12, "origin_inventory.csv.gz": 276,
	"configuration_inventory.csv.gz": 4416, "all_origin_metric_values.csv.gz": 51904,
	"all_origin_metric_ranges.csv.gz": 3072, "C01_population_associations.csv.gz": 26496,
	"C02_training_window_comparisons.csv.gz": 46368, "D06_C03_common_coordinates.csv.gz": 26496,
	"D07_selected_membership.csv.gz": 15732, "D07C_population_coverage.csv.gz": 684,
	"D08_selected_aggregates.csv.gz": 22464, "D08A_aggregate_origin_associations.csv.gz": 516672,
	"D10_selected_annotations.csv.gz": 14, "source_variant_mappings.csv.gz": 6144,
	"source_component_references.csv.gz": 6140, "ideal_periodic_response.csv.gz": 12,
	"selected_d09_origins.csv.gz": 901, "d09_selection_candidates.csv.gz": 147,
	"analytical_waveform_checks.csv.gz": 442068, "analytical_check_summary.csv.gz": 768,
	"component_decomposition.csv.gz": 441268, "component_interactions.csv.gz": 77279,
	"L12_event_response_selection.csv.gz": 24, "L12_event_response_waveforms.csv.gz": 552,
	"D11_selected_agreement.csv.gz": 26496, "D11_agreement_summary.csv.gz": 105984,
	"transformation_context_associations.csv.gz": 832,
}
TABLE_HEADER_SHA256 = {
	"scope_inventory.csv.gz": "9b9bdb3030e880a0a569d471e7bd850a75e03907376f3f8579d74d6a67dd0cbf",
	"origin_inventory.csv.gz": "e6264b99a8d8303adaeb42e17801937987ef3c65e56615a242fe83c42c6789cf",
	"configuration_inventory.csv.gz": "caad41e31692ce86174505462425637e63d0cbabf1fc84521ee1923d40c5d5d5",
	"all_origin_metric_values.csv.gz": "bc41904200373b64d0e5b2854fcf8b36ccf7c82425b345904a9da6b2b320ab2d",
	"all_origin_metric_ranges.csv.gz": "7a07244da13090bf26dc8962250e26171a0d0a70683aad69bf42a1fb6b1132bc",
	"C01_population_associations.csv.gz": "a1924dfa928ecbaa9e050319327e67ece4146f4798d31694f91207169c859f93",
	"C02_training_window_comparisons.csv.gz": "a063188a697b1009f5d5f7f2bb75e4d10eba7afab52073f1a3c7235537e7881f",
	"D06_C03_common_coordinates.csv.gz": "1faaf0305dffb5e99eafbf6b4317e7b369d3d8bee5184a60966a88ea7e7f7aa5",
	"D07_selected_membership.csv.gz": "514f5f4dfe2e37055a1576417e2fe3d05fc7fe4a309fd68ead9e5e52c958f6cd",
	"D07C_population_coverage.csv.gz": "135654e617b337ddfbeb778102aa8141a633cf5974a8d7426203cd0c5ea37786",
	"D08_selected_aggregates.csv.gz": "6db29468f0ba7321f4bfcbcbec1e63a5660a82fb3ff136bb1adce10fbbe691ec",
	"D08A_aggregate_origin_associations.csv.gz": "42a6ee89f142cc5e048b3c4849b27a722f31c7b166326a681899602662bf39f9",
	"D10_selected_annotations.csv.gz": "570c1e2a686b6fc60ae983cef139d84683b0b947fc7e79d8be45886b48ad2429",
	"source_variant_mappings.csv.gz": "043643af7a34ae770fc23c81e69b1244f73a78522acb8242a23edf17fdc03e62",
	"source_component_references.csv.gz": "e0a6b97a577a62588b4041d87b0707d70f0ae6eff9927ca7a54abdf7ac0675f5",
	"ideal_periodic_response.csv.gz": "bd94f7a3255973322b6234c8ed24db21c8f5edf20a43ce5d5b324e54c2e0c580",
	"selected_d09_origins.csv.gz": "303d7ff006067e8de3622ebc578da981f92dde59e06c373c923c6e0cfed2bc9a",
	"d09_selection_candidates.csv.gz": "43373df166f8bdb3652692ccc825e28ba3a254d63262b657e9478ba132d45e3d",
	"analytical_waveform_checks.csv.gz": "0c46d63edd9320277c18b3d11e5fe140d760482c2f952fcc048d564f633eeecd",
	"analytical_check_summary.csv.gz": "7ebbf44453c8dd0417b5a00df2e0f35ba50e607987b7bf7120fdc07727d0abf1",
	"component_decomposition.csv.gz": "ccd2351ab647c75f2f9bdd2a32f28f733260c4959b41a416f0edec836d279857",
	"component_interactions.csv.gz": "88a117e94e13cc35b0371177f7bc95786c51c1e9374f31ed7e78d1c52d1d6f5e",
	"L12_event_response_selection.csv.gz": "4843ee1f85c60cdc0dc07635a5958ea1087ddee380bf2d0235133a16772b1ce3",
	"L12_event_response_waveforms.csv.gz": "af61ab7ed8d85a4653f500022c6e375c107b41dd51183b6131cdbb41afefa266",
	"D11_selected_agreement.csv.gz": "a4629c55f2c89e4a6bf1084412aa104c76bdf20d296f042331a061bb6716675f",
	"D11_agreement_summary.csv.gz": "3bcbba310e3f31b4ddffbde24e29de316938ad408b2d9e7ba230ebad43104cd8",
	"transformation_context_associations.csv.gz": "b30f1439368b3008f77127e62b3af9e60616a4a2a234e36fa13f5ba0f801118f",
}
CHART_SOURCES = {
	"source_components_by_fixture_variant.png": ["source_component_references.csv.gz"],
	"terminal_transformed_levels_and_residuals.png": ["analytical_waveform_checks.csv.gz"],
	"L12_event_component_levels.png": ["L12_event_response_selection.csv.gz", "L12_event_response_waveforms.csv.gz"],
	"L12_event_component_differences.png": ["L12_event_response_selection.csv.gz", "L12_event_response_waveforms.csv.gz"],
	"C01_roughness_and_direction.png": ["C01_population_associations.csv.gz"],
	"C02_window_sensitivity.png": ["C02_training_window_comparisons.csv.gz"],
	"C03_common_coordinate_differences.png": ["D06_C03_common_coordinates.csv.gz", "D11_selected_agreement.csv.gz"],
	"source_variant_mapping_boundaries.png": ["source_variant_mappings.csv.gz", "selected_d09_origins.csv.gz"],
}
IDENTITY_MATERIAL_KEYS = frozenset({
	"schema", "schemaVersion", "implementation", "analysisSchema", "expectations", "acceptedInputs",
	"selectedExperimentInventory", "selectedExperimentInventorySha256", "sourceEvidence",
	"selectedSourceIdentities", "selection", "reconciliationTotals", "tables", "charts",
	"analyticalChecks", "resources",
})
ACCEPTED_INPUT_IDENTITIES = {
	"originalExtractionIdentity": ORIGINAL_IDENTITY, "d11ExtractionIdentity": D11_IDENTITY,
	"cp2_1AnalysisIdentity": CP2_1_IDENTITY, "cp2_1R1Identity": CP2_1_R1_IDENTITY,
	"cp2_2AnalysisIdentity": CP2_2_IDENTITY, "cp2_2R1Identity": CP2_2_R1_IDENTITY,
}

sys.path.insert(0, str(REPO_ROOT / "Aetherion" / "research" / "cp2_1"))
from Aetherion.research.cp2_2 import analysis as cp2
from Aetherion.research.cp2_2 import refinement_r1 as cp22r1

extraction = cp2.extraction
cp21 = cp2.cp21


def canonical_json(value: object) -> str:
	return json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(",", ":"), allow_nan=False)


def sha256_file(path: Path) -> tuple[str, int]:
	digest = hashlib.sha256()
	size = 0
	with path.open("rb") as stream:
		for block in iter(lambda: stream.read(1024 * 1024), b""):
			digest.update(block)
			size += len(block)
	return digest.hexdigest(), size


def _git(*args: str) -> str:
	return subprocess.run(["git", *args], cwd=REPO_ROOT, check=True, text=True,
						  stdout=subprocess.PIPE, stderr=subprocess.PIPE).stdout.strip()


def _git_provenance() -> dict:
	if _git("branch", "--show-current") != "draft/A2.1.2.2a.3.3-CP2.3":
		raise ValueError("CP2.3 publication requires its authorized draft branch")
	if _git("status", "--porcelain", "--untracked-files=all"):
		raise ValueError("CP2.3 implementation must be clean and committed before outcome generation")
	expectation_commit = _git("log", "-1", "--format=%H", "--", EXPECTATIONS_PATH)
	if expectation_commit != EXPECTATIONS_REVISION:
		raise ValueError("CP2.3 frozen expectation revision differs from its committed protocol")
	paths = ("Aetherion/research/cp2_3/analysis.py", "Aetherion/research/cp2_3/analysis_schema.v1.json",
			 "Aetherion/research/cp2_3/analysis_tests.py")
	files = []
	for relative in paths:
		path = REPO_ROOT / relative
		if not path.is_file():
			raise ValueError(f"committed CP2.3 implementation file is missing: {relative}")
		digest, size = sha256_file(path)
		files.append({"path": relative, "sha256": digest, "bytes": size})
	return {"revision": _git("rev-parse", "HEAD"), "branch": "draft/A2.1.2.2a.3.3-CP2.3",
			"workingTree": "clean", "expectationsRevision": expectation_commit, "files": files,
			"pythonVersion": platform.python_version(), "platform": platform.platform()}


def _verify_prerequisites(original_output: Path, d11_output: Path, artifact_root: Path,
						  ledger: Path, source_fixtures: Path, cp2_1_package: Path,
						  cp2_1_r1_package: Path, cp2_2_package: Path, cp2_2_r1_package: Path,
						  cp2_1_r1_report_copy: Path, cp2_2_report_copy: Path,
						  cp2_2_r1_report_copy: Path) -> dict:
	started = time.perf_counter()
	result = cp22r1._verify_preconditions(cp2_1_package, cp2_1_r1_package, cp2_2_package,
		original_output, d11_output, artifact_root, ledger, source_fixtures, cp2_2_report_copy)
	cp21r1_result = cp22r1.cp21r1.verify_r1_output(cp2_1_r1_package, cp2_1_r1_report_copy)
	if cp21r1_result.get("refinementIdentity") != CP2_1_R1_IDENTITY:
		raise ValueError("accepted CP2.1 R1 identity/report-copy verification failed")
	cp2_2_r1_result = cp22r1.verify_r1_output(cp2_2_r1_package, cp2_2_r1_report_copy)
	if cp2_2_r1_result.get("refinementIdentity") != CP2_2_R1_IDENTITY or \
	   cp2_2_r1_result.get("acceptedComplete") is not True:
		raise ValueError("accepted-complete CP2.2 R1 F5 package/report-copy verification failed")
	if result["cp2_1"].get("analysisIdentity") != CP2_1_IDENTITY or \
	   result["cp2_2"].get("analysisIdentity") != CP2_2_IDENTITY or \
	   result["d01"].get("verifiedExtractionIdentity") != ORIGINAL_IDENTITY or \
	   result["d11"].get("agreementExtractionIdentity") != D11_IDENTITY or \
	   result["d11"].get("acceptedComplete") is not True:
		raise ValueError("one or more accepted prerequisite identities changed")
	result["cp2_1_r1"] = cp21r1_result
	result["cp2_2_r1"] = cp2_2_r1_result
	result["verificationSeconds"] = time.perf_counter() - started
	return result


def _read_selected(path: Path, dataset: str, selected: set[tuple[str, str]], identity: str) -> list[dict]:
	return cp2._read_selected(path, dataset, selected, identity)


def _read_sources(source_fixtures: Path, d01: list[dict], date_to_ordinal: dict[str, int]) -> tuple[dict, dict]:
	frozen_manifest = source_fixtures / "long_history_frozen_fixture_manifest.v1.json"
	bound_manifest = source_fixtures / "long_history_source_manifest.v1.json"
	if sha256_file(frozen_manifest) != (EXPECTED_SOURCE_MANIFEST_SHA256, EXPECTED_SOURCE_MANIFEST_BYTES):
		raise ValueError("frozen fixture manifest differs from the predeclared CP2.3 identity")
	if sha256_file(bound_manifest)[0] != EXPECTED_BOUND_SOURCE_MANIFEST_SHA256:
		raise ValueError("bound source manifest differs from the predeclared CP2.3 identity")
	sources, components = {}, {}
	for inventory in d01:
		fixture, variant = inventory["fixtureId"], inventory["variantId"]
		key = (fixture, variant)
		if key not in SOURCE_DIGESTS or inventory["sourceChecksumSha256"] != SOURCE_DIGESTS[key]:
			raise ValueError(f"accepted D01 source identity differs from frozen expectation for {key}")
		path = source_fixtures / cp21._source_filename(fixture, variant)
		digest, size = sha256_file(path)
		if digest != inventory["sourceChecksumSha256"]:
			raise ValueError(f"source CSV digest differs from accepted D01 for {fixture}/{variant}")
		with path.open("r", encoding="utf-8-sig", newline="") as stream:
			rows = []
			for physical_row, row in enumerate(csv.DictReader(stream), 2):
				ordinal = date_to_ordinal.get(row["Date"])
				if ordinal is None or ordinal >= 512:
					raise ValueError(f"source row is outside the frozen 512-session history: {row['Date']}")
				expected_row, eligible = source_mapping(ordinal, variant)
				if expected_row != physical_row:
					raise ValueError(f"physical row mapping differs for {fixture}/{variant}/{ordinal}")
				value_decimal = Decimal(row["AdjustedClose"])
				component = _component_values(fixture, ordinal)
				if sum(component.values(), Decimal(0)) != value_decimal:
					raise ValueError(f"independent component sum differs from frozen source at {fixture}/{variant}/{ordinal}")
				rows.append({"sessionDate": row["Date"], "scheduledSessionOrdinal": ordinal,
					"physicalSourceRow": physical_row, "eligibleObservationCoordinate": eligible,
					"value": float(value_decimal), "valueDecimal": value_decimal,
					"availableAtUtc": row["DataAvailableAtUtc"],
					"providerRevisionIdentifier": row["ProviderRevisionId"], "components": component})
		expected_count = 511 if variant == "compressed-d180" else 512
		if len(rows) != expected_count:
			raise ValueError(f"frozen source row count differs for {fixture}/{variant}")
		sources[key] = rows
		components[key] = {ordinal: _component_values(fixture, ordinal) for ordinal in range(512)}
	return sources, components


def _round6(value: float) -> Decimal:
	return Decimal(str(value)).quantize(Decimal("0.000001"), rounding=ROUND_HALF_EVEN)


def _xorshift_values(seed: int, count: int, modulus: int, center: int) -> list[int]:
	state, values = seed, []
	for _ in range(count):
		state ^= (state << 13) & 0xFFFFFFFF
		state &= 0xFFFFFFFF
		state ^= state >> 17
		state &= 0xFFFFFFFF
		state ^= (state << 5) & 0xFFFFFFFF
		state &= 0xFFFFFFFF
		values.append((state % modulus) - center)
	return values


def _component_values(fixture: str, ordinal: int) -> dict[str, Decimal]:
	if not 0 <= ordinal < 512 or fixture not in FIXTURES:
		raise ValueError("component reference is outside the frozen CP2.3 source scope")
	result = {name: Decimal(0) for name in COMPONENTS}
	if fixture == "L10":
		result["baseline"] = Decimal(120)
		result["trend"] = Decimal("0.10") * ordinal
		result["periodic"] = _round6(2 * math.sin(2 * math.pi * ordinal / 16))
	elif fixture == "L11":
		result["baseline"] = Decimal(125)
		result["periodic"] = _round6(3 * math.sin(2 * math.pi * ordinal / 20))
		result["irregular"] = Decimal(_xorshift_values(0xD1D1D1D1, ordinal + 1, 2001, 1000)[-1]) / 100
	elif fixture == "L12":
		result["baseline"] = Decimal(110)
		result["trend"] = Decimal("0.08") * ordinal
		result["periodic"] = _round6(3 * math.sin(2 * math.pi * ordinal / 18))
		result["irregular"] = Decimal(_xorshift_values(0x1D0A11CE, ordinal + 1, 2001, 1000)[-1]) / 100
		result["event150"] = Decimal(12 if ordinal == 150 else 0)
		result["event163"] = Decimal(-8 if ordinal == 163 else 0)
	else:
		result["baseline"] = Decimal(140)
		result["irregular"] = Decimal(_xorshift_values(0xA21D1D1D, ordinal + 1, 601, 300)[-1]) / 100
	return result


def source_mapping(ordinal: int, variant: str) -> tuple[int | None, int | None]:
	if not 0 <= ordinal < 512 or variant not in VARIANTS:
		raise ValueError("source mapping outside frozen CP2.3 inventory")
	if variant == "compressed-d180":
		if ordinal == 180:
			return None, None
		return ordinal + (2 if ordinal < 180 else 1), ordinal if ordinal < 180 else ordinal - 1
	return ordinal + 2, ordinal


def _source_mapping_rows(sources: dict, components: dict, dates: list[str]) -> tuple[list[dict], list[dict]]:
	mappings, component_rows = [], []
	by_key = {(key, row["scheduledSessionOrdinal"]): row for key, rows in sources.items() for row in rows}
	for fixture in FIXTURES:
		for variant in VARIANTS:
			key = (fixture, variant)
			for ordinal in range(512):
				physical, eligible = source_mapping(ordinal, variant)
				row = by_key.get((key, ordinal))
				if (row is None) != (physical is None):
					raise ValueError(f"source variant omission differs at {key}/{ordinal}")
				if row is not None and row["physicalSourceRow"] != physical:
					raise ValueError(f"source physical mapping differs at {key}/{ordinal}")
				status = ("missing-scheduled-support" if row is None else
					"cutoff-dependent-delayed-row" if variant == "delayed-d249" and ordinal == 249 else "available-source-row")
				mappings.append({"fixtureId": fixture, "variantId": variant, "scheduledOrdinal": str(ordinal),
					"sessionDate": dates[ordinal], "physicalSourceRow": str(physical) if physical is not None else NULL,
					"eligibleObservationCoordinate": str(eligible) if eligible is not None else NULL,
					"sourceAvailabilityUtc": row["availableAtUtc"] if row else NULL,
					"status": status, "supportRole": "frozen-source-coordinate-mapping",
					"sourceExtractionIdentity": ORIGINAL_IDENTITY})
				if row is not None:
					terms = components[key][ordinal]
					component_rows.append({"fixtureId": fixture, "variantId": variant,
						"scheduledOrdinal": str(ordinal), "sessionDate": row["sessionDate"],
						"physicalSourceRow": str(row["physicalSourceRow"]),
						"eligibleObservationCoordinate": str(eligible),
						"sourceValue": format(row["value"], ".17g"),
						**{name: format(float(terms[name]), ".17g") for name in COMPONENTS},
						"componentSum": format(float(sum(terms.values(), Decimal(0))), ".17g"),
						"sourceChecksumSha256": SOURCE_DIGESTS[key],
						"supportRole": "known-frozen-source-component-reference",
						"sourceExtractionIdentity": ORIGINAL_IDENTITY})
	return mappings, component_rows


def _periodic_reference_rows() -> list[dict]:
	periods = {"L10": 16, "L11": 20, "L12": 18}
	rows = []
	for fixture, period in periods.items():
		omega = 2 * math.pi / period
		for transform, width in WIDTHS.items():
			response = sum(cmath.exp(-1j * omega * k) for k in range(width)) / width
			rows.append({"fixtureId": fixture, "periodObservations": str(period),
				"angularFrequencyRadiansPerObservation": format(omega, ".17g"),
				"transformationIdentifier": transform, "widthObservations": str(width),
				"idealAmplitudeMultiplier": format(abs(response), ".17g"),
				"idealPhaseRadians": format(cmath.phase(response), ".17g"),
				"idealPhaseDelayObservations": format(-cmath.phase(response) / omega, ".17g"),
				"exactRoundedOperandReference": "component_decomposition.csv.gz",
				"sourceRoundingBoundLevels": "0.500001e-6",
				"sourceRoundingBoundResidualAndFirstDifference": "1.000002e-6",
				"sourceRoundingBoundSecondDifference": "2.000004e-6",
				"acceptedNumericalTolerance": "1e-10 + 1e-11 * max(abs(actual), abs(expected))",
				"supportRole": "ideal-analytical-periodic-response",
				"sourceExtractionIdentity": ORIGINAL_IDENTITY})
	return rows


def _d02_maps(d02: list[dict]) -> tuple[dict, dict]:
	origins, configurations = defaultdict(dict), defaultdict(dict)
	for row in d02:
		key = (row["fixtureId"], row["variantId"])
		ordinal = int(row["scheduleOrdinal"])
		prior = origins[key].get(ordinal)
		if prior is None:
			origins[key][ordinal] = row
		elif any(prior[field] != row[field] for field in ("scheduledSessionOrdinal", "sessionDate", "originCutoffUtc")):
			raise ValueError(f"D02 origin metadata conflict for {key}/{ordinal}")
		config_key = ((row["windowIdentifier"], row["transformationIdentifier"]))
		if config_key in configurations[(key, ordinal)]:
			raise ValueError(f"duplicate D02 configuration for {key}/{ordinal}/{config_key}")
		configurations[(key, ordinal)][config_key] = row
	for key in origins:
		if set(origins[key]) != set(range(23)):
			raise ValueError(f"D02 scheduled-origin inventory differs for {key}")
		for ordinal in range(23):
			if set(configurations[(key, ordinal)]) != {(w, t) for w in WINDOWS for t in TRANSFORMS}:
				raise ValueError(f"D02 configuration inventory differs for {key}/{ordinal}")
	return origins, configurations


def _reconcile_inventory(data: dict, d08a: list[dict], d11: list[dict]) -> tuple[list[dict], list[dict], dict]:
	expected_keys = {(fixture, variant) for fixture in FIXTURES for variant in VARIANTS}
	if {(row["fixtureId"], row["variantId"]) for row in data["D01"]} != expected_keys or len(data["D01"]) != 12:
		raise ValueError("accepted D01 does not contain the exact 12-experiment CP2.3 scope")
	origins_by_exp = defaultdict(list)
	for row in data["D02"]:
		origins_by_exp[(row["fixtureId"], row["variantId"])].append(row)
	counts = Counter((row["fixtureId"], row["variantId"]) for row in data["D08"])
	scope, origin_rows = [], []
	for experiment in data["D01"]:
		key = (experiment["fixtureId"], experiment["variantId"])
		candidates = origins_by_exp[key]
		if len(candidates) != 368 or {(int(row["scheduleOrdinal"]), row["windowIdentifier"], row["transformationIdentifier"]) for row in candidates} != {
			(origin, window, transform) for origin in range(23) for window in WINDOWS for transform in TRANSFORMS}:
			raise ValueError(f"D02 does not contain 23 x 16 scheduled configuration slots for {key}")
		eligible = sum(row["eligibilityStatus"] == "Eligible" for row in candidates)
		attempted = sum(row["executionStatus"] not in ("NotAttemptedPreflightExcluded", NULL, "") for row in candidates)
		successful = sum(row["executionStatus"] == "Succeeded" for row in candidates)
		failed = sum(row["executionStatus"] not in ("Succeeded", "NotAttemptedPreflightExcluded", NULL, "") for row in candidates)
		ineligible = sum(row["eligibilityStatus"] != "Eligible" for row in candidates)
		actual = (23, 368, eligible, attempted, successful, ineligible, failed)
		accepted = tuple(int(experiment[name]) for name in ("scheduledOrigins", "configurationSlots",
			"eligibleConfigurations", "attemptedConfigurations", "successfulConfigurations",
			"ineligibleConfigurations", "failedConfigurations"))
		if actual != accepted:
			raise ValueError(f"D01/D02 lifecycle totals differ for {key}: {actual} / {accepted}")
		if counts[key] != 1872:
			raise ValueError(f"D08 aggregate count differs for {key}")
		scope.append({**experiment, "D02Rows": str(len(candidates)), "D08Rows": str(counts[key]),
					  "sourceExtractionIdentity": ORIGINAL_IDENTITY})
		for ordinal in range(23):
			slot_rows = [row for row in candidates if int(row["scheduleOrdinal"]) == ordinal]
			first = slot_rows[0]
			origin_rows.append({"fixtureId": key[0], "variantId": key[1], "scheduleOrdinal": str(ordinal),
				"scheduledSessionOrdinal": first["scheduledSessionOrdinal"], "sessionDate": first["sessionDate"],
				"originCutoffUtc": first["originCutoffUtc"],
				"eligibleConfigurationCount": str(sum(row["eligibilityStatus"] == "Eligible" for row in slot_rows)),
				"attemptedConfigurationCount": str(sum(row["executionStatus"] not in ("NotAttemptedPreflightExcluded", NULL, "") for row in slot_rows)),
				"successfulConfigurationCount": str(sum(row["executionStatus"] == "Succeeded" for row in slot_rows)),
				"ineligibleConfigurationCount": str(sum(row["eligibilityStatus"] != "Eligible" for row in slot_rows)),
				"failedConfigurationCount": str(sum(row["executionStatus"] not in ("Succeeded", "NotAttemptedPreflightExcluded", NULL, "") for row in slot_rows)),
				"D02SourceRows": ";".join(row["_sourceRowNumber"] for row in slot_rows),
				"sourceExtractionIdentity": ORIGINAL_IDENTITY})
	totals = {
		"experiments": len(scope), "scheduledOrigins": sum(int(row["scheduledOrigins"]) for row in scope),
		"configurationSlots": sum(int(row["configurationSlots"]) for row in scope),
		"eligibleConfigurations": sum(int(row["eligibleConfigurations"]) for row in scope),
		"attemptedConfigurations": sum(int(row["attemptedConfigurations"]) for row in scope),
		"successfulConfigurations": sum(int(row["successfulConfigurations"]) for row in scope),
		"ineligibleConfigurations": sum(int(row["ineligibleConfigurations"]) for row in scope),
		"failedConfigurations": sum(int(row["failedConfigurations"]) for row in scope),
		"aggregateRecords": sum(int(row["aggregateRecords"]) for row in scope),
		"aggregateOriginAssociations": sum(int(row["aggregateOriginAssociations"]) for row in scope),
	}
	if totals != EXPECTED_TOTALS or len(d08a) != EXPECTED_TOTALS["aggregateOriginAssociations"]:
		raise ValueError(f"selected accepted inventory differs from CP2.3 expectations: {totals}, D08A={len(d08a)}")
	structural = {"D03": 51904, "D04": 13248, "D05": 46368, "D06": 26496,
		"D07": 15732, "D07C": 684, "D08": 22464}
	for name, count in structural.items():
		if len(data[name]) != count:
			raise ValueError(f"selected accepted {name} row count differs: {len(data[name])} != {count}")
	if len(d11) != 26496 or {cp2._d06_key(row) for row in data["D06"]} != {cp2._d11_key(row) for row in d11}:
		raise ValueError("selected accepted D11 evidence does not reconcile one-for-one with D06")
	if any(sum((row["fixtureId"], row["variantId"]) == key for row in data["D07"]) != 1311 or
		   sum((row["fixtureId"], row["variantId"]) == key for row in data["D07C"]) != 57 for key in expected_keys):
		raise ValueError("selected D07/D07C population inventory differs per experiment")
	return scope, origin_rows, totals


def _validate_annotations(rows: list[dict], dates: list[str]) -> list[dict]:
	expected, actual = set(), set()
	for fixture in FIXTURES:
		for variant in VARIANTS:
			if variant == "compressed-d180":
				expected.add((fixture, variant, "missing-scheduled-observation", "180", dates[180], NULL, NULL,
							  "frozen compressed-d180 variant definition"))
			if variant == "delayed-d249":
				expected.add((fixture, variant, "delayed-availability", "249", dates[249], NULL, NULL,
							  "frozen delayed-d249 source definition"))
			if fixture == "L12":
				for ordinal, magnitude in ((150, "12"), (163, "-8")):
					expected.add((fixture, variant, "additive-shock", str(ordinal), dates[ordinal], magnitude,
								  "source-value", "frozen fixture formula"))
	for row in rows:
		if row.get("eventType") == "signal-family":
			continue
		actual.add((row["fixtureId"], row["variantId"], row["eventType"], row["scheduledEventOrdinal"],
					row["eventDate"], row["eventMagnitude"], row["eventMagnitudeUnit"], row.get("annotationSource")))
	if actual != expected:
		raise ValueError("accepted D10 annotations differ from frozen L10-L13 event/variant definitions")
	return [row for row in rows if row.get("eventType") != "signal-family"]


def _component_output_rows(key: tuple[str, str], origin: dict, response: dict,
						   source_rows: list[dict], date_to_ordinal: dict[str, int],
						   components_by_ordinal: dict[int, dict[str, Decimal]]) -> list[dict]:
	result = []
	cutoff_rows = cp2._available_source_rows(source_rows, origin["originCutoffUtc"])
	source_index = {row["sessionDate"]: i for i, row in enumerate(cutoff_rows)}
	source_by_date = {row["sessionDate"]: row for row in cutoff_rows}
	for item in response["configurations"]:
		evidence = item["evidence"]
		transform, window = item["transformationIdentifier"], item["windowIdentifier"]
		width = WIDTHS[transform]
		transformation = evidence.get("transformation") or {}
		transformed = transformation.get("transformedSignal") or {}
		residual = transformation.get("residualSignal") or {}
		values, mappings = transformed.get("values", []), transformed.get("sourceMappings", [])
		if not values:
			continue
		if len(values) != len(mappings):
			raise ValueError(f"D09 transformed values/mappings disagree for {key}/{origin['scheduleOrdinal']}/{window}/{transform}")
		filtered: list[dict[str, float] | None] = []
		actual_levels: list[float | None] = []
		level_ordinals: list[int] = []
		level_dates: list[str] = []
		for point, mapping in zip(values, mappings):
			date = mapping["sessionDate"]
			index = source_index.get(date)
			if index is None or index + 1 < width:
				filtered.append(None)
				actual_levels.append(None)
				level_ordinals.append(date_to_ordinal[date])
				level_dates.append(date)
				continue
			operands = cutoff_rows[index - width + 1:index + 1]
			comp_mean = {component: sum(float(components_by_ordinal[row["scheduledSessionOrdinal"]][component])
				for row in operands) / width for component in COMPONENTS}
			filtered.append(comp_mean)
			actual_levels.append(cp2._value_and_bits(point)[0])
			level_ordinals.append(date_to_ordinal[date])
			level_dates.append(date)
			expected_row = source_by_date[date]
			if int(mapping.get("sourceRowNumber", -1)) != expected_row["physicalSourceRow"] or \
			   mapping.get("providerRevisionIdentifier") != expected_row["providerRevisionIdentifier"]:
				raise ValueError(f"D09 source mapping differs from frozen source row for {key}/{date}")
		residual_by_date = {}
		residual_values, residual_mappings = residual.get("values", []), residual.get("sourceMappings", [])
		if len(residual_values) != len(residual_mappings):
			raise ValueError(f"D09 residual values/mappings disagree for {key}/{window}/{transform}")
		for point, mapping in zip(residual_values, residual_mappings):
			residual_by_date[mapping["sessionDate"]] = cp2._value_and_bits(point)[0]
		operation_values = {}
		operations = evidence.get("operations", [])
		for order, operation_index in ((1, 2), (2, 3)):
			series = operations[operation_index].get("series") if len(operations) > operation_index else None
			for point in (series or {}).get("points", []):
				operation_values[(order, point["sourceMapping"]["sessionDate"])] = cp2._value_and_bits(point.get("value"))[0]
		for index, (date, ordinal, comp_level) in enumerate(zip(level_dates, level_ordinals, filtered)):
			actual = actual_levels[index]
			if comp_level is not None and actual is not None:
				result.append(_component_row(key, origin, window, transform, "Levels", ordinal, date,
					actual, comp_level, [row["scheduledSessionOrdinal"] for row in cutoff_rows[
						source_index[date] - width + 1:source_index[date] + 1]], "component SMA on exact admitted source operands"))
			if date in residual_by_date and comp_level is not None:
				source_components = {name: float(components_by_ordinal[ordinal][name]) for name in COMPONENTS}
				residual_components = {name: source_components[name] - comp_level[name] for name in COMPONENTS}
				result.append(_component_row(key, origin, window, transform, "EndpointAlignedResiduals", ordinal,
					date, residual_by_date[date], residual_components,
					[row["scheduledSessionOrdinal"] for row in cutoff_rows[source_index[date] - width + 1:source_index[date] + 1]],
					"frozen component endpoint minus its SMA component"))
			for order, domain in ((1, "FirstDifferences"), (2, "SecondDifferences")):
				actual_derivative = operation_values.get((order, date))
				if actual_derivative is None or index < order or any(filtered[position] is None
						for position in range(index - order, index + 1)):
					continue
				if order == 1:
					comp_derivative = {name: comp_level[name] - filtered[index - 1][name] for name in COMPONENTS}
				else:
					comp_derivative = {name: comp_level[name] - 2 * filtered[index - 1][name] +
						filtered[index - 2][name] for name in COMPONENTS}
				stencil_dates = level_dates[index - order:index + 1]
				operand_ordinals = sorted({row["scheduledSessionOrdinal"] for stencil_date in stencil_dates
					for row in cutoff_rows[source_index[stencil_date] - width + 1:source_index[stencil_date] + 1]})
				result.append(_component_row(key, origin, window, transform, domain, ordinal, date,
					actual_derivative, comp_derivative, operand_ordinals,
					f"{order}-difference of frozen component SMA endpoints"))
	return result


def _component_row(key: tuple[str, str], origin: dict, window: str, transform: str, domain: str,
				   ordinal: int, date: str, actual: float, component_values: dict[str, float],
				   operand_ordinals: list[int], reference: str) -> dict:
	expected = sum(component_values.values())
	tolerance = TOL_ABS + TOL_REL * max(abs(actual), abs(expected))
	difference = actual - expected
	status = "directly-consistent" if abs(difference) <= tolerance else "unexpected"
	return {"fixtureId": key[0], "variantId": key[1], "analysisScheduleOrdinal": origin["scheduleOrdinal"],
		"analysisSessionOrdinal": origin["scheduledSessionOrdinal"], "windowIdentifier": window,
		"transformationIdentifier": transform, "domain": domain, "scheduledCoordinate": str(ordinal),
		"sessionDate": date, "actualTotal": format(actual, ".17g"),
		**{f"{name}Component": format(component_values[name], ".17g") for name in COMPONENTS},
		"componentSum": format(expected, ".17g"), "signedDifference": format(difference, ".17g"),
		"acceptedTolerance": format(tolerance, ".17g"), "operandScheduledOrdinals": ";".join(map(str, operand_ordinals)),
		"scheduledStencilContiguous": str(all(b - a == 1 for a, b in zip(sorted(set(operand_ordinals)),
			sorted(set(operand_ordinals))[1:]))).lower(), "reference": reference, "status": status,
		"unit": {"Levels": "source-value", "EndpointAlignedResiduals": "source-value",
			"FirstDifferences": "source-value / observation", "SecondDifferences": "source-value / observation^2"}[domain],
		"supportRole": "known-frozen-component-decomposition", "sourceExtractionIdentity": ORIGINAL_IDENTITY}


def _interaction_rows(component_rows: list[dict]) -> list[dict]:
	result = []
	for row in component_rows:
		if row["fixtureId"] not in ("L10", "L12") or row["domain"] != "FirstDifferences":
			continue
		gap = int(row["scheduledCoordinate"])
		operands = [int(value) for value in row["operandScheduledOrdinals"].split(";") if value]
		gap = 0 if not operands else max(operands) - min(operands)
		slope = 0.10 if row["fixtureId"] == "L10" else 0.08
		periodic = float(row["periodicComponent"])
		total = float(row["actualTotal"])
		direction = lambda value: "up" if value > 0 else "down" if value < 0 else "flat"
		effect = "reinforcing" if periodic > 0 else "opposing" if periodic < 0 else "neutral"
		if gap != len(set(operands)) - 1:
			effect = "not-compared-noncontiguous-support"
		result.append({"fixtureId": row["fixtureId"], "variantId": row["variantId"],
			"analysisScheduleOrdinal": row["analysisScheduleOrdinal"], "windowIdentifier": row["windowIdentifier"],
			"transformationIdentifier": row["transformationIdentifier"], "scheduledCoordinate": row["scheduledCoordinate"],
			"operandScheduledOrdinals": row["operandScheduledOrdinals"], "scheduledGapSpan": str(gap),
			"underlyingTrendSlopePerScheduledObservation": format(slope, ".17g"),
			"periodicComponentIncrement": row["periodicComponent"],
			"periodicDirectionRelativeToTrend": effect, "totalTransformedFirstDifference": row["actualTotal"],
			"totalTransformedDirection": direction(total), "unit": "source-value / observation",
			"interpretationLimit": "local direction is not evidence of persistent trend reversal",
			"supportRole": "selected-D09-component-interaction", "sourceExtractionIdentity": ORIGINAL_IDENTITY})
	return result


def _add_selection(selection: dict, rows: list[dict], key: tuple[str, str], origin: dict,
				   role: str, target: str, side: str, window: str = NULL,
				   transform: str = NULL, basis: str = "actual-D02-scheduled-origin") -> None:
	ordinal = int(origin["scheduleOrdinal"])
	selection[(key, ordinal)].add(role)
	rows.append({"fixtureId": key[0], "variantId": key[1], "selectionRole": role,
		"targetScheduledCoordinate": str(target), "bracketSide": side,
		"scheduleOrdinal": str(ordinal), "scheduledSessionOrdinal": origin["scheduledSessionOrdinal"],
		"sessionDate": origin["sessionDate"], "originCutoffUtc": origin["originCutoffUtc"],
		"windowIdentifier": window, "transformationIdentifier": transform,
		"selectionBasis": basis, "sourceExtractionIdentity": ORIGINAL_IDENTITY})


def _bracket_origins(origins: list[dict], target: int) -> list[tuple[dict, str]]:
	before = [row for row in origins if int(row["scheduledSessionOrdinal"]) <= target]
	after = [row for row in origins if int(row["scheduledSessionOrdinal"]) >= target]
	chosen = {}
	if before:
		row = max(before, key=lambda item: int(item["scheduledSessionOrdinal"]))
		chosen[int(row["scheduleOrdinal"])] = (row, "predecessor" if int(row["scheduledSessionOrdinal"]) < target else "at")
	if after:
		row = min(after, key=lambda item: int(item["scheduledSessionOrdinal"]))
		chosen[int(row["scheduleOrdinal"])] = (row, "successor" if int(row["scheduledSessionOrdinal"]) > target else "at")
	return [chosen[index] for index in sorted(chosen)]


def _boundary_selections(origins_by_exp: dict, configs: dict, sources: dict,
						 annotations: list[dict], date_to_ordinal: dict[str, int]) -> tuple[dict, list[dict]]:
	selection, rows = defaultdict(set), []
	for key, origins in origins_by_exp.items():
		ordered = [origins[index] for index in sorted(origins)]
		terminal = origins[22]
		for window in WINDOWS:
			for transform in TRANSFORMS:
				_add_selection(selection, rows, key, terminal, "terminal-origin", "511", "terminal", window, transform)
		if key[1] == "compressed-d180":
			for origin, side in _bracket_origins(ordered, 180):
				for window in WINDOWS:
					for transform in TRANSFORMS:
						_add_selection(selection, rows, key, origin, "compressed-D180-mapping-boundary", "180", side,
							window, transform, "actual predecessor/successor around omitted scheduled ordinal 180")
		if key[1] == "delayed-d249":
			source = next(row for row in sources[key] if row["scheduledSessionOrdinal"] == 249)
			available_at = dt.datetime.fromisoformat(source["availableAtUtc"].replace("Z", "+00:00"))
			before = [origin for origin in ordered if dt.datetime.fromisoformat(origin["originCutoffUtc"].replace("Z", "+00:00")) < available_at]
			after = [origin for origin in ordered if dt.datetime.fromisoformat(origin["originCutoffUtc"].replace("Z", "+00:00")) >= available_at]
			boundary = []
			if before:
				boundary.append((before[-1], "last-cutoff-excluding"))
			if after:
				boundary.append((after[0], "first-cutoff-admitting"))
			for origin, side in boundary:
				for window in WINDOWS:
					for transform in TRANSFORMS:
						_add_selection(selection, rows, key, origin, "delayed-D249-availability-boundary", "249", side,
							window, transform, "actual origin cutoff compared to frozen row availability time")
	l12_events = [event for event in annotations if event["fixtureId"] == "L12" and
		event["eventType"] == L12_EVENT_ANNOTATION_TYPE]
	for event in l12_events:
		key, event_ordinal = (event["fixtureId"], event["variantId"]), int(event["scheduledEventOrdinal"])
		origins = origins_by_exp[key]
		ordered = [origins[index] for index in sorted(origins)]
		for origin, side in _bracket_origins(ordered, event_ordinal):
			for window in WINDOWS:
				for transform in TRANSFORMS:
					_add_selection(selection, rows, key, origin, f"L12-event-entry-s{event_ordinal}",
						event_ordinal, side, window, transform)
		for transform, width in WIDTHS.items():
			for target, label in ((event_ordinal + width - 1, "SMA-event-response-end"),
								  (event_ordinal + width, "SMA-event-recovery")):
				for origin, side in _bracket_origins(ordered, target):
					_add_selection(selection, rows, key, origin, f"L12-{label}-s{event_ordinal}-{transform}",
						target, side, "W02", transform)
		for window in ("W01", "W02", "W03"):
			for transform in TRANSFORMS:
				retained = []
				for origin in ordered:
					row = configs[(key, int(origin["scheduleOrdinal"]))][(window, transform)]
					start = date_to_ordinal.get(row["fittingStartSession"])
					end = date_to_ordinal.get(row["fittingEndSession"])
					is_retained = start is not None and end is not None and start <= event_ordinal <= end
					retained.append((origin, is_retained))
				transitions = []
				for index in range(1, len(retained)):
					if retained[index - 1][1] and not retained[index][1]:
						transitions.extend(((retained[index - 1][0], "last-retaining-origin"),
											(retained[index][0], "first-nonretaining-origin")))
				if not transitions:
					continue
				nominal = event_ordinal + WINDOW_LENGTHS[window]
				crosses_gap = key[1] == "compressed-d180" and event_ordinal < 180 <= nominal
				crosses_delayed_row = key[1] == "delayed-d249" and event_ordinal < 249 <= nominal
				basis = "actual-D02-fitting-membership; nominal s+N boundary not applied across mapping/availability change" \
					if crosses_gap or crosses_delayed_row else "actual D02 membership; nominal scheduled boundary s+N"
				for origin, side in transitions:
					_add_selection(selection, rows, key, origin, f"L12-{window}-fitting-window-exit-s{event_ordinal}",
						nominal if not (crosses_gap or crosses_delayed_row) else NULL, side, window, transform, basis)
	return selection, rows


def _query_response(key: tuple[str, str], ordinal: int, artifact_root: Path, ledger: Path,
					d01_identity: dict, diagnostics: dict) -> dict:
	response = extraction.query_evidence(artifact_root, ledger, key[0], key[1],
		"transformation-context", origin=ordinal)
	diagnostics["queryCalls"] += 1
	if response.get("manifestIdentity") != d01_identity[key]:
		raise ValueError(f"accepted D09 manifest identity mismatch for {key}/{ordinal}")
	return response


def _select_l12_event_origins(origins_by_exp: dict, configs: dict, annotations: list[dict],
							  sources: dict, components: dict, dates: list[str], date_to_ordinal: dict,
							  artifact_root: Path, ledger: Path, d01_identity: dict,
							  selection: dict, selection_rows: list[dict], diagnostics: dict) -> tuple[list[dict], dict]:
	dispositions, selected_responses = [], {}
	candidates_table = []
	events = [row for row in annotations if row["fixtureId"] == "L12" and
		row["eventType"] == L12_EVENT_ANNOTATION_TYPE]
	for event in events:
		key = (event["fixtureId"], event["variantId"])
		event_ordinal = int(event["scheduledEventOrdinal"])
		source_event = next(row for row in sources[key] if row["scheduledSessionOrdinal"] == event_ordinal)
		event_available = dt.datetime.fromisoformat(source_event["availableAtUtc"].replace("Z", "+00:00"))
		ordered = [origins_by_exp[key][index] for index in sorted(origins_by_exp[key])]
		pending = set(TRANSFORMS)
		selected_for_cell = {}
		attempted = Counter()
		for origin in ordered:
			if not pending:
				break
			cutoff = dt.datetime.fromisoformat(origin["originCutoffUtc"].replace("Z", "+00:00"))
			eligible_transforms = []
			base_candidates = {}
			for transform in sorted(pending, key=TRANSFORMS.index):
				config = configs[(key, int(origin["scheduleOrdinal"]))][("W02", transform)]
				base_candidate = {"fixtureId": key[0], "variantId": key[1], "eventType": event["eventType"],
					"eventOrdinal": str(event_ordinal), "transformationIdentifier": transform,
					"scheduleOrdinal": origin["scheduleOrdinal"], "scheduledSessionOrdinal": origin["scheduledSessionOrdinal"],
					"originCutoffUtc": origin["originCutoffUtc"], "eligibilityStatus": config["eligibilityStatus"],
					"executionStatus": config["executionStatus"]}
				base_candidates[transform] = base_candidate
				if cutoff < event_available:
					candidates_table.append({**base_candidate, "completeResponseSupport": "false",
						"candidateDisposition": "event-not-available-at-origin-cutoff", "selected": "false",
						"sourceExtractionIdentity": ORIGINAL_IDENTITY})
				elif config["eligibilityStatus"] != "Eligible" or config["executionStatus"] != "Succeeded":
					candidates_table.append({**base_candidate, "completeResponseSupport": "false",
						"candidateDisposition": "configuration-not-eligible-and-successful", "selected": "false",
						"sourceExtractionIdentity": ORIGINAL_IDENTITY})
				else:
					eligible_transforms.append(transform)
			if not eligible_transforms:
				continue
			response = _query_response(key, int(origin["scheduleOrdinal"]), artifact_root, ledger, d01_identity, diagnostics)
			diagnostic_rows, _, _ = cp2._waveform_records(key, origin, {}, response, sources[key], date_to_ordinal,
				configs[(key, int(origin["scheduleOrdinal"]))])
			for transform in eligible_transforms:
				attempted[transform] += 1
				complete, reason, _, qualified = cp22r1._response_rows(diagnostic_rows, key[0], key[1], event,
					d01_identity[key], "W02", transform)
				candidate_status = "complete-qualified" if complete and qualified else "complete-direct" if complete else reason
				candidates_table.append({**base_candidates[transform], "completeResponseSupport": str(complete).lower(),
					"candidateDisposition": candidate_status, "selected": str(complete).lower(),
					"sourceExtractionIdentity": ORIGINAL_IDENTITY})
				if complete:
					selected_for_cell[transform] = origin
					pending.discard(transform)
					selected_responses[(key, int(origin["scheduleOrdinal"]))] = response
					role = f"L12-event-response-s{event_ordinal}-{transform}"
					_add_selection(selection, selection_rows, key, origin, role, event_ordinal,
						"earliest-complete-W02-origin", "W02", transform,
						"earliest actual D02 origin admitting event with complete D09 support -1..m+1 in all four domains")
		for transform in TRANSFORMS:
			origin = selected_for_cell.get(transform)
			if origin is None:
				status = "unavailable" if attempted[transform] or any(row["fixtureId"] == key[0] and
					row["variantId"] == key[1] and row["eventOrdinal"] == str(event_ordinal) and
					row["transformationIdentifier"] == transform for row in candidates_table) else "not-applicable"
				reason = "no eligible successful event-admitting W02 origin with complete D09 support"
			else:
				status = "qualified" if any(row["candidateDisposition"] == "complete-qualified" and
					row["transformationIdentifier"] == transform and row["scheduleOrdinal"] == origin["scheduleOrdinal"]
					for row in candidates_table) else "evaluated"
				reason = "complete-applicable-event-response-support"
			dispositions.append({"fixtureId": key[0], "variantId": key[1], "eventType": event["eventType"],
				"eventOrdinal": str(event_ordinal), "eventDate": event["eventDate"],
				"eventMagnitude": event["eventMagnitude"], "windowIdentifier": "W02",
				"transformationIdentifier": transform, "selectedScheduleOrdinal": str(origin["scheduleOrdinal"]) if origin else NULL,
				"selectedSessionOrdinal": origin["scheduledSessionOrdinal"] if origin else NULL,
				"candidateOriginsEvaluated": str(attempted[transform]), "disposition": status,
				"supportRequirement": "Levels, EndpointAlignedResiduals, FirstDifferences, SecondDifferences at relative coordinates -1..m+1",
				"reason": reason, "sourceExtractionIdentity": ORIGINAL_IDENTITY})
	return dispositions, {"candidates": candidates_table, "responses": selected_responses}


def _make_event_waveforms(selection_rows: list[dict], component_rows: list[dict], dispositions: list[dict]) -> list[dict]:
	result = []
	component_index = {(row["fixtureId"], row["variantId"], row["analysisScheduleOrdinal"],
		row["windowIdentifier"], row["transformationIdentifier"], row["domain"], int(row["scheduledCoordinate"])): row
		for row in component_rows}
	for disposition in dispositions:
		fixture, variant, transform = disposition["fixtureId"], disposition["variantId"], disposition["transformationIdentifier"]
		event_ordinal = int(disposition["eventOrdinal"])
		width = WIDTHS[transform]
		selected = disposition["selectedScheduleOrdinal"]
		for domain in DOMAINS:
			for relative in range(-1, width + 2):
				coordinate = event_ordinal + relative
				row = component_index.get((fixture, variant, selected, "W02", transform, domain, coordinate)) if selected != NULL else None
				component_name = "event150Component" if event_ordinal == 150 else "event163Component"
				exact = float(row[component_name]) if row else None
				ideal = _ideal_impulse(float(disposition["eventMagnitude"]), width, relative, domain)
				contiguous = bool(row and row["scheduledStencilContiguous"] == "true")
				tolerance = TOL_ABS + TOL_REL * max(abs(exact), abs(ideal)) if exact is not None else None
				if row is None:
					status = disposition["disposition"]
					diff = NULL
				elif contiguous and abs(exact - ideal) <= tolerance:
					status, diff = "directly-consistent", format(exact - ideal, ".17g")
				elif contiguous:
					status, diff = "unexpected", format(exact - ideal, ".17g")
				else:
					status, diff = "qualified-consistent", NULL
				result.append({"fixtureId": fixture, "variantId": variant, "eventType": disposition["eventType"],
					"eventOrdinal": str(event_ordinal), "eventRelativeCoordinate": str(relative),
					"analysisScheduleOrdinal": selected, "windowIdentifier": "W02",
					"transformationIdentifier": transform, "domain": domain,
					"scheduledCoordinate": str(coordinate), "actualEventComponent": format(exact, ".17g") if exact is not None else NULL,
					"idealIsolatedImpulseComponent": format(ideal, ".17g") if contiguous else NULL,
					"signedDifference": diff, "acceptedTolerance": format(tolerance, ".17g") if tolerance is not None else NULL,
					"totalSignalAtCoordinate": row["actualTotal"] if row else NULL,
					"totalResidualComponentSum": row["componentSum"] if row else NULL,
					"supportOperandOrdinals": row["operandScheduledOrdinals"] if row else NULL,
					"supportContinuity": "contiguous" if contiguous else "qualified-gap-or-unavailable",
					"status": status, "interpretation": "event component is distinct from mixed total and fitting-history retention",
					"supportRole": "principal-W02-L12-event-response", "sourceExtractionIdentity": ORIGINAL_IDENTITY})
	return result


def _ideal_impulse(amplitude: float, width: int, relative: int, domain: str) -> float:
	level = lambda offset: amplitude / width if 0 <= offset < width else 0.0
	if domain == "Levels":
		return level(relative)
	if domain == "EndpointAlignedResiduals":
		return (amplitude if relative == 0 else 0.0) - level(relative)
	if domain == "FirstDifferences":
		return level(relative) - level(relative - 1)
	return level(relative) - 2 * level(relative - 1) + level(relative - 2)


def _d11_summary(rows: list[dict]) -> list[dict]:
	return cp2._d11_summary(rows)


def _summary_checks(rows: list[dict]) -> list[dict]:
	groups = defaultdict(list)
	for row in rows:
		groups[(row["fixtureId"], row["variantId"], row["windowIdentifier"],
				row["transformationIdentifier"], row["domain"])].append(row)
	result = []
	for key, group in sorted(groups.items()):
		counts = Counter(row["classification"] for row in group)
		result.append({"fixtureId": key[0], "variantId": key[1], "windowIdentifier": key[2],
			"transformationIdentifier": key[3], "domain": key[4], "expected": str(len(group)),
			"evaluated": str(sum(counts[x] for x in ("directly-consistent", "qualified-consistent", "unexpected"))),
			"directlyConsistent": str(counts["directly-consistent"]), "qualifiedConsistent": str(counts["qualified-consistent"]),
			"notApplicable": str(counts["not-applicable"]), "unavailable": str(counts["unavailable"]),
			"unexpected": str(counts["unexpected"]), "sourceExtractionIdentity": ORIGINAL_IDENTITY})
	return result


def _table_inventory(directory: Path, filenames: tuple[str, ...]) -> list[dict]:
	inventory = []
	for filename in filenames:
		path = directory / filename
		digest, size = sha256_file(path)
		decoded, decoded_size = hashlib.sha256(), 0
		with gzip.open(path, "rb") as stream:
			for block in iter(lambda: stream.read(1024 * 1024), b""):
				decoded.update(block)
				decoded_size += len(block)
		with gzip.open(path, "rt", encoding="utf-8", newline="") as stream:
			row_count = sum(1 for _ in csv.DictReader(stream))
		inventory.append({"path": filename, "sha256": digest, "bytes": size,
			"contentSha256": decoded.hexdigest(), "contentBytes": decoded_size, "rowCount": row_count})
	return inventory


def _json_numeric_value(raw: str) -> float | None:
	if raw in (None, "", NULL):
		return None
	try:
		value = json.loads(raw)
		while isinstance(value, dict) and "value" in value:
			value = value["value"]
		number = float(value)
		return number if math.isfinite(number) else None
	except (ValueError, TypeError, json.JSONDecodeError):
		return None


def _render_charts(tables: dict[str, list[dict]], staging: Path) -> list[dict]:
	import matplotlib
	matplotlib.use("Agg")
	import matplotlib.pyplot as plt
	charts = []
	colors = {"W01": "#1f77b4", "W02": "#ff7f0e", "W03": "#2ca02c", "W04": "#d62728"}
	styles = {"E01": "-", "E02": "--", "E03": "-.", "E04": ":"}
	variants = VARIANTS

	def save(fig, filename: str, sources: list[str]):
		path = staging / filename
		fig.savefig(path, dpi=145, bbox_inches="tight")
		plt.close(fig)
		digest, size = sha256_file(path)
		charts.append({"path": filename, "sha256": digest, "bytes": size,
			"environmentDependent": True, "sourceTables": sources})

	source_rows = tables["source_component_references.csv.gz"]
	fig, axes = plt.subplots(4, 3, figsize=(15, 11), sharex=True)
	for i, fixture in enumerate(FIXTURES):
		for j, variant in enumerate(variants):
			ax = axes[i][j]
			rows = sorted((row for row in source_rows if row["fixtureId"] == fixture and row["variantId"] == variant),
						  key=lambda row: int(row["scheduledOrdinal"]))
			x = [int(row["scheduledOrdinal"]) for row in rows]
			ax.plot(x, [float(row["sourceValue"]) for row in rows], color="black", linewidth=.8, label="total source")
			for component, color in (("trend", "#1f77b4"), ("periodic", "#ff7f0e"), ("irregular", "#2ca02c"),
									 ("event150", "#d62728"), ("event163", "#9467bd")):
				vals = [float(row[component]) for row in rows]
				if any(value != 0 for value in vals):
					ax.plot(x, vals, color=color, linewidth=.75, label=component)
			ax.set_title(f"{fixture} / {variant}", fontsize=8)
			ax.grid(alpha=.2)
			if i == 3:
				ax.set_xlabel("scheduled source ordinal")
			if j == 0:
				ax.set_ylabel("source-value")
	axes[0][0].legend(fontsize=6, ncol=2)
	fig.suptitle("Frozen source totals and known components (component scales are not additive on the plot)")
	save(fig, "source_components_by_fixture_variant.png", ["source_component_references.csv.gz"])

	wave = tables["analytical_waveform_checks.csv.gz"]
	fig, axes = plt.subplots(4, 3, figsize=(15, 12), sharex=False)
	for i, fixture in enumerate(FIXTURES):
		for j, variant in enumerate(variants):
			ax = axes[i][j]
			for transform in TRANSFORMS:
				for domain, sign in (("Levels", 1), ("EndpointAlignedResiduals", -1)):
					rows = [r for r in wave if r["fixtureId"] == fixture and r["variantId"] == variant and
							r["analysisScheduleOrdinal"] == "22" and r["windowIdentifier"] == "W02" and
							r["transformationIdentifier"] == transform and r["domain"] == domain and
							r["actual"] != NULL]
					rows.sort(key=lambda r: int(r["scheduledCoordinate"]))
					if rows:
						ax.plot([int(r["scheduledCoordinate"]) for r in rows],
								[float(r["actual"]) * sign for r in rows], linestyle=styles[transform],
								color=colors["W02"], alpha=.8, label=f"{transform} {domain}")
			if variant == "compressed-d180":
				ax.axvline(180, color="#7f7f7f", linestyle=":", linewidth=.8)
			if variant == "delayed-d249":
				ax.axvline(249, color="#9467bd", linestyle=":", linewidth=.8)
			ax.set_title(f"{fixture} / {variant}", fontsize=8)
			ax.grid(alpha=.2)
			if i == 3:
				ax.set_xlabel("scheduled coordinate (levels; sign-reversed residual)")
			if j == 0:
				ax.set_ylabel("source-value / residual sign reversed")
	axes[0][0].legend(fontsize=5, ncol=2)
	fig.suptitle("Terminal-origin W02 accepted levels and endpoint-aligned residuals (residual sign reversed for visibility)")
	save(fig, "terminal_transformed_levels_and_residuals.png", ["analytical_waveform_checks.csv.gz"])

	event_rows = tables["L12_event_response_waveforms.csv.gz"]
	for domain, filename, label in (("Levels", "L12_event_component_levels.png", "event-component level"),
									("FirstDifferences", "L12_event_component_differences.png", "event-component difference")):
		fig, axes = plt.subplots(2, 3, figsize=(14, 7), sharex=True)
		for i, event_ordinal in enumerate((150, 163)):
			for j, variant in enumerate(variants):
				ax = axes[i][j]
				for transform in TRANSFORMS:
					rows = [r for r in event_rows if r["eventOrdinal"] == str(event_ordinal) and
						r["variantId"] == variant and r["transformationIdentifier"] == transform and
						r["domain"] == domain and r["actualEventComponent"] != NULL]
					rows.sort(key=lambda r: int(r["eventRelativeCoordinate"]))
					if rows:
						ax.plot([int(r["eventRelativeCoordinate"]) for r in rows],
								[float(r["actualEventComponent"]) for r in rows], linestyle=styles[transform],
								color=colors["W02"], marker="o", markersize=2, label=transform)
				ax.axvline(0, color="black", linewidth=.8)
				ax.set_title(f"L12 s={event_ordinal} / {variant}", fontsize=8)
				ax.grid(alpha=.2)
				if i == 1:
					ax.set_xlabel("scheduled-session coordinate relative to event")
				if j == 0:
					ax.set_ylabel(label)
		handles, labels = axes[0][0].get_legend_handles_labels()
		if handles:
			axes[0][0].legend(handles, labels, fontsize=7)
		fig.suptitle(f"L12 {label}: selected principal W02 event component, separate from total signal")
		save(fig, filename, ["L12_event_response_selection.csv.gz", "L12_event_response_waveforms.csv.gz"])

	c01 = tables["C01_population_associations.csv.gz"]
	ratio_metric = "aetherion.descriptive.comparison.roughness-ratio.v1"
	fig, axes = plt.subplots(1, 2, figsize=(12, 4))
	for role, ax in zip(("complete-fourway-primary", "pair-specific-supplementary"), axes):
		rows = [r for r in c01 if r["populationRole"] == role and r.get("metricIdentifier") == ratio_metric and
				r.get("viewStatus") == "Available" and r.get("viewValueJson") not in (NULL, "")]
		by_transform = defaultdict(list)
		for row in rows:
			value = _json_numeric_value(row["viewValueJson"])
			if value is not None:
				by_transform[row["transformationIdentifier"]].append(value)
		present = [transform for transform in TRANSFORMS if by_transform[transform]]
		if present:
			ax.boxplot([by_transform[transform] for transform in present], tick_labels=present, showfliers=False)
		else:
			ax.text(.5, .5, "no defined accepted ratios", ha="center", va="center", transform=ax.transAxes)
		ax.axhline(1, color="black", linewidth=.8, linestyle=":")
		ax.set_title(role)
		ax.set_ylabel("accepted C01 roughness ratio (descriptive)")
		ax.grid(axis="y", alpha=.2)
	fig.suptitle("C01 matched-support transformation sensitivity; no signal-quality interpretation")
	save(fig, "C01_roughness_and_direction.png", ["C01_population_associations.csv.gz"])

	c02 = tables["C02_training_window_comparisons.csv.gz"]
	fig, ax = plt.subplots(figsize=(10, 5))
	candidates = [r for r in c02 if r.get("metricIdentifier") == "aetherion.descriptive.signal.standard-deviation.population.v1"]
	if candidates:
		for window in ("W01", "W03", "W04"):
			subset = [r for r in candidates if r.get("alternateWindow") == window and r.get("transformationIdentifier") == "E01"]
			vals = []
			for row in subset:
				raw = row.get("signedDifferenceJson", row.get("signedDifference", NULL))
				value = _json_numeric_value(raw)
				if value is not None:
					vals.append(value)
			if vals:
				ax.plot([window] * len(vals), vals, marker="o", linestyle="none", alpha=.18, color=colors[window])
				ax.plot([window], [sum(vals) / len(vals)], marker="D", color=colors[window], label=f"{window} mean of defined differences")
	ax.axhline(0, color="black", linewidth=.8)
	ax.set_ylabel("alternate minus W02 population SD (source-value)")
	ax.set_xlabel("accepted alternate full window (all 23 scheduled origins retained in table)")
	ax.set_title("C02 full-window sensitivity; not a matched-coordinate comparison")
	ax.grid(alpha=.2)
	if ax.get_legend_handles_labels()[0]:
		ax.legend(fontsize=8)
	save(fig, "C02_window_sensitivity.png", ["C02_training_window_comparisons.csv.gz"])

	d06 = tables["D06_C03_common_coordinates.csv.gz"]
	fig, ax = plt.subplots(figsize=(10, 5))
	shown = [r for r in d06 if r.get("fixtureId") in ("L10", "L12") and r.get("variantId") == "baseline" and
		r.get("transformationIdentifier") in ("E02", "E04") and r.get("domain") == "Levels" and
		r.get("primary") == "true" and r.get("alternateWindow") == "W01" and r.get("status") == "Available"]
	for fixture in ("L10", "L12"):
		for transform in ("E02", "E04"):
			rows = sorted((r for r in shown if r.get("fixtureId") == fixture and
				r.get("transformationIdentifier") == transform), key=lambda row: int(row["scheduleOrdinal"]))
			points = [(int(row["scheduleOrdinal"]), _json_numeric_value(row.get("signedDifferenceSummaryJson", NULL)))
					  for row in rows]
			points = [(x, y) for x, y in points if y is not None]
			if points:
				ax.plot([x for x, _ in points], [y for _, y in points], linestyle=styles[transform],
						label=f"{fixture} {transform}")
	ax.axhline(0, color="black", linewidth=.8)
	ax.set_ylabel("accepted C03 mean signed difference (source-value)")
	ax.set_xlabel("accepted schedule ordinal (W01 versus W02; matrix-wide primary)")
	ax.set_title("C03 common-coordinate evidence; pair-specific support remains separate in the table")
	ax.legend()
	ax.grid(alpha=.2)
	save(fig, "C03_common_coordinate_differences.png", ["D06_C03_common_coordinates.csv.gz", "D11_selected_agreement.csv.gz"])

	mappings = tables["source_variant_mappings.csv.gz"]
	fig, axes = plt.subplots(1, 2, figsize=(11, 4))
	for ax, variant, center in ((axes[0], "compressed-d180", 180), (axes[1], "delayed-d249", 249)):
		rows = [r for r in mappings if r["fixtureId"] == "L12" and r["variantId"] == variant and
				abs(int(r["scheduledOrdinal"]) - center) <= 5]
		rows.sort(key=lambda row: int(row["scheduledOrdinal"]))
		x = [int(r["scheduledOrdinal"]) for r in rows]
		y = [int(r["eligibleObservationCoordinate"]) if r["eligibleObservationCoordinate"] != NULL else float("nan") for r in rows]
		ax.plot(x, y, marker="o")
		ax.axvline(center, color="black", linestyle=":")
		ax.set_title(variant)
		ax.set_xlabel("scheduled source ordinal")
		ax.set_ylabel("eligible observation coordinate")
		ax.grid(alpha=.2)
	fig.suptitle("CP2.3 variant mapping boundaries; D249 admission remains origin-cutoff dependent")
	save(fig, "source_variant_mapping_boundaries.png", ["source_variant_mappings.csv.gz", "selected_d09_origins.csv.gz"])
	return charts


def _report_text(identity: str, totals: dict, gates: dict, tables: dict,
				 checks: list[dict], event_selection: list[dict], charts: list[dict], resources: dict) -> str:
	unexpected = sum(row["classification"] == "unexpected" for row in checks)
	component_unexpected = sum(row["status"] == "unexpected" for row in tables["component_decomposition.csv.gz"])
	event_unexpected = sum(row["status"] == "unexpected" for row in tables["L12_event_response_waveforms.csv.gz"])
	checks_by_domain = Counter(row["classification"] for row in checks)
	event_counts = Counter(row["disposition"] for row in event_selection)
	c01 = tables["C01_population_associations.csv.gz"]
	c01_lines = []
	for role in ("complete-fourway-primary", "pair-specific-supplementary"):
		rows = [row for row in c01 if row["populationRole"] == role]
		states = Counter(row.get("viewStatus", "Unavailable") for row in rows)
		c01_lines.append(f"| {role} | {len(rows)} | `{json.dumps(dict(sorted(states.items())), sort_keys=True)}` |")
	c02 = tables["C02_training_window_comparisons.csv.gz"]
	ranges = tables["all_origin_metric_ranges.csv.gz"]
	metric_ids = {
		"mean": "aetherion.descriptive.signal.mean.v1",
		"population SD": "aetherion.descriptive.signal.standard-deviation.population.v1",
		"RMS first difference": "aetherion.descriptive.signal.rms-first-difference.v1",
		"RMS second difference": "aetherion.descriptive.signal.rms-second-difference.v1",
	}
	range_index = {(row["fixtureId"], row["variantId"], row["windowIdentifier"],
		row["transformationIdentifier"], row["metricIdentifier"]): row for row in ranges}
	def describe_range(row: dict | None) -> str:
		if row is None or row["definedOriginCount"] == "0":
			return "unavailable (0/23)"
		return (f"{float(row['meanAcrossDefinedOrigins']):.5g} "
			f"[{float(row['minimumAcrossDefinedOrigins']):.5g}, {float(row['maximumAcrossDefinedOrigins']):.5g}] "
			f"({row['definedOriginCount']}/23)")
	metric_lines = []
	for fixture in FIXTURES:
		for variant in VARIANTS:
			for transform in ("E01", "E04"):
				values = [describe_range(range_index.get((fixture, variant, "W04", transform, metric_id)))
					for metric_id in metric_ids.values()]
				metric_lines.append(f"| {fixture} | {variant} | {transform} | " + " | ".join(values) + " |")
	periodic_lines = []
	for row in tables["ideal_periodic_response.csv.gz"]:
		periodic_lines.append(f"| {row['fixtureId']} | {row['transformationIdentifier']} | "
			f"{row['idealAmplitudeMultiplier']} | {row['idealPhaseDelayObservations']} |")
	c01_ratio = "aetherion.descriptive.comparison.roughness-ratio.v1"
	c01_direction = "aetherion.descriptive.comparison.first-difference-direction-agreement.v1"
	c01_measure_lines = []
	for role in ("complete-fourway-primary", "pair-specific-supplementary"):
		for transform in TRANSFORMS:
			ratio_rows = [row for row in c01 if row["populationRole"] == role and
				row["transformationIdentifier"] == transform and row["metricIdentifier"] == c01_ratio]
			ratio_values = [value for row in ratio_rows if row.get("viewStatus") == "Available" and
				(value := _json_numeric_value(row.get("viewValueJson"))) is not None]
			direction_rows = [row for row in c01 if row["populationRole"] == role and
				row["transformationIdentifier"] == transform and row["metricIdentifier"] == c01_direction]
			direction_available = sum(row.get("viewStatus") == "Available" for row in direction_rows)
			if not ratio_rows:
				ratio_summary, direction_summary = "not applicable (0/0)", "not applicable (0/0)"
			elif ratio_values:
				ratio_summary = (f"{len(ratio_values)}/{len(ratio_rows)}; mean {sum(ratio_values) / len(ratio_values):.5g}; "
					f"range {min(ratio_values):.5g}..{max(ratio_values):.5g}")
				direction_summary = f"{direction_available}/{len(direction_rows)}"
			else:
				ratio_summary = f"0/{len(ratio_rows)}; no defined ratio"
				direction_summary = f"{direction_available}/{len(direction_rows)}"
			c01_measure_lines.append(f"| {role} | {transform} | {ratio_summary} | {direction_summary} |")
	c02_measure_lines = []
	for fixture in FIXTURES:
		for variant in VARIANTS:
			window_values = []
			for window in ("W01", "W03", "W04"):
				rows = [row for row in c02 if row["fixtureId"] == fixture and row["variantId"] == variant and
					row["alternateWindow"] == window and row["transformationIdentifier"] == "E01" and
					row["metricIdentifier"] == metric_ids["population SD"]]
				values = [value for row in rows if row.get("differenceStatus") == "Available" and
					(value := _json_numeric_value(row.get("signedDifferenceJson"))) is not None]
				window_values.append((f"{len(values)}/23; {sum(values) / len(values):.5g}; "
					f"{min(values):.5g}..{max(values):.5g}" if values else f"0/23; unavailable"))
			c02_measure_lines.append(f"| {fixture} | {variant} | " + " | ".join(window_values) + " |")
	d11 = tables["D11_agreement_summary.csv.gz"]
	d11_lines = []
	for role in ("matrix-wide-primary-all-16", "pair-specific-supplementary"):
		for predicate in ("endpoint", "stencil", "context", "numerical"):
			row = next((item for item in d11 if item["fixtureId"] == "L10" and item["variantId"] == "baseline" and
				item["scheduleOrdinal"] == "22" and item["referenceWindow"] == "W02" and
				item["alternateWindow"] == "W01" and item["transformationIdentifier"] == "E01" and
				item["comparisonDomain"] == "Levels" and item["supportRole"] == role and
				item["predicate"] == predicate), None)
			if row:
				d11_lines.append(f"| {role} | {predicate} | {row['establishedTrue']} | "
					f"{row['establishedFalse']} | {row['unestablished']} | {row['denominator']} |")
	interaction_lines = []
	for fixture in ("L10", "L12"):
		selected = [row for row in tables["component_interactions.csv.gz"] if row["fixtureId"] == fixture]
		counts = Counter(row["periodicDirectionRelativeToTrend"] for row in selected)
		interaction_lines.append(f"| {fixture} | {len(selected)} | {counts['reinforcing']} | {counts['opposing']} | "
			f"{counts['neutral']} | {counts['not-compared-noncontiguous-support']} |")
	event_lines = [f"| {row['eventOrdinal']} | {row['variantId']} | {row['transformationIdentifier']} | "
		f"{row['selectedScheduleOrdinal']} | {row['disposition']} |" for row in event_selection]
	chart_lines = "\n".join(f"- `{row['path']}` — source tables: {', '.join(row['sourceTables'])}." for row in charts)
	return f"""# Aetherion A2.1.2.2a.3.3 CP2.3 — Mixed and Irregular Signal Characterization

**Analysis identity:** `{identity}`  
**Starting accepted-main revision:** `d8091778e24f42a79f8f2ec290ea4ff6088655e9`  
**Clean implementation revision:** `{resources['implementationRevision']}`  
**Frozen expectations revision:** `{EXPECTATIONS_REVISION}`  
**Accepted D01–D10 / D11 identities:** `{ORIGINAL_IDENTITY}` / `{D11_IDENTITY}`  
**Scope:** descriptive characterization of known synthetic fixtures and accepted evidence; not an independent confirmatory experiment, stochastic-noise study, production algorithm specification, predictive test, or configuration ranking.

## Integrity, inventory, and provenance

Fresh read-only prerequisite verification passed before CP2.3 outcome inspection. D01–D10, accepted-complete D11 including all D06 associations, accepted CP2.1 and CP2.1 R1, historical CP2.2, and accepted-complete CP2.2 R1 F5 were verified. The CP2.1 R1 and CP2.2 R1 report-copy associations were explicitly checked. Accepted identities remain unchanged. Detailed gate results and source/implementation identities are bound in the package manifest.

The selected accepted evidence reconciles to **{totals['experiments']} experiments, {totals['scheduledOrigins']} scheduled origins, {totals['configurationSlots']} configuration slots, {totals['eligibleConfigurations']} eligible/attempted/successful configurations, {totals['ineligibleConfigurations']} ineligible configurations, {totals['failedConfigurations']} failures, {totals['aggregateRecords']} D08 aggregates, and {totals['aggregateOriginAssociations']} D08A associations**. All 23 origins per experiment and all 16 configuration slots per origin are retained. The separate configuration inventory records every accepted D02 state.

The accepted production metrics and aggregates are preserved, not recomputed: D03, D04/C01, D05/C02, D06/C03, D07/D07C, D08/D08A, D10, and D11 are copied into deterministic package tables with their accepted source identities. Additional source-component references and waveform comparisons are research-only.

## Frozen components and transformation references

L10 is `120 + 0.10*s + round6(2*sin(2*pi*s/16))`; L11 is `125 + round6(3*sin(2*pi*s/20)) + u[s]`; L12 is `110 + 0.08*s + round6(3*sin(2*pi*s/18)) + u[s] + 12*I(s=150) - 8*I(s=163)`; L13 is `140 + u[s]`. The integer-cent sequences are bounded deterministic xorshift-derived fixture components, not random samples. Each source row was checked against an independently implemented frozen-component sum and exact accepted CSV identity.

The exact admitted operand mean is used for each transformed component. Linear-component displacement is `-b*(m-1)/2`, with endpoint residual `+b*(m-1)/2` on complete contiguous support; the rounded periodic component uses its exact frozen operands. The ideal sinusoid response table reports the analytical `H_m(w)` amplitude multiplier and phase delay separately. Accepted numerical checks retain `1e-10 + 1e-11*max(abs(actual),abs(expected))`; the separately stated source-rounding bounds apply only to ideal-versus-rounded sinusoid representation.

L10/L12 component increments are labeled reinforcing/opposing/neutral relative to the positive trend only where scheduled support is contiguous. Total transformed direction is recorded separately. A local sign change does not establish a persistent trend reversal. Smoothing or roughness reduction is not signal improvement.

| Fixture | Component increments | Reinforcing | Opposing | Neutral | Noncontiguous; not compared |
|---|---:|---:|---:|---:|---:|
{chr(10).join(interaction_lines)}

For the listed component-increment records, the trend slopes are +0.10 (L10) and +0.08 (L12) per scheduled observation. The periodic term is compared to that direction only when mapped support is contiguous; the table retains each total transformed first difference separately.

| Periodic fixture | Transform | Ideal amplitude multiplier | Ideal phase delay (observations) |
|---|---|---:|---:|
{chr(10).join(periodic_lines)}

The W04/E01 and W04/E04 all-origin descriptive snapshots below report mean [minimum, maximum] over defined scheduled-origin D03 values and each metric's defined/23 coverage. These are descriptive summaries of overlapping origins, not independent samples; all metrics, statuses, units, support ranges, and origin-level values remain in `all_origin_metric_values.csv.gz` and `all_origin_metric_ranges.csv.gz`.

| Fixture | Variant | Transform | Mean | Population SD | RMS first difference | RMS second difference |
|---|---|---|---|---|---|---|
{chr(10).join(metric_lines)}

## Irregularity, residual composition, and local differences

The L11–L13 irregular contribution and its exact operand SMA, endpoint residual, first difference, and second difference are carried in `component_decomposition.csv.gz`, alongside baseline, trend, periodic, and L12 event terms. Additive decomposition is verified against accepted D09 outputs within the unchanged tolerance. Differences across a mapped scheduled gap retain their operand ordinals and are not compared to a one-session slope. Residuals are endpoint-aligned source-minus-transformed values; they are not labeled noise.

Selected D09 checks: **{len(checks)} expected**, {sum(checks_by_domain[x] for x in ('directly-consistent', 'qualified-consistent', 'unexpected'))} evaluated, {checks_by_domain['directly-consistent']} directly consistent, {checks_by_domain['qualified-consistent']} qualified, {checks_by_domain['not-applicable']} not applicable, {checks_by_domain['unavailable']} unavailable, **{unexpected} unexpected**. Component additivity had {component_unexpected} unexpected comparisons. An unexpected result blocks its affected interpretation; it is not repaired by widening tolerances.

## L12 transient events in the mixed background

The frozen +12 event at scheduled coordinate 150 and −8 event at 163 are each analyzed under all three source variants and four transformations. The W02 principal cell selection requires the earliest actual eligible/successful origin admitting the event and complete D09 support at relative coordinates −1 through m+1 in all four domains. Cell dispositions: `{json.dumps(dict(sorted(event_counts.items())), sort_keys=True)}`. Local event-component response and recovery are separated from the total mixed signal and from training-window retention; no full-window statistic is assumed to cancel or recover merely because the local SMA response ends.

`L12_event_response_waveforms.csv.gz` retains each event component, exact support, the ideal impulse comparison where contiguous, total signal, and disposition. Unexpected ideal-response comparisons: {event_unexpected}. Event availability, fitting membership, transform operands, derivative stencils, and scheduled/physical/eligible coordinates remain distinct.

| Event coordinate | Variant | Transform | Selected W02 origin | Disposition |
|---:|---|---|---:|---|
{chr(10).join(event_lines)}

## Historical-window and transformation sensitivity

C01 contains both complete-fourway-primary and pair-specific-supplementary D04-to-D07 associations, with accepted matched-support quantities, status, and denominator. Ratios and direction behavior are descriptive, not quality rankings.

| C01 population role | Rows | View-status counts |
|---|---:|---|
{chr(10).join(c01_lines)}

| C01 population role | Transform | Roughness ratio defined / scheduled; mean; range | Direction-agreement rows available / scheduled |
|---|---|---|---:|
{chr(10).join(c01_measure_lines)}

C02 compares accepted full-window values against W02 and is not a matched-coordinate estimand. All alternate/reference values, statuses, supports, fitting boundaries, units, and 23-origin coverage remain in `C02_training_window_comparisons.csv.gz`.

Each cell below is defined/23; mean alternate-minus-W02 difference; min..max difference for E01 population SD. Undefined values remain in D05 with their accepted state and reason.

| Fixture | Variant | W01 vs W02 | W03 vs W02 | W04 vs W02 |
|---|---|---|---|---|
{chr(10).join(c02_measure_lines)}

C03 and D11 preserve exact support identities and independent endpoint, ordered-stencil, local-context, and numerical predicates. Numerical equality does not establish support or context identity. The following is a single terminal L10/baseline/W02-vs-W01/E01 level comparison, kept separate by support role; its exact support identities and point evidence remain in D06/D11.

| Support role | D11 predicate | True | False | Unestablished | Denominator |
|---|---|---:|---:|---:|---:|
{chr(10).join(d11_lines)}

## Source variants, charts, and limitations

Compressed-D180 retains the scheduled omission and physical/eligible mapping discontinuity. Delayed-D249 retains the frozen row and its availability time; the last excluding and first admitting origins are selected by actual D02 cutoff values. No source point or origin is synthesized. Each chart declares its source table associations in the manifest.

{chart_lines}

These four source families are deliberately designed and mathematically known. Irregular terms do not represent an external stochastic process; rounded periodic components are not ideal sinusoids; compressed and delayed variants change support and population membership. The finite windows and transformations do not establish general filter quality. Overlapping origins/windows are dependent descriptive records. No p-values, confidence intervals, significance tests, prediction, causal, market/investment, or preferred-configuration claims are made.

Observed resources: {resources['d09QueryCalls']} selective D09 queries / {resources['d09SegmentReads']} segment reads; analysis {resources['analysisElapsedSeconds']:.3f}s; chart generation {resources['chartGenerationElapsedSeconds']:.3f}s; compressed deterministic tables {resources['tableBytes']} bytes; PNGs {resources['chartBytes']} bytes. These measurements are not resource guarantees.
"""


def _identity(manifest: dict) -> str:
	return f"{IDENTITY_SCHEMA}:{hashlib.sha256(canonical_json(manifest).encode('utf-8')).hexdigest()}"


def _is_sha256(value: object) -> bool:
	return isinstance(value, str) and len(value) == 64 and all(char in "0123456789abcdef" for char in value)


def _require_keys(record: object, expected: set[str] | frozenset[str], label: str) -> dict:
	if not isinstance(record, dict) or set(record) != set(expected):
		raise ValueError(f"CP2.3 {label} fields are missing, malformed, or unexpected")
	return record


def _require_positive_int(value: object, label: str, allow_zero: bool = False) -> int:
	if type(value) is not int or value < (0 if allow_zero else 1):
		raise ValueError(f"CP2.3 {label} must be a {'nonnegative' if allow_zero else 'positive'} integer")
	return value


def _require_finite_positive(value: object, label: str) -> float:
	if isinstance(value, bool) or not isinstance(value, (int, float)) or not math.isfinite(value) or value <= 0:
		raise ValueError(f"CP2.3 {label} must be finite and positive")
	return float(value)


def _safe_package_file(directory: Path, value: object, label: str) -> Path:
	if not isinstance(value, str) or "\\" in value:
		raise ValueError(f"CP2.3 {label} path is invalid")
	relative = PurePosixPath(value)
	if relative.is_absolute() or len(relative.parts) != 1 or any(part in ("", ".", "..") for part in relative.parts):
		raise ValueError(f"CP2.3 {label} path is invalid: {value}")
	root = directory.resolve()
	path = (root / relative.name).resolve()
	if path.parent != root:
		raise ValueError(f"CP2.3 {label} path escapes the package: {value}")
	return path


def _validate_recorded_prerequisite_verification(accepted_inputs: dict) -> None:
	verification = _require_keys(accepted_inputs.get("verification"), {
		"d01", "d11", "cp2_1", "cp2_1_r1", "cp2_2", "cp2_2_r1", "verificationSeconds",
	}, "recorded prerequisite verification")
	_require_finite_positive(verification["verificationSeconds"], "recorded prerequisite verification duration")
	d01 = _require_keys(verification["d01"], {
		"acceptedLedgerSha256", "acceptedStudyIdentity", "datasetBytes", "datasetCount", "datasetRows", "datasets",
		"elapsedSeconds", "experimentCount", "inputManifestCount", "inputSegmentDescriptorCount",
		"peakObservedWorkingSetBytes", "readOnly", "verificationImplementationSha256", "verificationSchema",
		"verificationSchemaVersion", "verifiedExtractionIdentity",
	}, "recorded D01-D10 verification")
	if d01["verifiedExtractionIdentity"] != ORIGINAL_IDENTITY or d01["readOnly"] is not True or \
	   d01["verificationSchema"] != "aetherion.a2.long-history-scientific-extraction-verification.v1" or \
	   d01["verificationSchemaVersion"] != 1:
		raise ValueError("CP2.3 recorded D01-D10 verification identity or mode differs")
	for field, expected in (("experimentCount", 45), ("inputManifestCount", 45),
						("inputSegmentDescriptorCount", 1125), ("datasetCount", 11),
						("datasetRows", 2617590), ("datasetBytes", 1509068518)):
		if d01[field] != expected or type(d01[field]) is not int:
			raise ValueError(f"CP2.3 recorded D01-D10 {field} differs")
	for field in ("acceptedLedgerSha256", "verificationImplementationSha256"):
		if not _is_sha256(d01[field]):
			raise ValueError(f"CP2.3 recorded D01-D10 {field} is invalid")
	if not isinstance(d01["acceptedStudyIdentity"], str) or not d01["acceptedStudyIdentity"]:
		raise ValueError("CP2.3 recorded D01-D10 study identity is missing")
	_require_positive_int(d01["verificationSchemaVersion"], "recorded D01-D10 schema version")
	for field in ("elapsedSeconds",):
		_require_finite_positive(d01[field], f"recorded D01-D10 {field}")
	for field in ("peakObservedWorkingSetBytes",):
		_require_positive_int(d01[field], f"recorded D01-D10 {field}")
	datasets = d01["datasets"]
	if not isinstance(datasets, list) or len(datasets) != 11:
		raise ValueError("CP2.3 recorded D01-D10 dataset inventory is incomplete")
	seen_datasets = set()
	rows_sum = bytes_sum = 0
	for item in datasets:
		item = _require_keys(item, {"bytes", "path", "rowCount", "sha256"}, "recorded D01-D10 dataset")
		if not isinstance(item["path"], str) or PurePosixPath(item["path"]).name != item["path"] or \
		   not item["path"].endswith(".csv") or item["path"] in seen_datasets or not _is_sha256(item["sha256"]):
			raise ValueError("CP2.3 recorded D01-D10 dataset path or digest is invalid")
		seen_datasets.add(item["path"])
		rows_sum += _require_positive_int(item["rowCount"], "recorded D01-D10 dataset row count")
		bytes_sum += _require_positive_int(item["bytes"], "recorded D01-D10 dataset byte count")
	if rows_sum != d01["datasetRows"] or bytes_sum != d01["datasetBytes"]:
		raise ValueError("CP2.3 recorded D01-D10 dataset totals do not reconcile")

	d11 = _require_keys(verification["d11"], {
		"acceptedComplete", "acceptedD06RowsReconciled", "agreementExtractionIdentity", "datasetBytes",
		"derivationImplementationSha256", "elapsedSeconds", "originalExtractionIdentity", "readOnly", "rowCount",
		"selectedExperimentCount", "verificationImplementationSha256", "verificationMode", "verificationSchema",
	}, "recorded accepted-complete D11 verification")
	if d11["acceptedComplete"] is not True or d11["readOnly"] is not True or \
	   d11["verificationMode"] != "accepted-complete" or \
	   d11["agreementExtractionIdentity"] != D11_IDENTITY or \
	   d11["originalExtractionIdentity"] != ORIGINAL_IDENTITY or \
	   d11["verificationSchema"] != "aetherion.a2.long-history-c03-agreement-verification.v1":
		raise ValueError("CP2.3 recorded D11 accepted-complete verification differs")
	for field, expected in (("rowCount", 99360), ("acceptedD06RowsReconciled", 99360),
						("selectedExperimentCount", 45), ("datasetBytes", 73246551)):
		if d11[field] != expected or type(d11[field]) is not int:
			raise ValueError(f"CP2.3 recorded D11 {field} differs")
	for field in ("derivationImplementationSha256", "verificationImplementationSha256"):
		if not _is_sha256(d11[field]):
			raise ValueError(f"CP2.3 recorded D11 {field} is invalid")
	_require_finite_positive(d11["elapsedSeconds"], "recorded D11 verification duration")

	checks = (
		("cp2_1", {"acceptedInputsVerified", "analysisIdentity", "chartCount", "tableCount"},
		 CP2_1_IDENTITY, "analysisIdentity", 20, 11),
		("cp2_1_r1", {"acceptedComplete", "chartCount", "refinementIdentity", "tableCount"},
		 CP2_1_R1_IDENTITY, "refinementIdentity", 6, 2),
		("cp2_2", {"acceptedInputsVerified", "analysisIdentity", "chartCount", "expectedChecks", "tableCount", "unexpectedChecks"},
		 CP2_2_IDENTITY, "analysisIdentity", 25, 12),
		("cp2_2_r1", {"acceptedComplete", "chartCount", "identityVerification", "refinementIdentity", "tableCount", "transientCellCount"},
		 CP2_2_R1_IDENTITY, "refinementIdentity", 7, 5),
	)
	for key, expected_keys, expected_identity, identity_key, table_count, chart_count in checks:
		record = _require_keys(verification[key], expected_keys, f"recorded {key} prerequisite verifier")
		if record[identity_key] != expected_identity or record["tableCount"] != table_count or \
		   record["chartCount"] != chart_count:
			raise ValueError(f"CP2.3 recorded {key} prerequisite identity or inventory differs")
		if key.endswith("_r1") and record["acceptedComplete"] is not True:
			raise ValueError(f"CP2.3 recorded {key} prerequisite is not accepted-complete")
		if key == "cp2_1" and record["acceptedInputsVerified"] is not True:
			raise ValueError("CP2.3 recorded CP2.1 accepted-input verification is incomplete")
		if key == "cp2_2" and (record["acceptedInputsVerified"] is not True or
				record["expectedChecks"] != 2893122 or record["unexpectedChecks"] != 0):
			raise ValueError("CP2.3 recorded CP2.2 analytical verification is incomplete")
	if verification["cp2_2_r1"]["identityVerification"] != "accepted-package" or \
	   verification["cp2_2_r1"]["transientCellCount"] != 60:
		raise ValueError("CP2.3 recorded CP2.2 R1 accepted-package verification is incomplete")


def _verify_package(directory: Path, report_copy: Path | None = None,
					accepted_complete: bool = False,
					expected_identity: str | None = ACCEPTED_CP2_3_IDENTITY,
					expected_manifest_sha256: str | None = ACCEPTED_CP2_3_MANIFEST_SHA256) -> dict:
	manifest_path = directory / "analysis_manifest.v1.json"
	manifest_sha256, _ = sha256_file(manifest_path)
	if expected_manifest_sha256 is not None:
		if not _is_sha256(expected_manifest_sha256):
			raise ValueError("CP2.3 expected manifest SHA-256 is malformed")
		if manifest_sha256 != expected_manifest_sha256:
			raise ValueError("CP2.3 accepted-package manifest SHA-256 mismatch")
	if expected_identity is not None:
		prefix, separator, identity_digest = expected_identity.rpartition(":")
		if separator != ":" or prefix != IDENTITY_SCHEMA or not _is_sha256(identity_digest):
			raise ValueError("CP2.3 expected accepted-package identity is malformed")
	manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
	if not isinstance(manifest, dict) or manifest.get("schema") != SCHEMA or \
	   type(manifest.get("schemaVersion")) is not int or manifest["schemaVersion"] != 1:
		raise ValueError("CP2.3 manifest schema/version mismatch")
	material = _require_keys(manifest.get("identityMaterial"), IDENTITY_MATERIAL_KEYS, "identity material")
	for key in IDENTITY_MATERIAL_KEYS:
		if key not in manifest or manifest[key] != material[key]:
			raise ValueError(f"CP2.3 top-level {key} differs from identity material")
	if material["schema"] != SCHEMA or type(material["schemaVersion"]) is not int or material["schemaVersion"] != 1:
		raise ValueError("CP2.3 identity material schema/version is invalid")
	identity = manifest.get("analysisIdentity")
	if not isinstance(identity, str) or identity != _identity(material):
		raise ValueError("CP2.3 analysis identity does not reconcile to identity material")
	if expected_identity is not None and identity != expected_identity:
		raise ValueError("CP2.3 accepted-package identity mismatch")
	accepted_inputs = _require_keys(material["acceptedInputs"],
		set(ACCEPTED_INPUT_IDENTITIES) | {"verification"}, "accepted-input identity")
	for key, expected_identity in ACCEPTED_INPUT_IDENTITIES.items():
		if accepted_inputs[key] != expected_identity:
			raise ValueError(f"CP2.3 accepted input identity association differs: {key}")
	_validate_recorded_prerequisite_verification(accepted_inputs)

	implementation = _require_keys(material["implementation"], {
		"revision", "branch", "workingTree", "expectationsRevision", "files", "pythonVersion", "platform",
	}, "implementation provenance")
	if not isinstance(implementation["revision"], str) or len(implementation["revision"]) != 40 or \
	   any(char not in "0123456789abcdef" for char in implementation["revision"]) or \
	   implementation["branch"] != "draft/A2.1.2.2a.3.3-CP2.3" or implementation["workingTree"] != "clean" or \
	   implementation["expectationsRevision"] != EXPECTATIONS_REVISION or \
	   not isinstance(implementation["pythonVersion"], str) or not implementation["pythonVersion"] or \
	   not isinstance(implementation["platform"], str) or not implementation["platform"]:
		raise ValueError("CP2.3 implementation provenance is malformed")
	expected_implementation_paths = {
		"Aetherion/research/cp2_3/analysis.py", "Aetherion/research/cp2_3/analysis_schema.v1.json",
		"Aetherion/research/cp2_3/analysis_tests.py",
	}
	implementation_files = implementation["files"]
	if not isinstance(implementation_files, list) or len(implementation_files) != len(expected_implementation_paths):
		raise ValueError("CP2.3 implementation file provenance inventory is incomplete")
	implementation_paths = set()
	for item in implementation_files:
		item = _require_keys(item, {"path", "sha256", "bytes"}, "implementation file provenance")
		if item["path"] not in expected_implementation_paths or item["path"] in implementation_paths or \
		   not _is_sha256(item["sha256"]):
			raise ValueError("CP2.3 implementation file provenance is invalid")
		_require_positive_int(item["bytes"], "implementation file byte count")
		implementation_paths.add(item["path"])
	if implementation_paths != expected_implementation_paths:
		raise ValueError("CP2.3 implementation provenance does not bind all required files")

	schema_path = RESEARCH_DIR / "analysis_schema.v1.json"
	schema_digest, schema_bytes = sha256_file(schema_path)
	if material["analysisSchema"] != {"path": schema_path.name, "sha256": schema_digest, "bytes": schema_bytes}:
		raise ValueError("CP2.3 schema digest/size mismatch")
	schema = json.loads(schema_path.read_text(encoding="utf-8"))
	if schema.get("schema") != "aetherion.a2.long-history-cp2-3-mixed-irregular-analysis.v1" or \
	   schema.get("identitySchema") != IDENTITY_SCHEMA or type(schema.get("schemaVersion")) is not int or \
	   schema["schemaVersion"] != 1 or \
	   schema.get("acceptedInputs") != ACCEPTED_INPUT_IDENTITIES or schema.get("tables") != list(TABLE_NAMES) or \
	   schema.get("charts") != list(CHART_NAMES):
		raise ValueError("CP2.3 analysis schema inventory or accepted input identities differ")

	expectations = _require_keys(material["expectations"], {"path", "revision", "sha256", "bytes"},
		"frozen expectations association")
	if expectations["path"] != EXPECTATIONS_PATH or expectations["revision"] != EXPECTATIONS_REVISION or \
	   not _is_sha256(expectations["sha256"]):
		raise ValueError("CP2.3 frozen expectations association is invalid")
	_expectations_path = REPO_ROOT / PurePosixPath(EXPECTATIONS_PATH)
	if sha256_file(_expectations_path) != (expectations["sha256"], expectations["bytes"]):
		raise ValueError("CP2.3 frozen expectations raw identity mismatch")
	_require_positive_int(expectations["bytes"], "frozen expectations byte count")

	source_evidence = _require_keys(material["sourceEvidence"], {
		"frozenFixtureManifest", "boundSourceManifest", "sessionCalendar",
	}, "frozen source evidence")
	expected_source_paths = {
		"frozenFixtureManifest": "long_history_frozen_fixture_manifest.v1.json",
		"boundSourceManifest": "long_history_source_manifest.v1.json",
		"sessionCalendar": "long_history_session_dates.txt",
	}
	for key, expected_path in expected_source_paths.items():
		item = _require_keys(source_evidence[key], {"path", "sha256", "bytes"}, f"{key} source evidence")
		if item["path"] != expected_path or not _is_sha256(item["sha256"]):
			raise ValueError(f"CP2.3 {key} source evidence association is invalid")
		_require_positive_int(item["bytes"], f"{key} source evidence byte count")

	selection = _require_keys(material["selection"], {
		"fixtures", "variants", "windows", "transformations", "originRule", "eventResponseCells",
		"toleranceAbsolute", "toleranceRelative",
	}, "selection contract")
	if selection != {"fixtures": list(FIXTURES), "variants": list(VARIANTS), "windows": list(WINDOWS),
			"transformations": list(TRANSFORMS),
			"originRule": "all 23 scheduled origins in accepted tables; bounded D09 terminal, event, and actual boundary origins",
			"eventResponseCells": 24, "toleranceAbsolute": TOL_ABS, "toleranceRelative": TOL_REL}:
		raise ValueError("CP2.3 frozen selection contract differs")
	if material["reconciliationTotals"] != EXPECTED_TOTALS:
		raise ValueError("CP2.3 reconciliation totals differ from the frozen inventory")

	table_records = material["tables"]
	if not isinstance(table_records, list) or len(table_records) != len(TABLE_NAMES):
		raise ValueError("CP2.3 table inventory is incomplete")
	table_paths = [record.get("path") if isinstance(record, dict) else None for record in table_records]
	if tuple(table_paths) != TABLE_NAMES or len(set(table_paths)) != len(TABLE_NAMES):
		raise ValueError("CP2.3 table inventory is missing, duplicated, or out of schema order")
	schema_table_paths = set(TABLE_NAMES)
	table_rows_by_name = {}
	table_bytes = table_content_bytes = 0
	scope_rows = []
	waveform_counts = defaultdict(Counter)
	component_status_counts = Counter()
	event_status_counts = Counter()
	for item in table_records:
		item = _require_keys(item, {"path", "sha256", "bytes", "contentSha256", "contentBytes", "rowCount"},
			"table artifact identity")
		name = item["path"]
		if name not in schema_table_paths or not _is_sha256(item["sha256"]) or not _is_sha256(item["contentSha256"]):
			raise ValueError(f"CP2.3 table artifact identity is malformed: {name}")
		for field in ("bytes", "contentBytes", "rowCount"):
			_require_positive_int(item[field], f"{name} {field}", allow_zero=(field == "rowCount"))
		path = _safe_package_file(directory, name, "table")
		if not path.is_file() or sha256_file(path) != (item["sha256"], item["bytes"]):
			raise ValueError(f"CP2.3 table raw digest/size mismatch: {name}")
		content, content_size = hashlib.sha256(), 0
		with gzip.open(path, "rb") as stream:
			for block in iter(lambda: stream.read(1024 * 1024), b""):
				content.update(block)
				content_size += len(block)
		if (content.hexdigest(), content_size) != (item["contentSha256"], item["contentBytes"]):
			raise ValueError(f"CP2.3 decoded deterministic table identity mismatch: {name}")
		row_count = 0
		with gzip.open(path, "rt", encoding="utf-8", newline="") as stream:
			reader = csv.DictReader(stream)
			header = reader.fieldnames
			if not header or any(not column for column in header) or len(header) != len(set(header)) or \
			   hashlib.sha256(canonical_json(header).encode("utf-8")).hexdigest() != TABLE_HEADER_SHA256[name]:
				raise ValueError(f"CP2.3 table schema/header mismatch: {name}")
			for row in reader:
				row_count += 1
				if name == "scope_inventory.csv.gz":
					scope_rows.append(row)
				elif name == "analytical_waveform_checks.csv.gz":
					classification = row["classification"]
					if classification not in {"directly-consistent", "qualified-consistent", "not-applicable", "unavailable", "unexpected"}:
						raise ValueError("CP2.3 waveform classification is invalid")
					group = (row["fixtureId"], row["variantId"], row["windowIdentifier"],
							row["transformationIdentifier"], row["domain"])
					waveform_counts[group][classification] += 1
				elif name == "component_decomposition.csv.gz":
					if row["status"] not in {"directly-consistent", "qualified-consistent", "not-applicable", "unavailable", "unexpected"}:
						raise ValueError("CP2.3 component comparison status is invalid")
					component_status_counts[row["status"]] += 1
				elif name == "L12_event_response_waveforms.csv.gz":
					if row["status"] not in {"directly-consistent", "qualified-consistent", "not-applicable", "unavailable", "unexpected"}:
						raise ValueError("CP2.3 event comparison status is invalid")
					event_status_counts[row["status"]] += 1
		if row_count != item["rowCount"] or row_count != TABLE_ROW_COUNTS[name]:
			raise ValueError(f"CP2.3 structural table count differs for {name}: {row_count}")
		table_rows_by_name[name] = row_count
		table_bytes += item["bytes"]
		table_content_bytes += item["contentBytes"]
	if set(schema["tables"]) != set(TABLE_NAMES):
		raise ValueError("CP2.3 table inventory differs from the analysis schema")

	if len(scope_rows) != len(FIXTURES) * len(VARIANTS) or \
	   len({(row["fixtureId"], row["variantId"]) for row in scope_rows}) != len(scope_rows) or \
	   {(row["fixtureId"], row["variantId"]) for row in scope_rows} != {
			(fixture, variant) for fixture in FIXTURES for variant in VARIANTS}:
		raise ValueError("CP2.3 selected experiment inventory does not contain each frozen experiment exactly once")
	count_columns = {
		"scheduledOrigins": "scheduledOrigins", "configurationSlots": "configurationSlots",
		"eligibleConfigurations": "eligibleConfigurations", "attemptedConfigurations": "attemptedConfigurations",
		"successfulConfigurations": "successfulConfigurations", "ineligibleConfigurations": "ineligibleConfigurations",
		"failedConfigurations": "failedConfigurations", "aggregateRecords": "aggregateRecords",
		"aggregateOriginAssociations": "aggregateOriginAssociations",
	}
	observed_totals = {"experiments": len(scope_rows)}
	for total_name, column in count_columns.items():
		try:
			observed_totals[total_name] = sum(int(row[column]) for row in scope_rows)
		except (KeyError, ValueError) as error:
			raise ValueError(f"CP2.3 selected experiment inventory has invalid {column} counts") from error
	if observed_totals != EXPECTED_TOTALS:
		raise ValueError("CP2.3 selected experiment rows do not reconcile with the frozen totals")
	selected_inventory = material["selectedExperimentInventory"]
	if selected_inventory != scope_rows or not _is_sha256(material["selectedExperimentInventorySha256"]) or \
	   hashlib.sha256(canonical_json(scope_rows).encode("utf-8")).hexdigest() != material["selectedExperimentInventorySha256"]:
		raise ValueError("CP2.3 selected experiment inventory identity differs from its verified table")
	expected_sources = [{"fixtureId": row["fixtureId"], "variantId": row["variantId"],
		"sourceChecksumSha256": row["sourceChecksumSha256"], "datasetFingerprint": row["datasetFingerprint"],
		"manifestIdentity": row["manifestIdentity"]} for row in scope_rows]
	for row in expected_sources:
		if not _is_sha256(row["sourceChecksumSha256"]) or not isinstance(row["datasetFingerprint"], str) or \
		   not row["datasetFingerprint"] or not isinstance(row["manifestIdentity"], str) or not row["manifestIdentity"]:
			raise ValueError("CP2.3 selected source identity is malformed")
	if material["selectedSourceIdentities"] != expected_sources:
		raise ValueError("CP2.3 selected source identities differ from the verified experiment table")

	chart_records = material["charts"]
	if not isinstance(chart_records, list) or len(chart_records) != len(CHART_NAMES):
		raise ValueError("CP2.3 chart inventory is incomplete")
	chart_paths = [record.get("path") if isinstance(record, dict) else None for record in chart_records]
	if tuple(chart_paths) != CHART_NAMES or len(set(chart_paths)) != len(CHART_NAMES):
		raise ValueError("CP2.3 chart inventory is missing, duplicated, or out of schema order")
	chart_bytes = 0
	for chart in chart_records:
		chart = _require_keys(chart, {"path", "sha256", "bytes", "environmentDependent", "sourceTables"},
			"chart artifact identity")
		name = chart["path"]
		if name not in CHART_SOURCES or not _is_sha256(chart["sha256"]) or \
		   chart["sourceTables"] != CHART_SOURCES[name] or chart["environmentDependent"] is not True:
			raise ValueError(f"CP2.3 chart source association or artifact identity is invalid: {name}")
		_require_positive_int(chart["bytes"], f"{name} chart byte count")
		path = _safe_package_file(directory, name, "chart")
		if not path.is_file() or sha256_file(path) != (chart["sha256"], chart["bytes"]):
			raise ValueError(f"CP2.3 chart digest/size mismatch: {name}")
		chart_bytes += chart["bytes"]
	if set(schema["charts"]) != set(CHART_NAMES):
		raise ValueError("CP2.3 chart inventory differs from the analysis schema")

	analytic_rows = table_rows_by_name["analytical_waveform_checks.csv.gz"]
	status_names = ("directly-consistent", "qualified-consistent", "not-applicable", "unavailable", "unexpected")
	observed_waveform = Counter()
	for counts in waveform_counts.values():
		observed_waveform.update(counts)
	summary_groups = set()
	with gzip.open(directory / "analytical_check_summary.csv.gz", "rt", encoding="utf-8", newline="") as stream:
		for row in csv.DictReader(stream):
			group = (row["fixtureId"], row["variantId"], row["windowIdentifier"],
					row["transformationIdentifier"], row["domain"])
			if group in summary_groups or group not in waveform_counts:
				raise ValueError("CP2.3 analytical summary contains a duplicate or unsupported group")
			summary_groups.add(group)
			counts = waveform_counts[group]
			try:
				observed = {"expected": int(row["expected"]), "evaluated": int(row["evaluated"]),
					"directlyConsistent": int(row["directlyConsistent"]),
					"qualifiedConsistent": int(row["qualifiedConsistent"]),
					"notApplicable": int(row["notApplicable"]), "unavailable": int(row["unavailable"]),
					"unexpected": int(row["unexpected"])}
			except (KeyError, ValueError) as error:
				raise ValueError("CP2.3 analytical summary has an invalid count") from error
			expected = {"expected": sum(counts.values()),
				"evaluated": counts["directly-consistent"] + counts["qualified-consistent"] + counts["unexpected"],
				"directlyConsistent": counts["directly-consistent"],
				"qualifiedConsistent": counts["qualified-consistent"],
				"notApplicable": counts["not-applicable"], "unavailable": counts["unavailable"],
				"unexpected": counts["unexpected"]}
			if observed != expected:
				raise ValueError("CP2.3 analytical summary counts do not reconcile with waveform rows")
	if summary_groups != set(waveform_counts):
		raise ValueError("CP2.3 analytical summary omits waveform groups")
	analytical_checks = _require_keys(material["analyticalChecks"], {
		"waveformExpected", "waveformEvaluated", "unexpected", "componentDecompositionRows", "componentUnexpected",
		"eventResponseRows", "eventUnexpected",
	}, "analytical verification summary")
	if any(type(value) is not int or value < 0 for value in analytical_checks.values()):
		raise ValueError("CP2.3 analytical verification summary counts are malformed")
	observed_analytical = {
		"waveformExpected": analytic_rows,
		"waveformEvaluated": observed_waveform["directly-consistent"] + observed_waveform["qualified-consistent"] + observed_waveform["unexpected"],
		"unexpected": observed_waveform["unexpected"],
		"componentDecompositionRows": table_rows_by_name["component_decomposition.csv.gz"],
		"componentUnexpected": component_status_counts["unexpected"],
		"eventResponseRows": table_rows_by_name["L12_event_response_waveforms.csv.gz"],
		"eventUnexpected": event_status_counts["unexpected"],
	}
	if analytical_checks != observed_analytical or any(analytical_checks[key] != 0 for key in
		("unexpected", "componentUnexpected", "eventUnexpected")):
		raise ValueError("CP2.3 analytical verification summary differs from table results or reports unexpected results")

	resources = _require_keys(material["resources"], {
		"verificationSeconds", "analysisElapsedSeconds", "chartGenerationElapsedSeconds", "d09QueryCalls",
		"d09SegmentReads", "peakObservedWorkingSetBytes", "tableBytes", "tableContentBytes", "chartBytes",
		"outputStorageConfigurable",
	}, "resource summary")
	for field in ("verificationSeconds", "analysisElapsedSeconds", "chartGenerationElapsedSeconds"):
		_require_finite_positive(resources[field], f"resource {field}")
	for field in ("d09QueryCalls", "d09SegmentReads"):
		_require_positive_int(resources[field], f"resource {field}", allow_zero=True)
	_require_positive_int(resources["peakObservedWorkingSetBytes"], "resource peak working set")
	if resources["tableBytes"] != table_bytes or resources["tableContentBytes"] != table_content_bytes or \
	   resources["chartBytes"] != chart_bytes or resources["outputStorageConfigurable"] is not True:
		raise ValueError("CP2.3 resource summary does not reconcile with verified artifacts")
	if manifest.get("deterministicTablesVersusPng") != \
	   "table content is deterministic; PNG byte encoding is environment-dependent":
		raise ValueError("CP2.3 deterministic table/chart declaration differs")

	report = _require_keys(manifest.get("report"), {
		"path", "sha256", "bytes", "copyRelativePath", "copySha256", "copyBytes", "scientificReportAssociation",
	}, "report association")
	expected_report_copy_path = f"Aetherion/docs/{REPORT_FILENAME}"
	if report["path"] != REPORT_FILENAME or report["copyRelativePath"] != expected_report_copy_path or \
	   report["scientificReportAssociation"] != identity or report["sha256"] != report["copySha256"] or \
	   report["bytes"] != report["copyBytes"] or not _is_sha256(report["sha256"]):
		raise ValueError("CP2.3 package and repository report associations are inconsistent")
	_require_positive_int(report["bytes"], "report byte count")
	report_file = _safe_package_file(directory, report["path"], "report")
	if not report_file.is_file() or sha256_file(report_file) != (report["sha256"], report["bytes"]):
		raise ValueError("CP2.3 package report raw-byte identity mismatch")
	report_text = report_file.read_text(encoding="utf-8")
	if f"**Analysis identity:** `{identity}`" not in report_text:
		raise ValueError("CP2.3 scientific report content is not associated with the manifest identity")
	if accepted_complete and report_copy is None:
		raise ValueError("CP2.3 accepted-complete verification requires the manifest-bound report copy")
	if report_copy is not None:
		expected_copy = (REPO_ROOT / PurePosixPath(expected_report_copy_path)).resolve()
		if report_copy.resolve() != expected_copy:
			raise ValueError("CP2.3 report-copy path does not match the required repository association")
		if not report_copy.is_file() or sha256_file(report_copy) != (report["copySha256"], report["copyBytes"]):
			raise ValueError("CP2.3 report-copy raw-byte identity mismatch")
		if report_copy.read_bytes() != report_file.read_bytes():
			raise ValueError("CP2.3 package report and repository report copy differ")
		accepted_complete = True

	return {
		"analysisIdentity": identity,
		"manifestSha256": manifest_sha256,
		"tableCount": len(table_paths),
		"chartCount": len(chart_paths),
		"verificationMode": "accepted-complete" if accepted_complete else "package-only",
		"acceptedComplete": accepted_complete,
		"identityVerification": "accepted-package" if expected_identity is not None else "internal-consistency",
		"acceptedPackageIdentityPinned": expected_identity is not None,
		"acceptedManifestDigestPinned": expected_manifest_sha256 is not None,
		"acceptedInputIdentityAssociationsVerified": True,
		"recordedPrerequisiteVerificationValidated": True,
		"freshPrerequisiteVerificationPerformed": False,
		"repositoryReportCopyVerified": report_copy is not None,
		"reconciliationTotals": observed_totals,
		"unexpectedWaveformChecks": analytical_checks["unexpected"],
	}


def _build_tables(original_output: Path, d11_output: Path, source_fixtures: Path,
				  artifact_root: Path, ledger: Path) -> tuple[dict, dict, dict, dict]:
	selected = {(fixture, variant) for fixture in FIXTURES for variant in VARIANTS}
	data = {name: _read_selected(original_output / filename, name, selected, ORIGINAL_IDENTITY)
			for name, filename in TABLES.items()}
	for rows in data.values():
		for row in rows:
			row["sourceExtractionIdentity"] = ORIGINAL_IDENTITY
	dates, date_to_ordinal = cp2._date_map(source_fixtures)
	annotations = _validate_annotations(data["D10"], dates)
	sources, components = _read_sources(source_fixtures, data["D01"], date_to_ordinal)
	d08a = _read_selected(original_output / TABLES["D08A"], "D08A", selected, ORIGINAL_IDENTITY)
	d11 = _read_selected(d11_output / D11_FILE, "D11", selected, D11_IDENTITY)
	for row in d08a:
		row["sourceExtractionIdentity"] = ORIGINAL_IDENTITY
	for row in d11:
		row["sourceExtractionIdentity"] = D11_IDENTITY
	scope, origin_rows, totals = _reconcile_inventory(data, d08a, d11)
	origins_by_exp, configs = _d02_maps(data["D02"])
	c01 = []
	for role in ("complete-fourway-primary", "pair-specific-supplementary"):
		c01.extend(cp21._c01_population_view(data["D04"], data["D07"], role))
	c01.sort(key=lambda row: (FIXTURES.index(row["fixtureId"]), VARIANTS.index(row["variantId"]),
		int(row["scheduleOrdinal"]), WINDOWS.index(row["windowIdentifier"]),
		TRANSFORMS.index(row["transformationIdentifier"]), row["metricIdentifier"], row["populationRole"]))
	ranges = cp2._origin_ranges(data["D03"], data["D02"])
	d11_summary = _d11_summary(d11)
	mapping_rows, source_component_rows = _source_mapping_rows(sources, components, dates)
	periodic_rows = _periodic_reference_rows()
	selection, selection_rows = _boundary_selections(origins_by_exp, configs, sources, annotations, date_to_ordinal)
	diagnostics = {"queryCalls": 0, "segmentReads": 0}
	d01_identity = {(row["fixtureId"], row["variantId"]): row["manifestIdentity"] for row in data["D01"]}
	l12_dispositions, event_data = _select_l12_event_origins(origins_by_exp, configs, annotations,
		sources, components, dates, date_to_ordinal, artifact_root, ledger, d01_identity,
		selection, selection_rows, diagnostics)
	selected_responses = event_data["responses"]
	original_reader = extraction.segmented._read_segment
	def counted_reader(*args, **kwargs):
		diagnostics["segmentReads"] += 1
		return original_reader(*args, **kwargs)
	extraction.segmented._read_segment = counted_reader
	waveform_checks, component_rows, context_rows = [], [], []
	try:
		for (key, ordinal), roles in sorted(selection.items(), key=lambda item: (FIXTURES.index(item[0][0][0]),
				VARIANTS.index(item[0][0][1]), item[0][1])):
			origin = origins_by_exp[key][ordinal]
			response = selected_responses.get((key, ordinal))
			if response is None:
				response = _query_response(key, ordinal, artifact_root, ledger, d01_identity, diagnostics)
			checks, _, contexts = cp2._waveform_records(key, origin, {}, response, sources[key], date_to_ordinal,
				configs[(key, ordinal)])
			for row in checks:
				row["metricIdentifier"] = row["metricIdentifier"].replace("cp2_2", "cp2_3")
				row["selectionRoles"] = ";".join(sorted(roles))
				row["sourceExtractionIdentity"] = ORIGINAL_IDENTITY
			for row in contexts:
				row["selectionRoles"] = ";".join(sorted(roles))
			waveform_checks.extend(checks)
			context_rows.extend(contexts)
			component_rows.extend(_component_output_rows(key, origin, response, sources[key], date_to_ordinal,
				components[key]))
	finally:
		extraction.segmented._read_segment = original_reader
	component_interactions = _interaction_rows(component_rows)
	event_waveforms = _make_event_waveforms(selection_rows, component_rows, l12_dispositions)
	analytical_unexpected = sum(row["classification"] == "unexpected" for row in waveform_checks)
	component_unexpected = sum(row["status"] == "unexpected" for row in component_rows)
	event_unexpected = sum(row["status"] == "unexpected" for row in event_waveforms)
	if analytical_unexpected or component_unexpected or event_unexpected:
		raise ValueError(f"unexpected analytical results block CP2.3: D09={analytical_unexpected}, components={component_unexpected}, events={event_unexpected}")
	selected_origin_rows = []
	for (key, ordinal), roles in sorted(selection.items(), key=lambda item: (item[0][0], item[0][1])):
		origin = origins_by_exp[key][ordinal]
		selected_origin_rows.append({"fixtureId": key[0], "variantId": key[1],
			"scheduleOrdinal": str(ordinal), "scheduledSessionOrdinal": origin["scheduledSessionOrdinal"],
			"sessionDate": origin["sessionDate"], "originCutoffUtc": origin["originCutoffUtc"],
			"selectionRoles": ";".join(sorted(roles)), "selectedConfigurationCount": "16",
			"sourceExtractionIdentity": ORIGINAL_IDENTITY})
	tables = {
		"scope_inventory.csv.gz": scope,
		"origin_inventory.csv.gz": origin_rows,
		"configuration_inventory.csv.gz": data["D02"],
		"all_origin_metric_values.csv.gz": data["D03"],
		"all_origin_metric_ranges.csv.gz": ranges,
		"C01_population_associations.csv.gz": c01,
		"C02_training_window_comparisons.csv.gz": data["D05"],
		"D06_C03_common_coordinates.csv.gz": data["D06"],
		"D07_selected_membership.csv.gz": data["D07"],
		"D07C_population_coverage.csv.gz": data["D07C"],
		"D08_selected_aggregates.csv.gz": data["D08"],
		"D08A_aggregate_origin_associations.csv.gz": d08a,
		"D10_selected_annotations.csv.gz": annotations,
		"source_variant_mappings.csv.gz": mapping_rows,
		"source_component_references.csv.gz": source_component_rows,
		"ideal_periodic_response.csv.gz": periodic_rows,
		"selected_d09_origins.csv.gz": selection_rows,
		"d09_selection_candidates.csv.gz": event_data["candidates"],
		"analytical_waveform_checks.csv.gz": waveform_checks,
		"analytical_check_summary.csv.gz": _summary_checks(waveform_checks),
		"component_decomposition.csv.gz": component_rows,
		"component_interactions.csv.gz": component_interactions,
		"L12_event_response_selection.csv.gz": l12_dispositions,
		"L12_event_response_waveforms.csv.gz": event_waveforms,
		"D11_selected_agreement.csv.gz": d11,
		"D11_agreement_summary.csv.gz": d11_summary,
		"transformation_context_associations.csv.gz": context_rows,
	}
	if tuple(tables) != TABLE_NAMES:
		raise ValueError("CP2.3 deterministic table inventory does not match implementation schema")
	return tables, totals, {"waveforms": waveform_checks, "eventSelection": l12_dispositions,
		"verification": {"unexpectedWaveform": analytical_unexpected, "unexpectedComponents": component_unexpected,
			"unexpectedEventResponse": event_unexpected}}, diagnostics


def run_analysis(original_output: Path, d11_output: Path, artifact_root: Path, ledger: Path,
				 source_fixtures: Path, cp2_1_package: Path, cp2_1_r1_package: Path,
				 cp2_2_package: Path, cp2_2_r1_package: Path, cp2_1_r1_report_copy: Path,
				 cp2_2_report_copy: Path, cp2_2_r1_report_copy: Path,
				 output: Path, report_copy: Path) -> dict:
	implementation = _git_provenance()
	output, report_copy = output.resolve(), report_copy.resolve()
	if output.exists() or report_copy.exists():
		raise ValueError("CP2.3 package and report destinations must not exist")
	gates = _verify_prerequisites(original_output, d11_output, artifact_root, ledger,
		source_fixtures, cp2_1_package, cp2_1_r1_package, cp2_2_package,
		cp2_2_r1_package, cp2_1_r1_report_copy, cp2_2_report_copy, cp2_2_r1_report_copy)
	analysis_started = time.perf_counter()
	tables, totals, scientific, diagnostics = _build_tables(original_output, d11_output,
		source_fixtures, artifact_root, ledger)
	analysis_elapsed = time.perf_counter() - analysis_started
	def build(staging: Path) -> dict:
		for filename, rows in tables.items():
			cp2._write_csv_gz(staging / filename, rows)
		chart_started = time.perf_counter()
		charts = _render_charts(tables, staging)
		chart_elapsed = time.perf_counter() - chart_started
		table_inventory = _table_inventory(staging, TABLE_NAMES)
		schema_path = RESEARCH_DIR / "analysis_schema.v1.json"
		schema_identity = {"path": schema_path.name, "sha256": sha256_file(schema_path)[0],
						   "bytes": schema_path.stat().st_size}
		expectation_file = REPO_ROOT / EXPECTATIONS_PATH
		expectation_identity = {"path": EXPECTATIONS_PATH, "revision": EXPECTATIONS_REVISION,
			"sha256": sha256_file(expectation_file)[0], "bytes": expectation_file.stat().st_size}
		source_manifest = source_fixtures / "long_history_frozen_fixture_manifest.v1.json"
		bound_manifest = source_fixtures / "long_history_source_manifest.v1.json"
		date_file = source_fixtures / "long_history_session_dates.txt"
		accepted_inputs = {"originalExtractionIdentity": ORIGINAL_IDENTITY, "d11ExtractionIdentity": D11_IDENTITY,
			"cp2_1AnalysisIdentity": CP2_1_IDENTITY, "cp2_1R1Identity": CP2_1_R1_IDENTITY,
			"cp2_2AnalysisIdentity": CP2_2_IDENTITY, "cp2_2R1Identity": CP2_2_R1_IDENTITY,
			"verification": gates}
		selected_sources = [{"fixtureId": row["fixtureId"], "variantId": row["variantId"],
			"sourceChecksumSha256": row["sourceChecksumSha256"], "datasetFingerprint": row["datasetFingerprint"],
			"manifestIdentity": row["manifestIdentity"]} for row in tables["scope_inventory.csv.gz"]]
		source_material = {"frozenFixtureManifest": {"path": source_manifest.name,
			"sha256": sha256_file(source_manifest)[0], "bytes": source_manifest.stat().st_size},
			"boundSourceManifest": {"path": bound_manifest.name, "sha256": sha256_file(bound_manifest)[0],
				"bytes": bound_manifest.stat().st_size},
			"sessionCalendar": {"path": date_file.name, "sha256": sha256_file(date_file)[0],
				"bytes": date_file.stat().st_size}}
		table_rows = {row["path"]: row["rowCount"] for row in table_inventory}
		resources = {"verificationSeconds": gates["verificationSeconds"],
			"analysisElapsedSeconds": analysis_elapsed, "chartGenerationElapsedSeconds": chart_elapsed,
			"d09QueryCalls": diagnostics["queryCalls"], "d09SegmentReads": diagnostics["segmentReads"],
			"peakObservedWorkingSetBytes": cp21._memory_observation().get("peakObservedWorkingSetBytes"),
			"tableBytes": sum(row["bytes"] for row in table_inventory),
			"tableContentBytes": sum(row["contentBytes"] for row in table_inventory),
			"chartBytes": sum(row["bytes"] for row in charts), "outputStorageConfigurable": True}
		identity_material = {"schema": SCHEMA, "schemaVersion": 1,
			"implementation": implementation, "analysisSchema": schema_identity,
			"expectations": expectation_identity, "acceptedInputs": accepted_inputs,
			"selectedExperimentInventory": tables["scope_inventory.csv.gz"],
			"selectedExperimentInventorySha256": hashlib.sha256(canonical_json(tables["scope_inventory.csv.gz"]).encode("utf-8")).hexdigest(),
			"sourceEvidence": source_material, "selectedSourceIdentities": selected_sources,
			"selection": {"fixtures": list(FIXTURES), "variants": list(VARIANTS), "windows": list(WINDOWS),
				"transformations": list(TRANSFORMS), "originRule": "all 23 scheduled origins in accepted tables; bounded D09 terminal, event, and actual boundary origins",
				"eventResponseCells": len(scientific["eventSelection"]),
				"toleranceAbsolute": TOL_ABS, "toleranceRelative": TOL_REL},
			"reconciliationTotals": totals, "tables": table_inventory, "charts": charts,
			"analyticalChecks": {"waveformExpected": len(scientific["waveforms"]),
				"waveformEvaluated": sum(row["classification"] in ("directly-consistent", "qualified-consistent", "unexpected")
					for row in scientific["waveforms"]),
				"unexpected": scientific["verification"]["unexpectedWaveform"],
				"componentDecompositionRows": table_rows["component_decomposition.csv.gz"],
				"componentUnexpected": scientific["verification"]["unexpectedComponents"],
				"eventResponseRows": table_rows["L12_event_response_waveforms.csv.gz"],
				"eventUnexpected": scientific["verification"]["unexpectedEventResponse"]},
			"resources": resources}
		identity = _identity(identity_material)
		report_path = staging / REPORT_FILENAME
		report_path.write_text(_report_text(identity, totals, gates, tables,
			scientific["waveforms"], scientific["eventSelection"], charts,
			{**resources, "implementationRevision": implementation["revision"]}),
			encoding="utf-8", newline="\n")
		report_digest, report_bytes = sha256_file(report_path)
		manifest = {**identity_material, "identityMaterial": identity_material, "analysisIdentity": identity,
			"report": {"path": REPORT_FILENAME, "sha256": report_digest, "bytes": report_bytes,
				"copyRelativePath": report_copy.relative_to(REPO_ROOT).as_posix(),
				"copySha256": report_digest, "copyBytes": report_bytes,
				"scientificReportAssociation": identity},
			"reconciliationTotals": totals,
			"deterministicTablesVersusPng": "table content is deterministic; PNG byte encoding is environment-dependent"}
		(staging / "analysis_manifest.v1.json").write_text(json.dumps(manifest, ensure_ascii=False,
			sort_keys=True, indent=2, allow_nan=False) + "\n", encoding="utf-8", newline="\n")
		_verify_package(staging, expected_identity=None, expected_manifest_sha256=None)
		return {"analysisIdentity": identity, "tableCount": len(table_inventory), "chartCount": len(charts),
			"resources": resources, "reportBytes": report_bytes, "tableRows": table_rows}
	output.parent.mkdir(parents=True, exist_ok=True)
	staging = Path(tempfile.mkdtemp(prefix=f".{output.name}.staging-", dir=output.parent))
	try:
		result = build(staging)
		if output.exists():
			raise ValueError("CP2.3 output destination appeared during staging")
		os.replace(staging, output)
		report_source = output / REPORT_FILENAME
		_atomic_write(report_copy, report_source.read_bytes())
		verification = _verify_package(output, report_copy, accepted_complete=True,
			expected_identity=None, expected_manifest_sha256=None)
		return {**result, **verification, "freshPrerequisiteVerificationPerformed": True,
			"prerequisiteVerificationMode": "freshly-executed-and-recorded"}
	except BaseException:
		if staging.exists():
			shutil.rmtree(staging)
		raise


def _atomic_write(path: Path, content: bytes) -> None:
	if path.exists():
		raise ValueError(f"CP2.3 report destination already exists: {path}")
	path.parent.mkdir(parents=True, exist_ok=True)
	fd, temporary_name = tempfile.mkstemp(prefix=f".{path.name}.staging-", dir=path.parent)
	temporary = Path(temporary_name)
	try:
		with os.fdopen(fd, "wb") as stream:
			stream.write(content)
		if path.exists():
			raise ValueError(f"CP2.3 report destination appeared during publication: {path}")
		os.replace(temporary, path)
	except BaseException:
		if temporary.exists():
			temporary.unlink()
		raise


def main(argv: list[str] | None = None) -> int:
	parser = argparse.ArgumentParser(description=__doc__)
	sub = parser.add_subparsers(dest="command", required=True)
	build = sub.add_parser("build")
	for option in ("original-output", "d11-output", "artifact-root", "ledger", "source-fixtures",
				   "cp2-1-package", "cp2-1-r1-package", "cp2-2-package", "cp2-2-r1-package",
				   "cp2-1-r1-report-copy", "cp2-2-report-copy", "cp2-2-r1-report-copy", "output", "report-copy"):
		build.add_argument(f"--{option}", type=Path, required=True)
	verify = sub.add_parser("verify")
	verify.add_argument("--output", type=Path, required=True)
	verify.add_argument("--report-copy", type=Path)
	verify.add_argument("--accepted-complete", action="store_true",
			help="require and verify the manifest-bound repository report copy")
	verify.add_argument("--expected-identity", default=ACCEPTED_CP2_3_IDENTITY,
			help="accepted analysis identity to enforce (defaults to the approved CP2.3 identity)")
	verify.add_argument("--expected-manifest-sha256", default=ACCEPTED_CP2_3_MANIFEST_SHA256,
			help="accepted raw manifest SHA-256 to enforce (defaults to the approved CP2.3 manifest)")
	args = parser.parse_args(argv)
	try:
		if args.command == "verify":
			result = _verify_package(args.output, args.report_copy, args.accepted_complete,
				args.expected_identity, args.expected_manifest_sha256)
		else:
			result = run_analysis(args.original_output, args.d11_output, args.artifact_root, args.ledger,
				args.source_fixtures, args.cp2_1_package, args.cp2_1_r1_package, args.cp2_2_package,
				args.cp2_2_r1_package, args.cp2_1_r1_report_copy, args.cp2_2_report_copy,
				args.cp2_2_r1_report_copy, args.output, args.report_copy)
		print(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False))
		return 0
	except (OSError, ValueError, KeyError, TypeError, IndexError, json.JSONDecodeError,
			extraction.ExtractionError, RuntimeError) as error:
		print(f"CP2.3 analysis failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())
