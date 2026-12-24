<#
.SYNOPSIS
    Стенд на docker compose: поднять, погасить, посмотреть логи.

.DESCRIPTION
    Обёртка над compose с осмысленными действиями вместо длинных строк.
    Тонкости, которые она держит:

    - `docker-compose.dev.yml` подключается только с `-Dev`. Он переименован из
      `override` намеренно, чтобы обычный `docker compose up` не подхватывал
      dev-сборку (`dotnet run`) молча;
    - `up` собирает только изменившиеся образы по умолчанию: compose собирает
      образ только тогда, когда его нет, и после правки кода молча запускал
      предыдущую сборку, а безусловный `build` гонял все сервисы на каждом
      запуске. Хэш входов Dockerfile хранится в метке образа
      `mars.build.inputs`; неизменённые образы пропускаются. `-ForceBuild`
      (или устаревший `-Build`) пересобирает всё выбранное, `-NoBuild` —
      явный отказ от сборки;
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
    Подключить `docker-compose.dev.yml`: backend запускается готовым publish-артефактом в контейнере (без наблюдения за файлами; изменения применяются после пересборки образа и restart), client-ui как обычный статический nginx-образ. В dev-режиме client-ui пересобирается автоматически при `Up` и при `Restart -Recreate`, если изменились его входы.

.PARAMETER Build
    (Устарело) синоним `-ForceBuild`: собирать выбранные образы принудительно,
    даже если хэш входов совпадает с меткой образа.

.PARAMETER ForceBuild
    Собирать выбранные образы принудительно, не пропуская неизменённые.

.PARAMETER NoBuild
    Не пересобирать образы при `Up` и `Restart -Recreate`.

.PARAMETER Recreate
    Пересоздать контейнеры (force-recreate), а не просто restart.

.PARAMETER DryRun
    Напечатать команду compose с выбранными файлами и выйти, не трогая Docker.

.EXAMPLE
    .\scripts\windows\stack.ps1 -Action Up
    Поднять боевой стенд и дождаться готовности.

.EXAMPLE
    .\scripts\windows\stack.ps1 -Action Up -Dev
    Поднять dev-стенд.

.EXAMPLE
    .\scripts\windows\stack.ps1 -Action Logs -Service gateway -Tail 200
    Логи одного сервиса.

.EXAMPLE
    .\scripts\windows\stack.ps1 -Action Down -Volumes
    Погасить стенд вместе с томами — следующий запуск будет с чистой базой.

.EXAMPLE
    .\scripts\windows\stack.ps1 -Action Restart -Recreate -ForceBuild -Service alerts,client-ui
    Пересоздать выбранные контейнеры с принудительной пересборкой образов; в dev-режиме
    client-ui пересобирается автоматически при изменении входов и без `-ForceBuild`.
#>
[CmdletBinding()]
param(
    [ValidateSet("Up", "Down", "Remove", "Restart", "Logs", "Ps", "Pull", "Config")]
    [string]$Action = "Up",

    [string[]]$Service,

    [switch]$Dev,

    [switch]$Build,

    [switch]$ForceBuild,

    [switch]$NoBuild,

    [switch]$Volumes,

    [switch]$Recreate,

    [switch]$DryRun,

    [ValidateRange(30, 1800)]
    [int]$WaitTimeout = 900,

    [int]$Tail = 200
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot "common.ps1")

