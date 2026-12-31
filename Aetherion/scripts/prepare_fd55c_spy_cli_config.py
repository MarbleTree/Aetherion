"""Prepare the fixed FD5.5-C CLI input from the exact admitted SPY CSV."""

from __future__ import annotations

import argparse
import csv
import hashlib
import json
import math
from datetime import date
from pathlib import Path
from typing import Any

EXPECTED_COLUMNS = ["Date", "Open", "High", "Low", "Close", "AdjustedClose", "Volume"]
WARMUP_COUNTS = {
    "identity": 0,
    "trailingMa2": 1,
    "trailingMa3": 2,
    "trailingMa5": 4,
}
DEFAULT_MATRIX = Path(__file__).resolve().parents[1] / "samples" / "fd5.5c" / "spy-experiment-matrix.json"


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", required=True, type=Path, help="Path to the externally stored admitted SPY CSV")
    parser.add_argument("--output", required=True, type=Path, help="Generated scientific CLI JSON path")
    parser.add_argument("--matrix", type=Path, default=DEFAULT_MATRIX, help="Fixed FD5.5-C configuration matrix")
    return parser.parse_args()


def load_source(source: Path, matrix: dict[str, Any]) -> tuple[list[float], list[str]]:
    if not source.is_file():
        raise FileNotFoundError(f"Admitted SPY source CSV is missing: {source}")

    raw = source.read_bytes()
    actual_hash = hashlib.sha256(raw).hexdigest()
    expected_hash = matrix["expectedSourceSha256"].lower()
    if actual_hash != expected_hash:
        raise ValueError(f"SPY CSV SHA-256 mismatch: expected {expected_hash}, found {actual_hash}")

    observations: list[float] = []
    dates: list[str] = []
    with source.open("r", encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream)
        if reader.fieldnames != EXPECTED_COLUMNS:
            raise ValueError(f"Unexpected SPY CSV columns: {reader.fieldnames!r}")
        for row_number, row in enumerate(reader, start=2):
            source_date = row["Date"]
            parsed_date = date.fromisoformat(source_date)
            if parsed_date.isoformat() != source_date:
                raise ValueError(f"CSV row {row_number} has a non-ISO session date: {source_date!r}")
            if dates and source_date <= dates[-1]:
                raise ValueError(f"CSV row {row_number} is not strictly later than its preceding session")

            try:
                adjusted_close = float(row["AdjustedClose"])
            except (TypeError, ValueError) as error:
                raise ValueError(f"CSV row {row_number} has an invalid AdjustedClose value") from error
            if not math.isfinite(adjusted_close) or adjusted_close <= 0:
                raise ValueError(f"CSV row {row_number} has a non-finite or non-positive AdjustedClose value")

            dates.append(source_date)
            observations.append(adjusted_close)

    if len(observations) != matrix["expectedObservationCount"]:
        raise ValueError(f"Expected {matrix['expectedObservationCount']} rows, found {len(observations)}")
    if dates[0] != matrix["expectedFirstDate"] or dates[-1] != matrix["expectedLastDate"]:
        raise ValueError(f"Unexpected source date bounds: {dates[0]} through {dates[-1]}")
    endpoint = matrix["absoluteObservationOrigin"] + len(observations) - 1
    if endpoint != matrix["endpointAbsoluteObservationCoordinate"]:
        raise ValueError(f"Unexpected endpoint coordinate: {endpoint}")

    return observations, dates


def build_cli_configuration(matrix: dict[str, Any], observations: list[float], dates: list[str]) -> dict[str, Any]:
    count = len(observations)
    configurations = []
    identifiers: set[str] = set()
    for item in matrix["uniqueConfigurations"]:
        identifier = item["configurationId"]
        if identifier in identifiers:
            raise ValueError(f"Duplicate configuration identifier: {identifier}")
        identifiers.add(identifier)
        window_count = item["windowCount"]
        start_index = count - window_count
        smoothing = item["smoothing"]
        if window_count <= 0 or start_index < WARMUP_COUNTS[smoothing]:
            raise ValueError(f"Configuration {identifier} lacks its actual preceding smoothing warmup")

        configurations.append(
            {
                "configurationId": identifier,
                "observationWindow": {"startIndex": start_index, "count": window_count},
                "smoothing": smoothing,
                "removedComponent": matrix["commonSettings"]["removedComponent"],
                "spectralWindow": matrix["commonSettings"]["spectralWindow"],
                "selection": {
                    "method": matrix["commonSettings"]["selectionMethod"],
                    "topK": item["topK"],
                },
                "reconstructionMethod": item["reconstructionMethod"],
                "reconstructionTarget": matrix["commonSettings"]["reconstructionTarget"],
            }
        )

    referenced = {identifier for references in matrix["experimentReferences"].values() for identifier in references}
    referenced.update(alias["configurationId"] for alias in matrix["configurationAliases"])
    if referenced != identifiers:
        raise ValueError("Experiment references and unique configuration inventory do not agree")

    return {
        "schemaId": "aetherion.scientific-analysis-config.v1",
        "schemaVersion": 1,
        "comparisonId": "fd55c-spy-exploration",
        "outputDirectory": "results",
        "input": {
            "supportId": matrix["supportId"],
            "observations": observations,
            "absoluteObservationOrigin": matrix["absoluteObservationOrigin"],
            "localSampleOrigin": matrix["localSampleOrigin"],
            "sourceUnit": matrix["sourceUnit"],
            "signalUnit": matrix["signalUnit"],
            "observationDates": dates,
        },
        "configurations": configurations,
    }


def main() -> int:
    args = parse_args()
    matrix = json.loads(args.matrix.read_text(encoding="utf-8"))
    if matrix.get("schemaId") != "aetherion.fd5.5c.spy-experiments.v1":
        raise ValueError("Unsupported FD5.5-C experiment matrix schema")
    observations, dates = load_source(args.source, matrix)
    cli_configuration = build_cli_configuration(matrix, observations, dates)

    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(cli_configuration, indent=2) + "\n", encoding="utf-8")
    print(f"Source SHA-256: {hashlib.sha256(args.source.read_bytes()).hexdigest()}")
    print(f"Observations: {len(observations)} ({dates[0]} through {dates[-1]})")
    print(f"Endpoint coordinate: {matrix['endpointAbsoluteObservationCoordinate']}")
    print(f"Unique configurations: {len(cli_configuration['configurations'])}")
    print(f"Prepared CLI input: {args.output.resolve()}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
