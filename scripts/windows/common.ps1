<#
.SYNOPSIS
    Общие помощники скриптов scripts/windows.

.DESCRIPTION
    Файл только подключается (dot-source), выполнения на верхнем уровне у него
    нет: все команды здесь — функции плюс вычисление корня репозитория.

    Общее у всех скриптов одно: корень ищется вверх по дереву от каталога
    скрипта, а не берётся из текущего каталога. Скрипты зовут и из корня, и из
    IDE, и из произвольного места, а путь, зашитый в скрипт, сломался бы при
    первом же клоне у другого человека.

    Ещё одно: скрипты опираются на PowerShell 5.1 — версию, которая стоит в
    Windows из коробки и в Windows Server 2016/2019, где PowerShell 7 может и не
    быть. Поэтому здесь нет тернарных выражений `? :`, нет `??`, нет
    `ConvertFrom-Json -AsHashtable` и нет `Join-String`.

.NOTES
    Источник правды по составу репозитория — сам репозиторий: тестовые проекты
    берутся из каталога `tests/`, образы для публикации — из матрицы
    `release-microservices.yml`. Второй список в скрипте разошёлся бы с первым
    при первом же добавлении сервиса, и расхождение было бы молчаливым.
#>

Set-StrictMode -Version Latest

# --- Корень репозитория ----------------------------------------------------

function Find-MarsRepositoryRoot {
    <#
    .SYNOPSIS
        Ищет корень репозитория вверх по дереву от каталога скрипта.
    #>
    $directory = Get-Item -LiteralPath $PSScriptRoot

    while ($null -ne $directory) {
        if (Test-Path -LiteralPath (Join-Path $directory.FullName "MARS.slnx")) {
            return $directory.FullName
        }

        $directory = $directory.Parent
    }

    throw (
        "Корень репозитория не найден вверх по дереву от $PSScriptRoot." +
        " Ожидался файл MARS.slnx — скрипт лежит вне дерева исходников."
    )
}

$script:MarsRoot = Find-MarsRepositoryRoot

# --- Вывод -----------------------------------------------------------------

function Write-Step {
    param([Parameter(Mandatory)][string]$Message)
    Write-Host ""
    Write-Host "==> $Message" -ForegroundColor Cyan
}

function Write-Info {
    param([Parameter(Mandatory)][string]$Message)
    Write-Host "    $Message" -ForegroundColor DarkGray
}

function Write-Success {
    param([Parameter(Mandatory)][string]$Message)
    Write-Host "    $Message" -ForegroundColor Green
}

function Write-Note {
    param([Parameter(Mandatory)][string]$Message)
    Write-Host "    ! $Message" -ForegroundColor Yellow
}

function Write-Failure {
    param([Parameter(Mandatory)][string]$Message)
    Write-Host "    x $Message" -ForegroundColor Red
}

# --- Внешние команды -------------------------------------------------------

function Assert-MarsCommand {
    <#
    .SYNOPSIS
        Проверяет, что команда есть в PATH, и объясняет, что доставить.
    #>
    param(
        [Parameter(Mandatory)][string]$Name,
        [string]$Hint
    )

    if ($null -ne (Get-Command -Name $Name -CommandType Application -ErrorAction SilentlyContinue)) {
        return
    }

    $message = "Команда '$Name' не найдена в PATH."
    if ($Hint) {
        $message = "$message $Hint"
    }

    throw $message
}

function Invoke-MarsTool {
    <#
    .SYNOPSIS
        Запускает внешнюю программу, печатает её вывод и возвращает код возврата.
    .DESCRIPTION
        Обёртка нужна из-за PowerShell 5.1: при $ErrorActionPreference = "Stop"
        любой вывод нативной программы в stderr превращается в terminating
        NativeCommandError. `dotnet ef` и `coverage-gate.py` пишут в stderr
        осмысленные сообщения, и скрипт падал бы на них раньше, чем показал
        причину, — то есть ровно там, где его помощь нужнее всего.
    #>
    param(
        [Parameter(Mandatory)][string]$FilePath,
        [string[]]$Arguments = @()
    )

    $previous = $ErrorActionPreference
    $ErrorActionPreference = "Continue"

    try {
        & $FilePath @Arguments 2>&1 | ForEach-Object { Write-Host $_ }
        return $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }
}

function Invoke-MarsToolOrFail {
    <#
    .SYNOPSIS
        Запускает внешнюю программу и обрывает скрипт на ненулевом коде.
    #>
    param(
        [Parameter(Mandatory)][string]$FilePath,
        [string[]]$Arguments = @(),
        [Parameter(Mandatory)][string]$Description
    )

    $exit = Invoke-MarsTool -FilePath $FilePath -Arguments $Arguments

    if ($exit -ne 0) {
        throw "$Description не удалась (код $exit)."
    }

    return $exit
}

# --- Состав репозитория ----------------------------------------------------

function Get-MarsTestProject {
    <#
    .SYNOPSIS
        Имена тестовых проектов из tests/, у которых есть .csproj.
    .DESCRIPTION
        Источник правды — каталог `tests/`, а не матрица `ci.yml`: проект,
        забытый в матрице, выпал бы и из списка, и это было бы не видно.

        MARS.ClientUi.Tests исключается: это навигационные тесты клиента на
        Playwright, им нужен поднятый стенд и образ с браузерами. Локально они
        гоняются через `e2e.ps1`, в матрицу `tests` в ci.yml они тоже не входят.
    #>
    $root = Join-Path $script:MarsRoot "tests"
    $excluded = @("MARS.ClientUi.Tests")

    $projects = @(
        Get-ChildItem -LiteralPath $root -Directory |
            Where-Object { $_.Name.EndsWith(".Tests") } |
            Where-Object { $_.Name -notin $excluded } |
            Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName ($_.Name + ".csproj")) } |
            ForEach-Object { $_.Name } |
            Sort-Object
    )

    if ($projects.Count -eq 0) {
        throw "В tests/ не найдено ни одного тестового проекта. Проверьте корень: $root"
    }

    return $projects
}

function Resolve-MarsTestProject {
    <#
    .SYNOPSIS
        Проверяет, что запрошенные тестовые проекты существуют, и возвращает их.
    #>
    param([Parameter(Mandatory)][string[]]$Name)

    $available = Get-MarsTestProject

    foreach ($item in $Name) {
        if ($available -notcontains $item) {
            throw (
                "Нет такого тестового проекта: $item. Доступны: $($available -join ', ')" +
                " (MARS.ClientUi.Tests гоняет e2e.ps1 — ему нужен стенд)."
            )
        }
    }

    return @($Name)
}

function Resolve-MarsProjectFile {
    <#
    .SYNOPSIS
        Ищет .csproj по имени каталога в src/ и tests/.
    .DESCRIPTION
        Службы в src/ и тесты в tests/ называются одинаково (`MARS.Gateway` и
        `MARS.Gateway.Tests`), поэтому достаточно отброшенных `.Tests` и
        совпадения по имени каталога. Путь принимается и явно — на случай
        нестандартного расположения.
    #>
    param([Parameter(Mandatory)][string]$Name)

    if ($Name.EndsWith(".csproj")) {
        $explicit = if ([System.IO.Path]::IsPathRooted($Name)) {
            $Name
        }
        else {
            Join-Path $script:MarsRoot $Name
        }

        if (-not (Test-Path -LiteralPath $explicit)) {
            throw "Файл проекта не найден: $explicit"
        }

        return (Resolve-Path -LiteralPath $explicit).Path
    }

    $candidate = Join-Path $script:MarsRoot "src\$Name\$Name.csproj"

    if (-not (Test-Path -LiteralPath $candidate)) {
        $testCandidate = Join-Path $script:MarsRoot "tests\$Name\$Name.csproj"

        if (Test-Path -LiteralPath $testCandidate) {
            return (Resolve-Path -LiteralPath $testCandidate).Path
        }

        throw (
            "Проект '$Name' не найден. Ожидался src\$Name\$Name.csproj." +
            " Имя указывается без пути и без .csproj."
        )
    }

    return (Resolve-Path -LiteralPath $candidate).Path
}

