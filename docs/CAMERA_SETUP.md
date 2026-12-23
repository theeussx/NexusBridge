# Configurar a câmera Android

Compatibilidade interna em Windows 10 Pro 22H2 x64. O filtro `Nexus Bridge Camera` usa DirectShow, com CLSID `{419E54BE-FEA1-4D6C-8FDD-588125616B67}` próprio. A saída inicial é RGB24/BGR24 com dimensões do fluxo ajustadas para múltiplos de quatro. O servidor solicita 30 fps e limita a saída a 1280 pixels no maior eixo. O dashboard mostra dimensões publicadas e FPS observado após uma janela de amostragem. O decoder Windows aceita H.264; o formato do filtro mantém independência do encoder do telefone.

1. Compile o [worker e a DLL x64](../workers/plugcam/README.md).
2. Verifique a instalação com `Manage-NexusCamera.ps1 -Action Status`. Se desejar registrar o filtro, siga o [procedimento explícito](architecture/DEVICE_SETUP_AND_ROLLBACK.md).
3. Configure `NEXUSBRIDGE_CAPTURE_WORKER` e abra o Nexus. O caminho padrão da DLL registrada é `%ProgramFiles%\NexusBridge\NexusCamera.dll`. Pode informar um caminho absoluto em `NEXUSBRIDGE_CAMERA_DLL` se ele coincidir com o registro esperado.
4. Conecte ao Android 12 ou superior com USB autorizado, selecione **Lente traseira** ou **Lente frontal** e pressione **Ativar câmera**. No OBS x64, abra uma fonte de captura de vídeo e escolha **Nexus Bridge Camera**.

Consulte os diagnósticos de API, lente, filtro, decoder ou resolução se a publicação não começar. Feche e reabra o consumidor após alterar a lente ou o perfil de captura se ele mantiver o formato em cache. A enumeração em Discord e navegadores depende da versão, arquitetura e stack de captura do aplicativo. O artefato desta fase é x64. [Enumeração DirectShow](https://learn.microsoft.com/windows/win32/directshow/using-the-system-device-enumerator).
