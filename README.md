<p align="center">
  <img src="src/NexusBridge.Desktop/Assets/NexusBridge.png" width="112" height="112" alt="Logo do Nexus Bridge" />
</p>

<h1 align="center">Nexus Bridge</h1>

<p align="center">
  Use seu Android por USB como tela, câmera e microfone para o Windows.
</p>

<p align="center">
  <a href="https://github.com/theeussx/NexusBridge/releases/tag/v0.3.2-preview"><strong>Baixar a prévia</strong></a>
  · <a href="#primeiros-passos">Primeiros passos</a>
  · <a href="#como-funciona">Arquitetura</a>
  · <a href="#documentação">Documentação</a>
</p>

## Downloads

| Plataforma | Versão | Pacote |
| --- | --- | --- |
| **Windows x64** | 0.3.2 | [ZIP portátil com `NexusBridge.exe`](https://github.com/theeussx/NexusBridge/releases/download/v0.3.2-preview/NexusBridge-Windows-x64-preview.zip) |
| **Android** | 0.3.1 | [APK de teste](https://github.com/theeussx/NexusBridge/releases/download/v0.3.2-preview/NexusBridge-Android-0.3.1-debug.apk) |

Extraia o ZIP inteiro antes de abrir `NexusBridge.exe`. Ele inclui o runtime .NET e os motores do Nexus. O APK usa assinatura de desenvolvimento. Os downloads e arquivos SHA-256 estão na [página da prévia privada](https://github.com/theeussx/NexusBridge/releases/tag/v0.3.2-preview).

## O que você pode fazer

| Recurso | Como funciona | Requisito específico |
| --- | --- | --- |
| **Espelhar a tela** | Veja um monitor do Windows no Android e ajuste o enquadramento entre preservar a imagem, preencher com recorte e esticar. | Cliente Nexus Bridge no Android 7.1 ou superior. |
| **Estender a área de trabalho** | Use o telefone como segundo monitor. O Nexus pode ativar uma saída virtual dedicada durante a sessão e retirá-la ao parar. | Virtual Display Driver (MttVDD) instalado separadamente. |
| **Ouvir o áudio do PC no Android** | Envie o som de reprodução do Windows junto com a tela, quando o cliente negociar áudio. | Sessão de tela com **Áudio do PC para o Android** habilitado. |
| **Usar o microfone do telefone** | Ative a captura no Nexus e selecione **CABLE Output** no aplicativo Windows que recebe o áudio. | Android 11 ou superior e VB-CABLE. |
| **Usar a câmera do telefone** | Selecione a lente frontal ou traseira e use **Nexus Bridge Camera** em um aplicativo DirectShow x64. | Android 12 ou superior e filtro DirectShow instalado separadamente. O ZIP desta prévia deixa a DLL de fora. |

O projeto usa Windows 10 Pro 22H2 x64 como ambiente de teste interno. A compatibilidade de câmera, áudio e vídeo depende do aparelho e do aplicativo consumidor. Consulte a [matriz de compatibilidade](https://github.com/theeussx/NexusBridge/blob/release/preparacao-publica-0.3.2/docs/architecture/COMPATIBILITY_MATRIX.md) e os [resultados dos testes](https://github.com/theeussx/NexusBridge/blob/release/preparacao-publica-0.3.2/docs/handoff/TESTS_AND_VALIDATION.md) para distinguir as funções disponíveis dos cenários já validados com hardware.

## Primeiros passos

1. Baixe e extraia o ZIP no Windows. Instale e abra o APK de teste no telefone.
2. Tenha o [Android SDK Platform-Tools](https://developer.android.com/tools/releases/platform-tools) disponível no PC. Se o Nexus pedir o ADB, extraia a pasta `platform-tools` ao lado do executável e confira a revisão indicada no painel.
3. Conecte um cabo USB de dados e autorize a depuração no Android. No Windows, clique em **Detectar USB**, selecione o telefone e clique em **Conectar**.
4. Clique em **Iniciar tela**. Se o pareamento mostrar um código, compare-o nos dois aparelhos antes de confirmar.

Para estender, configure a saída MttVDD no Windows e deixe **Espelhar a tela do PC** desmarcado no Android. Se o MttVDD for dedicado ao Nexus e outro monitor for o principal, as **Configurações de vídeo** oferecem opções para retirá-lo ao parar e mantê-lo desativado após reiniciar. O [guia de instalação](https://github.com/theeussx/NexusBridge/blob/release/preparacao-publica-0.3.2/docs/GETTING_STARTED.md) cobre os pré-requisitos e a reversão da configuração.

## Como funciona

```mermaid
flowchart LR
    Desktop["Nexus Bridge Desktop · WPF / .NET 10"] --> ADB["ADB Manager · dispositivos e encaminhamentos"]
    Desktop --> Supervisor["Supervisor de processos"]
    Supervisor --> Display["Use That Screen · Rust"]
    Supervisor --> Capture["Plugcam / scrcpy · Rust"]
    ADB -->|"USB autorizado"| Android["Android"]
    Display -->|"Tela e áudio do PC"| Android
    Android -->|"Câmera e microfone"| Capture
    Capture -->|"Vídeo e PCM"| Outputs["DirectShow e VB-CABLE"]
```

O coordenador confirma a identidade do telefone e mantém um único servidor ADB. Cada sessão recebe seus próprios encaminhamentos. A tela tem ciclo de vida independente da captura, e câmera e microfone começam desligados. O worker de captura compartilha uma sessão scrcpy quando os dois sensores estão ativos. [Arquitetura completa](https://github.com/theeussx/NexusBridge/blob/release/preparacao-publica-0.3.2/docs/handoff/ARCHITECTURE.md)

| Diretório | Responsabilidade |
| --- | --- |
| `src/NexusBridge.Desktop` | Dashboard WPF, composição e controles do usuário. |
| `src/NexusBridge.Core` e `src/NexusBridge.Abstractions` | Sessão de conexão, estados e contratos. |
| `src/NexusBridge.Infrastructure` | ADB, encaminhamentos, supervisão de processos e comunicação com os motores. |
| `workers/usethatscreen` e `workers/plugcam` | Adaptações, scripts de build e avisos dos motores nativos. |
| `android` | Build e identidade visual do cliente Android baseado em Use That Screen. |
| `tests`, `packaging` e `docs` | Testes, montagem dos pacotes e documentação. |

## Compilar e contribuir

A [branch da prévia](https://github.com/theeussx/NexusBridge/tree/release/preparacao-publica-0.3.2) reúne o código dos pacotes acima. Para compilar e testar o coordenador, use o SDK .NET 10 no Windows.

```powershell
git clone --branch release/preparacao-publica-0.3.2 https://github.com/theeussx/NexusBridge.git
Set-Location NexusBridge
dotnet build NexusBridge.slnx -c Release
dotnet test NexusBridge.slnx -c Release --no-build
```

Para rodar a mídia a partir dos fontes, compile os motores Rust MSVC x64 e o cliente Android com os commits fixados. O [guia de empacotamento](https://github.com/theeussx/NexusBridge/blob/release/preparacao-publica-0.3.2/docs/RELEASE_PACKAGING.md) descreve as ferramentas e a montagem do ZIP e do APK. Veja também [como contribuir](https://github.com/theeussx/NexusBridge/blob/release/preparacao-publica-0.3.2/CONTRIBUTING.md).

## Documentação

| Para fazer | Onde ler |
| --- | --- |
| Conectar o telefone e diagnosticar o USB | [Instalação e diagnóstico](https://github.com/theeussx/NexusBridge/blob/release/preparacao-publica-0.3.2/docs/GETTING_STARTED.md) |
| Configurar o aplicativo Android e a tela estendida | [Cliente Android](https://github.com/theeussx/NexusBridge/blob/release/preparacao-publica-0.3.2/docs/ANDROID_CLIENT_SETUP.md) · [Motor de tela](https://github.com/theeussx/NexusBridge/blob/release/preparacao-publica-0.3.2/docs/architecture/DISPLAY_ENGINE_INTEGRATION.md) |
| Configurar os periféricos no Windows | [Câmera DirectShow](https://github.com/theeussx/NexusBridge/blob/release/preparacao-publica-0.3.2/docs/CAMERA_SETUP.md) · [Microfone VB-CABLE](https://github.com/theeussx/NexusBridge/blob/release/preparacao-publica-0.3.2/docs/MICROPHONE_SETUP.md) |
| Acompanhar as versões e o estado da publicação | [Histórico de versões](https://github.com/theeussx/NexusBridge/blob/release/preparacao-publica-0.3.2/CHANGELOG.md) · [Publicação](https://github.com/theeussx/NexusBridge/blob/release/preparacao-publica-0.3.2/docs/PUBLIC_RELEASE.md) |
| Continuar o desenvolvimento | [Handoff técnico](https://github.com/theeussx/NexusBridge/tree/release/preparacao-publica-0.3.2/docs/handoff) · [Issues](https://github.com/theeussx/NexusBridge/issues) |

## Licenças e créditos

O Nexus Bridge integra [Use That Screen](https://github.com/efekurucay/usethatscreen), [Plugcam](https://github.com/Qwinty/plugcam) e [scrcpy](https://github.com/Genymobile/scrcpy). Os pacotes preservam as licenças e os avisos dos projetos utilizados. A licença do código original do Nexus Bridge está em definição. [Avisos de terceiros](https://github.com/theeussx/NexusBridge/blob/release/preparacao-publica-0.3.2/THIRD_PARTY_NOTICES.md)
