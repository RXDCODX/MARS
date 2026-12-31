#!/usr/bin/env python3
"""Merge sharded StrykerJS mutation reports and enforce the frontend gate."""

from __future__ import annotations

import argparse
import json
import sys
import tempfile
from pathlib import Path
from typing import Any

KNOWN_STATUSES = (
    "Killed",
    "Survived",
    "Timeout",
    "NoCoverage",
    "Ignored",
    "CompileError",
    "RuntimeError",
)


class ReportError(Exception):
    """Technical failure while merging or validating shard reports."""


def one_line(value: Any) -> str:
    return " ".join(str(value).split())


def write_status(artifact_dir: Path, mode: str, shards: int, message: str) -> None:
    artifact_dir.mkdir(parents=True, exist_ok=True)
    text = f"mode={mode}\nshards={shards}\nmessage={one_line(message)}\n"
    (artifact_dir / "status.txt").write_text(text, encoding="utf-8")


def write_summary(path: str | None, lines: list[str]) -> None:
    text = "\n".join(lines) + "\n"
    if path:
        summary_path = Path(path)
        summary_path.parent.mkdir(parents=True, exist_ok=True)
        summary_path.write_text(text, encoding="utf-8")
    print(text, end="")


def find_report_paths(shards_dir: Path) -> list[Path]:
    if not shards_dir.is_dir():
        return []
    return sorted(shards_dir.rglob("mutation-report.json"))


def merge_reports(report_paths: list[Path]) -> dict[str, Any]:
    merged_files: dict[str, Any] = {}
    base: dict[str, Any] | None = None
    for report_path in report_paths:
        try:
            data = json.loads(report_path.read_text(encoding="utf-8"))
        except (OSError, json.JSONDecodeError) as exc:
            raise ReportError(f"Не удалось прочитать {report_path}: {exc}") from exc
        if not isinstance(data, dict):
            raise ReportError(f"Отчёт {report_path} не является JSON-объектом.")
        if "files" not in data:
            raise ReportError(f"В отчёте {report_path} отсутствует поле files.")
        files = data["files"]
        if not isinstance(files, dict):
            raise ReportError(f"Поле files в {report_path} не является объектом.")
        if base is None:
            base = {key: value for key, value in data.items() if key != "files"}
        for file_key, file_data in files.items():
            if not isinstance(file_data, dict):
                raise ReportError(
                    f"Запись файла {file_key} в {report_path} не является объектом."
                )
            if file_key in merged_files:
                raise ReportError(
                    f"Дублирующийся файл в отчётах шардов: {file_key}"
                )
            merged_files[file_key] = file_data
    if base is None:
        base = {}
    base["files"] = merged_files
    return base


def count_mutants(files: dict[str, Any]) -> tuple[dict[str, int], int]:
    counts = {status: 0 for status in KNOWN_STATUSES}
    counts["Unknown"] = 0
    total = 0
    for file_data in files.values():
        if not isinstance(file_data, dict):
            continue
        mutants = file_data.get("mutants") or []
        for mutant in mutants:
            total += 1
            status = mutant.get("status", "Unknown") if isinstance(mutant, dict) else "Unknown"
            if status in KNOWN_STATUSES:
                counts[status] += 1
            else:
                counts["Unknown"] += 1
    return counts, total


def detail_lines(
    files: dict[str, Any],
    counts: dict[str, int],
    total: int,
    valid: int,
    score: float | None,
    threshold: float,
) -> list[str]:
    score_text = f"{score:.2f}%" if score is not None else "n/a"
    ordered = KNOWN_STATUSES + ("Unknown",)
    counts_text = ", ".join(f"{name} {counts[name]}" for name in ordered)
    return [
        f"- Files: {len(files)}",
        f"- Mutants: {total} total",
        f"- Counts: {counts_text}",
        f"- Valid mutants: {valid}",
        f"- Mutation score: **{score_text}** (threshold {threshold:g}%)",
    ]


