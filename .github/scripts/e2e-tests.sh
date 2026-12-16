#!/usr/bin/env bash
# Запускает навигационные тесты в контейнере.
#
# Без ручных фильтров тесты делятся на три шарда по trait Shard и идут
# параллельно на одном стенде. Если передан FILTER_CLASS или FILTER_METHOD,
# запускается один отфильтрованный контейнер — так удобнее отлаживать падение.
set -euo pipefail

readonly artifacts="${E2E_ARTIFACTS_DIR:-e2e-artifacts}"
readonly results="${artifacts}/test-results"
readonly image="${MARS_CLIENTUI_TESTS_IMAGE:-mars-clientui-tests}"

mkdir -p "$results"
absolute_results="$(cd "$results" && pwd)"

run_test() {
    local name="$1"
    shift

    docker run --rm \
        --network host \
        --shm-size=1g \
        -v "${absolute_results}:/artifacts" \
        -e MARS_CLIENTUI_BASE_URL \
        -e RABBITMQ_USER \
        -e RABBITMQ_PASSWORD \
        "$image" \
        -result-trx "/artifacts/${name}.trx" \
        "$@" \
        > "${artifacts}/${name}.log" 2>&1
}

print_log() {
    local name="$1"

    printf '\n===== %s =====\n' "$name"
    cat "${artifacts}/${name}.log" || true
}

filter_class="${FILTER_CLASS:-}"
filter_method="${FILTER_METHOD:-}"

if [[ -n "$filter_class" || -n "$filter_method" ]]; then
    extra_args=()
    if [[ -n "$filter_class" ]]; then
        extra_args+=(-class "$filter_class")
    fi
    if [[ -n "$filter_method" ]]; then
        extra_args+=(-method "$filter_method")
    fi

    rc=0
    run_test filtered "${extra_args[@]}" || rc=$?
    print_log filtered
    exit "$rc"
fi

set +e
run_test shard-a -trait "Shard=A" &
pid_a=$!
run_test shard-b -trait "Shard=B" &
pid_b=$!
run_test shard-c -trait "Shard=C" &
pid_c=$!
wait "$pid_a"
rc_a=$?
wait "$pid_b"
rc_b=$?
wait "$pid_c"
rc_c=$?
set -e

print_log shard-a
print_log shard-b
print_log shard-c

if [[ "$rc_a" -ne 0 || "$rc_b" -ne 0 || "$rc_c" -ne 0 ]]; then
    echo "Шард A: код ${rc_a}, шард B: код ${rc_b}, шард C: код ${rc_c}." >&2
    exit 1
fi
