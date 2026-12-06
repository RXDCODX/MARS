#!/usr/bin/env python3
"""Run all Stryker targets in a bounded pool of isolated Git worktrees."""

from __future__ import annotations

import asyncio
import json
import os
import re
import subprocess
import sys
from dataclasses import dataclass
from pathlib import Path


TARGETS: tuple[tuple[str, str], ...] = (
    ("MARS.Admin.Tests", "MARS.Admin.Api"),
    ("MARS.Admin.Tests", "MARS.Admin.Application"),
    ("MARS.Admin.Tests", "MARS.Admin.Domain"),
    ("MARS.Admin.Tests", "MARS.Admin.Infrastructure.Postgres"),
    ("MARS.Admin.Tests", "MARS.Admin.Infrastructure.Shikimori"),
    ("MARS.Alerts.Tests", "MARS.Alerts.Api"),
    ("MARS.Alerts.Tests", "MARS.Alerts.Application.TwitchRewards"),
    ("MARS.Alerts.Tests", "MARS.Alerts.Application.TwitchMessages"),
    ("MARS.Alerts.Tests", "MARS.Alerts.Infrastructure"),
    ("MARS.Alerts.Tests", "MARS.Alerts.Application"),
    ("MARS.Alerts.Tests", "MARS.Alerts.Presentation.Overlay"),
    ("MARS.Alerts.Tests", "MARS.Modules.Alerts.Application.Adhd"),
    ("MARS.Alerts.Tests", "MARS.Modules.Alerts.Infrastructure.Postgres"),
    ("MARS.AudioController.Tests", "MARS.AudioController.Host"),
    ("MARS.Commands.Tests", "MARS.Commands.Host"),
    ("MARS.Discord.Tests", "MARS.Discord.Host"),
    ("MARS.Gateway.Tests", "MARS.Gateway"),
    ("MARS.MediaStorage.Tests", "MARS.MediaStorage.Host"),
    ("MARS.OBS.Tests", "MARS.OBS.Host"),
    ("MARS.Scoreboard.Tests", "MARS.Scoreboard.Host"),
    ("MARS.Shikimori.Tests", "MARS.Shikimori.Application"),
    ("MARS.SoundRequest.Tests", "MARS.SoundRequest.Host"),
    ("MARS.Telegram.Tests", "MARS.Telegram.Host"),
    ("MARS.Telegram.Tests", "MARS.Telegram.Api.Rest"),
    ("MARS.Telegram.Tests", "MARS.Telegram.Domain"),
    ("MARS.Telegram.Tests", "MARS.Telegram.Application"),
    ("MARS.Telegram.Tests", "MARS.Telegram.Infrastructure.Postgres"),
    ("MARS.Telegram.Tests", "MARS.Telegram.Infrastructure.MTProto"),
    ("MARS.Telegram.Tests", "MARS.Telegram.Infrastructure.GooglePhotos"),
    ("MARS.TTS.Tests", "MARS.TTS.Host"),
    ("MARS.Twitch.Tests", "MARS.Twitch.Host"),
    ("MARS.Videos365.Tests", "MARS.Videos365.Host"),
    ("MARS.WaifuGacha.Tests", "MARS.WaifuGacha.Host"),
    ("MARS.Shared.Tests", "MARS.Shared.Kernel"),
    ("MARS.Shared.Tests", "MARS.Shared.Contracts"),
    ("MARS.Shared.Tests", "MARS.Platform.Infrastructure.Http"),
    ("MARS.Shared.Tests", "MARS.Platform.Infrastructure.Development"),
    ("MARS.Shared.Tests", "MARS.Platform.Infrastructure.Hosting"),
    ("MARS.Shared.Tests", "MARS.Platform.Infrastructure.RabbitMq"),
    ("MARS.Shared.Tests", "MARS.Platform.Infrastructure.Observability.Logging"),
    ("MARS.Shared.Tests", "MARS.Platform.Infrastructure.Observability.Telemetry"),
    ("MARS.Shared.Tests", "MARS.Platform.Infrastructure.Postgres"),
    ("MARS.Shared.Tests", "MARS.Platform.Infrastructure.Web.AspNetCore"),
)


@dataclass(frozen=True)
class Result:
    test_project: str
    target: str
    exit_code: int

    @property
    def status(self) -> str:
        return "success" if self.exit_code == 0 else "failure"


def read_positive_int(name: str, default: int) -> int:
    raw = os.environ.get(name, str(default))
    try:
        value = int(raw)
    except ValueError as exc:
        raise ValueError(f"{name} must be a positive integer, got {raw!r}") from exc
    if value < 1:
        raise ValueError(f"{name} must be a positive integer, got {value}")
    return value


def service_label(target: str) -> str:
    parts = target.split(".")
    if len(parts) < 2:
        return target
    if parts[1] == "Modules" and len(parts) > 2:
        return parts[2]
    if parts[1] in {"Shared", "Platform"}:
        return "Shared"
    return parts[1]


def service_slug(label: str) -> str:
    return re.sub(r"(?<=[a-z0-9])(?=[A-Z])", "-", label).lower()


