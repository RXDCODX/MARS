<#
.SYNOPSIS
    Пересобирает профиль запуска MARS.Local в src/**/Properties/launchSettings.json.

.DESCRIPTION
    Профиль описывает сервис, запущенный НА ХОСТЕ из IDE (F5), при инфраструктуре
    в Docker. Без него локальный запуск не работает: в appsettings.json описан
    стенд контейнеров (RabbitMq:Host там rabbitmq), а контейнерные имена с хоста
    не резолвятся, и сервис падает на подключении к брокеру.

    Обёртка только находит корень репозитория и зовёт scripts/local_launch.py:
    реализация генератора одна на обе платформы намеренно, как гейт покрытия.
    Своя копия алгоритма на PowerShell разошлась бы с unix-версией молча — и
    разошлась бы именно в формате, который проверяет -Check.

    Данные профиля — scripts/local-launch.conf: общий блок плюс блок сервиса.
    Подстановки ${ИМЯ} разрешает объединённое окружение (.constants, затем шаблон
    .env.development.example), а не файл с секретами: иначе настоящий токен уехал
    бы в коммит. Ключи из строк `#secrets` в профиль не попадают вовсе — их
    значения кладут в user-secrets, и скрипт заканчивается напоминанием об этом.

.EXAMPLE
    .\scripts\windows\local.ps1
    Пересобирает профиль MARS.Local у всех сервисов.

.EXAMPLE
    .\scripts\windows\local.ps1 -Check
    Ничего не пишет и падает, если профиль разошёлся с local-launch.conf.

.EXAMPLE
    .\scripts\windows\local.ps1 -Run MARS.TwitchCore
    Пересобирает профиль, поднимает базу и брокер, затем запускает сервис.

.PARAMETER Check
    Только проверить. Код возврата 1, если профиль разошёлся с данными.

.PARAMETER Run
    Имя сервиса или проекта (например, MARS.TwitchCore или MARS.Admin.Api). После пересборки профиля
    поднимает из compose базу и брокер, фоном — наблюдаемость, и запускает сервис
    по профилю MARS.Local. Аргументы после `--` уходят самому сервису.

.NOTES
#>
[CmdletBinding()]
param(
    [switch]$Check,

    [string]$Run,

    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$RunArgument
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot "common.ps1")

