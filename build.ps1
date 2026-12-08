param(
    [string]$GameDir = 'D:\Program Files (x86)\Steam\steamapps\common\A1',
    [switch]$Deploy
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

$env:DOTNET_CLI_HOME = Join-Path $root '.dotnet'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_NOLOGO = '1'

dotnet build (Join-Path $root 'src\WorldApartClearScreen.csproj') -c Release -p:GameDir="$GameDir"
if ($LASTEXITCODE -ne 0) { throw "build failed" }

$dll = Join-Path $root 'src\bin\Release\WorldApartClearScreen.dll'
if ($Deploy) {
    $dst = Join-Path $GameDir 'BepInEx\plugins\WorldApartClearScreen'
    New-Item -ItemType Directory -Force -Path $dst | Out-Null
    Copy-Item -LiteralPath $dll -Destination (Join-Path $dst 'WorldApartClearScreen.dll') -Force
    Write-Host "deployed to $dst"
}

Write-Host "built: $dll"