def services_matrix() -> dict[str, list[dict[str, str]]]:
    groups: dict[str, list[str]] = {}
    for _, target in TARGETS:
        groups.setdefault(service_label(target), []).append(target)
    include = [
        {
            "service": service_slug(label),
            "label": label,
            "targets": ",".join(targets),
        }
        for label, targets in groups.items()
    ]
    return {"include": include}


def selected_targets() -> tuple[tuple[str, str], ...]:
    raw = os.environ.get("STRYKER_TARGETS", "").strip()
    if not raw:
        return TARGETS

    names = [name.strip() for name in raw.split(",") if name.strip()]
    known = {target for _, target in TARGETS}
    unknown = sorted(set(names) - known)
    if unknown:
        print(
            f"::error::Unknown mutation target(s): {', '.join(unknown)}",
            file=sys.stderr,
            flush=True,
        )
        raise SystemExit(2)
    wanted = set(names)
    selected = tuple(item for item in TARGETS if item[1] in wanted)
    if not selected:
        print(
            f"::error::STRYKER_TARGETS did not select any mutation target: {raw!r}",
            file=sys.stderr,
            flush=True,
        )
        raise SystemExit(2)
    return selected


def run_checked(command: list[str], *, cwd: Path, error_prefix: str) -> subprocess.CompletedProcess[str]:
    completed = subprocess.run(
        command,
        cwd=cwd,
        text=True,
        capture_output=True,
        check=False,
    )
    if completed.returncode != 0:
        details = (completed.stderr or completed.stdout).strip()
        print(f"::error::{error_prefix}: {details}", file=sys.stderr, flush=True)
        raise SystemExit(completed.returncode)
    return completed


def should_update_stryker_tool() -> bool:
    raw = os.environ.get("STRYKER_UPDATE_TO_LATEST")
    if raw is not None:
        return raw.strip().lower() in {"1", "true", "yes"}
    return os.environ.get("CI", "").strip().lower() == "true"


def read_manifest_version(workspace: Path, tool: str) -> str:
    manifest = workspace / ".config" / "dotnet-tools.json"
    try:
        data = json.loads(manifest.read_text(encoding="utf-8"))
    except (OSError, ValueError) as exc:
        print(
            f"::error::Could not read {manifest}: {exc}",
            file=sys.stderr,
            flush=True,
        )
        raise SystemExit(1) from exc
    version = data.get("tools", {}).get(tool, {}).get("version")
    if not version:
        print(
            f"::error::{tool} is missing from {manifest}",
            file=sys.stderr,
            flush=True,
        )
        raise SystemExit(1)
    return version


def update_stryker_tool(workspace: Path) -> None:
    print("Updating dotnet-stryker to the latest stable version...", flush=True)
    run_checked(
        ["dotnet", "tool", "update", "dotnet-stryker"],
        cwd=workspace,
        error_prefix="Could not update dotnet-stryker to the latest version",
    )
    resolved = read_manifest_version(workspace, "dotnet-stryker")
    print(f"Using dotnet-stryker version: {resolved}", flush=True)


def copy_updated_tool_manifest(workspace: Path, worktree: Path) -> None:
    source = workspace / ".config" / "dotnet-tools.json"
    destination = worktree / ".config" / "dotnet-tools.json"
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_bytes(source.read_bytes())
    run_checked(
        ["dotnet", "tool", "restore"],
        cwd=worktree,
        error_prefix=f"Could not restore tools in worktree {worktree}",
    )


def create_worktree(workspace: Path, path: Path, commit: str) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(
        [
            "git", "-C", str(workspace), "worktree", "add",
            "--detach", "--quiet", str(path), commit,
        ],
        check=True,
        text=True,
        capture_output=True,
    )


def remove_worktree(workspace: Path, path: Path) -> None:
    completed = subprocess.run(
        [
            "git", "-C", str(workspace), "worktree", "remove",
            "--force", str(path),
        ],
        text=True,
        capture_output=True,
        check=False,
    )
    if completed.returncode != 0:
        print(
            f"::warning::Could not remove worktree {path}: "
            f"{completed.stderr.strip()}",
            flush=True,
        )


async def run_target(
    workspace: Path,
    output_root: Path,
    config_file: Path,
    since: str,
    test_project: str,
    target: str,
    status_lock: asyncio.Lock,
    status_file: Path,
) -> Result:
    project_output = output_root / target
    project_output.mkdir(parents=True, exist_ok=True)
    log_file = project_output / "stryker.log"

    command = [
        "dotnet",
        "stryker",
        "--config-file",
        str(config_file),
        "--project",
        f"{target}.csproj",
        "--configuration",
        "Release",
        "--break-on-initial-test-failure",
        "--concurrency",
        "1",
        "--output",
        str(project_output),
    ]
    if since:
        command.append(f"--since:{since}")

    print(f"[{target}] starting (tests: {test_project})", flush=True)
    exit_code = 127
    try:
        process = await asyncio.create_subprocess_exec(
            *command,
            cwd=workspace / "tests" / test_project,
            stdout=asyncio.subprocess.PIPE,
            stderr=asyncio.subprocess.STDOUT,
        )
        assert process.stdout is not None
        with log_file.open("wb") as log:
            async for raw_line in process.stdout:
                log.write(raw_line)
                decoded = raw_line.decode("utf-8", errors="replace").rstrip("\r\n")
                print(f"[{target}] {decoded}", flush=True)
        exit_code = await process.wait()
    except OSError as exc:
        message = f"Could not start Stryker: {exc}\n"
        log_file.write_text(message, encoding="utf-8")
        print(f"[{target}] {message.rstrip()}", file=sys.stderr, flush=True)

    result = Result(test_project, target, exit_code)
    async with status_lock:
        with status_file.open("a", encoding="utf-8") as status:
            status.write(
                f"{result.target}\t{result.test_project}\t"
                f"{result.status}\t{result.exit_code}\n"
            )

    if exit_code == 0:
        print(f"[{target}] completed successfully", flush=True)
    else:
        print(
            f"::error::Stryker failed for {target} (exit code {exit_code})",
            flush=True,
        )
    return result


