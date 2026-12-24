# Integração do Display Engine

## Ciclo de vida

1. **Conectar** confirma um Android USB autorizado pelo serial e pelo `transport_id`. A sessão guarda a identidade do transporte. O dashboard orienta a abrir o Nexus Bridge ou o Use That Screen no Android.
2. **Iniciar tela** reconfirma essa identidade, consulta a capacidade da CLI e enumera monitores e o pacote MttVDD. O broker aloca um encaminhamento USB para o servidor Android na porta 47820.
3. O processo Rust usa `connect 127.0.0.1:<porta> --no-clipboard` e recebe `--no-audio` se a opção foi desativada. Os dados de sessão ficam em `%LOCALAPPDATA%\NexusBridge\display\host.json`.
4. O socket aberto indica conexão em andamento. Se houver pareamento por código, dê a resposta visivelmente no dashboard. A CLI registra que o cliente respondeu e depois emite `CONFIG stream=` com a configuração de vídeo. Só então o dashboard exibe **Transmitindo**. Resolução e taxa exibidas são parâmetros negociados. Confirme imagem e áudio no Android durante o ensaio físico.
5. **Parar tela**, perda de USB, falha e saída do aplicativo disparam limpeza. O supervisor escreve `stop` no stdin, aguarda até quatro segundos e recorre ao encerramento da árvore se necessário. Uma saída inesperada é registrada com código de saída. A concessão pode ficar pendente se o servidor estiver temporariamente indisponível. O Nexus registra a falha e tenta reconciliá-la em nova parada ou antes de iniciar outra sessão.

A seleção USB, a sessão de tela e a topologia de vídeo têm ciclos de vida distintos. Parar a tela preserva a seleção USB. Após desconexão ou mudança do transporte, conecte o telefone novamente e inicie outra sessão. Por padrão, o Windows preserva a saída virtual quando a mídia para. A opção **Desativar monitor virtual ao parar** dá ao Nexus controle temporário de uma saída dedicada.

## Propriedade do encaminhamento

