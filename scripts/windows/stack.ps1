<#
.SYNOPSIS
    Стенд на docker compose: поднять, погасить, посмотреть логи.

.DESCRIPTION
    Обёртка над compose с осмысленными действиями вместо длинных строк.
    Тонкости, которые она держит:

    - `docker-compose.dev.yml` подключается только с `-Dev` и вторым файлом.
      Он переименован из `override` намеренно, чтобы обычный
      `docker compose up` не подхватывал hot-reload (`dotnet watch`) молча;
    - `up` всегда с `--wait`: compose возвращается, когда контейнеры запустились,
      а не когда готовы. Без него следующий шаг (или разработчик) полезет в
      Gateway, который ещё не слушает; `--remove-orphans` удаляет контейнеры
      сервисов, уже удалённых из compose;
    - `.env.development` (или `.env.production` без `-Dev`) создаётся из своего
      шаблона, если его нет: без него compose берёт значения по умолчанию из
      `${ПЕРЕМЕННАЯ:-}`, стенд поднимается с пустыми паролями, а
      `01-databases.sh` останавливается на первой проверке. Существующий файл не
      перезаписывается — в нём настоящие секреты стенда;
    - `down -v` сносит Docker-тома с базами и инфраструктурой. Каталог медиа
      подключается bind mount через обязательный `MEDIA_STORAGE_HOST_PATH` и
      командой `down -v` не удаляется — его резервную копию делай отдельно.

    Наружу открыт Gateway (панель egress-proxy доступна по /egress/ui/ на его порту); порт Gateway берётся из общей схемы хостовых
    портов (`MARS_PORT_GATEWAY = MARS_PORT_BASE + 0`): у боевого стенда 7001, у
    стенда разработки 6001. Инфраструктуру наружу выпускает только dev-оверрайд
    (`MARS_PORT_POSTGRES`, `MARS_PORT_RABBITMQ`, `MARS_PORT_GRAFANA` и прочие), а
    не постоянные числа.

.PARAMETER Action
    Up, Down, Remove, Restart, Logs, Ps, Pull, Config.

.PARAMETER Dev
    Подключить `docker-compose.dev.yml`: backend с hot-reload через `dotnet watch`, client-ui как обычный статический nginx-образ. В dev-режиме client-ui пересобирается автоматически при `Up` и при `Restart -Recreate`.

.PARAMETER Recreate
    Пересоздать контейнеры (force-recreate), а не просто restart. С `-Build`
    пересобирает все выбранные образы. Полезно, когда dotnet watch не подхватил изменения.

.EXAMPLE
    .\scripts\windows\stack.ps1 -Action Up
    Поднять боевой стенд и дождаться готовности.

.EXAMPLE
    .\scripts\windows\stack.ps1 -Action Up -Dev
    Поднять стенд с hot-reload.

.EXAMPLE
    .\scripts\windows\stack.ps1 -Action Logs -Service gateway -Tail 200
    Логи одного сервиса.

.EXAMPLE
    .\scripts\windows\stack.ps1 -Action Down -Volumes
    Погасить стенд вместе с томами — следующий запуск будет с чистой базой.

.EXAMPLE
    .\scripts\windows\stack.ps1 -Action Restart -Recreate -Build -Service alerts,client-ui
    Пересоздать выбранные контейнеры с пересборкой образов; в dev-режиме
    client-ui пересобирается автоматически даже без `-Build`.
#>
[CmdletBinding()]
param(
    [ValidateSet("Up", "Down", "Remove", "Restart", "Logs", "Ps", "Pull", "Config")]
    [string]$Action = "Up",

    [string[]]$Service,

    [switch]$Dev,

    [switch]$Build,

    [switch]$Volumes,

    [switch]$Recreate,

    [ValidateRange(30, 1800)]
    [int]$WaitTimeout = 900,

    [int]$Tail = 200
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot "common.ps1")

