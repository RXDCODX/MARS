# Образ для навигационных тестов клиента (Playwright + .NET SDK из global.json).
#
# Отдельный образ, а не шаг в ClientApp.Dockerfile: тесты гоняются в CI на
# живом стенде, который поднимает сам раннер, и клиент к этому моменту уже
# собран внутри образа client-ui. Собирать его здесь второй раз незачем, а
# Playwright с браузерами — это сотни мегабайт, которые не должны попадать в
# боевое изображение.
#
# Версия образа обязана совпадать с Microsoft.Playwright в Directory.Packages.props:
# Playwright сверяет свою версию с версией браузера и падает при расхождении.
# Браузеры лежат в /ms-playwright, и переменная окружения говорит им, где
# искать, — иначе Playwright скачает их повторно.
FROM mcr.microsoft.com/playwright:v1.63.0-noble

ENV PLAYWRIGHT_BROWSERS_PATH=/ms-playwright \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    DOTNET_ROOT=/usr/share/dotnet

WORKDIR /src

# SDK ставится официальным скриптом по версии из global.json. Ubuntu-пакеты
# отстают от пиннинга (dotnet-sdk-10.0 при global.json с 11.0.100), и тогда
# `dotnet restore` падает с sdk-not-found. Пакеты ниже закрывают зависимости
# рантайма, которых нет в образе Playwright: ICU, OpenSSL, zlib.
COPY global.json ./
RUN apt-get update \
    && apt-get install --no-install-recommends -y \
        ca-certificates \
        curl \
        libgcc-s1 \
        libicu74 \
        libssl3 \
        libstdc++6 \
        zlib1g \
    && sdk_version="$(sed -n 's/.*"version"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' global.json | head -n1)" \
    && curl -fsSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh \
    && bash /tmp/dotnet-install.sh --version "$sdk_version" --install-dir /usr/share/dotnet \
    && ln -sf /usr/share/dotnet/dotnet /usr/bin/dotnet \
    && rm /tmp/dotnet-install.sh \
    && rm -rf /var/lib/apt/lists/*

# Слой восстановления переиспользуется, пока не меняются .csproj и
# Directory.Packages.props, поэтому исходники копируются после него.
#
# MARS.slnx нужен из-за global.json: без него SDK не видит настройку
# `"test": { "runner": "Microsoft.Testing.Platform" }` и прогон пошёл бы
# мимо xunit v3.
COPY MARS.slnx Directory.Packages.props Directory.Build.props Directory.Build.targets .constants ./
COPY tests/MARS.ClientUi.Tests/MARS.ClientUi.Tests.csproj tests/MARS.ClientUi.Tests/
# Ссылки сквозного теста наград на контракты и платформенный messaging (см. csproj):
# их исходники нужны восстановлению и сборке в образе.
COPY src/MARS.Shared/ src/MARS.Shared/
COPY src/MARS.Platform/ src/MARS.Platform/
COPY ["src/MARS.Alerts/MARS.Alerts.Models/", "src/MARS.Alerts/MARS.Alerts.Models"]
COPY ["src/MARS.AudioController/MARS.AudioController.Models/", "src/MARS.AudioController/MARS.AudioController.Models"]
COPY ["src/MARS.Commands/MARS.Commands.Models/", "src/MARS.Commands/MARS.Commands.Models"]
COPY ["src/MARS.Discord/MARS.Discord.Models/", "src/MARS.Discord/MARS.Discord.Models"]
COPY ["src/MARS.MediaStorage/MARS.MediaStorage.Models/", "src/MARS.MediaStorage/MARS.MediaStorage.Models"]
COPY ["src/MARS.Shikimori/MARS.Shikimori.Models/", "src/MARS.Shikimori/MARS.Shikimori.Models"]
COPY ["src/MARS.SoundRequest/MARS.SoundRequest.Models/", "src/MARS.SoundRequest/MARS.SoundRequest.Models"]
COPY ["src/MARS.TTS/MARS.TTS.Models/", "src/MARS.TTS/MARS.TTS.Models"]
COPY ["src/MARS.Telegram/MARS.Telegram.Models/", "src/MARS.Telegram/MARS.Telegram.Models"]
COPY ["src/MARS.Twitch/MARS.Twitch.Models/", "src/MARS.Twitch/MARS.Twitch.Models"]
COPY ["src/MARS.WaifuGacha/MARS.WaifuGacha.Models/", "src/MARS.WaifuGacha/MARS.WaifuGacha.Models"]
COPY ["src/MARS.Twitch/MARS.Twitch.Infrastructure/Data/DesignTime/", "src/MARS.Twitch/MARS.Twitch.Infrastructure/Data/DesignTime/"]
RUN dotnet restore tests/MARS.ClientUi.Tests/MARS.ClientUi.Tests.csproj

# Тесты и маршруты. routes.generated.json нужен и по пути в csproj (Link +
# CopyToOutputDirectory), и как входные данные: тесты читают его из
# каталога сборки, чтобы список маршрутов не расходился с SPA.
COPY tests/MARS.ClientUi.Tests/ tests/MARS.ClientUi.Tests/
COPY src/MARS.ClientUi/routes.generated.json src/MARS.ClientUi/routes.generated.json

RUN dotnet build tests/MARS.ClientUi.Tests/MARS.ClientUi.Tests.csproj \
    -c Release --no-restore

# Адрес стенда приходит переменной окружения, а порт внутри образа не
# подставляется: CI запускает контейнер с --network host.
ENTRYPOINT ["dotnet", "tests/MARS.ClientUi.Tests/bin/Release/net11.0-windows/MARS.ClientUi.Tests.dll"]