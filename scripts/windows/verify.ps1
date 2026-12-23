<#
.SYNOPSIS
    Гейт перед пушем: форматирование, правило типов, сборка Release, тесты, фронтенд.

.DESCRIPTION
    То, что `AGENTS.md` требует перед `git push`: зелёные
    `dotnet build MARS.slnx -c Release` и `dotnet test MARS.slnx`, плюс
    `dotnet csharpier format .` и проверка одного верхнеуровневого типа на
    C#-файл через общий Roslyn-анализатор. Скрипт существует не для красоты:
    локальный прогон — единственный, кто отличает «красный новый тест» от «красного
    сломанного соседнего проекта», а CI отличает только второе.

    Шаги выполняются по очереди и останавливают скрипт на первом падении:
    тесты на несобранном коде дают результат, который нельзя интерпретировать.
    В конце печатается таблица с временем каждого шага — она отвечает на
    вопрос «что именно столько и ждало».

    Скрипт не коммитит и не пушит: это гейт, а не действие над историей.

.PARAMETER Project
    Ограничить тесты подмножеством проектов. Полезно для быстрой итерации, но
    перед пуском гонять надо все.

.PARAMETER MaxClassViolationFiles
    Максимум файлов с нарушением правила классов, которые покажет анализатор.
    По умолчанию 20; значение 0 выводит все найденные файлы.

.PARAMETER Frontend
    Добавить шаг проверки клиента: типы и тесты обоих фронтендов. По умолчанию
    выключено — он медленный, а в CI всё равно гоняется отдельно.

.PARAMETER MaxParallel
    Сколько тестовых проектов гонять одновременно. По умолчанию 1: каждый проект
    с базой поднимает свой контейнер Testcontainers, и параллельный прогон на
    одной машине заканчивается сообщением «Foreground threads were left
    running, forcing process exit» при нуле красных тестов и коде 1. CI так не
    делает: там по одному проекту на задачу.

.EXAMPLE
    .\scripts\windows\verify.ps1
    Полный гейт перед пушем.

.EXAMPLE
    .\scripts\windows\verify.ps1 -Project MARS.Gateway.Tests -MaxParallel 4
    Быстрая итерация: формат, сборка и один проект тестов.

.EXAMPLE
    .\scripts\windows\verify.ps1 -Frontend
    Перед пушем, если менялся клиент.

.EXAMPLE
    .\scripts\windows\verify.ps1 -MaxClassViolationFiles 50
    Показать до 50 файлов с нарушением правила классов.

.EXAMPLE
    .\scripts\windows\verify.ps1 -MaxClassViolationFiles 0
    Показать все файлы с нарушением правила классов.
#>
[CmdletBinding()]
param(
    [string[]]$Project,

    [switch]$Frontend,

    [ValidateRange(1, 32)]
    [int]$MaxParallel = 1,

    [ValidateRange(0, 100000)]
    [int]$MaxClassViolationFiles = 20,

    [switch]$SkipFormatCheck
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot "common.ps1")

$results = @()

function Invoke-MarsGateStep {
    <#
    .SYNOPSIS
        Выполняет шаг гейта, запоминает время и код возврата.
    .DESCRIPTION
        Шаг, а не `powershell -File` поверх: отдельный процесс вернул бы наружу
        тот же код, но потерял бы вывод и разбор ошибки — а это ровно то, ради
        чего гейт нужен.

        Код берётся из $LASTEXITCODE, а не из факта вызова: вызванный скрипт
        внутри делает нативные команды и сам ничего не бросает, поэтому
        исключение поймает только нативный вызов мимо Invoke-MarsTool.

        Шаг получает MARS_NONINTERACTIVE=1: гейт уже спросил свои вопросы, и
        дочерний скрипт не должен переспрашивать то же самое на живом
        терминале. Значение родителя восстанавливается после шага.
    #>
    param(
        [Parameter(Mandatory)][string]$Name,
        [Parameter(Mandatory)][scriptblock]$Body
    )

    Write-Step $Name
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    $exit = 0
    $global:LASTEXITCODE = 0
    $previousNonInteractive = $env:MARS_NONINTERACTIVE

    try {
        $env:MARS_NONINTERACTIVE = "1"
        $null = & $Body

        if ($LASTEXITCODE -ne 0) {
            $exit = $LASTEXITCODE
            Write-Failure "$Name — код $exit"
        }
    }
    catch {
        Write-Failure $_.Exception.Message
        $exit = 1
    }
    finally {
        if ($null -eq $previousNonInteractive) {
            Remove-Item Env:MARS_NONINTERACTIVE -ErrorAction SilentlyContinue
        }
        else {
            $env:MARS_NONINTERACTIVE = $previousNonInteractive
        }
    }

    $watch.Stop()

    $script:results += [PSCustomObject]@{
        Step     = $Name
        Seconds  = [math]::Round($watch.Elapsed.TotalSeconds, 1)
        ExitCode = $exit
    }

    return $exit
}

