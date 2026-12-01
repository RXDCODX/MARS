<#
.SYNOPSIS
    Развёртывание стенда MARS из опубликованных образов GHCR.

.DESCRIPTION
    Использует deploy/docker-compose.release.yml как override поверх корневого
    docker-compose.yml: вместо сборки из исходников подставляются образы
    ghcr.io/<owner>/mars-<service>:<tag>.

    Действия:
      - Pull — скачать образы (docker compose pull).
      - Up   — скачать и поднять стенд (pull + up -d --wait).

    Тег версии обязателен: берётся из -Tag, иначе из MARS_IMAGE_TAG в
    deploy/release.env.template / .env.release, иначе ошибка. Значение `latest`
    не подставляется автоматически, чтобы стенд не обновился молча.

.PARAMETER Action
    Pull или Up (по умолчанию Up).

.PARAMETER Tag
    Тег образов, например v0.0.1. Если не задан — берётся MARS_IMAGE_TAG.

.PARAMETER Registry
    Корень registry (по умолчанию ghcr.io).

.PARAMETER Owner
    Владелец пакетов (по умолчанию определяется из origin).

.EXAMPLE
    .\scripts\windows\deploy.ps1 -Tag v0.0.1
    Скачать образы и поднять стенд.

.EXAMPLE
    .\scripts\windows\deploy.ps1 -Action Pull -Tag v0.0.1
    Только скачать образы.
#>
[CmdletBinding()]
param(
    [ValidateSet("Pull", "Up")]
    [string]$Action = "Up",

    [string]$Tag,

    [string]$Registry = "ghcr.io",

    [string]$Owner
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot "common.ps1")

$script:MarsRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path

Push-Location $script:MarsRoot
try {
    if ([string]::IsNullOrWhiteSpace($Tag)) {
        $Tag = $env:MARS_IMAGE_TAG
    }

    if ([string]::IsNullOrWhiteSpace($Tag)) {
        # Попробовать прочитать из env-файла релиза.
        $envFile = Join-Path $script:MarsRoot "deploy\release.env.template"
        if (Test-Path -LiteralPath $envFile) {
            foreach ($line in (Get-Content -LiteralPath $envFile)) {
                if ($line -match '^\s*MARS_IMAGE_TAG\s*=\s*(?<v>.+?)\s*$') {
                    $Tag = $Matches["v"]
                    break
                }
            }
        }
    }

    if ([string]::IsNullOrWhiteSpace($Tag)) {
        throw "Не задан тег образов. Укажите -Tag v0.0.1 или MARS_IMAGE_TAG."
    }

    if ([string]::IsNullOrWhiteSpace($Owner)) {
        $Owner = Get-MarsGitRemote
        if ([string]::IsNullOrWhiteSpace($Owner)) {
            $Owner = "rxdcodx"
        }
    }

    $env:MARS_IMAGE_REGISTRY = "$Registry/$Owner"
    $env:MARS_IMAGE_TAG = $Tag

    $composeFiles = @(
        "-f", "docker-compose.yml",
        "-f", "deploy/docker-compose.release.yml"
    )

    $envFiles = @(
        "--env-file", ".env.production",
        "--env-file", "deploy/release.env.template"
    )

    Write-Host "Registry: $Registry/$Owner, tag: $Tag"

    if ($Action -eq "Pull" -or $Action -eq "Up") {
        & docker compose @envFiles @composeFiles pull
        if ($LASTEXITCODE -ne 0) { throw "docker compose pull завершился с ошибкой." }
    }

    if ($Action -eq "Up") {
        & docker compose @envFiles @composeFiles up -d --wait
        if ($LASTEXITCODE -ne 0) { throw "docker compose up завершился с ошибкой." }
    }
}
finally {
    Pop-Location
}
