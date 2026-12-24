# Nexus Bridge · Relatório da Fase 3

Validação em 22 de dezembro de 2026 no Windows 10 Pro 22H2 x64, build 19045, ambiente de compatibilidade interna. A base local da Fase 2 foi preservada no commit `985ecdd`. A Fase 3 está na branch local `feat/phase-3-camera-audio`.

## Arquitetura e implementação

O dashboard recebeu controles independentes de câmera e microfone, seleção de lente, ganho, nível de áudio e diagnóstico de captura e de endpoint. Câmera e microfone começam desligados. Uma ação no painel, depois de selecionar o Android USB autorizado, inicia o perfil de captura solicitado. O Display mantém seu ciclo de vida e encaminhamento da Fase 2.

Uma sessão scrcpy e um worker Rust atendem o perfil de sensores ativo. O broker .NET mantém o servidor ADB existente, confirma serial, ID de transporte e API Android, envia o artefato 4.1 pinado, cria um forward próprio e retém o canal remoto. O worker recebe somente loopback e parâmetros locais de saída. Ao parar, o Nexus termina o processo de captura, reconcilia o encaminhamento e solicita remoção do jar daquela sessão.

O pipeline reutiliza framing scrcpy, decoder H.264, conversão de quadros, PCM, jitter buffer, rampa de ganho, limitador e render WASAPI do Plugcam. O filtro usa Softcam com nome, CLSID, memória e eventos próprios. A adaptação acrescenta confirmação de publicação e limite de espera do mutex no sender. O estado de vídeo exige publicação no publicador. O estado de áudio exige PCM entregue ao WASAPI. [Arquitetura e auditoria ADB](docs/architecture/CAMERA_AUDIO_INTEGRATION.md).

## Componentes e licenças

O código de referência foi verificado no commit `7443fd4cdd13c04221c9e6563748df08b02dddee`. A integração extrai módulos selecionados para uma cópia externa, sem Tauri. O scrcpy-server manteve versão 4.1 e SHA-256 `DEACB991ED2509715160FFDC7907E47B4160EB30D1566217E9047FD5B8850CAE`.

Os textos Apache-2.0 de Plugcam e scrcpy, o MIT de Softcam e os avisos de terceiros acompanham os artefatos preparados. A saída inclui o inventário e os textos das 34 dependências Cargo. Nos casos em que o cache de fontes estava reduzido, os textos foram recuperados dos arquivos `.crate` locais. As DirectShow BaseClasses preservam os avisos nos cabeçalhos da cópia de build. ADB e VB-CABLE são pré-requisitos externos, com redistribuição fora dos artefatos da fase. [Build e licenças](workers/plugcam/README.md).

## Builds e testes

| Verificação | Resultado |
| --- | --- |
| .NET 10 Release | Solução compilada com 0 avisos e 0 erros. Publish WPF autocontido para `win-x64` concluído em `src/NexusBridge.Desktop/bin/Release/net10.0-windows10.0.19041.0/win-x64/publish/`. |
| Testes .NET | 53 passaram, 0 falharam e 0 foram ignorados na execução final sequencial, após a compilação nativa. Foram cobertos sync e shell v2 simulados, API Android, concessões, limpeza, continuidade do Display, falhas isoladas e ausência de autoativação na reconexão. |
| Rust x64 MSVC | Worker headless compilado com Cargo e lockfile derivados do commit auditado. |
| Testes Rust | 66 passaram, 0 falharam e 3 ficaram ignorados por configuração upstream. Cobertura inclui sockets compartilhados, cancelamento de arranque, framing, PCM, ganho, limitador e conversão de quadros. |
| DirectShow x64 | `NexusCamera.dll` compilada com MSBuild/MSVC v180. O MSBuild emitiu avisos MSB8029 sobre a área temporária de build. |

O build completo do worker e do filtro, com `Build-Capture.ps1 -Offline -Test`, produziu `nexus-capture.exe`, `NexusCamera.dll`, `scrcpy-server` e `licenses` em `%TEMP%\nexus-capture-355b5faa890447a4b11baf269b5b64fa\output`.

As execuções .NET durante a compilação nativa registraram timeouts nos testes que iniciam subprocessos. A execução final desativou a concorrência entre coleções via configuração temporária do xUnit no diretório de build. Os prazos do produto e os testes anteriores foram preservados.

## Ensaios Windows e evidência física

- A enumeração nativa da categoria de vídeo DirectShow encontrou um dispositivo existente e confirmou a ausência do filtro Nexus. A consulta de registro confirmou a mesma situação.
- O worker Rust recebeu em loopback uma gravação scrcpy existente no clone do Plugcam. Decodificou H.264, publicou quadros de **640 × 480** pela ABI da DLL Nexus **sem registro COM** e encerrou cooperativamente com código 0. O mesmo processo informou ausência do endpoint VB-CABLE e continuou a publicar vídeo. O status do publicador indicou que nenhum consumidor DirectShow estava anexado.
- Num ensaio com um listener local sem resposta, o worker encerrou com código 1 após cerca de 12 segundos e registrou falha de inicialização. Nenhuma publicação foi declarada nesse ensaio.
- O inventário do worker retornou `microphone=false`. A prova de áudio nesta máquina cobre processamento PCM em teste e detecção de ausência do cabo, sem entrega efetiva a um consumidor Windows.
- O dashboard publicado abriu sob UI Automation. Os controles de tela, câmera e microfone permaneceram desabilitados antes de selecionar USB. **Detectar USB** confirmou um único servidor ADB e retornou **Nenhum dispositivo USB identificado pelo ADB**. A janela encerrou com código 0 e a porta 5037 voltou ao estado inicial.
- Permanecem pendentes o registro e rollback reais do filtro, consumo em OBS, Discord e navegadores, reprodução por VB-CABLE e o ensaio simultâneo com Display no Android físico. Nenhuma operação de instalação foi executada.

## Dependências e limites

- O aceite físico requer Android com USB autorizado, Android 12 ou superior para câmera, Android 11 ou superior para microfone e o cliente Use That Screen aberto para o teste simultâneo.
- O Windows precisa do filtro Nexus registrado com consentimento e do par VB-CABLE instalado para a prova de recebimento nos aplicativos. O filtro produzido é x64. Esta fase mantém .NET 10 e o TFM existente. Windows 10 Pro 22H2 permanece compatibilidade interna conforme o [relatório da Fase 1](PHASE_1_REPORT.md).
- Alternar sensores recria a sessão scrcpy. Há uma pausa breve no sensor que permanece selecionado. Se apenas o endpoint do Windows falhar, sua rota é descartada enquanto o outro sensor pode continuar. Se houver falha do servidor Android compartilhado, as duas rotas podem encerrar. Em nenhuma dessas mudanças o Nexus reinicia o Display.
- Uma desconexão abrupta pode deixar o jar no telefone se o Android sair antes da limpeza. O Nexus só reexecuta a limpeza pelo transporte autorizado original. A API do ADB permite verificar o mapa e remover uma porta, com uma corrida residual se um cliente externo substituir a regra entre essas operações.

## Aceite seguinte

Em ambiente autorizado, registre o filtro, disponibilize o cabo e valide cada lente, a entrega de áudio, os consumidores Windows e a simultaneidade com Display. Teste as duas ordens de ativação, a desativação isolada, USB desconectado e reconexão sem restauração automática. Compare o mapa ADB antes e depois. [Configuração da câmera](docs/CAMERA_SETUP.md), [configuração do microfone](docs/MICROPHONE_SETUP.md), [instalação e rollback](docs/architecture/DEVICE_SETUP_AND_ROLLBACK.md).