O broker escreve a operação equivalente a `adb -s <serial> forward --no-rebind tcp:0 tcp:47820` direto no protocolo do servidor ADB que o Nexus já confirmou. Usa `host-transport-id` para vincular atomicamente a seleção do ADB ao transporte. Contorna o comportamento de inicialização automática do cliente `adb.exe` entre operações. Antes e depois da criação, o Nexus verifica o serial, o estado, o ID de transporte e a identidade do servidor, incluindo PID e início do processo. A resposta deve trazer uma porta de 1 a 65535. O Nexus confirma a tupla serial, porta local e destino, exige listener em loopback do PID confirmado e guarda uma concessão com ID próprio e ID de sessão. O processo Rust recebe o endereço local; todos os comandos ADB ficam no Nexus. [Manual ADB](https://developer.android.com/tools/adb), [protocolo do servidor](https://android.googlesource.com/platform/packages/modules/adb/+/refs/heads/main/docs/dev/services.md).

A remoção exige uma concessão dessa sessão e confere a tupla listada no servidor original. Quando o telefone fica offline, a tentativa usa o ID original. Um mapeamento ausente, substituído ou associado a um serial que reapareceu com outro ID de transporte é preservado. Uma resposta de criação perdida ou inválida gera diagnóstico sem remoção por suposição.

O ADB lista encaminhamentos pelo serial e pelas duas pontas. Seu comando de remoção localiza a entrada pela porta local. Entre listar e remover existe uma janela de corrida se outro cliente autorizado reatribuir a porta. Uma substituição com a mesma tupla também é indistinguível no protocolo. Evite alterar externamente as portas alocadas à sessão. Essa limitação aplica-se a servidores compartilhados e a clientes externos concorrentes. [Implementação dos listeners ADB](https://android.googlesource.com/platform/packages/modules/adb/+/refs/heads/main/adb_listeners.cpp).

## Monitor e áudio

O inventário do Windows consulta o pacote `MttVDD.inf` com `pnputil /enum-drivers`. A enumeração DXGI da variante Rust informa se há um monitor ativo reconhecido pelo identificador do upstream, como `MTT1337` ou `VDD by MTT`. Um pacote instalado pode existir sem monitor ativo. O motor escolhe o VDD automaticamente numa solicitação de extensão e usa um monitor existente no espelhamento. O dashboard só informa **Monitor virtual** quando o log da configuração efetiva identifica o VDD e o modo estendido. [PnPUtil](https://learn.microsoft.com/windows-hardware/drivers/devtest/pnputil-command-syntax), [seleção de monitor upstream](https://github.com/efekurucay/usethatscreen/blob/efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b/windows/src/win/platform.rs).

Se o VDD já estiver instalado, a topologia **Estender**, a resolução e a orientação vêm da configuração atual do Windows. A variante preserva esse modo por padrão e deixa o upstream ajustar a dimensão codificada. Na árvore de trabalho 0.3.1, **Configurações de vídeo** oferece escolha de codec e ajuste temporário do VDD. A opção exige a capacidade `nexus-display-auto-mode=1` da CLI modificada. O Android 0.3.1 tem enquadramento independente da resolução do fluxo. [Estado e verificação das opções](../handoff/DISPLAY_OPTIONS_STATUS.md).

Para usar **Desativar monitor virtual ao parar**, comece com um único MttVDD dedicado em **Estender** e deixe um monitor físico como principal. Marque a opção em **Configurações de vídeo** antes de iniciar. Na próxima sessão com a opção marcada, o Nexus reativa a saída dedicada usando o modo e a posição registrados na primeira concessão.

O [módulo Rust do VDD](../../workers/usethatscreen/nexus_vdd.rs) identifica a saída pelo caminho `MTT1337`, guarda uma concessão com o identificador da sessão e usa `SetDisplayConfig` para validar e aplicar a nova lista de saídas ativas. Os caminhos dos outros monitores são preservados. Uma saída primária, duplicada ou sem monitor físico principal é recusada. O módulo mantém um arquivo de estado e um bloqueio exclusivo na pasta da sessão. [SetDisplayConfig](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setdisplayconfig).

No Windows 0.3.2, **Manter MttVDD desligado após reiniciar** salva a topologia de repouso explicitamente, após confirmação. Funciona com a transmissão parada e dispensa o Android para configurar. A CLI confirma o resultado consultando `QDC_DATABASE_CURRENT`. O aplicativo passa a abrir com o gerenciamento do MttVDD marcado. As ativações durante a mídia continuam temporárias. Para desfazer, use **Restaurar MttVDD ao iniciar o Windows**. Nenhum driver é instalado e o Nexus não precisa iniciar com o Windows. [Topologia persistida no Windows](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setdisplayconfig).

Na parada, a CLI libera a saída após encerrar a captura. O supervisor também verifica a limpeza após o processo sair, inclusive se precisou encerrá-lo à força. Se a verificação falhar, **Parar tela** tenta novamente. Após uma interrupção simultânea do Nexus e da CLI, a próxima sessão com a opção marcada reaproveita somente a identidade gravada. A opção exige `nexus-display-vdd-lease=1`.

A opção de áudio captura o mix de reprodução do PC quando também solicitada pelo cliente Android. O indicador **Áudio negociado** informa que o parâmetro entrou no fluxo.

O patch versionável ainda depende de uma saída ativa reconhecível pelo DXGI. A retirada do monitor ao final e sua reanexação no início seguinte exigem uma operação de topologia e controle de propriedade. `CDS_DISABLE_UNSAFE_MODES` restringe ajustes de modos gráficos inseguros. A documentação da API descreve a retirada como uma operação separada. [Microsoft Win32](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-changedisplaysettingsexw).

## Diagnóstico

| Sinal | Ação |
| --- | --- |
| ADB indisponível ou porta 5037 ocupada | Confira a revisão configurada e use **Detectar USB**. O Nexus verifica processo, porta e versão do servidor. |
| Android não autorizado ou offline | Desbloqueie o Android, aceite a depuração USB e confira o cabo de dados. |
| CLI ausente ou incompatível | Aponte `NEXUSBRIDGE_DISPLAY_CLI` para a variante compilada do commit fixado. [Build da CLI](../../workers/usethatscreen/README.md). |
| A porta foi encaminhada, mas o Android fica aguardando | Abra o Use That Screen e toque em iniciar serviço se a interface solicitar. Confirme que outro host já conectado encerrou a sessão. |
| Solicitação de pareamento | Compare os códigos antes de confirmar. A solicitação pode expirar. |
| Falha de configuração ou saída do processo | Confira o diagnóstico e o código de saída. Verifique o Android e o encoder. Recomece após o processo encerrar. |
| Limpeza pendente | Use **Parar tela** ou **Desconectar** para repetir a limpeza. O log registra o ID de sessão e a porta local. |
| Cursor entra na área virtual sem fluxo ativo | Confira se a opção **Desativar monitor virtual ao parar** estava marcada na sessão e consulte o estado de limpeza. Também é possível selecionar só o MttVDD em **Configurações → Sistema → Tela** e desconectá-lo. [Auditoria do Display](../handoff/DISPLAY_OPTIONS_STATUS.md) · [Configurações de monitores no Windows](https://support.microsoft.com/en-us/windows/hardware/display-graphics/how-to-use-multiple-monitors-in-windows). |

Logs em `%LOCALAPPDATA%\NexusBridge\logs\session.jsonl`. Os códigos de pareamento são exibidos durante a confirmação e ficam fora do log. As linhas upstream com identidade do cliente e caminho do armazenamento são omitidas. Revise os diagnósticos antes de compartilhá-los. Consulte o [relatório da Fase 2](../../PHASE_2_REPORT.md) para resultados de execução.
