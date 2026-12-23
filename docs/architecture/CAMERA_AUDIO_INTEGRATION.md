# Câmera e microfone no Nexus Bridge

## Pipeline auditado

A referência é Qwinty/plugcam no commit `7443fd4cdd13c04221c9e6563748df08b02dddee`. O servidor é o binário scrcpy 4.1 que acompanha esse commit. O build local verifica seu SHA-256 antes de copiá-lo, e o Nexus repete a verificação ao abrir a sessão. A árvore upstream permanece externa ao Git do Nexus. [Código auditado](https://github.com/Qwinty/plugcam/tree/7443fd4cdd13c04221c9e6563748df08b02dddee).

| Área | Referência e integração |
| --- | --- |
| Captura Android | O scrcpy usa câmera via Camera2/MediaCodec e áudio via AudioRecord. `CameraParams::server_args` e `MicSource::server_value` definem os parâmetros de referência. O broker monta opções fixas para lente frontal/traseira, H.264 com limite de 1280 pixels e 30 fps, e áudio raw. |
| Conexão | `connect_forward` e `read_handshake` de `scrcpy/server.rs` orientam a negociação. A adaptação abre somente sockets locais, na ordem vídeo e áudio, e usa o byte inicial para confirmar o servidor. |
| Transporte de mídia | `read_device_name`, `read_codec_id`, `read_audio_header` e `read_packet_into` vêm de `scrcpy/protocol.rs`. O worker mantém os buffers e as duas rotas em Rust. |
| Vídeo | `VideoDecoder::new/decode` de `decode.rs` usa Media Foundation como **decoder**, inclusive em Windows 10. `FrameConverter::new/convert` produz BGR24 para o publicador Softcam. |
| Publicador | A ABI DirectShow de `vcam.rs` inspira o adaptador leve. A DLL reutiliza Softcam com identidade e memória compartilhada Nexus. A escrita no publicador usa um prazo de 100 ms para adquirir o mutex e devolve sucesso somente quando um quadro é copiado. A política de aperto, descarte e encerramento fica no worker. |
| Áudio | `AudioBus::push_stereo_s16`, `pull_mono_f32`, `set_gain` e `MeterSlot` reaproveitam o processamento em `audio.rs`. `VirtualMic::open` e `RenderStream` de `vmic.rs` enumeram e escrevem no endpoint WASAPI selecionado. O Nexus confirma mídia após a liberação de um buffer com amostras do telefone. |
| Exclusões da aplicação original | O worker fica separado de Tauri, Svelte, bandeja, atualizador, preview, Wi-Fi, registro automático, instalador de cabo, câmera MF e backends Linux. |

## Ciclo de vida

O WPF precisa de seleção USB e ação explícita por sensor. Para ativação, o Nexus verifica o endpoint e a API do Android antes de alterar o perfil existente. A API mínima é 31 para câmera e 30 para microfone. O teste de capacidade inclui a identidade do transporte e o modo USB autorizado. Lentes e modos disponíveis dependem do firmware e da Camera2; uma preferência declarada pelo fabricante pode falhar. Android 11 também pode exigir o aparelho desbloqueado no início do áudio. Os indicadores e bloqueios de câmera e microfone do Android continuam aplicáveis. [Câmera scrcpy 4.1](https://github.com/Genymobile/scrcpy/blob/v4.1/doc/camera.md), [áudio scrcpy 4.1](https://github.com/Genymobile/scrcpy/blob/v4.1/doc/audio.md).

Uma sessão scrcpy pode fornecer apenas vídeo, apenas PCM ou os dois. O worker usa um encaminhamento para um socket abstrato Android dedicado, com uma conexão por fluxo. O Nexus envia perfil, porta e ganho. Eventos de conexão, captura, abertura de endpoint, publicação e falha voltam por stdout. Vídeo e PCM não passam por WPF ou arquivos.

O scrcpy 4.1 fixa os sensores nas opções de inicialização. Alterar o perfil recria o servidor e o worker, com uma interrupção breve também para o sensor mantido. A troca impede que o sensor desativado continue aberto. Em caso de falha isolada de endpoint, a rota afetada descarrega seus recursos e drena o fluxo em memória para que o outro sensor continue na mesma sessão. O dashboard indica que o Android ainda captura esse sensor até o usuário desativá-lo. Se o próprio servidor Android encerrar devido a uma falha compartilhada, ambos os fluxos dessa sessão terminam. O Display possui supervisor e encaminhamento independentes.

**Streaming** significa publicação no filtro DirectShow ou escrita real de PCM no endpoint WASAPI. O indicador de consumidor DirectShow usa o sinal da ABI Softcam. O WASAPI confirma a entrega a CABLE Input; a seleção de CABLE Output e a recepção por cada aplicativo são verificadas no consumidor. Falha de um motor deixa a conexão global parcial. Desconexão USB revoga a sessão e o consentimento de mídia. A reconexão deixa ambos desativados.

## Auditoria ADB

| Upstream Plugcam | Nexus |
| --- | --- |
| Resolução de binário por `PLUGCAM_ADB`, recurso e PATH, prova com `adb version`, descoberta via `start-server` e `devices -l` | Usa o servidor e a lista de dispositivos do broker Nexus. O worker não recebe um binário ADB. |
| `adb connect`, `disconnect`, `pair` e `mdns services` | Fora desta fase USB. |
| `adb tcpip 5555`, `shell ip -f inet addr show wlan0`, alternativa `shell ip route`, identidade por `shell getprop ro.serialno` | Nenhuma troca de modo. A identidade vem do transporte USB validado. A única consulta shell de inventário é `getprop ro.build.version.sdk`. |
| `shell echo ok` para sondar a rota Wi-Fi e sondas `getprop` de fabricante, modelo, nome comercial e versão Android para diagnóstico | A captura USB consulta só o nível da API. O worker não recebe esses dados do telefone em argumentos e descarta o nome transportado no handshake de mídia. |
| `push` dos caminhos fixos `/data/local/tmp/plugcam-server.jar` e `plugcam-list.jar` | O broker usa sync SEND v1 com caminho exclusivo `/data/local/tmp/nexus-scrcpy-<sessão>.jar`. O jar de listagem não é usado. |
| `reverse localabstract:scrcpy_<scid> tcp:<porta>` e `reverse --remove`; fallback `forward tcp:<porta> localabstract:scrcpy_<scid>` e `forward --remove tcp:<porta>` | Forward exclusivo `norebind:tcp:0`, com validação de loopback, PID do ADB, servidor, serial, ID do transporte e destino. |
| `shell CLASSPATH=… app_process / com.genymobile.scrcpy.Server 4.1 …`, incluindo `list_cameras=true` e `list_camera_sizes=true` em modo listagem | Socket shell v2 raw limitado à versão 4.1 e aos perfis de captura, vinculados ao ID de transporte. O Nexus fecha os sockets e, se necessário, o canal shell do processo próprio. |
| `shell pkill -f 'com[.]genymobile[.]scrcpy[.]Server'` antes da captura e encerramento do processo ADB filho | Fora do broker. O adbd sinaliza o processo do canal shell v2 que foi fechado. O único `rm -f` gerado aponta para o jar temporário desta concessão. O scrcpy recebe `cleanup=false` e `control=false`, sem configuração global de limpeza ou controle de entrada. |
| Inicialização implícita do servidor que pode ocorrer em clientes adb e troca de servidor por revisão | Conexão direta ao socket ADB da Fase 2. O contrato não expõe reinício, remoção global de encaminhamento, shell genérico ou captura de outro serial. |

O fechamento normal tenta liberar primeiro o worker. Em seguida encerra o canal shell v2 próprio, reconcilia o mapa do ADB, remove a regra que ainda coincide e apaga o jar quando o transporte original está confirmado. Quando o telefone desaparece, o Nexus registra se sobrou um artefato remoto. Uma reconexão com outro ID não autoriza operação pendente no transporte anterior. O broker informa esse limite. O ADB não tem remoção condicional por proprietário; é possível uma corrida se outro cliente reatribuir a porta durante a limpeza. [Protocolo ADB](https://android.googlesource.com/platform/packages/modules/adb/+/refs/heads/main/docs/dev/services.md), [ciclo de vida do shell v2](https://android.googlesource.com/platform/packages/modules/adb/+/refs/heads/main/daemon/shell_service.cpp).

## Licenciamento

O build extrai os módulos de Plugcam sob Apache-2.0, mantém o aviso de alterações e os avisos upstream, conserva a licença scrcpy intacta e carrega a licença MIT de Softcam. Os cabeçalhos das DirectShow BaseClasses preservam os avisos da Microsoft na cópia de build. As licenças das dependências Cargo são inventariadas no diretório de saída. O SDK/Platform-Tools ADB permanece a dependência externa da Fase 2. O cabo virtual continua externo. Antes de redistribuir os binários, revise os termos da cadeia nativa e os avisos no pacote. [Avisos do Plugcam](https://github.com/Qwinty/plugcam/blob/7443fd4cdd13c04221c9e6563748df08b02dddee/THIRD_PARTY_NOTICES.md).
