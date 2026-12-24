# Landing page do Nexus Bridge

Site institucional em **Astro 5 + TypeScript + Tailwind CSS v4 + Lucide**, gerado como site estático (zero JavaScript por padrão; um único script inline para menu, scrollspy, abas e revelação de seções).

## Desenvolvimento

Na raiz do repositório:

```powershell
npm --prefix site install
npm --prefix site run dev      # http://localhost:4321
npm --prefix site run build    # gera site/dist
npm --prefix site run check    # type-check (tsc) dos arquivos TS
```

Os guias linkados são documentos Markdown da branch da prévia. Os botões de download apontam para o ZIP Windows x64 e o APK de teste publicados na release.

## Estrutura

| Caminho | Papel |
| --- | --- |
| `src/config/site.ts` | **Fonte única da versão e das URLs** (download, release, GitHub, documentação). Publicar nova prévia = editar este arquivo. `siteUrl` vazio omite canonical/og:url até o domínio público ser definido. |
| `src/data/content.ts` | Conteúdo editorial separado dos componentes: recursos, fluxo de conexão, instalação, abas de configuração, compatibilidade e documentação. |
| `src/layouts/BaseLayout.astro` | `<head>` (SEO, Open Graph, JSON-LD), fontes, header/footer e o script de interações. |
| `src/components/` | Seções da página: `Header`, `Hero`, `Overview`, `FeatureSection`, `SoftwarePreview`, `ConnectionFlow`, `InstallationSteps`, `SetupTabs`, `CompatibilityTable`, `DownloadSection`, `PreviewNotice`, `DocsSection`, `FinalCta`, `Footer` (+ ícones próprios em `icons/`). |
| `src/styles/global.css` | Tokens do design system (tema Tailwind v4) e CSS dos widgets complexos (mock do painel, diagramas de rota, abas, menu mobile). |
| `src/scripts/site.ts` | Menu mobile acessível, scrollspy, abas com teclado e revelação por scroll. Progressive enhancement: sem JS a página fica completa e funcional. |
| `public/` | Assets servidos como estão: ilustrações SVG, fontes, `og-image.png` (1200×630), `robots.txt` e `sitemap.xml`. |

As ilustrações do painel e dos recursos são representações conceituais com dados de exemplo, identificadas como tal no texto — não são capturas de tela do aplicativo.

## Publicação na Vercel

O `vercel.json` da raiz já está configurado (framework Astro): instala com `npm --prefix site install`, compila com `npm --prefix site run build` e publica `site/dist`. Basta importar o repositório GitHub `theeussx/NexusBridge` mantendo o **Root Directory** na raiz (`.`) e a branch `main` como **Production Branch**; a integração com o GitHub publica as alterações automaticamente.

## Pendências ao definir o domínio público

1. Preencher `siteUrl` em `src/config/site.ts` (ativa canonical/og:url automaticamente).
2. Trocar `SEU-DOMINIO` em `public/sitemap.xml` pelo domínio final e descomentar a linha `Sitemap:` em `public/robots.txt`.

Inter e Space Grotesk são distribuídas sob a SIL Open Font License. Os avisos acompanham as fontes em `public/assets/`.

> Nota de ambiente: `@astrojs/check` (diagnóstico de templates `.astro`) apresenta incompatibilidade com a versão do compilador resolvida neste ambiente; o script `check` usa `tsc --noEmit`, que valida todos os arquivos TypeScript do projeto. O build de produção (`astro build`) valida os templates na geração.
