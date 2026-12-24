param(
    [Parameter(Mandatory)][string]$PackageDirectory,
    [string[]]$PrivatePath = @($env:USERPROFILE)
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PackageDirectory).Path
$prefixes = @($PrivatePath | Where-Object { $_ } | ForEach-Object { $_.TrimEnd('\', '/').Replace('/', '\') })
foreach ($worker in 'display', 'capture') {
    $inventory = Join-Path $root "workers/$worker/licenses/cargo-dependencies.tsv"
    $packages = @(Import-Csv -LiteralPath $inventory -Delimiter "`t")
    if (-not $packages.Count -or ($packages | Where-Object { $_.'Notice included' -ne 'True' })) {
        throw "Inventário incompleto de avisos Cargo no motor $worker."
    }
}
$violations = @(foreach ($file in Get-ChildItem -LiteralPath $root -File -Recurse) {
    $relative = [IO.Path]::GetRelativePath($root, $file.FullName)
    if ($file.Extension -in '.pdb', '.jks', '.keystore', '.pfx', '.p12' -or $file.Name -eq 'NexusCamera.dll') {
        "${relative}: arquivo fora do escopo da prévia pública"
        continue
    }
    if ($file.Extension -notin '.exe', '.dll', '.md', '.txt', '.json', '.html', '.ps1', '.tsv') { continue }
    $bytes = [IO.File]::ReadAllBytes($file.FullName)
    foreach ($encoding in [Text.Encoding]::UTF8, [Text.Encoding]::Unicode) {
        $content = $encoding.GetString($bytes).Replace('/', '\')
        if ($prefixes | Where-Object { $content.Contains($_, [StringComparison]::OrdinalIgnoreCase) } | Select-Object -First 1) {
            "${relative}: caminho privado incorporado"
            break
        }
    }
})

if ($violations.Count) {
    $violations | Write-Output
    throw 'Há arquivos que precisam ser recriados ou retirados antes de publicar este pacote.'
}

Write-Output 'Prévia Windows conferida: sem caminhos privados informados, chaves, símbolos ou filtro DirectShow.'
