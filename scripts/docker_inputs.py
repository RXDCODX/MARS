#!/usr/bin/env python3
"""Хэш входов Docker-образа для пропуска неизменённых сборок.

Команды:
  plan --root <root> -- <аргументы docker compose>
      Запускает `docker compose ... config --format json`, считает SHA-256
      входов каждого build-сервиса и печатает строки
      `service<TAB>image<TAB>hash`.
  hash --root <root> --dockerfile <path> [--context <path>] [--build-config <json>]
      Считает хэш одного Dockerfile (для тестов и отладки).

Вход образа — Dockerfile, его COPY-источники из build-контекста (с учётом
.dockerignore, --parents и glob-ов), а также build-секция compose. Пути и
содержимое файлов нормализуются, поэтому хэш стабилен между запусками.
"""

from __future__ import annotations

import glob
import hashlib
import json
import os
import re
import shlex
import subprocess
import sys
import xml.etree.ElementTree as ElementTree

HASH_VERSION = "mars-docker-inputs-v2"

CONSTANTS_PROJECT = (
    "src/MARS.Shared/MARS.Shared.Constants/MARS.Shared.Constants.csproj"
)


class InputHashError(Exception):
    pass


def _normalize_rel(path: str) -> str:
    path = path.replace("\\", "/")
    while path.startswith("./"):
        path = path[2:]
    return path


def _pattern_to_regex(pattern: str) -> re.Pattern[str]:
    index = 0
    result = "^"
    while index < len(pattern):
        char = pattern[index]
        if char == "*":
            if index + 1 < len(pattern) and pattern[index + 1] == "*":
                index += 2
                if index < len(pattern) and pattern[index] == "/":
                    result += "(?:.*/)?"
                    index += 1
                else:
                    result += ".*"
                continue
            result += "[^/]*"
        elif char == "?":
            result += "[^/]"
        elif char == "[":
            close = pattern.find("]", index + 1)
            if close < 0:
                result += re.escape(char)
            else:
                result += pattern[index : close + 1]
                index = close
        else:
            result += re.escape(char)
        index += 1
    result += "$"
    return re.compile(result)


class DockerIgnore:
    def __init__(self, context: str) -> None:
        self.rules: list[tuple[bool, bool, re.Pattern[str]]] = []
        path = os.path.join(context, ".dockerignore")
        if not os.path.isfile(path):
            return

        with open(path, encoding="utf-8-sig") as stream:
            for raw in stream:
                line = raw.strip()
                if not line or line.startswith("#"):
                    continue
                negated = line.startswith("!")
                if negated:
                    line = line[1:].strip()
                if not line:
                    continue
                directory_only = line.endswith("/")
                line = line.strip("/")
                line = _normalize_rel(line)
                if not line:
                    continue
                self.rules.append(
                    (negated, directory_only, _pattern_to_regex(line))
                )

    def ignored(self, relative_path: str) -> bool:
        relative_path = relative_path.replace("\\", "/")
        parts = relative_path.split("/")
        parents = ["/".join(parts[:index]) for index in range(1, len(parts))]
        ignored = False

        for negated, directory_only, regex in self.rules:
            matched = bool(regex.fullmatch(relative_path))
            if not matched and directory_only:
                matched = any(regex.fullmatch(parent) for parent in parents)
            if matched:
                ignored = not negated

        return ignored


def _dockerfile_instructions(path: str) -> list[str]:
    with open(path, encoding="utf-8-sig") as stream:
        text = stream.read().replace("\r\n", "\n").replace("\r", "\n")

    instructions: list[str] = []
    buffer = ""

    for raw in text.split("\n"):
        line = raw.strip()
        if not buffer and (not line or line.startswith("#")):
            continue
        if line.endswith("\\"):
            buffer += line[:-1].rstrip() + " "
            continue
        buffer += line
        if buffer.strip():
            instructions.append(buffer.strip())
        buffer = ""

    if buffer.strip():
        instructions.append(buffer.strip())

    return instructions


