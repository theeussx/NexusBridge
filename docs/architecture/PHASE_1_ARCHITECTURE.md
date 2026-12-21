# Fundação Windows do Nexus Bridge

## Responsabilidades

| Projeto | Responsabilidade |
| --- | --- |
| `NexusBridge.Abstractions` | Contratos de sessão, ADB, motores e diagnóstico. |
| `NexusBridge.Core` | Seleção do transporte USB, estados de conexão e coordenação independente dos motores. |
| `NexusBridge.Infrastructure` | Processo externo, canal de controle, protocolo ADB, verificação de propriedade da porta e log JSON por linha. |
| `NexusBridge.Desktop` | WPF, composição das dependências, projeção de estados e ações do usuário. |
| `NexusBridge.Tests` e `NexusBridge.TestWorker` | Testes xUnit, processos de teste e servidor de teste em loopback. O executável de teste fica fora da composição de produção. |

O desktop reúne dependências no início da sessão interativa do Windows. O dashboard dispara operações assíncronas e projeta os estados do Core. Os processos dos motores são independentes do processo WPF e um erro de saída afeta somente o estado do motor correspondente. O encerramento da janela limpa os processos supervisionados.

## Servidor ADB e seleção USB

O Nexus resolve um caminho absoluto a partir de `NEXUSBRIDGE_ADB`, de instalações do SDK ou do PATH, nessa ordem. Verifica de forma separada a linha exata da versão com `adb version`. A revisão padrão foi fixada a partir do Platform-Tools local da Fase 0. A porta e endereço do servidor do Nexus são `127.0.0.1:5037`.

