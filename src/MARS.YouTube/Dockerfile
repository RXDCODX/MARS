FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
WORKDIR /app
EXPOSE 8080
# ffmpeg нужен yt-dlp для слияния и --recode-video; ca-certificates — для
# HTTPS к YouTube и GitHub. Образ по умолчанию работает под app ($APP_UID),
# пакеты же ставятся от root.
USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends ffmpeg ca-certificates \
    && rm -rf /var/lib/apt/lists/*

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

ARG VERSION=0.0.0-dev
ARG SHA=

COPY ["src/MARS.YouTube/MARS.YouTube.Api.Rest/MARS.YouTube.Api.Rest.csproj", "MARS.YouTube/MARS.YouTube.Api.Rest/"]
COPY ["src/MARS.YouTube/MARS.YouTube.Application/MARS.YouTube.Application.csproj", "MARS.YouTube/MARS.YouTube.Application/"]
COPY ["src/MARS.YouTube/MARS.YouTube.Infrastructure.YtDlp/MARS.YouTube.Infrastructure.YtDlp.csproj", "MARS.YouTube/MARS.YouTube.Infrastructure.YtDlp/"]
COPY ["src/MARS.YouTube/MARS.YouTube.Infrastructure.Postgres/MARS.YouTube.Infrastructure.Postgres.csproj", "MARS.YouTube/MARS.YouTube.Infrastructure.Postgres/"]
COPY ["src/MARS.YouTube/MARS.YouTube.Host/MARS.YouTube.Host.csproj", "MARS.YouTube/MARS.YouTube.Host/"]
COPY ["Directory.Packages.props", "./"]
COPY ["Directory.Build.props", "./"]
COPY ["Directory.Build.targets", "./"]
COPY ["src/MARS.Shared/MARS.Shared.Kernel/MARS.Shared.Kernel.csproj", "MARS.Shared/MARS.Shared.Kernel/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts/MARS.Shared.Contracts.csproj", "MARS.Shared/MARS.Shared.Contracts/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.YouTube.Rest/MARS.Shared.Contracts.YouTube.Rest.csproj", "MARS.Shared/MARS.Shared.Contracts.YouTube.Rest/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Hosting/MARS.Platform.Infrastructure.Hosting.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Hosting/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Observability.Logging/MARS.Platform.Infrastructure.Observability.Logging.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Observability.Logging/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Observability.Telemetry/MARS.Platform.Infrastructure.Observability.Telemetry.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Observability.Telemetry/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Web.AspNetCore/MARS.Platform.Infrastructure.Web.AspNetCore.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Web.AspNetCore/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Development/MARS.Platform.Infrastructure.Development.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Development/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.RabbitMq/MARS.Platform.Infrastructure.RabbitMq.csproj", "MARS.Platform/MARS.Platform.Infrastructure.RabbitMq/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Postgres/MARS.Platform.Infrastructure.Postgres.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Postgres/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Grpc/MARS.Platform.Infrastructure.Grpc.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Grpc/"]
COPY ["src/MARS.Twitch/MARS.Twitch.Models/MARS.Twitch.Models.csproj", "MARS.Twitch/MARS.Twitch.Models/"]
COPY ["src/MARS.WaifuGacha/MARS.WaifuGacha.Models/MARS.WaifuGacha.Models.csproj", "MARS.WaifuGacha/MARS.WaifuGacha.Models/"]
COPY ["src/MARS.WaifuGacha/MARS.WaifuGacha.Domain/MARS.WaifuGacha.Domain.csproj", "MARS.WaifuGacha/MARS.WaifuGacha.Domain/"]
COPY ["src/MARS.MediaStorage/MARS.MediaStorage.Models/MARS.MediaStorage.Models.csproj", "MARS.MediaStorage/MARS.MediaStorage.Models/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Models/MARS.Alerts.Models.csproj", "MARS.Alerts/MARS.Alerts.Models/"]
COPY ["src/MARS.Commands/MARS.Commands.Models/MARS.Commands.Models.csproj", "MARS.Commands/MARS.Commands.Models/"]
COPY ["src/MARS.Discord/MARS.Discord.Models/MARS.Discord.Models.csproj", "MARS.Discord/MARS.Discord.Models/"]
COPY ["src/MARS.Shikimori/MARS.Shikimori.Models/MARS.Shikimori.Models.csproj", "MARS.Shikimori/MARS.Shikimori.Models/"]
COPY ["src/MARS.Shared/MARS.Shared.Constants/MARS.Shared.Constants.csproj", "MARS.Shared/MARS.Shared.Constants/"]
RUN dotnet restore "MARS.YouTube/MARS.YouTube.Host/MARS.YouTube.Host.csproj"

COPY ["src/MARS.YouTube/", "MARS.YouTube/"]
COPY ["src/MARS.Shared/MARS.Shared.Kernel/", "MARS.Shared/MARS.Shared.Kernel/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts/", "MARS.Shared/MARS.Shared.Contracts/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.YouTube.Rest/", "MARS.Shared/MARS.Shared.Contracts.YouTube.Rest/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Hosting/", "MARS.Platform/MARS.Platform.Infrastructure.Hosting/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Observability.Logging/", "MARS.Platform/MARS.Platform.Infrastructure.Observability.Logging/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Observability.Telemetry/", "MARS.Platform/MARS.Platform.Infrastructure.Observability.Telemetry/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Web.AspNetCore/", "MARS.Platform/MARS.Platform.Infrastructure.Web.AspNetCore/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Development/", "MARS.Platform/MARS.Platform.Infrastructure.Development/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.RabbitMq/", "MARS.Platform/MARS.Platform.Infrastructure.RabbitMq/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Postgres/", "MARS.Platform/MARS.Platform.Infrastructure.Postgres/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Grpc/", "MARS.Platform/MARS.Platform.Infrastructure.Grpc/"]
COPY ["src/MARS.Twitch/MARS.Twitch.Models/", "MARS.Twitch/MARS.Twitch.Models/"]
COPY ["src/MARS.WaifuGacha/MARS.WaifuGacha.Models/", "MARS.WaifuGacha/MARS.WaifuGacha.Models/"]
COPY ["src/MARS.WaifuGacha/MARS.WaifuGacha.Domain/", "MARS.WaifuGacha/MARS.WaifuGacha.Domain/"]
COPY ["src/MARS.MediaStorage/MARS.MediaStorage.Models/", "MARS.MediaStorage/MARS.MediaStorage.Models/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Models/", "MARS.Alerts/MARS.Alerts.Models/"]
COPY ["src/MARS.Commands/MARS.Commands.Models/", "MARS.Commands/MARS.Commands.Models/"]
COPY ["src/MARS.Discord/MARS.Discord.Models/", "MARS.Discord/MARS.Discord.Models/"]
COPY ["src/MARS.Shikimori/MARS.Shikimori.Models/", "MARS.Shikimori/MARS.Shikimori.Models/"]
# Directory.Build.targets подключает генератор file-scoped миграций из этого
# каталога в каждый проект с EF Core Design, поэтому файлы нужны и здесь.
COPY ["src/MARS.Twitch/MARS.Twitch.Infrastructure/Data/DesignTime/", "src/MARS.Twitch/MARS.Twitch.Infrastructure/Data/DesignTime/"]
COPY ["src/MARS.Shared/MARS.Shared.Constants/", "MARS.Shared/MARS.Shared.Constants/"]
WORKDIR "/src/MARS.YouTube"
RUN dotnet build "MARS.YouTube.Host/MARS.YouTube.Host.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "MARS.YouTube.Host/MARS.YouTube.Host.csproj" -c Release -o /app/publish -p:Version=$VERSION -p:SourceRevisionId=$SHA

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
# Named volume youtube_tool монтируется сюда. Каталог создаём в образе и
# отдаём app: Docker копирует владельца пустого тома из образа.
RUN mkdir -p /app/yt-dlp /app/dataprotection-keys /run/cookies \
    && chown -R $APP_UID:$APP_UID /app/yt-dlp /app/dataprotection-keys /run/cookies
# Прод не работает под root: aspnet-образ содержит пользователя app ($APP_UID).
USER $APP_UID

ENTRYPOINT ["dotnet", "MARS.YouTube.dll"]