def _copy_sources(instruction: str) -> list[str] | None:
    if not instruction.upper().startswith("COPY "):
        return None

    rest = instruction[4:].strip()
    if not rest:
        return None

    while True:
        match = re.match(r"^(--[A-Za-z0-9-]+(?:=\S+)?)\s+", rest)
        if not match:
            break
        flag = match.group(1)
        if flag == "--from" or flag.startswith("--from="):
            return None
        rest = rest[match.end() :]

    if rest.startswith("["):
        try:
            parts = json.loads(rest)
        except json.JSONDecodeError as error:
            raise InputHashError(f"не удалось разобрать COPY {rest!r}: {error}") from error
        if not isinstance(parts, list) or len(parts) < 2:
            raise InputHashError(f"некорректный COPY: {rest!r}")
        parts = [str(part) for part in parts]
    else:
        try:
            parts = shlex.split(rest)
        except ValueError as error:
            raise InputHashError(f"не удалось разобрать COPY {rest!r}: {error}") from error
        if len(parts) < 2:
            raise InputHashError(f"некорректный COPY: {rest!r}")

    return parts[:-1]


def _expand_source(context: str, source: str, ignore: DockerIgnore) -> list[str]:
    relative = _normalize_rel(source).rstrip("/")
    if not relative:
        raise InputHashError(f"пустой COPY-источник: {source!r}")
    if relative.startswith("/"):
        raise InputHashError(f"абсолютный COPY-источник: {source!r}")

    pattern = os.path.join(context, *relative.split("/"))
    if any(char in relative for char in "*?["):
        matches = glob.glob(pattern)
        if not matches:
            raise InputHashError(f"COPY-источник не найден: {source!r}")
    else:
        if not os.path.exists(pattern):
            raise InputHashError(f"COPY-источник не найден: {source!r}")
        matches = [pattern]

    result: list[str] = []
    for match in matches:
        if os.path.isdir(match):
            for base, directories, names in os.walk(match):
                relative_base = _normalize_rel(os.path.relpath(base, context))
                directories[:] = [
                    directory
                    for directory in directories
                    if not ignore.ignored(_normalize_rel(os.path.join(relative_base, directory)))
                ]
                for name in names:
                    absolute = os.path.join(base, name)
                    relative_file = _normalize_rel(os.path.relpath(absolute, context))
                    if not ignore.ignored(relative_file):
                        result.append(absolute)
        elif os.path.isfile(match):
            relative_file = _normalize_rel(os.path.relpath(match, context))
            if not ignore.ignored(relative_file):
                result.append(match)

    return result


def _collect_files(
    context: str, dockerfile: str, ignore: DockerIgnore
) -> dict[str, str]:
    files: dict[str, str] = {}

    for instruction in _dockerfile_instructions(dockerfile):
        sources = _copy_sources(instruction)
        if sources is None:
            continue

        for source in sources:
            for absolute in _expand_source(context, source, ignore):
                relative = _normalize_rel(os.path.relpath(absolute, context))
                if ignore.ignored(relative):
                    continue
                files[relative] = absolute

    return files


def _project_index(
    context: str, project_cache: dict | None = None
) -> tuple[dict[str, str], dict[str, list[str]]]:
    """Карта csproj и их ProjectReference из src/ (с неявной ссылкой на Constants)."""
    if project_cache is not None and "projects" in project_cache:
        return project_cache["projects"]

    projects: dict[str, str] = {}
    references: dict[str, list[str]] = {}
    src_root = os.path.join(context, "src")
    skipped = {"obj", "bin", "node_modules", ".git"}

    if os.path.isdir(src_root):
        for base, directories, names in os.walk(src_root):
            directories[:] = [name for name in directories if name not in skipped]
            for name in names:
                if not name.endswith(".csproj"):
                    continue
                absolute = os.path.join(base, name)
                relative = _normalize_rel(os.path.relpath(absolute, context))
                projects[relative] = _normalize_rel(os.path.relpath(base, context))

    for relative in sorted(projects):
        absolute = os.path.join(context, *relative.split("/"))
        refs: list[str] = []
        try:
            document = ElementTree.parse(absolute).getroot()
        except (ElementTree.ParseError, OSError):
            references[relative] = refs
            continue
        for element in document.iter():
            if element.tag.rsplit("}", 1)[-1] != "ProjectReference":
                continue
            include = element.attrib.get("Include")
            if not include:
                continue
            target = os.path.normpath(
                os.path.join(
                    os.path.dirname(absolute),
                    include.replace("\\", "/"),
                )
            )
            refs.append(_normalize_rel(os.path.relpath(target, context)))
        references[relative] = refs

    if CONSTANTS_PROJECT in projects:
        for relative in projects:
            if relative == CONSTANTS_PROJECT:
                continue
            refs = references.setdefault(relative, [])
            if CONSTANTS_PROJECT not in refs:
                refs.append(CONSTANTS_PROJECT)

    result = (projects, references)
    if project_cache is not None:
        project_cache["projects"] = result
    return result


