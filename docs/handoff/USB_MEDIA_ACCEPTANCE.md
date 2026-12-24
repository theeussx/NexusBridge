# Aceite de USB e mídia

Execução em 22 de dezembro de 2026, America/Fortaleza. Host Windows 10 Pro 22H2 x64 `19045.6466`, alvo de compatibilidade interna do Nexus. O Android e sua API ficam sem identificação até a seleção de um aparelho físico.

## Base e artefatos

- Branch local `feat/phase-3-camera-audio` em `985ecddfee84ba7c3b7c7148c1a5e9c5b8d01d6f`, com a implementação da Fase 3 na árvore de trabalho. Na abertura havia 12 arquivos modificados, 39 não rastreados e índice vazio. A única branch publicada consultada era `main` em `d490d9160cd11723831c1d32d85a361bf15938b2`.
- Build gerenciado em cópia temporária de 44 arquivos da solução, com as alterações locais aplicadas. SHA-256 do manifesto dessa cópia `500BB9C104B5448B1BCE2B1B801AF9C0186061F4355C7709B74B19D70F380C7C`. SDK .NET `10.0.405`, runtime `10.0.16`. A execução xUnit usou coleções sequenciais por configuração temporária no diretório de saída.
- Use That Screen 0.2.10 em `efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b`. Plugcam em `7443fd4cdd13c04221c9e6563748df08b02dddee`. DDisplay em `a1f04ffafd62c23df2e53504f3d1266209c7653a` como referência. ADB 1.0.41, Platform-Tools `37.0.3-16887417`.

Os artefatos abaixo, preservados dos builds anteriores, foram usados no inventário inicial e no primeiro ensaio de loopback desta execução.

| Artefato | SHA-256 |
| --- | --- |
| `usethatscreen-win.exe` | `3C398468FBDAFD7CE208182F30998DD3C51B852F2606E873E705C37902347182` |
| `nexus-capture.exe` | `7639DA1B94F72CE5B0736E7E56AE0F4B93D0C46195C67A05FBD2FC6B34203B53` |
| `NexusCamera.dll` x64 | `6608CC9D7147D2E338136DEF75B7F00C3ACBC2F78A35FFB6BC31B29C62BB83` |
| `scrcpy-server` 4.1 | `DEACB991ED2509715160FFDC7907E47B4160EB30D1566217E9047FD5B8850CAE` |
| Gravação scrcpy upstream de câmera frontal | `6F887B9144328C77FDAE80FCC632D29CF6099CCDB246F93504E0CC0A799431D7` |

O ensaio de dashboard usou o publish desta execução. O executável `NexusBridge.Desktop.exe` tem SHA-256 `FEDF9F9D99C5179FDD17B0806B951B2B81700E539D84D6A3A2AD7B6E05661F20` e a assembly `NexusBridge.Desktop.dll` tem `8B9493AB5AE76A6AB3D4560AA5F793FDD4B79A94D07B52AEEE5EED2AAD128ED6`. O SHA-256 de `adb.exe` é `BAE5CE98846B19CAA74A34900850CAA8B21D01976932B2AD83BAEB5DE5651AEE`.

## Verificações executadas

