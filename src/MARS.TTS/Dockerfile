FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
WORKDIR /app
EXPOSE 8080 8081

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

ARG VERSION=0.0.0-dev
ARG SHA=

COPY ["src/MARS.TTS/MARS.TTS.Application/MARS.TTS.Application.csproj", "MARS.TTS/MARS.TTS.Application/"]
COPY ["src/MARS.TTS/MARS.TTS.Infrastructure/MARS.TTS.Infrastructure.csproj", "MARS.TTS/MARS.TTS.Infrastructure/"]
COPY ["src/MARS.TTS/MARS.TTS.Api.Grpc/MARS.TTS.Api.Grpc.csproj", "MARS.TTS/MARS.TTS.Api.Grpc/"]
COPY ["src/MARS.TTS/MARS.TTS.Api.Hub/MARS.TTS.Api.Hub.csproj", "MARS.TTS/MARS.TTS.Api.Hub/"]
COPY ["src/MARS.TTS/MARS.TTS.Infrastructure.Onnx/MARS.TTS.Infrastructure.Onnx.csproj", "MARS.TTS/MARS.TTS.Infrastructure.Onnx/"]
COPY ["src/MARS.TTS/MARS.TTS.Host/MARS.TTS.Host.csproj", "MARS.TTS/MARS.TTS.Host/"]
COPY ["Directory.Packages.props", "./"]
COPY ["Directory.Build.props", "./"]
COPY ["Directory.Build.targets", "./"]
COPY ["src/MARS.Shared/MARS.Shared.Kernel/MARS.Shared.Kernel.csproj", "MARS.Shared/MARS.Shared.Kernel/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts/MARS.Shared.Contracts.csproj", "MARS.Shared/MARS.Shared.Contracts/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.TTS/MARS.Shared.Contracts.TTS.csproj", "MARS.Shared/MARS.Shared.Contracts.TTS/"]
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
COPY ["src/MARS.Shared/MARS.Shared.Constants/MARS.Shared.Constants.csproj", "MARS.Shared/MARS.Shared.Constants/"]
RUN dotnet restore "MARS.TTS/MARS.TTS.Host/MARS.TTS.Host.csproj"

COPY ["src/MARS.TTS/", "MARS.TTS/"]
COPY ["src/MARS.Shared/MARS.Shared.Kernel/", "MARS.Shared/MARS.Shared.Kernel/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts/", "MARS.Shared/MARS.Shared.Contracts/"]
COPY ["src/MARS.Shared/MARS.Shared.Contracts.TTS/", "MARS.Shared/MARS.Shared.Contracts.TTS/"]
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
COPY ["src/MARS.Shared/MARS.Shared.Constants/", "MARS.Shared/MARS.Shared.Constants/"]
WORKDIR "/src/MARS.TTS"
RUN dotnet build "MARS.TTS.Host/MARS.TTS.Host.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "MARS.TTS.Host/MARS.TTS.Host.csproj" -c Release -o /app/publish -p:Version=$VERSION -p:SourceRevisionId=$SHA

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
COPY ["src/MARS.TTS/assets/", "assets/"]
# Прод не работает под root: aspnet-образ содержит пользователя app ($APP_UID).
USER $APP_UID

ENTRYPOINT ["dotnet", "MARS.TTS.Host.dll"]