def _project_closure(
    start: str, references: dict[str, list[str]]
) -> set[str]:
    seen = {start}
    pending = [start]
    while pending:
        current = pending.pop()
        for reference in references.get(current, ()):
            if reference not in seen:
                seen.add(reference)
                pending.append(reference)
    return seen


def _publish_project(dockerfile: str) -> str | None:
    for instruction in _dockerfile_instructions(dockerfile):
        match = re.search(
            r"\bdotnet\s+publish\s+[\"']?([^\"'\s]+\.csproj)",
            instruction,
        )
        if match:
            return _normalize_rel(match.group(1))
    return None


def _filter_to_project_closure(
    context: str,
    dockerfile: str,
    files: dict[str, str],
    project_cache: dict | None,
) -> dict[str, str]:
    host = _publish_project(dockerfile)
    if host is None:
        return files

    project_dirs, references = _project_index(context, project_cache)
    if host not in project_dirs:
        return files

    closure = _project_closure(host, references)
    ordered = sorted(project_dirs.items(), key=lambda item: len(item[1]), reverse=True)
    filtered: dict[str, str] = {}

    for relative, absolute in files.items():
        owner = None
        for project, directory in ordered:
            if relative.startswith(directory + "/"):
                owner = project
                break
        if owner is not None and owner not in closure:
            continue
        filtered[relative] = absolute

    return filtered


