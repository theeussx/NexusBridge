# Nexus Bridge · Relatório da Fase 1

Validação realizada entre 20 e 21 de dezembro de 2026 no Windows 10 Pro 22H2 x64, build 19045.6466.

## Fundação implementada

- A solução `NexusBridge.slnx` separa contratos, estado de sessão, infraestrutura Windows e dashboard WPF. A interface permite detectar USB, selecionar por serial, conectar, desconectar, inspecionar os três motores e repetir a inicialização de um motor que falhou.
- O gerenciador ADB verifica a revisão do executável e o proprietário da porta TCP 5037. Reutiliza o servidor compatível ou inicia um único processo em loopback. Seleciona transportes USB identificados pelo campo protobuf de tipo, exige serial e ID de transporte e invalida a sessão quando o transporte desaparece ou é substituído.
- O supervisor captura stdout e stderr, confirma prontidão pelo contrato de controle, registra PID e código de saída, trata timeouts e tenta parada cooperativa antes de solicitar encerramento forçado. O canal JSON por stdin/stdout encaminha apenas a consulta de estado do transporte selecionado e rejeita operações de controle do ADB.
- Os logs estruturados têm rotação e ficam em `%LOCALAPPDATA%\NexusBridge\logs\session.jsonl`. O estado global só indica conexão completa após a confirmação dos motores. O dashboard apresenta uma sessão parcial quando o telefone é confirmado e os motores continuam indisponíveis.

## Evidência obtida

| Verificação | Resultado |
| --- | --- |
| `dotnet build NexusBridge.slnx -c Release` | Passou com SDK 10.0.405, zero avisos e zero erros. |
| `dotnet test NexusBridge.slnx -c Release --no-build --no-restore` | 18 testes passaram em .NET 10.0.16 x64, zero falhas e zero ignorados. Cobrem descoberta e seleção simuladas, framing e tipo de transporte protobuf, perda ou substituição do USB, estados globais, inicialização, logs, parada cooperativa e forçada, timeout, rejeição de controle do ADB e recuperação isolada após falha da câmera. |
| `dotnet publish` do desktop com `-r win-x64 --self-contained true` | Publicação local concluída. O executável abriu sem depender de `DOTNET_ROOT` no processo filho. O diretório `licenses` preserva os avisos das dependências distribuídas pelo publish. |
| Ensaio WPF com UI Automation | A janela abriu em **Desconectado** e manteve **Conectar** desabilitado sem um transporte disponível. O Nexus recusou 5037 ocupada por um listener de teste e preservou esse listener. |
| ADB real | Com a porta livre, iniciou Platform-Tools 37.0.3-16887417. Duas descobertas mantiveram o mesmo PID, sem endpoints UDP no processo supervisionado. A consulta real não encontrou um Android USB. Fechar o dashboard retornou código 0 e encerrou o ADB iniciado por ele. |
| CLI real de usethatscreen | A versão compilada na Fase 0 foi executada pelo supervisor com `--help`. Retornou código 0 e estado **Binário verificado**. |

A suíte usa processos simulados para a conexão de ponta a ponta. A seleção de um telefone físico, os drivers, a mídia e a concorrência dos motores Rust reais seguem sem validação com hardware. Os três repositórios de referência passaram pela conferência de integridade. Nenhum driver ou ferramenta de sistema foi instalado.

## Problemas observados

1. O ADB Windows rejeitou `-L tcp:127.0.0.1:5037` e encerrou a primeira tentativa. A forma `-L tcp:5037`, sem `-a`, funcionou; o Nexus confirmou os endereços locais e o PID pela tabela TCP do Windows.
2. A configuração inicial do ADB abriu um alerta do Firewall do Windows. Nenhuma permissão foi concedida. O processo iniciado pelo Nexus passou a usar `ADB_MDNS=0`. A versão final completou a descoberta sem endpoints UDP no PID monitorado.
3. A listagem textual do ADB pode omitir `usb:` dependendo do backend. A versão final usa o campo `connection_type` no protocolo protobuf e inclui a licença BSD-3-Clause de Google.Protobuf. [Manual ADB](https://android.googlesource.com/platform/packages/modules/adb/+/HEAD/docs/user/adb.1.md), [esquema](https://android.googlesource.com/platform/packages/modules/adb/+/HEAD/proto/adb_host.proto), [licença](docs/licenses/Google.Protobuf-LICENSE.txt).

## Dependências e suporte

O JDK disponível é Temurin 21.0.13.1. Faltam um **JDK 17** e um **Android SDK com API 36** para o cliente usethatscreen. O Platform-Tools já está no PATH. As verificações do desktop reutilizaram o SDK .NET 10 portátil da Fase 0. [Detalhes Android](android/README.md).

O dashboard WPF e os testes executaram no Windows 10 Pro 22H2 instalado. Essa edição e versão ficam fora da matriz oficial vigente do .NET 10. O alvo permanece .NET 10. As opções são usar Windows 11 x64 em uma edição e release listados para produção ou manter 22H2 como alvo de compatibilidade interno, com aceitação específica baseada em ensaios. Incluir o runtime no publish facilita a implantação e não amplia o suporte oficial ao sistema. [Sistemas suportados por .NET 10](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md), [ciclo de vida Windows 10](https://learn.microsoft.com/en-us/lifecycle/announcements/windows-10-end-of-support).

## Situação dos motores

| Componente | Situação |
| --- | --- |
| Display Engine | Adaptador de verificação real de `usethatscreen-win.exe --help`. Disponível ao configurar `NEXUSBRIDGE_DISPLAY_CLI`. A verificação não inicia transmissão. |
| Camera Engine | Indisponível. A CLI de manutenção do Plugcam e a GUI Tauri não são iniciadas pelo Nexus. Falta adaptar o pipeline para um worker sob o contrato do Nexus. |
| Audio Engine | Indisponível. O microfone requer integração do pipeline Plugcam, e a saída no Android requer integrar o caminho usethatscreen. A supervisão já permite ciclos de vida independentes. |
| DDisplay | Referência técnica. Código e binários seguem fora da solução até a confirmação de licença. |

## Próximos passos da Fase 2

1. Preparar o JDK 17 e o Android SDK, validar o cliente de tela e a seleção USB com Android físico, incluindo autorização, troca e reconexão.
2. Adicionar ao broker uma operação restrita de túnel por serial e proprietário, com limpeza em parada e falha. Integrar o usethatscreen por `connect` ao endpoint de loopback criado pelo Nexus.
3. Extrair a frente de controle do Plugcam em workers compatíveis com o broker e validar o isolamento entre câmera e microfone. Avaliar Job Objects para garantir a contenção de subprocessos dos workers.
4. Em ambiente de teste autorizado, validar VDD, câmera virtual e endpoints de áudio. Após os testes individuais, medir a operação simultânea e a recuperação no Windows e Android reais.

O executável local está em `src/NexusBridge.Desktop/bin/Release/net10.0-windows10.0.19041.0/win-x64/publish/NexusBridge.Desktop.exe`. Veja as [instruções de execução](README.md) e a [arquitetura implementada](docs/architecture/PHASE_1_ARCHITECTURE.md).