Push-Location $script:MarsRoot
try {
    # Что делать, спрашивается только когда не задан ни -Check, ни -Run: скрипт
    # зовут из CI, из конвейера и из IDE, и диалог ждал бы там клавиши вечно.
    if (-not $PSBoundParameters.ContainsKey("Check") -and
        -not $PSBoundParameters.ContainsKey("Run") -and
        (Test-MarsInteractive)) {
        $goal = Read-MarsChoice `
            -Prompt "Что сделать" `
            -Option @(
                "Пересобрать профиль MARS.Local|Обновить launchSettings для F5",
                "Запустить сервис на хосте|Поднять инфраструктуру и запустить сервис"
            ) `
            -Default "Пересобрать профиль MARS.Local"

        if ($goal -eq "Запустить сервис на хосте") {
            # Список — из switch ($Run) ниже: имя, забытое здесь, выпало бы
            # и из меню, и это было бы молчаливо.
            $Run = Read-MarsChoice `
                -Prompt "Сервис" `
                -Option @(
                    "MARS.Admin.Api|сервис на хосте",
                    "MARS.Alerts.Api|сервис на хосте",
                    "MARS.MediaStorage.Host|сервис на хосте",
                    "MARS.Telegram.Host|сервис на хосте",
                    "MARS.WaifuGacha.Host|сервис на хосте",
                    "MARS.TwitchCore|сервис на хосте"
                )
        }
    }

    $python = Get-MarsPythonCommand
    $arguments = @("scripts/local_launch.py", "--root", ".")

    if ($Check) {
        $arguments += "--check"
    }

    & $python @arguments

    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }

    if ($Run) {
        $projectRelativePath = switch ($Run) {
            { $_ -in @("MARS.Admin", "MARS.Admin.Api") } { "src/MARS.Admin/MARS.Admin.Api/MARS.Admin.Api.csproj"; break }
            { $_ -in @("MARS.Alerts", "MARS.Alerts.Api") } { "src/MARS.Alerts/MARS.Alerts.Api/MARS.Alerts.Api.csproj"; break }
            { $_ -in @("MARS.MediaStorage", "MARS.MediaStorage.Host") } { "src/MARS.MediaStorage/MARS.MediaStorage.Host/MARS.MediaStorage.Host.csproj"; break }
            { $_ -in @("MARS.Telegram", "MARS.Telegram.Host") } { "src/MARS.Telegram/MARS.Telegram.Host/MARS.Telegram.Host.csproj"; break }
            { $_ -in @("MARS.WaifuGacha", "MARS.WaifuGacha.Host") } { "src/MARS.WaifuGacha/MARS.WaifuGacha.Host/MARS.WaifuGacha.Host.csproj"; break }
            "MARS.TwitchCore" { "src/MARS.Twitch/MARS.Twitch.Host/MARS.Twitch.Host.csproj"; break }
            default { Join-Path (Join-Path "src" $Run) "$Run.csproj" }
        }
        $project = Join-Path $script:MarsRoot $projectRelativePath

        if (-not (Test-Path -LiteralPath $project)) {
            throw "Нет проекта $projectRelativePath."
        }

        Write-Step "Инфраструктура: $($script:MarsInfraServices -join ', ')"

        # Паритет ключей нужен и здесь: поднимаем ту же среду, что и `stack`, а
        # отставший файл окружения даёт случайный хост-порт — то есть сервис,
        # который молча пошёл не к тому стенду.
        $template = Join-Path $script:MarsRoot ".env.development.example"

        if (Test-Path -LiteralPath $template) {
            $environmentFile = Initialize-MarsEnvironmentFile -Dev
            $null = Test-MarsEnvironmentFileParity -File $environmentFile -Template $template
        }

        Assert-MarsCommand -Name "docker" -Hint "Нужен Docker: инфраструктура живёт в контейнерах."

        $compose = @("compose") + @(Get-MarsComposeArgument -Mode Dev)

        # Без базы и брокера сервис не проходит: миграции ждут базу ~50 с и
        # падают, а RabbitMQ пишет бесконечный реконнект. Поэтому фаза блокирующая:
        # ждём именно готовности, а не «контейнер запущен».
        $null = Invoke-MarsToolOrFail -FilePath "docker" `
            -Arguments ($compose + @("up", "-d", "--wait", "--wait-timeout") +
                @($script:MarsInfraWaitTimeout) + @($script:MarsInfraServices)) `
            -Description "compose up $($script:MarsInfraServices -join ' ')"

        # Наблюдаемость — фоном и без --wait: недоступный образ Grafana не должен
        # срывать запуск сервиса. Её список — $script:MarsInfraBackgroundServices.
        $null = Invoke-MarsTool -FilePath "docker" `
            -Arguments ($compose + @("up", "-d") + @($script:MarsInfraBackgroundServices))

        Write-Step "Запуск $Run по профилю MARS.Local"

        $dotnetArguments = @(
            "run", "--project", $projectRelativePath,
            "--launch-profile", "MARS.Local"
        )

        if ($null -ne $RunArgument -and $RunArgument.Count -gt 0) {
            # `--` отделяет аргументы сервиса от аргументов `dotnet run`, поэтому
            # разделитель скрипта (`local -Run X -- --urls …`) не переносится.
            $forwarded = @($RunArgument | Where-Object { $_ -ne "--" })

            if ($forwarded.Count -gt 0) {
                $dotnetArguments += @("--") + $forwarded
            }
        }

        $null = Invoke-MarsTool -FilePath "dotnet" -Arguments $dotnetArguments
        exit $LASTEXITCODE
    }
}
catch {
    Write-Failure $_.Exception.Message
    exit 1
}
finally {
    Pop-Location
}
