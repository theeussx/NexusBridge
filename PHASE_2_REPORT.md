# Nexus Bridge · Relatório da Fase 2

Validação em 21 de dezembro de 2026 no Windows 10 Pro 22H2 x64, build 19045. Trabalho local em `feat/phase-2-display`, criada a partir da `main` em `d490d9160cd11723831c1d32d85a361bf15938b2`.

O Nexus ganhou uma sessão de tela com encaminhamento ADB próprio, controle independente da CLI Rust, supervisão por evidência real do processo e opções de iniciar, parar, repetir e configurar áudio de saída. O dash confirma o fluxo após a resposta do cliente e `CONFIG stream=`. Câmera e microfone permanecem planejados para a Fase 3. Os ensaios de bancada passaram. A recepção de mídia em um Android físico continua pendente.

## 1. Build e testes automatizados

| Verificação | Resultado observado |
| --- | --- |
| Solução Release com SDK .NET 10.0.405 | Compilou com 0 avisos e 0 erros. |
| `dotnet test NexusBridge.slnx -c Release --no-build --no-restore` | 39 passaram, 0 falharam, 0 ignorados. Inclui a suíte da Fase 1 e os testes de encaminhamento, sessão de tela, consentimento e recuperação. |
| Publish WPF para `win-x64` com runtime incluído | Concluído em `src/NexusBridge.Desktop/bin/Release/net10.0-windows10.0.19041.0/win-x64/publish/`. |
| Use That Screen, Rust 1.100.1 | Build debug com `cargo build --locked --offline --bin usethatscreen-win` concluído. `cargo test --locked --offline --lib --bin usethatscreen-win` passou com 54 testes da biblioteca e 0 falhas. |
| CLI real em loopback, com um listener de teste que não envia dados | A CLI registrou conexão, recebeu `stop` por stdin e encerrou durante o handshake com código 2, antes de emitir `CONFIG stream=`. O ensaio confirmou a parada cooperativa antes da mídia. |

O checkout original do Use That Screen corresponde a `efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b`. A licença MIT foi conferida e seu aviso foi preservado junto ao patch e ao executável local. O binário da Fase 0 respondeu ao `--help`, mas a integração usa uma recompilação do mesmo commit com a adaptação mínima de modo de display, inventário e parada. A CLI gerada está em `%TEMP%\nexusbridge-phase2-display\rust-target\debug\usethatscreen-win.exe`. [Build reproduzível da CLI](workers/usethatscreen/README.md).

## 2. Testes com ADB simulado

Um processo de teste implementou o protocolo do servidor ADB em porta temporária de loopback. O Nexus confirmou o formato da resposta de criação, o seletor por ID de transporte, a listagem, a remoção de uma porta e a preservação do encaminhamento externo. A suíte também cobre porta inválida, recusa, divergência de serial e transporte, listener fora do loopback, troca de servidor, cancelamento após alocação e tentativa de limpeza offline.

O executável simulado de tela cobriu conexão TCP sem vídeo, pareamento confirmado e recusado, configuração de streaming, áudio solicitado ou desligado, timeout, parada, saída inesperada e recuperação. Perder o USB encerrou a tela e liberou os recursos na simulação. A mesma identidade serial em um novo transporte exigiu reconexão explícita. Câmera e microfone permaneceram fora do ciclo de vida de tela.

## 3. Android físico e ADB real

O dashboard publicado abriu e executou **Detectar USB** por UI Automation com Platform-Tools 37.0.3-16887417. A primeira descoberta iniciou o servidor ADB em loopback. O servidor respondeu que nenhum dispositivo USB foi identificado. **Iniciar tela** permaneceu desabilitado, o estado ficou **Parado** e fechar a janela retornou código 0 e liberou a porta 5037 que estava livre antes do ensaio.

Sem um Android USB autorizado, o ensaio físico ficou bloqueado antes da criação do encaminhamento. Estão pendentes confirmação de imagem, áudio, toque, desconexão durante mídia, reconexão e remoção de um encaminhamento real. FPS, resolução, latência e limitações do aparelho ficam sem medição.

## 4. VDD

O inventário PnP encontrou o adaptador Intel e o Monitor Genérico PnP. A CLI Rust retornou `nexus-monitor virtual=false` e o inventário de drivers não encontrou `MttVDD.inf`. A validação de área de trabalho estendida depende de um VDD presente, monitor enumerado e uma sessão confirmada no Android. A operação do Nexus nesta fase foi de consulta ao inventário.

## 5. Espelhamento

A suíte confirmou que o dashboard classifica o modo pelos parâmetros reais do log recebido do processo e que módulos planejados ficam fora do critério de streaming. A CLI real chegou à conexão local sem configurar vídeo no ensaio com listener inerte. A validação visual do espelhamento está pendente de um Android com o cliente aberto.

## 6. APK e dependências

| Dependência | Situação |
| --- | --- |
| Gradle Wrapper 9.3.1 | Script e JAR presentes no clone fixado. O Wrapper carregou o projeto no cache local. |
| JDK 17 | Ausente. O Java disponível é Temurin 21.0.13.1. A tentativa `gradlew.bat --offline --no-daemon :app:assembleDebug` falhou com código 1 ao resolver o compilador Java 17 de `:app:compileDebugJavaWithJavac`. |
| Android SDK API 36 e Build Tools | Nenhuma instalação identificada nas localizações verificadas. `ANDROID_HOME` e `ANDROID_SDK_ROOT` estavam ausentes. O Gradle parou antes de validar os pacotes do SDK. |
| Android Platform-Tools | Presente e executado, revisão 37.0.3-16887417. |

A geração do APK debug ficou bloqueada. O nome esperado após build bem-sucedido é `android/app/build/outputs/apk/debug/app-debug.apk` dentro do checkout upstream. [Configuração do cliente Android](docs/ANDROID_CLIENT_SETUP.md).

## 7. Riscos e validação restante

- O ADB permite verificar a tupla do encaminhamento, mas não tem um identificador de propriedade consultável ou remoção condicional. Um cliente externo que reatribua a mesma porta entre a listagem e a remoção cria uma corrida. Uma substituição com tupla idêntica é indistinguível. O Nexus recusa regras divergentes e registra uma limpeza não confirmada em vez de adivinhar uma porta. [Arquitetura do Display Engine](docs/architecture/DISPLAY_ENGINE_INTEGRATION.md).
- A transição para **Transmitindo** confirma a configuração no host. A confirmação de quadros renderizados, áudio reproduzido e toque depende do ensaio com Android autorizado.
- O Windows 10 Pro 22H2 executou o build e o dashboard testados. A condição de suporte oficial do .NET 10 continua descrita no [relatório da Fase 1](PHASE_1_REPORT.md).
- O próximo aceite físico é instalar o APK de teste no Android autorizado, confirmar vídeo, som e toque em espelhamento, encerrar e conferir o mapa ADB. Depois, repetir com um monitor virtual já instalado em modo Estender.

Os clones de referência passaram pela conferência de integridade. A branch da fase permanece local e os relatórios das Fases 0 e 1 foram preservados.
