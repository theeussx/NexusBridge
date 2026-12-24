# Nexus Bridge

Use um Android por USB para espelhar ou estender a tela do Windows. O Nexus Bridge também integra a câmera e o microfone do telefone com aplicativos Windows. A revisão em preparação usa **Windows 0.3.2 x64** e **Android 0.3.1**.

## Começar

Siga o [guia de instalação](docs/GETTING_STARTED.md) para conectar por USB e configurar tela, áudio, câmera ou microfone. O [histórico de versões](CHANGELOG.md) descreve os recursos entregues. Consulte o [estado da publicação](docs/PUBLIC_RELEASE.md) para disponibilidade dos pacotes, requisitos de distribuição e testes físicos pendentes.

## Executar

Use um SDK .NET 10 para compilar e o runtime .NET Desktop 10 para abrir o aplicativo. O SDK já inclui o runtime desktop.

```powershell
dotnet build NexusBridge.slnx -c Release
dotnet test NexusBridge.slnx -c Release --no-build
dotnet run --project src/NexusBridge.Desktop -c Release --no-build
```

Para gerar o executável local com runtime incluído, use `dotnet publish src/NexusBridge.Desktop -c Release -r win-x64 --self-contained true`. Abra `NexusBridge.exe` no diretório `src/NexusBridge.Desktop/bin/Release/net10.0-windows10.0.19041.0/win-x64/publish/`.

Abra o Nexus Bridge no Android e autorize a depuração USB no telefone. No painel do PC, acione **Detectar USB**, selecione o telefone e clique em **Conectar**. Use **Iniciar tela**, **Parar tela** e **Tentar novamente** para controlar a transmissão. Se o cliente solicitar pareamento por código, compare os códigos na tela e no Android antes de confirmar.

A aplicação usa um Platform-Tools existente. A revisão padrão é `37.0.3-16887417`. É possível definir caminhos e revisão para o processo atual antes de abrir o dashboard.

```powershell
$env:NEXUSBRIDGE_ADB = 'C:\Android\platform-tools\adb.exe'
$env:NEXUSBRIDGE_ADB_VERSION = '37.0.3-16887417'
$env:NEXUSBRIDGE_DISPLAY_CLI = 'C:\Builds\nexus-display\usethatscreen-win.exe'
dotnet run --project src/NexusBridge.Desktop -c Release --no-build
```

A CLI adaptada vem no pacote Windows. Em desenvolvimento, compile a variante com controle local a partir do commit fixado e informe seu caminho. [Build da CLI](workers/usethatscreen/README.md), [cliente Android](docs/ANDROID_CLIENT_SETUP.md), [relatório da Fase 2](PHASE_2_REPORT.md).

## Empacotamento

O [guia de empacotamento](docs/RELEASE_PACKAGING.md) descreve como produzir o ZIP autocontido do Windows e o APK Nexus Bridge, com os pré-requisitos e verificações para uma release pública.

O Windows 0.3.2 oferece **Manter MttVDD desligado após reiniciar** para uma saída virtual dedicada. A saída pode ser reativada durante a transmissão. O Android 0.3.1 oferece ajustes de enquadramento. [Configuração do Display](docs/architecture/DISPLAY_ENGINE_INTEGRATION.md) · [Builds e aceite físico](docs/handoff/DISPLAY_OPTIONS_STATUS.md).

Para a câmera ou microfone, compile o worker e configure o endpoint Windows correspondente. Os dois sensores ficam desativados até você selecionar USB e acionar o controle correspondente no dashboard. [Build do worker](workers/plugcam/README.md), [câmera DirectShow](docs/CAMERA_SETUP.md), [microfone VB-CABLE](docs/MICROPHONE_SETUP.md), [relatório da Fase 3](PHASE_3_REPORT.md).

## Contribuir

Consulte o [guia de contribuição](CONTRIBUTING.md) e os [avisos de terceiros](THIRD_PARTY_NOTICES.md).
