#!/usr/bin/env python3
"""Plan sharded frontend mutation testing for MARS.ClientUi.

Determines the mutation scope (full, changed, none or skip), estimates work
from file line counts and emits a deterministic GitHub Actions matrix.
Pure standard library, deterministic, no third-party dependencies.
"""

from __future__ import annotations

import argparse
import json
import math
import sys
import tempfile
from pathlib import Path
from typing import Any

# Calibration constants. T1 measured ~0.5-1.2 s per mutant at concurrency 4,
# but CI is slower because each shard pays a dry-run and related-test startup
# cost; 4.0 s/mutant is deliberately conservative.
MUTANTS_PER_LINE = 1.0
SECONDS_PER_MUTANT = 4.0

# Fixed per-shard overhead (Stryker dry run, vitest startup, artifact upload).
SHARD_OVERHEAD_SECONDS = 180.0

# Target wall time per shard; leaves a buffer below the 15 minute PR budget.
DEFAULT_TARGET_MINUTES = 12.0

# GitHub Actions matrix platform maximum.
MAX_SHARDS = 256

CLIENT_UI_PREFIX = "src/MARS.ClientUi/"
LOGIC_DIRS = frozenset({"hooks", "store", "stores", "utils", "Utils", "lib"})
EXCLUDED_PREFIXES = (
    "src/tests/",
    "src/shared/api/types/",
    "src/shared/api/http-clients/",
)
EXCLUDED_SUFFIXES = (
    ".test.ts",
    ".test.tsx",
    ".spec.ts",
    ".spec.tsx",
    ".stories.ts",
    ".stories.tsx",
    ".d.ts",
    ".types.ts",
)


class PlanError(Exception):
    """Invalid input or configuration."""


def normalize_path(raw: str) -> str:
    path = raw.strip().replace("\\", "/")
    while path.startswith("./"):
        path = path[2:]
    if path.startswith(CLIENT_UI_PREFIX):
        path = path[len(CLIENT_UI_PREFIX) :]
    return path


def is_logic_file(relative_path: str) -> bool:
    """Return True when the client-ui relative path is in the mutate scope."""
    path = normalize_path(relative_path)
    if not path.startswith("src/"):
        return False
    if not path.endswith((".ts", ".tsx")):
        return False
    filename = path.rsplit("/", 1)[-1]
    if filename.endswith(EXCLUDED_SUFFIXES):
        return False
    if any(path.startswith(prefix) for prefix in EXCLUDED_PREFIXES):
        return False
    if path.startswith("src/shared/api/"):
        return True
    directories = path.split("/")[:-1]
    return any(directory in LOGIC_DIRS for directory in directories)


def find_logic_files(client_ui: Path) -> list[str]:
    source_root = client_ui / "src"
    if not source_root.is_dir():
        return []
    files: list[str] = []
    for file_path in source_root.rglob("*"):
        if not file_path.is_file():
            continue
        relative = file_path.relative_to(client_ui).as_posix()
        if is_logic_file(relative):
            files.append(relative)
    return sorted(files)


def count_lines(path: Path) -> int:
    try:
        text = path.read_text(encoding="utf-8", errors="replace")
    except OSError:
        return 0
    return len(text.splitlines())


def plan_shards(
    files: list[str],
    client_ui: Path,
    *,
    target_seconds: float,
    overhead_seconds: float = SHARD_OVERHEAD_SECONDS,
    mutants_per_line: float = MUTANTS_PER_LINE,
    seconds_per_mutant: float = SECONDS_PER_MUTANT,
    max_shards: int = MAX_SHARDS,
) -> dict[str, Any]:
    """Split files into balanced shards with greedy longest-processing-time."""
    unique_files = sorted(set(files))
    work: list[tuple[str, int, float]] = []
    for relative in unique_files:
        lines = count_lines(client_ui / relative)
        seconds = lines * mutants_per_line * seconds_per_mutant
        work.append((relative, lines, seconds))

    total_lines = sum(item[1] for item in work)
    total_seconds = sum(item[2] for item in work)
    budget = max(1.0, target_seconds - overhead_seconds)
    warnings: list[str] = []

    shard_count = max(1, math.ceil(total_seconds / budget)) if work else 0
    if shard_count > max_shards:
        warnings.append(
            f"Расчётное число шардов {shard_count} превышает лимит GitHub Actions "
            f"{max_shards}; число шардов ограничено {max_shards}."
        )
        shard_count = max_shards

    for relative, _lines, seconds in work:
        if seconds > budget:
            warnings.append(
                f"Файл `{relative}` оценивается в {seconds:.0f} с, больше бюджета шарда "
                f"({budget:.0f} с); он выделен в отдельный шард без разбиения по строкам."
            )

    matrix: list[dict[str, Any]] = []
    if work:
        ordered = sorted(work, key=lambda item: (-item[1], item[0]))
        loads = [0.0] * shard_count
        buckets: list[list[str]] = [[] for _ in range(shard_count)]
        for relative, _lines, seconds in ordered:
            index = min(range(shard_count), key=lambda i: (loads[i], i))
            buckets[index].append(relative)
            loads[index] += seconds
        non_empty = [sorted(bucket) for bucket in buckets if bucket]
        for index, bucket in enumerate(non_empty, start=1):
            matrix.append({"shard": index, "files": ",".join(bucket)})

    return {
        "matrix": matrix,
        "shard_count": len(matrix),
        "warnings": warnings,
        "total_lines": total_lines,
        "total_seconds": total_seconds,
        "budget_seconds": budget,
        "file_count": len(work),
    }