Push-Location $script:MarsRoot
try {
    Assert-MarsCommand -Name "docker" -Hint "Нужен Docker: стенд живёт в контейнерах."

    $compose = @("compose") + @(Get-MarsComposeArgument -Dev:$Dev)
    $label = if ($Dev) { "dev (hot-reload)" } else { "production" }
    $environment = if ($Dev) { ".env.development" } else { ".env.production" }

    Write-Step "compose: $Action, стенд $label, окружение $environment"

    # Файл среды нужен любой команде compose, а не только `Up`: с `--env-file`
    # compose падает с «couldn't find env file» на отсутствующем файле, то есть
    # `logs` и `ps` перестают работать, когда среду не поднимали этой машине.
    $environmentFile = Initialize-MarsEnvironmentFile -Dev:$Dev

    # Паритет ключей проверяется ДО compose: на пустой переменной compose не
    # падает, а поднимает стенд со случайным хост-портом (matoi, пять gRPC-портов,
    # в бою — Gateway вместо 7001). Отставший файл окружения — тихая поломка, и
    # увидеть её надо здесь, а не при разборе «почему Gateway не на 6001».
    $template = Join-Path $script:MarsRoot "$environment.example"

    if (Test-Path -LiteralPath $template) {
        $null = Test-MarsEnvironmentFileParity -File $environmentFile -Template $template
    }

    $arguments = switch ($Action) {
        "Up" {
            $up = @("up", "-d", "--remove-orphans")

            if ($Build) {
                $up += "--build"
            }

            if ($Recreate) {
                $up += "--force-recreate"
            }

            # --wait без --build тоже нужен: сервисы поднимаются по
            # service_healthy, и на холодном томе postgres это минуты.
            $up += @("--wait", "--wait-timeout", $WaitTimeout)
            $up
        }
        "Down" {
            $down = @("down")

            if ($Volumes) {
                Write-Note "Docker-тома будут снесены: базы пересоздаются. MEDIA_STORAGE_HOST_PATH не удаляется."
                $down += "-v"
            }

            $down
        }
        "Remove" {
            # Удаляет контейнеры, но тома не трогает: анонимные тома баз
            # остаются, следующий `up` поднимет стенд на прежних данных.
            Write-Note "Контейнеры будут удалены, тома сохранятся."
            @("rm", "-f")
        }
        "Restart" {
            if ($Recreate) {
                $r = @("up", "-d", "--remove-orphans")

                if ($Build) {
                    $r += "--build"
                }

                $r += "--force-recreate"
                $r += @("--wait", "--wait-timeout", $WaitTimeout)
                $r
            }
            else {
                @("restart")
            }
        }
        "Logs" { @("logs", "--no-color", "--follow", "--tail", $Tail) }
        "Ps" { @("ps") }
        "Pull" { @("pull") }
        "Config" { @("config") }
    }

    # Имена сервисов идут после команды compose, а не перед ней:
    # `docker compose -f … gateway up` — это «сервис gateway и подкоманда up»,
    # а compose ждёт подкоманду сразу после -f.
    $serviceArguments = @()

    if ($Service -and $Service.Count -gt 0) {
        $serviceArguments = @($Service)
    }

    $shouldBuildClientUi =
        $Dev -and -not $Build -and
        ($Action -eq "Up" -or ($Action -eq "Restart" -and $Recreate)) -and
        (-not $Service -or $Service -contains "client-ui")

    if ($shouldBuildClientUi) {
        Write-Step "compose: build client-ui (dev static image)"
        $null = Invoke-MarsToolOrFail `
            -FilePath "docker" `
            -Arguments ($compose + @("build", "client-ui")) `
            -Description "compose build client-ui"
    }

    $null = Invoke-MarsToolOrFail `
        -FilePath "docker" `
        -Arguments ($compose + $arguments + $serviceArguments) `
        -Description "compose $Action"

    if ($Action -eq "Up") {
        $gatewayPort = Get-MarsEnvironmentValue -File $environmentFile -Name "MARS_PORT_GATEWAY"

        if ([string]::IsNullOrWhiteSpace($gatewayPort)) {
            throw "$environment не содержит MARS_PORT_GATEWAY. Пересоздайте файл из шаблона: схема хостовых портов появилась позже, и compose поднял бы стенд на пустом порту."
        }

        Write-Success "Стенд готов. Наружу открыт Gateway: http://localhost:$gatewayPort (панель egress-proxy: http://localhost:$gatewayPort/egress/ui/)"
        Write-Info "Логи одного сервиса: .\scripts\windows\stack.ps1 -Action Logs -Service gateway"
    }
    elseif ($Action -eq "Down") {
        Write-Success "Стенд погашен."
    }
    elseif ($Action -eq "Remove") {
        Write-Success "Контейнеры удалены, тома сохранены."
    }
}
catch {
    # Ошибка печатается через Write-Failure, а не через throw: вызов
    # `powershell -File` из другого powershell оборачивает throw в
    # NativeCommandError, и на экране остаётся стена вывода с CategoryInfo.
    Write-Failure $_.Exception.Message
    exit 1
}
finally {
    Pop-Location
}
