# Estado atual do workspace

**Finalidade** — identificar a base exata a transferir e distinguir implementação, distribuição e validação física. **Auditoria** — 22 de dezembro de 2026, America/Fortaleza.

## Revisão de 23 de dezembro de 2026

O APK Android permanece em `Downloads/NexusBridge-0.3.1-preview`. O ZIP Windows mais recente, em `Downloads/NexusBridge-0.3.2-preview`, inclui a opção de manter só a saída dedicada desligada após reiniciar. O teste no Windows confirmou que a saída MttVDD dedicada pode ser retirada e reativada temporariamente. A sessão completa com um telefone continua pendente. [Verificação do Display](DISPLAY_OPTIONS_STATUS.md).

O workspace segue em `feat/phase-3-camera-audio` no commit `985ecdd`. Na abertura da auditoria desta data, havia 20 arquivos rastreados modificados e 61 não rastreados. O clone ignorado Use That Screen segue no pin `efb0a9d`, com edições locais. O ZIP e o APK debug encontrados na abertura eram da prévia 0.3.0. [Auditoria do Display](DISPLAY_OPTIONS_STATUS.md).

USB, espelhamento e tela estendida foram observados no aparelho. O Nexus recebeu PCM do microfone Android em `CABLE Input` enquanto o Display continuava ativo. Seguem pendentes a recepção em um aplicativo consumidor, a câmera física e a recuperação completa após perda de USB. O monitor virtual continuava ativo sem o motor de tela rodando. [Aceite físico](USB_MEDIA_ACCEPTANCE.md).

## Git no início da auditoria

| Item | Observação |
| --- | --- |
| Repositório | `theeussx/NexusBridge` no GitHub, remoto `origin`. |
| Branch ativa | `feat/phase-3-camera-audio`, sem upstream configurado. |
| HEAD e checkpoint da Fase 2 | `985ecddfee84ba7c3b7c7148c1a5e9c5b8d01d6f` em ambas as refs locais `feat/phase-2-display` e `feat/phase-3-camera-audio`. |
| `main` e `origin/main` | `d490d9160cd11723831c1d32d85a361bf15938b2`. `git ls-remote --heads origin` retornou somente `refs/heads/main` nesse commit. `origin/HEAD` aponta para `origin/main`. |
| Diferença commitada | `git rev-list --left-right --count main...HEAD` mostrou 0 à esquerda e 1 à direita. O commit da Fase 2 afeta 25 arquivos. |
| Mudanças sem commit, antes deste pacote | 12 arquivos rastreados modificados, 27 arquivos não rastreados, nenhuma remoção e nenhuma alteração no índice. Depois da auditoria, os 12 arquivos desta pasta também ficam no workspace. |

**Arquivos rastreados modificados da Fase 3** — `README.md`; `src/NexusBridge.Core/ConnectionSession.cs`; `App.xaml.cs`, `Dashboard.cs`, `MainWindow.xaml` e `MainWindow.xaml.cs` em `src/NexusBridge.Desktop/`; `AdbSocket.cs`, `NexusBridge.Infrastructure.csproj`, `ProcessSupervisor.cs` e `WindowsAdbHost.cs` em `src/NexusBridge.Infrastructure/`; `tests/NexusBridge.TestWorker/Program.cs`; `workers/plugcam/README.md`.

| Novos arquivos da Fase 3 que precisam acompanhar a transferência | Conteúdo |
| --- | --- |
| `src/NexusBridge.Abstractions/Capture.cs` e `src/NexusBridge.Infrastructure/` | Contratos, `CameraRegistration.cs`, `CaptureSession.cs`, `ScrcpyAdbTransport.cs`, `ScrcpySessionBroker.cs`. |
| `tests/NexusBridge.Tests/` | `CaptureSessionTests.cs`, `ScrcpyBrokerTests.cs`, `ScrcpyWireTests.cs`. |
| `workers/plugcam/` | Manifests Cargo, 3 fontes Rust, 3 licenças e 6 scripts de extração, build, avisos, manutenção e ensaio. |
| Relatório e guias | `PHASE_3_REPORT.md`, `docs/CAMERA_SETUP.md`, `docs/MICROPHONE_SETUP.md`, `docs/architecture/CAMERA_AUDIO_INTEGRATION.md` e `docs/architecture/DEVICE_SETUP_AND_ROLLBACK.md`. |

`.gitignore` exclui os três clones de referência, diretórios `bin/`, `obj/`, `.vs/`, `TestResults/` e arquivos `*.user`. Os clones locais e os artefatos compilados têm valor para repetir os ensaios. Recrie ou transfira cada um separadamente conforme os pins e licenças. Consulte [ENVIRONMENT_AND_DEPENDENCIES.md](ENVIRONMENT_AND_DEPENDENCIES.md).

## Estado por função

| Função | Implementação neste workspace | Aceite que falta |
| --- | --- | --- |
| Seleção USB | Dashboard, descoberta protobuf pelo ADB do Nexus, seleção autorizada e verificação de identidade. Seleção confirmada com telefone real. | Validar perda durante mídia e troca do `transport_id` na reconexão. |
| Display | Espelhamento e extensão confirmados pelo usuário. Configuração de codec e ajuste de resolução estão no workspace 0.3.1. | Validar transmissão com as novas opções, remoção da área virtual ao desconectar, toque e áudio no telefone. |
| Câmera | Integrada nas alterações locais da Fase 3. Decoder e publicador DirectShow executaram com uma gravação de teste. | Registro autorizado, enumeração da câmera Nexus e quadros do Android em aplicativos Windows. |
| Microfone | VB-CABLE instalado e PCM real enviado a `CABLE Input` durante transmissão de tela. | Confirmar recepção por um aplicativo em `CABLE Output` e revalidar após reinicialização. |
| Simultaneidade | Brokers separados para tela e scrcpy. Perfis de câmera e microfone compartilham um worker. Há testes de isolamento, parada e reconexão. | Execução dos três motores no mesmo aparelho e medições da interrupção na reconfiguração. |
| Distribuição | Prévia 0.3.0 com ZIP Windows x64 e APK debug. Há scripts locais de empacotamento e registro explícito. | Fechar os builds reproduzíveis da 0.3.1, assinatura de produção, licenças e instalação e rollback em ambiente limpo. |

Um clone somente do remoto tem a fundação WPF da Fase 1. Para continuar a Fase 3, use este workspace ou uma transferência autorizada do commit local e de todos os arquivos acima. Siga a [validação](TESTS_AND_VALIDATION.md) e as [instruções de retomada](NEXT_AGENT_GUIDE.md).