def read_changed_files(path: str | None) -> list[str]:
    if not path:
        raise PlanError("--changed-files-file is required when base is available.")
    file_path = Path(path)
    if not file_path.is_file():
        raise PlanError(f"Changed files list not found: {file_path}")
    changed: set[str] = set()
    for line in file_path.read_text(encoding="utf-8").splitlines():
        normalized = normalize_path(line)
        if normalized and is_logic_file(normalized):
            changed.add(normalized)
    return sorted(changed)


def parse_bool(value: str) -> bool:
    lowered = str(value).strip().lower()
    if lowered in {"true", "1", "yes"}:
        return True
    if lowered in {"false", "0", "no"}:
        return False
    raise PlanError(f"--base-available must be true or false, got {value!r}.")


def append_github_output(path: str | None, outputs: dict[str, str]) -> None:
    if not path:
        return
    target = Path(path)
    target.parent.mkdir(parents=True, exist_ok=True)
    lines: list[str] = []
    for key, value in outputs.items():
        text = str(value)
        if key == "matrix" or "\n" in text or "\r" in text:
            delimiter = "EOF"
            while delimiter in text:
                delimiter += "_"
            lines.append(f"{key}<<{delimiter}\n{text}\n{delimiter}")
        else:
            lines.append(f"{key}={text}")
    with target.open("a", encoding="utf-8") as handle:
        handle.write("\n".join(lines) + "\n")


def dummy_matrix_include() -> list[dict[str, Any]]:
    # GitHub Actions rejects an empty dynamic matrix ("Matrix vector 'include'
    # does not contain any values") before evaluating the job `if`. For
    # none/skip we keep shard_count=0 and the run job's `if` skips this entry.
    return [{"shard": 0, "files": ""}]


def build_plan(args: argparse.Namespace) -> tuple[str, dict[str, str], str]:
    client_ui = Path(args.client_ui)
    if not client_ui.is_dir():
        raise PlanError(f"client-ui directory not found: {client_ui}")

    event_name = (args.event_name or "").strip().lower()
    base_available = parse_bool(args.base_available)
    target_minutes = float(args.target_minutes)
    if target_minutes <= 0:
        raise PlanError("--target-minutes must be positive.")

    warnings: list[str] = []
    mode: str
    files: list[str]
    base_label = "да" if base_available else "нет"

    if not base_available:
        if event_name == "pull_request":
            mode = "skip"
            files = []
        else:
            mode = "full"
            files = find_logic_files(client_ui)
    else:
        files = read_changed_files(args.changed_files_file)
        mode = "changed" if files else "none"

    if mode in {"none", "skip"}:
        matrix = dummy_matrix_include()
        shard_count = 0
        summary_lines = [
            "## Frontend mutation testing (MARS.ClientUi)",
            "",
            f"- Mode: `{mode}`",
            f"- Diff base available: {base_label}",
        ]
        if mode == "skip":
            summary_lines.append(
                "- PR-проверка мутаций пропущена: база diff недоступна "
                "(проверка PR не блокирующая)."
            )
        else:
            summary_lines.append(
                "- Изменённых logic-файлов (`src/...`) нет — Stryker не запускается."
            )
    else:
        plan = plan_shards(
            files,
            client_ui,
            target_seconds=target_minutes * 60.0,
            overhead_seconds=float(args.overhead_seconds),
            mutants_per_line=float(args.mutants_per_line),
            seconds_per_mutant=float(args.seconds_per_mutant),
        )
        matrix = plan["matrix"]
        shard_count = plan["shard_count"]
        warnings.extend(plan["warnings"])
        summary_lines = [
            "## Frontend mutation testing (MARS.ClientUi)",
            "",
            f"- Mode: `{mode}`",
            f"- Diff base available: {base_label}",
            f"- Logic files: {plan['file_count']}",
            f"- Estimated work: {plan['total_seconds']:.0f} s "
            f"({plan['total_lines']} строк)",
            f"- Target per shard: {target_minutes:g} min, "
            f"shard overhead: {float(args.overhead_seconds):.0f} s",
            f"- Shards: {shard_count}",
        ]
        if warnings:
            summary_lines.append("- Warnings:")
            summary_lines.extend(f"  - {warning}" for warning in warnings)

    matrix_json = json.dumps({"include": matrix}, separators=(",", ":"), ensure_ascii=False)
    outputs = {
        "mode": mode,
        "matrix": matrix_json,
        "shard_count": str(shard_count),
    }
    summary = "\n".join(summary_lines) + "\n"
    return mode, outputs, summary