function Get-MarsGateWarning {
    <#
    .SYNOPSIS
        Предупреждения о состоянии репозитория перед пушем.
    #>
    $notes = @()

    $branch = (& git rev-parse --abbrev-ref HEAD 2>$null)

    if ($LASTEXITCODE -eq 0 -and $branch -in @("main", "master")) {
        $notes += "Мы на '$branch'. Пушить в main нельзя: работа идёт в отдельной ветке и завершается PR."
    }

    $status = & git status --porcelain

    if ($status) {
        $notes += "В рабочем дереве есть незакоммиченные изменения — гейт проверит не то, что уедет в PR."
    }

    return $notes
}

function Complete-MarsGate {
    <#
    .SYNOPSIS
        Печатает итог уже выполненных шагов и возвращает результат гейта.
    #>
    Write-Step "Итог гейта"

    foreach ($row in $script:results) {
        $color = if ($row.ExitCode -eq 0) { "Green" } else { "Red" }
        $status = if ($row.ExitCode -eq 0) { "зелёный" } else { "КРАСНЫЙ" }

        Write-Host ("    {0,-34} {1,7} с  {2}" -f $row.Step, $row.Seconds, $status) -ForegroundColor $color
    }

    $failed = @($script:results | Where-Object { $_.ExitCode -ne 0 })

    if ($failed.Count -gt 0) {
        Write-Failure "Гейт не пройден: $(@($failed | ForEach-Object { $_.Step }) -join ', ')"
        return $false
    }

    return $true
}

