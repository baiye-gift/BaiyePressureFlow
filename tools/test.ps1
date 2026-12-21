param(
    [ValidateSet('All','Regression','Native','TransportNative')][string]$Suite = 'All',
    [string]$Sdk = 'D:\缺氧mod开发\.tooling\dotnet8\dotnet.exe'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$suites = if ($Suite -eq 'All') { @('Regression','Native','TransportNative') } else { @($Suite) }
# Keep Harmony detours active when the test host warms up native graph methods.
$previousTiering = $env:DOTNET_TieredCompilation
try {
    $env:DOTNET_TieredCompilation = '0'
    foreach ($name in $suites) {
        & $Sdk run --project (Join-Path $root "tests/$name/$name.csproj") -c Release
        if ($LASTEXITCODE -ne 0) { throw "$name tests failed ($LASTEXITCODE)." }
    }
} finally {
    $env:DOTNET_TieredCompilation = $previousTiering
}
