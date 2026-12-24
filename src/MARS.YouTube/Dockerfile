# syntax=docker/dockerfile:1
# yt-dlp с cookies YouTube решает EJS JS-челленджи через встроенный yt_dlp_ejs:
# без JS-рантайма он получает только images и проверка cookies падает. Официальный
# бинарь Deno кладётся в PATH из отдельной стадии и не меняет кэш .NET-стадий.
FROM denoland/deno:bin-2.9.10 AS deno
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
WORKDIR /app
EXPOSE 8080
# ffmpeg нужен yt-dlp для слияния и --recode-video; ca-certificates — для
# HTTPS к YouTube и GitHub. Образ по умолчанию работает под app ($APP_UID),
# пакеты же ставятся от root.
USER root
RUN --mount=type=cache,target=/var/cache/apt,sharing=locked \
    --mount=type=cache,target=/var/lib/apt,sharing=locked \
    apt-get update \
    && apt-get install -y --no-install-recommends ffmpeg ca-certificates
COPY --from=deno /deno /usr/local/bin/deno
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS sdk
WORKDIR /src
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
    NUGET_XMLDOC_MODE=skip \
    MSBUILDDISABLENODEREUSE=1

# Restore и сборка общих проектов одинаковы во всех .NET Dockerfile:
# BuildKit считает ключ кэша по инструкциям и контенту, поэтому один раз
# собранный слой restore/shared переиспользуется всеми образами сервисов.
# Меняется только код конкретного сервиса — его слой publish и пересобирается.
FROM sdk AS restore
COPY Directory.Packages.props Directory.Build.props Directory.Build.targets global.json nuget.config .constants docker/shared.csproj ./
COPY --parents src/*/*.csproj src/*/*/*.csproj ./
RUN --mount=type=cache,target=/root/.nuget/packages,id=mars-nuget-packages \
    --mount=type=cache,target=/root/.local/share/NuGet,id=mars-nuget-http \
    dotnet restore shared.csproj

FROM restore AS shared
ARG VERSION=0.0.0-dev
ARG SHA=
COPY --parents src/MARS.Shared/ src/MARS.Platform/ src/*/MARS.*.Models*/ src/MARS.WaifuGacha/MARS.WaifuGacha.Domain/ ./
# Directory.Build.targets подключает design-time файлы Twitch проектам с EF Design.
COPY --parents src/MARS.Twitch/MARS.Twitch.Infrastructure/Data/DesignTime/ ./
RUN --mount=type=cache,target=/root/.nuget/packages,id=mars-nuget-packages \
    --mount=type=cache,target=/root/.local/share/NuGet,id=mars-nuget-http \
    dotnet build shared.csproj -c Release --no-restore \
        -p:Version=$VERSION -p:SourceRevisionId=$SHA

FROM shared AS publish
ARG VERSION=0.0.0-dev
ARG SHA=
RUN --mount=type=cache,target=/root/.nuget/packages,id=mars-nuget-packages \
    --mount=type=cache,target=/root/.local/share/NuGet,id=mars-nuget-http \
    dotnet restore src/MARS.YouTube/MARS.YouTube.Host/MARS.YouTube.Host.csproj
COPY src/MARS.YouTube/ src/MARS.YouTube/
RUN --mount=type=cache,target=/root/.nuget/packages,id=mars-nuget-packages \
    --mount=type=cache,target=/root/.local/share/NuGet,id=mars-nuget-http \
    dotnet publish src/MARS.YouTube/MARS.YouTube.Host/MARS.YouTube.Host.csproj -c Release --no-restore -o /app/publish \
        -p:Version=$VERSION -p:SourceRevisionId=$SHA

FROM base AS final
ARG MARS_BUILD_INPUTS_HASH=
LABEL mars.build.inputs=$MARS_BUILD_INPUTS_HASH
WORKDIR /app
COPY --from=publish /app/publish .
# Named volume youtube_tool монтируется сюда. Каталог создаём в образе и
# отдаём app: Docker копирует владельца пустого тома из образа.
RUN mkdir -p /app/yt-dlp /app/dataprotection-keys /run/cookies \
    && chown -R $APP_UID:$APP_UID /app/yt-dlp /app/dataprotection-keys /run/cookies
COPY .constants .
# Прод не работает под root: aspnet-образ содержит пользователя app ($APP_UID).
USER $APP_UID

ENTRYPOINT ["dotnet", "MARS.YouTube.dll"]
