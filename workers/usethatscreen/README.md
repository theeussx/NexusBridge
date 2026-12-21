# Adaptador de tela

A Fase 1 referencia externamente a CLI Rust de [usethatscreen](https://github.com/efekurucay/usethatscreen/blob/efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b/windows/src/main.rs). O adaptador executável de supervisão fica no [desktop](../../src/NexusBridge.Desktop/EngineAdapters.cs). A única chamada neste escopo é o argumento `--help`; seu processo retorna código de saída e saída padrão reais.

O subcomando upstream `usb` localiza seu próprio ADB, chama `devices -l`, cria um forward por serial e tenta remover esse forward ao terminar. Já o subcomando `connect HOST[:PORT]` usa um socket fornecido pelo chamador. Na próxima fase, a opção estudada é o Nexus criar e remover o forward para o serial selecionado e entregar o endereço de loopback ao worker. Essa chamada deve ocorrer após a confirmação do display e do pareamento, pois é uma operação de mídia.

O Nexus não redistribui o executável ou fontes. O projeto upstream mantém seu [aviso MIT](https://github.com/efekurucay/usethatscreen/blob/efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b/LICENSE).
