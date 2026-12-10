<#
.SYNOPSIS
    Проверяет, что dev-стенд собирает и запускает готовый publish-артефакт.

.DESCRIPTION
    Dev-сервисы используют стадию final (multi-stage build внутри
    docker compose build) и исполняют ENTRYPOINT образа. Исходники в контейнер
    не монтируются, SDK внутри нет: компиляции на старте нет, гонок за общие
    obj/bin тоже. Проверка падает, если кто-то вернёт bind-mount ./:/src,
    монтирование под /src, command с dotnet run/build/watch или stub-стадию
    FROM ... AS dev в Dockerfile.


.PARAMETER Compose
    Путь к dev compose-файлу с проверяемым набором сервисов.

.EXAMPLE
    .\scripts\windows\check-dev-volumes.ps1
    Проверить docker-compose.dev.yml.

.EXAMPLE
    .\scripts\windows\check-dev-volumes.ps1 -Compose docker-compose.dev.yml
#>
[CmdletBinding()]
param(
    [string]$Compose = "docker-compose.dev.yml"
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot "common.ps1")

Push-Location $script:MarsRoot
try {
    $python = Get-MarsPythonCommand
    & $python "scripts/check_dev_volumes.py" --root "." --compose $Compose
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}
finally {
    Pop-Location
}
