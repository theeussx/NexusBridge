param(
    [Parameter(Mandatory)][string]$DisplayUpstream,
    [Parameter(Mandatory)][string]$CaptureUpstream,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$Cargo = 'cargo',
    [string]$DotNet = 'dotnet',
    [switch]$Offline
)

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$displaySource = (Resolve-Path -LiteralPath $DisplayUpstream).Path
$captureSource = (Resolve-Path -LiteralPath $CaptureUpstream).Path
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
$work = Join-Path ([IO.Path]::GetTempPath()) ('nexus-public-build-' + [guid]::NewGuid().ToString('N'))
$desktop = Join-Path $work 'desktop'

$prefixes = @($env:USERPROFILE, [IO.Path]::GetTempPath(), $repository, $env:CARGO_HOME) |
    Where-Object { $_ } | ForEach-Object { $_.TrimEnd('\', '/') }
$flags = foreach ($prefix in $prefixes) {
    "--remap-path-prefix=$prefix=/nexusbridge-build"
    "--remap-path-prefix=$($prefix.Replace('\', '/'))=/nexusbridge-build"
}
$previousFlags = $env:CARGO_ENCODED_RUSTFLAGS
$previousDebug = $env:CARGO_PROFILE_DEV_DEBUG
try {
    $env:CARGO_ENCODED_RUSTFLAGS = $flags -join [char]31
    $env:CARGO_PROFILE_DEV_DEBUG = '0'
    $display = & (Join-Path $repository 'workers/usethatscreen/Build-DisplayCli.ps1') `
        -Upstream $displaySource -Cargo $Cargo -Offline:$Offline
    $capture = & (Join-Path $repository 'workers/plugcam/Build-Capture.ps1') `
        -Upstream $captureSource -Cargo $Cargo -Offline:$Offline -SkipCameraFilter
} finally {
    $env:CARGO_ENCODED_RUSTFLAGS = $previousFlags
    $env:CARGO_PROFILE_DEV_DEBUG = $previousDebug
}

& $DotNet publish (Join-Path $repository 'src/NexusBridge.Desktop/NexusBridge.Desktop.csproj') `
    -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false `
    -p:MSBuildEnableWorkloadResolver=false "-p:PathMap=$repository=/nexusbridge" `
    --artifacts-path (Join-Path $work 'dotnet') -o $desktop | Out-Host
if ($LASTEXITCODE) { throw "Falha no publish do Windows. Cópia preservada em $work." }

# Review the extracted package before copying it to the requested destination.
$staging = Join-Path $work 'packages'
$zip = & (Join-Path $PSScriptRoot 'Build-WindowsPackage.ps1') -DesktopPublish $desktop `
    -DisplayCli $display -CaptureArtifacts $capture -OutputDirectory $staging -OmitCameraFilter
$name = 'NexusBridge-Windows-x64-preview'
$folder = Join-Path $staging $name
& (Join-Path $PSScriptRoot 'Test-PublicWindowsPackage.ps1') -PackageDirectory $folder -PrivatePath $prefixes | Out-Host

[IO.Directory]::CreateDirectory($output) | Out-Null
$target = Join-Path $output ([IO.Path]::GetFileName($zip))
if (Test-Path -LiteralPath $target) { throw 'Escolha um diretório de saída novo.' }
[IO.File]::Copy($zip, $target, $false)
[IO.File]::Copy("$zip.sha256", "$target.sha256", $false)
$target
