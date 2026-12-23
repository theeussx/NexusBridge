param(
    [Parameter(Mandatory)][string]$VirtualCamera,
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference = 'Stop'
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$vs = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath
if (-not $vs) { throw 'MSBuild com toolset MSVC e Windows SDK é necessário.' }
$msbuild = Join-Path $vs 'MSBuild/Current/Bin/MSBuild.exe'
$toolset = (Get-ChildItem "$vs/MSBuild/Microsoft/VC/*/Platforms/x64/PlatformToolsets/*" -Directory |
    Where-Object Name -match '^v[0-9]+$' | Sort-Object Name | Select-Object -Last 1).Name
if (-not $toolset) { throw 'Toolset MSVC x64 ausente.' }
& $msbuild (Join-Path $VirtualCamera 'softcam.sln') /p:Configuration=Release /p:Platform=x64 "/p:PlatformToolset=$toolset" /t:softcam /m /v:minimal /nologo | Out-Host
if ($LASTEXITCODE) { throw 'Falha no build DirectShow x64.' }
Copy-Item -LiteralPath (Join-Path $VirtualCamera 'dist/bin/x64/NexusCamera.dll') -Destination $Output
