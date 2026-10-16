param(
    [string]$Python = 'C:\Users\Administrator\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe',
    [string]$Kanimal = 'D:\缺氧mod开发\ForbiddenTechnologyPack\tools\kanimal-cli.exe'
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $Python)) { throw 'Pass -Python for Python with Pillow installed.' }
if (-not (Test-Path -LiteralPath $Kanimal)) { throw 'Pass -Kanimal for the existing kanimal-cli compiler.' }
& $Python -s (Join-Path $PSScriptRoot 'build-assets.py') --kanimal $Kanimal
if ($LASTEXITCODE -ne 0) { throw 'Original asset build failed.' }
& $Python -s (Join-Path $PSScriptRoot 'verify-assets.py')
if ($LASTEXITCODE -ne 0) { throw 'Native asset verification failed.' }