function Get-MarsReleaseService {
    <#
    .SYNOPSIS
        Матрица публикации образов, прочитанная из release-microservices.yml.
    .DESCRIPTION
        Список намеренно не зашит в скрипт. Матрица workflow — единственное
        место, где решено, какие образы публикуются: состав образов совпадает
        с набором сервисов, у которых в docker-compose.yml есть build, в том
        числе videos365. Зашитый в скрипт список однажды опубликовал бы лишний
        образ или, что хуже, промолчал бы про забытый.
    #>
    $workflow = Join-Path $script:MarsRoot ".github\workflows\release-microservices.yml"

    if (-not (Test-Path -LiteralPath $workflow)) {
        throw "Не найден workflow публикации: $workflow"
    }

    $services = @()
    $current = $null

    foreach ($line in (Get-Content -LiteralPath $workflow)) {
        if ($line -match '^\s*-\s*service:\s*(?<value>\S+)\s*$') {
            if ($null -ne $current) {
                $services += New-MarsReleaseServiceObject -Row $current
            }

            $current = [ordered]@{
                Service    = $Matches["value"]
                Project    = ""
                Dockerfile = "Dockerfile"
            }
        }
        elseif ($null -ne $current -and $line -match '^\s+project:\s*(?<value>\S+)\s*$') {
            $current["Project"] = $Matches["value"]
        }
        elseif ($null -ne $current -and $line -match '^\s+dockerfile:\s*(?<value>\S+)\s*$') {
            $current["Dockerfile"] = $Matches["value"]
        }
    }

    if ($null -ne $current) {
        $services += New-MarsReleaseServiceObject -Row $current
    }

    if ($services.Count -eq 0) {
        throw "В release-microservices.yml не найдено ни одной строки матрицы publish."
    }

    return $services
}

function New-MarsReleaseServiceObject {
    param([Parameter(Mandatory)]$Row)

    if ([string]::IsNullOrWhiteSpace($Row["Project"])) {
        throw "Строка матрицы '$($Row['Service'])' не объявляет project."
    }

    return [PSCustomObject]@{
        Service    = $Row["Service"]
        Project    = $Row["Project"]
        Dockerfile = $Row["Dockerfile"]
        Context    = "."
        DockerfilePath = "src/$($Row['Project'])/$($Row['Dockerfile'])"
    }
}

function Select-MarsReleaseService {
    <#
    .SYNOPSIS
        Отбирает строки матрицы публикации по имени сервиса.
    .DESCRIPTION
        Пустой список означает «все сервисы»: полный набор образов собирается
        одной командой, а перечислять 15 имён вручную — источник опечаток.
    #>
    param([string[]]$Service)

    $all = @(Get-MarsReleaseService)
    $names = @($all | ForEach-Object { $_.Service })

    if (-not $Service -or $Service.Count -eq 0) {
        return $all
    }

    $unknown = @($Service | Where-Object { $names -notcontains $_ })

    if ($unknown) {
        throw (
            "В матрице публикации нет сервиса: $($unknown -join ', ')." +
            " Доступны: $($names -join ', ')"
        )
    }

    return @($all | Where-Object { $_.Service -in $Service })
}

function Show-MarsReleaseService {
    <#
    .SYNOPSIS
        Печатает матрицу публикации: имя образа, каталог с Dockerfile, сам Dockerfile.
    #>
    foreach ($item in (Get-MarsReleaseService)) {
        Write-Info ("{0,-16} {1,-24} {2}" -f $item.Service, $item.Project, $item.Dockerfile)
    }
}

# --- Поиск по файлам -------------------------------------------------------

# Каталоги, которые не обходятся никогда: там лежат копии исходников и
# артефакты, а совпадение в них ничего не значит. Список вынесен в переменную,
# а не в регулярку на совпадениях, потому что обход дороже проверки: с
# node_modules и .git репозиторий проходится минутами.
$script:MarsSkipDirectory = @(
    "obj", "bin", "node_modules", ".git", ".opencode", ".mimocode", ".vs",
    ".vscode", ".idea", ".yarn", "TestResults", "coverage-local",
    "coverage-report", "graphify-out", "dist", "ui-dist", "secrets", "publish"
)

function Test-MarsFilePattern {
    <#
    .SYNOPSIS
        Совпадает ли имя файла хотя бы с одним шаблоном (`*.cs`, `Dockerfile`).
    #>
    param(
        [Parameter(Mandatory)][string]$Name,
        [Parameter(Mandatory)][string[]]$Pattern
    )

    foreach ($item in $Pattern) {
        if ($Name -like $item) {
            return $true
        }
    }

    return $false
}

function Get-MarsBuildableService {
    <#
    .SYNOPSIS
        Сервисы compose, у которых есть build-контекст.
    .DESCRIPTION
        Список берётся из `docker compose config --format json`, а не из grep по
        YAML: compose сам знает, какие службы собираются, а какие тянутся
        готовым образом (postgres, rabbitmq, loki и прочая инфраструктура).
    #>
    param(
        [Parameter(Mandatory = $true)][string[]]$ComposeArgument
    )

    $raw = & docker @ComposeArgument config --format json

    if ($LASTEXITCODE -ne 0) {
        throw "docker compose config --format json завершился с ошибкой."
    }

    $config = $raw | ConvertFrom-Json
    $names = @(
        $config.services.PSObject.Properties |
            Where-Object { $_.Value.PSObject.Properties.Name -contains 'build' } |
            ForEach-Object { $_.Name }
    )

    return $names
}

function Get-MarsComposeBuildPlan {
    <#
    .SYNOPSIS
        План сборки сервисов: имя образа и хэш входов Dockerfile.
    .DESCRIPTION
        Хэш считает общий scripts/docker_inputs.py по COPY-входам Dockerfile,
        .dockerignore и build-секции compose. Если посчитать не удалось, возвращается
        пустой список: сборка пойдёт без пропуска, а не молча со старым образом.
    #>
    param(
        [Parameter(Mandatory = $true)][string[]]$ComposeArgument,
        [string[]]$Service
    )

    $python = $null

    try {
        $python = Get-MarsPythonCommand
    }
    catch {
        return @()
    }

    $helper = Join-Path $script:MarsRoot "scripts\docker_inputs.py"
    $raw = & $python $helper plan --root $script:MarsRoot -- @ComposeArgument 2>$null

    if ($LASTEXITCODE -ne 0) {
        return @()
    }

    $items = @()

    foreach ($line in @($raw)) {
        if ([string]::IsNullOrWhiteSpace($line)) {
            continue
        }

        $parts = $line -split "`t"
        if ($parts.Count -lt 3) {
            continue
        }

        $item = [pscustomobject]@{
            Service = $parts[0]
            Image   = $parts[1]
            Hash    = $parts[2]
        }

        if (-not $Service -or $Service.Count -eq 0 -or $Service -contains $item.Service) {
            $items += $item
        }
    }

    return $items
}

