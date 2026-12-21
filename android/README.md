# Pré-requisitos Android

A Fase 1 utiliza ADB para descoberta e seleção USB; os builds Android estão fora do caminho de execução do dashboard. Verificação local no Windows 10 Pro 22H2 x64 (19045.6466):

| Dependência | Estado observado |
| --- | --- |
| JDK 17 | Ausente nas instalações consultadas. `java`, `javac` e `JAVA_HOME` apontam para Eclipse Temurin 21.0.13.1. O SDK Gradle do cliente usethatscreen requer toolchain major 17. |
| Android SDK | Ausente nos caminhos padrão consultados. `ANDROID_HOME` e `ANDROID_SDK_ROOT` não foram definidos, e `%LOCALAPPDATA%\Android\Sdk` não existe. O cliente Android de referência declara `compileSdk=36`. |
| Android SDK Platform-Tools | Disponível no PATH, versão `37.0.3-16887417`, reportando ADB `1.0.41`. A instalação isolada de Platform-Tools não fornece a plataforma de compilação Android. |

Para compilar o cliente da próxima fase, será necessário disponibilizar um JDK 17, configurar um SDK com Android API 36 e resolver as demais dependências da toolchain a partir do manifesto Gradle. Para ensaios USB, preparar um Android autorizado para depuração USB e a interface USB compatível com o aparelho. Nenhuma ferramenta foi instalada nesta fase. [Manifesto Gradle de referência](https://github.com/efekurucay/usethatscreen/blob/efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b/android/app/build.gradle.kts), [Android Gradle Plugin](https://developer.android.com/build/releases/about-agp), [ADB](https://developer.android.com/tools/adb).
