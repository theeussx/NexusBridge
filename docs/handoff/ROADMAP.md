# Roadmap e critérios de aceite

**Finalidade** — ordenar as próximas tarefas pelas dependências verificadas. **Revisão** — 23 de dezembro de 2026, America/Fortaleza.

## Trabalho imediato

1. **Validar a área virtual no uso real.** Marcar a opção de controle do MttVDD dedicado na 0.3.1. Testar parada, perda de USB e reconexão. Conferir se o cursor fica nos monitores ativos e se o Android volta a receber a tela estendida. [Arquitetura do Display](../architecture/DISPLAY_ENGINE_INTEGRATION.md).
2. **Validar o enquadramento e a resolução.** Usar o APK 0.3.1, testar os três modos e verificar as coordenadas do toque e do cursor. Registrar resolução solicitada, modo ativo do Windows e dimensão codificada para entender discrepâncias. [Auditoria do Display](DISPLAY_OPTIONS_STATUS.md).
3. **Validar os novos controles em aparelho.** Comparar a resolução pedida, o modo de desktop e o fluxo. Exercitar os três enquadramentos, toque, preferências de codec e ajuste temporário do monitor. Depois concluir o aceite de câmera, áudio PC → Android e recepção do microfone em um aplicativo Windows. [Matriz de testes](TESTS_AND_VALIDATION.md).

## Pendências de hardware e ordem de validação

| Ordem | Ensaio | Critérios |
| --- | --- | --- |
| A | USB e descoberta | Seleção física já exercitada. Repetir após perda de cabo para confirmar novo transporte e um ADB verificado. |
| B | Display isolado | Espelhamento e extensão já observados. Aceitar o enquadramento da 0.3.1, toque, áudio no Android e retirada segura da área virtual. |
| C | Captura isolada | Nome e CLSID da câmera no consumidor x64, quadros de cada lente quando disponível; PCM recebido via CABLE Output, ganho/limitador e padrão de áudio preservado. |
| D | Simultaneidade | Display, câmera e microfone no mesmo aparelho. Ativar e desativar cada sensor e observar a sobrevida do Display e do sensor mantido. Medir a pausa de troca de perfil. Distinguir falha de endpoint e falha do scrcpy. |
| E | Recuperação e manutenção | Perder USB durante mídia, conferir liberação de recursos pertencentes ao Nexus, preservar mapeamento externo de teste, reconectar e exigir consentimento novo. Em máquina autorizada, validar atualização/remoção do driver ou filtro e rollback. |

É possível preparar e testar câmera e microfone sem o APK de tela. Para declarar simultaneidade, é preciso comprovar cada rota isoladamente e executar a sequência conjunta. Sem VDD, aceite do espelhamento e dos três motores pode avançar enquanto a área estendida fica pendente. Se o aplicativo consumidor ou hardware não oferecer as capacidades esperadas, documente a origem da limitação e reproduza em um segundo ambiente antes de mudar a arquitetura. [Riscos](RISKS_AND_KNOWN_ISSUES.md).

## Depois do aceite

- Definir a política de suporte oficial de Windows e o escopo por consumidor, arquitetura e edição. Fechar avisos e direitos para todos os binários distribuídos. Validar instalador, rollback e upgrades em ambiente descartável.
- Priorizar correções pela evidência física. Candidatos incluem contenção de processos órfãos, reconciliação defensiva de concessões e recuperação controlada sob troca de perfil.
- Avaliar LAN, reconexão autorizada, CI, métricas e backend de câmera Windows 11 como tarefas próprias. Qualquer alteração de IPC ou dependência deve justificar o impacto nas decisões já registradas. [Decisões técnicas](TECHNICAL_DECISIONS.md).
