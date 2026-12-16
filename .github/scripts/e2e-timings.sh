#!/usr/bin/env bash
# Добавляет таблицу длительностей шагов e2e в job summary.
set -euo pipefail

readonly timings="${E2E_ARTIFACTS_DIR:-e2e-artifacts}/timings.tsv"

if [[ ! -f "$timings" ]]; then
    exit 0
fi

{
    echo "### Тайминги e2e"
    echo
    echo "| Шаг | Секунды |"
    echo "| --- | ---: |"
    awk -F '\t' 'NF >= 2 { printf "| %s | %s |\n", $1, $2 }' "$timings"
} >> "${GITHUB_STEP_SUMMARY:-/dev/null}"
