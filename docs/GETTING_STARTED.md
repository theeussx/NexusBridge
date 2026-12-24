# Instalar e usar o Nexus Bridge

O Nexus Bridge usa um cabo USB de dados para conectar um telefone Android ao Windows x64. A prévia Windows 0.3.2 é compatível com o cliente Android 0.3.1. O cliente de tela exige Android 7.1 ou superior. O microfone exige Android 11 ou superior e a câmera exige Android 12 ou superior, com disponibilidade variável por aparelho.

## Conectar a tela

1. Extraia o ZIP Windows inteiro e abra `NexusBridge.exe`. O pacote autocontido inclui o runtime .NET e os motores indicados no guia `Comece-aqui.html`.
2. Se o Nexus pedir ADB, obtenha o [Android SDK Platform-Tools](https://developer.android.com/tools/releases/platform-tools). Use uma instalação já disponível ou extraia a pasta `platform-tools` ao lado de `NexusBridge.exe`. O Nexus verifica a revisão do ADB. A revisão esperada por padrão é `37.0.3-16887417`; o build inclui uma configuração para indicar outra revisão já conferida.
3. Instale e abra o cliente Android. Se o Use That Screen original estiver rodando no telefone, encerre o serviço dele antes de abrir o Nexus. [Cliente Android](ANDROID_CLIENT_SETUP.md)
4. Conecte o USB, autorize a depuração no telefone, clique em **Detectar USB** no PC e depois em **Conectar**. Clique em **Iniciar tela**. Compare e confirme os códigos nos dois dispositivos se o pareamento solicitar.

Na prévia privada, o APK Android traz `debug` no nome e é destinado a testes. O ZIP do Windows fornece `NexusBridge.exe` e os arquivos necessários para executá-lo.

No Android, escolha **Configurações → Tela → Ajuste da imagem**. **Mostrar a imagem inteira** preserva todo o quadro, **Preencher a tela** evita as bordas recortando as extremidades e **Esticar sem cortar** adapta o quadro à tela alterando as proporções.

## Estender a área de trabalho

Instale um pacote assinado do [Virtual Display Driver](https://github.com/VirtualDrivers/Virtual-Display-Driver/releases/tag/25.7.23) e estenda a área de trabalho para a saída MttVDD nas configurações de tela do Windows. Deixe **Espelhar a tela do PC** desmarcado no Android. Com um único MttVDD dedicado e um monitor físico principal, o Nexus pode reativar a saída virtual quando começar a transmissão.

Para controlar a topologia entre sessões, marque **Desativar monitor virtual ao parar**. Se também quiser manter a saída dedicada fora da área de trabalho após reiniciar, pare a transmissão e confirme **Manter MttVDD desligado após reiniciar**. Use **Restaurar MttVDD ao iniciar o Windows** para voltar à configuração anterior. [Como funciona e diagnóstico](architecture/DISPLAY_ENGINE_INTEGRATION.md)

## Ativar microfone ou câmera

- Para o microfone, instale o [VB-CABLE básico](https://vb-audio.com/Cable/) pelo fornecedor. Pressione **Ativar microfone** no Nexus e selecione **CABLE Output** no aplicativo que recebe o áudio. [Configuração do microfone](MICROPHONE_SETUP.md)
- A câmera precisa do filtro **Nexus Bridge Camera** x64 instalado explicitamente. Para um pacote que não traz a DLL, prepare o filtro a partir do pin e siga as instruções de registro. [Configuração da câmera](CAMERA_SETUP.md)

Os testes internos usam Windows 10 Pro 22H2 x64. Esse resultado descreve a bancada do projeto. Consulte a matriz para o suporte do .NET e as evidências de hardware por função. [Matriz de compatibilidade](architecture/COMPATIBILITY_MATRIX.md)

## Diagnóstico

- **Telefone ausente ou não autorizado:** confira se o cabo transfere dados, desbloqueie o Android e confirme a solicitação do ADB. Use a revisão indicada pelo Nexus e evite iniciar um segundo servidor ADB em paralelo.
- **Tela preta ou conexão sem imagem:** abra o cliente Android, confira o modo de tela e o pareamento. Se aparecer `Mirroring`, a área de trabalho está espelhada no Android.
- **Cursor entra no monitor vazio:** confira a opção de desligamento persistente da saída dedicada e os diagnósticos em **Configurações de vídeo**.
- **Microfone ativo sem som no aplicativo:** verifique **CABLE Input** na reprodução, **CABLE Output** na gravação e a entrada selecionada no aplicativo.

Em um relato de problema, inclua versões dos dois apps, edição do Windows, versão Android, operação que falhou e o trecho relevante do log. Remova seriais, códigos de pareamento, endereços privados e caminhos pessoais antes de compartilhar.
