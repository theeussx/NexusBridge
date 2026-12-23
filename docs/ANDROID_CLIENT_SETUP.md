# Cliente Android do Nexus Bridge

Para o app com o nome e o ícone Nexus Bridge, use o [build Android do pacote](RELEASE_PACKAGING.md#android). O procedimento abaixo reproduz o cliente original usado na validação da Fase 2.

No Nexus Bridge 0.3.1, **Configurações → Tela → Ajuste da imagem** tem os modos **Mostrar a imagem inteira**, **Preencher a tela (corta as bordas)** e **Esticar sem cortar**. O preenchimento central preserva a proporção. O esticamento preserva todo o quadro, com nova proporção de exibição quando as telas têm formatos diferentes. Consulte o [registro atual do Display](handoff/DISPLAY_OPTIONS_STATUS.md) para ver a versão do APK e o que foi verificado em aparelho físico.

Use o APK do Use That Screen do commit `efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b`, versão upstream 0.2.10. O application ID é `com.usethatscreen.client`. A API mínima é 25. Compilação e alvo usam a API 36. [Configuração Gradle do commit fixado](https://github.com/efekurucay/usethatscreen/blob/efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b/android/app/build.gradle.kts).

## Preparar o APK

- Use o Gradle Wrapper 9.3.1 do clone externo com AGP 8.12.0 e Kotlin 2.1.20.
- Disponibilize um JDK 17 para a toolchain JVM, Android SDK API 36, Build Tools requeridas pelo AGP e Platform-Tools. As dependências AndroidX e Material vêm dos repositórios do projeto. Gradle pode aproveitar um cache já completo. [JDKs em builds Android](https://developer.android.com/build/jdks).
- Defina `JAVA_HOME` e `ANDROID_HOME` no terminal de build se as ferramentas estiverem fora das localizações reconhecidas. O projeto upstream fornece o Wrapper e as versões de dependências.

```powershell
git -C .\usethatscreen rev-parse HEAD
# Confirme efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b.
Push-Location .\usethatscreen\android
try {
    .\gradlew.bat :app:assembleDebug
} finally {
    Pop-Location
}
```

Após um build aprovado, o APK debug esperado fica em `usethatscreen/android/app/build/outputs/apk/debug/app-debug.apk`. Mantenha APK, caches, `local.properties` e chaves de assinatura fora do repositório Nexus. A assinatura de desenvolvimento é gerenciada pelo Gradle no perfil do usuário.

## Ensaio por USB

1. Instale o APK de teste no Android autorizado e abra o Use That Screen. A atividade principal inicia o serviço que atende TCP 47820. Mantenha a tela do aplicativo visível e aceite as permissões solicitadas para o ensaio. [Serviço Android upstream](https://github.com/efekurucay/usethatscreen/blob/efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b/android/app/src/main/java/com/usethatscreen/client/session/ConnectionService.kt).
2. Conecte um cabo USB de dados e autorize a depuração para este computador. No Nexus, detecte USB, escolha o telefone e conecte.
3. Inicie a tela. Se aparecer um código de pareamento, compare os dois lados e confirme. Verifique a imagem no Android, o som do PC quando habilitado e a interação por toque. Registre resolução, taxa e latência apenas quando mensuradas.
4. Pare a tela, confira a liberação da concessão no log e repita depois de desconectar e reconectar o cabo. Em validação de concorrência, use a listagem de encaminhamentos do servidor já verificado e compare as entradas anteriores e posteriores.

Para a situação do APK e do hardware neste ambiente, consulte o [relatório da Fase 2](../PHASE_2_REPORT.md).
