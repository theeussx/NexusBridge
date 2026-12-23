param(
    [Parameter(Mandatory)][string]$Manifest,
    [Parameter(Mandatory)][string]$Output,
    [string]$Cargo = 'cargo',
    [switch]$Offline
)
$ErrorActionPreference = 'Stop'
$flags = @('--locked', '--manifest-path', $Manifest, '--format-version', '1', '--filter-platform', 'x86_64-pc-windows-msvc')
if ($Offline) { $flags += '--offline' }
$rawMetadata = & $Cargo metadata @flags
if ($LASTEXITCODE) { throw 'Não foi possível inventariar as licenças de dependências Cargo.' }
$packages = ($rawMetadata | ConvertFrom-Json).packages | Where-Object source -like 'registry+*'
$out = Join-Path (Resolve-Path -LiteralPath $Output).Path 'licenses'
$cargoOut = Join-Path $out 'cargo'
New-Item -ItemType Directory -Path $cargoOut -Force | Out-Null
$licenseNames = '^(LICENSE|COPYING|NOTICE|COPYRIGHT|UNLICENSE)[a-z0-9_.-]*$'
$supplements = Join-Path $PSScriptRoot '../docs/licenses/cargo'
$sources = Get-Content -LiteralPath (Join-Path $supplements 'packages.json') -Raw | ConvertFrom-Json -AsHashtable
$inventory = foreach ($package in $packages | Sort-Object name, version) {
    $name = "$($package.name)-$($package.version)"
    $root = Split-Path -Parent $package.manifest_path
    $dest = Join-Path $cargoOut $name
    $notices = @(Get-ChildItem -LiteralPath $root -File | Where-Object Name -Match $licenseNames)
    if ($notices.Count) {
        New-Item -ItemType Directory -Path $dest -Force | Out-Null
        $notices | Copy-Item -Destination $dest
    } else {
        # A trimmed source cache may omit notices that still exist in its original .crate.
        $registrySource = Split-Path -Parent $root
        $registry = Split-Path -Parent (Split-Path -Parent $registrySource)
        $archive = Join-Path $registry "cache/$(Split-Path -Leaf $registrySource)/$name.crate"
        if (Test-Path -LiteralPath $archive -PathType Leaf) {
            $files = @(& tar -tf $archive | Where-Object {
                $parts = $_.Split('/')
                $parts.Length -eq 2 -and $parts[0] -eq $name -and $parts[1] -match $licenseNames
            })
            if ($LASTEXITCODE) { throw "Falha ao inspecionar o pacote $name." }
            if ($files.Count) {
                & tar -xf $archive -C $cargoOut @files
                if ($LASTEXITCODE) { throw "Falha ao preservar avisos do pacote $name." }
            }
        }
    }
    if ($sources.Contains($name)) {
        New-Item -ItemType Directory -Path $dest -Force | Out-Null
        foreach ($source in $sources[$name]) {
            $directory = Join-Path $supplements $source
            $files = @(Get-ChildItem -LiteralPath $directory -File)
            if (-not $files.Count) { throw "Avisos complementares ausentes para $name." }
            $files | Copy-Item -Destination $dest
        }
    }
    $available = Test-Path -LiteralPath $dest
    if (-not $available) { Write-Warning "Aviso textual não encontrado para $name; consulte o inventário." }
    @($name,$package.license,$package.repository,$available) -join [char]9
}
@("Package`tSPDX`tSource repository`tNotice included") + $inventory |
    Set-Content -LiteralPath (Join-Path $out 'cargo-dependencies.tsv') -Encoding utf8
Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $Manifest) 'Cargo.lock') -Destination (Join-Path $out 'Cargo.lock')
Copy-Item -LiteralPath (Join-Path $supplements 'PINNED_SOURCES.md') -Destination (Join-Path $out 'cargo-notice-sources.md')
