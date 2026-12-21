# Proposta de integração

**Status** — proposta da Fase 0.

## Decisão proposta

Usar um coordenador Windows em C#/.NET 10 na sessão interativa do usuário, com dois processos Rust supervisionados. O primeiro leva vídeo e áudio do PC ao Android a partir de usethatscreen. O segundo leva câmera e microfone do Android ao Windows a partir de Plugcam. Um único coordenador ADB arbitra o transporte USB e o ADB por Wi-Fi. A instalação e a manutenção dos dispositivos virtuais ficam em operações elevadas separadas do streaming.

```mermaid
flowchart LR
    NB["Coordenador .NET 10"] -->|Named Pipe| Tela["Motor de tela Rust"]
    NB -->|Named Pipe| Cam["Motor de câmera e microfone Rust"]
    NB -->|Autoriza e gerencia túneis| ADB["Servidor ADB local"]
    VDD["Display VDD e saída WASAPI"] --> Tela
    Tela -->|Vídeo e áudio por USB ou LAN| App["Cliente Android Kotlin"]
    App -->|Entrada remota| Tela
    Scrcpy["scrcpy-server no Android"] -->|Câmera e PCM por ADB| Cam
    Cam -->|Vídeo e PCM| Endpoints["Câmera virtual e VB-CABLE"]
```

| Componente | Decisão | Trabalho necessário |
| --- | --- | --- |
| Captura e envio de tela, entrada e áudio PC → Android | Reaproveitar usethatscreen (MIT) | Manter a biblioteca Rust, o pipeline DXGI/D3D11/Media Foundation, o cliente Kotlin com MediaCodec/AudioTrack e o protocolo existente. Usar a CLI para o primeiro ensaio, depois adaptar o caminho de controle para iniciar, parar, observar e selecionar explicitamente um display. |
| Câmera e microfone Android → PC | Adaptar Plugcam (Apache-2.0) | Separar `pipeline`, `scrcpy`, decoder, PCM e backends de `AppHandle`, bandeja, atualizador e WebView. Preservar o contrato com scrcpy-server 4.1 e testar com vídeo e microfone individuais e juntos. |
| Câmera Windows 10 | Adaptar Softcam (MIT) | Manter a ponte C++ DirectShow com DLLs x64/x86, identidade COM, nome e objetos compartilhados próprios do Nexus, além de um instalador reversível. |
| Câmera Windows 11 | Avaliar o backend Media Foundation do Plugcam | Tratar como capacidade adicional, com detecção em runtime, COM x64 e validação nos consumidores. |
| Monitor virtual | Integrar um VDD assinado e versionado | Começar com o pacote oficial compatível com 19045, em laboratório. Criar uma camada própria para inventário, seleção por identidade PnP, estado anterior e rollback. Validar a interface de controle da versão escolhida antes de depender de pipe ou XML. |
| Microfone virtual | Integrar VB-CABLE como pré-requisito opcional | O processo Rust escreve no endpoint de reprodução `CABLE Input`, aplicativos selecionam `CABLE Output` como entrada. Usar endpoints por ID, tratar remoção e evitar seleção automática como dispositivo padrão. |
| Saída de áudio PC → Android | Reaproveitar usethatscreen e implementar o adaptador de endpoint | O caminho existente captura o mix do endpoint de reprodução via WASAPI e toca no Android. Para oferecer o Android como saída **selecionável** no Windows, o Nexus precisa de um endpoint dedicado, com captura desse endpoint pelo motor de áudio. Validar separadamente o driver, a seleção por aplicativo e o licenciamento. |
| Controle, ADB, instalação e observabilidade | Implementar componentes próprios | Criar coordenador .NET, contrato de processos, registro de túneis, eventos, diagnóstico de capacidades, política de consentimento e gerenciamento de dispositivos virtuais. |
| DDisplay | Usar como referência técnica | Usar a separação Core/Transport/VddControl e os experimentos GDI como referência. Para eventual reaproveitamento de código ou binários, resolver a licença e reavaliar as lacunas de transporte, VDD e dependências. |

## Contrato entre processos

