param(
    [Parameter(Mandatory)][string]$DesktopPublish,
    [Parameter(Mandatory)][string]$DisplayCli,
    [Parameter(Mandatory)][string]$CaptureArtifacts,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [switch]$OmitCameraFilter
)

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$desktop = (Resolve-Path -LiteralPath $DesktopPublish).Path
$display = (Resolve-Path -LiteralPath $DisplayCli).Path
$capture = (Resolve-Path -LiteralPath $CaptureArtifacts).Path
if (-not (Test-Path -LiteralPath (Join-Path $desktop 'NexusBridge.exe') -PathType Leaf) -or
    -not (Test-Path -LiteralPath (Join-Path $desktop 'coreclr.dll') -PathType Leaf)) {
    throw 'Use o publish autocontido win-x64 de NexusBridge.Desktop.'
}
$displayInventory = & $display nexus-monitors 2>$null
if ($LASTEXITCODE -or $displayInventory -notcontains 'nexus-display-control=1' -or
    $displayInventory -notcontains 'nexus-display-auto-mode=1' -or
    $displayInventory -notcontains 'nexus-display-vdd-lease=1' -or
    $displayInventory -notcontains 'nexus-display-vdd-idle=1') {
    throw 'A CLI precisa incluir controle de sessão, ajuste de resolução e configuração MttVDD do Nexus.'
}
$displayNotices = Join-Path (Split-Path -Parent $display) 'licenses'
if (-not (Test-Path -LiteralPath (Join-Path $displayNotices 'cargo-dependencies.tsv') -PathType Leaf)) {
    throw 'Gere o inventário do motor de tela com Build-DisplayCli.ps1.'
}
$server = Join-Path $capture 'scrcpy-server'
if ((Get-FileHash -LiteralPath $server -Algorithm SHA256).Hash -ne 'DEACB991ED2509715160FFDC7907E47B4160EB30D1566217E9047FD5B8850CAE') {
    throw 'O servidor scrcpy difere do artefato 4.1 fixado.'
}
$captureRequired = @('nexus-capture.exe', 'scrcpy-server', 'licenses')
if (-not $OmitCameraFilter) { $captureRequired += 'NexusCamera.dll' }
foreach ($name in $captureRequired) {
    if (-not (Test-Path -LiteralPath (Join-Path $capture $name))) { throw "Artefato faltando: $name" }
}
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
$packageName = if ($OmitCameraFilter) { 'NexusBridge-Windows-x64-preview' } else { 'NexusBridge-Windows-x64' }
$package = Join-Path $OutputDirectory $packageName
$zip = "$package.zip"
if ((Test-Path -LiteralPath $package) -or (Test-Path -LiteralPath $zip)) {
    throw 'Escolha uma pasta de saída nova para preservar o pacote existente.'
}
[IO.Directory]::CreateDirectory($package) | Out-Null
Get-ChildItem -LiteralPath $desktop | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination $package -Recurse
}
$displayTarget = Join-Path $package 'workers/display'
$captureTarget = Join-Path $package 'workers/capture'
[IO.Directory]::CreateDirectory($displayTarget) | Out-Null
[IO.Directory]::CreateDirectory($captureTarget) | Out-Null
Copy-Item -LiteralPath $display -Destination (Join-Path $displayTarget 'usethatscreen-win.exe')
Copy-Item -LiteralPath (Join-Path $repository 'workers/usethatscreen/LICENSE') -Destination (Join-Path $displayTarget 'UseThatScreen-MIT.txt')
Copy-Item -LiteralPath $displayNotices -Destination $displayTarget -Recurse
foreach ($name in $captureRequired) {
    Copy-Item -LiteralPath (Join-Path $capture $name) -Destination $captureTarget -Recurse
}
Copy-Item -LiteralPath (Join-Path $repository 'workers/plugcam/Manage-NexusCamera.ps1') -Destination $captureTarget
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Comece-aqui.html') -Destination $package
Copy-Item -LiteralPath (Join-Path $repository 'src/NexusBridge.Desktop/Assets/NexusBridge.png') -Destination (Join-Path $package 'NexusBridge.png')
Copy-Item -LiteralPath (Join-Path $repository 'THIRD_PARTY_NOTICES.md') -Destination $package
$license = Join-Path $repository 'LICENSE'
if (Test-Path -LiteralPath $license -PathType Leaf) { Copy-Item -LiteralPath $license -Destination $package }

$binaries = @('NexusBridge.exe', 'workers/display/usethatscreen-win.exe',
    'workers/capture/nexus-capture.exe', 'workers/capture/scrcpy-server')
if (-not $OmitCameraFilter) { $binaries += 'workers/capture/NexusCamera.dll' }
$hashes = foreach ($binary in $binaries) {
    $hash = Get-FileHash -LiteralPath (Join-Path $package $binary) -Algorithm SHA256
    "$($hash.Hash.ToLowerInvariant())  $binary"
}
$hashes | Set-Content -LiteralPath (Join-Path $package 'SHA256SUMS.txt') -Encoding ascii
Compress-Archive -LiteralPath $package -DestinationPath $zip -CompressionLevel Optimal
$archiveHash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
"$archiveHash  $([IO.Path]::GetFileName($zip))" | Set-Content -LiteralPath "$zip.sha256" -Encoding ascii
Get-Item -LiteralPath $zip | Select-Object -ExpandProperty FullName
