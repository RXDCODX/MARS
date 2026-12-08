<#
.SYNOPSIS
    Подключает внешний контейнер mihomo к сети активного стенда MARS.

.DESCRIPTION
    Сеть стенда теперь своя у каждого проекта (`<project>_mars-network`), а не
    одна общая `mars-network`: иначе одинаковые псевдонимы служб разрешались в
    контейнеры чужого стенда. Плата за изоляцию — внешний контейнер egress-прокси
    (mihomo) больше не оказывается в сети автоматически: его нужно подключить к
    тому проекту, которому нужен прокси.

    Скрипт идемпотентен: уже подключённый контейнер — не ошибка, а сообщение.
    Конфиг и секреты mihomo живут вне репозитория.

.PARAMETER Mode
    Какой стенд: Local/Release — `mars-prod`, Dev — `mars-dev`.

.PARAMETER Container
    Имя контейнера egress-прокси (по умолчанию mihomo).

.EXAMPLE
    .\scripts\windows\network-attach.ps1
    Подключить mihomo к сети боевого стенда.

.EXAMPLE
    .\scripts\windows\network-attach.ps1 -Mode Dev
    Подключить mihomo к сети стенда разработки.
#>
[CmdletBinding()]
param(
    [ValidateSet("Local", "Dev", "Release")]
    [string]$Mode = "Local",

    [string]$Container = "mihomo"
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot "common.ps1")

Push-Location $script:MarsRoot
try {
    # Стенд и контейнер спрашиваются только когда не заданы явно: скрипт зовут
    # из CI и из конвейера, и диалог ждал бы там нажатия клавиши вечно.
    if (-not $PSBoundParameters.ContainsKey("Mode") -and (Test-MarsInteractive)) {
        $modeOptions = @(
            "Local|Локальный стенд (mars-prod)"
            "Dev|Стенд разработки (mars-dev)"
            "Release|Стенд из опубликованных образов"
        )
        $Mode = Read-MarsChoice `
            -Prompt "Какой стенд" `
            -Option $modeOptions `
            -Default $Mode
    }

    if (-not $PSBoundParameters.ContainsKey("Container") -and (Test-MarsInteractive)) {
        $dockerReady = $null -ne (
            Get-Command -Name "docker" -CommandType Application -ErrorAction SilentlyContinue
        )

        if ($dockerReady) {
            $names = @(& docker ps --format "{{.Names}}" 2>$null | Where-Object {
                    -not [string]::IsNullOrWhiteSpace($_)
                })

            if ($names.Count -gt 0) {
                $containerOptions = @($names | ForEach-Object { "$_|запущенный контейнер" })
                $Container = Read-MarsChoice `
                    -Prompt "Имя контейнера egress-прокси" `
                    -Option $containerOptions `
                    -AllowCustom `
                    -CustomLabel "ввести имя контейнера" `
                    -Default $Container
            }
            else {
                $Container = Read-MarsText -Prompt "Имя контейнера egress-прокси" -Default $Container
            }
        }
        else {
            $Container = Read-MarsText -Prompt "Имя контейнера egress-прокси" -Default $Container
        }
    }

    Assert-MarsCommand -Name "docker" -Hint "Нужен Docker: сеть принадлежит compose-проекту."

    $project = if ($Mode -eq "Dev") { "mars-dev" } else { "mars-prod" }
    $network = "${project}_mars-network"

    & docker inspect --type container $Container 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "Контейнер '$Container' не найден. Поднимите egress-прокси или укажите -Container."
    }

    & docker network inspect $network 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "Сеть '$network' не найдена. Сначала поднимите стенд: .\scripts\windows\stack.ps1 -Action Up."
    }

    $output = & docker network connect $network $Container 2>&1
    if ($LASTEXITCODE -ne 0) {
        if (($output | Out-String) -match "already exists") {
            Write-Info "$Container уже подключён к $network."
            return
        }

        throw "Не удалось подключить $Container к $network`: $output"
    }

    Write-Success "$Container подключён к $network."
}
catch {
    Write-Failure $_.Exception.Message
    exit 1
}
finally {
    Pop-Location
}
