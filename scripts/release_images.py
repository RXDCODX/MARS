#!/usr/bin/env python3
"""Переиспользование неизменённых образов релиза.

Решение принимается по хэшу входов образа (scripts/docker_inputs.py) и метке
`mars.build.inputs` образа прошлого релизного тега. Если метка совпадает с
текущим хэшем, новые теги переводятся на существующий digest без пересборки
и без копирования слоёв.

Команды:
  plan --root <root> [--output <file>]
      Считает хэши build-сервисов compose (как `docker_inputs.py plan`, но
      без релизных build-arg VERSION/SHA) и пишет JSON `{service: {hash, image}}`.
  prepare --root <root> --service <s> --image <image> --tag <tag>
          --short-sha <sha> --mode remote|local [...]
      Решает reuse/build и при reuse перетегирует образ, проверяя digest/ID.
      Печатает решение в JSON (или key<TAB>value с --format kv); с
      --github-output дописывает ключи в файл GitHub Actions.
  evaluate --hash <h> [--previous-tag <p>] [--source-label <l>]
           [--source-digest <d>] [--force-build]
      Чистая проверка правила выбора (для тестов, без Docker и registry).
  hash --root <root> --dockerfile <path> [--context <path>]
       [--build-config <json>]
      Хэш одного Dockerfile без релизных build-arg VERSION/SHA (для тестов).

Вспомогательный скрипт не имеет внешних зависимостей (только stdlib) и
работает и в Linux CI, и локально на Windows.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import docker_inputs  # noqa: E402

LABEL = "mars.build.inputs"
RELEASE_BUILD_ARGS = {"VERSION", "SHA"}
DEFAULT_COMPOSE_FILE = "docker-compose.yml"
DEFAULT_ENV_FILE = ".env.production.example"

SEMANTIC_VERSION = re.compile(r"^v[0-9]+(\.[0-9]+)*$")


class ReleaseImageError(Exception):
    pass


def _run(args: list[str], cwd: str) -> subprocess.CompletedProcess[str]:
    try:
        return subprocess.run(
            args,
            cwd=cwd,
            capture_output=True,
            text=True,
            encoding="utf-8-sig",
            errors="replace",
        )
    except OSError as error:
        return subprocess.CompletedProcess(args, 127, "", str(error))


def strip_release_build_args(build_config: dict) -> dict:
    """Убирает релизные VERSION/SHA из build-arg, чтобы хэш не зависел от версии."""
    result = dict(build_config)
    args = result.get("args")

    if isinstance(args, dict):
        filtered = {
            key: value
            for key, value in args.items()
            if key not in RELEASE_BUILD_ARGS
        }
        if filtered:
            result["args"] = filtered
        else:
            result.pop("args", None)
    elif isinstance(args, list):
        filtered = [
            item
            for item in args
            if str(item).split("=", 1)[0] not in RELEASE_BUILD_ARGS
        ]
        if filtered:
            result["args"] = filtered
        else:
            result.pop("args", None)

    return result


def compute_plan(
    root: str,
    compose_file: str = DEFAULT_COMPOSE_FILE,
    env_file: str = DEFAULT_ENV_FILE,
) -> dict[str, dict[str, str]]:
    root = os.path.abspath(root)
    compose_arguments = ["--env-file", env_file, "-f", compose_file]
    process = _run(
        ["docker", "compose", *compose_arguments, "config", "--format", "json"],
        root,
    )
    if process.returncode != 0:
        raise ReleaseImageError(
            process.stderr.strip() or "docker compose config завершился с ошибкой"
        )

    data = json.loads(process.stdout)
    project = data.get("name") or "default"
    services = data.get("services") or {}
    digest_cache: dict[str, str] = {}
    project_cache: dict = {}
    plan: dict[str, dict[str, str]] = {}

    for service, definition in sorted(services.items()):
        if not isinstance(definition, dict) or "build" not in definition:
            continue

        build = definition.get("build")
        if not isinstance(build, dict):
            build = {}

        context = build.get("context") or "."
        context_abs = context if os.path.isabs(context) else os.path.join(root, context)
        dockerfile = build.get("dockerfile") or "Dockerfile"
        dockerfile_abs = (
            dockerfile
            if os.path.isabs(dockerfile)
            else os.path.join(context_abs, dockerfile)
        )
        image = definition.get("image") or f"{project}-{service}"
        build_config = docker_inputs._canonical_build_config(build, root)
        build_config = strip_release_build_args(build_config)

        try:
            value = docker_inputs.compute_hash(
                root,
                context_abs,
                dockerfile_abs,
                build_config,
                digest_cache,
                project_cache,
            )
        except docker_inputs.InputHashError as error:
            raise ReleaseImageError(f"{service}: {error}") from error

        plan[service] = {"hash": value, "image": image}

    return plan


def load_plan(path: str | None, root: str) -> dict[str, dict[str, str]] | None:
    if path is None:
        try:
            return compute_plan(root)
        except (ReleaseImageError, OSError, json.JSONDecodeError) as error:
            sys.stderr.write(f"release_images: хэш недоступен: {error}\n")
            return None

    try:
        with open(path, encoding="utf-8-sig") as stream:
            data = json.load(stream)
        return data if isinstance(data, dict) else None
    except (OSError, json.JSONDecodeError):
        return None


def resolve_previous_tag(root: str, release_tag: str | None) -> str | None:
    target = "HEAD"
    if release_tag:
        exists = _run(
            ["git", "rev-parse", "--verify", "--quiet", f"refs/tags/{release_tag}"],
            root,
        )
        if exists.returncode == 0:
            target = f"{release_tag}^"

    process = _run(["git", "describe", "--tags", "--abbrev=0", target], root)
    if process.returncode != 0:
        return None

    tag = process.stdout.strip()
    return tag or None


def evaluate_decision(
    hash_value: str | None,
    previous_tag: str | None,
    source_label: str | None,
    source_digest: str | None,
    force_build: bool,
) -> tuple[str, str]:
    if force_build:
        return "build", "forced"
    if not hash_value:
        return "build", "no-hash"
    if not previous_tag:
        return "build", "no-previous-tag"
    if not source_digest:
        return "build", "previous-image-unavailable"
    if source_label != hash_value:
        return "build", "hash-mismatch"
    return "reuse", "hash-match"


def inspect_remote_image(image_ref: str, root: str) -> tuple[str | None, str | None]:
    process = _run(
        [
            "docker",
            "buildx",
            "imagetools",
            "inspect",
            image_ref,
            "--format",
            "{{json .}}",
        ],
        root,
    )
    if process.returncode != 0:
        return None, None

    try:
        data = json.loads(process.stdout)
    except json.JSONDecodeError:
        return None, None

    manifest = data.get("manifest") or data.get("Manifest") or {}
    digest = manifest.get("digest") or manifest.get("Digest")
    image = data.get("image") or data.get("Image") or {}
    config = image.get("config") or image.get("Config") or {}
    labels = config.get("Labels") or config.get("labels") or {}
    label = labels.get(LABEL) if isinstance(labels, dict) else None

    return (
        label if isinstance(label, str) else "",
        digest if isinstance(digest, str) else None,
    )


def inspect_remote_digest(image_ref: str, root: str) -> str | None:
    process = _run(
        [
            "docker",
            "buildx",
            "imagetools",
            "inspect",
            image_ref,
            "--format",
            "{{.Manifest.Digest}}",
        ],
        root,
    )
    if process.returncode != 0:
        return None

    digest = process.stdout.strip()
    return digest or None


def inspect_local_image(image_ref: str, root: str) -> tuple[str | None, str | None]:
    process = _run(["docker", "image", "inspect", image_ref], root)
    if process.returncode != 0:
        return None, None

    try:
        data = json.loads(process.stdout)
    except json.JSONDecodeError:
        return None, None

    if not isinstance(data, list) or not data or not isinstance(data[0], dict):
        return None, None

    entry = data[0]
    image_id = entry.get("Id")
    config = entry.get("Config") or {}
    labels = config.get("Labels") or {}
    label = labels.get(LABEL) if isinstance(labels, dict) else None

    return (
        label if isinstance(label, str) else "",
        image_id if isinstance(image_id, str) else None,
    )


def target_tags_for(image: str, tag: str, short_sha: str) -> list[str]:
    tags = [f"{image}:{tag}", f"{image}:sha-{short_sha}"]
    if SEMANTIC_VERSION.match(tag):
        tags.append(f"{image}:latest")
    return tags


def retag_remote(
    image: str,
    source_digest: str,
    target_tags: list[str],
    root: str,
) -> tuple[bool, bool, str]:
    before = {tag: inspect_remote_digest(tag, root) for tag in target_tags}
    source_ref = f"{image}@{source_digest}"
    arguments = ["docker", "buildx", "imagetools", "create", "--prefer-index=false"]
    for tag in target_tags:
        arguments.extend(["--tag", tag])
    arguments.append(source_ref)

    process = _run(arguments, root)
    if process.returncode != 0:
        changed = False
        for tag in target_tags:
            current = inspect_remote_digest(tag, root)
            if current != before[tag]:
                changed = True
                break
        detail = process.stderr.strip() or process.stdout.strip() or "ошибка registry"
        return False, changed, detail

    for tag in target_tags:
        current = inspect_remote_digest(tag, root)
        if current != source_digest:
            return (
                False,
                True,
                f"тег {tag} указывает на {current or 'неизвестный digest'},"
                f" ожидался {source_digest}",
            )

    return True, True, ""


def retag_local(
    source_ref: str,
    source_image_id: str,
    target_tags: list[str],
    root: str,
) -> tuple[bool, bool, str]:
    before = {tag: inspect_local_image(tag, root)[1] for tag in target_tags}

    for tag in target_tags:
        process = _run(["docker", "tag", source_ref, tag], root)
        if process.returncode != 0:
            changed = False
            for target in target_tags:
                current = inspect_local_image(target, root)[1]
                if current != before[target]:
                    changed = True
                    break
            detail = process.stderr.strip() or process.stdout.strip() or "docker tag"
            return False, changed, detail

    for tag in target_tags:
        current = inspect_local_image(tag, root)[1]
        if current != source_image_id:
            return (
                False,
                True,
                f"тег {tag} указывает на {current or 'неизвестный образ'},"
                f" ожидался {source_image_id}",
            )

    return True, True, ""


def _clean(value: object) -> str:
    if isinstance(value, bool):
        return "true" if value else "false"
    text = "" if value is None else str(value)
    return " ".join(text.splitlines()).strip()


def emit_result(
    result: dict,
    output_format: str,
    github_output: str | None,
) -> None:
    if github_output:
        keys = [
            "action",
            "reason",
            "hash",
            "previous_tag",
            "source_tag",
            "digest",
            "source_image_id",
            "reused",
        ]
        with open(github_output, "a", encoding="utf-8") as stream:
            for key in keys:
                stream.write(f"{key}={_clean(result.get(key))}\n")

    if output_format == "kv":
        keys = [
            "service",
            "image",
            "action",
            "reason",
            "hash",
            "previous_tag",
            "source_tag",
            "source_digest",
            "source_image_id",
            "digest",
            "reused",
        ]
        for key in keys:
            print(f"{key}\t{_clean(result.get(key))}")
        targets = " ".join(result.get("target_tags") or [])
        print(f"target_tags\t{targets}")
        return

    print(json.dumps(result, ensure_ascii=False))


def command_plan(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(prog="release_images.py plan")
    parser.add_argument("--root", default=".")
    parser.add_argument("--output")
    parser.add_argument("--compose-file", default=DEFAULT_COMPOSE_FILE)
    parser.add_argument("--env-file", default=DEFAULT_ENV_FILE)
    options = parser.parse_args(argv)

    try:
        plan = compute_plan(options.root, options.compose_file, options.env_file)
    except (ReleaseImageError, OSError, json.JSONDecodeError) as error:
        sys.stderr.write(f"release_images: {error}\n")
        return 1

    payload = json.dumps(plan, ensure_ascii=False, sort_keys=True, indent=2)
    if options.output:
        with open(options.output, "w", encoding="utf-8", newline="\n") as stream:
            stream.write(payload + "\n")
    else:
        print(payload)
    return 0


def command_hash(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(prog="release_images.py hash")
    parser.add_argument("--root", default=".")
    parser.add_argument("--dockerfile", required=True)
    parser.add_argument("--context")
    parser.add_argument("--build-config", default="{}")
    options = parser.parse_args(argv)

    root = os.path.abspath(options.root)
    context = options.context or root
    if not os.path.isabs(context):
        context = os.path.join(root, context)
    dockerfile = options.dockerfile
    if not os.path.isabs(dockerfile):
        dockerfile = os.path.join(root, dockerfile)

    try:
        build_config = json.loads(options.build_config or "{}")
    except json.JSONDecodeError as error:
        sys.stderr.write(f"release_images: некорректный --build-config: {error}\n")
        return 2

    try:
        value = docker_inputs.compute_hash(
            root,
            context,
            dockerfile,
            strip_release_build_args(build_config),
            {},
        )
    except docker_inputs.InputHashError as error:
        sys.stderr.write(f"release_images: {error}\n")
        return 1

    print(value)
    return 0


def command_evaluate(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(prog="release_images.py evaluate")
    parser.add_argument("--hash", dest="hash_value", default="")
    parser.add_argument("--previous-tag", default="")
    parser.add_argument("--source-label", default="")
    parser.add_argument("--source-digest", default="")
    parser.add_argument("--force-build", action="store_true")
    options = parser.parse_args(argv)

    action, reason = evaluate_decision(
        options.hash_value,
        options.previous_tag,
        options.source_label,
        options.source_digest,
        options.force_build,
    )
    print(
        json.dumps(
            {
                "action": action,
                "reason": reason,
                "hash": options.hash_value or None,
                "previous_tag": options.previous_tag or None,
                "source_digest": options.source_digest or None,
            },
            ensure_ascii=False,
        )
    )
    return 0


def command_prepare(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(prog="release_images.py prepare")
    parser.add_argument("--root", default=".")
    parser.add_argument("--service", required=True)
    parser.add_argument("--image", required=True)
    parser.add_argument("--tag", required=True)
    parser.add_argument("--short-sha", required=True)
    parser.add_argument("--mode", choices=["remote", "local"], default="local")
    parser.add_argument("--target-tag", action="append", default=[])
    parser.add_argument("--plan")
    parser.add_argument("--previous-tag", default=None)
    parser.add_argument("--force-build", action="store_true")
    parser.add_argument("--format", choices=["json", "kv"], default="json")
    parser.add_argument("--github-output", default=None)
    options = parser.parse_args(argv)

    root = os.path.abspath(options.root)
    target_tags = options.target_tag or target_tags_for(
        options.image, options.tag, options.short_sha
    )
    if options.previous_tag is not None:
        previous_tag = options.previous_tag or None
    else:
        previous_tag = resolve_previous_tag(root, options.tag)

    plan = load_plan(options.plan, root)
    hash_value = None
    if isinstance(plan, dict):
        entry = plan.get(options.service)
        if isinstance(entry, dict) and isinstance(entry.get("hash"), str):
            hash_value = entry["hash"]

    result: dict[str, object] = {
        "service": options.service,
        "image": options.image,
        "hash": hash_value,
        "action": "build",
        "reason": "",
        "previous_tag": previous_tag,
        "source_tag": None,
        "source_digest": None,
        "source_image_id": None,
        "target_tags": target_tags,
        "reused": False,
    }

    source_label: str | None = None
    source_digest: str | None = None
    source_image_id: str | None = None
    source_ref = None

    if previous_tag:
        source_ref = f"{options.image}:{previous_tag}"
        result["source_tag"] = source_ref

        if options.mode == "remote":
            if not options.force_build and hash_value:
                source_label, source_digest = inspect_remote_image(source_ref, root)
        else:
            if not options.force_build and hash_value:
                source_label, source_image_id = inspect_local_image(source_ref, root)
                source_digest = source_image_id

    action, reason = evaluate_decision(
        hash_value,
        previous_tag,
        source_label,
        source_digest,
        options.force_build,
    )
    result["action"] = action
    result["reason"] = reason

    if action == "reuse":
        if options.mode == "remote":
            assert source_digest is not None
            result["source_digest"] = source_digest
            result["digest"] = source_digest
            success, changed, detail = retag_remote(
                options.image, source_digest, target_tags, root
            )
        else:
            assert source_image_id is not None
            assert source_ref is not None
            result["source_image_id"] = source_image_id
            result["digest"] = source_digest
            success, changed, detail = retag_local(
                source_ref, source_image_id, target_tags, root
            )

        if success:
            result["reused"] = True
        elif not changed:
            # Ни один тег не успел измениться — безопасно откатиться на сборку.
            result["action"] = "build"
            result["reason"] = f"retag-failed: {detail}"
            result["source_digest"] = None
            result["source_image_id"] = None
            result["digest"] = None
            result["reused"] = False
        else:
            sys.stderr.write(
                f"release_images: перетегирование {options.image} изменило теги,"
                f" но проверка не прошла: {detail}\n"
            )
            return 3

    emit_result(result, options.format, options.github_output)
    return 0


def main(argv: list[str]) -> int:
    if not argv:
        sys.stderr.write(
            "Использование: release_images.py plan|prepare|evaluate ...\n"
        )
        return 2

    command = argv[0]
    rest = argv[1:]

    if command == "plan":
        return command_plan(rest)
    if command == "prepare":
        return command_prepare(rest)
    if command == "evaluate":
        return command_evaluate(rest)
    if command == "hash":
        return command_hash(rest)

    sys.stderr.write(f"Неизвестная команда: {command}\n")
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
