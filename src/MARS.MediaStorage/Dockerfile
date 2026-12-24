# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
WORKDIR /app
EXPOSE 8080 8081
# Git-операции выполняются через LibGit2Sharp и не требуют установленного git CLI.
# ffmpeg обязателен для FfprobeMediaInspector и MediaTranscoder: оба зовут
# ffprobe/ffmpeg как внешние процессы, и без пакета в образе оба падали бы с
# «процесс не найден». `|| true` здесь больше нет: молча собранный образ без
# ffmpeg ломает перекодирование всех мемов, и это выясняется только в бою.
USER root
RUN --mount=type=cache,target=/var/cache/apt,sharing=locked \
    --mount=type=cache,target=/var/lib/apt,sharing=locked \
    apt-get update && apt-get install -y --no-install-recommends ffmpeg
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
    dotnet restore src/MARS.MediaStorage/MARS.MediaStorage.Host/MARS.MediaStorage.Host.csproj
COPY src/MARS.MediaStorage/ src/MARS.MediaStorage/
RUN --mount=type=cache,target=/root/.nuget/packages,id=mars-nuget-packages \
    --mount=type=cache,target=/root/.local/share/NuGet,id=mars-nuget-http \
    dotnet publish src/MARS.MediaStorage/MARS.MediaStorage.Host/MARS.MediaStorage.Host.csproj -c Release --no-restore -o /app/publish \
        -p:Version=$VERSION -p:SourceRevisionId=$SHA

FROM base AS final
ARG MARS_BUILD_INPUTS_HASH=
LABEL mars.build.inputs=$MARS_BUILD_INPUTS_HASH
WORKDIR /app
COPY --from=publish /app/publish .
EXPOSE 8080 8081
# Каталоги ключей Data Protection монтируются томом; их владельца
# задаём в образе, иначе процесс под app не сможет писать ключи.
RUN mkdir -p /app/dataprotection-keys \
    && chown -R $APP_UID:$APP_UID /app/dataprotection-keys
COPY .constants .
# Прод не работает под root: aspnet-образ содержит пользователя app ($APP_UID).
USER $APP_UID

ENTRYPOINT ["dotnet", "MARS.MediaStorage.dll"]