async def run_worker(
    worker_id: int,
    workspace: Path,
    queue: asyncio.Queue[tuple[str, str]],
    output_root: Path,
    config_file: Path,
    since: str,
    status_lock: asyncio.Lock,
    status_file: Path,
) -> list[Result]:
    results: list[Result] = []
    while True:
        try:
            test_project, target = queue.get_nowait()
        except asyncio.QueueEmpty:
            break
        try:
            print(f"[worker-{worker_id}] picked {target}", flush=True)
            result = await run_target(
                workspace,
                output_root,
                config_file,
                since,
                test_project,
                target,
                status_lock,
                status_file,
            )
            results.append(result)
        finally:
            queue.task_done()
    return results


async def main() -> int:
    workspace = Path(os.environ.get("GITHUB_WORKSPACE") or Path.cwd()).resolve()
    output_value = os.environ.get("STRYKER_OUTPUT")
    if output_value:
        output_root = Path(output_value).resolve()
    else:
        output_root = Path(os.environ.get("RUNNER_TEMP", "/tmp")).resolve() / "stryker"
    output_root.mkdir(parents=True, exist_ok=True)

    config_file = workspace / ".config" / "stryker-config.json"
    status_file = output_root / "status.tsv"
    status_file.write_text(
        "target\ttest_project\tresult\texit_code\n",
        encoding="utf-8",
    )

    selected = selected_targets()
    max_parallel = min(
        read_positive_int(
            "STRYKER_MAX_PARALLEL",
            min(4, os.cpu_count() or 1),
        ),
        len(selected),
    )
    since = os.environ.get("STRYKER_SINCE", "").strip()
    commit = os.environ.get("GITHUB_SHA", "").strip()
    if not commit:
        commit = subprocess.check_output(
            ["git", "-C", str(workspace), "rev-parse", "HEAD"],
            text=True,
        ).strip()

    temp_root = Path(os.environ.get("RUNNER_TEMP", "/tmp")).resolve()
    worktree_root = temp_root / "stryker-worktrees"
    worktrees: list[Path] = []

    print(
        f"Running {len(selected)} Stryker targets with up to "
        f"{max_parallel} concurrent processes. Each process uses one Stryker "
        "worker and an isolated Git worktree.",
        flush=True,
    )

    update_latest = should_update_stryker_tool()
    if update_latest:
        update_stryker_tool(workspace)
    else:
        print(
            "Using pinned dotnet-stryker from .config/dotnet-tools.json "
            "(set STRYKER_UPDATE_TO_LATEST=true to force latest).",
            flush=True,
        )

    try:
        # A worker owns its worktree for its whole lifetime. This isolates bin/obj
        # for targets that reuse MARS.Shared.Tests, while avoiding full copies.
        for index in range(max_parallel):
            worktree = worktree_root / f"worker-{index + 1}"
            create_worktree(workspace, worktree, commit)
            if update_latest:
                copy_updated_tool_manifest(workspace, worktree)
            worktrees.append(worktree)
            print(f"Created isolated worktree: {worktree}", flush=True)

        queue: asyncio.Queue[tuple[str, str]] = asyncio.Queue()
        for target in selected:
            queue.put_nowait(target)

        status_lock = asyncio.Lock()
        worker_results = await asyncio.gather(
            *(
                run_worker(
                    index + 1,
                    worktree,
                    queue,
                    output_root,
                    config_file,
                    since,
                    status_lock,
                    status_file,
                )
                for index, worktree in enumerate(worktrees)
            )
        )
    finally:
        for worktree in reversed(worktrees):
            remove_worktree(workspace, worktree)

    results = [result for group in worker_results for result in group]
    succeeded = sum(result.exit_code == 0 for result in results)
    failed = len(results) - succeeded
    print(
        f"Stryker targets finished: {succeeded} succeeded, {failed} failed.",
        flush=True,
    )
    return 0 if failed == 0 else 1


if __name__ == "__main__":
    if "--list-services" in sys.argv[1:]:
        print(json.dumps(services_matrix(), separators=(",", ":")), flush=True)
        raise SystemExit(0)
    raise SystemExit(asyncio.run(main()))
