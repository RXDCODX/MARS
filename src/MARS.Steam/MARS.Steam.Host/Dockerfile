# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
WORKDIR /app
EXPOSE 8080 8081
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
    dotnet restore src/MARS.Steam/MARS.Steam.Host/MARS.Steam.Host.csproj
COPY src/MARS.Steam/ src/MARS.Steam/
RUN --mount=type=cache,target=/root/.nuget/packages,id=mars-nuget-packages \
    --mount=type=cache,target=/root/.local/share/NuGet,id=mars-nuget-http \
    dotnet publish src/MARS.Steam/MARS.Steam.Host/MARS.Steam.Host.csproj -c Release --no-restore -o /app/publish \
        -p:Version=$VERSION -p:SourceRevisionId=$SHA

FROM base AS final
ARG MARS_BUILD_INPUTS_HASH=
LABEL mars.build.inputs=$MARS_BUILD_INPUTS_HASH
WORKDIR /app
# Каталог под ключи Data Protection создаётся с владельцем app: новый именованный
# volume наследует его права, иначе key ring не пишется под USER $APP_UID.
RUN mkdir -p /app/dataprotection-keys && chown "$APP_UID" /app/dataprotection-keys
COPY --from=publish /app/publish .
COPY .constants .
# Прод не работает под root: aspnet-образ содержит пользователя app ($APP_UID).
USER $APP_UID

ENTRYPOINT ["dotnet", "MARS.Steam.Host.dll"]
