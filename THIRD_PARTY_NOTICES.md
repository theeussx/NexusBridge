# Avisos de terceiros

O Nexus Bridge coordena componentes distribuídos como processos independentes. Preserve os avisos que acompanham cada pacote e consulte a auditoria para o escopo exato.

| Componente | Revisão e licença | Avisos e distribuição |
| --- | --- | --- |
| Use That Screen | `efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b`, MIT, Yahya Efe Kuruçay | CLI compilada com a adaptação Nexus e APK com personalização visual. O aviso MIT acompanha a CLI e o APK inclui `assets/licenses/UseThatScreen-MIT.txt`. [Licença](workers/usethatscreen/LICENSE) |
| Plugcam | `7443fd4cdd13c04221c9e6563748df08b02dddee`, Apache-2.0 | São usados módulos do pipeline de captura e áudio. O build exporta os fontes da revisão fixada e aplica as adaptações do Nexus. [Licença](workers/plugcam/licenses/Plugcam-LICENSE.txt) |
| scrcpy-server | `4.1`, Apache-2.0 | A origem e o SHA-256 do servidor distribuído são verificados no build e no pacote Windows. [Licença](workers/plugcam/licenses/scrcpy-LICENSE.txt) |
| Softcam / DirectShow | Softcam, MIT, com base classes que têm avisos Microsoft | A licença MIT do Softcam acompanha o código. O filtro `NexusCamera.dll` é omitido do pacote candidato público enquanto se revisam os arquivos derivados da base DirectShow. [Licença Softcam](workers/plugcam/licenses/Softcam-LICENSE.txt) |
| .NET, WPF e Google.Protobuf | MIT e BSD-3-Clause, conforme o componente | A publicação copia os arquivos aplicáveis da distribuição .NET e o aviso do Google.Protobuf para a pasta `licenses`. [Google.Protobuf](docs/licenses/Google.Protobuf-LICENSE.txt) |
| Dependências Rust | Licenças individuais no inventário Cargo | Cada motor leva `licenses/cargo-dependencies.tsv`, `Cargo.lock` e os textos recuperados dos pacotes Cargo ou das respectivas revisões. O inventário inclui dependências de build e teste, além das de execução. [Origem dos avisos complementares](docs/licenses/cargo/PINNED_SOURCES.md) |
| Platform-Tools, MttVDD e VB-CABLE | Termos próprios dos fornecedores | Obtidos diretamente nas fontes oficiais quando a função correspondente precisar. [Instalação e pré-requisitos](docs/GETTING_STARTED.md) |

O DDisplay foi consultado como referência técnica. O Nexus não incorpora seus componentes. Veja a [auditoria detalhada](docs/architecture/LICENSE_AUDIT.md) e os [critérios da publicação](docs/PUBLIC_RELEASE.md).