| Tipo | Ensaio | Resultado observado |
| --- | --- | --- |
| Build | `dotnet build NexusBridge.slnx -c Release` | Aprovado, zero avisos e zero erros. A primeira tentativa parou por ausência de `Microsoft.DotNet.NativeWrapper.dll` no SDK portátil. A repetição usou uma nova extração do ZIP cujo SHA-512 coincidiu com o metadado local da Microsoft. |
| Testes automatizados | `dotnet test NexusBridge.slnx -c Release --no-build --no-restore` | 53 aprovados, zero falhas e zero ignorados. Inclui subprocessos de teste, ADB simulado e brokers em memória. |
| Publish | `dotnet publish src/NexusBridge.Desktop -c Release -r win-x64 --self-contained true` | Aprovado. O executável publicado foi usado no ensaio do dashboard. |
| Dashboard e ADB real | UI Automation, botão **Detectar USB** | O ADB verificado respondeu no protocolo `0029`. O painel retornou **Nenhum dispositivo USB identificado pelo ADB** após cerca de 3,6 s observados. Conectar, iniciar tela, câmera e microfone permaneceram desabilitados. O dashboard fechou com código 0 e liberou seu listener da porta 5037. |
| Inventário Windows | `nexus-monitors`, `probe`, consulta COM e PnP | Duas saídas enumeradas com `virtual=false`. A listagem de drivers não encontrou `MttVDD.inf`. Filtro Nexus com `Registered=False` e `UserOverride=False`. Worker com `microphone=false` e nenhum `CABLE Input` ou `CABLE Output` presente no inventário PnP. |
| Loopback Windows, captura | `Test-CaptureLoopback.ps1` com worker, publicador x64 e gravação upstream | O worker decodificou H.264 e publicou `640 × 480` com `consumer=false` e `fps=null`. A ausência de `CABLE Input` gerou `endpoint-failed` apenas para áudio. O worker encerrou cooperativamente com código 0. |
| Loopback Windows, Display | CLI adaptada em `connect`, com listener de teste que aceita o socket e não responde ao handshake | A CLI conectou ao socket e obedeceu a `stop` via stdin em cerca de 0,3 s. Encerrou durante o handshake com código 2, como observado na Fase 2, sem emitir `CONFIG stream=`. |
| Preparação Android | Inventário do checkout e da toolchain | Gradle Wrapper 9.3.1 presente. Encontrado Temurin 21.0.13.1. JDK 17, SDK API 36 e Build Tools requeridas não foram encontrados nas localizações verificadas. O APK não foi gerado. Seguir a [configuração do cliente Android](../ANDROID_CLIENT_SETUP.md) quando a toolchain estiver disponível. |

## Matriz de aceite físico

| Critério | Pré-requisito | Resultado e evidência |
| --- | --- | --- |
| Detectar Android por USB | Telefone e cabo de dados | Pendente em aparelho. O ADB real respondeu **Nenhum dispositivo USB identificado pelo ADB** no dashboard. |
| Autorizar e selecionar USB | Consentimento no Android e seleção no Nexus | Pendente em aparelho. `AdbTests` exercitou autorização, seleção e recusa de identidade ambígua. |
| Imagem espelhada no Android | USB autorizado, cliente upstream aberto e pareamento confirmado | Pendente. A CLI reconheceu duas saídas sem VDD no probe e conectou a um socket de loopback. `DisplayTests` exercitou handshake e configuração simulados. |
| Áudio do PC no Android | Espelhamento e opção de áudio, com fonte audível | Pendente. Os argumentos de ativação foram verificados em `DisplayTests`. Falta ouvir o áudio com a opção ligada e conferir a parada ao desativar. |
| Toque no cliente | Espelhamento e suporte a toque no Android | Pendente. Faltam toques e movimentos observados no PC e a identificação das limitações do aparelho. |
| Enumerar Nexus Bridge Camera | Registro COM autorizado do filtro x64 e consumidor compatível | Pendente. Inventário confirmou ausência do registro Nexus. |
| Receber quadros vivos da câmera | Android API 31+, filtro registrado e consumidor x64 | Pendente para as lentes frontal e traseira. A publicação de `640 × 480` em loopback usou uma gravação, com o campo `consumer=false`. |
| Enumerar o microfone virtual | Par VB-CABLE ativo no Windows | Pendente. Nenhum dos dois endpoints apareceu no inventário PnP. |
| Receber PCM em CABLE Output | Android API 30+, par VB-CABLE ativo e consumidor de áudio | Pendente. O loopback exercitou a falha de endpoint e a continuidade da câmera. Faltam amostras recebidas do Android, níveis e ganho. |
| Display, câmera e microfone simultâneos | Três rotas aprovadas isoladamente no mesmo aparelho | Pendente nas duas ordens de ativação. `CaptureSessionTests` exercitou um perfil conjunto simulado iniciado pela câmera. |
| Parar um sensor e preservar a tela e a rota remanescente | Sessão conjunta ativa | Pendente em aparelho. A desativação da câmera preservou Display e microfone em teste. Os testes também verificaram falhas de endpoint em cada sensor. Falta medir a pausa da rota remanescente. |
| Desconectar USB e limpar recursos próprios | Sessão física com mídia e um mapeamento externo de controle | Pendente sob mídia real. `ForwardTests` e `ScrcpyBrokerTests` passaram nas verificações de propriedade e preservação de mapeamentos alheios. |
| Reconectar o mesmo Android com sensores desligados | Desconectar e reconectar o cabo durante a sessão | Pendente em aparelho. `DisplayTests` e `CaptureSessionTests` verificaram revogação e ausência de reativação após troca da identidade simulada. |
| Reconhecer VDD e estender a área de trabalho | VDD provisionado com autorização e cliente Android ativo | Pendente em etapa própria. O probe indicou `virtual=false` nas duas saídas. Falta comprovar topologia Estender e imagem no aparelho. |
| Instalar e reverter filtro DirectShow | Autorização explícita, pacote x64 e consumidores fechados para remoção | Pendente. Foi consultado o registro. A validação inclui rollback da versão testada e enumeração das câmeras de terceiros. |
| Instalar e reverter VB-CABLE | Autorização explícita e driver aprovado | Pendente. Foi consultada a presença dos endpoints. A validação inclui restauração dos padrões de áudio e conferência dos endpoints de terceiros. |
| Instalar e reverter VDD | Autorização explícita, versão e assinatura verificadas | Pendente. Foi consultado o inventário. A validação inclui restauração da topologia anterior. |