def run(args: argparse.Namespace) -> int:
    artifact_dir = Path(args.artifact_dir)
    shards_dir = Path(args.shards_dir)
    artifact_dir.mkdir(parents=True, exist_ok=True)
    merged_path = artifact_dir / "mutation-report.json"
    # Never leave a stale merged report from an earlier run in the artifact.
    if merged_path.exists():
        merged_path.unlink()

    mode = one_line(args.mode or "").lower()
    event_name = one_line(args.event_name or "").lower()
    shards_result = one_line(args.shards_result or "").lower()
    threshold = float(args.threshold)
    try:
        shard_count = int(args.shard_count)
    except (TypeError, ValueError):
        shard_count = 0

    def emit(status_mode: str, message: str, body: list[str], exit_code: int) -> int:
        write_status(artifact_dir, status_mode, shard_count, message)
        lines = [
            "## Frontend mutation testing (MARS.ClientUi)",
            "",
            f"- Mode: `{status_mode}`",
            f"- Shards: {shard_count}",
        ]
        lines.extend(body)
        if message:
            lines.append(f"- Message: {message}")
        write_summary(args.summary_file, lines)
        return exit_code

    if mode in {"none", "skip"}:
        if mode == "skip":
            message = (
                "PR-проверка мутаций пропущена: база diff недоступна "
                "(проверка PR не блокирующая)."
            )
        else:
            message = "Изменённых logic-файлов нет — мутационный прогон не требуется."
        return emit(mode, message, [], 0)

    if mode not in {"changed", "full"}:
        return emit("error", f"Неизвестный режим плана: {mode or '(пусто)'}.", [], 1)

    def merge_available(
        *, require_all_shards: bool = True
    ) -> tuple[int, dict[str, Any], dict[str, int], int, int, float | None]:
        report_paths = find_report_paths(shards_dir)
        if not report_paths:
            raise ReportError(
                "В артефактах шардов не найден mutation-report.json."
            )
        if require_all_shards and shard_count > 0 and len(report_paths) != shard_count:
            raise ReportError(
                f"Ожидалось отчётов шардов: {shard_count}, найдено: {len(report_paths)}."
            )
        merged = merge_reports(report_paths)
        merged_path.write_text(
            json.dumps(merged, indent=2, ensure_ascii=False) + "\n",
            encoding="utf-8",
        )
        files = merged.get("files") or {}
        counts, total = count_mutants(files)
        valid = (
            counts["Killed"]
            + counts["Survived"]
            + counts["Timeout"]
            + counts["NoCoverage"]
        )
        score = (
            (counts["Killed"] + counts["Timeout"]) / valid * 100.0
            if valid
            else None
        )
        return len(report_paths), files, counts, total, valid, score

    if shards_result in {"failure", "cancelled"}:
        message = f"Шарды мутационного прогона завершились с результатом '{shards_result}'."
        body: list[str] = []
        try:
            report_count, files, counts, total, valid, score = merge_available(
                require_all_shards=False
            )
        except ReportError as exc:
            body.append(f"- Partial reports: {one_line(exc)}")
        else:
            body.extend(detail_lines(files, counts, total, valid, score, threshold))
            message += (
                f" Объединено отчётов: {report_count}, файлов: {len(files)}."
            )
        return emit("error", message, body, 1)

    if shards_result != "success":
        return emit(
            "error",
            f"Шарды мутационного прогона завершились с результатом "
            f"'{shards_result or 'unknown'}', ожидался success.",
            [],
            1,
        )

    try:
        report_count, files, counts, total, valid, score = merge_available()
    except ReportError as exc:
        return emit("error", str(exc), [], 1)

    body = detail_lines(files, counts, total, valid, score, threshold)
    if (
        event_name != "pull_request"
        and valid > 0
        and score is not None
        and score < threshold
    ):
        gate_message = (
            f"Mutation score {score:.2f}% below threshold {threshold:g}% "
            f"(event={event_name or 'unknown'})."
        )
        body.append(f"- Gate: **FAILED** — {gate_message}")
        return emit(mode, gate_message, body, 1)

    score_text = f"{score:.2f}%" if score is not None else "n/a"
    message = (
        f"Объединено отчётов шардов: {report_count}; файлов: {len(files)}; "
        f"score: {score_text}."
    )
    return emit(mode, message, body, 0)


