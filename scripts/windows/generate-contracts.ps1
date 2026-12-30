<#
.SYNOPSIS
    Генерирует офлайн-снимки контрактов всех сервисов MARS для MARS.ClientUi.

.DESCRIPTION
    Через общий Node-харнесс (src/MARS.ClientUi/scripts/contracts.js)
    экспортирует OpenAPI всех сервисов флагом --generate-api, сливает
    swagger_api.json/swagger_hubs.json, обновляет снимки Alerts и
    перегенерирует src/shared/api. Сервисы, БД и сеть не нужны.

.PARAMETER Output
    Каталог для api-снимков. По умолчанию src/MARS.ClientUi/api.

.EXAMPLE
    .\scripts\windows\generate-contracts.ps1
    Пересобрать все контракты и клиентов MARS.ClientUi.

.EXAMPLE
    .\scripts\windows\generate-contracts.ps1 -Output C:\tmp\contracts
    Записать api-снимки в произвольный каталог.
#>
[CmdletBinding()]
param(
    [string]$Output
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot "common.ps1")

# Каталог спрашивается только когда не задан явно: скрипт зовут из CI, из
# конвейера и из IDE, и диалог ждал бы там нажатия клавиши вечно.
if (-not $PSBoundParameters.ContainsKey("Output") -and (Test-MarsInteractive)) {
    $Output = Read-MarsText -Prompt "Каталог для снимков (Enter — src/MARS.ClientUi/api)" -Default ""
}

if ([string]::IsNullOrWhiteSpace($Output)) {
    $Output = Join-Path $script:MarsRoot "src\MARS.ClientUi\api"
}

Assert-MarsCommand -Name "node" -Hint "Нужен Node.js для MARS.ClientUi."
Assert-MarsCommand -Name "dotnet" -Hint "Нужен .NET SDK, указанный в global.json."

$contractsScript = Join-Path $script:MarsRoot "src\MARS.ClientUi\scripts\contracts.js"

Write-Step "Генерация контрактов MARS (все сервисы)"

$exit = Invoke-MarsTool -FilePath "node" -Arguments @(
    $contractsScript,
    "generate",
    "--output",
    $Output
)

if ($exit -ne 0) {
    throw "Генерация контрактов завершилась с кодом $exit"
}

Write-Success "Контракты MARS обновлены в $Output"
