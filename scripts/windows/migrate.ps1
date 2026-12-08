<#
.SYNOPSIS
    Миграции EF Core: добавить, убрать, обновить базу, посмотреть список.

.DESCRIPTION
    Design-time factory (`*DbContextFactory.cs`) должна лежать в проекте,
    который владеет соответствующим DbContext, обычно под `Data/DesignTime`.
    Для разделённого сервиса скрипт принимает имя сервиса и находит среди
    проектов с этим префиксом тот, в котором есть factory. Имя логического
    разделения и технология БД не зашиваются в поиск: это позволяет использовать
    как legacy `Infrastructure.Persistence.<Technology>`, так и новую форму
    `Infrastructure.<Technology>`. Проект без factory скрипт не примет:
    иначе `dotnet ef` попытался бы поднять хост приложения, то есть пошёл бы в сеть и в базу.

    `dotnet-ef` — **глобальный** инструмент, его нет в
    `.config/dotnet-tools.json` (в манифесте лежат только `csharpier` и
    `reportgenerator`). Проверка версии стоит первым шагом, иначе первая же
    команда падает с «не удаётся выполнить», то есть без указания, что доставить.

    Миграции применяются сервисом сами при старте — синхронно и до `app.Run()`
    (`RunMarsSchemaMigrationsAsync`), иначе фоновые службы успевают обратиться к
    несуществующим таблицам (42P01). Поэтому `Update` нужен только чтобы
    проверить миграцию на живой базе, а не чтобы подготовить стенд.

    Требуется Docker: тесты базы поднимают Testcontainers, а `Update` ходит в
    настоящий PostgreSQL, как и на стенде.

.PARAMETER Action
    Add — создать миграцию, Remove — убрать последнюю, Update — применить к базе,
    Script — печатать SQL, не выполняя его, List — список уже созданных.

.PARAMETER Project
    Сервис из `src/` (например, `MARS.TwitchCore`) либо путь к .csproj.

.EXAMPLE
    .\scripts\windows\migrate.ps1 -Project MARS.TwitchCore -Action Add -Name AddRewardHistory
    Новая миграция для TwitchCore.

.EXAMPLE
    .\scripts\windows\migrate.ps1 -Project MARS.MediaStorage -Action List
    Что уже нагенерировано.

.EXAMPLE
    .\scripts\windows\migrate.ps1 -Project MARS.OBS -Action Script -Name Initial
    SQL миграции без её применения.
#>
[CmdletBinding()]
param(
    [ValidateSet("Add", "Remove", "Update", "Script", "List")]
    [string]$Action = "List",

    [string]$Project,

    # Имя миграции. Обязательно для Add и Script: для Add — имя новой миграции,
    # для Script — миграция, с которой начинается скрипт. Remove/Update/List
    # обходятся без него.
    [string]$Name
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot "common.ps1")

function Get-MarsMigrationProject {
    <#
    .SYNOPSIS
        Сервисы из src/, у которых есть design-time фабрика DbContext.
    .DESCRIPTION
        -Project принимает имя сервиса, а не технический слой: ниже скрипт сам
        находит слой с фабрикой по префиксу. Поэтому берётся первый каталог под
        src/, а не каталог самого .csproj: у разделённого сервиса слои лежат
        вложенно (src/MARS.X/MARS.X.Infrastructure.Y).

        Обход через Get-MarsSearchFile: он пропускает node_modules и bin/obj и не
        разворачивает точки соединения, а Get-ChildItem -Recurse делает и то и
        другое.
    #>
    $root = Join-Path $script:MarsRoot "src"
    $prefix = $root.Length + 1

    $projects = @(
        Get-MarsSearchFile -Root $root -Include @("*DbContextFactory.cs") |
            ForEach-Object { ($_.FullName.Substring($prefix) -split '[\\/]')[0] } |
            Sort-Object -Unique
    )

    return $projects
}