Push-Location $script:MarsRoot
try {
    # Действие и сервисы спрашиваются только когда не заданы явно: скрипт зовут
    # из CI, из конвейера и из IDE, и диалог ждал бы там нажатия клавиши вечно.
    if (-not $PSBoundParameters.ContainsKey("Action") -and (Test-MarsInteractive)) {
        $Action = Read-MarsChoice `
            -Prompt "Действие со стендом" `
            -Option @(
                "Up|Поднять стенд и дождаться готовности"
                "Down|Погасить стенд, тома сохранить"
                "Remove|Удалить контейнеры, тома сохранить"
                "Restart|Перезапустить контейнеры"
                "Logs|Смотреть логи (follow)"
                "Ps|Список контейнеров стенда"
                "Pull|Скачать недостающие образы"
                "Config|Напечатать итоговый compose-конфиг"
            ) `
            -Default $Action
    }

    # Список сервисов берётся из docker-compose.yml, а не зашит в скрипт: имя,
    # забытое здесь, выпало бы и из меню, и это было бы молчаливо.
    if (-not $PSBoundParameters.ContainsKey("Service") -and
        (Test-MarsInteractive) -and
        ($Action -in @("Logs", "Restart", "Remove", "Ps"))) {
        $serviceChoices = @("все сервисы|без ограничения")
        $inServices = $false

        foreach ($line in Get-Content -LiteralPath (Join-Path $script:MarsRoot "docker-compose.yml")) {
            if ($line -match '^services:\s*$') {
                $inServices = $true
                continue
            }

            if ($inServices -and $line -match '^[a-zA-Z]') {
                break
            }

            if ($inServices -and $line -match '^  (?<name>[a-zA-Z0-9_-]+):\s*$') {
                $name = $Matches["name"]

                if ($name -notin @("build", "healthcheck", "networks", "dns")) {
                    $serviceChoices += "$name|сервис compose"
                }
            }
        }

        $chosenService = Read-MarsChoice `
            -Prompt "Сервис" `
            -Option $serviceChoices `
            -AllowCustom `
            -CustomLabel "ввести имя сервиса"

        if ($chosenService -eq "все сервисы") {
            $Service = @()
        }
        else {
            $Service = @($chosenService)
        }
    }

    # `down -v` необратим: тома баз пересоздаются, и спросить об этом нужно до
    # запуска compose, а не после.
    if ($Volumes -and (Test-MarsInteractive)) {
        $wipeVolumes = Read-MarsConfirm `
            -Prompt "Снести Docker-тома?" `
            -Message "Базы и инфраструктура будут пересозданы. MEDIA_STORAGE_HOST_PATH не удаляется." `
            -DefaultYes:$false

        if (-not $wipeVolumes) {
            $Volumes = $false
        }
    }

    $mode = if ($Dev) { "Dev" } else { "Local" }

    $forceBuild = $ForceBuild -or $Build

    if ($forceBuild -and $NoBuild) {
        throw "Переключатели -ForceBuild/-Build и -NoBuild взаимоисключающие."
    }

    $compose = @("compose") + @(Get-MarsComposeArgument -Mode $mode)
    $label = if ($Dev) { "dev (containers)" } else { "production" }
    $environment = if ($Dev) { ".env.development" } else { ".env.production" }

    Write-Step "compose: $Action, стенд $label, окружение $environment"

    # Сборка — поведение по умолчанию. `-NoBuild` явно отказывается от неё,
    # когда образы уже собраны.
    $buildImages = -not $NoBuild

    if ($DryRun) {
        $dryArguments = @($Action.ToLowerInvariant())

        if ($Action -eq "Pull") {
            # У `docker compose pull` политика по умолчанию `always`: без явного
            # missing он каждый раз проверяет реестр, даже если образ уже есть.
            $dryArguments = @("pull", "--policy", "missing")
        }
        elseif ($Action -eq "Up") {
            $dryArguments = @("up", "-d")
            $dryArguments += "--remove-orphans"

            $dryArguments += @("--wait", "--wait-timeout", $WaitTimeout)
        }

        # Сборка — отдельный шаг, а не `up --build`: поштучно она проходит там,
        # где bake упирается в дедлайн BuildKit (см. Invoke-MarsComposeBuildSequential).
        #
        # Список сервисов по умолчанию определяется через `docker compose config`,
        # а compose с `--env-file` падает на отсутствующем файле окружения (он в
        # .gitignore, и на чистом клоне и в CI его нет). В dry-run docker не нужен
        # вовсе, поэтому без файла среды автоопределение пропускается — так же,
        # как в unix-версии. Явный -Service compose не спрашивает, и его строки
        # печатаются всегда.
        $hasServiceList = $Service -and $Service.Count -gt 0
        $hasEnvironmentFile = Test-Path -LiteralPath (Join-Path $script:MarsRoot $environment)

        if ($buildImages -and
            ($Action -eq "Up" -or ($Action -eq "Restart" -and $Recreate)) -and
            ($hasServiceList -or $hasEnvironmentFile)) {
            $previous = $env:MARS_COMPOSE_DRY_RUN
            $env:MARS_COMPOSE_DRY_RUN = "1"

            try {
                Invoke-MarsComposeBuildSequential -ComposeArgument $compose -Service $Service -Force:$forceBuild
            }
            finally {
                $env:MARS_COMPOSE_DRY_RUN = $previous
            }
        }

        Write-Host ("docker " + (($compose + $dryArguments) -join " "))
        return
    }

    Assert-MarsCommand -Name "docker" -Hint "Нужен Docker: стенд живёт в контейнерах."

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
        "Pull" { @("pull", "--policy", "missing") }
        "Config" { @("config") }
    }

    # Имена сервисов идут после команды compose, а не перед ней:
    # `docker compose -f … gateway up` — это «сервис gateway и подкоманда up»,
    # а compose ждёт подкоманду сразу после -f.
    $serviceArguments = @()

    if ($Service -and $Service.Count -gt 0) {
        $serviceArguments = @($Service)
    }

    # Сборка - отдельным шагом и по одному сервису: `up --build` уходит в bake,
    # где Docker Desktop не укладывается в дедлайн BuildKit
    # ("Internal: context deadline exceeded"), хотя код собирается.
    $buildsImages = $buildImages -and ($Action -eq "Up" -or ($Action -eq "Restart" -and $Recreate))

    if ($buildsImages) {
        Write-Step "compose: последовательная сборка образов"
        Invoke-MarsComposeBuildSequential -ComposeArgument $compose -Service $Service -Force:$forceBuild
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