## Consumidores e medições

OBS, Discord e navegadores ainda precisam de ensaios de enumeração e abertura da câmera e de seleção e recepção em CABLE Output. Registre, por aplicativo, a versão, a arquitetura e as permissões. O artefato de câmera deste ensaio é DirectShow x64. A compatibilidade de outros caminhos de captura e bitness permanece sem medida.

A resolução observada foi `640 × 480` no loopback. FPS, latência fim a fim e tempo de reconfiguração dos sensores aguardam uma sessão física com mídia.

## Mapa ADB antes e depois

| Origem | Antes | Durante | Depois |
| --- | --- | --- | --- |
| ADB real do dashboard | Porta 5037 livre antes de abrir o dashboard | Após **Detectar USB**, listener de loopback pertencente ao processo filho verificado. Duas leituras consecutivas de `host:list-forward` retornaram mapa vazio. | Porta 5037 livre após o encerramento. Ensaio sem sessões de mídia. |
| Simulação `ForwardTests` | Forward externo de controle `tcp:49000 → tcp:5555` | Forward local concedido ao Display para `tcp:47820`. Pedido de liberação de outra sessão não alterou a concessão. | O broker removeu a porta concedida e a asserção confirmou a presença da entrada externa. |
| Simulação `ScrcpyBrokerTests` | Forward Display `tcp:45199 → tcp:47820` | Forward scrcpy `tcp:45200 → localabstract:scrcpy_[id]` e JAR de sessão. | Restou o forward Display. O processo e o JAR próprios foram encerrados e removidos, respectivamente. Outro caso preservou um forward que substituiu a regra original. |

A comparação com mapeamento externo em uso e com desconexão de USB durante mídia permanece pendente no ADB real.

## Logs redigidos

UI Automation e confirmação do servidor ADB pelo dashboard.

```text
5037 antes = livre
Detectar USB = Nenhum dispositivo USB identificado pelo ADB.
Controles de conexão e mídia = desabilitados antes e depois
server_verified = loopback, Platform-Tools 37.0.3-16887417, PID [redigido]
host:version = 0029
host:list-forward = 0 entradas em duas leituras
Dashboard exit = 0
5037 depois = livre
```

