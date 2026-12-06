#!/usr/bin/env python3
"""Read-only integrity check for frozen long-history preflight evidence."""

import argparse
import gzip
import hashlib
import json
from pathlib import Path

MAX_COMPRESSED_BYTES = 32 * 1024 * 1024
MAX_EXPANDED_BYTES = 128 * 1024 * 1024
READ_CHUNK_BYTES = 1024 * 1024


def _read_json(path):
	return json.loads(path.read_text(encoding="utf-8"))


def _sha256(path):
	digest = hashlib.sha256()
	with path.open("rb") as stream:
		for chunk in iter(lambda: stream.read(READ_CHUNK_BYTES), b""):
			digest.update(chunk)
	return digest.hexdigest()


def verify(source_dir, preflight_dir):
	frozen_path = source_dir / "long_history_frozen_fixture_manifest.v1.json"
	frozen = _read_json(frozen_path)
	source_manifest_path = source_dir / frozen["sourceManifestFile"]
	if _sha256(source_manifest_path) != frozen["sourceManifestSha256"]:
		raise ValueError("frozen source evidence manifest digest mismatch")

	report = _read_json(preflight_dir / "preparation_validation_report.v1.json")
	entries = frozen["sources"]
	results = {(row["fixtureId"], row["variantId"]): row for row in report["results"]}
	expected_dirs = {f"{item['fixtureId']}-{item['variantId']}" for item in entries}
	actual_dirs = {path.name for path in preflight_dir.iterdir() if path.is_dir()}
	if len(entries) != 45 or len(results) != 45 or expected_dirs != actual_dirs:
		raise ValueError("frozen source/preflight inventory count or directory mismatch")

	segment_count = 0
	compressed_total = 0
	expanded_total = 0
	for item in entries:
		key = (item["fixtureId"], item["variantId"])
		directory = preflight_dir / f"{key[0]}-{key[1]}"
		manifest = _read_json(directory / "manifest.json")
		fixture = manifest["fixture"]
		if (fixture["id"], fixture["variant"]) != key:
			raise ValueError(f"preflight fixture association mismatch: {key}")
		if fixture["csvSha256"] != item["sourceCsvSha256"]:
			raise ValueError(f"preflight source hash mismatch: {key}")
		if manifest["preflight"]["specificationIdentity"] != item["specificationIdentity"]:
			raise ValueError(f"specification identity mismatch: {key}")
		if manifest["preflight"]["preflightIdentity"] != item["preflightIdentity"]:
			raise ValueError(f"preflight identity mismatch: {key}")
		source = manifest["source"]
		if (source["importId"] != item["importId"]
				or source["sourceFingerprint"] != item["datasetFingerprint"]
				or source["observationCount"] != item["observationCount"]):
			raise ValueError(f"source identity mismatch: {key}")

		expected_segments = item["originSegments"]
		observed_segments = manifest["segmentInventory"]
		if len(expected_segments) != 23 or len(observed_segments) != 23:
			raise ValueError(f"origin segment count mismatch: {key}")
		for expected, observed in zip(expected_segments, observed_segments):
			fields = ("segmentIndex", "sourceScheduledOrdinal", "candidateScheduleOrdinal",
					  "sessionDate", "file", "expandedBytes", "compressedBytes")
			if any(expected[field] != observed[field] for field in fields):
				raise ValueError(f"segment inventory mismatch: {key}/{expected.get('file')}")
			if expected["expandedSha256"] != observed["sha256"]:
				raise ValueError(f"segment digest binding mismatch: {key}/{expected['file']}")

			segment_path = directory / observed["file"]
			if segment_path.is_symlink() or not segment_path.is_file():
				raise ValueError(f"segment is not a regular file: {segment_path}")
			compressed_bytes = segment_path.stat().st_size
			if (compressed_bytes != observed["compressedBytes"]
					or compressed_bytes > MAX_COMPRESSED_BYTES):
				raise ValueError(f"compressed size mismatch or bound exceeded: {segment_path}")
			digest = hashlib.sha256()
			expanded_bytes = 0
			with gzip.open(segment_path, "rb") as stream:
				for chunk in iter(lambda: stream.read(READ_CHUNK_BYTES), b""):
					expanded_bytes += len(chunk)
					if expanded_bytes > MAX_EXPANDED_BYTES:
						raise ValueError(f"expanded segment bound exceeded: {segment_path}")
					digest.update(chunk)
			if (expanded_bytes != observed["expandedBytes"]
					or digest.hexdigest() != observed["sha256"]):
				raise ValueError(f"expanded size or digest mismatch: {segment_path}")
			segment_count += 1
			compressed_total += compressed_bytes
			expanded_total += expanded_bytes

		result = results[key]
		if (result["specificationIdentity"] != item["specificationIdentity"]
				or result["preflightIdentity"] != item["preflightIdentity"]):
			raise ValueError(f"accepted validation report identity mismatch: {key}")

	return len(entries), segment_count, compressed_total, expanded_total


def main():
	parser = argparse.ArgumentParser(description=__doc__)
	parser.add_argument("source_directory", type=Path)
	parser.add_argument("preflight_directory", type=Path)
	args = parser.parse_args()
	variants, segments, compressed, expanded = verify(args.source_directory, args.preflight_directory)
	print(f"PASS: {variants} frozen variants, {segments} origin segments, "
		  f"{compressed} compressed bytes, {expanded} expanded bytes; all source/preflight "
		  "identity bindings and segment digests match.")


if __name__ == "__main__":
	main()
