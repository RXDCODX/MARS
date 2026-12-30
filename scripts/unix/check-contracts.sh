#!/usr/bin/env bash
#
# Проверка актуальности контрактов всех сервисов MARS и MARS.ClientUi.
#
# Офлайн-харнесс экспортирует OpenAPI через --generate-api, перегенерирует
# merged-схемы и src/shared/api во временный каталог и сравнивает с
# репозиторием (CRLF/LF не считаются расхождением). При расхождении печатает
# список файлов и подсказку запустить generate-contracts.
#
# Пример:
#   ./scripts/unix/check-contracts.sh

set -euo pipefail

MARS_SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=common.sh
. "$MARS_SCRIPT_DIR/common.sh"

mars_root="$(mars_root_or_die "$MARS_SCRIPT_DIR")"

need_cmd node "Нужен Node.js для MARS.ClientUi."
need_cmd dotnet "Нужен .NET SDK, указанный в global.json."

contracts_script="$mars_root/src/MARS.ClientUi/scripts/contracts.js"

step "Проверка контрактов MARS (все сервисы)"

node "$contracts_script" check

ok "Контракты MARS актуальны"
