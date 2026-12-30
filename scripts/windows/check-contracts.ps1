<#
.SYNOPSIS
    Проверяет актуальность контрактов всех сервисов MARS и MARS.ClientUi.

.DESCRIPTION
    Офлайн-харнесс (src/MARS.ClientUi/scripts/contracts.js) экспортирует
    OpenAPI всех сервисов, сливает swagger_api.json/swagger_hubs.json,
    перегенерирует src/shared/api во временный каталог и сравнивает с
    репозиторием (CRLF/LF не считаются расхождением). При расхождении печатает
    список файлов и подсказку запустить generate-contracts. Работает офлайн.

.EXAMPLE
    .\scripts\windows\check-contracts.ps1
    Проверить актуальность контрактов и сгенерированного API-слоя.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot "common.ps1")

Assert-MarsCommand -Name "node" -Hint "Нужен Node.js для MARS.ClientUi."
Assert-MarsCommand -Name "dotnet" -Hint "Нужен .NET SDK, указанный в global.json."

$contractsScript = Join-Path $script:MarsRoot "src\MARS.ClientUi\scripts\contracts.js"

Write-Step "Проверка контрактов MARS (все сервисы)"

$exit = Invoke-MarsTool -FilePath "node" -Arguments @($contractsScript, "check")

if ($exit -ne 0) {
    Write-Failure "Контракты MARS устарели."
    exit $exit
}

Write-Success "Контракты MARS актуальны"