function Get-MarsComposeBuildArgument {
    <#
    .SYNOPSIS
        Аргументы сборки образов; прокси подставляется, если он задан.
    .DESCRIPTION
        `MARS_BUILD_PROXY_URL` (например http://host.docker.internal:7890)
        пробрасывается в оба регистра: apt и git читают нижний (http_proxy),
        .NET и NuGet - верхний (HTTP_PROXY). Без него сборка идёт напрямую.
    #>
    $proxy = $env:MARS_BUILD_PROXY_URL

    if ([string]::IsNullOrWhiteSpace($proxy)) {
        return @()
    }

    return @(
        "--build-arg", "HTTP_PROXY=$proxy"
        "--build-arg", "HTTPS_PROXY=$proxy"
        "--build-arg", "http_proxy=$proxy"
        "--build-arg", "https_proxy=$proxy"
        "--build-arg", "NO_PROXY=127.0.0.1,localhost,::1"
        "--build-arg", "no_proxy=127.0.0.1,localhost,::1"
    )
}

function Invoke-MarsComposeBuildSequential {
    <#
    .SYNOPSIS
        Собирает образы по одному сервису за раз.
    .DESCRIPTION
        `docker compose up --build` (и `compose build` без имени) запускает bake:
        все сборки идут параллельно, и Docker Desktop на этом стенде не
        укладывается в собственный дедлайн BuildKit:

            target obs: failed to solve: Internal: context deadline exceeded

        Компиляция при этом успешна ("0 Error(s)"), падает только доставка
        результата в образ. Поштучная сборка того же набора проходит; цена -
        последовательность. Порядок - порядок `config --format json`.

        `MARS_COMPOSE_DRY_RUN=1` печатает команды вместо выполнения.

        Неизменённые образы пропускаются: хэш входов передаётся меткой
        `mars.build.inputs`, и если образ уже содержит тот же хэш, `compose build`
        не запускается. `-Force` собирает выбранные сервисы всегда.
    #>
    param(
        [Parameter(Mandatory = $true)][string[]]$ComposeArgument,
        [string[]]$Service,
        [switch]$Force
    )

    $targets = @()

    if ($Service -and $Service.Count -gt 0) {
        $targets = @($Service)
    }
    else {
        $targets = @(Get-MarsBuildableService -ComposeArgument $ComposeArgument)
    }

    if ($targets.Count -eq 0) {
        Write-Note "Собирать нечего: ни у одной службы нет build-контекста."
        return
    }

    $dryRun = $env:MARS_COMPOSE_DRY_RUN -eq "1"
    $baseBuildArgument = @("build") + @(Get-MarsComposeBuildArgument)
    $plan = @{}

    if (-not $dryRun) {
        foreach ($item in @(Get-MarsComposeBuildPlan -ComposeArgument $ComposeArgument -Service $targets)) {
            $plan[$item.Service] = $item
        }
    }

    $index = 0

    foreach ($serviceName in $targets) {
        $index++

        $servicePlan = $null
        if ($plan.ContainsKey($serviceName)) {
            $servicePlan = $plan[$serviceName]
        }

        $hash = if ($null -ne $servicePlan) { [string]$servicePlan.Hash } else { "" }
        $image = if ($null -ne $servicePlan) { [string]$servicePlan.Image } else { "" }

        if ($dryRun) {
            Write-Info ("Сборка " + $index + "/" + $targets.Count + ": " + $serviceName)
            Write-Host ("docker " + (($ComposeArgument + $baseBuildArgument + @($serviceName)) -join " "))
            continue
        }

        if (-not $Force -and
            -not [string]::IsNullOrWhiteSpace($hash) -and
            -not [string]::IsNullOrWhiteSpace($image)) {
            $labelsJson = & docker image inspect $image --format '{{json .Config.Labels}}' 2>$null
            $label = ""

            if ($LASTEXITCODE -eq 0 -and -not [string]::IsNullOrWhiteSpace($labelsJson)) {
                try {
                    $labels = $labelsJson | ConvertFrom-Json
                    if ($null -ne $labels) {
                        $property = $labels.PSObject.Properties["mars.build.inputs"]
                        if ($null -ne $property) {
                            $label = [string]$property.Value
                        }
                    }
                }
                catch {
                    $label = ""
                }
            }

            if ($label -eq $hash) {
                Write-Info ("Сборка " + $index + "/" + $targets.Count + ": " + $serviceName + " — актуален, пропуск")
                continue
            }
        }

        Write-Info ("Сборка " + $index + "/" + $targets.Count + ": " + $serviceName)

        $buildArgument = @($baseBuildArgument)

        if (-not [string]::IsNullOrWhiteSpace($hash)) {
            $buildArgument += @("--build-arg", "MARS_BUILD_INPUTS_HASH=$hash")
        }

        & docker @ComposeArgument @buildArgument $serviceName

        if ($LASTEXITCODE -ne 0) {
            throw "docker compose build $serviceName завершился с ошибкой; остальные образы не собирались. Причина чаще всего в логах выше: дедлайн BuildKit или недоступный NuGet."
        }
    }
}

function Get-MarsSearchFile {
    <#
    .SYNOPSIS
        Файлы дерева подходящих каталогов и расширений.
    .DESCRIPTION
        Обход свой, а не `Get-ChildItem -Recurse`: у того нет исключения
        каталогов из рекурсии, `-Exclude` отфильтровывает найденное, а не
        не спускается. То есть весь node_modules и .git обходятся и замедляют
        каждый вызов в разы.

        Точки соединения и симлинки пропускаются: рекурсия по ним зацикливается
        на Windows (`C:\Users\...\AppData\Local` внутри дерева узла), и поиск
        не заканчивается никогда.
    #>
    param(
        [string]$Root = ".",
        [string[]]$Include = @("*")
    )

    $files = [System.Collections.Generic.List[System.IO.FileInfo]]::new()
    $pending = [System.Collections.Generic.Stack[string]]::new()
    $pending.Push((Get-Item -LiteralPath $Root).FullName)

    while ($pending.Count -gt 0) {
        $directory = $pending.Pop()

        # Каталог мог исчезнуть между обходом и чтением — это не повод падать.
        $entries = @(Get-ChildItem -LiteralPath $directory -Force -ErrorAction SilentlyContinue)

        foreach ($entry in $entries) {
            if ($entry.PSIsContainer) {
                if ($script:MarsSkipDirectory -contains $entry.Name) {
                    continue
                }

                if (($entry.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
                    continue
                }

                $pending.Push($entry.FullName)
                continue
            }

            if (Test-MarsFilePattern -Name $entry.Name -Pattern $Include) {
                $files.Add($entry)
            }
        }
    }

    return $files
}

function Get-MarsComposeArgument {
    <#
    .SYNOPSIS
        Аргументы `docker compose --env-file … -f …` для одного режима стенда.
    .DESCRIPTION
        Режим — именованный, а не набор независимых переключателей: файл окружения
        и compose-файлы выбираются одним значением. Это не совпадение: в
        `docker-compose.dev.yml` стоит ASPNETCORE_ENVIRONMENT=Development (сервисы
        читают appsettings.Development.json), а в `docker-compose.yml` — Production.
        Секреты среды обязаны соответствовать той же среде, поэтому отдельного
        переключателя профиля здесь нет: разъехаться могут только два переключателя
        подряд, а он один.

        `--env-file` обязателен: compose сам читает дефолтный `.env`, которого в
        репозитории больше нет, молча взял бы значения по умолчанию из
        `${ПЕРЕМЕННАЯ:-}` и поднял стенд на пустых паролях.

        `Local` — боевой файл из исходников; `Dev` — dev-entrypoint (база через
        `include`); `E2e` — entrypoint сквозных тестов (client-ui из артефакта и
        RabbitMQ на 5672); `Release` — entrypoint опубликованных образов GHCR.
        Каждый режим — ровно один `-f`: entrypoint сам подключает базу, поэтому
        цепочка оверрайдов не может разъехаться.
    #>
    param(
        [ValidateSet("Local", "Dev", "E2e", "Release")]
        [string]$Mode = "Local"
    )

    $environment = if ($Mode -eq "Dev") { ".env.development" } else { ".env.production" }

    $files = switch ($Mode) {
        "Dev" { @("docker-compose.dev.yml") }
        "E2e" { @("docker-compose.e2e.yml") }
        "Release" { @("docker-compose.release.yml") }
        default { @("docker-compose.yml") }
    }

    $arguments = @("--env-file", $environment)

    foreach ($file in $files) {
        $arguments += @("-f", $file)
    }

    return $arguments
}

# --- Автостарт инфраструктуры (локальная отладка) ---------------------------

# Что поднимать сервису, запущенному НА ХОСТЕ, если инфраструктуры нет. Значения
# повторяют Dev__InfraServices/Dev__InfraBackgroundServices из
# scripts/local-launch.conf: там их читает C#-бутстрап (DevInfrastructureStarter),
# а здесь — `local -Run`. Расхождение ловит тест, а не глаз.
#
# База и брокер блокирующие: без них сервис не стартует (миграции ждут базу ~50 с
# и падают). Наблюдаемость — фоном: недоступный образ Grafana не должен срывать
# запуск сервиса.
$script:MarsInfraServices = @("postgres", "rabbitmq")
$script:MarsInfraBackgroundServices = @("tempo", "prometheus", "grafana", "loki", "alloy", "alertmanager")
$script:MarsInfraWaitTimeout = 600

function ConvertTo-MarsProcessArgument {
    <#
    .SYNOPSIS
        Превращает один аргумент в элемент командной строки Windows.
    .DESCRIPTION
        System.Diagnostics.Process получает одну строку, а не список аргументов:
        `ArgumentList` есть только в .NET Core. Аргументы здесь — флаги и имена
        сервисов, но путь к env-файлу может прийти с пробелом, поэтому нужны
        кавычки и экранирование, а не голый `join " "`.
    #>
    param([Parameter(Mandatory = $true)][AllowEmptyString()][string]$Value)

    if ($Value.Length -eq 0) {
        return '""'
    }

    if ($Value -notmatch '[\s"]') {
        return $Value
    }

    $escaped = $Value -replace '(\\*)"', '$1$1\"'
    $escaped = $escaped -replace '(\\+)$', '$1$1'

    return '"' + $escaped + '"'
}

function Start-MarsComposeProcess {
    <#
    .SYNOPSIS
        Запускает `docker compose …` отдельным процессом с общей консолью.
    .DESCRIPTION
        Вывод `up` (прогресс pull, предупреждения compose) должен идти
        пользователю вживую, как у обычного вызова `& docker`. Поэтому процесс
        стартует без перенаправления потоков: он пишет в ту же консоль, а
        вызывающий скрипт остаётся свободным и может следить за контейнерами.

        CreateProcess (`UseShellExecute = $false`) запускает только исполняемые
        файлы, а `docker` бывает и пакетной обёрткой: такой запускается через
        `cmd.exe`, иначе молча взялся бы первый `docker.exe` из PATH.
    #>
    param([Parameter(Mandatory = $true)][string[]]$Argument)

    $line = (@($Argument | ForEach-Object { ConvertTo-MarsProcessArgument -Value $_ }) -join " ")
    $command = Get-Command -Name "docker" -CommandType Application -ErrorAction Stop |
        Select-Object -First 1

    $startInfo = New-Object System.Diagnostics.ProcessStartInfo
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $false

    if ($command.Source -match '\.(cmd|bat)$') {
        $startInfo.FileName = $env:ComSpec
        $startInfo.Arguments = '/c ""' + $command.Source + '" ' + $line + '"'
    }
    else {
        $startInfo.FileName = $command.Source
        $startInfo.Arguments = $line
    }

    $process = [System.Diagnostics.Process]::Start($startInfo)

    # Дескриптор читается сразу: PowerShell 5.1 не кэширует его у процесса, и
    # .ExitCode позже недоступен (та же ловушка, что в test.ps1).
    $null = $process.Handle

    return $process
}

function Invoke-MarsComposeQuery {
    <#
    .SYNOPSIS
        Выполняет служебный запрос `docker compose …` и возвращает вывод и код.
    .DESCRIPTION
        `ps` и `logs` — не тот вывод, ради которого стоит валить скрипт: при
        `$ErrorActionPreference = "Stop"` stderr нативной программы превращается
        в terminating ошибку (см. Invoke-MarsTool), а неподдерживаемый флаг
        старого compose — в падение диагностики вместо её вывода. Поэтому код
        возврата собирается отдельно, а ошибка запуска даёт пустой результат.
    #>
    param([Parameter(Mandatory = $true)][string[]]$Argument)

    $previous = $ErrorActionPreference
    $ErrorActionPreference = "Continue"

    try {
        $output = @(& docker @Argument 2>&1 | ForEach-Object { "$_" })
        $exit = $LASTEXITCODE
    }
    catch {
        return [pscustomobject]@{ Output = @(); ExitCode = -1 }
    }
    finally {
        $ErrorActionPreference = $previous
    }

    return [pscustomobject]@{ Output = $output; ExitCode = $exit }
}

function Get-MarsComposeContainerBaseline {
    <#
    .SYNOPSIS
        ID контейнеров проекта до запуска волны: сервис → ID.
    .DESCRIPTION
        `docker compose ps -a --format "{{.Service}}={{.ID}}"` даёт снимок до
        `up`. Он нужен, чтобы отличить контейнер, пересозданный этой волной, от
        старого: если прошлый деплой оставил сервис в цикле перезапуска, первый
        же опрос иначе принял бы чужую аварию за новую и снял `up` раньше, чем
        compose успел пересоздать контейнер.

        `-a` обязателен: без него `ps` показывает только работающие контейнеры, а
        перезапускающийся в это состояние не попадает. Проверено на живом
        краш-лупе (`Restarting (139)`, RestartCount=7): без `-a` вывод пуст при
        коде 0.

        Недоступный снимок возвращает пустоту — вызывающий тогда сравнивает
        только состояние, как до появления baseline: лучше сработать на старом
        контейнере, чем не сработать вовсе.
    #>
    param([Parameter(Mandatory = $true)][string[]]$ComposeArgument)

    $query = @($ComposeArgument) + @("ps", "-a", "--format", "{{.Service}}={{.ID}}")
    $result = Invoke-MarsComposeQuery -Argument $query

    if ($result.ExitCode -ne 0) {
        return
    }

    $baseline = @{}

    foreach ($line in $result.Output) {
        $parts = "$line".Trim() -split '=', 2

        if ($parts.Count -ne 2) {
            continue
        }

        $name = $parts[0].Trim()

        if ($name.Length -eq 0) {
            continue
        }

        $baseline[$name] = $parts[1].Trim()
    }

    return $baseline
}

function Get-MarsComposeContainerState {
    <#
    .SYNOPSIS
        ID и состояние контейнеров волны одним запросом: сервис → { Id; State }.
    .DESCRIPTION
        `docker compose ps -a --format "{{.Service}}={{.ID}}={{.State}}"`. ID
        сравнивается со снимком до волны, состояние — с `restarting`; оба поля
        должны прийти из одного ответа, иначе сравнение разъедется по времени.
        Сервисы вне волны отбрасываются здесь же.
    #>
    param(
        [Parameter(Mandatory = $true)][string[]]$ComposeArgument,
        [Parameter(Mandatory = $true)][string[]]$Service
    )

    $query = @($ComposeArgument) + @("ps", "-a", "--format", "{{.Service}}={{.ID}}={{.State}}")
    $result = Invoke-MarsComposeQuery -Argument $query
    $snapshot = @{}

    if ($result.ExitCode -ne 0) {
        return $snapshot
    }

    foreach ($line in $result.Output) {
        $parts = "$line".Trim() -split '=', 3

        if ($parts.Count -ne 3) {
            continue
        }

        $name = $parts[0].Trim()

        if ($name.Length -eq 0 -or $Service -notcontains $name) {
            continue
        }

        $snapshot[$name] = [pscustomobject]@{
            Id    = $parts[1].Trim()
            State = $parts[2].Trim()
        }
    }

    return $snapshot
}

function Get-MarsComposeLogTail {
    <#
    .SYNOPSIS
        Последние строки лога перечисленных сервисов.
    #>
    param(
        [Parameter(Mandatory = $true)][string[]]$ComposeArgument,
        [Parameter(Mandatory = $true)][string[]]$Service
    )

    $query = @($ComposeArgument) + @("logs", "--tail", "40", "--no-color") + $Service
    $result = Invoke-MarsComposeQuery -Argument $query

    if ($result.ExitCode -ne 0) {
        return
    }

    $lines = @($result.Output | ForEach-Object { "$_".TrimEnd() } | Where-Object { $_.Trim().Length -gt 0 })

    if ($lines.Count -eq 0) {
        return
    }

    $lines
}

function Get-MarsComposeServiceState {
    <#
    .SYNOPSIS
        Краткое состояние контейнеров перечисленных сервисов.
    #>
    param(
        [Parameter(Mandatory = $true)][string[]]$ComposeArgument,
        [Parameter(Mandatory = $true)][string[]]$Service
    )

    $query = @($ComposeArgument) + @("ps", "-a", "--format", "{{.Service}}={{.State}}")
    $result = Invoke-MarsComposeQuery -Argument $query

    if ($result.ExitCode -ne 0) {
        return
    }

    foreach ($line in $result.Output) {
        $state = "$line".Trim()

        if ($state.Length -eq 0) {
            continue
        }

        foreach ($name in $Service) {
            if ($state.StartsWith($name + "=", [StringComparison]::Ordinal)) {
                $state
            }
        }
    }
}

function Invoke-MarsComposeUpWave {
    <#
    .SYNOPSIS
        Поднимает одну волну и обрывает ожидание на цикле перезапуска.
    .DESCRIPTION
        `docker compose up -d --wait` считает готовым только здоровый контейнер.
        Контейнер с `restart: unless-stopped`, падающий при старте (например,
        образ собран без нужной сборки и процесс выходит с 139), готовым не
        станет никогда: `up --wait` молча ждёт весь `--wait-timeout` и падает
        общим «timed out» — без имени сервиса и без причины, а пользователь всё
        это время думает, что стенд поднимается.

        Поэтому ожидание не отдаётся целиком compose: он запускается фоновым
        процессом с общей консолью, а скрипт раз в пару секунд спрашивает
        `docker compose ps -a --format "{{.Service}}={{.ID}}={{.State}}"`. Как
        только в текущей волне появляется перезапускающийся сервис с ID,
        отличным от снимка до волны, ожидание снимается, его последний лог
        печатается, а ошибка называет сервис и причину.

        Два условия отсекают ложные срабатывания: старый контейнер, оставшийся в
        `restarting` с прошлого деплоя (ID из снимка), и одиночный перезапуск —
        состояние должно наблюдаться два опроса подряд.
    #>
    param(
        [Parameter(Mandatory = $true)][string[]]$ComposeArgument,
        [Parameter(Mandatory = $true)][int]$WaitTimeout,
        [Parameter(Mandatory = $true)][string[]]$Service,
        [Parameter(Mandatory = $true)][string]$Label,
        [switch]$RemoveOrphans,
        [switch]$DryRun
    )

    $command = @($ComposeArgument) + @("up", "-d", "--wait", "--wait-timeout", "$WaitTimeout")

    if ($RemoveOrphans) {
        $command += "--remove-orphans"
    }

    $command += $Service

    # Dry-run печатает ровно ту же строку, что напечатал бы `& docker`:
    # существующие тесты сравнивают её, а человек читает её как план.
    if ($DryRun) {
        Write-Host ("docker " + ($command -join " "))
        return
    }

    # Снимок до `up`: контейнер, который перезапускался ещё до этой волны, — не
    # наша авария, compose его вот-вот пересоздаст. Пустой снимок (запрос не
    # удался) оставляет сравнение только по состоянию.
    $baseline = Get-MarsComposeContainerBaseline -ComposeArgument $ComposeArgument
    $hasBaseline = $null -ne $baseline
    $observed = @{}

    if (-not $hasBaseline) {
        $baseline = @{}
    }

    $process = Start-MarsComposeProcess -Argument $command

    try {
        while (-not $process.HasExited) {
            $snapshot = Get-MarsComposeContainerState -ComposeArgument $ComposeArgument -Service $Service
            $fallen = @()

            foreach ($name in $Service) {
                $entry = $null

                if ($snapshot.ContainsKey($name)) {
                    $entry = $snapshot[$name]
                }

                $restarting = ($null -ne $entry) -and ($entry.State -eq "restarting")
                $fresh = $true

                if ($restarting -and $hasBaseline) {
                    # Тот же ID, что до волны, — старый контейнер, ещё не
                    # пересозданный: ждать его в текущей волне бессмысленно, но и
                    # винить волну не в чем.
                    $fresh = (-not $baseline.ContainsKey($name)) -or ($baseline[$name] -ne $entry.Id)
                }

                # Одиночный перезапуск не авария: рвём ожидание на втором
                # наблюдении подряд, а не на первом.
                if ($restarting -and $fresh) {
                    if ($observed.ContainsKey($name)) {
                        $observed[$name] = $observed[$name] + 1
                    }
                    else {
                        $observed[$name] = 1
                    }

                    if ($observed[$name] -ge 2) {
                        $fallen += $name
                    }
                }
                else {
                    $observed.Remove($name)
                }
            }

            if ($fallen.Count -gt 0) {
                $logs = @(Get-MarsComposeLogTail -ComposeArgument $ComposeArgument -Service $fallen)

                Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
                $null = $process.WaitForExit(5000)

                $message = @()
                $message += (
                    "docker compose up ({0}; сервисы: {1}) прерван: контейнер ушёл в цикл перезапуска — {2}." -f
                    $Label, ($Service -join ", "), ($fallen -join ", ")
                )
                $message += (
                    "Это цикл перезапуска, а не таймаут готовности: такой контейнер не станет" +
                    " готовым никогда, поэтому ожидание (до $WaitTimeout с) оборвано сразу."
                )
                $message += (
                    "Что смотреть: docker $($ComposeArgument -join ' ') logs --tail 40" +
                    " $($fallen -join ' '); docker ps -a"
                )

                if ($logs.Count -gt 0) {
                    $message += "Последние строки лога:"
                    $message += $logs
                }
                else {
                    $message += "Лог получить не удалось — смотрите его вручную по команде выше."
                }

                throw ($message -join [Environment]::NewLine)
            }

            # Ждём до следующего опроса, но не дольше: завершившийся `up` не должен
            # добавлять к волне ещё пару секунд.
            $null = $process.WaitForExit(2000)
        }

        if ($process.ExitCode -ne 0) {
            $states = @(Get-MarsComposeServiceState -ComposeArgument $ComposeArgument -Service $Service)

            $message = @()
            $message += (
                "docker compose up ({0}; сервисы: {1}) завершился с ошибкой (код {2})." -f
                $Label, ($Service -join ", "), $process.ExitCode
            )

            if ($states.Count -gt 0) {
                $message += "Состояние контейнеров: " + ($states -join "; ") + "."
            }

            $message += (
                "Смотрите логи: docker $($ComposeArgument -join ' ') logs --tail 40 <service>;" +
                " docker ps -a"
            )

            throw ($message -join [Environment]::NewLine)
        }
    }
    finally {
        # Процесс уже завершён или снят; Dispose освобождает дескриптор.
        $process.Dispose()
    }
}

function Invoke-MarsComposeUpInWaves {
    <#
    .SYNOPSIS
        Поднимает стенд волнами, а не одним `up` сразу.
    .DESCRIPTION
        При одновременном старте всех сервисов они наперегонки резолвят имена
        (`postgres`, `rabbitmq`, …) через встроенный DNS Docker (127.0.0.11). На
        свежесозданной сети он на короткое время отдаёт EAI_AGAIN, а мигратор
        делает лишь несколько быстрых попыток и падает с `Resource temporarily
        unavailable`. Волновой старт снижает burst: сначала инфраструктура и
        фоновые сервисы (`--remove-orphans` только здесь), затем приложение
        порциями по `-WaveSize`.

        Каждая волна идёт через `Invoke-MarsComposeUpWave`, а не одним
        блокирующим `up --wait`: сервис, ушедший в цикл перезапуска, не станет
        готовым никогда, и без собственного опроса стенд висел бы весь
        `-WaitTimeout`, а падал бы безымянным «завершился с ошибкой».

        Порядок волн детерминирован порядком `docker compose config --services`;
        для тестов список можно подменить переменной окружения
        `MARS_COMPOSE_SERVICES` (пробелы/запятые), чтобы не требовать Docker.

        `MARS_COMPOSE_DRY_RUN=1` печатает команды вместо выполнения — так
        планировщик волн проверяется без поднятия контейнеров.
    #>
    param(
        [Parameter(Mandatory = $true)][string[]]$ComposeArgument,
        [Parameter(Mandatory = $true)][int]$WaitTimeout,
        [int]$WaveSize = 4
    )

    $override = $env:MARS_COMPOSE_SERVICES

    if ([string]::IsNullOrWhiteSpace($override)) {
        $allServices = @(& docker @ComposeArgument config --services)

        if ($LASTEXITCODE -ne 0) {
            throw "docker compose config --services завершился с ошибкой."
        }
    }
    else {
        $allServices = @($override -split '[\s,]+' | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
    }

    $infra = @($script:MarsInfraServices) + @($script:MarsInfraBackgroundServices)
    $appServices = @($allServices | Where-Object { $infra -notcontains $_ })

    if ($appServices.Count -eq 0) {
        throw "Не удалось определить сервисы приложения: в списке только инфраструктура."
    }

    $dryRun = $env:MARS_COMPOSE_DRY_RUN -eq "1"

    # Первая волна: база, брокер и фоновые сервисы. Только здесь --remove-orphans:
    # он относится ко всему проекту и не должен выполняться на каждой порции.
    Write-Info ("Волна 1/{0}: инфраструктура ({1})" -f ([Math]::Ceiling($appServices.Count / $WaveSize) + 1), ($infra -join ", "))

    Invoke-MarsComposeUpWave -ComposeArgument $ComposeArgument -WaitTimeout $WaitTimeout `
        -Service $infra -Label "инфраструктура" -RemoveOrphans -DryRun:$dryRun

    $wave = 2

    for ($i = 0; $i -lt $appServices.Count; $i += $WaveSize) {
        $last = [Math]::Min($i + $WaveSize - 1, $appServices.Count - 1)
        $chunk = @($appServices[$i..$last])

        Write-Info ("Волна {0}: {1}" -f $wave, ($chunk -join ", "))

        Invoke-MarsComposeUpWave -ComposeArgument $ComposeArgument -WaitTimeout $WaitTimeout `
            -Service $chunk -Label ("волна {0}" -f $wave) -DryRun:$dryRun

        $wave++
    }
}

function Initialize-MarsEnvironmentFile {
    <#
    .SYNOPSIS
        Создаёт файл окружения (`.env.development` или `.env.production`) из его
        шаблона, если его ещё нет.
    .DESCRIPTION
        Файлы окружений в git не попадают, а compose получает нужный флагом
        `--env-file`. Без этого шага стенд поднимается с пустыми паролями, а
        `01-databases.sh` останавливается на первой проверке — и падает не с
        «нет пароля», а с невнятным сообщением Postgres.

        Существующий файл не перезаписывается: в нём настоящие секреты стенда, а
        шаблон содержит пустые значения. Файл собирается env_sync.py только в
        отсутствие файла, по шаблону той среды, которую запускают, и с корневым
        .constants.
    #>
    param([switch]$Dev)

    $environment = if ($Dev) { ".env.development" } else { ".env.production" }
    $target = Join-Path $script:MarsRoot $environment
    $template = Join-Path $script:MarsRoot "$environment.example"

    if (Test-Path -LiteralPath $target) {
        Write-Info "$environment уже есть — не трогаю."
        return $target
    }

    if (-not (Test-Path -LiteralPath $template)) {
        # ${environment}, а не $environment: PowerShell читает `$environment:`
        # как переменную с именем диска и падает на парсинге, до первой строки
        # работы скрипта.
        throw "Нет шаблона ${environment}.example, из которого можно создать ${environment}: $template"
    }

    # Создаёт не просто копию шаблона, а объединённый файл: значения из
    # .constants одинаковы для обоих стендов и живут отдельно, поэтому без них
    # compose поднялся бы с пустыми портами и адресами.
    $python = Get-MarsPythonCommand
    $generator = Join-Path $script:MarsRoot "scripts\env_sync.py"
    $environmentName = if ($Dev) { "dev" } else { "prod" }

    $null = Invoke-MarsToolOrFail -FilePath $python `
        -Arguments @($generator, "sync", "--root", $script:MarsRoot, "--env", $environmentName) `
        -Description "Создание ${environment} из шаблона и .constants"

    Write-Success "Создан $environment из шаблона и .constants. Значения в нём — стендовые, секреты в нём пустые."

    return $target
}

function Get-MarsEnvironmentValue {
    <#
    .SYNOPSIS
        Значение переменной из файла окружения стенда.
    .DESCRIPTION
        Файл окружения — это строки `КЛЮЧ=значение`, и часть значений зависит от
        среды: хостовый порт Gateway у стенда разработки (6001) и боевого (7001)
        разный. Читать его отсюда, а не печатать числом в сообщении, — единственный
        способ не соврать на одном из двух стендов.

        Отсутствующий ключ возвращается как `$null`: шаблон мог обновиться уже
        после того, как файл окружения создали, и падать из-за этого на `ps` или
        `logs` было бы хуже, чем показать значение по умолчанию.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$File,
        [Parameter(Mandatory = $true)][string]$Name
    )

    $prefix = "$Name="

    foreach ($line in Get-Content -LiteralPath $File) {
        if ($line.StartsWith($prefix, [System.StringComparison]::Ordinal)) {
            return $line.Substring($prefix.Length).Trim()
        }
    }

    return $null
}

function Get-MarsEnvironmentKey {
    <#
    .SYNOPSIS
        Имена переменных файла окружения: без значений и без комментариев.
    .DESCRIPTION
        Файл окружения — строки `КЛЮЧ=значение`, где значение может быть секретом.
        Наружу отсюда выходят только ИМЕНА: печатать значения незачем, а сверка
        набора ключей нужна.
    #>
    param([Parameter(Mandatory = $true)][string]$File)

    $keys = New-Object System.Collections.Generic.List[string]

    foreach ($line in Get-Content -LiteralPath $File) {
        $trimmed = $line.Trim()

        if ($trimmed.Length -eq 0) {
            continue
        }

        if ($trimmed.StartsWith("#", [System.StringComparison]::Ordinal)) {
            continue
        }

        $separator = $trimmed.IndexOf("=", [System.StringComparison]::Ordinal)

        if ($separator -gt 0) {
            $keys.Add($trimmed.Substring(0, $separator).Trim())
        }
    }

    return $keys
}

function Test-MarsEnvironmentFileParity {
    <#
    .SYNOPSIS
        Сверяет набор ключей файла окружения с его шаблоном и печатает отсутствующие.
    .DESCRIPTION
        Файл окружения в git не попадает, а шаблон обновляется вместе с кодом.
        Отставший файл не ломает compose: он пишет «variable is not set. Defaulting
        to a blank string» и поднимает стенд с ПУСТЫМ портом, а docker на пустом
        порту выдаёт случайный хост-порт. Снаружи это выглядит как работающий

        Проверка стоит ДО compose и печатает имена отсутствующих ключей, а не
        значения: значения — секреты стенда, и их место в файле владельца.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$File,
        [Parameter(Mandatory = $true)][string]$Template
    )

    $known = @(Get-MarsEnvironmentKey -File $Template)
    $constants = Join-Path $script:MarsRoot ".constants"

    if (Test-Path -LiteralPath $constants) {
        $known += @(Get-MarsEnvironmentKey -File $constants)
    }

    $present = @(Get-MarsEnvironmentKey -File $File)

    $missing = @($known | Where-Object { $present -notcontains $_ } | Sort-Object -Unique)

    if ($missing.Count -gt 0) {
        Write-Note (
            "$File отстал от $Template — нет $($missing.Count) ключей: $($missing -join ', ')."
        )
        Write-Note (
            "На пустой переменной compose не падает: он поднимает стенд со случайным" +
            " хост-портом. Перенесите ключи из шаблона и .constants."
        )
    }

    # Запятая перед $missing обязательна: без неё пустой список разворачивается в
    # «ничего», и вызывающий на StrictMode падает на `$missing.Count` вместо того,
    # чтобы увидеть ноль.
    return ,$missing
}

