param([string]$Suite = 'Regression')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$sdk = 'D:\缺氧mod开发\.tooling\dotnet8\dotnet.exe'
& $sdk run --project (Join-Path $root "tests/$Suite/$Suite.csproj") -c Release
if ($LASTEXITCODE -ne 0) { throw "$Suite tests failed ($LASTEXITCODE)." }
