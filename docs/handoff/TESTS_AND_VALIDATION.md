# Testes e validação

**Finalidade** — localizar as suítes, reproduzir verificações e separar evidência de software do aceite com hardware. **Auditoria** — 22 de dezembro de 2026, America/Fortaleza.

A execução posterior, com evidência por critério e bloqueios de laboratório atualizados, está no [registro de aceite de USB e mídia](USB_MEDIA_ACCEPTANCE.md).

Em 23 de dezembro de 2026, o script oficial Android gerou a prévia 0.3.1 e passou em **52 testes Android**. O build Release e o publish autocontido `win-x64` do coordenador passaram, com **57 testes .NET** aprovados na execução sequencial. O worker Display compilou e passou em **56 testes Rust**. O ensaio explícito do MttVDD também passou na máquina física, sem telefone conectado. A [auditoria do Display](DISPLAY_OPTIONS_STATUS.md) reúne os resultados e o histórico anterior às correções. A tabela a seguir preserva o histórico da auditoria de 22 de dezembro.

## Evidências e procedência

| Ensaio | Origem | Resultado e limite |
| --- | --- | --- |
| Build e publish do Nexus atual | **Executado nesta auditoria.** SDK 10.0.405 em cópia temporária dos fontes e projetos do workspace, incluindo a Fase 3 | Release passou com zero avisos e erros. Publish autocontido `win-x64` passou. A aplicação publicada nessa cópia não foi iniciada. |
| xUnit da solução atual | **Executado nesta auditoria.** `dotnet test NexusBridge.slnx -c Release --no-build --no-restore` na cópia | 53 passaram, zero falharam e zero foram ignorados. Coleções sequenciais por configuração temporária no output de testes. |
| xUnit nos checkpoints anteriores | **Relatórios existentes.** [Fase 1](../../PHASE_1_REPORT.md) e [Fase 2](../../PHASE_2_REPORT.md) | 18 e 39 testes passaram, respectivamente, com zero falhas e zero ignorados. A segunda suíte acrescentou forward, sessão de tela, consentimento e recuperação. |
| Inventário de endpoints e VDD | **Executado nesta auditoria.** `Manage-NexusCamera.ps1 -Action Status`, `nexus-capture.exe probe`, `usethatscreen-win.exe nexus-monitors` e `pnputil /enum-drivers` | O registro Nexus estava ausente, o worker retornou `microphone=false` e a CLI indicou `virtual=false` nas duas saídas enumeradas. A listagem não encontrou `MttVDD.inf`. |
| Loopback Windows, worker e DLL reais | **Executado nesta auditoria.** `Test-CaptureLoopback.ps1` com artefatos locais existentes | Leitura da gravação scrcpy upstream e publicação DirectShow de 640 × 480 com rota de áudio indisponível. O publicador indicou `consumer=false` e o worker encerrou cooperativamente. O binário nativo foi reutilizado da Fase 3. |
| Build e unitários do worker e da DLL atuais da Fase 3 | **Relatório existente.** [Fase 3](../../PHASE_3_REPORT.md) | Cargo compilou, 66 testes Rust passaram, 3 foram ignorados e nenhum falhou. DLL x64 compilada com avisos MSB8029 de pasta temporária. A auditoria atual conferiu os artefatos, os avisos e o SHA-256 do servidor. |
| Display Rust adaptado | **Relatório existente.** [Fase 2](../../PHASE_2_REPORT.md) | 54 testes Rust de biblioteca passaram. CLI real encerrou cooperativamente em loopback durante o handshake sem configurar mídia. O probe foi repetido nesta auditoria. |
| WPF publicado e ADB real | **Relatórios existentes.** [Fase 1](../../PHASE_1_REPORT.md), [Fase 2](../../PHASE_2_REPORT.md) e [Fase 3](../../PHASE_3_REPORT.md) | UI Automation registrou descoberta, controles desabilitados sem seleção e encerramento com limpeza do listener próprio. O inventário ADB dos ensaios não detectou telefone USB. A auditoria atual consultou a versão do ADB, sem refazer a descoberta. |
| Baselines de upstream | **Relatório existente.** [Prova de viabilidade da Fase 0](../architecture/REPOSITORY_AUDIT.md#prova-de-viabilidade) | Use That Screen Windows 66, Plugcam Windows 272 e DDisplay Windows 13 no .NET 8 e 13 na variante temporária .NET 10. São suítes distintas do Nexus. A auditoria original também registrou testes Node e C++ de Plugcam. |
| Cliente Android Use That Screen | **Código e relatório existentes.** [Configuração](../ANDROID_CLIENT_SETUP.md), [Fase 2](../../PHASE_2_REPORT.md) | Wrapper e fontes JUnit/Robolectric e de instrumentação existem. O build anterior parou por ausência de JDK 17. A auditoria não gerou APK nem executou testes Android. |
| Dispositivos e consumidores | **Pendente.** | Falta ensaio com telefone autorizado e endpoints instalados. A gravação já existente e o forward simulado dão evidência de banco. |

## Inventário das suítes .NET

| Arquivo | Casos cobertos |
| --- | --- |
| [AdbTests.cs](../../tests/NexusBridge.Tests/AdbTests.cs) e [SessionTests.cs](../../tests/NexusBridge.Tests/SessionTests.cs) | ADB, framing, seleção e substituição de identidade, desconexão e estados. Incluem a composição de teste legada. |
| [ProcessTests.cs](../../tests/NexusBridge.Tests/ProcessTests.cs) | Processos simulados, eventos JSON, captura de logs, verificação, falha, parada, isolamento e operação ADB não permitida. |
| [ForwardTests.cs](../../tests/NexusBridge.Tests/ForwardTests.cs) e [DisplayTests.cs](../../tests/NexusBridge.Tests/DisplayTests.cs) | Falso servidor ADB, forward do Display, divergência de identidade, cancelamento, estado configurado, pareamento, parada e preservação de mapeamentos externos. |
| [CaptureSessionTests.cs](../../tests/NexusBridge.Tests/CaptureSessionTests.cs) | Perfis, reconfiguração, falhas de endpoint, Display preservado, indisponibilidade de endpoint, limpeza e ausência de autoativação na reconexão. |
| [ScrcpyBrokerTests.cs](../../tests/NexusBridge.Tests/ScrcpyBrokerTests.cs) e [ScrcpyWireTests.cs](../../tests/NexusBridge.Tests/ScrcpyWireTests.cs) | Limites de API, propriedade da concessão, liberação seletiva e protocolo sync/shell v2 em loopback simulado. |

## Como repetir

```powershell
dotnet build NexusBridge.slnx -c Release
dotnet test NexusBridge.slnx -c Release --no-build --no-restore
dotnet publish src/NexusBridge.Desktop -c Release -r win-x64 --self-contained true
```

Rode os testes que iniciam processos depois de builds nativos pesados. A Fase 3 registrou timeouts intermitentes quando C#/Rust compilavam juntos. Em cópia temporária, crie no output de `NexusBridge.Tests` um `xunit.runner.json` com `{"parallelizeTestCollections":false}` para repetir a execução sequencial da auditoria. Preserve uma configuração existente.

- **Rust Display.** Execute [Build-DisplayCli.ps1](../../workers/usethatscreen/Build-DisplayCli.ps1). Na cópia preparada com o patch, rode `cargo test --locked --manifest-path windows/Cargo.toml --lib --bin usethatscreen-win`. O clone upstream, sem o patch, é útil como baseline separado.
- **Rust captura e C++.** Execute [Build-Capture.ps1](../../workers/plugcam/Build-Capture.ps1) com `-Upstream .\plugcam -Test`. Use [Test-CaptureLoopback.ps1](../../workers/plugcam/Test-CaptureLoopback.ps1) com `-Artifacts` apontando para a saída. Esse ensaio usa a gravação do upstream e o publicador Windows, sem registrar a DLL.
- **Android.** No clone Use That Screen pinado e com a toolchain pronta, rode `gradlew.bat :app:assembleDebug :app:testDebugUnitTest`. Reserve `gradlew.bat :app:connectedDebugAndroidTest` para o Android autorizado e com ADB compatível. [Detalhes do cliente](../ANDROID_CLIENT_SETUP.md).
- **Windows com interação.** Após autorização para configurar os endpoints, siga os guias de [câmera](../CAMERA_SETUP.md), [microfone](../MICROPHONE_SETUP.md) e [rollback](../architecture/DEVICE_SETUP_AND_ROLLBACK.md). Identifique Windows, modelo/API Android, endpoints, versões dos builds e logs relevantes redigidos.

## Matriz de aceite físico

| Critério | Estado verificado | Evidência de aceite a coletar |
| --- | --- | --- |
| Android detectado por USB | Seleção física confirmada nos ensaios de espelhamento e extensão. | Repetir a descoberta após perda de USB durante mídia. |
| Autorização ADB | USB autorizado no ensaio físico. Estados e troca cobertos em testes. | Registrar a transição de primeira autorização e a troca do transporte. |
| Imagem recebida no Android | Espelhamento e extensão confirmados pelo usuário. O novo enquadramento ainda falta em aparelho. | Exercitar a 0.3.1 e registrar resolução, taxa e latência quando medidas. |
| Áudio do PC recebido no Android | Opção e argumentos exercitados; entrega pendente. | Ouvir áudio com a opção ligada e verificar ausência com a opção desligada. |
| Toque e interação | Pendente no Nexus com telefone. | Exercitar toque, movimento e cliques em sessão real. |
| Monitor virtual reconhecido | VDD detectado e extensão no telefone na prévia anterior. A 0.3.1 passou no ensaio local de retirada e reativação do MttVDD. | Validar parada pelo dashboard, perda de USB, reconexão e limite do cursor com o telefone. |
| Webcam reconhecida pelo Windows | Filtro Nexus sem registro. A Fase 3 enumerou a categoria DirectShow sem encontrar o Nexus. | Registrar explicitamente e conferir nome/CLSID em enumeração x64 e aplicativo de destino. |
| Entrega de quadros | Publicação em memória para a DLL com gravação upstream, sem consumidor. | Quadro vivo da câmera frontal e traseira chegando a um consumidor e abertura/fechamento repetidos. |
| Microfone reconhecido pelo Windows | VB-CABLE indisponível no probe. | Identificar o par ativo e selecionar CABLE Output no consumidor. |
| Entrega de PCM | Processamento automatizado e falha de endpoint isolada em loopback. | Observar escrita WASAPI e receber amostras do telefone no aplicativo. Registrar ganho, clipping e níveis. |
| Motores simultâneos | Perfis e isolamento verificados em simuladores. | Display, câmera e microfone no mesmo Android. Exercitar ambas as ordens de ativação e falha isolada. |
| Reconexão após desconexão | Automação de troca de identidade e revogação. | Desconectar durante cada fluxo, comparar forwards e confirmar nova seleção com sensores desligados. |
| Instalação, atualização e remoção | Consulta executada, sem alteração de drivers ou do registro COM. | Validar cada operação autorizada, rollback, câmeras de terceiros e preservação dos endpoints padrão. |

Um resultado automatizado comprova somente o caminho executado. Registre testes de loopback, simulação e dispositivo real separadamente.