function Initialize-MarsDotnetTool {
    <#
    .SYNOPSIS
        Восстанавливает локальные инструменты репозитория.
    .DESCRIPTION
        `reportgenerator` и `csharpier` лежат в `.config/dotnet-tools.json`, а не
        в системном наборе. На свежей клоне `dotnet csharpier` не найдётся, и
        скрипт падал бы на «инструмент не установлен» вместо сути дела.
    #>
    return Invoke-MarsToolOrFail `
        -FilePath "dotnet" `
        -Arguments @("tool", "restore") `
        -Description "Восстановление локальных инструментов (dotnet tool restore)"
}

function Get-MarsPythonCommand {
    <#
    .SYNOPSIS
        Команда Python: `python` на Windows, `python3` на linux-образе CI.
    #>
    foreach ($candidate in @("python", "python3")) {
        if ($null -ne (Get-Command -Name $candidate -CommandType Application -ErrorAction SilentlyContinue)) {
            return $candidate
        }
    }

    throw (
        "Не найден ни python, ни python3. Ими запускаются .github/scripts/coverage-gate.py" +
        " и coverage-gaps.py — гейт покрытия без них не проверяется."
    )
}

function Get-MarsGitRemote {
    <#
    .SYNOPSIS
        Владелец репозитория из origin, для имени образа вида ghcr.io/<owner>/mars-<service>.
    #>
    $url = (& git remote get-url origin 2>$null)

    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($url)) {
        return ""
    }

    # Поддерживаются обе формы: https://github.com/<owner>/<repo> и
    # git@github.com:<owner>/<repo>.git. Регистр владельца в GHCR не важен —
    # сам workflow приводит его к нижнему.
    $match = [regex]::Match($url, '[:/](?<owner>[^/:]+)/[^/]+?(?:\.git)?$')

    if (-not $match.Success) {
        return ""
    }

    return $match.Groups["owner"].Value.ToLowerInvariant()
}

# --- Интерактивный ввод ----------------------------------------------------
#
# Основной диалог рисует scripts/mars_prompt.py — одна реализация на обе
# платформы, как local_launch.py: две копии меню разошлись бы молча, а ловить
# это пришлось бы уже на чужой машине. Здесь поиск Python, временный файл
# результата и запасное нумерованное меню, если Python недоступен.
#
# Запасное меню печатает варианты через Write-Host, а выбранное значение
# возвращает в конвейер, поэтому текст меню не может стать ответом. Отмена в
# выборе или тексте (Esc/Ctrl-C) на штатном пути завершает скрипт кодом 130, а
# отмена подтверждения — это легальный ответ «нет»: скрипт идёт по
# отрицательной ветке.

function Test-MarsNonInteractiveEnvironment {
    <#
    .SYNOPSIS
        Задан ли MARS_NONINTERACTIVE так, чтобы выключить диалог.
    .DESCRIPTION
        0/false/no и пустое значение означают «не задано»: их выставляет
        окружение CI, и выключенный ими диалог молча брал бы значение по
        умолчанию там, где пользователь ждал выбора.
    #>
    $value = $env:MARS_NONINTERACTIVE

    if ([string]::IsNullOrWhiteSpace($value)) {
        return $false
    }

    return @("0", "false", "no") -notcontains $value.Trim().ToLowerInvariant()
}

function Test-MarsInteractive {
    <#
    .SYNOPSIS
        Можно ли вести диалог: stdin не перенаправлен и режим не выключен явно.
    .DESCRIPTION
        Проверка стоит до любого Read-Host и до запуска Python. В CI и в
        конвейере stdin — не терминал, и диалог ждал бы нажатия клавиши вечно;
        MARS_NONINTERACTIVE выключает его и при живом терминале, если значение
        не пусто и не равно 0/false/no (регистр не важен), например в тестах и
        автоматических прогонах.
    #>
    if (Test-MarsNonInteractiveEnvironment) {
        return $false
    }

    if ([Console]::IsInputRedirected) {
        return $false
    }

    return [bool][Environment]::UserInteractive
}

function Get-MarsOptionParts {
    <#
    .SYNOPSIS
        Делит вариант `Заголовок|Описание` на заголовок и описание.
    .DESCRIPTION
        Разделитель — первый `|`: заголовок возвращается вызывающему и попадает
        в результат, описание рисуется только подсказкой в меню. Ни заголовок,
        ни описание не должны содержать `|`, иначе вторая половина уйдёт в
        описание целиком. Вариант без `|` — это один заголовок с пустым
        описанием.
    #>
    param([Parameter(Mandatory)][AllowEmptyString()][string]$Option)

    $separator = $Option.IndexOf("|", [System.StringComparison]::Ordinal)

    if ($separator -lt 0) {
        return [PSCustomObject]@{ Title = $Option; Description = "" }
    }

    return [PSCustomObject]@{
        Title       = $Option.Substring(0, $separator)
        Description = $Option.Substring($separator + 1)
    }
}

function ConvertTo-MarsPromptOption {
    <#
    .SYNOPSIS
        Вариант для mars_prompt.py: первый `|` заменяется табуляцией.
    .DESCRIPTION
        Генератор принимает `заголовок<TAB>описание` и возвращает только
        заголовок, поэтому описание не может стать выбранным значением.
    #>
    param([Parameter(Mandatory)][AllowEmptyString()][string]$Option)

    $parts = Get-MarsOptionParts -Option $Option

    if ($parts.Description) {
        return $parts.Title + "`t" + $parts.Description
    }

    return $parts.Title
}

