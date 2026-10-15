param([string]$GameManaged = 'D:\steam\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
& 'D:\缺氧mod开发\.tooling\dotnet8\dotnet.exe' build (Join-Path $root 'PressureFlow.csproj') -c Release "-p:GameManaged=$GameManaged" -v:q
if ($LASTEXITCODE -ne 0) { throw "Compilation failed ($LASTEXITCODE)." }