- Nomear um Named Pipe por sessão de logon, com ACL para o SID do usuário, conexões locais e handshake de versão. Usar mensagens de controle limitadas e versionadas, com IDs de sessão e requisição. O coordenador mantém o estado desejado e os motores informam capacidades, transições e falhas.
- Manter frames e PCM nos processos nativos e nos seus transportes. O pipe leva comandos, saúde e métricas. Eventos incluem início, pronto, degradação, reconexão, parada e erro estável. Logs JSON por linha usam IDs correlacionáveis, rotação e redação de pares, números de série e caminhos pessoais.
- Usar a confirmação interativa no primeiro pareamento do usethatscreen e persistir a identidade validada por usuário. Para o worker, expor solicitação e resposta do pareamento como eventos de controle. Reservar confirmação automática para testes isolados.
- Iniciar e parar cada motor independentemente, com parada cooperativa e prazo. Supervisionar filhos com Job Object ou mecanismo equivalente, reconciliar túneis e liberar endpoints após encerramento anormal. A saída de um motor preserva os recursos do outro.
- Executar captura de desktop, COM e endpoints na sessão do usuário. O auxiliar elevado recebe somente operações de instalação, atualização e remoção com parâmetros específicos. Ele valida a identidade do dispositivo e do pacote e retém o estado necessário para restaurar o sistema.
- Manter um único aplicativo Android para a experiência de tela e áudio. Na primeira prova, câmera e microfone continuam no servidor scrcpy iniciado via ADB. A interface Nexus informa que o telefone precisa autorizar a depuração e indica quando os sensores estão ativos. Para uma edição futura sem ADB, seria necessário projetar captura nativa no APK, permissões explícitas e transporte próprio.

## Propriedade do ADB

Escolher uma versão testada de Platform-Tools e passar o mesmo caminho aos motores. usethatscreen já aceita `USETHATSCREEN_ADB`, Plugcam aceita `PLUGCAM_ADB` e DDisplay aceita caminho no construtor do transporte, porém a GUI instancia o padrão. A orientação para o primeiro ensaio é usar `forward` centralizado e conectar usethatscreen ao loopback pela CLI. Após adaptação, Plugcam também pede ao coordenador o serial e os túneis. Manter descoberta LAN do monitor independente do ADB Wi-Fi.

O coordenador identifica o servidor em `localhost:5037`, a versão e o transporte escolhido. Se houver servidor externo, usa-o apenas quando compatível e evita encerrá-lo. Cada sessão reserva porta e mapeamento com escopo de serial e proprietário, usa `--no-rebind` quando aplicável e limpa apenas o que criou. Serial USB e endereço mDNS/IP são identificadores de transporte distintos. Reconciliar a identidade física com vínculo explícito, especialmente após conectar o mesmo telefone por USB e Wi-Fi. Outro servidor em porta alternativa ainda teria de disputar a interface USB e requer validação específica. Desabilitar no fluxo unificado a troca automática para ADB TCP legado em 5555, que reinicia o adbd do telefone e pode derrubar os dois motores. [Manual ADB](https://android.googlesource.com/platform/packages/modules/adb/+/HEAD/docs/user/adb.1.md).

Separar a limpeza de scrcpy por sessão. Plugcam já usa um `scid` por conexão, mas também publica em caminho remoto fixo e mata processos scrcpy remanescentes de forma ampla. Reservar caminhos por sessão e delimitar o encerramento ao processo iniciado pelo Nexus. O mesmo telefone pode sustentar serviços diferentes no ADB, mas o MediaCodec, as câmeras e o áudio têm limites por aparelho. A convivência precisa ser medida com o cliente de tela em primeiro plano e a câmera/microfone ativos.

## Alternativas consideradas

- **Execução dos aplicativos sem adaptação.** Serve para explorar a CLI de tela. Plugcam expõe controle interno via Tauri e DDisplay via WPF e interfaces internas. Empacotar as três UIs criaria três ciclos de vida e manteria a disputa por ADB e pelas configurações do monitor.
- **Motor único reescrito em .NET.** Simplificaria a publicação a longo prazo, mas exigiria portar o caminho de mídia que já existe em Rust e validar novos bindings COM, codecs e sincronização. A separação por processo permite medir interoperabilidade sem antecipar esse custo.
- **DDisplay como base .NET.** Os contratos internos são úteis como referência. A licença, o estado do caminho LAN e a implementação real de captura tornam essa base menos adequada para o primeiro protótipo.

O custo da proposta é operar dois binários Rust, um coordenador e artefatos de dispositivo com versões próprias. O benefício é isolar travamentos e atualizações e manter o processamento nativo nos componentes que já o implementam. A próxima fase deve fixar as versões e validar primeiro a sessão interativa, o limite de recursos do telefone e a coexistência ADB. Os critérios estão em [Riscos e bloqueios](RISKS_AND_BLOCKERS.md).
