#!/usr/bin/env python3
# Copyright 2026 Anex contributors
# Licensed under the Apache License, Version 2.0 (the "License");
# you may not use this file except in compliance with the License.
# You may obtain a copy of the License at
# http://www.apache.org/licenses/LICENSE-2.0
# Unless required by applicable law or agreed to in writing, software
# distributed under the License is distributed on an "AS IS" BASIS,
# WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
# See the License for the specific language governing permissions and
# limitations under the License.

import argparse
import sys
import xml.etree.ElementTree as ET
from pathlib import Path


def main() -> int:
    parser = argparse.ArgumentParser(description="Enforce aggregate line coverage with optional per-assembly checks from Coverlet Cobertura reports.")
    parser.add_argument("directory", type=Path, help="Directory recursively containing coverage.cobertura.xml files")
    parser.add_argument("--threshold", type=float, default=0.50, help="Minimum aggregate line coverage from 0 to 1 (default: 0.50)")
    parser.add_argument("--assembly-threshold", type=float, help="Optional minimum line coverage for every test assembly")
    args = parser.parse_args()

    if not 0 <= args.threshold <= 1:
        parser.error("--threshold must be between 0 and 1")
    if args.assembly_threshold is not None and not 0 <= args.assembly_threshold <= 1:
        parser.error("--assembly-threshold must be between 0 and 1")

    reports = sorted(args.directory.rglob("coverage.cobertura.xml")) if args.directory.is_dir() else []
    if not reports:
        print(f"ERROR: no coverage.cobertura.xml reports found under {args.directory}", file=sys.stderr)
        return 1

    failed = False
    total_covered = 0
    total_lines = 0
    for report in reports:
        try:
            root = ET.parse(report).getroot()
            line_rate = float(root.attrib["line-rate"])
            valid_lines = int(root.attrib["lines-valid"])
            covered_lines = int(root.attrib["lines-covered"])
        except (OSError, ET.ParseError, KeyError, ValueError) as error:
            print(f"ERROR: {report}: invalid Cobertura report ({error})", file=sys.stderr)
            failed = True
            continue

        total_covered += covered_lines
        total_lines += valid_lines
        percentage = line_rate * 100
        if args.assembly_threshold is not None:
            status = "PASS" if line_rate + 1e-9 >= args.assembly_threshold else "FAIL"
            print(f"{status}: {report.relative_to(args.directory)}: {percentage:.2f}% ({covered_lines}/{valid_lines} lines)")
            failed = failed or status == "FAIL"
        else:
            print(f"REPORT: {report.relative_to(args.directory)}: {percentage:.2f}% ({covered_lines}/{valid_lines} lines)")

    aggregate_rate = total_covered / total_lines if total_lines else 0
    if total_lines:
        print(f"Aggregate line coverage: {aggregate_rate * 100:.2f}% ({total_covered}/{total_lines} lines)")
    threshold_percentage = args.threshold * 100
    if not total_lines or aggregate_rate + 1e-9 < args.threshold:
        print(f"ERROR: aggregate line coverage is below the {threshold_percentage:.0f}% gate.", file=sys.stderr)
        failed = True
    if failed:
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
