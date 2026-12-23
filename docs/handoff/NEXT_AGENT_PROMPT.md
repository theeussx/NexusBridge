# Prompt para a próxima sessão

**Finalidade** — texto pronto para usar como instrução inicial de outro agente. **Revisão** — 23 de dezembro de 2026, America/Fortaleza.

## Texto para copiar

Você é o responsável técnico pelo Nexus Bridge, aplicativo Windows WPF/C#/.NET 10 que integra um Android por USB. A CLI Rust Use That Screen atende tela e áudio PC → Android. Um worker Rust derivado de Plugcam e um scrcpy-server 4.1 atendem câmera e microfone Android → Windows. O Windows recebe vídeo via filtro DirectShow Softcam x64 e áudio via WASAPI em VB-CABLE. O processo Display é independente do worker de captura.

Leia primeiro a [auditoria de enquadramento e monitor virtual](DISPLAY_OPTIONS_STATUS.md), o [índice](README.md), [estado e refs Git](CURRENT_STATE.md), [arquitetura](ARCHITECTURE.md), [decisões](TECHNICAL_DECISIONS.md), [ambiente](ENVIRONMENT_AND_DEPENDENCIES.md), [testes](TESTS_AND_VALIDATION.md), [riscos](RISKS_AND_KNOWN_ISSUES.md) e [roadmap](ROADMAP.md). Consulte o [guia operacional](NEXT_AGENT_GUIDE.md) e o [relatório da Fase 3](../../PHASE_3_REPORT.md) durante a preparação.

### Estado inicial a verificar

- Em 23 de dezembro de 2026, a branch local `feat/phase-3-camera-audio` continuava no checkpoint `985ecdd`, também apontado por `feat/phase-2-display`. O código de captura, a marca e as opções de vídeo estão no workspace. Preserve arquivos rastreados modificados e novos ao transferir o trabalho.
- O script oficial Android gera a prévia 0.3.1 com opções de enquadramento e já passou em 52 testes. A ferramenta usa Temurin 17 e SDK API 36 portáteis. Consulte o estado dos pacotes no relatório do Display.
- USB, espelhamento, extensão e PCM do microfone Android até `CABLE Input` já foram observados em ensaios anteriores. Para evitar a área virtual sem transmissão, a 0.3.1 oferece controle explícito de um MttVDD dedicado. Os testes de ponta a ponta da correção ainda precisam de um Android autorizado.

### Regras de trabalho

- Preserve `App.xaml.cs` como ponto de composição, `ConnectionSession` como orquestrador e `WindowsAdbHost`/`AdbManager` como autoridade ADB. Preserve concessões distintas para Display e scrcpy. O worker recebe a porta de loopback. Mantenha os sensores desligados até a ação do usuário e exija nova seleção após perda da identidade USB.
- Use Use That Screen `efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b` e Plugcam `7443fd4cdd13c04221c9e6563748df08b02dddee`, com os artefatos e licenças fixados. Mantenha DDisplay como referência. O Windows 10 Pro 22H2 x64 é um alvo de compatibilidade interna, com TFM desktop `net10.0-windows10.0.19041.0`.
- Preserve mudanças existentes e histórico do Git. Peça autorização quando o próximo passo exigir publicação externa ou alteração de sistema não autorizada. Instalação ou remoção de VDD, registro COM e VB-CABLE exigem autorização explícita. Use os procedimentos do projeto com verificação de identidade e rollback.
- Preserve os recursos de outros processos. Trabalhe com comandos tipados do broker, mantenha um servidor ADB verificado e use somente a limpeza vinculada à concessão atual. Evite incluir identificadores integrantes do pareamento, seriais ou dados pessoais nos registros compartilhados.

### Próxima tarefa recomendada

Valide a 0.3.1 em um Android autorizado. Com um MttVDD dedicado e um monitor físico principal, marque **Desativar monitor virtual ao parar**. Teste parada, perda de USB e nova conexão, conferindo a topologia, o limite do cursor e a liberação do encaminhamento ADB. Compare resolução solicitada, modo do Windows e vídeo negociado. Valide enquadramento e coordenadas de entrada e registre os resultados antes de prosseguir com os ensaios de mídia pendentes.

### Critérios de aceite e entregáveis

- Documente para cada caso a base Git, os binários utilizados, plataforma, Android/API, pré-requisitos, resultado observado e evidência. Separe build, testes simulados, loopback e teste físico. Registre medidas de taxa, resolução, tempo de transição ou latência quando mensuradas.
- Confirme a ausência de área virtual órfã após parar, desconectar ou falhar, a volta dessa área na sessão seguinte e a preservação dos demais monitores. Depois feche o aceite de áudio no Android, toque, câmera e recepção de PCM em CABLE Output.
- Entregue um registro de validação com uma linha por critério, logs redigidos, mapa de forwards antes/depois, limitações por aplicativo e requisitos ainda pendentes. Se houver correções necessárias, limite-as a defeitos observados, acrescente testes adequados e informe o resultado dos builds. Preserve os relatórios históricos.
