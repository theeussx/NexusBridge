# Ambiente e dependências

**Finalidade** — reproduzir a preparação local e separar pré-requisitos de build, execução, teste e distribuição. **Auditoria** — 22 de dezembro de 2026, America/Fortaleza.

## Ferramentas e bibliotecas

| Dependência e versão | Papel e utilização | Estado no ambiente auditado | Elevação e licenças |
| --- | --- | --- | --- |
| Windows 10 Pro 22H2 x64, 19045.6466 | Host de compatibilidade interna para dashboard, ADB, DirectShow, WASAPI, DXGI e Media Foundation. | Confirmado pelo inventário. Execução do desktop registrada em relatórios de fase. | Pro 22H2 está fora da matriz oficial atual do .NET 10. O TFM e o publish autocontido não substituem a política de suporte. [Matriz Microsoft](https://learn.microsoft.com/en-us/dotnet/core/install/windows#supported-versions). |
| .NET SDK 10.0.405, `Microsoft.NETCore.App` e `Microsoft.WindowsDesktop.App` 10.0.16 | SDK para build/publish/teste. WPF requer Desktop Runtime em execução framework-dependent. Bibliotecas em `net10.0`, desktop em `net10.0-windows10.0.19041.0`. | Toolchain portátil disponível e executada. `dotnet` fora do PATH do shell auditado. O 8.0.34 portátil é histórico da avaliação DDisplay. | Operação portátil sem elevação. O projeto copia os avisos de runtime disponíveis no publish. |
| Google.Protobuf 3.37.0 | Decodificação de dispositivos USB no ADB, projeto Infrastructure. | Referência fixa e restauração executada. | BSD-3-Clause, com [texto preservado](../licenses/Google.Protobuf-LICENSE.txt). |
| Rust e Cargo 1.100.1, `x86_64-pc-windows-msvc` | Build/teste da CLI Display e do worker headless. Use That Screen 0.2.10 usa Rust 2021 e declara `rust-version = "1.82"`. `nexus-capture` 0.1.0 usa edição 2024. | Portáteis disponíveis e executados fora do PATH. A versão antiga declarada pelo upstream não foi usada para build do Nexus. | Toolchain local sem elevação. Revisar licenças de cada crate e os lockfiles. |
| PowerShell 7.7.0, Git, tar, VS Build Tools 18.11.12405.450, Windows SDK 10.0.26100.0 | Scripts de montagem, build nativo x64 e extração de avisos. `Build-NexusCamera.ps1` escolhe o toolset x64 instalado. | PowerShell, Git, tar e VS detectados. SDK listado. MSBuild na infraestrutura VC v180 foi registrado no build local da Fase 3. | Build sem registro COM. Instalação das ferramentas e redistribuição da cadeia MSVC/SDK são etapas próprias. |
| Android Platform-Tools 37.0.3-16887417, ADB 1.0.41 | Execução e teste com telefone para as duas rotas. Revisão padrão no WPF. | ADB detectado no PATH, versão confirmada com `adb version`. | App usa o pacote externo. Rever avisos e termos antes de incluir SDK/Platform-Tools num bundle. [Platform-Tools](https://developer.android.com/studio/releases/platform-tools), [termos do SDK](https://developer.android.com/studio/terms). |
| Temurin 17.0.21.1, Android SDK API 36 e Build Tools 35.0.0 | Build/teste do cliente Android de tela. O build WPF e o uso do scrcpy-server fixado dispensam essas ferramentas. | Toolchain portátil confirmada em 23 de dezembro de 2026 sob `%TEMP%\nexusbridge-android-toolchain`. Cópias em `java` e `sdk-build` geraram a prévia 0.3.1. O shell padrão pode resolver Java 21. | Definir `JAVA_HOME` e `ANDROID_HOME` na sessão de build. [Auditoria do Display](DISPLAY_OPTIONS_STATUS.md). |
| Gradle Wrapper 9.3.1, AGP 8.12.0, Kotlin 2.1.20 | Cliente externo Use That Screen, `com.usethatscreen.client`, versão 0.2.10. `minSdk=25`, `compileSdk=36`, `targetSdk=36`, `jvmToolchain(17)`. | Confirmado nos manifests. Wrapper e JAR presentes. APK debug não encontrado no caminho esperado no clone. | Ferramentas de build, sem instalação elevada no telefone pelo Nexus. Preservar a licença do aplicativo e avisos das bibliotecas incluídas. |
| scrcpy-server 4.1 | Execução no Android. Artefato pinado em Plugcam com SHA-256 `DEACB991ED2509715160FFDC7907E47B4160EB30D1566217E9047FD5B8850CAE`. API mínima 31 para câmera, 30 para microfone. | Artefato local e hash confirmados. Sessão no telefone segue sem teste físico. | Apache-2.0 com aviso. Requer USB e consentimento para depuração. [Câmera scrcpy](https://github.com/Genymobile/scrcpy/blob/v4.1/doc/camera.md), [áudio scrcpy](https://github.com/Genymobile/scrcpy/blob/v4.1/doc/audio.md). |
| APIs DXGI, D3D11, Media Foundation, WASAPI e conversores Rust | Captura/encode de tela no Use That Screen, decode H.264 no Plugcam, conversão NV12/BGR24, PCM e áudio Windows. Versões de API são as do Windows/SDK. Cargo do worker fixa `windows 0.62.2`, `fast_image_resize 6.1.0`, `yuvutils-rs 0.8.3` e `libloading 0.8.9`. | Manifesto confirmado e runtime Windows exercitado com gravação local. Codecs, áudio e aceleração dependem da máquina. | Preservar licenças dos crates e avisos da plataforma. O inventário Cargo local tem textos para 34 dependências. |
| DirectShow x64 e Softcam | `NexusCamera.dll`, filtro **Nexus Bridge Camera**. CLSID `{419E54BE-FEA1-4D6C-8FDD-588125616B67}`. | DLL compilada disponível. Consulta atual retornou `Registered=False` e `UserOverride=False`. | Registro/remoção por comando explícito e elevado. Manter MIT Softcam, avisos das DirectShow BaseClasses e revisão de redistribuição. [Rollback](../architecture/DEVICE_SETUP_AND_ROLLBACK.md). |
| VB-CABLE básico 3.5.2.0, Pack46 | `CABLE Input` render e `CABLE Output` captura. Necessário para entrega real do microfone. | Instalado com autorização no ensaio anterior. O worker detectou o cabo e o Nexus publicou PCM real em `CABLE Input`. | Driver externo com condições próprias de uso e distribuição. [Termos VB-Audio](https://vb-audio.com/Services/licensing.htm). |
| VDD/MttVDD 11.30.4.434, release 25.7.23 | Necessário para área de trabalho estendida, opcional para espelhamento. | Instalado com autorização. A saída do VDD permanecia ativa em `2340 × 1080 @ 60 Hz` com o Nexus fechado. O pacote anterior testado, 26.12.3, registrou falhas UMDF nesta máquina. | Manuseio da topologia e do driver requer ambiente autorizado. [Aceite físico](USB_MEDIA_ACCEPTANCE.md) · [Auditoria do Display](DISPLAY_OPTIONS_STATUS.md). |
| Microsoft.NET.Test.Sdk 17.14.2, xUnit 2.9.3 e runner 2.8.2 | Testes .NET, incluindo subprocessos e sockets de teste. | Versões confirmadas no projeto e executadas na auditoria. Android declara JUnit 4.13.2, Robolectric 4.14.1 e AndroidX para instrumentação. | Sem administrador no caminho simulado. Preservar licenças se ferramentas forem redistribuídas. |

## Configuração e build

O workspace não traz `global.json` nem um instalador Nexus. Use o SDK 10 pretendido, confirme `dotnet --version` e execute a partir da raiz efetiva que contém a Fase 3.

```powershell
dotnet build NexusBridge.slnx -c Release
dotnet test NexusBridge.slnx -c Release --no-build --no-restore
dotnet publish src/NexusBridge.Desktop -c Release -r win-x64 --self-contained true
```

O publish local esperado é `src/NexusBridge.Desktop/bin/Release/net10.0-windows10.0.19041.0/win-x64/publish/`. Ele entrega a aplicação e o runtime. Os motores são compilados e provisionados à parte. Caso o restore não use a fonte esperada, informe `-p:RestoreSources=https://api.nuget.org/v3/index.json` de acordo com a política de rede. Use os commits em [PROJECT_HISTORY.md](PROJECT_HISTORY.md).

```powershell
$displayCli = & .\workers\usethatscreen\Build-DisplayCli.ps1 -Upstream .\usethatscreen
$captureOut = & .\workers\plugcam\Build-Capture.ps1 -Upstream .\plugcam -Test
$env:NEXUSBRIDGE_DISPLAY_CLI = $displayCli
$env:NEXUSBRIDGE_CAPTURE_WORKER = Join-Path $captureOut 'nexus-capture.exe'
dotnet run --project src/NexusBridge.Desktop -c Release --no-build
```

Os scripts preparam cópias temporárias pinadas. `-Cargo` pode receber um caminho absoluto para Cargo e `-Offline` usa cache existente. Para o APK com marca Nexus, use `android/Build-AndroidClient.ps1 -Test` após definir a toolchain portátil. O comando direto no checkout externo compila o cliente que estiver naquela árvore, incluindo edições locais. [Empacotamento](../RELEASE_PACKAGING.md) · [Câmera](../CAMERA_SETUP.md) · [Microfone](../MICROPHONE_SETUP.md) · [Rollback](../architecture/DEVICE_SETUP_AND_ROLLBACK.md).

| Variável | Uso ou fallback |
| --- | --- |
| `NEXUSBRIDGE_ADB` | Caminho absoluto opcional. Sem ele, o host consulta SDKs, diretório padrão de SDK do usuário e PATH. Um caminho explícito inválido gera falha. |
| `NEXUSBRIDGE_ADB_VERSION` | Revisão esperada, padrão `37.0.3-16887417`. |
| `NEXUSBRIDGE_DISPLAY_CLI` | CLI adaptada que confirma a interface `nexus-display-control=1`. |
| `NEXUSBRIDGE_CAPTURE_WORKER` | Caminho absoluto de `nexus-capture.exe`. |
| `NEXUSBRIDGE_SCRCPY_SERVER` | Arquivo 4.1 opcionalmente indicado. Padrão `scrcpy-server` ao lado do worker. |
| `NEXUSBRIDGE_CAMERA_DLL` | Caminho aceito quando coincide com o registro da câmera Nexus. Padrão `%ProgramFiles%\NexusBridge\NexusCamera.dll`. |

As seis variáveis estavam ausentes no shell auditado. Na máquina desta auditoria, os caches e artefatos reutilizáveis estavam em `%TEMP%\nexusbridge-phase0-efb0`, `%TEMP%\nexusbridge-phase2-display\rust-target\debug` e `%TEMP%\nexus-capture-355b5faa890447a4b11baf269b5b64fa\output`. Esses caminhos são locais e temporários.
