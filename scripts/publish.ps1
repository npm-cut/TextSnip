<#
.SYNOPSIS
    Builds TextSnip.exe, a single file that runs without installing .NET.
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
#>
$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root "publish"

dotnet publish (Join-Path $root "src\TextSnip\TextSnip.csproj") `
    --configuration Release `
    --runtime win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    --output $output

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

Write-Host ""
Write-Host "Done: $output\TextSnip.exe"
