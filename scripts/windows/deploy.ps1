<#
.SYNOPSIS
    Развёртывание стенда MARS из опубликованных образов GHCR.

.DESCRIPTION
    Использует `docker-compose.release.yml` как entrypoint: база подключена через
    include, а вместо сборки из исходников подставляются образы
    `ghcr.io/<owner>/mars-<service>:<tag>`. Это единственный путь развёртывания
    релиза; `stack` образы не тянет и всегда собирает исходники.

    Действия:
      - Pull — обновить образы из реестра (`pull --policy always`).
      - Up   — скачать только отсутствующие (`pull --policy missing`) и поднять
               стенд волновым `up -d --wait`: сначала инфраструктура, затем
               приложение порциями по 4 сервиса.
               Волны снижают burst-нагрузку на встроенный DNS Docker: иначе все
               сервисы одновременно резолвят `postgres`, получают EAI_AGAIN и
               мигратор падает («Resource temporarily unavailable»).
               Роли, базы и их пароли приводит к `.env.production` сервис
               `db-init`: он выполняется при каждом `up` до первого сервиса с БД
               (`depends_on: service_completed_successfully`).
               Волна обрывается сразу, если её контейнер ушёл в цикл
               перезапуска: скрипт печатает последние строки его лога и
               называет сервис, а не ждёт весь `--wait-timeout`.

    Тег версии обязателен и берётся только из `-Tag` или переменной
    `MARS_IMAGE_TAG`; если ни того, ни другого нет — ошибка. Шаблон с зашитым
    тегом не читается: раньше пустой `deploy` молча поднимал старый `v0.0.1`.
    Значение `latest` не подставляется автоматически — только явным `-Tag latest`.

.PARAMETER Action
    Pull или Up (по умолчанию Up).

.PARAMETER Tag
    Тег образов, например v1.2.3. Если не задан — берётся `MARS_IMAGE_TAG`.

.PARAMETER Registry
    Корень registry (по умолчанию ghcr.io).

.PARAMETER Owner
    Владелец пакетов (по умолчанию определяется из origin).

.PARAMETER WaitTimeout
    Сколько секунд ждать готовности `up --wait` (по умолчанию 1800).

.EXAMPLE
    .\scripts\windows\deploy.ps1 -Tag v1.2.3
    Скачать недостающие образы и поднять стенд.

.EXAMPLE
    .\scripts\windows\deploy.ps1 -Action Pull -Tag v1.2.3
    Только обновить образы из реестра.
#>
[CmdletBinding()]
param(
    [ValidateSet("Pull", "Up")]
    [string]$Action = "Up",

    [string]$Tag,

    [string]$Registry = "ghcr.io",

    [string]$Owner,

    [ValidateRange(30, 1800)]
    [int]$WaitTimeout = 1800
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot "common.ps1")

Push-Location $script:MarsRoot
try {
    # Действие спрашивается только когда не задано явно: скрипт зовут из CI и из
    # конвейера, и диалог ждал бы там нажатия клавиши вечно.
    if (-not $PSBoundParameters.ContainsKey("Action") -and (Test-MarsInteractive)) {
        $actionOptions = @(
            "Pull|Обновить образы из GHCR"
            "Up|Скачать недостающие образы и поднять стенд"
        )
        $Action = Read-MarsChoice `
            -Prompt "Действие развёртывания" `
            -Option $actionOptions `
            -Default $Action
    }

    if ([string]::IsNullOrWhiteSpace($Tag)) {
        $Tag = $env:MARS_IMAGE_TAG
    }

    # Тег выбирается из локальных git-тегов: набирать версию руками — источник
    # опечаток, а произвольный тег остаётся доступен строкой «ввести тег».
    if ([string]::IsNullOrWhiteSpace($Tag) -and (Test-MarsInteractive)) {
        $tags = @(& git tag --list 2>$null | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })

        if ($tags.Count -gt 0) {
            # Git-тег может содержать `|`; разделитель меню разорвал бы его, и
            # тег молча стал бы обрезанным. Такой тег в списке не показываем —
            # он остаётся доступен явным -Tag.
            $tagOptions = @(
                $tags |
                    Where-Object { $_.IndexOf("|", [System.StringComparison]::Ordinal) -lt 0 } |
                    ForEach-Object { "$_|git-тег" }
            )

            if ($tagOptions.Count -gt 0) {
                $Tag = Read-MarsChoice `
                    -Prompt "Тег образов" `
                    -Option $tagOptions `
                    -AllowCustom `
                    -CustomLabel "ввести тег"
            }
            else {
                $Tag = Read-MarsText -Prompt "Тег образов (например v1.2.3)"
            }
        }
        else {
            $Tag = Read-MarsText -Prompt "Тег образов (например v1.2.3)"
        }
    }

    if ([string]::IsNullOrWhiteSpace($Tag)) {
        throw "Не задан тег образов. Укажите -Tag v1.2.3 или переменную окружения MARS_IMAGE_TAG; значение по умолчанию не подставляется."
    }

    if ([string]::IsNullOrWhiteSpace($Owner)) {
        $Owner = Get-MarsGitRemote
        if ([string]::IsNullOrWhiteSpace($Owner)) {
            $Owner = "rxdcodx"
        }
    }

    $env:MARS_IMAGE_REGISTRY = "$Registry/$Owner"
    $env:MARS_IMAGE_TAG = $Tag

    # Один entrypoint вместо цепочки оверрайдов: база подключена через include.
    $compose = @("compose") + @(Get-MarsComposeArgument -Mode Release)

    Write-Host "Registry: $Registry/$Owner, tag: $Tag"

    if ($Action -eq "Pull" -or $Action -eq "Up") {
        # Явный Pull обновляет образы из реестра, Up пропускает уже скачанные:
        # у `docker compose pull` по умолчанию политика `always`, и он каждый
        # раз ходит в GHCR за всеми тегами, даже когда локальные digest совпадают.
        $pullPolicy = if ($Action -eq "Pull") { "always" } else { "missing" }
        & docker @compose pull --policy $pullPolicy
        if ($LASTEXITCODE -ne 0) { throw "docker compose pull завершился с ошибкой." }
    }

    if ($Action -eq "Up") {
        # Волновой старт: сначала инфраструктура, затем приложение порциями.
        # --remove-orphans выполняется только в первой волне. Сборки здесь нет —
        # release-override сбрасывает build у всех приложений.
        #
        # Ошибка печатается текстом исключения, а не хостовым представлением:
        # необработанный `throw` в pwsh 7 при перенаправленном выводе рвёт
        # многострочное сообщение по ширине консоли и вставляет внутри фразы
        # гуттер `|`. bash-плечо печатает то же сообщение целиком через `fail`.
        try {
            Invoke-MarsComposeUpInWaves -ComposeArgument $compose -WaitTimeout $WaitTimeout
        }
        catch {
            [Console]::Error.WriteLine($_.Exception.Message)
            exit 1
        }
    }
}
finally {
    Pop-Location
}
