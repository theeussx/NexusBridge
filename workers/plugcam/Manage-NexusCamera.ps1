[CmdletBinding(SupportsShouldProcess, ConfirmImpact = 'High')]
param(
    [ValidateSet('Status','Install','Remove')][string]$Action = 'Status',
    [string]$BuildDll
)
$ErrorActionPreference = 'Stop'
$clsid = '{419E54BE-FEA1-4D6C-8FDD-588125616B67}'
$category = '{860BB310-5D01-11D0-BD3B-00A0C911CE86}'
$name = 'Nexus Bridge Camera'
if (-not [Environment]::Is64BitProcess) { throw 'Execute no PowerShell x64.' }
$folder = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'NexusBridge'
$dll = Join-Path $folder 'NexusCamera.dll'
$receipt = Join-Path $folder 'NexusCamera.sha256'
$regsvr = Join-Path ([Environment]::SystemDirectory) 'regsvr32.exe'

function Read-Registration([string]$root) {
    $class = "$root\Software\Classes\CLSID\$clsid"
    $classPresent = Test-Path -LiteralPath $class
    $registeredDll = $null
    if (Test-Path -LiteralPath "$class\InprocServer32") {
        $registeredDll = (Get-Item -LiteralPath "$class\InprocServer32").GetValue('')
    }
    $group = "$root\Software\Classes\CLSID\$category\Instance"
    $matches = @(Get-ChildItem -LiteralPath $group -ErrorAction SilentlyContinue | Where-Object {
        $_.GetValue('CLSID') -eq $clsid -or $_.GetValue('FriendlyName') -eq $name
    })
    [pscustomobject]@{
        Present = $classPresent -or $matches.Count -gt 0
        Dll = $registeredDll
        Category = $matches.Count -eq 1 -and $matches[0].GetValue('FriendlyName') -eq $name -and $matches[0].GetValue('CLSID') -eq $clsid
        Conflicting = $matches.Count -gt 1 -or ($matches.Count -eq 1 -and $matches[0].GetValue('CLSID') -ne $clsid)
    }
}

function Invoke-Registration([bool]$Remove) {
    $flags = if ($Remove) { '/s /u' } else { '/s' }
    (Start-Process -FilePath $regsvr -ArgumentList "$flags `"$dll`"" -WindowStyle Hidden -PassThru -Wait).ExitCode
}

function Read-OwnedHash {
    if (-not (Test-Path -LiteralPath $receipt -PathType Leaf) -or -not (Test-Path -LiteralPath $dll -PathType Leaf)) { return }
    $hash = (Get-Content -LiteralPath $receipt -Raw).Trim()
    if ($hash -match '^[A-Fa-f0-9]{64}$' -and (Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash -eq $hash) { $hash }
}

$machine = Read-Registration 'HKLM:'
$userOverride = Read-Registration 'HKCU:'
if ($Action -eq 'Status') {
    [pscustomobject]@{
        Device = $name
        ClassId = $clsid
        Registered = $machine.Present -and $machine.Category -and $machine.Dll -eq $dll -and -not $userOverride.Present
        Path = $machine.Dll
        UserOverride = $userOverride.Present
    }
    return
}
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Abra um terminal PowerShell x64 como administrador para confirmar a operação.'
}
$knownPartialRemoval = $Action -eq 'Remove' -and -not $machine.Dll -and $machine.Category
if ($userOverride.Present -or $machine.Conflicting -or ($machine.Present -and $machine.Dll -ne $dll -and -not $knownPartialRemoval)) {
    throw 'Foi encontrado um registro conflitante. Nenhuma entrada será modificada.'
}
foreach ($path in $folder, $dll, $receipt) {
    if ((Test-Path -LiteralPath $path) -and (Get-Item -LiteralPath $path -Force).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {
        throw 'O caminho de instalação contém um ponto de redirecionamento.'
    }
}

if ($Action -eq 'Install') {
    if ($machine.Present) {
        if (-not $machine.Category -or -not (Read-OwnedHash)) { throw 'O registro existente está incompleto ou a DLL não tem comprovante local.' }
        "A câmera Nexus já está registrada em $dll."
        return
    }
    if (Test-Path -LiteralPath $dll) { throw 'Já existe uma DLL no destino. Use Remove para recuperar um artefato comprovadamente próprio.' }
    if (Test-Path -LiteralPath $receipt) { throw 'Já existe um comprovante no destino. Verifique a instalação anterior.' }
    if (-not $BuildDll) { throw 'Informe -BuildDll com NexusCamera.dll gerada pelo build local.' }
    $source = (Resolve-Path -LiteralPath $BuildDll).Path
    $bytes = [IO.File]::ReadAllBytes($source)
    if ($bytes.Length -lt 128 -or [IO.Path]::GetFileName($source) -ne 'NexusCamera.dll' -or
        [BitConverter]::ToUInt16($bytes, 0) -ne 0x5A4D) { throw 'Arquivo PE Nexus inválido.' }
    $pe = [BitConverter]::ToInt32($bytes, 60)
    $classBytes = [Convert]::ToHexString([guid]::Parse($clsid).ToByteArray())
    if ($pe -lt 64 -or $pe -gt $bytes.Length - 6 -or [BitConverter]::ToUInt32($bytes, $pe) -ne 0x4550 -or
        [BitConverter]::ToUInt16($bytes, $pe + 4) -ne 0x8664 -or
        -not [Convert]::ToHexString($bytes).Contains($classBytes) -or
        -not [Text.Encoding]::ASCII.GetString($bytes).Contains('scNexusPublishFrame')) { throw 'A DLL Nexus x64 não corresponde ao ABI esperado.' }
    $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
    if (-not $PSCmdlet.ShouldProcess("$dll SHA-256 $hash", 'Copiar e registrar o filtro DirectShow Nexus x64')) { return }
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
    [IO.File]::WriteAllBytes($dll, $bytes)
    Set-Content -LiteralPath $receipt -Value $hash -Encoding Ascii
    $code = Invoke-Registration $false
    $actual = Read-Registration 'HKLM:'
    if ($code -ne 0 -or -not $actual.Category -or $actual.Dll -ne $dll) {
        if (-not $actual.Conflicting -and $actual.Dll -eq $dll) { $null = Invoke-Registration $true }
        throw 'O registro não foi confirmado. Execute Status e use Remove para limpar os artefatos próprios.'
    }
    "Câmera Nexus registrada em $dll."
    return
}

if (-not (Read-OwnedHash)) { throw 'A DLL instalada não corresponde ao comprovante Nexus. A remoção foi recusada.' }
if (-not $PSCmdlet.ShouldProcess($dll, 'Remover somente o registro e os arquivos do filtro Nexus x64')) { return }
if ($machine.Present) {
    $code = Invoke-Registration $true
    if ($code -ne 0 -or (Read-Registration 'HKLM:').Present) { throw 'O cancelamento do registro não foi confirmado.' }
}
Remove-Item -LiteralPath $dll
Remove-Item -LiteralPath $receipt
"Filtro e arquivos Nexus removidos."