def run(args: argparse.Namespace) -> int:
    try:
        _mode, outputs, summary = build_plan(args)
    except PlanError as exc:
        print(f"error: {exc}", file=sys.stderr)
        return 1
    append_github_output(args.github_output, outputs)
    if args.summary_file:
        summary_path = Path(args.summary_file)
        summary_path.parent.mkdir(parents=True, exist_ok=True)
        summary_path.write_text(summary, encoding="utf-8")
    print(summary, end="")
    return 0


def self_test() -> int:
    classification = {
        "src/hooks/useFoo.ts": True,
        "src/foo/hooks/bar.tsx": True,
        "src/foo/store/index.ts": True,
        "src/foo/stores/x.ts": True,
        "src/foo/utils/a.ts": True,
        "src/overlays/Scoreboard/AdminPanel/Utils/useUpdateControl.ts": True,
        "src/foo/lib/a.ts": True,
        "src/shared/api/steam.ts": True,
        "src/shared/api/realtime/socket.ts": True,
        "src/foo/hooks.ts": False,
        "src/pages/Foo.tsx": False,
        "src/shared/api/types/foo.ts": False,
        "src/shared/api/types/nested/x.ts": False,
        "src/shared/api/http-clients/api.ts": False,
        "src/shared/utils/a.test.ts": False,
        "src/shared/utils/a.spec.tsx": False,
        "src/shared/utils/a.stories.ts": False,
        "src/shared/utils/a.d.ts": False,
        "src/shared/utils/a.types.ts": False,
        "src/tests/helper.ts": False,
        "src/foo/utils/a.js": False,
        "src/MARS.ClientUi/src/shared/utils/MIME_types.ts": True,
    }
    for path, expected in classification.items():
        actual = is_logic_file(path)
        assert actual is expected, f"is_logic_file({path!r}) = {actual}, expected {expected}"

    with tempfile.TemporaryDirectory() as raw_tmp:
        tmp = Path(raw_tmp)
        client_ui = tmp / "src" / "MARS.ClientUi"
        sample_files = {
            "src/hooks/useFoo.ts": 10,
            "src/foo/utils/a.ts": 20,
            "src/overlays/Scoreboard/AdminPanel/Utils/useUpdateControl.ts": 5,
            "src/shared/api/steam.ts": 30,
            "src/shared/utils/a.test.ts": 5,
            "src/pages/Foo.tsx": 40,
            "src/tests/helper.ts": 7,
            "src/shared/api/types/foo.ts": 8,
            "src/shared/utils/a.stories.tsx": 4,
        }
        for relative, line_count in sample_files.items():
            file_path = client_ui / relative
            file_path.parent.mkdir(parents=True, exist_ok=True)
            file_path.write_text("x\n" * line_count, encoding="utf-8")

        logic_files = sorted(
            relative for relative in sample_files if is_logic_file(relative)
        )
        assert len(logic_files) == 4, logic_files

        def make_args(**overrides: Any) -> argparse.Namespace:
            values: dict[str, Any] = {
                "client_ui": str(client_ui),
                "event_name": "push",
                "base_available": "false",
                "changed_files_file": None,
                "target_minutes": 12.0,
                "github_output": None,
                "summary_file": None,
                "overhead_seconds": SHARD_OVERHEAD_SECONDS,
                "mutants_per_line": MUTANTS_PER_LINE,
                "seconds_per_mutant": SECONDS_PER_MUTANT,
            }
            values.update(overrides)
            return argparse.Namespace(**values)

        def run_case(name: str, **overrides: Any) -> tuple[dict[str, str], str]:
            case_dir = tmp / name
            case_dir.mkdir(parents=True, exist_ok=True)
            output_file = case_dir / "github-output.txt"
            summary_file = case_dir / "summary.md"
            args = make_args(
                github_output=str(output_file),
                summary_file=str(summary_file),
                **overrides,
            )
            assert run(args) == 0, f"{name} failed"
            outputs = parse_outputs(output_file)
            return outputs, summary_file.read_text(encoding="utf-8")

        # Full mode on push with unavailable base enumerates logic files on disk.
        outputs, summary = run_case("full")
        assert outputs["mode"] == "full", outputs
        assert outputs["shard_count"] == "1", outputs
        matrix = json.loads(outputs["matrix"])
        assert sorted(matrix["include"][0]["files"].split(",")) == logic_files, matrix
        assert "Mode: `full`" in summary, summary
        raw_output = (tmp / "full" / "github-output.txt").read_text(encoding="utf-8")
        assert "matrix<<EOF\n" in raw_output, raw_output

        # PR with unavailable base is a non-blocking skip. The matrix is a
        # dummy non-empty include so GitHub can expand it; mutation-frontend-run
        # skips the job because mode is skip and shard_count is 0.
        outputs, summary = run_case(
            "skip", event_name="pull_request", base_available="false"
        )
        assert outputs["mode"] == "skip", outputs
        assert outputs["shard_count"] == "0", outputs
        assert json.loads(outputs["matrix"]) == {
            "include": [{"shard": 0, "files": ""}]
        }, outputs
        assert "пропущена" in summary, summary

        # Changed mode with mixed paths (prefixed and unprefixed) filters scope.
        changed_file = tmp / "changed.txt"
        changed_file.write_text(
            "\n".join(
                [
                    "src/MARS.ClientUi/src/pages/Foo.tsx",
                    "src/MARS.ClientUi/src/shared/utils/MIME_types.ts",
                    "src/MARS.ClientUi/src/overlays/Scoreboard/AdminPanel/Utils/useUpdateControl.ts",
                    "src/MARS.ClientUi/src/shared/api/types/foo.ts",
                    "src/MARS.ClientUi/src/shared/utils/a.test.ts",
                    "src/shared/api/steam.ts",
                    "src/hooks/useFoo.ts",
                ]
            )
            + "\n",
            encoding="utf-8",
        )
        # MIME_types.ts is not on disk in the temp tree; create it so it is counted.
        mime = client_ui / "src/shared/utils/MIME_types.ts"
        mime.write_text("a\n" * 6, encoding="utf-8")
        outputs, summary = run_case(
            "changed",
            base_available="true",
            changed_files_file=str(changed_file),
        )
        assert outputs["mode"] == "changed", outputs
        matrix = json.loads(outputs["matrix"])
        files = sorted(
            path for entry in matrix["include"] for path in entry["files"].split(",")
        )
        assert files == [
            "src/hooks/useFoo.ts",
            "src/overlays/Scoreboard/AdminPanel/Utils/useUpdateControl.ts",
            "src/shared/api/steam.ts",
            "src/shared/utils/MIME_types.ts",
        ], files
        assert outputs["shard_count"] == str(len(matrix["include"])), outputs

        # None mode when no changed logic files.
        ignored_file = tmp / "ignored.txt"
        ignored_file.write_text(
            "src/MARS.ClientUi/src/pages/Foo.tsx\n"
            "src/MARS.ClientUi/src/shared/api/types/foo.ts\n"
            "src/MARS.ClientUi/src/shared/utils/a.test.ts\n",
            encoding="utf-8",
        )
        outputs, summary = run_case(
            "none", base_available="true", changed_files_file=str(ignored_file)
        )
        assert outputs["mode"] == "none", outputs
        assert outputs["shard_count"] == "0", outputs
        assert json.loads(outputs["matrix"]) == {
            "include": [{"shard": 0, "files": ""}]
        }, outputs
        assert "Mode: `none`" in summary, summary

        # Sharding balance and determinism on a synthetic tree.
        shard_ui = tmp / "shard-ui"
        sizes = {
            "src/a/utils/f1.ts": 40,
            "src/a/utils/f2.ts": 35,
            "src/a/utils/f3.ts": 30,
            "src/a/hooks/f4.ts": 25,
            "src/a/hooks/f5.ts": 20,
            "src/a/hooks/f6.ts": 15,
            "src/a/hooks/f7.ts": 10,
            "src/a/hooks/f8.ts": 5,
        }
        for relative, line_count in sizes.items():
            path = shard_ui / relative
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text("x\n" * line_count, encoding="utf-8")
        plan_a = plan_shards(
            list(sizes),
            shard_ui,
            target_seconds=100.0,
            overhead_seconds=40.0,
            mutants_per_line=1.0,
            seconds_per_mutant=1.0,
        )
        plan_b = plan_shards(
            list(sizes),
            shard_ui,
            target_seconds=100.0,
            overhead_seconds=40.0,
            mutants_per_line=1.0,
            seconds_per_mutant=1.0,
        )
        assert plan_a == plan_b, "sharding must be deterministic"
        # total lines 180, work 180, budget 60 => 3 shards.
        assert plan_a["shard_count"] == 3, plan_a
        assigned = [
            path
            for entry in plan_a["matrix"]
            for path in entry["files"].split(",")
        ]
        assert sorted(assigned) == sorted(sizes), assigned
        assert len(assigned) == len(set(assigned)), assigned
        loads = [
            sum(sizes[path] for path in entry["files"].split(","))
            for entry in plan_a["matrix"]
        ]
        assert max(loads) - min(loads) <= max(sizes.values()), loads

        # A single file over budget stays alone and produces a warning.
        huge_ui = tmp / "huge-ui"
        huge_sizes = {
            "src/a/utils/huge.ts": 200,
            "src/a/utils/small1.ts": 5,
            "src/a/utils/small2.ts": 5,
        }
        for relative, line_count in huge_sizes.items():
            path = huge_ui / relative
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text("x\n" * line_count, encoding="utf-8")
        huge_plan = plan_shards(
            list(huge_sizes),
            huge_ui,
            target_seconds=100.0,
            overhead_seconds=40.0,
            mutants_per_line=1.0,
            seconds_per_mutant=1.0,
        )
        huge_entry = next(
            entry
            for entry in huge_plan["matrix"]
            if "src/a/utils/huge.ts" in entry["files"].split(",")
        )
        assert huge_entry["files"] == "src/a/utils/huge.ts", huge_entry
        assert any("huge.ts" in warning for warning in huge_plan["warnings"]), huge_plan

        # Shard cap is enforced with a warning.
        capped = plan_shards(
            list(sizes),
            shard_ui,
            target_seconds=100.0,
            overhead_seconds=40.0,
            mutants_per_line=1.0,
            seconds_per_mutant=1.0,
            max_shards=2,
        )
        assert capped["shard_count"] == 2, capped
        assert any("лимит" in warning for warning in capped["warnings"]), capped

    print("frontend-mutation-plan self-test: OK")
    return 0


