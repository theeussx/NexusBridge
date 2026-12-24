param(
    [Parameter(Mandatory)][string]$Upstream,
    [string]$Cargo = 'cargo',
    [switch]$Offline,
    [switch]$Test,
    [switch]$SkipCameraFilter,
    [switch]$PrepareOnly
)

$ErrorActionPreference = 'Stop'
$commit = '7443fd4cdd13c04221c9e6563748df08b02dddee'
$upstreamPath = (Resolve-Path -LiteralPath $Upstream).Path
if ((git -C $upstreamPath rev-parse HEAD) -ne $commit -or $LASTEXITCODE) {
    throw "O checkout Plugcam precisa estar em $commit."
}
$work = Join-Path ([IO.Path]::GetTempPath()) ('nexus-capture-' + [guid]::NewGuid().ToString('N'))
$reference = Join-Path $work 'reference'
$worker = Join-Path $work 'worker'
$output = Join-Path $work 'output'
$archive = Join-Path $work 'reference.zip'
New-Item -ItemType Directory -Path $reference, $worker, $output, (Join-Path $output 'licenses') | Out-Null
git -C $upstreamPath archive --format=zip --output=$archive $commit src-tauri/src src-tauri/resources app/src/lib/crop-cases.json vcam LICENSE THIRD_PARTY_NOTICES.md
if ($LASTEXITCODE) { throw 'Falha ao exportar o commit Plugcam.' }
Expand-Archive -LiteralPath $archive -DestinationPath $reference
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'src') -Destination $worker -Recurse
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Cargo.toml'), (Join-Path $PSScriptRoot 'Cargo.lock') -Destination $worker
New-Item -ItemType Directory (Join-Path $worker 'src/scrcpy'), (Join-Path $work 'app/src/lib') | Out-Null
$upstreamSources = Join-Path $reference 'src-tauri/src'
foreach ($file in 'audio.rs','decode.rs','frame.rs','vmic.rs','scrcpy/protocol.rs') {
    Copy-Item -LiteralPath (Join-Path $upstreamSources $file) -Destination (Join-Path $worker "src/$file")
}
Copy-Item -LiteralPath (Join-Path $reference 'app/src/lib/crop-cases.json') -Destination (Join-Path $work 'app/src/lib')
& (Join-Path $PSScriptRoot 'Adapt-CaptureSources.ps1') -Worker $worker -VirtualCamera (Join-Path $reference 'vcam')

$jar = Join-Path $reference 'src-tauri/resources/scrcpy-server'
$expected = 'DEACB991ED2509715160FFDC7907E47B4160EB30D1566217E9047FD5B8850CAE'
if ((Get-FileHash -LiteralPath $jar -Algorithm SHA256).Hash -ne $expected) {
    throw 'O SHA-256 do scrcpy-server 4.1 não corresponde ao commit auditado.'
}
Copy-Item -LiteralPath $jar -Destination $output
Copy-Item -LiteralPath (Join-Path $reference 'LICENSE') -Destination (Join-Path $output 'licenses/Plugcam-LICENSE.txt')
Copy-Item -LiteralPath (Join-Path $reference 'THIRD_PARTY_NOTICES.md') -Destination (Join-Path $output 'licenses/Plugcam-THIRD-PARTY.md')
Copy-Item -LiteralPath (Join-Path $reference 'src-tauri/resources/licenses/scrcpy-LICENSE.txt'), (Join-Path $reference 'src-tauri/resources/licenses/softcam-LICENSE.txt') -Destination (Join-Path $output 'licenses')
if ($PrepareOnly) { $work; return }

$manifest = Join-Path $worker 'Cargo.toml'
$targetDir = if ($env:CARGO_TARGET_DIR -and [IO.Path]::IsPathFullyQualified($env:CARGO_TARGET_DIR)) {
    $env:CARGO_TARGET_DIR
} else { Join-Path $work 'target' }
$flags = @('--locked', '--manifest-path', $manifest, '--target-dir', $targetDir)
if ($Offline) { $flags += '--offline' }
& $Cargo build @flags | Out-Host
if ($LASTEXITCODE) { throw "Falha no build Rust em $work." }
if ($Test) {
    & $Cargo test @flags | Out-Host
    if ($LASTEXITCODE) { throw "Falha nos testes Rust em $work." }
}
Copy-Item -LiteralPath (Join-Path $targetDir 'debug/nexus-capture.exe') -Destination $output
& (Join-Path $PSScriptRoot '../../packaging/Copy-CargoNotices.ps1') -Manifest $manifest -Output $output -Cargo $Cargo -Offline:$Offline
if (-not $SkipCameraFilter) {
    & (Join-Path $PSScriptRoot 'Build-NexusCamera.ps1') -VirtualCamera (Join-Path $reference 'vcam') -Output $output
}
$output