function Read-MarsChoiceNumbered {
    <#
    .SYNOPSIS
        Запасное меню номерами, когда Python недоступен.
    .DESCRIPTION
        Поведение то же, что у диалога: пустой ввод берёт вариант по умолчанию,
        а строка «своё значение» принимает произвольный текст. Вариант задаётся
        как `Заголовок|Описание`; в меню печатается `N. Заголовок — Описание`,
        а возвращается только заголовок. Варианты печатаются через Write-Host, а
        выбранное значение возвращается в конвейер, поэтому меню не может стать
        ответом. Меню нужно только для машины без Python; штатный путь —
        mars_prompt.py. Ctrl-C прерывает скрипт, не возвращая значение.
    #>
    param(
        [Parameter(Mandatory)][string]$Prompt,
        [Parameter(Mandatory)][string[]]$Option,
        [string]$Default,
        [switch]$AllowCustom,
        [string]$CustomLabel = "ввести своё значение"
    )

    Write-Host ""
    Write-Host "==> $Prompt" -ForegroundColor Cyan

    $defaultIndex = 0
    $defaultTitle = ""

    if ($Default) {
        $defaultTitle = (Get-MarsOptionParts -Option $Default).Title
    }

    for ($i = 0; $i -lt $Option.Count; $i++) {
        $parts = Get-MarsOptionParts -Option $Option[$i]
        $label = $parts.Title

        if ($parts.Description) {
            $label = "$($parts.Title) — $($parts.Description)"
        }

        $suffix = ""

        if ($defaultTitle -and $parts.Title -eq $defaultTitle) {
            $suffix = " (по умолчанию)"
            $defaultIndex = $i
        }

        Write-Host ("    {0}. {1}{2}" -f ($i + 1), $label, $suffix)
    }

    if ($AllowCustom) {
        Write-Host ("    {0}. {1}" -f ($Option.Count + 1), $CustomLabel)
    }

    while ($true) {
        $answer = Read-Host ("Выбор [{0}]" -f ($defaultIndex + 1))

        if ([string]::IsNullOrWhiteSpace($answer)) {
            return (Get-MarsOptionParts -Option $Option[$defaultIndex]).Title
        }

        $number = 0

        if ([int]::TryParse($answer, [ref]$number)) {
            if ($number -ge 1 -and $number -le $Option.Count) {
                return (Get-MarsOptionParts -Option $Option[$number - 1]).Title
            }

            if ($AllowCustom -and $number -eq $Option.Count + 1) {
                $custom = Read-Host $CustomLabel

                if (-not [string]::IsNullOrWhiteSpace($custom)) {
                    return $custom
                }
            }
        }

        Write-Note "Введите номер из списка."
    }
}