def self_test() -> int:
    def write_report(directory: Path, name: str, files: dict[str, Any], **extra: Any) -> Path:
        report_dir = directory / name
        report_dir.mkdir(parents=True, exist_ok=True)
        payload: dict[str, Any] = {"schemaVersion": "1.0", "files": files}
        payload.update(extra)
        path = report_dir / "mutation-report.json"
        path.write_text(json.dumps(payload), encoding="utf-8")
        return path

    def make_args(
        root: Path,
        mode: str,
        *,
        event: str = "push",
        shards_result: str = "success",
        shard_count: Any = 2,
        threshold: float = 40.0,
    ) -> argparse.Namespace:
        return argparse.Namespace(
            shards_dir=str(root / "shards"),
            artifact_dir=str(root / "artifact"),
            mode=mode,
            shard_count=str(shard_count),
            shards_result=shards_result,
            event_name=event,
            threshold=threshold,
            summary_file=str(root / "summary.md"),
        )

    def read_status(root: Path) -> dict[str, str]:
        lines = (root / "artifact" / "status.txt").read_text(encoding="utf-8").splitlines()
        result: dict[str, str] = {}
        for line in lines:
            key, value = line.split("=", 1)
            result[key] = value
        return result

    with tempfile.TemporaryDirectory() as raw_tmp:
        tmp = Path(raw_tmp)

        # Successful merge of two shards.
        case = tmp / "merge"
        shards = case / "shards"
        write_report(
            shards,
            "frontend-mutation-shard-1",
            {
                "src/a.ts": {
                    "mutants": [{"status": "Killed"}, {"status": "Survived"}]
                },
                "src/b.ts": {
                    "mutants": [
                        {"status": "Timeout"},
                        {"status": "NoCoverage"},
                        {"status": "Ignored"},
                    ]
                },
            },
            projectRoot="/repo/src/MARS.ClientUi",
        )
        write_report(
            shards,
            "frontend-mutation-shard-2",
            {
                "src/c.ts": {
                    "mutants": [
                        {"status": "Killed"},
                        {"status": "CompileError"},
                        {"status": "RuntimeError"},
                        {"status": "WeirdStatus"},
                    ]
                }
            },
        )
        # Expected 2 shards with 2 reports succeeds.
        args = make_args(case, "changed", event="push", shard_count=2, threshold=40.0)
        assert run(args) == 0, "merge should succeed"
        status = read_status(case)
        assert status["mode"] == "changed", status
        assert status["shards"] == "2", status
        assert "\n" not in status["message"] and status["message"], status
        merged = json.loads(
            (case / "artifact" / "mutation-report.json").read_text(encoding="utf-8")
        )
        assert merged["schemaVersion"] == "1.0", merged
        assert merged["projectRoot"] == "/repo/src/MARS.ClientUi", merged
        assert sorted(merged["files"]) == ["src/a.ts", "src/b.ts", "src/c.ts"], merged
        assert len(list((case / "artifact").rglob("mutation-report.json"))) == 1
        summary = (case / "summary.md").read_text(encoding="utf-8")
        assert "Files: 3" in summary and "Mutants: 9 total" in summary, summary
        assert "Mutation score: **60.00%**" in summary, summary
        assert "Killed 2" in summary and "Survived 1" in summary, summary
        assert "Unknown 1" in summary, summary

        # Threshold failure matrix: low score report (1 killed / 5 valid = 20%).
        def low_score_case(name: str, event: str, threshold: float = 40.0) -> tuple[int, Path]:
            root = tmp / name
            write_report(
                root / "shards",
                "shard-1",
                {
                    "src/low.ts": {
                        "mutants": [
                            {"status": "Killed"},
                            {"status": "Survived"},
                            {"status": "Survived"},
                            {"status": "Survived"},
                            {"status": "Survived"},
                        ]
                    }
                },
            )
            code = run(
                make_args(root, "changed", event=event, shard_count=1, threshold=threshold)
            )
            return code, root

        code, root = low_score_case("gate-pr", "pull_request")
        assert code == 0, "pull_request must not fail on score"
        assert read_status(root)["mode"] == "changed", read_status(root)
        assert (root / "artifact" / "mutation-report.json").is_file()

        code, root = low_score_case("gate-push", "push")
        assert code == 1, "push must fail below threshold"
        status = read_status(root)
        assert status["mode"] == "changed", status
        assert "below threshold" in status["message"], status
        assert "Gate: **FAILED**" in (root / "summary.md").read_text(encoding="utf-8")

        code, root = low_score_case("gate-dispatch", "workflow_dispatch")
        assert code == 1, "workflow_dispatch must fail below threshold"

        code, root = low_score_case("gate-pass-low-threshold", "push", threshold=10.0)
        assert code == 0, "score above threshold should pass"

        # Full mode with zero valid mutants is not a score failure.
        zero_root = tmp / "zero-valid"
        write_report(
            zero_root / "shards",
            "shard-1",
            {"src/zero.ts": {"mutants": [{"status": "Ignored"}]}},
        )
        assert run(make_args(zero_root, "full", event="push", shard_count=1)) == 0
        zero_status = read_status(zero_root)
        assert zero_status["mode"] == "full", zero_status
        assert "n/a" in (zero_root / "summary.md").read_text(encoding="utf-8")

        # Duplicate file keys across shards are rejected.
        dup_root = tmp / "duplicate"
        write_report(
            dup_root / "shards",
            "shard-1",
            {"src/same.ts": {"mutants": [{"status": "Killed"}]}},
        )
        write_report(
            dup_root / "shards",
            "shard-2",
            {"src/same.ts": {"mutants": [{"status": "Survived"}]}},
        )
        assert run(make_args(dup_root, "changed", threshold=0.0)) == 1
        assert read_status(dup_root)["mode"] == "error", read_status(dup_root)
        assert not (dup_root / "artifact" / "mutation-report.json").exists()
        assert "Дублирующийся" in (dup_root / "summary.md").read_text(encoding="utf-8")

        # Missing reports is a technical error.
        missing_root = tmp / "missing"
        assert run(make_args(missing_root, "changed")) == 1
        assert read_status(missing_root)["mode"] == "error", read_status(missing_root)
        assert not (missing_root / "artifact" / "mutation-report.json").exists()
        assert (missing_root / "summary.md").is_file()

        # Missing shard report (expected 3, found 2) is a technical error.
        partial_root = tmp / "missing-shard"
        write_report(
            partial_root / "shards",
            "shard-1",
            {"src/a.ts": {"mutants": [{"status": "Killed"}]}},
        )
        write_report(
            partial_root / "shards",
            "shard-2",
            {"src/b.ts": {"mutants": [{"status": "Killed"}]}},
        )
        assert run(
            make_args(
                partial_root,
                "changed",
                event="pull_request",
                shard_count=3,
                threshold=0.0,
            )
        ) == 1
        partial_status = read_status(partial_root)
        assert partial_status["mode"] == "error", partial_status
        assert "3" in partial_status["message"] and "2" in partial_status["message"]
        assert not (partial_root / "artifact" / "mutation-report.json").exists()
        assert "найдено: 2" in (partial_root / "summary.md").read_text(encoding="utf-8")

        # Unexpected extra shard report is also rejected.
        extra_root = tmp / "extra-shard"
        write_report(
            extra_root / "shards",
            "shard-1",
            {"src/a.ts": {"mutants": [{"status": "Killed"}]}},
        )
        write_report(
            extra_root / "shards",
            "shard-2",
            {"src/b.ts": {"mutants": [{"status": "Killed"}]}},
        )
        assert run(
            make_args(extra_root, "changed", event="pull_request", shard_count=1)
        ) == 1
        assert read_status(extra_root)["mode"] == "error", read_status(extra_root)

        # Skipped shards in changed/full mode are a technical error even with reports.
        skipped_root = tmp / "shards-skipped"
        write_report(
            skipped_root / "shards",
            "shard-1",
            {"src/a.ts": {"mutants": [{"status": "Killed"}]}},
        )
        write_report(
            skipped_root / "shards",
            "shard-2",
            {"src/b.ts": {"mutants": [{"status": "Killed"}]}},
        )
        assert run(
            make_args(
                skipped_root,
                "changed",
                event="pull_request",
                shard_count=2,
                shards_result="skipped",
                threshold=0.0,
            )
        ) == 1
        skipped_status = read_status(skipped_root)
        assert skipped_status["mode"] == "error", skipped_status
        assert "skipped" in skipped_status["message"], skipped_status
        assert not (skipped_root / "artifact" / "mutation-report.json").exists()

        # Empty mode from a failed plan job is a technical error.
        empty_mode_root = tmp / "empty-mode"
        assert run(
            make_args(
                empty_mode_root,
                "",
                event="pull_request",
                shard_count="",
                shards_result="skipped",
            )
        ) == 1
        empty_status = read_status(empty_mode_root)
        assert empty_status["mode"] == "error", empty_status
        assert "Неизвестный режим" in empty_status["message"], empty_status
        assert "Mode: `error`" in (empty_mode_root / "summary.md").read_text(
            encoding="utf-8"
        )

        # Malformed reports (missing files / null files / non-object file entry)
        # are rejected instead of being treated as empty valid reports.
        for name, raw_payload in (
            ("malformed-empty", "{}"),
            ("malformed-null-files", '{"files": null}'),
            ("malformed-file-entry", '{"files": {"src/x.ts": []}}'),
        ):
            malformed_root = tmp / name
            malformed_report = (
                malformed_root / "shards" / "shard-1" / "mutation-report.json"
            )
            malformed_report.parent.mkdir(parents=True, exist_ok=True)
            malformed_report.write_text(raw_payload, encoding="utf-8")
            assert run(
                make_args(
                    malformed_root,
                    "changed",
                    event="pull_request",
                    shard_count=1,
                    threshold=0.0,
                )
            ) == 1
            malformed_status = read_status(malformed_root)
            assert malformed_status["mode"] == "error", (name, malformed_status)
            assert not (
                malformed_root / "artifact" / "mutation-report.json"
            ).exists(), name
            assert (malformed_root / "summary.md").is_file(), name

        # Shard failure is a technical error even on PR, but merges available reports.
        failure_root = tmp / "shards-failed"
        write_report(
            failure_root / "shards",
            "shard-1",
            {"src/a.ts": {"mutants": [{"status": "Killed"}]}},
        )
        assert run(
            make_args(
                failure_root,
                "changed",
                event="pull_request",
                shards_result="failure",
                threshold=0.0,
            )
        ) == 1
        failure_status = read_status(failure_root)
        assert failure_status["mode"] == "error", failure_status
        assert "failure" in failure_status["message"], failure_status
        assert (failure_root / "artifact" / "mutation-report.json").is_file()
        assert "Files: 1" in (failure_root / "summary.md").read_text(encoding="utf-8")

        # Failure without reports still writes status/summary and exits 1.
        no_report_failure = tmp / "shards-failed-empty"
        assert run(
            make_args(
                no_report_failure,
                "changed",
                event="pull_request",
                shards_result="cancelled",
            )
        ) == 1
        assert read_status(no_report_failure)["mode"] == "error"

        # none and skip write status/summary, remove stale reports, exit 0.
        for mode, heading in (("none", "logic"), ("skip", "PR")):
            root = tmp / f"noop-{mode}"
            artifact = root / "artifact"
            artifact.mkdir(parents=True, exist_ok=True)
            (artifact / "mutation-report.json").write_text("{}", encoding="utf-8")
            code = run(
                make_args(
                    root,
                    mode,
                    shard_count=0,
                    shards_result="skipped",
                    event="pull_request",
                )
            )
            assert code == 0, f"{mode} should exit 0"
            status = read_status(root)
            assert status["mode"] == mode, status
            assert status["shards"] == "0", status
            assert heading in status["message"], status
            assert not (artifact / "mutation-report.json").exists()
            assert f"Mode: `{mode}`" in (root / "summary.md").read_text(encoding="utf-8")

    print("frontend-mutation-report self-test: OK")
    return 0


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--shards-dir", default="artifacts/frontend-mutation-shards")
    parser.add_argument("--artifact-dir", default="artifacts/frontend-mutation")
    parser.add_argument("--mode", default="none")
    parser.add_argument("--shard-count", default="0")
    parser.add_argument("--shards-result", default="skipped")
    parser.add_argument("--event-name", default="workflow_dispatch")
    parser.add_argument("--threshold", type=float, default=40.0)
    parser.add_argument("--summary-file", default=None)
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
