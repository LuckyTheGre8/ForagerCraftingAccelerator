<#
.SYNOPSIS
    Packages Forager Crafting Accelerator (desktop executable, native x86/x64 DLLs & injector,
    version profiles, docs, and SHA256SUMS.txt) into dist/.
#>
[CmdletBinding()]
param(
    [ValidateSet("x86", "x64")]
    [string]$Arch = "x86",

    [ValidateSet("Release")]
    [string]$Configuration = "Release",

    [string]$Version = "0.9.0-rc1"
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$StageName = "ForagerCraftingAccelerator-$Version-$Arch"
$StageDir = Join-Path $RepoRoot "dist\$StageName"
$NativeBinDir = Join-Path $RepoRoot "build\native-$Arch\bin\$Arch\$Configuration"
$DesktopProj = Join-Path $RepoRoot "src\Desktop\ForagerCraftingAccelerator.Desktop.csproj"

if (Test-Path $StageDir) {
    Remove-Item -Path $StageDir -Recurse -Force
}
New-Item -ItemType Directory -Path $StageDir -Force | Out-Null

Write-Host "=== Publishing WPF Desktop ($Configuration) ===" -ForegroundColor Cyan
dotnet publish $DesktopProj -c $Configuration -o $StageDir --no-restore
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

Write-Host "=== Staging Native Binaries ($Arch) ===" -ForegroundColor Cyan
$StageNative = Join-Path $StageDir "native\$Arch"
New-Item -ItemType Directory -Path $StageNative -Force | Out-Null
foreach ($artifact in @("ForagerHook.$Arch.dll", "Injector.$Arch.exe", "FcaDiag.$Arch.exe")) {
    $src = Join-Path $NativeBinDir $artifact
    if (-not (Test-Path $src)) {
        throw "Missing required native binary: $src"
    }
    Copy-Item -LiteralPath $src -Destination (Join-Path $StageNative $artifact) -Force
}

Write-Host "=== Staging Profiles & Docs ===" -ForegroundColor Cyan
Copy-Item -Path (Join-Path $RepoRoot "profiles") -Destination (Join-Path $StageDir "profiles") -Recurse -Force
Copy-Item -Path (Join-Path $RepoRoot "docs") -Destination (Join-Path $StageDir "docs") -Recurse -Force
Copy-Item -LiteralPath (Join-Path $RepoRoot "README.md") -Destination (Join-Path $StageDir "README.md") -Force

Write-Host "=== Generating SHA256SUMS.txt ===" -ForegroundColor Cyan
$sumsPath = Join-Path $StageDir "SHA256SUMS.txt"
$lines = Get-ChildItem -Path $StageDir -Recurse -File |
    Sort-Object FullName |
    ForEach-Object {
        $rel = $_.FullName.Substring($StageDir.Length + 1).Replace('\', '/')
        $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $rel"
    }
$lines | Set-Content -Path $sumsPath -Encoding UTF8

$zipPath = Join-Path $RepoRoot "dist\$StageName.zip"
if (Test-Path $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
Compress-Archive -Path $StageDir -DestinationPath $zipPath -Force

Write-Host "`nPackaged successfully: $zipPath" -ForegroundColor Green
Write-Host "Files hashed in SHA256SUMS.txt: $($lines.Count)"