function Read-MarsChoice {
    <#
    .SYNOPSIS
        Выбор одного варианта из списка: стрелки, фильтр, необязательное «своё».
    .DESCRIPTION
        Вариант задаётся как `Заголовок|Описание` (первый `|` — разделитель; ни
        заголовок, ни описание не должны содержать `|`), без `|` — только
        заголовок. Наружу и в результат попадает заголовок (а для строки «своё
        значение» — введённый текст); описание рисуется подсказкой и участвует
        в фильтре.

        Неинтерактивно возвращает значение по умолчанию, иначе первый вариант,
        и ничего не спрашивает. Интерактивно зовёт mars_prompt.py; на отмене
        (Esc/Ctrl-C) печатает «Отменено.» и завершает скрипт кодом 130, не
        возвращая значение: иначе вызывающий принял бы уведомление за выбор.
    #>
    param(
        [Parameter(Mandatory)][string]$Prompt,
        [string[]]$Option,
        [string]$Default,
        [switch]$AllowCustom,
        [string]$CustomLabel = "ввести своё значение"
    )

    if (-not $Option -or $Option.Count -eq 0) {
        throw "Read-MarsChoice: не передан ни один вариант."
    }

    if (-not (Test-MarsInteractive)) {
        if ($Default) {
            return (Get-MarsOptionParts -Option $Default).Title
        }

        return (Get-MarsOptionParts -Option $Option[0]).Title
    }

    $python = $null

    try {
        $python = Get-MarsPythonCommand
    }
    catch {
        $python = $null
    }

    if ($null -ne $python) {
        $temp = [IO.Path]::Combine(
            [IO.Path]::GetTempPath(),
            "mars-choice-" + [Guid]::NewGuid().ToString("N") + ".txt"
        )

        $arguments = @(
            (Join-Path $script:MarsRoot "scripts\mars_prompt.py"),
            "select",
            "--title", $Prompt,
            "--output", $temp
        )

        if ($Default) {
            $arguments += @("--default", (Get-MarsOptionParts -Option $Default).Title)
        }

        if ($AllowCustom) {
            $arguments += @("--allow-custom", "--custom-label", $CustomLabel)
        }

        foreach ($item in $Option) {
            $arguments += @("--option", (ConvertTo-MarsPromptOption -Option $item))
        }

        try {
            & $python @arguments
            $exit = $LASTEXITCODE

            if ($exit -eq 3) {
                Write-Host "Отменено."
                exit 130
            }

            if ($exit -eq 0) {
                # Диалог завершился успешно: код нативной команды не должен
                # утекать вызывающему как «код шага гейта».
                $global:LASTEXITCODE = 0
                return [IO.File]::ReadAllText($temp, [Text.Encoding]::UTF8)
            }
        }
        catch {
            # Падение Python — не повод обрывать скрипт: ниже запасное меню.
        }
        finally {
            Remove-Item -LiteralPath $temp -Force -ErrorAction SilentlyContinue
        }
    }

    $value = Read-MarsChoiceNumbered `
        -Prompt $Prompt `
        -Option $Option `
        -Default $Default `
        -AllowCustom:$AllowCustom `
        -CustomLabel $CustomLabel

    $global:LASTEXITCODE = 0
    return $value
}

function Read-MarsText {
    <#
    .SYNOPSIS
        Однострочный ввод с подсказкой и значением по умолчанию.
    .DESCRIPTION
        Неинтерактивно возвращает значение по умолчанию. Интерактивно зовёт
        mars_prompt.py text; пустой Enter даёт default, а без default — пустую
        строку, поэтому диалог нельзя «зависнуть» на обязательном поле. На
        отмене (Esc/Ctrl-C) печатает «Отменено.» и завершает скрипт кодом 130,
        не возвращая значение.
    #>
    param(
        [Parameter(Mandatory)][string]$Prompt,
        [string]$Default = "",
        [string]$Placeholder = ""
    )

    if (-not (Test-MarsInteractive)) {
        return $Default
    }

    $python = $null

    try {
        $python = Get-MarsPythonCommand
    }
    catch {
        $python = $null
    }

    if ($null -ne $python) {
        $temp = [IO.Path]::Combine(
            [IO.Path]::GetTempPath(),
            "mars-text-" + [Guid]::NewGuid().ToString("N") + ".txt"
        )

        $arguments = @(
            (Join-Path $script:MarsRoot "scripts\mars_prompt.py"),
            "text",
            "--title", $Prompt,
            "--output", $temp,
            "--allow-empty"
        )

        if ($Default) {
            $arguments += @("--default", $Default)
        }

        if ($Placeholder) {
            $arguments += @("--placeholder", $Placeholder)
        }

        try {
            & $python @arguments
            $exit = $LASTEXITCODE

            if ($exit -eq 3) {
                Write-Host "Отменено."
                exit 130
            }

            if ($exit -eq 0) {
                # Диалог завершился успешно: код нативной команды не должен
                # утекать вызывающему как «код шага гейта».
                $global:LASTEXITCODE = 0
                return [IO.File]::ReadAllText($temp, [Text.Encoding]::UTF8)
            }
        }
        catch {
            # Падение Python — не повод обрывать скрипт: ниже запасное меню.
        }
        finally {
            Remove-Item -LiteralPath $temp -Force -ErrorAction SilentlyContinue
        }
    }

    $answer = Read-Host $Prompt

    if ([string]::IsNullOrEmpty($answer)) {
        $global:LASTEXITCODE = 0
        return $Default
    }

    $global:LASTEXITCODE = 0
    return $answer
}

function Read-MarsConfirm {
    <#
    .SYNOPSIS
        Подтверждение «да/нет» с двумя кнопками.
    .DESCRIPTION
        Неинтерактивно возвращает $DefaultYes и ничего не спрашивает.
        Интерактивно зовёт mars_prompt.py confirm; отмена (Esc/Ctrl-C) — это
        «нет» для сценария: возвращается $false без завершения скрипта, потому
        что «нет» — полноценный ответ, а не сбой.
    #>
    param(
        [Parameter(Mandatory)][string]$Prompt,
        [string]$Message = "",
        [switch]$DefaultYes,
        [string]$YesLabel = "Да",
        [string]$NoLabel = "Нет"
    )

    if (-not (Test-MarsInteractive)) {
        return [bool]$DefaultYes
    }

    $python = $null

    try {
        $python = Get-MarsPythonCommand
    }
    catch {
        $python = $null
    }

    if ($null -ne $python) {
        $temp = [IO.Path]::Combine(
            [IO.Path]::GetTempPath(),
            "mars-confirm-" + [Guid]::NewGuid().ToString("N") + ".txt"
        )

        $flag = if ($DefaultYes) { "yes" } else { "no" }

        $arguments = @(
            (Join-Path $script:MarsRoot "scripts\mars_prompt.py"),
            "confirm",
            "--title", $Prompt,
            "--output", $temp,
            "--default", $flag,
            "--yes-label", $YesLabel,
            "--no-label", $NoLabel
        )

        if ($Message) {
            $arguments += @("--message", $Message)
        }

        try {
            & $python @arguments
            $exit = $LASTEXITCODE

            if ($exit -eq 3) {
                Write-Host "Отменено."

                # «Нет» — легальный ответ, а не сбой: код 3 не должен остаться
                # в $LASTEXITCODE и покрасить следующий шаг гейта.
                $global:LASTEXITCODE = 0
                return $false
            }

            if ($exit -eq 0) {
                $value = [IO.File]::ReadAllText($temp, [Text.Encoding]::UTF8)
                $global:LASTEXITCODE = 0
                return [bool]($value -eq "yes")
            }
        }
        catch {
            # Падение Python — не повод обрывать скрипт: ниже вопрос вручную.
        }
        finally {
            Remove-Item -LiteralPath $temp -Force -ErrorAction SilentlyContinue
        }
    }

    $question = if ($Message) { "$Prompt ($Message) (д/н)" } else { "$Prompt (д/н)" }
    $answer = Read-Host $question

    if ([string]::IsNullOrWhiteSpace($answer)) {
        $global:LASTEXITCODE = 0
        return [bool]$DefaultYes
    }

    $global:LASTEXITCODE = 0
    return [bool]($answer -match '^(д|да|y|yes)$')
}
