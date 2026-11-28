FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080 8081
# curl обязателен для healthcheck'ов docker-compose: в базовом образе mcr.microsoft.com/dotnet/aspnet
# его нет, поэтому curl -f http://localhost:8080/health завершается кодом 127
# и каждый сервис уходит в unhealthy.
USER root
RUN apt-get update && \
    apt-get install -y --no-install-recommends curl && \
    rm -rf /var/lib/apt/lists/*

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/MARS.Alerts/MARS.Alerts.Api/MARS.Alerts.Api.csproj", "MARS.Alerts/MARS.Alerts.Api/"]
COPY ["src/MARS.Modules.Alerts/MARS.Modules.Alerts.Application.Adhd/MARS.Modules.Alerts.Application.Adhd.csproj", "MARS.Modules.Alerts/MARS.Modules.Alerts.Application.Adhd/"]
COPY ["src/MARS.Modules.Alerts/MARS.Modules.Alerts.Infrastructure.Postgres/MARS.Modules.Alerts.Infrastructure.Postgres.csproj", "MARS.Modules.Alerts/MARS.Modules.Alerts.Infrastructure.Postgres/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Application/MARS.Alerts.Application.csproj", "MARS.Alerts/MARS.Alerts.Application/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Application.TwitchRewards/MARS.Alerts.Application.TwitchRewards.csproj", "MARS.Alerts/MARS.Alerts.Application.TwitchRewards/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Application.TwitchMessages/MARS.Alerts.Application.TwitchMessages.csproj", "MARS.Alerts/MARS.Alerts.Application.TwitchMessages/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Infrastructure/MARS.Alerts.Infrastructure.csproj", "MARS.Alerts/MARS.Alerts.Infrastructure/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Presentation.Overlay/MARS.Alerts.Presentation.Overlay.csproj", "MARS.Alerts/MARS.Alerts.Presentation.Overlay/"]
COPY ["Directory.Packages.props", "./"]
COPY ["Directory.Build.props", "./"]
COPY ["src/MARS.Shared/MARS.Shared.Kernel/MARS.Shared.Kernel.csproj", "MARS.Shared/MARS.Shared.Kernel/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts/MARS.Shared.Contracts.csproj", "MARS.Shared/MARS.Shared.Contracts/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.RabbitMq/MARS.Platform.Infrastructure.RabbitMq.csproj", "MARS.Platform/MARS.Platform.Infrastructure.RabbitMq/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Postgres/MARS.Platform.Infrastructure.Postgres.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Postgres/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Events/MARS.Platform.Infrastructure.Events.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Events/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Observability.Logging/MARS.Platform.Infrastructure.Observability.Logging.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Observability.Logging/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Observability.Telemetry/MARS.Platform.Infrastructure.Observability.Telemetry.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Observability.Telemetry/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Web.AspNetCore/MARS.Platform.Infrastructure.Web.AspNetCore.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Web.AspNetCore/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Development/MARS.Platform.Infrastructure.Development.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Development/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Hosting/MARS.Platform.Infrastructure.Hosting.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Hosting/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Grpc/MARS.Platform.Infrastructure.Grpc.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Grpc/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Http/MARS.Platform.Infrastructure.Http.csproj", "MARS.Platform/MARS.Platform.Infrastructure.Http/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Models.Overlay/MARS.Alerts.Models.Overlay.csproj", "MARS.Alerts/MARS.Alerts.Models.Overlay/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.Alerts/MARS.Shared.Contracts.Alerts.csproj", "MARS.Shared/MARS.Shared.Contracts.Alerts/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.Scoreboard/MARS.Shared.Contracts.Scoreboard.csproj", "MARS.Shared/MARS.Shared.Contracts.Scoreboard/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.SoundRequest/MARS.Shared.Contracts.SoundRequest.csproj", "MARS.Shared/MARS.Shared.Contracts.SoundRequest/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.Twitch.Rest/MARS.Shared.Contracts.Twitch.Rest.csproj", "MARS.Shared/MARS.Shared.Contracts.Twitch.Rest/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.WaifuGacha.Rest/MARS.Shared.Contracts.WaifuGacha.Rest.csproj", "MARS.Shared/MARS.Shared.Contracts.WaifuGacha.Rest/"]
COPY ["src/MARS.WaifuGacha/MARS.WaifuGacha.Domain/MARS.WaifuGacha.Domain.csproj", "MARS.WaifuGacha/MARS.WaifuGacha.Domain/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.YouTube/MARS.Platform.Infrastructure.YouTube.csproj", "MARS.Platform/MARS.Platform.Infrastructure.YouTube/"]
COPY ["src/MARS.Twitch/MARS.Twitch.Application/MARS.Twitch.Application.csproj", "MARS.Twitch/MARS.Twitch.Application/"]
COPY ["src/MARS.Twitch/MARS.Twitch.Domain/MARS.Twitch.Domain.csproj", "MARS.Twitch/MARS.Twitch.Domain/"]
COPY ["src/MARS.Twitch/MARS.Twitch.Infrastructure/MARS.Twitch.Infrastructure.csproj", "MARS.Twitch/MARS.Twitch.Infrastructure/"]
COPY ["nuget.config", "./"]
RUN dotnet restore "MARS.Alerts/MARS.Alerts.Api/MARS.Alerts.Api.csproj"

COPY ["src/MARS.Alerts/MARS.Alerts.Api/", "MARS.Alerts/MARS.Alerts.Api/"]
COPY ["src/MARS.Modules.Alerts/MARS.Modules.Alerts.Application.Adhd/", "MARS.Modules.Alerts/MARS.Modules.Alerts.Application.Adhd/"]
COPY ["src/MARS.Modules.Alerts/MARS.Modules.Alerts.Infrastructure.Postgres/", "MARS.Modules.Alerts/MARS.Modules.Alerts.Infrastructure.Postgres/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Application/", "MARS.Alerts/MARS.Alerts.Application/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Application.TwitchRewards/", "MARS.Alerts/MARS.Alerts.Application.TwitchRewards/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Application.TwitchMessages/", "MARS.Alerts/MARS.Alerts.Application.TwitchMessages/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Infrastructure/", "MARS.Alerts/MARS.Alerts.Infrastructure/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Presentation.Overlay/", "MARS.Alerts/MARS.Alerts.Presentation.Overlay/"]
COPY ["src/MARS.Shared/MARS.Shared.Kernel/", "MARS.Shared/MARS.Shared.Kernel/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts/", "MARS.Shared/MARS.Shared.Contracts/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.RabbitMq/", "MARS.Platform/MARS.Platform.Infrastructure.RabbitMq/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Postgres/", "MARS.Platform/MARS.Platform.Infrastructure.Postgres/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Events/", "MARS.Platform/MARS.Platform.Infrastructure.Events/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Observability.Logging/", "MARS.Platform/MARS.Platform.Infrastructure.Observability.Logging/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Observability.Telemetry/", "MARS.Platform/MARS.Platform.Infrastructure.Observability.Telemetry/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Web.AspNetCore/", "MARS.Platform/MARS.Platform.Infrastructure.Web.AspNetCore/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Development/", "MARS.Platform/MARS.Platform.Infrastructure.Development/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Hosting/", "MARS.Platform/MARS.Platform.Infrastructure.Hosting/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Grpc/", "MARS.Platform/MARS.Platform.Infrastructure.Grpc/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.Http/", "MARS.Platform/MARS.Platform.Infrastructure.Http/"]
COPY ["src/MARS.Alerts/MARS.Alerts.Models.Overlay/", "MARS.Alerts/MARS.Alerts.Models.Overlay/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.Alerts/", "MARS.Shared/MARS.Shared.Contracts.Alerts/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.Scoreboard/", "MARS.Shared/MARS.Shared.Contracts.Scoreboard/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.SoundRequest/", "MARS.Shared/MARS.Shared.Contracts.SoundRequest/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.Twitch.Rest/", "MARS.Shared/MARS.Shared.Contracts.Twitch.Rest/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.WaifuGacha.Rest/", "MARS.Shared/MARS.Shared.Contracts.WaifuGacha.Rest/"]
COPY ["src/MARS.WaifuGacha/MARS.WaifuGacha.Domain/", "MARS.WaifuGacha/MARS.WaifuGacha.Domain/"]
COPY ["src/MARS.Platform/MARS.Platform.Infrastructure.YouTube/", "MARS.Platform/MARS.Platform.Infrastructure.YouTube/"]
COPY ["src/MARS.Twitch/MARS.Twitch.Application/", "MARS.Twitch/MARS.Twitch.Application/"]
COPY ["src/MARS.Twitch/MARS.Twitch.Domain/", "MARS.Twitch/MARS.Twitch.Domain/"]
COPY ["src/MARS.Twitch/MARS.Twitch.Infrastructure/", "MARS.Twitch/MARS.Twitch.Infrastructure/"]
WORKDIR "/src/MARS.Alerts/MARS.Alerts.Api"
RUN dotnet build -c Release -o /app/build

FROM build AS publish
RUN dotnet publish -c Release -o /app/publish

# SDK 11: фикс dotnet watch (dotnet/sdk#54309), отсутствующий в 10.0.4xx; prod-стейджи остаются на LTS 10.0.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS dev
# Dev-образ для docker-compose.override.yml: нужен SDK для dotnet watch и curl для healthcheck.
USER root
RUN apt-get update && \
    apt-get install -y --no-install-recommends curl && \
    rm -rf /var/lib/apt/lists/*
WORKDIR /src

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "MARS.Alerts.Api.dll"]