Push-Location $script:MarsRoot
try {
    # Прогон спрашивается только при пустом вызове: скрипт зовут из CI, из
    # конвейера и из IDE, и диалог ждал бы там нажатия клавиши вечно.
    if ($PSBoundParameters.Count -eq 0 -and (Test-MarsInteractive)) {
        $scope = Read-MarsChoice `
            -Prompt "Прогон гейта" `
            -Option @(
                "Полный гейт (все проекты)|Формат, сборка и все тесты",
                "Один тестовый проект|Быстрая итерация по одному проекту"
            ) `
            -Default "Полный гейт (все проекты)"

        if ($scope -eq "Один тестовый проект") {
            # Отдельный массив с подписями: Get-MarsTestProject остаётся
            # источником имён, а описание нужно только диалогу.
            $projectOptions = @(
                Get-MarsTestProject | ForEach-Object { "$_|тестовый проект" }
            )

            $selected = Read-MarsChoice `
                -Prompt "Тестовый проект" `
                -Option $projectOptions `
                -AllowCustom

            $Project = @($selected)
        }

        if (Read-MarsConfirm -Prompt "Добавить проверку фронтенда?" -DefaultYes:$false) {
            $Frontend = $true
        }
    }

    Assert-MarsCommand -Name "dotnet" -Hint "Нужен .NET SDK, указанный в global.json."
    Assert-MarsCommand -Name "git" -Hint "Нужен git: гейт сверяет ветку и состояние дерева."

    Write-Step "Состояние репозитория"

    foreach ($note in (Get-MarsGateWarning)) {
        Write-Note $note
    }

    $formatScript = Join-Path $PSScriptRoot "format.ps1"
    $buildScript = Join-Path $PSScriptRoot "build.ps1"
    $testScript = Join-Path $PSScriptRoot "test.ps1"
    $frontendScript = Join-Path $PSScriptRoot "frontend.ps1"
    $devVolumesScript = Join-Path $PSScriptRoot "check-dev-volumes.ps1"
    $singleClassPerFileProject = Join-Path $script:MarsRoot (
        ".github\tools\SingleClassPerFile\SingleClassPerFile.csproj"
    )
    $duplicateTypeNamesProject = Join-Path $script:MarsRoot (
        ".github\tools\DuplicateTypeNames\DuplicateTypeNames.csproj"
    )
    $constantsConformanceProject = Join-Path $script:MarsRoot (
        ".github\tools\ConstantsConformance\ConstantsConformance.csproj"
    )

    # Шаги идут по очереди и каждый следующий имеет смысл только после
    # предыдущего: тесты на красной сборке не проверяют ничего, а фронтенд на
    # непроверенном бэкенде — тоже.
    if (-not $SkipFormatCheck) {
        $formatExit = Invoke-MarsGateStep -Name "Форматирование (CSharpier check)" -Body {
            & $formatScript -Action Check
        }

        if ($formatExit -ne 0) {
            Write-Note "Поправить: .\scripts\windows\format.ps1"
        }
    }

    $classCheckExit = Invoke-MarsGateStep -Name "Один верхнеуровневый тип на C# файл" -Body {
        $analyzerArguments = @(
            "run",
            "--project",
            $singleClassPerFileProject,
            "--configuration",
            "Release",
            "--",
            "--all",
            "--max-files",
            $MaxClassViolationFiles
        )
        & dotnet @analyzerArguments
    }

    if ($classCheckExit -ne 0) {
        Write-Note "Поправить объявления типов: .github/tools/SingleClassPerFile"
        $null = Complete-MarsGate
        exit $classCheckExit
    }

    $duplicateCheckExit = Invoke-MarsGateStep -Name "Дубликаты имён моделей и контрактов" -Body {
        $analyzerArguments = @(
            "run",
            "--project",
            $duplicateTypeNamesProject,
            "--configuration",
            "Release",
            "--",
            "--all",
            "--max-files",
            $MaxClassViolationFiles
        )
        & dotnet @analyzerArguments
    }

    if ($duplicateCheckExit -ne 0) {
        Write-Note "Поправить дубликаты имён: .github/tools/DuplicateTypeNames"
        $null = Complete-MarsGate
        exit $duplicateCheckExit
    }

    $constantsCheckExit = Invoke-MarsGateStep -Name "Константы в MARS.Shared.Constants" -Body {
        $analyzerArguments = @(
            "run",
            "--project",
            $constantsConformanceProject,
            "--configuration",
            "Release",
            "--",
            "--all",
            "--max-files",
            $MaxClassViolationFiles
        )
        & dotnet @analyzerArguments
    }

    if ($constantsCheckExit -ne 0) {
        Write-Note "Перенести константы: .github/tools/ConstantsConformance"
        $null = Complete-MarsGate
        exit $constantsCheckExit
    }

    $devVolumesExit = Invoke-MarsGateStep -Name "Dev compose prebuilt-инвариант" -Body {
        & $devVolumesScript
    }

    if ($devVolumesExit -ne 0) {
        Write-Note "Поправить: .\scripts\windows\check-dev-volumes.ps1 (и docker-compose.dev.yml / Dockerfile)"
        $null = Complete-MarsGate
        exit $devVolumesExit
    }

    $buildExit = Invoke-MarsGateStep -Name "Сборка Release" -Body {
        & $buildScript -Action Build
    }

    if ($buildExit -eq 0) {
        $contractsExit = Invoke-MarsGateStep -Name "Контракты Alerts (ClientUi)" -Body {
            & (Join-Path $PSScriptRoot "check-contracts.ps1")
        }

        if ($contractsExit -ne 0) {
            Write-Note "Поправить: .\scripts\windows\generate-contracts.ps1"
            $null = Complete-MarsGate
            exit $contractsExit
        }

        $testArguments = @{ MaxParallel = $MaxParallel }

        if ($Project -and $Project.Count -gt 0) {
            $testArguments["Project"] = $Project
        }

        $null = Invoke-MarsGateStep -Name "Тесты" -Body {
            & $testScript @testArguments
        }
    }

    if ($Frontend) {
        $null = Invoke-MarsGateStep -Name "Клиент (типы и тесты)" -Body {
            & $frontendScript -Action Check
        }
    }

    if (-not (Complete-MarsGate)) {
        exit 1
    }

    Write-Success "Гейт пройден — можно коммитить и пушить в свою ветку."

    # Явный ноль, а не «последний код был нулевым»: pr.ps1 судит о гейте по коду
    # возврата процесса, и забытый exit оставил бы решение зависеть от того, чем
    # закончилась последняя нативная команда внутри шагов.
    exit 0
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
