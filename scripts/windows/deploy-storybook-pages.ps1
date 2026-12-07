<#
.SYNOPSIS
    Публикует собранный Storybook в ветку gh-pages одним коммитом.

.DESCRIPTION
    Отдельный скрипт, а не inline-шаги workflow: тот же деплой нужен локально,
    и в CI публикуется ровно тот каталог, который проверил smoke.

.EXAMPLE
    $env:GITHUB_TOKEN = "..."; .\scripts\windows\deploy-storybook-pages.ps1

.EXAMPLE
    .\scripts\windows\deploy-storybook-pages.ps1 -DryRun

.EXAMPLE
    .\scripts\windows\deploy-storybook-pages.ps1 -Remote "git@github.com:owner/repo.git"
#>
[CmdletBinding()]
param(
    [string]$Dir,
    [string]$Branch = "gh-pages",
    [string]$Remote,
    [string]$Message = "docs: publish Storybook",
    [switch]$DryRun
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot "common.ps1")

$marsRoot = $script:MarsRoot

if ([string]::IsNullOrWhiteSpace($Dir)) {
    $Dir = Join-Path $marsRoot "src\MARS.ClientUi\storybook-static"
}

if ($Branch -eq "main" -or $Branch -eq "master") {
    throw "deploy-storybook-pages: отказываюсь публиковать в $Branch."
}

if (-not (Test-Path $Dir -PathType Container)) {
    throw "deploy-storybook-pages: каталог сборки не найден: $Dir. Сначала соберите: cd src/MARS.ClientUi; `$env:STORYBOOK_BASE='/MARS/'; yarn build-storybook"
}

foreach ($required in "index.html", "iframe.html") {
    if (-not (Test-Path (Join-Path $Dir $required) -PathType Leaf)) {
        throw "deploy-storybook-pages: $Dir не похож на сборку Storybook (нет $required)."
    }
}

$token = $env:GITHUB_TOKEN
if ([string]::IsNullOrWhiteSpace($token)) {
    $token = $env:GH_PAGES_TOKEN
}

if ([string]::IsNullOrWhiteSpace($Remote)) {
    if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_REPOSITORY)) {
        $Remote = "https://github.com/$($env:GITHUB_REPOSITORY).git"
    }
    else {
        $originUrl = (& git -C $marsRoot remote get-url origin 2>$null)
        if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($originUrl)) {
            $Remote = $null
        }
        else {
            $Remote = ([string]$originUrl).Trim()
        }
    }
}

if ([string]::IsNullOrWhiteSpace($Remote)) {
    throw "deploy-storybook-pages: не удалось определить remote (-Remote, GITHUB_REPOSITORY или origin)."
}

if (-not [string]::IsNullOrWhiteSpace($token)) {
    if ($Remote -like "https://github.com/*") {
        $path = $Remote.Substring("https://github.com/".Length)
        $Remote = "https://x-access-token:$token@github.com/$path"
    }
    elseif ($Remote -notlike "https://*@github.com/*") {
        Write-Warning "deploy-storybook-pages: токен задан, но remote не GitHub; публикую без него."
    }
}

if ($DryRun) {
    $masked = $Remote -replace "x-access-token:[^@]+@", "x-access-token:***@"
    Write-Host "deploy-storybook-pages: dry-run"
    Write-Host "  каталог: $Dir"
    Write-Host "  ветка:   $Branch"
    Write-Host "  remote:  $masked"
    return
}

New-Item -ItemType File -Path (Join-Path $Dir ".nojekyll") -Force | Out-Null

# Ветка публикации — один коммит: прежняя история не нужна, а переиспользование
# `.git` после повторной сборки росло бы историей артефактов.
$gitDirectory = Join-Path $Dir ".git"
if (Test-Path -LiteralPath $gitDirectory) {
    Remove-Item -LiteralPath $gitDirectory -Recurse -Force
}

& git -C $Dir init -q
if ($LASTEXITCODE -ne 0) { throw "git init failed" }

& git -C $Dir checkout -q -B $Branch
if ($LASTEXITCODE -ne 0) { throw "git checkout failed" }

& git -C $Dir config user.name "github-actions[bot]"
if ($LASTEXITCODE -ne 0) { throw "git config user.name failed" }

& git -C $Dir config user.email "41898282+github-actions[bot]@users.noreply.github.com"
if ($LASTEXITCODE -ne 0) { throw "git config user.email failed" }

& git -C $Dir add -A
if ($LASTEXITCODE -ne 0) { throw "git add failed" }

& git -C $Dir diff --cached --quiet
$diffExit = $LASTEXITCODE
if ($diffExit -eq 0) {
    Write-Host "deploy-storybook-pages: изменений нет, публикация не нужна."
    return
}
if ($diffExit -ne 1) { throw "git diff --cached завершился с кодом $diffExit" }

& git -C $Dir commit -qm $Message
if ($LASTEXITCODE -ne 0) { throw "git commit failed" }

& git -C $Dir push -q --force $Remote $Branch
if ($LASTEXITCODE -ne 0) { throw "git push failed" }

Write-Host "deploy-storybook-pages: опубликовано в $Branch"
