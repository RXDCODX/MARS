#!/usr/bin/env bash
#
# Генерация офлайн-снимков контрактов всех сервисов MARS для MARS.ClientUi:
# экспортирует OpenAPI через --generate-api, сливает swagger_api.json и
# swagger_hubs.json, обновляет снимки Alerts и перегенерирует src/shared/api.
#
# Примеры:
#   ./scripts/unix/generate-contracts.sh
#   ./scripts/unix/generate-contracts.sh --output /tmp/contracts
#
# Опции:
#   --output КАТАЛОГ   каталог для api-снимков (по умолчанию src/MARS.ClientUi/api)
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
            mars_help "$0"
            exit 0
            ;;
        *) fail "Неизвестный аргумент: $1" ;;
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

need_cmd node "Нужен Node.js для MARS.ClientUi."
need_cmd dotnet "Нужен .NET SDK, указанный в global.json."

contracts_script="$mars_root/src/MARS.ClientUi/scripts/contracts.js"

step "Генерация контрактов MARS (все сервисы)"

node "$contracts_script" generate --output "$output"

ok "Контракты MARS обновлены в $output"
