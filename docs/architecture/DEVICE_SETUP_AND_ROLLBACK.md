# Instalação e rollback de dispositivos

## Filtro DirectShow x64

O build local gera `NexusCamera.dll` com CLSID Nexus próprio. O script de manutenção executa somente as ações solicitadas. **Status** consulta as entradas efetivas de registro. **Install** e **Remove** exigem PowerShell x64 elevado e confirmação explícita. A instalação verifica colisões e arquitetura, guarda um comprovante do SHA-256 e valida os dados da categoria de captura de vídeo. A DLL local de desenvolvimento pode estar sem assinatura Authenticode. Use somente seu artefato de build verificado.

```powershell
.\workers\plugcam\Manage-NexusCamera.ps1 -Action Status
.\workers\plugcam\Manage-NexusCamera.ps1 -Action Install -BuildDll 'C:\Build\NexusCamera.dll' -Confirm
.\workers\plugcam\Manage-NexusCamera.ps1 -Action Remove -Confirm
```

Feche consumidores antes de remover. A remoção exige o par DLL e comprovante no destino Nexus e verifica a identidade no registro. O script cancela o registro apenas da DLL Nexus e remove somente seu arquivo e comprovante, em `%ProgramFiles%\NexusBridge`. Se a validação pós-instalação falhar, consulte **Status** e use **Remove** para limpar os artefatos próprios quando o comprovante e o caminho ainda coincidirem. Registros conflitantes ou alterações externas interrompem a operação.

## VB-CABLE

O ciclo de vida do cabo é do fornecedor. O Nexus enumera e abre o par existente para a sessão do microfone. Para retirar o cabo, pare o microfone, feche consumidores, preserve os padrões de reprodução e gravação desejados e siga o desinstalador do fornecedor. [Documentação do VB-CABLE](https://vb-audio.com/Cable/).

## Verificação após mudança

Confira o filtro na categoria de captura de vídeo, confirme que câmeras de terceiros continuam enumeradas e selecione o endpoint de áudio dentro do aplicativo consumidor. Em um Android autorizado, teste imagem e microfone separadamente antes da simultaneidade com Display. Depois de desativar, confira o log de liberação e o mapa do servidor ADB. O resultado observado nesta máquina está no [relatório da Fase 3](../../PHASE_3_REPORT.md).
