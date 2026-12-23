# Motor de tela Use That Screen

O Nexus usa o código de captura, vídeo, áudio e entrada do Use That Screen fixado em `efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b`. Mantenha o clone à parte. A adaptação aplica-se a uma cópia temporária criada por `git archive`. O clone original pode continuar no diretório de trabalho ignorado pelo Git. [Código upstream fixado](https://github.com/efekurucay/usethatscreen/tree/efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b), [licença MIT preservada](LICENSE).

O executável original da Fase 0 aceita `connect` e deixa o monitor virtual trocar de resolução durante a sessão. Também espera entrada de texto somente durante o pareamento. Para o Nexus, compile o mesmo commit com [a adaptação local](nexus-control.patch), que enumera monitores sem ADB ou mDNS e permite parar voluntariamente por stdin. A adaptação preserva o modo configurado por padrão. A opção 0.3.1 **Ajustar monitor virtual ao Android** habilita a tentativa de troca temporária quando o motor sinaliza `nexus-display-auto-mode=1`. Os demais subcomandos e o cliente Android mantêm os contratos upstream.

## Compilar em Windows x64

Execute com PowerShell, Git, Rust para Windows MSVC e o linker já disponíveis. O script retorna o caminho absoluto do executável externo.

```powershell
$displayCli = & .\workers\usethatscreen\Build-DisplayCli.ps1 -Upstream .\usethatscreen
$env:NEXUSBRIDGE_DISPLAY_CLI = $displayCli
```

Use `-Cargo 'C:\caminho\cargo.exe'` para uma toolchain existente fora do PATH. Use `-Offline` com as dependências do `Cargo.lock` já disponíveis em cache. Mantenha `LICENSE-usethatscreen.txt` junto do binário local. O publish do Nexus trata a CLI e o APK como pré-requisitos externos.

## Operar

O dashboard confirma o telefone e, ao iniciar a tela, cria o encaminhamento ADB. A CLI recebe `connect 127.0.0.1:<porta> --no-clipboard`. O dashboard acrescenta `--no-audio` se a opção de áudio estiver desmarcada. O motor usa um arquivo de sessão sob `%LOCALAPPDATA%\NexusBridge\display`. Se um código aparecer, compare com o exibido no telefone e confirme nos dois lados conforme o cliente solicitar.

Use `nexus-monitors` com a CLI adaptada para consultar se a enumeração DXGI reconhece a identidade upstream do VDD. A seleção efetiva depende da configuração solicitada pelo cliente e aparece no dashboard quando o fluxo for configurado. [Arquitetura e diagnóstico](../../docs/architecture/DISPLAY_ENGINE_INTEGRATION.md).

Parar o motor encerra o fluxo e restaura o modo temporário alterado pelo worker. Com **Desativar monitor virtual ao parar**, o Nexus desconecta a saída MttVDD dedicada da área de trabalho e volta a anexá-la no próximo início com a opção marcada. O script copia o [módulo local do VDD](nexus_vdd.rs) para a exportação do commit fixado. A CLI sinaliza `nexus-display-vdd-lease=1`. [Integração do Display](../../docs/architecture/DISPLAY_ENGINE_INTEGRATION.md).

No ambiente de build do worker, rode `cargo test --locked --lib` na pasta `source/windows`. Com uma única saída MttVDD estendida, um monitor físico principal e a captura encerrada, o teste `win::nexus_vdd::tests::detaches_and_reattaches_the_dedicated_output` pode ser executado com `-- --ignored --exact --nocapture`. Ele muda temporariamente a área de trabalho e restaura a topologia inicial ao concluir.
