#!/usr/bin/env bash
# Собирает e2e-стенд без 18 повторных dotnet restore/build/publish в Docker.
#
# Сервисы публикуются один раз на раннере, а Docker-образы получаются тонкими:
# aspnet-база + готовый publish. Образ тестов собирается в фоне параллельно.
# Кеш GHCR используется только для образа тестов и пишется только из main.
set -euo pipefail

readonly mode="${1:-}"
case "$mode" in
    stand | tests) ;;
    *)
        echo "usage: $0 <stand|tests>" >&2
        exit 2
        ;;
esac

readonly artifacts="${E2E_ARTIFACTS_DIR:-e2e-artifacts}"
readonly publish_dir=".e2e-publish"

cache_repo="${E2E_BUILD_CACHE_REPO:-}"
if [[ -z "$cache_repo" && -n "${GITHUB_REPOSITORY_OWNER:-}" ]]; then
    owner="$(printf '%s' "$GITHUB_REPOSITORY_OWNER" | tr '[:upper:]' '[:lower:]')"
    cache_repo="ghcr.io/${owner}/mars-e2e-cache"
fi
cache_write="$(printf '%s' "${E2E_BUILD_CACHE_WRITE:-false}" | tr '[:upper:]' '[:lower:]')"

cache_ref() {
    printf '%s-%s:main' "$cache_repo" "$1"
}

build_tests_image() {
    local args=(
        buildx build
        --load
        -f tests/MARS.ClientUi.Tests/Dockerfile
        -t mars-clientui-tests
    )

    if [[ -n "$cache_repo" ]]; then
        args+=(--cache-from "type=registry,ref=$(cache_ref clientui-tests)")
        if [[ "$cache_write" == "true" ]]; then
            args+=(--cache-to "type=registry,ref=$(cache_ref clientui-tests),mode=max,ignore-error=true")
        fi
    fi

    docker "${args[@]}" .
}

service_specs() {
    cat <<'EOF'
admin|src/MARS.Admin/MARS.Admin.Api/MARS.Admin.Api.csproj|MARS.Admin.Api.dll
alerts|src/MARS.Alerts/MARS.Alerts.Api/MARS.Alerts.Api.csproj|MARS.Alerts.Api.dll
commands|src/MARS.Commands/MARS.Commands.Host/MARS.Commands.Host.csproj|MARS.Commands.Host.dll
discord|src/MARS.Discord/MARS.Discord.Host/MARS.Discord.Host.csproj|MARS.Discord.Host.dll
gateway|src/MARS.Gateway/MARS.Gateway.csproj|MARS.Gateway.dll
media-storage|src/MARS.MediaStorage/MARS.MediaStorage.Host/MARS.MediaStorage.Host.csproj|MARS.MediaStorage.dll
obs|src/MARS.OBS/MARS.OBS.Host/MARS.OBS.Host.csproj|MARS.OBS.Host.dll
scoreboard|src/MARS.Scoreboard/MARS.Scoreboard.Host/MARS.Scoreboard.Host.csproj|MARS.Scoreboard.Host.dll
settings|src/MARS.Settings/MARS.Settings.Host/MARS.Settings.Host.csproj|MARS.Settings.Host.dll
shikimori|src/MARS.Shikimori/MARS.Shikimori.Host/MARS.Shikimori.Host.csproj|MARS.Shikimori.Host.dll
sound-request|src/MARS.SoundRequest/MARS.SoundRequest.Host/MARS.SoundRequest.Host.csproj|MARS.SoundRequest.Host.dll
steam|src/MARS.Steam/MARS.Steam.Host/MARS.Steam.Host.csproj|MARS.Steam.Host.dll
telegram|src/MARS.Telegram/MARS.Telegram.Host/MARS.Telegram.Host.csproj|MARS.Telegram.Host.dll
tts|src/MARS.TTS/MARS.TTS.Host/MARS.TTS.Host.csproj|MARS.TTS.Host.dll
twitch-core|src/MARS.Twitch/MARS.Twitch.Host/MARS.Twitch.Host.csproj|MARS.Twitch.Host.dll
videos365|src/MARS.Videos365/MARS.Videos365.Host/MARS.Videos365.Host.csproj|MARS.Videos365.Host.dll
waifu-gacha|src/MARS.WaifuGacha/MARS.WaifuGacha.Host/MARS.WaifuGacha.Host.csproj|MARS.WaifuGacha.Host.dll
youtube|src/MARS.YouTube/MARS.YouTube.Host/MARS.YouTube.Host.csproj|MARS.YouTube.dll
EOF
}

write_service_dockerfile() {
    local service="$1"
    local dll="$2"
    local base="mcr.microsoft.com/dotnet/aspnet:11.0"
    local extra_run=""

    if [[ "$service" == "media-storage" || "$service" == "youtube" ]]; then
        base="mars-e2e-ffmpeg-base"
    fi

    case "$service" in
        media-storage)
            extra_run='RUN mkdir -p /app/dataprotection-keys \
    && chown -R $APP_UID:$APP_UID /app/dataprotection-keys'
            ;;
        youtube)
            extra_run='RUN mkdir -p /app/yt-dlp \
    && chown -R $APP_UID:$APP_UID /app/yt-dlp'
            ;;
    esac

    cat > "${publish_dir}/${service}/Dockerfile" <<EOF
