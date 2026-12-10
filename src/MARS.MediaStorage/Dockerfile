FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
WORKDIR /app
EXPOSE 8080 8081
# Git-операции выполняются через LibGit2Sharp и не требуют установленного git CLI.
# ffmpeg обязателен для FfprobeMediaInspector и MediaTranscoder: оба зовут
# ffprobe/ffmpeg как внешние процессы, и без пакета в образе оба падали бы с
# «процесс не найден». `|| true` здесь больше нет: молча собранный образ без
# ffmpeg ломает перекодирование всех мемов, и это выясняется только в бою.
USER root
RUN apt-get update && apt-get install -y --no-install-recommends ffmpeg


FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

ARG VERSION=0.0.0-dev
ARG SHA=

COPY ["src/MARS.MediaStorage/MARS.MediaStorage.Api.Rest/MARS.MediaStorage.Api.Rest.csproj", "MARS.MediaStorage/MARS.MediaStorage.Api.Rest/"]
COPY ["src/MARS.MediaStorage/MARS.MediaStorage.Application/MARS.MediaStorage.Application.csproj", "MARS.MediaStorage/MARS.MediaStorage.Application/"]
COPY ["src/MARS.MediaStorage/MARS.MediaStorage.Domain/MARS.MediaStorage.Domain.csproj", "MARS.MediaStorage/MARS.MediaStorage.Domain/"]
COPY ["src/MARS.MediaStorage/MARS.MediaStorage.Presentation.Storage/MARS.MediaStorage.Presentation.Storage.csproj", "MARS.MediaStorage/MARS.MediaStorage.Presentation.Storage/"]
COPY ["src/MARS.MediaStorage/MARS.MediaStorage.Host/MARS.MediaStorage.Host.csproj", "MARS.MediaStorage/MARS.MediaStorage.Host/"]
COPY ["src/MARS.MediaStorage/MARS.MediaStorage.Infrastructure.Git/MARS.MediaStorage.Infrastructure.Git.csproj", "MARS.MediaStorage/MARS.MediaStorage.Infrastructure.Git/"]
COPY ["src/MARS.MediaStorage/MARS.MediaStorage.Infrastructure.Media/MARS.MediaStorage.Infrastructure.Media.csproj", "MARS.MediaStorage/MARS.MediaStorage.Infrastructure.Media/"]
COPY ["src/MARS.MediaStorage/MARS.MediaStorage.Infrastructure.Postgres/MARS.MediaStorage.Infrastructure.Postgres.csproj", "MARS.MediaStorage/MARS.MediaStorage.Infrastructure.Postgres/"]
COPY ["src/MARS.MediaStorage/MARS.MediaStorage.Infrastructure.Telegram/MARS.MediaStorage.Infrastructure.Telegram.csproj", "MARS.MediaStorage/MARS.MediaStorage.Infrastructure.Telegram/"]
COPY ["Directory.Packages.props", "./"]
COPY ["Directory.Build.props", "./"]
COPY ["Directory.Build.targets", "./"]
COPY ["src/MARS.Shared/MARS.Shared.Kernel/MARS.Shared.Kernel.csproj", "MARS.Shared/MARS.Shared.Kernel/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts/MARS.Shared.Contracts.csproj", "MARS.Shared/MARS.Shared.Contracts/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.RabbitMq/MARS.Platform.Infrastructure.RabbitMq.csproj", "MARS.Platform/MARS.Platform.Infrastructure.RabbitMq/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Postgres/MARS.Platform.Infrastructure.Postgres.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Postgres/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Observability.Logging/MARS.Platform.Infrastructure.Observability.Logging.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Observability.Logging/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Observability.Telemetry/MARS.Platform.Infrastructure.Observability.Telemetry.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Observability.Telemetry/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Web.AspNetCore/MARS.Platform.Infrastructure.Web.AspNetCore.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Web.AspNetCore/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Development/MARS.Platform.Infrastructure.Development.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Development/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Hosting/MARS.Platform.Infrastructure.Hosting.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Hosting/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Grpc/MARS.Platform.Infrastructure.Grpc.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Grpc/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Http/MARS.Platform.Infrastructure.Http.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Http/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.YouTube/MARS.Platform.Infrastructure.YouTube.csproj", "MARS.Platform/MARS.Platform.Infrastructure.YouTube/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.SoundCloud/MARS.Platform.Infrastructure.SoundCloud.csproj", "MARS.Platform/MARS.Platform.Infrastructure.SoundCloud/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Models.Overlay/MARS.Alerts.Models.Overlay.csproj", "MARS.Alerts/MARS.Alerts.Models.Overlay/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.Alerts/MARS.Shared.Contracts.Alerts.csproj", "MARS.Shared/MARS.Shared.Contracts.Alerts/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.Scoreboard/MARS.Shared.Contracts.Scoreboard.csproj", "MARS.Shared/MARS.Shared.Contracts.Scoreboard/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.SoundRequest/MARS.Shared.Contracts.SoundRequest.csproj", "MARS.Shared/MARS.Shared.Contracts.SoundRequest/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.Twitch.Rest/MARS.Shared.Contracts.Twitch.Rest.csproj", "MARS.Shared/MARS.Shared.Contracts.Twitch.Rest/"]
COPY ["src/MARS.WaifuGacha/MARS.WaifuGacha.Models/MARS.WaifuGacha.Models.csproj", "MARS.WaifuGacha/MARS.WaifuGacha.Models/"]
COPY ["src/MARS.WaifuGacha/MARS.WaifuGacha.Domain/MARS.WaifuGacha.Domain.csproj", "MARS.WaifuGacha/MARS.WaifuGacha.Domain/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Models/MARS.Alerts.Models.csproj", "MARS.Alerts/MARS.Alerts.Models/"]
COPY ["src/MARS.AudioController/MARS.AudioController.Models/MARS.AudioController.Models.csproj", "MARS.AudioController/MARS.AudioController.Models/"]
COPY ["src/MARS.Commands/MARS.Commands.Models/MARS.Commands.Models.csproj", "MARS.Commands/MARS.Commands.Models/"]
COPY ["src/MARS.Discord/MARS.Discord.Models/MARS.Discord.Models.csproj", "MARS.Discord/MARS.Discord.Models/"]
COPY ["src/MARS.MediaStorage/MARS.MediaStorage.Models/MARS.MediaStorage.Models.csproj", "MARS.MediaStorage/MARS.MediaStorage.Models/"]
COPY ["src/MARS.Shikimori/MARS.Shikimori.Models/MARS.Shikimori.Models.csproj", "MARS.Shikimori/MARS.Shikimori.Models/"]
COPY ["src/MARS.SoundRequest/MARS.SoundRequest.Models/MARS.SoundRequest.Models.csproj", "MARS.SoundRequest/MARS.SoundRequest.Models/"]
COPY ["src/MARS.TTS/MARS.TTS.Models/MARS.TTS.Models.csproj", "MARS.TTS/MARS.TTS.Models/"]
COPY ["src/MARS.Telegram/MARS.Telegram.Models/MARS.Telegram.Models.csproj", "MARS.Telegram/MARS.Telegram.Models/"]
COPY ["src/MARS.Twitch/MARS.Twitch.Models/MARS.Twitch.Models.csproj", "MARS.Twitch/MARS.Twitch.Models/"]
COPY ["src/MARS.WaifuGacha/MARS.WaifuGacha.Models/MARS.WaifuGacha.Models.csproj", "MARS.WaifuGacha/MARS.WaifuGacha.Models/"]
RUN dotnet restore "MARS.MediaStorage/MARS.MediaStorage.Host/MARS.MediaStorage.Host.csproj"

