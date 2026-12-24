# Guia operacional para o próximo agente

**Finalidade** — permitir a retomada sem histórico de conversa e evitar perda do código local. **Revisão** — 23 de dezembro de 2026, America/Fortaleza.

## Primeiros 15 minutos

1. Leia a [auditoria de enquadramento e monitor virtual](DISPLAY_OPTIONS_STATUS.md), [CURRENT_STATE.md](CURRENT_STATE.md), [ARCHITECTURE.md](ARCHITECTURE.md), [TESTS_AND_VALIDATION.md](TESTS_AND_VALIDATION.md), [RISKS_AND_KNOWN_ISSUES.md](RISKS_AND_KNOWN_ISSUES.md) e [ROADMAP.md).
2. Inspecione o conteúdo recebido antes de usar comandos que mudem a árvore. Use `git status --short --branch`, `git branch -avv`, `git log --all --oneline --decorate`, `git diff --name-status main...HEAD`, `git diff --name-status HEAD` e `git ls-files --others --exclude-standard`. Compare as fases com [PROJECT_HISTORY.md](PROJECT_HISTORY.md).
3. Se recebeu somente a `main` do remoto, obtenha uma transferência autorizada da Fase 2 local e da Fase 3 de trabalho. Conservar apenas `git diff` perde arquivos da Fase 3 ainda não rastreados. Na mesma máquina, o workspace já é a fonte de partida. Registre divergências se houver mudanças posteriores.
4. Confirme a toolchain portátil e os pins dos clones com [ENVIRONMENT_AND_DEPENDENCIES.md](ENVIRONMENT_AND_DEPENDENCIES.md). Rode as suítes sem builds nativos pesados concorrentes. Capture os diffs do clone ignorado separadamente se for preciso estudá-los. Os scripts exportam o pin, o que deixa essas edições fora dos builds.
5. Verifique o acesso ao laboratório. Faça inventário sem alterações com `adb version`, `nexus-monitors`, `nexus-capture.exe probe` e `Manage-NexusCamera.ps1 -Action Status` conforme disponíveis. Antes de executar uma CLI que possa iniciar ADB, prefira a descoberta pelo Nexus ou confirme a compatibilidade do servidor existente.

## Onde mexer por tipo de tarefa

| Alvo | Entrada e testes |
| --- | --- |
| Seleção, reconexão e estado global | [AdbManager.cs](../../src/NexusBridge.Core/AdbManager.cs), [ConnectionSession.cs](../../src/NexusBridge.Core/ConnectionSession.cs), testes `AdbTests` e `SessionTests`. |
| Display e áudio PC → Android | [DisplaySession.cs](../../src/NexusBridge.Infrastructure/DisplaySession.cs), [DisplayProcessProtocol.cs](../../src/NexusBridge.Infrastructure/DisplayProcessProtocol.cs), [AdbForwardBroker.cs](../../src/NexusBridge.Infrastructure/AdbForwardBroker.cs), testes `DisplayTests` e `ForwardTests`. |
| Câmera, microfone e controle remoto | [CaptureSession.cs](../../src/NexusBridge.Infrastructure/CaptureSession.cs), [ScrcpySessionBroker.cs](../../src/NexusBridge.Infrastructure/ScrcpySessionBroker.cs), [ScrcpyAdbTransport.cs](../../src/NexusBridge.Infrastructure/ScrcpyAdbTransport.cs), [worker](../../workers/plugcam) e testes `CaptureSessionTests`, `ScrcpyBrokerTests` e `ScrcpyWireTests`. |
| Composição WPF e subprocessos | [App.xaml.cs](../../src/NexusBridge.Desktop/App.xaml.cs), [MainWindow.xaml.cs](../../src/NexusBridge.Desktop/MainWindow.xaml.cs) e [ProcessSupervisor.cs](../../src/NexusBridge.Infrastructure/ProcessSupervisor.cs). |

## Regras operacionais

- Trabalhe com a revisão de referência confirmada. Preserve a separação entre broker, workers e aplicativos consumidores.
- Mantenha código, fontes upstream, artefatos e arquivos de evidência em seus escopos. Mutações Git e ações de sistema dependem da autorização da tarefa. Para registro, instalação ou remoção autorizados, siga [DEVICE_SETUP_AND_ROLLBACK.md](../architecture/DEVICE_SETUP_AND_ROLLBACK.md).
- Use ações tipadas do ADB e concessões próprias. Testes de integridade do servidor e convivência devem preservar recursos alheios. Ative câmera e microfone só mediante ação explícita.
- Guarde, para cada ensaio, edição/build Windows, revisão ADB, modelo/API Android quando autorizado, configuração de drivers, versão de cada artefato, ação realizada, resultado observável e origem da evidência. Redija seriais, pareamentos, nomes e caminhos pessoais.
- Quando faltar hardware, rode o que for possível com simuladores e loopback. Registre o bloqueio físico e o ponto em que a execução parou. Para alterações, use a ordem e os critérios no [roadmap](ROADMAP.md).

## Skills sugeridas

Use `git-workflow` para inspeção e transferência Git, `dotnet-patterns` para a orquestração gerenciada, `rust-patterns` para os workers e `csharp-testing` ou `rust-testing` para cenários específicos. Para UI Automation Windows ou ensaio de endpoints, consulte `ecc:windows-desktop-e2e` se estiver disponível. A disponibilidade e as instruções das skills dependem da sessão seguinte.
