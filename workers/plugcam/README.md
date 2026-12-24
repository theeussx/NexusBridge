# Worker de câmera e microfone

O build usa Qwinty/plugcam `7443fd4cdd13c04221c9e6563748df08b02dddee`. O script exporta uma cópia temporária, extrai os módulos do pipeline requeridos e compila o worker Rust e o filtro DirectShow x64. Mantenha o clone à parte. A integração e os comandos auditados estão na [arquitetura](../../docs/architecture/CAMERA_AUDIO_INTEGRATION.md).

## Build local

Use PowerShell 7 x64, Git, Rust MSVC, Visual Studio Build Tools com C++ x64 e Windows SDK. Os dois executáveis externos de mídia continuam independentes.

```powershell
$capture = & .\workers\plugcam\Build-Capture.ps1 -Upstream .\plugcam -Test
$env:NEXUSBRIDGE_CAPTURE_WORKER = Join-Path $capture 'nexus-capture.exe'
$env:NEXUSBRIDGE_SCRCPY_SERVER = Join-Path $capture 'scrcpy-server'
dotnet run --project src/NexusBridge.Desktop -c Release --no-build
```

Use `-Cargo 'C:\caminho\cargo.exe'` para uma toolchain fora do PATH. Use `-Offline` com o cache Cargo já preenchido. O diretório retornado inclui `nexus-capture.exe`, `NexusCamera.dll`, `scrcpy-server` e `licenses`. O executável do Nexus também procura `scrcpy-server` ao lado do worker se a variável não estiver definida. Consulte [registro da câmera](../../docs/CAMERA_SETUP.md) e [configuração de áudio](../../docs/MICROPHONE_SETUP.md).

Textos preservados de [Plugcam](licenses/Plugcam-LICENSE.txt), [Softcam](licenses/Softcam-LICENSE.txt) e [scrcpy](licenses/scrcpy-LICENSE.txt).

Para testar o publicador sem registrar o filtro, use `.\workers\plugcam\Test-CaptureLoopback.ps1 -Artifacts $capture -Upstream .\plugcam`. O ensaio envia uma gravação de teste que já vem no clone, em loopback. Quando o VB-CABLE está ausente, também testa o isolamento da falha desse endpoint.
