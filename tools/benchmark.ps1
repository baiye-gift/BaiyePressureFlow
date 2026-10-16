param([string]$Sdk = 'D:\缺氧mod开发\.tooling\dotnet8\dotnet.exe')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$priorPressureTiering=$env:DOTNET_TieredCompilation
try {
$env:DOTNET_TieredCompilation='0'
& $Sdk run --project (Join-Path $root 'tests/TransportNative/TransportNative.csproj') -c Release -- --benchmark
if ($LASTEXITCODE -ne 0) { throw "Native benchmark failed ($LASTEXITCODE)." }

} finally { $env:DOTNET_TieredCompilation=$priorPressureTiering }
