<#
.SYNOPSIS
  Rebuilds (and verifies) the pinned time-zone data file used by StadensFall.Time (task 2.4, OD-15).
.DESCRIPTION
  The embedded NodaTime 3.3.7 data has Europe/Stockholm as a link to Europe/Berlin (IANA 2022b and later),
  which is wrong for Sweden before 1980 (docs/content-contracts.md 7.3.2). This script builds a NodaTime
  data file (.nzd) in which Europe/Stockholm is the real Swedish zone from the IANA `backzone` file:

    1. downloads the pinned IANA release tzdata2026f.tar.gz and verifies its SHA-256,
    2. derives a source directory: removes the single line "Link Europe/Berlin Europe/Stockholm" from
       `backward` and appends the Europe/Stockholm Zone block (6 lines) taken verbatim from `backzone`,
       each verified by a pinned SHA-256 (this is what `make PACKRATDATA=backzone PACKRATLIST=zone.tab`
       selects for Europe/Stockholm; no other zone is changed),
    3. clones the NodaTime source at the pinned tag and commit and builds its TZDB compiler,
    4. compiles the derived directory with the CLDR file windowsZones-49.xml (the mapping NodaTime 3.3.7 ships),
    5. verifies the SHA-256 of the result against the pinned value.

  Pinned sources and full SHA-256 values (Owner decision 2026-12-22: pinned SHA-256 is sufficient for development;
  independent verification of the IANA GPG signature is a release-readiness item, task 13.11):
    Source:            https://data.iana.org/time-zones/releases/tzdata2026f.tar.gz
    Tarball SHA-256:   01B4A91CEC5167ED48C11E8AB78F2048CEAD78CE94B0CAFCAD0AE8C5A3044D3D
    backzone block:    lines 1561-1566 (Zone Europe/Stockholm, 6 LF-terminated lines)
    Block SHA-256:     7F1456923E37E42042C6FC65E192FBD39AB30B7FAFB1EA2348659E65092300A1
    windowsZones-49:   B329FB0C7D2E54892D5ED2E880544287D31E721A2C2CE7435436D17CFED4370D
    Result .nzd:       77D192552598E5D03AEBF5CFDA17A81F2A19B455F83595BE83B2A47AC5667266
  Nothing is installed system-wide. All work happens in a temporary directory.
  Without -Update the result is compared with the committed file (verification). With -Update the
  committed file is overwritten (use only after deliberately changing a pin, then update
  docs/dependency-register.md and the temporal-policy identity).
  Needs: git, dotnet SDK 10, tar, internet access. Works in Windows PowerShell 5.1 and PowerShell 7.