Excerto do worker no ensaio de loopback, em ordem de publicação.

```jsonl
{"protocol":1,"state":"ready"}
{"engine":"camera","event":"capturing"}
{"engine":"audio","event":"capturing"}
{"detail":"CABLE Input indisponível. Confira o par VB-CABLE.","engine":"audio","event":"endpoint-failed"}
{"engine":"camera","event":"endpoint"}
{"consumer":false,"engine":"camera","event":"published","fps":null,"height":480,"width":640}
```

## Aceite restante

A ordem física permanece USB, Display espelhado, câmera e microfone isolados, simultaneidade e recuperação. O VDD e o rollback de cada endpoint têm ensaios próprios. As autorizações para registro COM e instalação ou remoção de drivers devem anteceder as respectivas mudanças. [Roadmap](ROADMAP.md) · [Instalação e rollback](../architecture/DEVICE_SETUP_AND_ROLLBACK.md)

## Atualização do laboratório em 22 de dezembro de 2026

O APK debug da revisão `efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b` foi obtido do job Android da execução GitHub Actions `49929052349`. O job concluiu `testDebugUnitTest assembleDebug` e publicou `usethatscreen-android-debug`, artefato `17060245267`. O ZIP baixado coincidiu com o SHA-256 publicado. A release pública `v0.2.10` aponta para `490878fc04448bae542d62262b9e549ca7437b5e`. [Execução do CI fixado](https://github.com/efekurucay/usethatscreen/actions/runs/49929052349) · [Release pública](https://github.com/efekurucay/usethatscreen/releases/tag/v0.2.10)

| Verificação | Resultado |
| --- | --- |
| ZIP do artefato de CI | SHA-256 `2EEF467B9965B5EC6EBF0B05880B4CBEF5E9AC5A97B96B256BD98BBD46A5FC65`. |
| APK extraído | `UseThatScreen-efb0a9d-debug.apk`, 6.971.217 bytes. SHA-256 `AB818326BEB5A368467EF70889059840A2CE989E682DEA44234CDEE7CE11F07E`. Cópia fora do Git em `%TEMP%/nexusbridge-android-pinned-53ab89ccacc04a3d8c32ed6048ab6549/`. |
| Manifesto do APK | `com.usethatscreen.client`, versão `0.2.10`, `minSdk=25`, `targetSdk=36`, `debuggable=true`. |
| Compilação Android | Build e testes unitários confirmados no CI do upstream. Build local continua pendente de JDK 17 e SDK API 36. |
| Nova descoberta pelo dashboard | Nenhum dispositivo USB identificado pelo ADB. O listener da porta 5037 pertencia ao filho do Nexus, respondeu `0029` e apresentou zero forwards em duas consultas. O dashboard saiu com código 0 e liberou a porta. |

O APK está disponível para o próximo ensaio. A instalação no telefone, a autorização USB e as verificações de mídia permanecem pendentes.

## Primeiro ensaio com Android físico em 23 de dezembro de 2026

O usuário confirmou que viu a tela do PC no telefone. A captura do dashboard e os logs registraram USB confirmado, encaminhamento ativo e `CONFIG stream=1 1728x1080@60` em espelhamento. Os 60 Hz correspondem ao valor negociado. FPS efetivos, latência, toque e reconexão ficaram sem medição.

| Critério | Evidência |
| --- | --- |
| Espelhamento por USB | Imagem recebida segundo o usuário. O motor registrou configuração de vídeo e `NOTICE 5`, que informa a ausência de monitor virtual e o uso da saída existente. |
| Área de trabalho estendida | Antes da instalação, `nexus-monitors` retornou uma saída ativa com `virtual=false`. O adaptador spacedesk estava presente. A enumeração PnP do Windows e a detecção DXGI da CLI não encontraram o MttVDD ativo. |
| Áudio do PC no Android | O Android enviou `CONFIG_REQ` com `flags=0x5`, sem o bit de áudio `0x2`. A opção **Play computer audio** do cliente vem desativada por padrão. O teste de reprodução depende de habilitar essa opção e iniciar nova sessão. |
| Câmera e microfone | O filtro DirectShow Nexus estava sem registro. O worker informou `microphone=false` para VB-CABLE. |

O desktop em Downloads corresponde aos fontes locais da auditoria. O APK em Downloads continua sendo o debug `0.2.10` do commit `efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b`. O upstream publicou `v0.2.11`, voltada a entrada por caneta no Android. O Nexus mantém a base fixada para este ensaio. [Notas da versão upstream](https://github.com/efekurucay/usethatscreen/releases/tag/v0.2.11)

### Provisionamento do Virtual Display Driver

O usuário autorizou a instalação do driver de tela. A distribuição oficial `26.12.3` passou na verificação de SHA-256 e assinatura. O adaptador foi instalado, mas o Windows registrou falha de inicialização de `mttvdd.dll` nos eventos UMDF `10111` e Windows Error Reporting `1001`. O Nexus continuou enumerando somente a saída física. [Release 26.12.3](https://github.com/VirtualDrivers/Virtual-Display-Driver/releases/tag/26.12.3)

A versão anterior, distribuída na release `25.7.23`, passou na validação do ZIP e do catálogo assinado. A troca atualizou somente o dispositivo com hardware ID `Root\MttVDD`, usando o DevCon assinado distribuído pelo próprio fornecedor. O Windows confirmou a versão ativa `11.30.4.434`, sem problema PnP. O desktop passou a ter uma área física de `1280 × 800` e uma área virtual de `1920 × 1080` à sua direita. A CLI do Nexus retornou `virtual=true` para a saída virtual. [Release 25.7.23](https://github.com/VirtualDrivers/Virtual-Display-Driver/releases/tag/25.7.23)

Em seguida, o Nexus detectou e conectou o Android USB, o cliente respondeu e o motor registrou `CONFIG stream=1 1920x1080@60, modo VirtualMonitor`. O dashboard mostrou **Monitor virtual**. A renderização do desktop estendido na tela do telefone ainda depende de confirmação visual. A solicitação manteve `flags=0x5` e o áudio seguiu fora do fluxo.

O usuário confirmou depois que a tela estava funcionando corretamente. O caso de exibição estendida fica aprovado para o aparelho e a configuração testados. FPS efetivos, latência, toque e reconexão continuam sem medição.

### Provisionamento e teste do microfone

O usuário autorizou a instalação do VB-CABLE básico. O pacote oficial Pack46 e o instalador x64 foram baixados separadamente. O instalador e o catálogo do driver passaram na validação Authenticode do Windows. O VB-CABLE 3.5.2.0 disponibilizou `CABLE Input` e `CABLE Output`. O worker retornou `microphone=true`. O instalador mudou a saída padrão para `CABLE Input`. A configuração foi restaurada pelo painel Som e os seis padrões de áudio foram comparados com o inventário anterior. [VB-Audio](https://vb-audio.com/Cable/)

Um ensaio de loopback publicou PCM silencioso por WASAPI em `CABLE Input`. Na sessão física, o usuário ativou o microfone pelo dashboard. O Nexus confirmou captura Android e abertura de `CABLE Input`. O medidor mostrou nível diferente de zero enquanto o processo de tela permaneceu ativo. A recepção em aplicativo de terceiros com `CABLE Output` e a enumeração após reinicialização ainda não foram exercitadas. O Windows mostrou uma instância de mídia VB-CABLE funcional e uma segunda instância com problema PnP 10 antes da reinicialização recomendada pelo fornecedor.

As observações posteriores sobre bordas em 1920 × 1080, modo local 2340 × 1080 e permanência da saída virtual depois da parada estão no [registro de enquadramento e desconexão](DISPLAY_OPTIONS_STATUS.md).
