# Visão geral do Nexus Bridge

**Finalidade** — situar o produto, seu público e seus limites. **Auditoria** — 22 de dezembro de 2026, America/Fortaleza.

O Nexus Bridge é um coordenador Windows em C#/WPF para usar um Android autorizado por USB como tela, câmera e microfone. O público-alvo inferido dos fluxos do projeto é quem precisa de uma tela extra ou de entradas de mídia para chamadas, gravação e transmissão no Windows. O dashboard controla seleção do aparelho, consentimento e diagnóstico.

| Rota | Uso desejado | Integração presente no workspace |
| --- | --- | --- |
| Windows → Android | Visualizar a tela, ouvir o áudio do PC e interagir por toque. Com VDD reconhecido, usar área de trabalho estendida. | CLI Use That Screen adaptada, cliente Android upstream e encaminhamento do Nexus. |
| Android → Windows | Usar a câmera frontal ou traseira como fonte de vídeo. | Worker derivado do Plugcam, scrcpy e filtro DirectShow Softcam x64 com identidade Nexus. |
| Android → Windows | Usar o microfone do aparelho em um aplicativo Windows. | Mesmo worker e scrcpy, processamento PCM e saída WASAPI para um par VB-CABLE existente. |

A conexão USB serve como base comum. O worker de captura pode ativar um sensor ou os dois. O Display tem próprio processo e própria concessão ADB. Ativar, mudar ou parar captura não requer reiniciar a rota de tela. Configuração e build estão no [inventário do ambiente](ENVIRONMENT_AND_DEPENDENCIES.md), e os estados verificados estão em [CURRENT_STATE.md](CURRENT_STATE.md).

O produto em validação é USB, com fontes somente após ação explícita. Distribuição de drivers, empacotamento do aplicativo, suporte por consumidor e expansão para rede são trilhas distintas. O DDisplay foi avaliado como referência. O [roadmap](ROADMAP.md) prioriza o aceite físico antes de ampliar o escopo.
