#!/usr/bin/env python3
"""Render GitHub Release notes grouped by conventional commit type."""

from __future__ import annotations

import argparse
import os
import re
import subprocess
import sys

SECTIONS = (
    ("feat", "Новые возможности"),
    ("fix", "Исправления"),
    ("docs", "Документация"),
    ("test", "Тесты"),
    ("maintenance", "Обслуживание"),
    ("other", "Прочее"),
)

TYPE_TO_SECTION = {
    "feat": "feat",
    "fix": "fix",
    "docs": "docs",
    "test": "test",
    "chore": "maintenance",
    "ci": "maintenance",
    "refactor": "maintenance",
    "perf": "maintenance",
    "style": "maintenance",
    "build": "maintenance",
}

COMMIT_RE = re.compile(r"^([A-Za-z]+)(?:\(([^)]*)\))?!?:\s*(.+)$")


def previous_tag(tag: str) -> str | None:
    result = subprocess.run(
        ["git", "describe", "--tags", "--abbrev=0", f"{tag}^"],
        capture_output=True,
        text=True,
    )
    return result.stdout.strip() if result.returncode == 0 else None


def read_commits(tag: str) -> list[tuple[str, str]]:
    prev = previous_tag(tag)
    revision = f"{prev}..{tag}" if prev else tag
    result = subprocess.run(
        ["git", "log", "--no-merges", "--pretty=format:%H%x09%s", revision],
        capture_output=True,
        text=True,
        check=True,
    )
    commits: list[tuple[str, str]] = []
    for line in result.stdout.splitlines():
        if not line:
            continue
        sha, subject = line.split("\t", 1)
        commits.append((sha, subject))
    return commits


def render(commits: list[tuple[str, str]], server: str, repository: str) -> str:
    grouped: dict[str, list[tuple[str | None, str, str]]] = {
        key: [] for key, _ in SECTIONS
    }
    for sha, subject in commits:
        match = COMMIT_RE.match(subject)
        if match:
            commit_type, scope, description = match.groups()
            section = TYPE_TO_SECTION.get(commit_type.lower())
        else:
            scope, description, section = None, subject, None

        if section is None:
            section = "other"
            scope = None
            description = subject
        grouped[section].append((scope or None, description, sha))

    lines: list[str] = []
    for key, title in SECTIONS:
        entries = grouped[key]
        if not entries:
            continue
        if lines:
            lines.append("")
        lines.append(f"## {title}")
        lines.append("")
        for scope, description, sha in entries:
            prefix = f"**{scope}:** " if scope else ""
            link = f"([{sha[:7]}]({server}/{repository}/commit/{sha}))"
            lines.append(f"- {prefix}{description} {link}")

    return "\n".join(lines) + ("\n" if lines else "")


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("tag")
    parser.add_argument(
        "--server", default=os.environ.get("GITHUB_SERVER_URL", "https://github.com")
    )
    parser.add_argument(
        "--repository", default=os.environ.get("GITHUB_REPOSITORY", "")
    )
    args = parser.parse_args()

    if not args.repository:
        parser.error("Не задан GITHUB_REPOSITORY (или --repository).")

    try:
        commits = read_commits(args.tag)
    except subprocess.CalledProcessError as error:
        print(error.stderr, file=sys.stderr, end="")
        return error.returncode

    sys.stdout.write(render(commits, args.server.rstrip("/"), args.repository))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