#>
[CmdletBinding()]
param(
    [switch]$Update
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

# ---- Pins (all recorded in docs/dependency-register.md section 2.1) ----
$IanaRelease = '2026f'
$IanaUrl = "https://data.iana.org/time-zones/releases/tzdata$IanaRelease.tar.gz"
$IanaSha256 = '01B4A91CEC5167ED48C11E8AB78F2048CEAD78CE94B0CAFCAD0AE8C5A3044D3D'
$NodaTimeTag = '3.3.7'
$NodaTimeCommit = 'cee37f17fcb462d0d17c3374844e253c96e4a7cd'
$NodaTimeRepo = 'https://github.com/nodatime/nodatime.git'
$WindowsZonesFile = 'data/cldr/windowsZones-49.xml'
$WindowsZonesSha256 = 'B329FB0C7D2E54892D5ED2E880544287D31E721A2C2CE7435436D17CFED4370D'
$StockholmBlockSha256 = '7F1456923E37E42042C6FC65E192FBD39AB30B7FAFB1EA2348659E65092300A1'   # backzone, 6 lines, LF-terminated
$StockholmBlockFirstLine = 1561                                                               # in backzone of tzdata2026f
$NzdSha256 = '77D192552598E5D03AEBF5CFDA17A81F2A19B455F83595BE83B2A47AC5667266'

$repoRoot = Split-Path -Parent $PSScriptRoot
$target = Join-Path $repoRoot 'src/StadensFall.Time/Data/tzdb-2026f-stockholm-backzone.nzd'
$utf8 = New-Object System.Text.UTF8Encoding($false)
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

function Get-Sha256Hex([byte[]]$bytes) {
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try { return (($sha.ComputeHash($bytes) | ForEach-Object { $_.ToString('X2') }) -join '') } finally { $sha.Dispose() }
}
function Assert-Hash([string]$what, [string]$actual, [string]$expected) {
    if ($actual -ne $expected) { throw "$what SHA-256 mismatch. Expected $expected, got $actual." }
    Write-Host "  $what SHA-256 ok ($actual)"
}
function Invoke-Native([string]$exe, [string[]]$arguments) {
    & $exe @arguments
    if ($LASTEXITCODE -ne 0) { throw "$exe failed with exit code $LASTEXITCODE" }
}

$work = Join-Path ([System.IO.Path]::GetTempPath()) ("sf-tzdb-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try {
    Write-Host "Work directory: $work"

    Write-Host "1. IANA release $IanaRelease"
    $tarball = Join-Path $work "tzdata$IanaRelease.tar.gz"
    Invoke-WebRequest -Uri $IanaUrl -OutFile $tarball -UseBasicParsing
    Assert-Hash 'tzdata tarball' (Get-Sha256Hex ([System.IO.File]::ReadAllBytes($tarball))) $IanaSha256

    # The directory name must contain the version (the compiler infers the TZDB version from it).
    $src = Join-Path $work "tzdata$IanaRelease"
    New-Item -ItemType Directory -Path $src | Out-Null
    Invoke-Native 'tar' @('-xzf', $tarball, '-C', $src)

    Write-Host "2. Derived source (Europe/Stockholm from backzone)"
    $backzone = [System.IO.File]::ReadAllLines((Join-Path $src 'backzone'), $utf8)
    $index = $StockholmBlockFirstLine - 1
    if ($backzone[$index] -notmatch '^Zone\s+Europe/Stockholm\s') { throw "backzone line $StockholmBlockFirstLine is not the Europe/Stockholm Zone line." }
    $block = ($backzone[$index..($index + 5)] -join "`n") + "`n"
    Assert-Hash 'backzone Europe/Stockholm block' (Get-Sha256Hex $utf8.GetBytes($block)) $StockholmBlockSha256
    if ($backzone[$index + 6].Trim() -ne '') { throw 'The Europe/Stockholm block in backzone is longer than the pinned 6 lines.' }

    $backwardPath = Join-Path $src 'backward'
    $backward = [System.IO.File]::ReadAllText($backwardPath, $utf8)
    $linkPattern = "(?m)^Link\tEurope/Berlin\t\tEurope/Stockholm\n"
    if (([regex]::Matches($backward, $linkPattern)).Count -ne 1) { throw 'Expected exactly one "Link Europe/Berlin Europe/Stockholm" line in backward.' }
    [System.IO.File]::WriteAllText($backwardPath, [regex]::Replace($backward, $linkPattern, ''), $utf8)

    $europePath = Join-Path $src 'europe'
    $europe = [System.IO.File]::ReadAllText($europePath, $utf8)
    $header = "# Europe/Stockholm from backzone (IANA tzdata$IanaRelease, lines $StockholmBlockFirstLine-$($StockholmBlockFirstLine + 5)), verbatim.`n"
    [System.IO.File]::WriteAllText($europePath, $europe.TrimEnd("`n") + "`n`n" + $header + $block, $utf8)

    Write-Host "3. NodaTime $NodaTimeTag compiler"
    $nodaDir = Join-Path $work 'nodatime'
    Invoke-Native 'git' @('-c', 'advice.detachedHead=false', 'clone', '--quiet', '--depth', '1', '--branch', $NodaTimeTag, $NodaTimeRepo, $nodaDir)
    $head = (& git -C $nodaDir rev-parse HEAD).Trim()
    if ($head -ne $NodaTimeCommit) { throw "NodaTime tag $NodaTimeTag resolves to $head, expected $NodaTimeCommit." }
    Write-Host "  commit ok ($head)"
    $windowsZones = Join-Path $nodaDir $WindowsZonesFile
    Assert-Hash 'windowsZones file' (Get-Sha256Hex ([System.IO.File]::ReadAllBytes($windowsZones))) $WindowsZonesSha256
    $compilerOut = Join-Path $work 'compiler'
    Invoke-Native 'dotnet' @('build', (Join-Path $nodaDir 'src/NodaTime.TzdbCompiler'), '-c', 'Release', '-o', $compilerOut, '--nologo', '-v', 'q')

    Write-Host "4. Compile"
    $outBase = Join-Path $work 'result'
    Invoke-Native 'dotnet' @((Join-Path $compilerOut 'NodaTime.TzdbCompiler.dll'), '-s', $src, '-w', $windowsZones, '-o', $outBase)
    $nzd = "$outBase.nzd"

    Write-Host "5. Verify"
    Assert-Hash 'nzd' (Get-Sha256Hex ([System.IO.File]::ReadAllBytes($nzd))) $NzdSha256
    if ($Update) {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
        Copy-Item -LiteralPath $nzd -Destination $target -Force
        Write-Host "Written: $target"
    }
    else {
        if (-not (Test-Path -LiteralPath $target)) { throw "Committed data file missing: $target (run with -Update)." }
        Assert-Hash 'committed nzd' (Get-Sha256Hex ([System.IO.File]::ReadAllBytes($target))) $NzdSha256
        Write-Host 'The committed data file equals the rebuilt file.'
    }
}
finally {
    Remove-Item -Recurse -Force -LiteralPath $work -ErrorAction SilentlyContinue
}
