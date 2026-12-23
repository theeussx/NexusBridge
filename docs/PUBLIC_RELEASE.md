# Preparar a publicação do Nexus Bridge

O pacote em preparação usa **Windows 0.3.2 x64** e **Android 0.3.1**. As verificações abaixo separam os arquivos preparados do que já pode ser entregue a terceiros.

## Fonte e histórico

- A licença do código original precisa ser escolhida pelo titular. Os textos externos permanecem nos seus escopos. [Avisos de terceiros](../THIRD_PARTY_NOTICES.md)
- A publicação deve usar o histórico aprovado pelo titular. Uma exportação limpa permite publicar sem os dados de autoria dos commits antigos e preserva a árvore privada de desenvolvimento.
- Antes da publicação, confira as referências pinadas, o conteúdo do snapshot, a identidade de autoria, os arquivos ignorados e a integridade dos links. Exclua clones upstream, executáveis de laboratório, caches, logs e material de assinatura.

## Artefatos

| Arquivo | O que entrega | Verificação antes de promover |
| --- | --- | --- |
| `NexusBridge-Windows-x64-preview.zip` | Dashboard Windows autocontido, motores de tela e captura, scrcpy-server e avisos. O filtro DirectShow fica fora dessa variante. | Conferir manifesto SHA-256, inventários Cargo e a execução em uma instalação limpa. A prévia usa um build sem assinatura Authenticode. |
| `NexusBridge-Android.apk` | Cliente Android com `com.nexusbridge.display`, compilado a partir do Use That Screen fixado. | Usar certificado de distribuição mantido fora do Git, verificar com `apksigner` e revisar licenças e avisos do grafo Gradle de runtime. |
| `NexusBridge-Android-preview.apk` | APK debug usado em ensaios e desenvolvimento. | Identificar como build local. A atualização para uma versão com outro certificado Android exige a remoção do build de desenvolvimento. |

O pacote básico inclui os motores e o runtime .NET. Os instaladores Platform-Tools, MttVDD e VB-CABLE ficam nas fontes oficiais. A licença do Softcam acompanha os fontes adaptados, e o filtro DirectShow pode ser compilado localmente a partir do pin enquanto sua redistribuição é revisada. O cruzamento inicial encontrou arquivos do fork iguais aos exemplos oficiais da Microsoft, além de arquivos modificados e projetos auxiliares sem correspondência direta. [Auditoria de licenças](architecture/LICENSE_AUDIT.md) · [Exemplos DirectShow da Microsoft](https://learn.microsoft.com/en-us/windows/win32/directshow/directshow-samples)

O pacote de laboratório anterior contém caminhos absolutos nos binários. O [build candidato](RELEASE_PACKAGING.md#windows-x64) remapeia esses caminhos, omite símbolos e verifica a árvore extraída antes de entregar o ZIP para revisão.

## Aceite antes de uma versão estável

1. Testar a instalação em Windows x64 limpo, com conta padrão para o dashboard e elevação explícita somente para o componente opcional que exigir. Conferir a desinstalação do filtro e a reversão da configuração VDD.
2. Verificar duas instalações consecutivas do APK com o mesmo certificado de distribuição. Confirmar USB, imagem, enquadramento, áudio PC → Android e toque.
3. Validar parada e reconexão, limite do cursor e persistência com MttVDD após uma reinicialização real. Testar câmera e microfone em aplicativos consumidores e em paralelo com a tela.
4. Publicar as notas com funções verificadas, requisitos por módulo, limitações e SHA-256 dos arquivos entregues.

Uma prévia pode registrar limites conhecidos. Consulte os [resultados de laboratório](handoff/TESTS_AND_VALIDATION.md) e a [receita de empacotamento](RELEASE_PACKAGING.md) para reproduzir as verificações.
