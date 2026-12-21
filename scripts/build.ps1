<#
.SYNOPSIS
    Unified build script for Forager Crafting Accelerator (managed .NET 10 + native C++20).
.PARAMETER Arch
    Target native architecture: x86 (default, matches detected Forager.exe) or x64.
.PARAMETER Configuration
    Build configuration: Debug or Release.
.PARAMETER SkipTests
    Skip running automated tests after building.
.PARAMETER SkipNative
    Skip configuring/building native CMake targets.
.PARAMETER SkipManaged
    Skip building the .NET 10 solution.
#>
[CmdletBinding()]
param(
    [ValidateSet("x86", "x64")]
    [string]$Arch = "x86",

    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",

    [switch]$SkipTests,
    [switch]$SkipNative,
    [switch]$SkipManaged
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$NativeSrc = Join-Path $RepoRoot "src\Native"
$NativeBuild = Join-Path $RepoRoot "build\native-$Arch"
$SlnPath = Join-Path $RepoRoot "ForagerCraftingAccelerator.sln"

Write-Host "=== Forager Crafting Accelerator Build ===" -ForegroundColor Cyan
Write-Host "Arch: $Arch | Config: $Configuration"

if (-not $SkipNative) {
    Write-Host "`n--- Native Build ($Arch / $Configuration) ---" -ForegroundColor Yellow
    if (-not (Get-Command cmake -ErrorAction SilentlyContinue)) {
        throw "CMake is not installed or not in PATH."
    }

    $cmakeArch = if ($Arch -eq "x86") { "Win32" } else { "x64" }
    cmake -S $NativeSrc -B $NativeBuild -A $cmakeArch
    if ($LASTEXITCODE -ne 0) { throw "CMake configure failed for $Arch." }

    cmake --build $NativeBuild --config $Configuration
    if ($LASTEXITCODE -ne 0) { throw "CMake build failed for $Arch ($Configuration)." }

    if (-not $SkipTests) {
        ctest --test-dir $NativeBuild -C $Configuration --output-on-failure
        if ($LASTEXITCODE -ne 0) { throw "Native tests failed." }
    }
}

if (-not $SkipManaged) {
    Write-Host "`n--- Managed .NET 10 Build ($Configuration) ---" -ForegroundColor Yellow
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        throw "dotnet CLI is not installed or not in PATH."
    }
    $sdks = dotnet --list-sdks
    if (-not $sdks) {
        throw "No .NET SDK is installed (only runtimes found). Install .NET 10 SDK first."
    }

    dotnet restore $SlnPath
    if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed." }

    dotnet build $SlnPath -c $Configuration --no-restore
    if ($LASTEXITCODE -ne 0) { throw "dotnet build failed." }

    if (-not $SkipTests) {
        dotnet test $SlnPath -c $Configuration --no-build --verbosity normal
        if ($LASTEXITCODE -ne 0) { throw "Managed tests failed." }
    }
}

Write-Host "`nBuild completed successfully." -ForegroundColor Green
