<#
.SYNOPSIS
    Проверяет, что в docker-compose.dev.yml у каждого dev-сервиса есть obj/bin
    volume mounts для всех проектов в замыкании ProjectReference.

.DESCRIPTION
    Dev-контейнер монтирует ./:/src и собирает исходники через dotnet watch/build.
    Если у какого-то проекта нет отдельного named volume для obj/bin, контейнеры
    перезаписывают артефакты друг друга — и это не безобидно: GenerateDepsFile,
    AssemblyAttributes, locked dll и polling watcher ломаются на общих файлах.

    Скрипт читает docker-compose.dev.yml, находит сервисы с ./:/src и
    dotnet watch/build, вычисляет замыкание .csproj по ProjectReference и
    проверяет наличие obj/bin volume mount у каждого проекта.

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
