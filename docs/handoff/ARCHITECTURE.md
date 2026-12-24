# Arquitetura técnica

**Finalidade** — descrever a composição executável e as fronteiras de controle, mídia e recursos. **Auditoria** — 22 de dezembro de 2026, America/Fortaleza.

## Projetos e composição

| Projeto | Responsabilidade atual |
| --- | --- |
| [NexusBridge.Abstractions](../../src/NexusBridge.Abstractions) | Contratos `IAdbManager`, `IDisplaySession`, `ICaptureSession`, `IEngineController` e `IEventLog`. Define estados e snapshots de dispositivos, motores, captura e tela. |
| [NexusBridge.Core](../../src/NexusBridge.Core) | `AdbManager` mantém um transporte selecionado. `ConnectionSession` coordena descoberta, comandos, projeção dos motores e limpeza. Depende de Abstractions. |
| [NexusBridge.Infrastructure](../../src/NexusBridge.Infrastructure) | `WindowsAdbHost`, `AdbSocket`, `AdbDeviceList`, brokers, supervisão, sessões e log. Depende de Core e Abstractions. |
| [NexusBridge.Desktop](../../src/NexusBridge.Desktop) | `App.xaml.cs` compõe serviços, `MainWindow` recebe ações e `Dashboard` projeta snapshots. O mutex `Local\NexusBridge.Desktop` previne segunda instância na mesma sessão Windows. |
| [NexusBridge.Tests](../../tests/NexusBridge.Tests) e [NexusBridge.TestWorker](../../tests/NexusBridge.TestWorker) | Suíte xUnit e subprocesso de teste. O worker de teste simula componentes do ADB e dos motores. A composição WPF usa os adaptadores de produção. |

A implementação da Fase 3 compõe simultaneamente `DisplaySession` e `CaptureSession`. O caminho legado `EngineController` permanece para a composição com sessões ausentes e para testes. Câmera e microfone têm estados lógicos separados dentro de um worker de captura.

```mermaid
flowchart LR
    UI["WPF · MainWindow e Dashboard"] --> Core["ConnectionSession"]
    Core --> Manager["AdbManager · seleção USB"]
    Core --> Display["DisplaySession"]
    Core --> Capture["CaptureSession"]
    Manager --> Host["WindowsAdbHost e AdbSocket"]
    Display --> DF["AdbForwardBroker"]
    Capture --> SF["ScrcpySessionBroker"]
    DF --> Host
    SF --> Host
    Host --> ADB["ADB loopback TCP 5037"]
    ADB --> Android["Android autorizado por USB"]
    Display --> Sup["ProcessSupervisor · stdio"]
    Capture --> Sup
    Sup --> UTS["CLI Use That Screen"]
    Sup --> Worker["nexus-capture.exe"]
    UTS -->|forward próprio| Client["Cliente Use That Screen · TCP 47820"]
    Server["scrcpy-server 4.1 no Android"] -->|forward próprio| Worker
    Worker --> Camera["Softcam DirectShow x64"]
    Worker --> Cable["WASAPI · CABLE Input"]
```

## ADB, concessões e reconexão

- `WindowsAdbHost` resolve um executável conhecido, verifica revisão, protocolo `0029`, caminho da imagem, PID, instante de criação e listeners. Reutiliza um servidor compatível ou inicia `adb -L tcp:5037 server nodaemon` com `ADB_MDNS=0` no processo que cria. Um listener conflitante é tratado como falha. O supervisor encerra seu processo próprio no desligamento. [WindowsAdbHost.cs](../../src/NexusBridge.Infrastructure/WindowsAdbHost.cs).
- `AdbSocket.ReadDevicesAsync` consulta `host:track-devices-proto-binary`. `AdbDeviceList` identifica USB pelo tipo de conexão. `AdbManager` rejeita serial ambíguo ou identidade incompleta e exige USB disponível e autorizado. `ConnectionSession` reconfirma seleção antes de iniciar mídia. `MainWindow` solicita monitoramento em um timer de aproximadamente um segundo enquanto a janela permite o polling. [AdbManager.cs](../../src/NexusBridge.Core/AdbManager.cs), [MainWindow.xaml.cs](../../src/NexusBridge.Desktop/MainWindow.xaml.cs).
- `AdbForwardBroker` reserva a porta local com `tcp:0` e `norebind`, dirigida a TCP 47820. `AdbForwardLease` associa servidor, sessão, dispositivo, transporte e porta. O broker verifica o mapa e o listener de loopback. O cliente Use That Screen é aberto no Android pelo usuário. [AdbForwardBroker.cs](../../src/NexusBridge.Infrastructure/AdbForwardBroker.cs).
- `ScrcpySessionBroker` reconfirma API e identidade, valida o artefato 4.1, associa um `ScrcpyTarget` com ID e socket abstrato próprios e gerencia `ScrcpySessionLease`. O transporte tipado usa sync SEND v1 para o JAR exclusivo em `/data/local/tmp/` e shell v2 vinculado para consultar API, lançar o servidor 4.1 e limpar seu artefato. O worker recebe a porta local e as opções de captura. [ScrcpySessionBroker.cs](../../src/NexusBridge.Infrastructure/ScrcpySessionBroker.cs), [ScrcpyAdbTransport.cs](../../src/NexusBridge.Infrastructure/ScrcpyAdbTransport.cs).
- A perda da mesma identidade USB para ambos os fluxos cancela as sessões. Selecionar novamente o telefone e ativar cada rota exige ação do usuário. A parada normal tenta liberar processos e recursos da concessão em ordem. Pendências vivem em memória e são reconciliadas quando o servidor e o transporte permitem. Veja as limitações em [RISKS_AND_KNOWN_ISSUES.md](RISKS_AND_KNOWN_ISSUES.md).

