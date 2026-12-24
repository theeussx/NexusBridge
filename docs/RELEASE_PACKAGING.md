# Pacotes do Nexus Bridge

O Nexus Bridge para Windows e o cliente Nexus Bridge para Android usam a mesma identidade visual. O Android vem de uma cópia de build do Use That Screen em `efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b`. O código e o protocolo upstream são preservados, com personalização de interface, recursos e identificador do pacote.

O Windows 0.3.2 funciona com o APK 0.3.1, gerado a partir do commit fixado. O empacotador Windows exige uma CLI com as capacidades de controle, ajuste de resolução e gerenciamento de MttVDD. Os dois motores levam inventário Cargo, `Cargo.lock` e avisos disponíveis. [Auditoria do Display](handoff/DISPLAY_OPTIONS_STATUS.md)

## Windows x64

O candidato à publicação usa um build sem símbolos de depuração, remapeia caminhos da máquina e verifica a árvore do pacote antes de copiar o ZIP para o destino. Execute a partir de um ambiente PowerShell 7 com .NET, Cargo MSVC, linker e Windows SDK disponíveis.

```powershell
& .\packaging\windows\Build-PublicPreview.ps1 -DisplayUpstream .\usethatscreen `
    -CaptureUpstream .\plugcam -OutputDirectory '.\artifacts\public-review'
```

Para montar a partir de binários que já foram produzidos e verificados, use o procedimento detalhado abaixo. [Remapeamento Rust](https://doc.rust-lang.org/rustc/remap-source-paths.html) · [PathMap do C#](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/compiler-options/advanced#pathmap)

```powershell
dotnet publish src/NexusBridge.Desktop -c Release -r win-x64 --self-contained true
$display = & .\workers\usethatscreen\Build-DisplayCli.ps1 -Upstream .\usethatscreen
$capture = & .\workers\plugcam\Build-Capture.ps1 -Upstream .\plugcam -Test -SkipCameraFilter
$publish = '.\src\NexusBridge.Desktop\bin\Release\net10.0-windows10.0.19041.0\win-x64\publish'
& .\packaging\windows\Build-WindowsPackage.ps1 -DesktopPublish $publish `
    -DisplayCli $display -CaptureArtifacts $capture -OutputDirectory '.\artifacts\preview' -OmitCameraFilter
```

O ZIP candidato público reúne o executável, o runtime .NET, os dois motores e os avisos disponíveis. `-OmitCameraFilter` exclui a DLL DirectShow e gera `NexusBridge-Windows-x64-preview.zip`. Para um pacote de laboratório com a DLL, compile a captura sem `-SkipCameraFilter` e empacote sem `-OmitCameraFilter`. Extraia o ZIP antes de executar. O [guia de início](../packaging/windows/Comece-aqui.html) acompanha o pacote e indica os pré-requisitos oficiais por função.

## Android

```powershell
& .\android\Build-AndroidClient.ps1 -OutputDirectory 'C:\NexusBridge-Release' -Test
```

O script usa JDK 17, SDK Android API 36 e as Build Tools requeridas pelo AGP fixado. Ele exporta os fontes para uma pasta temporária, aplica a marca e executa o wrapper Gradle. O identificador `com.nexusbridge.display` permite instalar a prévia ao lado do Use That Screen. Os dois clientes usam a mesma porta TCP. Pare o serviço do Use That Screen antes de abrir o Nexus Bridge.

O APK debug usa uma identidade de assinatura de desenvolvimento. Antes da distribuição estável, gere um APK com `-Configuration Release` e use uma chave de assinatura controlada pelo mantenedor, fora do Git. O Gradle do upstream recebe as propriedades `usethatscreen.storeFile`, `usethatscreen.storePassword`, `usethatscreen.keyAlias` e `usethatscreen.keyPassword`. Preserve a chave para atualizações do mesmo aplicativo. Se a prévia e a release tiverem certificados diferentes, a instalação da release exigirá remover a prévia primeiro.

## Antes da release pública

- Confirme a licença do código original Nexus Bridge e finalize o inventário de runtime do Android e das DirectShow BaseClasses. [Auditoria de licenças](architecture/LICENSE_AUDIT.md)
- Mantenha ADB, VDD e VB-CABLE como pré-requisitos obtidos na origem até fechar os direitos para os pacotes exatos. O pacote Pack46 do VB-CABLE tem condições adicionais para integrar seu instalador ao de outro produto. [Termos do VB-Audio](https://vb-audio.com/Services/licensing.htm).
- Assine o APK de produção e defina a assinatura de código do artefato Windows para o canal escolhido. Teste a instalação em um Windows limpo e a atualização a partir do APK anterior do Nexus.
- Execute o aceite com o APK Nexus Bridge e os artefatos do ZIP. Confira tela, áudio, câmera, microfone, reconexão e remoção dos recursos de sessão. [Registro de aceite](handoff/USB_MEDIA_ACCEPTANCE.md).
- Consulte o [estado da publicação](PUBLIC_RELEASE.md) antes de promover o ZIP Windows x64 e o APK de distribuição. Inclua os SHA-256, as versões e os sistemas efetivamente testados nas notas.
