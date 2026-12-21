# Nexus Bridge

Coordenador Windows para integrar tela, câmera e áudio de um Android. A Fase 1 entrega o dashboard WPF, a seleção USB por ADB e a supervisão de processos.

## Executar

Use um SDK .NET 10 para compilar e o runtime .NET Desktop 10 para abrir o aplicativo. O SDK já inclui o runtime desktop.

```powershell
dotnet build NexusBridge.slnx -c Release
dotnet test NexusBridge.slnx -c Release --no-build
dotnet run --project src/NexusBridge.Desktop -c Release --no-build
```

Para gerar o executável local com runtime incluído, use `dotnet publish src/NexusBridge.Desktop -c Release -r win-x64 --self-contained true`. Abra `NexusBridge.Desktop.exe` no diretório `src/NexusBridge.Desktop/bin/Release/net10.0-windows10.0.19041.0/win-x64/publish/`.

Abra o dashboard e acione **Detectar USB**. Para selecionar um dispositivo físico, autorize a depuração USB no Android e escolha o serial na lista. O estado parcial indica que o transporte foi confirmado e há motores ainda indisponíveis ou limitados à verificação.

A aplicação usa um Platform-Tools existente. A revisão padrão é `37.0.3-16887417`. É possível definir caminhos e revisão para o processo atual antes de abrir o dashboard.

```powershell
$env:NEXUSBRIDGE_ADB = 'C:\Android\platform-tools\adb.exe'
$env:NEXUSBRIDGE_ADB_VERSION = '37.0.3-16887417'
$env:NEXUSBRIDGE_DISPLAY_CLI = 'C:\Builds\usethatscreen-win.exe'
dotnet run --project src/NexusBridge.Desktop -c Release --no-build
```

O caminho da CLI é opcional e serve para a verificação real com `--help`. Use o executável de console do usethatscreen obtido do upstream verificado. Plugcam e DDisplay são consultados como fontes externas à solução. Consulte a [arquitetura implementada](docs/architecture/PHASE_1_ARCHITECTURE.md), o [relatório da Fase 1](PHASE_1_REPORT.md) e os [pré-requisitos Android](android/README.md).
