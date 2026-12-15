#!/usr/bin/env bash
# Удаляет старые версии GHCR-пакетов кеша сборки e2e, оставляя последние keep.
set -euo pipefail

readonly owner="${GITHUB_REPOSITORY_OWNER:?GITHUB_REPOSITORY_OWNER не задан}"
readonly prefix="${E2E_CACHE_PREFIX:-mars-e2e-cache-}"
readonly keep="${E2E_CACHE_KEEP:-2}"

if [[ "$keep" -lt 1 ]]; then
    echo "::error::E2E_CACHE_KEEP должен быть больше нуля." >&2
    exit 1
fi

account_type="$(gh api "/users/${owner}" --jq '.type')"
if [[ "$account_type" == "Organization" ]]; then
    base="/orgs/${owner}"
else
    base="/users/${owner}"
fi

packages="$(
    gh api --paginate "${base}/packages?package_type=container&per_page=100" \
        --jq '.[].name' | { grep -E "^${prefix}" || true; }
)"

for package in $packages; do
    stale_ids="$(
        gh api --paginate "${base}/packages/container/${package}/versions?per_page=100" \
            | jq -s -r --argjson keep "$keep" \
                'add | sort_by(.created_at) | reverse | .[$keep:] | .[].id'
    )"

    for version_id in $stale_ids; do
        echo "Удаляю ${package}: версия ${version_id}"
        gh api -X DELETE "${base}/packages/container/${package}/versions/${version_id}" --silent
    done
done