def _file_digest(path: str, cache: dict[str, str]) -> str:
    cached = cache.get(path)
    if cached is not None:
        return cached

    digest = hashlib.sha256()
    with open(path, "rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    value = digest.hexdigest()
    cache[path] = value
    return value


def _canonical_build_config(build: dict, root: str) -> dict:
    result = {}
    root_abs = os.path.abspath(root)
    for key in sorted(build):
        value = build[key]
        if key == "context" and isinstance(value, str):
            context = value if os.path.isabs(value) else os.path.join(root_abs, value)
            try:
                value = _normalize_rel(os.path.relpath(os.path.abspath(context), root_abs))
            except ValueError:
                value = value.replace("\\", "/")
        result[key] = value
    return result


def compute_hash(
    root: str,
    context: str,
    dockerfile: str,
    build_config: dict,
    digest_cache: dict[str, str],
    project_cache: dict | None = None,
) -> str:
    root = os.path.abspath(root)
    context = os.path.abspath(context)
    dockerfile = os.path.abspath(dockerfile)

    if not os.path.isfile(dockerfile):
        raise InputHashError(f"Dockerfile не найден: {dockerfile}")

    ignore = DockerIgnore(context)
    files = _collect_files(context, dockerfile, ignore)
    files = _filter_to_project_closure(
        context, dockerfile, files, project_cache
    )

    try:
        dockerfile_relative = _normalize_rel(
            os.path.relpath(dockerfile, context)
        )
    except ValueError:
        dockerfile_relative = os.path.basename(dockerfile)

    digest = hashlib.sha256()

    def add(label: str, payload: bytes) -> None:
        digest.update(label.encode("utf-8"))
        digest.update(b"\0")
        digest.update(payload)
        digest.update(b"\0")

    add("version", HASH_VERSION.encode("utf-8"))
    add(
        "build",
        json.dumps(
            build_config,
            sort_keys=True,
            separators=(",", ":"),
            ensure_ascii=False,
        ).encode("utf-8"),
    )
    with open(dockerfile, "rb") as stream:
        add("dockerfile:" + dockerfile_relative, stream.read())

    for relative in sorted(files):
        add(
            "file:" + relative,
            _file_digest(files[relative], digest_cache).encode("utf-8"),
        )

    return digest.hexdigest()


def _option(argv: list[str], name: str, default: str | None = None) -> str | None:
    for index, value in enumerate(argv):
        if value == name and index + 1 < len(argv):
            return argv[index + 1]
        if value.startswith(name + "="):
            return value[len(name) + 1 :]
    return default


def _compose_arguments(argv: list[str]) -> list[str]:
    if "--" not in argv:
        raise InputHashError("после -- нужны аргументы docker compose")
    index = argv.index("--")
    return argv[index + 1 :]


def iter_build_services(data: dict, root: str):
    """Обходит build-сервисы compose config в отсортированном порядке."""
    root = os.path.abspath(root)
    project = data.get("name") or "default"
    services = data.get("services") or {}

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
        yield service, context_abs, dockerfile_abs, image, build


def build_plan(
    root: str,
    data: dict,
    build_config_transform=None,
) -> dict[str, dict[str, str]]:
    root = os.path.abspath(root)
    digest_cache: dict[str, str] = {}
    project_cache: dict = {}
    plan: dict[str, dict[str, str]] = {}

    for service, context_abs, dockerfile_abs, image, build in iter_build_services(
        data, root
    ):
        build_config = _canonical_build_config(build, root)
        if build_config_transform is not None:
            build_config = build_config_transform(build_config)

        try:
            value = compute_hash(
                root,
                context_abs,
                dockerfile_abs,
                build_config,
                digest_cache,
                project_cache,
            )
        except InputHashError as error:
            raise InputHashError(f"{service}: {error}") from error

        plan[service] = {"hash": value, "image": image}

    return plan


def command_hash(argv: list[str]) -> int:
    root = _option(argv, "--root", ".")
    dockerfile = _option(argv, "--dockerfile")
    if not dockerfile:
        raise InputHashError("не указан --dockerfile")
    context = _option(argv, "--context", root)
    build_config_raw = _option(argv, "--build-config", "{}")
    try:
        build_config = json.loads(build_config_raw or "{}")
    except json.JSONDecodeError as error:
        raise InputHashError(f"некорректный --build-config: {error}") from error

    dockerfile_abs = dockerfile if os.path.isabs(dockerfile) else os.path.join(root, dockerfile)
    context_abs = context if os.path.isabs(context) else os.path.join(root, context)
    print(compute_hash(root, context_abs, dockerfile_abs, build_config, {}))
    return 0


def command_plan(argv: list[str]) -> int:
    root = os.path.abspath(_option(argv, "--root", ".") or ".")
    compose_arguments = _compose_arguments(argv)
    if compose_arguments and compose_arguments[0] == "compose":
        compose_arguments = compose_arguments[1:]

    process = subprocess.run(
        ["docker", "compose", *compose_arguments, "config", "--format", "json"],
        capture_output=True,
        text=True,
        encoding="utf-8",
    )
    if process.returncode != 0:
        sys.stderr.write(process.stderr or "docker compose config завершился с ошибкой\n")
        return process.returncode or 1

    data = json.loads(process.stdout)
    plan = build_plan(root, data)
    lines = [
        f"{service}\t{entry['image']}\t{entry['hash']}"
        for service, entry in plan.items()
    ]

    if lines:
        print("\n".join(lines))
    return 0


def main(argv: list[str]) -> int:
    if not argv:
        sys.stderr.write("Использование: docker_inputs.py plan|hash ...\n")
        return 2

    command = argv[0]
    rest = argv[1:]

    try:
        if command == "plan":
            return command_plan(rest)
        if command == "hash":
            return command_hash(rest)
        sys.stderr.write(f"Неизвестная команда: {command}\n")
        return 2
    except InputHashError as error:
        sys.stderr.write(f"docker_inputs: {error}\n")
        return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
