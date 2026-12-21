<#
.SYNOPSIS
  The one fast build, test and validation command (task 1.7, R15.1, R15.2, R15.4).

.DESCRIPTION
  Runs, in order, and stops with a non-zero exit code at the first failing step:
    1. restore in locked mode (NuGet lock files are committed, see docs/development-setup.md)
    2. build (Release by default, warnings are errors via Directory.Build.props)
    3. deterministic tests; tests with trait Category=LocalInference are always excluded
    4. content validation (placeholder until task 2.9, see Invoke-ContentValidation)

  Not part of this command: Godot editor/export, the real-model evaluation suite and
  other integration suites. Run those separately (docs/development-setup.md).
  Works in Windows PowerShell 5.1 and PowerShell 7 (pwsh), on Windows and Linux.

.PARAMETER Solution
  Solution to build and test. Default: StadensFall.slnx (includes the Godot host project).

.PARAMETER Configuration
  Build configuration. Default: Release.

.PARAMETER UpdateLockFiles
  Restore without locked mode and regenerate packages.lock.json files. Use only after
  deliberately changing a package or package version, then commit the lock files.
#>
[CmdletBinding()]
param(
    [string]$Solution = 'StadensFall.slnx',
    [string]$Configuration = 'Release',
    [switch]$UpdateLockFiles
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot

# The real-model suite is opt-in through this variable. The fast command never runs it,
# even when the variable is set in the calling shell.
$env:STADENSFALL_RUN_LOCAL_INFERENCE = $null
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'

function Invoke-Step {
    param([string]$Name, [scriptblock]$Action)
    Write-Host ""
    Write-Host "=== $Name ===" -ForegroundColor Cyan
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    & $Action
    if ($LASTEXITCODE -ne 0) {
        throw "Step failed: $Name (exit code $LASTEXITCODE)"
    }
    Write-Host ("--- {0} ok ({1:n1}s)" -f $Name, $watch.Elapsed.TotalSeconds) -ForegroundColor Green
}

# Placeholder. Task 2.9 replaces this function with the real content validator.
# Until then it only checks that content/ holds no packages, so that adding content without
# a validator is noticed instead of passing silently.
function Invoke-ContentValidation {
    $contentDir = Join-Path $repoRoot 'content'
    $unexpected = @()
    if (Test-Path $contentDir) {
        $unexpected = @(Get-ChildItem -Path $contentDir -Force -Recurse -File |
            Where-Object { $_.Name -ne 'README.md' -and $_.Name -ne '.gitkeep' })
    }
    if ($unexpected.Count -gt 0) {
        Write-Host "Content files found but no content validator exists yet (task 2.9):"
        $unexpected | ForEach-Object { Write-Host "  $($_.FullName)" }
        $global:LASTEXITCODE = 1
        return
    }
    Write-Host "Content validation: no content packages yet. The real validator arrives at task 2.9."
    $global:LASTEXITCODE = 0
}

try {
    $total = [System.Diagnostics.Stopwatch]::StartNew()

    Invoke-Step 'Restore' {
        if ($UpdateLockFiles) {
            dotnet restore $Solution --force-evaluate
        } else {
            dotnet restore $Solution --locked-mode
        }
    }

    Invoke-Step "Build ($Configuration)" {
        dotnet build $Solution --configuration $Configuration --no-restore
    }

    Invoke-Step 'Deterministic tests (Category=LocalInference excluded)' {
        dotnet test --solution $Solution --configuration $Configuration --no-build `
            --filter-not-trait 'Category=LocalInference'
    }

    Invoke-Step 'Content validation' { Invoke-ContentValidation }

    Write-Host ""
    Write-Host ("verify: all steps passed in {0:n1}s" -f $total.Elapsed.TotalSeconds) -ForegroundColor Green
    exit 0
}
catch {
    Write-Host ""
    Write-Host "verify: FAILED. $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
finally {
    Pop-Location
}
