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
import json
import sys
from pathlib import Path

BLOCKING_SEVERITIES = {"high", "critical"}


def main() -> int:
    parser = argparse.ArgumentParser(description="Fail on high or critical NuGet vulnerabilities.")
    parser.add_argument("report", type=Path, help="JSON produced by dotnet list package --vulnerable --format json")
    args = parser.parse_args()

    try:
        report = json.loads(args.report.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError) as error:
        print(f"ERROR: cannot read NuGet audit report ({error})", file=sys.stderr)
        return 1

    findings: list[tuple[str, str, str, str]] = []
    for project in report.get("projects", []):
        project_path = project.get("path", "<unknown project>")
        for framework in project.get("frameworks", []):
            for package_kind in ("topLevelPackages", "transitivePackages"):
                for package in framework.get(package_kind, []):
                    for vulnerability in package.get("vulnerabilities", []):
                        severity = str(vulnerability.get("severity", "unknown"))
                        findings.append(
                            (
                                severity.lower(),
                                project_path,
                                package.get("id", "<unknown package>"),
                                vulnerability.get("advisoryurl", ""),
                            )
                        )

    if not findings:
        print("NuGet audit passed: no known vulnerabilities reported.")
        return 0

    for severity, project_path, package_id, advisory in findings:
        print(f"{severity.upper()}: {package_id} in {project_path} {advisory}".rstrip())

    blocking = [finding for finding in findings if finding[0] in BLOCKING_SEVERITIES]
    if blocking:
        print(f"ERROR: {len(blocking)} high/critical NuGet finding(s).", file=sys.stderr)
        return 1

    print(f"NuGet audit passed the high/critical gate with {len(findings)} lower-severity finding(s).")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
