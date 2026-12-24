# Auditoria do enquadramento e do monitor virtual

**Finalidade** — registrar o que chegou aos pacotes, os bloqueios de build e o que falta validar na desconexão. **Auditoria** — 23 de dezembro de 2026, America/Fortaleza.

## Reinicialização do Windows

Após o reinício relatado em 23 de dezembro de 2026, o MttVDD ainda estava ativo em `2340 × 1080`, com o Nexus fechado. O identificador GDI mudou de `DISPLAY21` para `DISPLAY4`, reforçando que o GDI não é a identidade persistente da concessão. O workspace não tinha registro de uma concessão usada pelo aplicativo nessa máquina. A prévia 0.3.1 retirava a saída apenas da topologia em uso, enquanto o Windows podia reaplicar a topologia salva ao iniciar.

A versão Windows 0.3.2 acrescenta o ajuste reversível **Manter MttVDD desligado após reiniciar**. A saída dedicada é a única removida da topologia salva, após confirmação explícita. O ZIP 0.3.2 foi gerado em `Downloads/NexusBridge-0.3.2-preview`, com SHA-256 verificado. O APK 0.3.1 continua sendo o cliente compatível. [Ciclo de vida do Display](../architecture/DISPLAY_ENGINE_INTEGRATION.md).

A consulta de inventário somente leitura encontrou duas saídas na configuração ativa e duas na configuração salva. O build e o publish Windows passaram, com 59 testes .NET e 56 testes Rust aprovados. A 0.3.2 passou novamente no teste da retirada e reativação temporárias com o MttVDD instalado. O primeiro ensaio persistente depende de autorização para salvar a topologia do Windows.

## Implementação após a auditoria

- O script oficial Android agora normaliza o texto original e os trechos de substituição antes de aplicar a sobreposição. A gravação acompanha o fim de linha do arquivo upstream. A verificação isolada passou nas quatro combinações entre arquivo e trecho com CRLF ou LF.
- `android/Build-AndroidClient.ps1 -Test` concluiu a montagem da prévia 0.3.1 em `Downloads/NexusBridge-0.3.1-preview`. Foram **52 testes Android aprovados**, em 8 suítes, com a assinatura debug v2 verificada. O manifesto confirma `com.nexusbridge.display`, `versionCode=2` e `minSdk=25`. O APK foi acompanhado de seu SHA-256.
- O Windows 0.3.1 passou no build Release da solução, com zero avisos e erros, e no publish autocontido `win-x64`. A execução sequencial confirmou **57 testes .NET aprovados** após timeouts de três testes de subprocesso durante builds concorrentes. O ZIP está na mesma pasta da prévia Android. O worker de tela foi compilado a partir da exportação do pin com o patch e a sobreposição do Nexus. **56 testes Rust automatizados** passaram. O ensaio de hardware foi acionado separadamente.
- A caixa **Desativar monitor virtual ao parar** permite dedicar uma saída MttVDD estendida ao Nexus. A CLI guarda a identidade da saída, o modo e a sessão proprietária. O supervisor verifica a retirada após a parada e pode recuperar a concessão após a queda da CLI. A reinserção usa a saída registrada quando o usuário inicia outra sessão com a mesma opção marcada. [Ciclo de vida do Display](../architecture/DISPLAY_ENGINE_INTEGRATION.md).
- O teste no Windows 10 22H2 x64 com MttVDD `11.30.4.434` confirmou retirada após recuperação do processo, reativação em `2340 × 1080` na posição `(-2340, -104)` e nova retirada após parada cooperativa. A topologia inicial foi restaurada e a saída HDMI continuou como principal. Os ensaios de ponta a ponta com USB, imagem, toque e limite do cursor continuam a exigir um Android autorizado. A consulta ADB desta revisão retornou zero transportes.

## O que o usuário observou antes das correções

- A tela estendida funcionou no Android. Depois, o usuário relatou bordas grandes. O Android solicitou `2340 × 1080 @ 60 Hz` e o Nexus 0.3.0 negociou `1920 × 1080 @ 60 Hz` no modo `VirtualMonitor`.
- Foi adicionado o modo `2340 × 1080 @ 60 Hz` ao MttVDD `11.30.4.434`, com cópia de segurança da configuração anterior no ambiente de teste. O Windows e a consulta DXGI passaram a ver a resolução nova. A última sessão registrada ainda saiu em `1920 × 1080`. A causa dessa diferença entre a saída disponível e o vídeo negociado segue sem confirmação.
- O usuário relatou que o mouse atravessa a borda da tela principal após remover o USB. Nesta auditoria, nenhum processo Nexus ou motor de tela estava ativo. O Windows ainda enumerava o MttVDD ativo em `2340 × 1080 @ 60 Hz`. Isso confirma a área virtual remanescente. A desconexão e o movimento do mouse vieram do relato do usuário.

Veja as evidências da sessão física anterior no [registro de aceite](USB_MEDIA_ACCEPTANCE.md).

## Código e artefatos