FROM ${base}
WORKDIR /app
COPY . .
${extra_run}
USER \$APP_UID
ENTRYPOINT ["dotnet", "${dll}"]
EOF
}

build_stand() {
    mkdir -p "$artifacts" "$publish_dir"
    rm -rf "$publish_dir"

    local tests_log="${artifacts}/build-tests-image.log"
    local base_log="${artifacts}/build-ffmpeg-base.log"
    local client_ui_log="${artifacts}/build-client-ui.log"
    local pull_log="${artifacts}/pull-images.log"
    local tests_pid base_pid client_ui_pid="" pull_pid=""

    # Тяжёлые образы стартуют в фоне и перекрываются сборкой .NET.
    build_tests_image > "$tests_log" 2>&1 &
    tests_pid=$!

    mkdir -p "${publish_dir}/.ffmpeg-base"
    cat > "${publish_dir}/.ffmpeg-base/Dockerfile" <<'EOF'
FROM mcr.microsoft.com/dotnet/aspnet:11.0
USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends ffmpeg ca-certificates \
    && rm -rf /var/lib/apt/lists/*
EOF
    docker build -q -t mars-e2e-ffmpeg-base "${publish_dir}/.ffmpeg-base" > "$base_log" 2>&1 &
    base_pid=$!

    if [[ -d .ci/client-ui ]]; then
        docker build -q -t mars-e2e-client-ui .ci/client-ui > "$client_ui_log" 2>&1 &
        client_ui_pid=$!
    fi

    # Инфраструктурные образы (postgres, rabbitmq и т.д.) тянем заранее в фоне,
    # чтобы compose up не тратил на это критический путь.
    if [[ -f .env.production ]]; then
        docker compose --env-file .env.production -f docker-compose.e2e.yml pull --quiet \
            > "$pull_log" 2>&1 &
        pull_pid=$!
    fi

    local phase_started
    phase_started="$(date +%s)"

    # Один restore решения; три проекта вне MARS.slnx нужны публикациям
    # Shikimori/Twitch/TTS. Publish собирает только граф конкретного хоста,
    # поэтому тестовые проекты решения сюда не попадают.
    dotnet restore MARS.slnx --nologo
    for project in \
        src/MARS.Shikimori/MARS.Shikimori.Models/MARS.Shikimori.Models.csproj \
        src/MARS.Twitch/MARS.Twitch.Models/MARS.Twitch.Models.csproj \
        src/MARS.TTS/MARS.TTS.Infrastructure.Onnx/MARS.TTS.Infrastructure.Onnx.csproj; do
        dotnet restore "$project" --nologo
    done

    local line service project dll
    while IFS='|' read -r service project dll; do
        [[ -n "$service" ]] || continue
        mkdir -p "${publish_dir}/${service}"
        dotnet publish "$project" -c Release --no-restore \
            -o "${publish_dir}/${service}" --nologo
    done < <(service_specs)

    # TTS читает модели из /app/assets; publish их сам не копирует.
    if [[ -d src/MARS.TTS/assets ]]; then
        mkdir -p "${publish_dir}/tts/assets"
        cp -a src/MARS.TTS/assets/. "${publish_dir}/tts/assets/"
    fi
    printf 'build-dotnet\t%s\n' "$(( $(date +%s) - phase_started ))" \
        >> "${artifacts}/timings.tsv"

    if ! wait "$base_pid"; then
        cat "$base_log" >&2 || true
        echo "::error::Не собралась база с ffmpeg для media-storage/youtube." >&2
        exit 1
    fi
    if [[ -n "$client_ui_pid" ]] && ! wait "$client_ui_pid"; then
        cat "$client_ui_log" >&2 || true
        echo "::error::Не собрался образ client-ui." >&2
        exit 1
    fi

    while IFS='|' read -r service project dll; do
        [[ -n "$service" ]] || continue
        write_service_dockerfile "$service" "$dll"
    done < <(service_specs)

    # Тонкие образы — только COPY готового publish; 4 параллельных сборки
    # сокращают последовательные ~2 минуты, не перегружая 4-ядерный раннер.
    local services=()
    mapfile -t services < <(service_specs | cut -d'|' -f1)
    phase_started="$(date +%s)"
    printf '%s\n' "${services[@]}" | xargs -P 4 -I{} bash -c '
        set -e
        service="$1"
        publish_dir="$2"
        docker build -q -t "mars-e2e-${service}" \
            -f "${publish_dir}/${service}/Dockerfile" \
            "${publish_dir}/${service}"
    ' _ {} "$publish_dir"
    printf 'build-images\t%s\n' "$(( $(date +%s) - phase_started ))" \
        >> "${artifacts}/timings.tsv"

    if [[ -n "$pull_pid" ]] && ! wait "$pull_pid"; then
        cat "$pull_log" >&2 || true
        echo "::error::Не скачались образы инфраструктуры e2e." >&2
        exit 1
    fi
    if ! wait "$tests_pid"; then
        cat "$tests_log" >&2 || true
        echo "::error::Не собрался образ тестов." >&2
        exit 1
    fi
}

case "$mode" in
    stand) build_stand ;;
    tests) build_tests_image ;;
esac
