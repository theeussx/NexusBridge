# Contribuir com o Nexus Bridge

1. Leia o [guia de instalação](docs/GETTING_STARTED.md) e a [arquitetura atual](docs/handoff/ARCHITECTURE.md).
2. Compile com .NET 10, Rust MSVC x64 e as ferramentas Android descritas no [guia de empacotamento](docs/RELEASE_PACKAGING.md). Use os commits fixados das referências em clones locais separados.
3. Rode `dotnet build NexusBridge.slnx -c Release` e `dotnet test NexusBridge.slnx -c Release --no-build`. Para alterações de mídia, rode também a suíte do motor e registre os cenários físicos efetivamente verificados.
4. Abra uma mudança focada, explicando o comportamento, como foi testado e as dependências opcionais. Comandos ADB e alterações de topologia devem permanecer sob o controle da sessão. Instalações de drivers são ações explícitas.

Mantenha binários de build, chaves de assinatura, configurações locais, seriais e logs pessoais fora da árvore compartilhada. Ao adaptar código externo, preserve os avisos, a licença e a procedência da revisão. [Avisos de terceiros](THIRD_PARTY_NOTICES.md)