COPY ["src/MARS.MediaStorage/", "MARS.MediaStorage/"]
COPY ["src/MARS.Shared/MARS.Shared.Kernel/", "MARS.Shared/MARS.Shared.Kernel/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts/", "MARS.Shared/MARS.Shared.Contracts/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.RabbitMq/", "MARS.Platform/MARS.Platform.Infrastructure.RabbitMq/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Postgres/", "MARS.Platform/MARS.Platform.Infrastructure.Postgres/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Observability.Logging/", "MARS.Platform/MARS.Platform.Infrastructure.Observability.Logging/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Observability.Telemetry/", "MARS.Platform/MARS.Platform.Infrastructure.Observability.Telemetry/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Web.AspNetCore/", "MARS.Platform/MARS.Platform.Infrastructure.Web.AspNetCore/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Development/", "MARS.Platform/MARS.Platform.Infrastructure.Development/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Hosting/", "MARS.Platform/MARS.Platform.Infrastructure.Hosting/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Grpc/", "MARS.Platform/MARS.Platform.Infrastructure.Grpc/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Http/", "MARS.Platform/MARS.Platform.Infrastructure.Http/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.YouTube/", "MARS.Platform/MARS.Platform.Infrastructure.YouTube/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.SoundCloud/", "MARS.Platform/MARS.Platform.Infrastructure.SoundCloud/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Models.Overlay/", "MARS.Alerts/MARS.Alerts.Models.Overlay/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.Alerts/", "MARS.Shared/MARS.Shared.Contracts.Alerts/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.Scoreboard/", "MARS.Shared/MARS.Shared.Contracts.Scoreboard/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.SoundRequest/", "MARS.Shared/MARS.Shared.Contracts.SoundRequest/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.Twitch.Rest/", "MARS.Shared/MARS.Shared.Contracts.Twitch.Rest/"]
COPY ["src/MARS.WaifuGacha/MARS.WaifuGacha.Domain/", "MARS.WaifuGacha/MARS.WaifuGacha.Domain/"]
COPY ["src/MARS.WaifuGacha/MARS.WaifuGacha.Models/", "MARS.WaifuGacha/MARS.WaifuGacha.Models/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Models/", "MARS.Alerts/MARS.Alerts.Models/"]
COPY ["src/MARS.AudioController/MARS.AudioController.Models/", "MARS.AudioController/MARS.AudioController.Models/"]
COPY ["src/MARS.Commands/MARS.Commands.Models/", "MARS.Commands/MARS.Commands.Models/"]
COPY ["src/MARS.Discord/MARS.Discord.Models/", "MARS.Discord/MARS.Discord.Models/"]
COPY ["src/MARS.MediaStorage/MARS.MediaStorage.Models/", "MARS.MediaStorage/MARS.MediaStorage.Models/"]
COPY ["src/MARS.Shikimori/MARS.Shikimori.Models/", "MARS.Shikimori/MARS.Shikimori.Models/"]
COPY ["src/MARS.SoundRequest/MARS.SoundRequest.Models/", "MARS.SoundRequest/MARS.SoundRequest.Models/"]
COPY ["src/MARS.TTS/MARS.TTS.Models/", "MARS.TTS/MARS.TTS.Models/"]
COPY ["src/MARS.Telegram/MARS.Telegram.Models/", "MARS.Telegram/MARS.Telegram.Models/"]
COPY ["src/MARS.Twitch/MARS.Twitch.Models/", "MARS.Twitch/MARS.Twitch.Models/"]
COPY ["src/MARS.Twitch/MARS.Twitch.Infrastructure/Data/DesignTime/", "src/MARS.Twitch/MARS.Twitch.Infrastructure/Data/DesignTime/"]
WORKDIR "/src/MARS.MediaStorage"
RUN dotnet build "MARS.MediaStorage.Host/MARS.MediaStorage.Host.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "MARS.MediaStorage.Host/MARS.MediaStorage.Host.csproj" -c Release -o /app/publish -p:Version=$VERSION -p:SourceRevisionId=$SHA

# Dev-образ на SDK 11: нужен SDK для сборки bind-mounted исходников и curl для healthcheck; prod-стейджи тоже на .NET 11.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS dev
# Dev-образ для docker-compose.dev.yml: нужен SDK для сборки и запуска bind-mounted исходников и curl для healthcheck.
# Git-операции выполняются через LibGit2Sharp, системный git CLI не требуется.
# ffmpeg ставится отдельно: стадия dev не наследует base, поэтому установка в
# base до неё не доезжает, и локальное перекодирование падало бы на всех файлах.
USER root
RUN apt-get update && apt-get install -y --no-install-recommends ffmpeg

WORKDIR /src

ARG VERSION=0.0.0-dev
ARG SHA=
# Razor Pages and Razor Class Library static assets are served from the mounted source tree in dev.
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
EXPOSE 8080 8081
ENTRYPOINT ["dotnet", "MARS.MediaStorage.dll"]