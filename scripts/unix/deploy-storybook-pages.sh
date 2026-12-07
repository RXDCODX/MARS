#!/usr/bin/env bash
#
# Публикует собранный Storybook в ветку gh-pages одним коммитом.
#
# Отдельный скрипт, а не inline-шаги workflow: тот же деплой нужен локально,
# и в CI важно, чтобы публиковался ровно тот каталог, который проверил smoke.
#
# Примеры:
#   GITHUB_TOKEN=... ./scripts/unix/deploy-storybook-pages.sh
#   ./scripts/unix/deploy-storybook-pages.sh --dir src/MARS.ClientUi/storybook-static --dry-run
#   ./scripts/unix/deploy-storybook-pages.sh --remote git@github.com:owner/repo.git

set -euo pipefail

MARS_SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

# shellcheck source=common.sh
. "$MARS_SCRIPT_DIR/common.sh"

cd "$(mars_root_or_die "$MARS_SCRIPT_DIR")"

deploy_dir="src/MARS.ClientUi/storybook-static"
branch="gh-pages"
remote=""
message="docs: publish Storybook"
dry_run=false

require_value() {
    if [ "$#" -lt 2 ]; then
        fail "опция $1 требует значение"
    fi
}

while [ "$#" -gt 0 ]; do
    case "$1" in
        --dir)
            require_value "$@"
            deploy_dir="$2"
            shift 2
            ;;
        --branch)
            require_value "$@"
            branch="$2"
            shift 2
            ;;
        --remote)
            require_value "$@"
            remote="$2"
            shift 2
            ;;
        --message)
            require_value "$@"
            message="$2"
            shift 2
            ;;
        --dry-run)
            dry_run=true
            shift
            ;;
        -h | --help)
            mars_help "$0"
            exit 0
            ;;
        *)
            fail "неизвестный аргумент: $1"
            ;;
    esac
done

case "$branch" in
    main | master)
        fail "отказываюсь публиковать в $branch"
        ;;
esac

if [ ! -d "$deploy_dir" ]; then
    fail "каталог сборки не найден: $deploy_dir. Сначала: cd src/MARS.ClientUi && STORYBOOK_BASE=/MARS/ yarn build-storybook"
fi

if [ ! -f "$deploy_dir/index.html" ] || [ ! -f "$deploy_dir/iframe.html" ]; then
    fail "$deploy_dir не похож на сборку Storybook (нет index.html/iframe.html)"
fi

token="${GITHUB_TOKEN:-${GH_PAGES_TOKEN:-}}"
repository="${GITHUB_REPOSITORY:-}"

if [ -z "$remote" ]; then
    if [ -n "$repository" ]; then
        remote="https://github.com/$repository.git"
    else
        remote="$(git remote get-url origin 2>/dev/null || true)"
    fi
fi

if [ -z "$remote" ]; then
    fail "не удалось определить remote (--remote, GITHUB_REPOSITORY или origin)"
fi

if [ -n "$token" ]; then
    case "$remote" in
        https://github.com/*)
            remote="https://x-access-token:${token}@github.com/${remote#https://github.com/}"
            ;;
        https://*@github.com/*)
            # Токен уже в URL: не дублируем.
            ;;
        *)
            echo "deploy-storybook-pages: токен задан, но remote не GitHub; публикую без него." >&2
            ;;
    esac
fi

if [ "$dry_run" = true ]; then
    echo "deploy-storybook-pages: dry-run"
    echo "  каталог: $deploy_dir"
    echo "  ветка:   $branch"
    echo "  remote:  $(printf '%s' "$remote" | sed -E 's#(x-access-token:)[^@]+@#\1***@#')"
    exit 0
fi

touch "$deploy_dir/.nojekyll"

# Ветка публикации — один коммит: прежняя история не нужна, а переиспользование
# `.git` после повторной сборки росло бы историей артефактов.
rm -rf "$deploy_dir/.git"

git -C "$deploy_dir" init -q
git -C "$deploy_dir" checkout -q -B "$branch"
git -C "$deploy_dir" config user.name "github-actions[bot]"
git -C "$deploy_dir" config user.email "41898282+github-actions[bot]@users.noreply.github.com"
git -C "$deploy_dir" add -A

if git -C "$deploy_dir" diff --cached --quiet; then
    echo "deploy-storybook-pages: изменений нет, публикация не нужна."
    exit 0
fi

git -C "$deploy_dir" commit -qm "$message"
git -C "$deploy_dir" push -q --force "$remote" "$branch"

echo "deploy-storybook-pages: опубликовано в $branch"
