<#
.SYNOPSIS
    Сверка и пересборка файлов окружения `.env.development` / `.env.production`.

.DESCRIPTION
    Шаблоны `.env.development.example` и `.env.production.example` лежат в git и
    обновляются вместе с кодом. Реальные файлы `.env.development` и
    `.env.production` в git не попадают: в них секреты стенда. Отставший файл не
    ломает compose сразу — он поднимает стенд с пустым портом, а docker на пустом
    порту выдаёт случайный хост-порт. Снаружи это выглядит как работающий стенд.

    `Check` только читает и печатает имена ключей: отсутствующие, лишние и
    дубликаты. Он никогда не создаёт и не изменяет файлы. Если запустить его
    интерактивно, после отчёта скрипт предложит пересобрать расходящийся файл
    (или создать отсутствующий).

    `Sync` создаёт отсутствующий файл из шаблона. Существующий файл он
    пересобирает построчно по шаблону: комментарии, пустые строки и порядок
    ключей (а значит, и номера строк) остаются шаблонными, а значения берутся из
    реального файла. Ключи, которых в шаблоне нет, сохраняются и дописываются в
    конец под отдельным заголовком. Перед заменой делается `<файл>.bak`, запись
    идёт через временный файл и атомарную подмену.

    Значения не печатаются никогда: это секреты стенда. Наружу выходят только
    имена ключей, счётчики и имена файлов. Поэтому пересборка существующего
    файла требует явного `-Force`: в CI и в конвейере подтвердить её некому, и
    молчаливая перезапись секретов была бы худшим из возможных исходов.

    Алгоритм разбора и пересборки живёт в одном файле `scripts/env_sync.py`:
    обёртки PowerShell и bash ничего не разбирают сами, иначе две реализации
    разошлись бы молча.

.PARAMETER Action
    `Check` (по умолчанию) — только отчёт, без записи. `Sync` — создать или
    пересобрать файл.

.PARAMETER Env
    `dev`, `prod` или `all` (по умолчанию). `all` — обе среды по очереди.

.PARAMETER Force
    Разрешить пересборку уже существующего файла. Перед заменой всё равно
    делается `.bak`; значения сохраняются.

.EXAMPLE
    .\scripts\windows\env-sync.ps1
    Проверить оба файла окружения и, если они расходятся, предложить пересборку.

.EXAMPLE
    .\scripts\windows\env-sync.ps1 -Action Sync -Env dev -Force
    Пересобрать `.env.development` по шаблону, сохранив значения и сделав `.bak`.

.EXAMPLE
    .\scripts\windows\env-sync.ps1 -Action Check -Env prod
    Только проверить боевой файл; ничего не писать.
#>
[CmdletBinding()]
param(
    [ValidateSet("Check", "Sync")]
    [string]$Action = "Check",

    [ValidateSet("dev", "prod", "all")]
    [string]$Env = "all",

    [switch]$Force
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot "common.ps1")

$generator = Join-Path $script:MarsRoot "scripts\env_sync.py"

# Имена шаблона и реального файла для каждой среды. Значения не выводятся, но
# без этой таблицы обёртка повторяла бы имена файлов в трёх местах.
$environmentFile = @{
    dev  = @{ Template = ".env.development.example"; Target = ".env.development" }
    prod = @{ Template = ".env.production.example"; Target = ".env.production" }
}

$exitCode = 0

