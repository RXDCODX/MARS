<#
.SYNOPSIS
    Поиск хвостов: старое имя, переменная или порт по всему репозиторию.

.DESCRIPTION
    Самая частая ошибка этого репозитория — переименовать или выпилить что-то в
    «своих» файлах и оставить хвосты в остальных. Собственный diff этого не
    показывает: шаблоны `.env.*.example` просто не входят в список изменённых, а
    стенд при этом работает. Так терялись `SEQ_ADMIN_PASSWORD`, `Loki__Url` и
    `LogsDb` при выпиливании Seq, и переменные окружения при переходе
    Jaeger → Tempo.

    Скрипт ищет по файлам, а не по `git grep`: `git grep` смотрит только
    индексированные файлы, а новые в индекс не попали — на этой машине
    `git grep --untracked` возвращал 0 совпадений вместо того, чтобы добавить
    неотслеживаемые.

    Совпадения после прогона бывают трёх видов, и это нормально:

    - объясняющий комментарий («раньше здесь был…») — оставить;
    - «почему так» в `README.md` / `AGENTS.md` — оставить;
    - **рабочая ссылка**: переменная окружения, имя сервиса, порт, путь, имя
      образа — удалить.

.EXAMPLE
    .\scripts\windows\sweep.ps1 -Term SEQ_ADMIN_PASSWORD
    Убрано ли упоминание Seq из репозитория.

.EXAMPLE
    .\scripts\windows\sweep.ps1 -Term 3000, 9155
    Два порта сразу.

.EXAMPLE
    .\scripts\windows\sweep.ps1 -Term Loki__Url -CaseSensitive
    Регистр важен: `loki__url` и `Loki__Url` — разные строки.

.NOTES
    `obj`, `bin`, `node_modules`, `.git`, `.vs`, отчёты покрытия и
    `graphify-out` не обходятся: там копии исходников, и совпадение в них
    ничего не значит. Список — в `common.ps1`.
#>
[CmdletBinding()]
param(
    [string[]]$Term,

    [string]$Path = ".",

    [switch]$CaseSensitive
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot "common.ps1")

$patterns = @(
    "*.cs", "*.json", "*.yml", "*.yaml", "*.md", "*.props", "*.csproj",
    "*.ps1", "*.sh",
    # `.env*`, а не `*.env`: файлы окружений названы `.env.development` и
    # `.env.production`, и старый шаблон их не видел — мёртвая переменная в
    # боевом окружении всплыла бы только при переименовании.
    ".env*", "*.example", "*.alloy", "*.slnx", "*.ts",
    "*.tsx", "*.js", "*.sql", "Dockerfile", "*.conf", "*.txt", "*.cshtml"
)

Push-Location $script:MarsRoot
try {
    # Term больше не Mandatory: иначе PowerShell сам потребовал бы его до
    # подключения common.ps1 и не дал бы спросить по-человечески. Не задан —
    # спрашиваем только при живом терминале.
    $termMissing = -not $PSBoundParameters.ContainsKey("Term")

    if ($termMissing -and (Test-MarsInteractive)) {
        $answer = Read-MarsText -Prompt "Что искать (имя, переменная, порт)" -Default ""

        if (-not [string]::IsNullOrWhiteSpace($answer)) {
            # Запятые и пробелы делят ввод так же, как CLI -Term a,b.
            $Term = @($answer -split '[\s,]+' | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
            $termMissing = $false
        }
    }

    if ($termMissing) {
        throw "Cannot process command because of one or more missing mandatory parameters: Term."
    }

    Write-Step "Sweep: $($Term -join ', ')"

    $files = @(Get-MarsSearchFile -Root $Path -Include $patterns)

    Write-Info "Файлов к проверке: $($files.Count)"

    $total = 0

    foreach ($term in $Term) {
        Write-Step "Ищем: $term"

        $found = @(
            $files |
                Select-String -Pattern ([regex]::Escape($term)) -CaseSensitive:$CaseSensitive -ErrorAction SilentlyContinue
        )

        if ($found.Count -eq 0) {
            Write-Success "Совпадений нет."
            continue
        }

        foreach ($hit in $found) {
            $relative = $hit.Path.Replace((Get-Location).Path + "\", "")

            $line = ($hit.Line -replace "\s+", " ").Trim()

            if ($line.Length -gt 140) {
                $line = $line.Substring(0, 140) + "…"
            }

            Write-Output ("{0}:{1}: {2}" -f $relative, $hit.LineNumber, $line)
            $total++
        }

        Write-Note "Совпадений: $($found.Count). Разберите каждое: рабочая ссылка удаляется, объяснение остаётся."
    }

    Write-Step "Итог: совпадений $total"

    if ($total -eq 0) {
        Write-Success "Чисто."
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
