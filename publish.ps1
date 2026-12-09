param(
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_CLI_HOME = "$env:TEMP\dotnet-home"

Write-Host "=== PersonalOS Release Build & Publish ===" -ForegroundColor Cyan

if (-not $SkipTests) {
    Write-Host "Running xUnit test suite..." -ForegroundColor Yellow
    dotnet test PersonalOS.sln --configuration Release --no-restore --disable-build-servers -m:1
    if ($LASTEXITCODE -ne 0) { throw "Tests failed. Aborting publish." }
}

$publishOut = Join-Path $PSScriptRoot "publish\win-x64"
if (Test-Path $publishOut) { Remove-Item $publishOut -Recurse -Force }

Write-Host "Publishing self-contained Windows x64 single-file executable..." -ForegroundColor Yellow
dotnet publish src/PersonalOS.Desktop/PersonalOS.Desktop.csproj `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    --no-restore `
    --disable-build-servers `
    -m:1 `
    -o $publishOut

if ($LASTEXITCODE -ne 0) { throw "Publish failed." }

Write-Host "Published successfully to: $publishOut" -ForegroundColor Green

$iscc = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if ($iscc) {
    Write-Host "Building PersonalOS-Setup.exe with Inno Setup..." -ForegroundColor Yellow
    & $iscc (Join-Path $PSScriptRoot "installer\PersonalOS.iss")
} else {
    Write-Host "Inno Setup 6 not detected on PATH. Run ISCC.exe on installer\PersonalOS.iss once Inno Setup is installed." -ForegroundColor DarkYellow
}
