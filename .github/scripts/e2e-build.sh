#!/usr/bin/env bash
# Собирает образы e2e-стенда или образ тестов с BuildKit-кешем в GHCR.
#
# Кеш читается всегда, а пишется только когда E2E_BUILD_CACHE_WRITE=true
# (в workflow это разрешено только для main). При пустом владельце репозитория
# сборка идёт без кеша, чтобы скрипт можно было запустить локально.
set -euo pipefail

readonly mode="${1:-}"
case "$mode" in
    stand | tests) ;;
    *)
        echo "usage: $0 <stand|tests>" >&2
        exit 2
        ;;
esac

cache_repo="${E2E_BUILD_CACHE_REPO:-}"
if [[ -z "$cache_repo" && -n "${GITHUB_REPOSITORY_OWNER:-}" ]]; then
    owner="$(printf '%s' "$GITHUB_REPOSITORY_OWNER" | tr '[:upper:]' '[:lower:]')"
    cache_repo="ghcr.io/${owner}/mars-e2e-cache"
fi
cache_write="$(printf '%s' "${E2E_BUILD_CACHE_WRITE:-false}" | tr '[:upper:]' '[:lower:]')"

cache_ref() {
    printf '%s-%s:main' "$cache_repo" "$1"
}

cache_from_spec() {
    printf 'type=registry,ref=%s' "$(cache_ref "$1")"
}

cache_to_spec() {
    printf 'type=registry,ref=%s,mode=max,ignore-error=true' "$(cache_ref "$1")"
}

build_stand() {
    local compose=(docker compose --env-file .env.production -f docker-compose.e2e.yml)

    if [[ -z "$cache_repo" ]]; then
        "${compose[@]}" --progress plain build
        return
    fi

    local override="${RUNNER_TEMP:-/tmp}/e2e-compose-cache-override.yml"
    local services=()
    mapfile -t services < <(
        docker compose --env-file .env.production -f docker-compose.e2e.yml config --format json \
            | jq -r '.services | to_entries[] | select(.value.build != null) | .key' \
            | sort
    )

    if [[ "${#services[@]}" -eq 0 ]]; then
        echo "::error::В docker-compose.e2e.yml не найдено сервисов с build." >&2
        exit 1
    fi

    {
        echo "services:"
        for service in "${services[@]}"; do
            echo "  ${service}:"
            echo "    build:"
            echo "      cache_from:"
            echo "        - $(cache_from_spec "$service")"
            if [[ "$cache_write" == "true" ]]; then
                echo "      cache_to:"
                echo "        - $(cache_to_spec "$service")"
            fi
        done
    } > "$override"

    "${compose[@]}" -f "$override" --progress plain build
}

build_tests() {
    local args=(
        buildx build
        --load
        -f tests/MARS.ClientUi.Tests/Dockerfile
        -t mars-clientui-tests
    )

    if [[ -n "$cache_repo" ]]; then
        args+=(--cache-from "$(cache_from_spec clientui-tests)")
        if [[ "$cache_write" == "true" ]]; then
            args+=(--cache-to "$(cache_to_spec clientui-tests)")
        fi
    fi

    docker "${args[@]}" .
}

case "$mode" in
    stand) build_stand ;;
    tests) build_tests ;;
esac
