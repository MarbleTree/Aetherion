#!/usr/bin/env python3
"""Validate direct C# populated export against accepted monolithic CF1 fixtures."""

import argparse
import json
from pathlib import Path
import sys
import time

import a2_1_2_2a_3_2_segmented_evidence as segmented

FIXTURES = ("F02", "F03", "F04-late", "F05-delayed")
IDENTITY_KEYS = ("specification", "preflight", "executionPolicy", "numericalResult", "resultContent")


def validate(parts_root: Path, output_root: Path, accepted_fixture_root: Path) -> dict:
	output_root.mkdir(parents=True, exist_ok=True)
	if any(output_root.iterdir()):
		raise ValueError("direct-export validation output directory must be empty")
	results = []
	for fixture_id in FIXTURES:
		accepted = accepted_fixture_root / (fixture_id + ".json.gz")
		parts = parts_root / fixture_id
		direct_bundle = output_root / (fixture_id + "-direct")
		converted_bundle = output_root / (fixture_id + "-converted")
		started = time.perf_counter()
		converted_manifest = segmented.create_bundle(accepted, converted_bundle)
		direct_manifest = segmented.create_bundle_from_parts_directory(parts, direct_bundle)
		direct_result = segmented.verify_bundle(direct_bundle)
		converted_result = segmented.verify_bundle(converted_bundle)
		if direct_manifest["identities"] != converted_manifest["identities"]:
			raise ValueError(f"{fixture_id}: direct and monolithic identities differ")
		if direct_manifest["aggregateInventory"] != converted_manifest["aggregateInventory"]:
			raise ValueError(f"{fixture_id}: aggregate operand inventory differs")
		if direct_manifest["candidates"] != converted_manifest["candidates"]:
			raise ValueError(f"{fixture_id}: candidate/configuration inventory differs")
		if direct_manifest["segments"] != converted_manifest["segments"]:
			raise ValueError(f"{fixture_id}: canonical segment content differs from accepted monolithic conversion")
		if any(direct_manifest["identities"][key] != converted_manifest["identities"][key] for key in IDENTITY_KEYS):
			raise ValueError(f"{fixture_id}: an accepted scientific identity changed")
		if direct_result["identities"] != converted_result["identities"]:
			raise ValueError(f"{fixture_id}: independent verifier identity results differ")
		results.append({
			"fixtureId": fixture_id,
			"originCount": direct_result["origins"],
			"successfulCellCount": direct_result["successfulCells"],
			"aggregateCount": direct_result["aggregateCount"],
			"numericalOperationCount": direct_result["numericalOperationCount"],
			"identities": direct_manifest["identities"],
			"canonicalSegmentsByteIdentical": True,
			"directVerificationSeconds": direct_result["diagnostics"]["cf1VerificationSeconds"],
			"convertedVerificationSeconds": converted_result["diagnostics"]["cf1VerificationSeconds"],
			"elapsedSeconds": time.perf_counter() - started,
		})
	return {
		"schema": "aetherion.a2.direct-csharp-segmented-export-validation.v1",
		"schemaVersion": 1,
		"fixtureCount": len(results),
		"allPassed": True,
		"results": results,
	}


def main(argv=None):
	parser = argparse.ArgumentParser(description=__doc__)
	parser.add_argument("parts_root", type=Path)
	parser.add_argument("output_root", type=Path)
	parser.add_argument("accepted_fixture_root", type=Path)
	parser.add_argument("--report", type=Path)
	args = parser.parse_args(argv)
	try:
		result = validate(args.parts_root, args.output_root, args.accepted_fixture_root)
		encoded = json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2) + "\n"
		if args.report:
			args.report.parent.mkdir(parents=True, exist_ok=True)
			args.report.write_text(encoded, encoding="utf-8", newline="\n")
		for item in result["results"]:
			print(f"{item['fixtureId']}: direct C# segments equal accepted monolithic conversion; identities and independent CF1 verification passed")
		print(f"Direct populated C# export equivalence passed for {result['fixtureCount']} fixtures.")
		return 0
	except (OSError, KeyError, TypeError, ValueError, segmented.TransportError) as error:
		print(f"direct C# segmented-export validation failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())