## Contratos de processo e sinal de atividade

| Fluxo | Início e controle | O que muda o estado |
| --- | --- | --- |
| Display | `nexus-monitors` verifica a adaptação. `connect 127.0.0.1:<porta> --no-clipboard`, com `--no-audio` quando solicitado. Comandos textuais `confirm`, `reject` e `stop` via stdin. | `DisplayProcessProtocol` distingue socket, pareamento, handshake e configuração. `CONFIG stream=` válido após as evidências de conexão indica `Streaming` no host. Monitor virtual e espelhamento são capacidades distintas. |
| Captura | `probe` para inventário. `run` recebe porta, sensores, DLL e ganho inicial. O worker aceita JSON v1 com `stop` e `gain`. | `ready` indica sockets scrcpy abertos. Eventos `capturing`, `endpoint`, `published`, `failed` e `endpoint-failed` são projetados por sensor. `Streaming` exige confirmação de captura, endpoint e publicação. |
| Testes e contrato legado | `ProcessSupervisor` também suporta `Probe`, `Service` e workers JSON que implementam o contrato legado. | O pedido legado `device-status` tem resposta limitada à seleção ativa. O worker Plugcam atual usa o broker do coordenador, sem CLI ADB. |

O supervisor inicia processos com argumentos separados e stdin/stdout/stderr redirecionados. A janela de início definida pelas sessões é de 90 s para Display e 25 s para captura. A parada cooperativa dos motores tem prazo de 4 s e pode escalar para encerramento da árvore própria. A troca de perfil de câmera e microfone recria a sessão scrcpy. Threads na mesma captura podem isolar falhas de endpoints. Uma falha no servidor Android pode afetar os dois sensores. [ProcessSupervisor.cs](../../src/NexusBridge.Infrastructure/ProcessSupervisor.cs), [DisplaySession.cs](../../src/NexusBridge.Infrastructure/DisplaySession.cs), [CaptureSession.cs](../../src/NexusBridge.Infrastructure/CaptureSession.cs).

O estado global é calculado em `ConnectionSession.Snapshot`. `Connected` pode representar apenas o USB. `Streaming` depende dos eventos de mídia. `Degraded` indica falha solicitada ou limpeza pendente sem apagar o estado dos demais motores. Periféricos ainda desligados não bloqueiam a tela. A lista e os estados exatos vivem em [Connections.cs](../../src/NexusBridge.Abstractions/Connections.cs) e [Capture.cs](../../src/NexusBridge.Abstractions/Capture.cs).

## Persistência e diagnóstico

| Local | Conteúdo |
| --- | --- |
| `%LOCALAPPDATA%\NexusBridge\logs\session.jsonl` | `StructuredLog` grava data UTC, nível, origem, evento, mensagem e código de saída. Mantém cerca de 250 entradas na memória e rotaciona a partir de 2 MiB para `.1`. |
| `%LOCALAPPDATA%\NexusBridge\display\host.json` | Armazenamento Use That Screen definido por `USETHATSCREEN_STORE`. Pode conter dados de pareamento. |
| Estado em memória | Transporte selecionado, concessões e limpeza pendente, perfil de captura e estado operacional. A mídia passa por sockets, buffers e endpoints nativos. |

O parser do Display suprime linhas privadas conhecidas e limita mensagens. O worker de captura descarta o nome enviado pelo aparelho no handshake e não persiste vídeo ou PCM. Revise logs e metadados antes de compartilhá-los. [StructuredLog.cs](../../src/NexusBridge.Infrastructure/StructuredLog.cs), [DisplayProcessProtocol.cs](../../src/NexusBridge.Infrastructure/DisplayProcessProtocol.cs), [capture.rs](../../workers/plugcam/src/capture.rs).

## Separação entre implementação e projeto futuro

O caminho de produção atual é USB, com IPC de controle por stdio. Named Pipes, reinício transparente da sessão, distribuição automática dos drivers, suporte LAN e câmera virtual Media Foundation ficam fora do código Nexus auditado. Media Foundation é usada no pipeline como codec Windows. Veja o [roadmap](ROADMAP.md) e as arquiteturas específicas de [Display](../architecture/DISPLAY_ENGINE_INTEGRATION.md) e [câmera e áudio](../architecture/CAMERA_AUDIO_INTEGRATION.md).
