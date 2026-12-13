param([string]$Version = '0.2.6')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid version.' }
$dist = [IO.Path]::GetFullPath((Join-Path $root 'dist'))
$stage = Join-Path $dist ("staging-" + [guid]::NewGuid().ToString('N'))
$payload = Join-Path $stage 'BaiyePressureFlow'
New-Item -ItemType Directory -Path $payload -Force | Out-Null
$dll = Join-Path $root 'bin/Release/netstandard2.1/BaiyePressureFlow.dll'
if ([Reflection.AssemblyName]::GetAssemblyName($dll).Name -ne 'BaiyePressureFlow') { throw 'Wrong mod DLL.' }
foreach ($name in @('README.md','CHANGELOG.md','mod.yaml','mod_info.yaml')) { Copy-Item -LiteralPath (Join-Path $root $name) -Destination $payload }
Copy-Item -LiteralPath $dll -Destination $payload
foreach ($name in @('PLib.dll','PLib-LICENSE.txt')) { Copy-Item -LiteralPath (Join-Path $root "lib/$name") -Destination $payload }
New-Item -ItemType Directory -Path (Join-Path $payload 'docs') | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'docs/playtest.md') -Destination (Join-Path $payload 'docs')
$assets = Get-ChildItem -LiteralPath (Join-Path $root 'anim/assets') -File -Recurse
if ($assets.Count -ne 48) { throw 'Expected exactly 48 compiled animation files.' }
foreach ($asset in $assets) {
    if ($asset.Name -notmatch '^baiye_pressure_(liquid|gas)_(pump|pipe|bridge|valve|shutoff|adapter|vent|thermostat)(_anim\.bytes|_build\.bytes|\.png)$') { throw "Unexpected asset $($asset.Name)" }
    $relative = [IO.Path]::GetRelativePath($root,$asset.FullName)
    $dest = Join-Path $payload $relative
    New-Item -ItemType Directory -Path (Split-Path -Parent $dest) -Force | Out-Null
    Copy-Item -LiteralPath $asset.FullName -Destination $dest
}
$expected = @{}
$manifest = foreach ($file in (Get-ChildItem -LiteralPath $payload -File -Recurse | Sort-Object FullName)) {
    $relative = [IO.Path]::GetRelativePath($payload,$file.FullName).Replace('\','/')
    $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $expected["BaiyePressureFlow/$relative"] = $hash
    "$hash  $relative"
}
$manifestFile = Join-Path $payload 'files.sha256'
[IO.File]::WriteAllLines($manifestFile,[string[]]$manifest,[Text.UTF8Encoding]::new($false))
$expected['BaiyePressureFlow/files.sha256'] = (Get-FileHash -LiteralPath $manifestFile -Algorithm SHA256).Hash.ToLowerInvariant()
$zip = Join-Path $dist "BaiyePressureFlow-$Version.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip }
[IO.Compression.ZipFile]::CreateFromDirectory($payload,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    if ($archive.Entries.Count -ne $expected.Count) { throw 'ZIP file count mismatch.' }
    foreach ($entry in $archive.Entries) {
        if (-not $expected.ContainsKey($entry.FullName)) { throw "Unexpected ZIP entry $($entry.FullName)" }
        $stream=$entry.Open(); $sha=[Security.Cryptography.SHA256]::Create()
        try { $hash=[Convert]::ToHexString($sha.ComputeHash($stream)).ToLowerInvariant() } finally { $stream.Dispose();$sha.Dispose() }
        if ($hash -ne $expected[$entry.FullName]) { throw "ZIP hash mismatch $($entry.FullName)" }
    }
} finally { $archive.Dispose() }
$zipHash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$zip.sha256","$zipHash  $([IO.Path]::GetFileName($zip))`n",[Text.UTF8Encoding]::new($false))
Write-Output "PACKAGE $zip"
Write-Output "VERIFIED $($expected.Count) ZIP entries, every file SHA256; only mod/PLib DLLs, user docs, metadata and original assets."
Write-Output "SHA256 $zipHash"