def parse_outputs(path: Path) -> dict[str, str]:
    """Parse GITHUB_OUTPUT file including heredoc values (self-test helper)."""
    lines = path.read_text(encoding="utf-8").splitlines()
    outputs: dict[str, str] = {}
    index = 0
    while index < len(lines):
        line = lines[index]
        if "<<" in line:
            key, delimiter = line.split("<<", 1)
            index += 1
            value_lines: list[str] = []
            while index < len(lines) and lines[index] != delimiter:
                value_lines.append(lines[index])
                index += 1
            outputs[key] = "\n".join(value_lines)
        elif "=" in line:
            key, value = line.split("=", 1)
            outputs[key] = value
        index += 1
    return outputs


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--client-ui", default="src/MARS.ClientUi")
    parser.add_argument("--event-name", default="workflow_dispatch")
    parser.add_argument("--base-available", default="false")
    parser.add_argument("--changed-files-file", default=None)
    parser.add_argument("--target-minutes", type=float, default=DEFAULT_TARGET_MINUTES)
    parser.add_argument("--github-output", default=None)
    parser.add_argument("--summary-file", default=None)
    parser.add_argument("--mutants-per-line", type=float, default=MUTANTS_PER_LINE)
    parser.add_argument("--seconds-per-mutant", type=float, default=SECONDS_PER_MUTANT)
    parser.add_argument("--overhead-seconds", type=float, default=SHARD_OVERHEAD_SECONDS)
    parser.add_argument("--self-test", action="store_true")
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    args = parse_args(argv)
    if args.self_test:
        try:
            return self_test()
        except AssertionError as exc:
            print(f"self-test failed: {exc}", file=sys.stderr)
            return 1
    return run(args)


if __name__ == "__main__":
    sys.exit(main())
