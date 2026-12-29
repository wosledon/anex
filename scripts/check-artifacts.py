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
# Modified to avoid false positives on minified property access (2026-12-25).

import argparse
import json
import re
import sys
from pathlib import Path

FORBIDDEN_DIRECTORIES = {".git", "bin", "keys", "node_modules", "obj"}
FORBIDDEN_SUFFIXES = {
    ".db",
    ".db-shm",
    ".db-wal",
    ".env",
    ".key",
    ".p12",
    ".pem",
    ".pfx",
    ".sqlite",
    ".sqlite3",
}
FORBIDDEN_NAMES = {
    ".env",
    "appsettings.development.json",
    "appsettings.local.json",
    "id_ed25519",
    "id_rsa",
    "secrets.json",
}
PRIVATE_KEY_PATTERN = re.compile(
    rb"-----BEGIN (?:RSA |EC |OPENSSH |DSA )?PRIVATE KEY-----"
)
JWT_PATTERN = re.compile(rb"\beyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\b")
CREDENTIAL_PATTERN = re.compile(
    rb"(?i)(?:password|pwd|client[_-]?secret|api[_-]?key)\s*[=:]\s*(?:[\"']([^\"'\r\n]{8,})[\"']|([A-Za-z0-9_\-/+]{8,}))"
)
TEXT_SUFFIXES = {
    ".config",
    ".cs",
    ".csproj",
    ".html",
    ".js",
    ".json",
    ".md",
    ".ps1",
    ".sh",
    ".txt",
    ".xml",
    ".yaml",
    ".yml",
}


def scan_file(path: Path, errors: list[str]) -> None:
    if (
        path.suffix.lower() in FORBIDDEN_SUFFIXES
        or path.name.lower() in FORBIDDEN_NAMES
        or path.name.lower().startswith(".env.")
    ):
        errors.append(f"{path}: forbidden file type or name")
        return

    try:
        if path.stat().st_size > 10 * 1024 * 1024:
            return
        data = path.read_bytes()
    except OSError as error:
        errors.append(f"{path}: cannot read file ({error})")
        return

    if PRIVATE_KEY_PATTERN.search(data) or JWT_PATTERN.search(data):
        errors.append(f"{path}: private key or JWT-like value detected")
        return

    if path.suffix.lower() in TEXT_SUFFIXES:
        for match in CREDENTIAL_PATTERN.finditer(data):
            value = (match.group(1) or match.group(2) or b"").lower()
            if value.startswith((b"${", b"<", b"replace", b"change-me", b"your-")):
                continue
            errors.append(f"{path}: possible inline credential detected")
            break


def check_artifact(root: Path) -> tuple[list[str], int]:
    errors: list[str] = []
    if not root.is_dir():
        return [f"{root}: artifact directory does not exist"], 0
    if root.is_symlink():
        return [f"{root}: artifact root must not be a symlink"], 0

    file_count = 0
    for path in root.rglob("*"):
        relative_parts = {part.lower() for part in path.relative_to(root).parts[:-1]}
        forbidden_directories = relative_parts & FORBIDDEN_DIRECTORIES
        if forbidden_directories:
            errors.append(f"{path}: forbidden directory {sorted(forbidden_directories)[0]}")
            continue
        if path.is_symlink():
            errors.append(f"{path}: symbolic links are not allowed")
            continue
        if path.is_file():
            file_count += 1
            scan_file(path, errors)

    if file_count == 0:
        errors.append(f"{root}: artifact directory is empty")
    return errors, file_count


def main() -> int:
    parser = argparse.ArgumentParser(description="Reject secrets and development data in publish artifacts.")
    parser.add_argument("paths", nargs="+", type=Path, help="Publish output directories to inspect")
    parser.add_argument("--report", type=Path, help="Optional JSON report path")
    args = parser.parse_args()

    errors: list[str] = []
    checked = 0
    for raw_path in args.paths:
        root_errors, file_count = check_artifact(raw_path)
        errors.extend(root_errors)
        checked += file_count

    report = {"files_checked": checked, "errors": errors, "passed": not errors}
    if args.report:
        args.report.parent.mkdir(parents=True, exist_ok=True)
        args.report.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")

    if errors:
        for error in errors:
            print(f"ERROR: {error}", file=sys.stderr)
        print(f"Artifact check failed for {len(errors)} issue(s).", file=sys.stderr)
        return 1

    print(f"Artifact check passed: {checked} file(s), no forbidden data detected.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
