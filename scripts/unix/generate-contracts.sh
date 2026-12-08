#!/usr/bin/env bash
#
# Генерация офлайн-снимков контрактов MARS.Alerts (OpenAPI REST + SignalR hubs)
# для фронтенда MARS.ClientUi.
#
# Примеры:
#   ./scripts/unix/generate-contracts.sh
#   ./scripts/unix/generate-contracts.sh --output /tmp/contracts
#
# Опции:
#   --output КАТАЛОГ   каталог для снимков (по умолчанию src/MARS.ClientUi/api)
#   --help             эта справка

set -euo pipefail

MARS_SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=common.sh
. "$MARS_SCRIPT_DIR/common.sh"

output=""
output_set="no"
while [ $# -gt 0 ]; do
    case "$1" in
        --output)
            output="$2"
            output_set="yes"
            shift 2
            ;;
        --help)
            sed -n '1,40p' "$0"
            exit 0
            ;;
        *)
            echo "Неизвестный аргумент: $1" >&2
            exit 2
            ;;
    esac
done

mars_root="$(mars_root_or_die "$MARS_SCRIPT_DIR")"

# Каталог спрашивается только когда не задан явно: скрипт зовут из CI, из
# конвейера и из IDE, и диалог ждал бы там нажатия клавиши вечно.
if [ "$output_set" = "no" ] && mars_is_interactive; then
    output="$(mars_read_text "Каталог для снимков (Enter — src/MARS.ClientUi/api)" "" "")"
fi

if [ -z "$output" ]; then
    output="$mars_root/src/MARS.ClientUi/api"
fi

specs_project="$mars_root/src/MARS.Alerts/MARS.Alerts.Api.Specs/MARS.Alerts.Api.Specs.csproj"

echo "Генерация контрактов MARS.Alerts..."

dotnet run --project "$specs_project" --configuration Release -- --output "$output"

echo "Снимки контрактов обновлены в $output"