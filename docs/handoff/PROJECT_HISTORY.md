# Histórico do projeto

**Finalidade** — reconciliar fases, revisões e evidências com o Git auditado. **Auditoria** — 22 de dezembro de 2026, America/Fortaleza.

| Fase | Data e ponto Git | Trabalho registrado | Limite |
| --- | --- | --- | --- |
| 0 · Auditoria | 21 de dezembro de 2026, commit `8bc084fcf3a498d6c95da462fd8eb3c72d527401`. | Comparou arquitetura, compatibilidade, licenças e riscos de três upstreams. Propôs Use That Screen para tela, reaproveitamento seletivo de Plugcam para captura e uma autoridade ADB única. | As provas de build e inventário originais têm escopo próprio. Não representam aceite físico do Nexus. |
| 1 · Fundação | 21 de dezembro de 2026, commit `d490d9160cd11723831c1d32d85a361bf15938b2`, último publicado. Relatório de validação registra 20–21 de dezembro. | Solução WPF, `AdbManager`, `ProcessSupervisor`, logs, testes e publish. A integração Display da fase executava `--help` para identificar a CLI. | O `--help` comprovou a invocação. A mídia entrou na Fase 2. |
| 2 · Display | Validação em 21 de dezembro de 2026. Commit local `985ecddfee84ba7c3b7c7148c1a5e9c5b8d01d6f` em 22 de dezembro. | `DisplaySession`, forward próprio, CLI adaptada, iniciar/parar/tentar novamente, pareamento explícito, diagnóstico de modo e preferência de áudio PC → Android. | Banco de testes e handshake antes de mídia. Vídeo, áudio, toque e VDD no aparelho ainda aguardam aceite. |
| 3 · Câmera e microfone | Validação em 22 de dezembro de 2026. Sem commit próprio no momento da auditoria. | WPF com controles independentes, `CaptureSession`, `ScrcpySessionBroker`, worker Rust headless, filtro Softcam x64, áudio VB-CABLE e testes. | Implementação local confirmada por código, testes e ensaio em loopback. Telefone e aplicativos consumidores seguem pendentes. |

A [auditoria da Fase 0](../architecture/REPOSITORY_AUDIT.md), a [compatibilidade](../architecture/COMPATIBILITY_MATRIX.md), a [auditoria de licenças](../architecture/LICENSE_AUDIT.md) e a [proposta original](../architecture/INTEGRATION_PROPOSAL.md) preservam a análise de origem. Os [relatórios da Fase 1](../../PHASE_1_REPORT.md), [Fase 2](../../PHASE_2_REPORT.md) e [Fase 3](../../PHASE_3_REPORT.md) detalham os resultados da época.

## Referências identificadas no workspace

| Checkout ignorado | Revisão apontada por HEAD | Uso |
| --- | --- | --- |
| `usethatscreen/` | `efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b` | Host Windows 0.2.10 e cliente Android. |
| `plugcam/` | `7443fd4cdd13c04221c9e6563748df08b02dddee` | Fonte do pipeline de captura e da variante Softcam. Plugcam upstream 0.6.0. |
| `DDisplay/` | `a1f04ffafd62c23df2e53504f3d1266209c7653a` | Referência de mecanismos Windows, VDD e arquitetura. |

Os três checkouts estavam limpos segundo `git status --short`. A proposta da Fase 0 mencionava Named Pipes. O código adotou subprocessos com stdio para controle e sockets locais ADB para mídia. Use [ARCHITECTURE.md](ARCHITECTURE.md) como descrição atual.