Push-Location $script:MarsRoot
try {
    $python = Get-MarsPythonCommand

    # Действие и среда спрашиваются только когда не заданы явно: скрипт зовут
    # из CI и из конвейера, и диалог ждал бы там нажатия клавиши вечно.
    if (-not $PSBoundParameters.ContainsKey("Action") -and (Test-MarsInteractive)) {
        $Action = Read-MarsChoice `
            -Prompt "Действие с файлами окружения" `
            -Option @("Check", "Sync") `
            -Default $Action
    }

    if (-not $PSBoundParameters.ContainsKey("Env") -and (Test-MarsInteractive)) {
        $Env = Read-MarsChoice `
            -Prompt "Окружение" `
            -Option @("dev", "prod", "all") `
            -Default $Env
    }

    # ValidateSet в PowerShell регистронезависим, а choices в Python — нет.
    # Без приведения `-Env Dev` прошёл бы проверку параметра и упал в Python.
    $Env = $Env.ToLowerInvariant()
    $selected = if ($Env -eq "all") { @("dev", "prod") } else { @($Env) }

    # Шаблоны проверяются до любого диалога и до любой записи. Для `all`
    # обязательны оба: иначе отсутствующий prod-шаблон обнаружился бы уже после
    # пересборки dev, и `-Env all` оказался бы частично применённым.
    $templatesPresent = $true

    foreach ($item in $selected) {
        $template = $environmentFile[$item].Template

        if (-not (Test-Path -LiteralPath (Join-Path $script:MarsRoot $template))) {
            $templatesPresent = $false
        }
    }

    if ($Action -eq "Check") {
        # Сначала отчёт по всем выбранным средам, затем — при интерактивном
        # запуске — предложения. Код Python-check теперь пофайловый: 0 значит
        # «этот файл в порядке», а не «шаблоны сошлись».
        $itemStatus = @{}

        foreach ($item in $selected) {
            $itemExit = Invoke-MarsTool `
                -FilePath $python `
                -Arguments @($generator, "check", "--root", ".", "--env", $item)
            $itemStatus[$item] = $itemExit

            if ($itemExit -ne 0) {
                $exitCode = 1
            }
        }

        if (Test-MarsInteractive) {
            if (-not $templatesPresent) {
                Write-Failure "Шаблон отсутствует: создание и пересборка отменены, файлы не тронуты."
                $exitCode = 1
            }
            else {
                foreach ($item in $selected) {
                    if ($itemStatus[$item] -eq 0) {
                        continue
                    }

                    $file = $environmentFile[$item].Target
                    $targetPath = Join-Path $script:MarsRoot $file

                    if (Test-Path -LiteralPath $targetPath) {
                        $rebuild = Read-MarsConfirm `
                            -Prompt "Пересоздать $file с сохранением значений?" `
                            -Message "Будет сделан .bak; значения сохранятся." `
                            -DefaultYes:$false

                        if (-not $rebuild) {
                            continue
                        }

                        $syncExit = Invoke-MarsTool `
                            -FilePath $python `
                            -Arguments @($generator, "sync", "--root", ".", "--env", $item, "--force")
                    }
                    else {
                        $create = Read-MarsConfirm `
                            -Prompt "Создать $file из шаблона?" `
                            -DefaultYes:$true

                        if (-not $create) {
                            continue
                        }

                        $syncExit = Invoke-MarsTool `
                            -FilePath $python `
                            -Arguments @($generator, "sync", "--root", ".", "--env", $item)
                    }

                    if ($syncExit -ne 0) {
                        $exitCode = 1
                    }
                }
            }
        }
    }
    else {
        # Preflight для `all` уже выполнен выше: при отсутствии любого шаблона
        # цикл записи не начинается и dev остаётся нетронутым.
        if (-not $templatesPresent) {
            Write-Failure "Шаблон отсутствует: окружение $Env не будет изменено."
            $exitCode = 1
        }
        else {
            foreach ($item in $selected) {
                $file = $environmentFile[$item].Target
                $targetPath = Join-Path $script:MarsRoot $file
                $applyForce = [bool]$Force

                if ((Test-Path -LiteralPath $targetPath) -and -not $applyForce) {
                    if (-not (Test-MarsInteractive)) {
                        throw (
                            "Файл $file уже существует. Передайте -Force, чтобы пересобрать его" +
                            " с сохранением значений: без этого env-sync не трогает секреты" +
                            " в CI и в конвейере."
                        )
                    }

                    $overwrite = Read-MarsConfirm `
                        -Prompt "Пересобрать $file?" `
                        -Message "Будет сделан .bak; значения сохранятся, комментарии и порядок строк возьмутся из шаблона." `
                        -DefaultYes:$false

                    if (-not $overwrite) {
                        continue
                    }

                    $applyForce = $true
                }

                $arguments = @($generator, "sync", "--root", ".", "--env", $item)

                if ($applyForce) {
                    $arguments += "--force"
                }

                $syncExit = Invoke-MarsTool -FilePath $python -Arguments $arguments

                if ($syncExit -ne 0) {
                    throw "env-sync sync завершился с кодом $syncExit."
                }
            }
        }
    }
}
finally {
    Pop-Location
}

exit $exitCode