Push-Location $script:MarsRoot
try {
    # Интерактивный выбор: спрашиваем только то, чего нет в вызове. Явно
    # переданные параметры, не-TTY и MARS_NONINTERACTIVE оставляют поведение
    # прежним — ни одного вопроса.
    if (Test-MarsInteractive) {
        if (-not $PSBoundParameters.ContainsKey("Action")) {
            $Action = Read-MarsChoice `
                -Prompt "Что сделать с миграциями?" `
                -Option @(
                    "Add|Создать новую миграцию"
                    "Remove|Удалить последнюю миграцию"
                    "Update|Применить миграции к базе"
                    "Script|Сгенерировать SQL-скрипт"
                    "List|Показать список миграций"
                ) `
                -Default "List"
        }

        if ([string]::IsNullOrWhiteSpace($Project)) {
            # Проект без фабрики всё равно не примется: список — ровно те, с кем
            # dotnet ef не пойдёт в сеть и в базу.
            $factoryProjects = @(Get-MarsMigrationProject)

            if ($factoryProjects.Count -gt 0) {
                # Единственный проект с фабрикой — очевидный выбор по умолчанию.
                $defaultProject = if ($factoryProjects.Count -eq 1) { $factoryProjects[0] } else { "" }

                $Project = Read-MarsChoice `
                    -Prompt "Проект сервиса" `
                    -Option ($factoryProjects | ForEach-Object { "$_|сервис с миграциями" }) `
                    -Default $defaultProject `
                    -AllowCustom
            }
        }

        if ([string]::IsNullOrWhiteSpace($Name) -and $Action -in @("Add", "Script")) {
            $Name = Read-MarsText -Prompt "Имя миграции"
        }
    }

    if ([string]::IsNullOrWhiteSpace($Project)) {
        throw "Нужен -Project: имя сервиса из src/, например MARS.TwitchCore."
    }

    Assert-MarsCommand -Name "dotnet" -Hint "Нужен .NET SDK версии из global.json (10.0.x)."

    Write-Step "Миграции: $Action, проект $Project"

    # dotnet-ef глобальный: `dotnet ef` без него просто не существует.
    $probe = Invoke-MarsTool -FilePath "dotnet" -Arguments @("ef", "--version")

    if ($probe -ne 0) {
        throw (
            "dotnet-ef не установлен. Он глобальный и в .config/dotnet-tools.json его нет:" +
            [Environment]::NewLine + "    dotnet tool install --global dotnet-ef"
        )
    }

    Write-Info "dotnet-ef: $(& dotnet ef --version 2>&1 | Select-Object -Last 1)"

    # Можно передать конкретный .csproj/проект либо имя сервиса. Если у сервиса
    # больше нет корневого проекта с таким именем, начнём сразу с поиска слоёв.
    $projectFile = $null
    $projectDirectory = $null
    $projectName = $Project

    if ($Project.EndsWith(".csproj", [StringComparison]::OrdinalIgnoreCase)) {
        $projectFile = Resolve-MarsProjectFile -Name $Project
    }
    else {
        $candidateFile = Join-Path $script:MarsRoot "src\$Project\$Project.csproj"
        if (Test-Path -LiteralPath $candidateFile) {
            $projectFile = (Resolve-Path -LiteralPath $candidateFile).Path
        }
    }

    if ($null -ne $projectFile) {
        $projectDirectory = Split-Path -Parent $projectFile
        $projectName = [System.IO.Path]::GetFileNameWithoutExtension($projectFile)
    }

    # Фабрика времени разработки — условие работоспособности `dotnet ef`.
    # Без неё EF поднимает Program.cs, то есть ходит в сеть и в настоящие сервисы.
    $factory = @()
    if ($null -ne $projectDirectory) {
        $factory = @(Get-ChildItem -LiteralPath $projectDirectory -Recurse -File -Filter "*DbContextFactory.cs")
    }

    if ($factory.Count -eq 0) {
        # Имя -Project задаёт владельца сервиса, а не конкретный технический слой.
        # Ищем проекты владельца по префиксу и выбираем единственный с factory.
        # Проекты сервиса бывают плоскими (src/MARS.X.Infrastructure.Y) и
        # вложенными в каталог сервиса (src/MARS.X/MARS.X.Infrastructure.Y).
        $candidateDirectories = @(
            Get-ChildItem -LiteralPath "src" -Directory -Filter "$Project.*"

            $ownerDirectory = Join-Path "src" $Project
            if (Test-Path -LiteralPath $ownerDirectory) {
                Get-ChildItem -LiteralPath $ownerDirectory -Directory -Filter "$Project.*"
            }
        )

        $projectsWithFactory = @(
            $candidateDirectories |
                Where-Object {
                    $candidateName = $_.Name
                    $candidateProject = Join-Path $_.FullName "$candidateName.csproj"
                    (Test-Path -LiteralPath $candidateProject) -and
                    @(Get-ChildItem -LiteralPath $_.FullName -Recurse -File -Filter "*DbContextFactory.cs").Count -gt 0
                }
        )

        if ($projectsWithFactory.Count -eq 1) {
            $projectDirectory = $projectsWithFactory[0].FullName
            $projectName = $projectsWithFactory[0].Name
            $projectFile = Join-Path $projectDirectory "$projectName.csproj"
            $factory = @(Get-ChildItem -LiteralPath $projectDirectory -Recurse -File -Filter "*DbContextFactory.cs")
            Write-Note "Миграции $Project ведутся в проекте $projectName."
        }
        elseif ($projectsWithFactory.Count -gt 1) {
            throw "Для $Project найдено несколько проектов с DbContextFactory. Передай конкретный путь к .csproj."
        }
    }

    if ($factory.Count -eq 0) {
        throw (
            "В $projectName нет Data/DesignTime/*DbContextFactory.cs, и dotnet ef будет" +
            " поднимать приложение целиком. Список сервисов с фабриками:" +
            [Environment]::NewLine + "    " +
            (@(Get-ChildItem -LiteralPath "src" -Recurse -File -Filter "*DbContextFactory.cs") |
                ForEach-Object { Split-Path -Leaf (Split-Path -Parent (Split-Path -Parent $_.DirectoryName)) } |
                Sort-Object -Unique) -join ", "
        )
    }

    $arguments = @("ef", "migrations")

    if ($Action -in @("Add", "Script") -and [string]::IsNullOrWhiteSpace($Name)) {
        throw "Действию $Action нужно -Name: имя новой миграции либо миграция, с которой начинается скрипт."
    }

    switch ($Action) {
        "List" { $arguments += @("list", "--project", $projectFile) }
        "Remove" { $arguments += @("remove", "--project", $projectFile) }
        "Update" { $arguments += @("update", "--project", $projectFile) }
        "Script" { $arguments += @("script", $Name, "--project", $projectFile) }
        "Add" { $arguments += @("add", $Name, "--project", $projectFile) }
    }

    if ($Action -eq "Update") {
        Write-Note "Update применит миграции к базе из строки подключения сервиса. Требуется поднятый postgres."

        # Изменение схемы живой базы: подтверждение спрашиваем только в диалоге.
        # Неинтерактивный прогон, как и раньше, применяет миграции без вопроса.
        if (
            -not (Read-MarsConfirm `
                -Prompt "Применить миграции к базе?" `
                -Message "Схема БД сервиса будет изменена." `
                -DefaultYes)
        ) {
            Write-Note "Миграции не применены."
            return
        }
    }

    $null = Invoke-MarsToolOrFail `
        -FilePath "dotnet" `
        -Arguments $arguments `
        -Description "dotnet ef migrations $($Action.ToLowerInvariant())"

    Write-Success "Готово."
    $relativeProjectDirectory = [System.IO.Path]::GetRelativePath(
        $script:MarsRoot,
        $projectDirectory
    ).Replace("\", "/")
    Write-Info "Новые файлы миграций лежат в $relativeProjectDirectory — их нужно закоммитить в ту же задачу."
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
