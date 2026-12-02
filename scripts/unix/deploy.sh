#!/usr/bin/env bash
set -euo pipefail

# Развёртывание стенда MARS из опубликованных образов GHCR.
# Использование: ./scripts/unix/deploy.sh [--action pull|up] [--tag v0.0.1]

action="up"
tag=""
registry="ghcr.io"
owner=""

while [[ $# -gt 0 ]]; do
    case "$1" in
        --action) action="$2"; shift 2 ;;
        --tag) tag="$2"; shift 2 ;;
        --registry) registry="$2"; shift 2 ;;
        --owner) owner="$2"; shift 2 ;;
        *) echo "Unknown option: $1" >&2; exit 1 ;;
    esac
done

action_lower="$(printf '%s' "$action" | tr '[:upper:]' '[:lower:]')"

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$root"

if [[ -z "$tag" ]]; then
    tag="${MARS_IMAGE_TAG:-}"
fi

if [[ -z "$tag" && -f deploy/release.env.template ]]; then
    tag="$(sed -n 's/^MARS_IMAGE_TAG=//p' deploy/release.env.template | head -n1 | tr -d '[:space:]')"
fi

if [[ -z "$tag" ]]; then
    echo "Не задан тег образов. Укажите --tag v0.0.1 или MARS_IMAGE_TAG." >&2
    exit 1
fi

if [[ -z "$owner" ]]; then
    owner="$(git config --get remote.origin.url 2>/dev/null | sed -E 's#.*/([^/]+)(\.git)?$#\1#' || true)"
    if [[ -z "$owner" ]]; then
        owner="rxdcodx"
    fi
fi

export MARS_IMAGE_REGISTRY="${registry}/${owner}"
export MARS_IMAGE_TAG="${tag}"

echo "Registry: ${registry}/${owner}, tag: ${tag}"

compose_args=(
    --env-file .env.production
    --env-file deploy/release.env.template
    -f docker-compose.yml
    -f deploy/docker-compose.release.yml
)

case "$action_lower" in
    pull)
        docker compose "${compose_args[@]}" pull
        ;;
    up)
        docker compose "${compose_args[@]}" pull
        docker compose "${compose_args[@]}" up -d --wait
        ;;
    *)
        echo "Неизвестное действие: $action (ожидается pull или up)" >&2
        exit 1
        ;;
esac
