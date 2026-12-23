param(
    [Parameter(Mandatory)][string]$Artifacts,
    [Parameter(Mandatory)][string]$Upstream
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Artifacts).Path
$reference = (Resolve-Path -LiteralPath $Upstream).Path
if ((git -C $reference rev-parse HEAD) -ne '7443fd4cdd13c04221c9e6563748df08b02dddee') {
    throw 'Use o checkout Plugcam auditado.'
}
if (Get-Process -Name 'nexus-capture' -ErrorAction SilentlyContinue) {
    throw 'Encerre a captura Nexus antes de testar o publicador.'
}
$worker = Join-Path $root 'nexus-capture.exe'
$dll = Join-Path $root 'NexusCamera.dll'
$fixture = [IO.File]::ReadAllBytes((Join-Path $reference 'tests/fixtures/oneplus11r-front-640x480.scrcpy'))
$inventory = & $worker probe | ConvertFrom-Json
if ($LASTEXITCODE -or $inventory.event -ne 'inventory') { throw 'O worker não confirmou o inventário.' }
# Only exercise the absent-endpoint branch when it cannot play into a real Windows cable.
$includeMissingMic = -not $inventory.microphone
$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$listener.Start()
$launch = [Diagnostics.ProcessStartInfo]::new($worker)
$launch.UseShellExecute = $false
$launch.CreateNoWindow = $true
$launch.RedirectStandardInput = $true
$launch.RedirectStandardError = $true
$launch.RedirectStandardOutput = $true
$audioMode = if ($includeMissingMic) { 'microphone' } else { 'off' }
foreach ($argument in 'run', ([string]$listener.LocalEndpoint.Port), 'camera', $audioMode, $dll, '100') {
    $launch.ArgumentList.Add($argument)
}
$child = $null
$camera = $null
$audio = $null
try {
    $child = [Diagnostics.Process]::Start($launch)
    $null = $child.StandardError.ReadToEndAsync()
    $camera = $listener.AcceptTcpClientAsync().WaitAsync([TimeSpan]::FromSeconds(15)).GetAwaiter().GetResult()
    $camera.GetStream().Write([byte[]]::new(65))
    if ($includeMissingMic) {
        $audio = $listener.AcceptTcpClientAsync().WaitAsync([TimeSpan]::FromSeconds(10)).GetAwaiter().GetResult()
        $audio.GetStream().Write([byte[]](0,114,97,119))
        $pcm = [byte[]]::new(12 + 480)
        $pcm[10] = 1
        $pcm[11] = 224
        $audio.GetStream().Write($pcm)
    }
    $camera.GetStream().Write([Text.Encoding]::ASCII.GetBytes('h264'))
    $null = $camera.GetStream().WriteAsync($fixture, 0, $fixture.Length)
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $frame = $false
    $isolated = -not $includeMissingMic
    while ($clock.Elapsed.TotalSeconds -lt 20 -and (-not $frame -or -not $isolated)) {
        $line = $child.StandardOutput.ReadLineAsync().WaitAsync([TimeSpan]::FromSeconds(20)).GetAwaiter().GetResult()
        if ($null -eq $line) { break }
        $row = $line | ConvertFrom-Json
        if ($row.event -eq 'published' -and $row.engine -eq 'camera' -and $row.width -eq 640 -and $row.height -eq 480) { $frame = $true }
        if ($row.event -eq 'endpoint-failed' -and $row.engine -eq 'audio') { $isolated = $true }
        $line
    }
    if (-not $frame -or -not $isolated) { throw 'O worker não confirmou os eventos esperados em loopback.' }
    $child.StandardInput.WriteLine('{"protocol":1,"command":"stop"}')
    $child.StandardInput.Flush()
    if (-not $child.WaitForExit(8000) -or $child.ExitCode -ne 0) { throw 'O worker não encerrou cooperativamente.' }
    'Publicação DirectShow em loopback e parada cooperativa confirmadas.'
} finally {
    if ($null -ne $child) {
        if (-not $child.HasExited) { $child.Kill($true) }
        $child.Dispose()
    }
    if ($null -ne $camera) { $camera.Dispose() }
    if ($null -ne $audio) { $audio.Dispose() }
    $listener.Stop()
}
