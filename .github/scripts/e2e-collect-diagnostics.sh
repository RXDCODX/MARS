#!/usr/bin/env bash
# Снимает состояние и логи стенда до docker compose down -v.
set -uo pipefail

readonly compose=(docker compose --env-file .env.production)
readonly artifacts="${E2E_ARTIFACTS_DIR:-e2e-artifacts}"
readonly stack_artifacts="${artifacts}/stack"

mkdir -p "$stack_artifacts"

"${compose[@]}" ps --all > "${stack_artifacts}/ps.txt" 2>&1 || true
"${compose[@]}" logs --no-color > "${stack_artifacts}/logs.txt" 2>&1 || true

printf '%s\n' '--- docker compose ps ---'
cat "${stack_artifacts}/ps.txt" || true
printf '%s\n' '--- docker compose logs (tail 200) ---'
tail -n 200 "${stack_artifacts}/logs.txt" || true