| Área | Estado confirmado |
| --- | --- |
| Prévia entregue | Encontrados o ZIP e o APK debug **0.3.0** em Downloads. Os controles novos pertencem ao workspace da **0.3.1**. |
| Android no NexusBridge | A sobreposição de [android/branding](../../android/branding) oferece **Mostrar a imagem inteira**, **Preencher a tela (corta as bordas)** e **Esticar sem cortar**. O padrão preserva a imagem inteira. A preferência é relida na criação e na retomada de `StreamActivity`. Os retângulos calculados também são usados pelo cursor e pela entrada. |
| Android no clone ignorado | Há uma segunda implementação editada diretamente no clone `usethatscreen/`, com enum em `Settings.kt` e listener em `StreamActivity.kt`. O listener é registrado em `onResume` e removido em `onPause`, enquanto o valor inicial vem de `onCreate`. Alterações feitas enquanto a atividade está pausada podem exigir uma nova leitura da preferência. A atualização em tempo real relatada ainda carece de ensaio. |
| Windows no NexusBridge | O expander **Configurações de vídeo** oferece **Automático**, **H.264**, **HEVC** e **Ajustar monitor virtual ao Android**. A CLI recebe a preferência de codec e a solicitação de ajuste somente com VDD detectado e a capacidade `nexus-display-auto-mode=1`. O comportamento padrão preserva a resolução do Windows. [Código do processo](../../src/NexusBridge.Infrastructure/DisplaySession.cs) · [Patch da CLI](../../workers/usethatscreen/nexus-control.patch). |
| Origem de build | Os scripts versionáveis exportam o commit `efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b` com `git archive`. O Android recebe a sobreposição Nexus e o Windows recebe o patch da CLI. As edições soltas do clone ignorado ficam fora desses dois builds. [Build Android](../../android/Build-AndroidClient.ps1) · [Build da CLI](../../workers/usethatscreen/Build-DisplayCli.ps1). |

## Evidência da auditoria anterior às correções

| Ensaio | Resultado |
| --- | --- |
| Prévia 0.3.0 em Downloads | SHA-256 do ZIP e do APK coincidiram com os arquivos de verificação ao lado. O executável e o manifesto do APK confirmaram a versão 0.3.0. |
| Windows 0.3.1 | Build Release e publish autocontido x64 aprovados em cópia temporária com .NET SDK 10.0.405. **56 testes .NET** aprovados, zero falhas e zero ignorados. |
| CLI Rust do Nexus | `git apply --check` e `cargo check --locked --offline --bin usethatscreen-win` passaram em uma exportação limpa do commit fixado com o patch do Nexus. A capacidade do modo automático está nessa exportação. |
| Tentativa de desanexação no clone ignorado | Em cópia temporária, o `cargo check` que recompilou a variante falhou com `E0063` em `windows/src/win/platform.rs:53`. A extração isolada da estrutura e do inicializador reproduziu o mesmo erro com `rustc`. |
| Android 0.3.1, script do repositório | Falha reproduzida em `Edit-Text` por LF/CRLF no trecho de `VideoLayout.kt`, com a toolchain portátil disponível. |
| Android 0.3.1, diagnóstico em cópia temporária | Converti somente o script de build da cópia para CRLF. Gradle concluiu `:app:assembleDebug` e `:app:testDebugUnitTest`. **52 testes** passaram em 8 suítes, incluindo 3 de enquadramento. O APK de diagnóstico teve pacote `com.nexusbridge.display`, `versionCode=2`, versão 0.3.1 e assinatura debug v2 verificada. O script do repositório continua com o bloqueio e o APK da prévia em Downloads continua na 0.3.0. |

## Bloqueios identificados na auditoria anterior

1. **Build Android 0.3.1.** O Temurin `17.0.21.1`, o SDK API 36 e as Build Tools `35.0.0` estão disponíveis em toolchain portátil. O script do workspace abortou antes do Gradle em `Edit-Text` para `VideoLayout.kt`. O trecho multilinha procurado pelo script está em LF e o arquivo exportado tem CRLF. A substituição da linha isolada funciona como comparação textual. A busca pelo bloco completo falha.
2. **Tentativa de desanexar o VDD.** Os diffs que introduzem `disable_display` e `WinPlatform.virtual_display_gdi` estão no clone ignorado. A compilação de verificação falha porque o inicializador explícito `Ok(WinPlatform { ... })` omite o novo campo. A tentativa chama `ChangeDisplaySettingsExW` com `lpDevMode = NULL` e `CDS_DISABLE_UNSAFE_MODES`. Segundo a Microsoft, o ponteiro nulo seleciona o modo registrado e a flag restringe mudanças de modos gráficos inseguros. A desanexação exige uma operação de topologia distinta. A retomada também carece de um caminho de reanexação, pois a descoberta atual enumera somente saídas ligadas ao desktop. [Documentação Win32](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-changedisplaysettingsexw).
3. **Separação de ciclo de vida.** Finalizar o processo Display e liberar o forward ADB é diferente de remover uma saída da topologia do Windows. A CLI atual pode restaurar o modo que ela alterou. O suporte a uma saída virtual exclusiva da sessão, com reanexação e recuperação, continua pendente.

## Critérios de aceite

- Fazer o script oficial Android funcionar com fontes CRLF e LF a partir do pin. Gerar um APK 0.3.1, verificar a assinatura e validar os três ajustes no aparelho, incluindo toque e cursor com corte e retorno das configurações.
- Medir separadamente a resolução solicitada pelo cliente, o modo ativo do VDD e a dimensão codificada. Exercitar as opções de codec e ajuste temporário da resolução. Usar a CLI gerada do patch junto do aplicativo Windows atualizado.
- Projetar a exclusão da área virtual somente para um monitor que a aplicação tenha criado ou assumido explicitamente. Usar uma operação de topologia suportada, guardar a identidade e o estado anterior, prever reanexação antes de escolher a saída e recuperar de falhas no processo. Preservar monitores físicos e virtuais de terceiros.
- Validar **Parar tela**, **Desconectar**, perda de USB, saída inesperada e conexão seguinte. Em cada caso, conferir topologia, limite do cursor, mídia restante e concessões ADB. O aceite precisa de observação no Windows e no Android.
