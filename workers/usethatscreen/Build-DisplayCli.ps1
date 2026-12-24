param(
    [Parameter(Mandatory)]
    [string]$Upstream,
    [string]$Cargo = 'cargo',
    [switch]$Offline
)

$ErrorActionPreference = 'Stop'
$commit = 'efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b'
$upstreamPath = (Resolve-Path -LiteralPath $Upstream).Path
$head = git -C $upstreamPath rev-parse HEAD
if ($LASTEXITCODE -ne 0 -or $head -ne $commit) {
    throw "O checkout de Use That Screen precisa estar em $commit."
}

$license = git -C $upstreamPath show "${commit}:LICENSE"
if ($LASTEXITCODE -ne 0 -or $license[0] -ne 'MIT License') {
    throw 'A licença do commit fixado não corresponde à esperada.'
}

$build = Join-Path ([IO.Path]::GetTempPath()) ('nexusbridge-display-' + [guid]::NewGuid().ToString('N'))
$source = Join-Path $build 'source'
$archive = Join-Path $build 'source.zip'
New-Item -ItemType Directory -Path $build | Out-Null
git -C $upstreamPath archive --format=zip --output=$archive $commit
if ($LASTEXITCODE -ne 0) { throw 'Não foi possível exportar o commit fixado.' }
Expand-Archive -LiteralPath $archive -DestinationPath $source

$patch = Join-Path $PSScriptRoot 'nexus-control.patch'
Push-Location -LiteralPath $source
try {
    # Skip parent Git discovery and scope the patch to this freshly exported source tree.
    git init --quiet
    if ($LASTEXITCODE -ne 0) { throw 'Não foi possível preparar a cópia externa.' }
    git apply --check $patch
    if ($LASTEXITCODE -ne 0) { throw 'A adaptação não corresponde ao código fixado.' }
    git apply $patch
    if ($LASTEXITCODE -ne 0) { throw 'Não foi possível aplicar a adaptação.' }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'nexus_vdd.rs') -Destination (Join-Path $source 'windows/src/win/nexus_vdd.rs')
} finally {
    Pop-Location
}

$target = if ($env:CARGO_TARGET_DIR -and [IO.Path]::IsPathFullyQualified($env:CARGO_TARGET_DIR)) {
    $env:CARGO_TARGET_DIR
} else { Join-Path $build 'target' }
$cargoArgs = @('build', '--locked', '--manifest-path', (Join-Path $source 'windows/Cargo.toml'),
    '--target-dir', $target, '--bin', 'usethatscreen-win')
if ($Offline) { $cargoArgs += '--offline' }
& $Cargo @cargoArgs | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Falha no build Rust. Cópia preservada em $build." }
$binary = Join-Path $target 'debug/usethatscreen-win.exe'
Copy-Item -LiteralPath (Join-Path $source 'LICENSE') -Destination (Join-Path $target 'debug/LICENSE-usethatscreen.txt')
& (Join-Path $PSScriptRoot '../../packaging/Copy-CargoNotices.ps1') -Manifest (Join-Path $source 'windows/Cargo.toml') `
    -Output (Split-Path -Parent $binary) -Cargo $Cargo -Offline:$Offline
$binary