Antes de iniciar o servidor, a infraestrutura consulta os listeners IPv4 e IPv6 com `GetExtendedTcpTable`. Reutiliza um servidor na porta padrão somente se os listeners são locais, pertencem a um único PID com o executável selecionado, incluem o loopback IPv4 e respondem ao protocolo esperado. Detecta um processo `adb` com listener em outra porta e recusa prosseguir. Em porta livre, inicia uma instância em primeiro plano com `adb -L tcp:5037 server nodaemon`, sem `-a`, e exige que os endereços de escuta sejam loopback. Confirma o PID e `host:version`. Um listener externo incompatível gera erro visível e fica sob controle de seu proprietário. [Manual ADB](https://android.googlesource.com/platform/packages/modules/adb/+/HEAD/docs/user/adb.1.md), [IP Helper](https://learn.microsoft.com/windows/win32/api/iphlpapi/nf-iphlpapi-getextendedtcptable).

Descoberta e monitoramento usam a primeira resposta de `host:track-devices-proto-binary` diretamente no socket do servidor verificado. O dashboard usa `connection_type=USB`, pois a listagem em texto pode omitir `usb:` dependendo do backend. A decodificação usa Google.Protobuf 3.37.0, com licença fornecida no output. Serial ausente ou ambíguo, depuração ainda não autorizada e transporte offline ficam visíveis e bloqueiam a seleção. A seleção exige confirmação atual, e o monitor compara serial e `transport_id` para detectar desconexão e substituição. A perda do telefone encerra a sessão dos motores. Um servidor que muda ou deixa de responder faz a sessão informar erro e pede nova descoberta explícita. [Serviços ADB](https://android.googlesource.com/platform/packages/modules/adb/+/HEAD/docs/dev/services.md), [esquema oficial](https://android.googlesource.com/platform/packages/modules/adb/+/HEAD/proto/adb_host.proto), [licença Google.Protobuf](../licenses/Google.Protobuf-LICENSE.txt).

O Nexus desativa o mDNS no processo ADB que inicia (`ADB_MDNS=0`) para a descoberta somente por USB desta fase. Um servidor existente é reaproveitado com seu ambiente original. O botão Desconectar libera a seleção e encerra os motores. A janela, ao fechar, encerra o servidor em primeiro plano se foi criado pelo Nexus. O Nexus não registra nem termina um servidor reaproveitado. Ferramentas externas continuam capazes de mudar o estado do ADB, detectado na próxima consulta. [Comportamento do ADB com ADB_MDNS](https://android.googlesource.com/platform/packages/modules/adb/+/3a96b01be1db82149b6db7824b98ebf46ad6da3b%5E1..3a96b01be1db82149b6db7824b98ebf46ad6da3b/).

## Contrato de processos

O supervisor suporta processos de verificação com saída confirmada, serviços e workers com protocolo JSON por linha. Estados são separados por ID e incluem PID e código de saída. Uma verificação concluída com sucesso fica **Binário verificado**. Os estados **Pronto** e **Transmitindo** exigem eventos válidos de um worker da sessão. Uma saída inesperada, mesmo com código zero para um worker, é falha. Um worker pode ser reaberto sem recriar os outros.

O IPC inicial usa stdin/stdout redirecionados, ligados exclusivamente ao processo filho. Esse canal satisfaz o contrato local desta fase. Named Pipes permanecem uma opção para um processo que precise sobreviver a reinícios do coordenador. O broker é uma fronteira funcional para workers confiáveis, sem isolamento de segurança de executáveis arbitrários.

- O Nexus transmite `{"protocol":1,"command":"start","engine":"camera","serial":"..."}`.
- O worker confirma `{"protocol":1,"state":"ready"}` e só depois pode informar `streaming`. Pode informar `failed` para encerrar sua própria sessão com diagnóstico.
- O único pedido ADB exposto nesta fase é `{"protocol":1,"request":"device-status","id":"1"}`. A resposta devolve o mesmo ID, `ok` e estado ou erro. O broker verifica a seleção da sessão e o transporte atual. Pedidos de gerenciamento do ADB, shell e túnel são rejeitados.
- O encerramento envia `{"protocol":1,"command":"stop"}` ao worker. Quando o prazo é excedido, o supervisor solicita ao Windows o encerramento da árvore do processo. No caso de erro ao encerrar, preserva o diagnóstico e o identificador do processo para nova tentativa. A fase futura deve validar contenção de descendentes órfãos com Job Objects quando houver workers que criam outros processos.
- Estado global **Connected** exige telefone confirmado e todos os motores prontos ou transmitindo. **Streaming** exige também confirmação de transmissão por pelo menos um motor. A falta ou falha de qualquer motor torna a sessão parcial. Descoberta e perda de transporte possuem estados específicos.

## Motores da Fase 1

| Motor no dashboard | Integração efetiva |
| --- | --- |
| Display Engine | Adaptador supervisionado para invocar o `--help` real do usethatscreen quando o caminho da CLI é configurado. Esse comando não inicia ADB nem streaming. O resultado esperado inclui o subcomando `connect HOST[:PORT]`. [Adaptador](../../workers/usethatscreen/README.md). |
| Camera Engine | Indisponível. O executável Plugcam existente faz descoberta própria e seus argumentos de câmera fazem manutenção/registro. A interface Tauri não fornece CLI pública para o streaming. [Fronteira](../../workers/plugcam/README.md). |
| Audio Engine | Indisponível. O áudio de saída do PC está ligado ao usethatscreen e a entrada do microfone ao pipeline Plugcam. Um worker por responsabilidade, ou isolamento explicitamente validado dessas rotas, será necessário para que erro de câmera não encerre o microfone. |

O log guarda eventos com data UTC, nível, origem, chave, texto e código de saída, em `%LOCALAPPDATA%\NexusBridge\logs\session.jsonl`. O dashboard mostra o histórico recente em memória. O log gira a 2 MiB com uma cópia anterior. A aplicação não escreve serial nas mensagens próprias de seleção. Linhas brutas provenientes de processos são armazenadas para diagnóstico e devem ser revisadas antes de serem compartilhadas.

## Apoio de validação

O único projeto executável que usa uma versão simulada do contrato é `NexusBridge.TestWorker`. Os testes de descoberta usam uma fonte simulada e um socket em loopback em porta temporária para verificar framing. Esse listener é um stub de teste e não tem adbd ou acesso a USB. O desktop usa a integração Windows real, inclusive quando exibe que ainda não há dispositivo.
