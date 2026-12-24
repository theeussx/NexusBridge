# Configurar o microfone Android

O Nexus encontra um par ativo **CABLE Input** (reprodução) e **CABLE Output** (gravação) do VB-CABLE. O worker envia PCM para **CABLE Input**. Selecione **CABLE Output** dentro do aplicativo que vai receber o microfone. Os padrões do Windows são preservados.

1. Disponibilize o VB-CABLE por uma instalação explícita conforme as instruções do fornecedor. Confirme host e arquitetura durante a instalação. O Nexus não inclui esse instalador. O fornecedor apresenta o pacote básico como donationware e mantém condições próprias para redistribuição. [VB-Audio](https://vb-audio.com/Cable/), [condições de VB-Audio](https://vb-audio.com/Services/licensing.htm).
2. Configure o worker conforme o [guia de build](../workers/plugcam/README.md), conecte um Android 11 ou superior e desbloqueie o aparelho.
3. Pressione **Ativar microfone**. Suba ou baixe **Ganho** e observe o medidor. Valide a recepção selecionando **CABLE Output** no aplicativo consumidor.

O scrcpy fornece PCM S16LE estéreo a 48 kHz. O pipeline Plugcam converte para mono float32 a 48 kHz no WASAPI compartilhado, com ajuste de ganho, amortecimento de jitter, rampa e soft limiter. A escala de ganho vai de 0% a 200%, com 100% como unidade. O medidor representa RMS após o limitador. A indicação **Transmitindo** exige escrita de um buffer com PCM do telefone em CABLE Input. Saída no aplicativo consumidor depende da seleção e permissões dele.

Se o endpoint estiver ausente, confirme os dois lados no painel de som. Se estiver ocupado ou desconectado, feche a rota que usa o cabo, restaure o endpoint e reative o microfone. Se a falha ocorrer com câmera ativa, o diagnóstico de microfone é separado e a câmera pode continuar. Desative o microfone para fechar sua captura no Android.
