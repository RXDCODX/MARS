#!/usr/bin/env bash
# Запускает команду и дописывает её длительность в файл таймингов e2e.
set -uo pipefail

readonly label="${1:?usage: $0 <label> <command...>}"
shift
readonly artifacts="${E2E_ARTIFACTS_DIR:-e2e-artifacts}"

mkdir -p "$artifacts"
started="$(date +%s)"

"$@"
rc=$?

printf '%s\t%s\n' "$label" "$(( $(date +%s) - started ))" >> "${artifacts}/timings.tsv"
exit "$rc"
