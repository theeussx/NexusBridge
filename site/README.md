# Landing page do Nexus Bridge

Site institucional estático (HTML/CSS/JS, sem framework e sem dependências de build). Serve esta pasta com qualquer servidor estático. Na raiz do repositório, execute:

```powershell
python -m http.server 8080 --bind 127.0.0.1 --directory site
```

Abra <http://127.0.0.1:8080>. A página pode ser hospedada na raiz de um domínio ou em um subdiretório. Os guias são documentos Markdown da branch da prévia. Os botões de download apontam para o ZIP Windows x64 e o APK de teste publicados na release correspondente.

## Estrutura

| Arquivo | Papel |
| --- | --- |
| `index.html` | Conteúdo: hero, visão geral, recursos, painel, instalação, configuração, compatibilidade, download, prévia técnica, documentação, CTA e rodapé. |
| `styles.css` | Design system (tokens de cor/tipografia/espaçamento) e estilos responsivos mobile-first. |
| `site.js` | Menu mobile, scrollspy, abas de configuração, revelação por scroll e aplicação da configuração central. |
| `site-config.js` | **Fonte única da versão e das URLs de download/release.** Ao publicar uma nova prévia, atualize versão e URLs aqui. Os elementos com `data-link`/`data-version` no HTML recebem os valores via `site.js`; sem JavaScript, os `href` padrão apontam para a página da release. |
| `assets/bridge.svg` | Ilustração do hero (PC com o painel + Android espelhado, cabo USB bidirecional). |
| `assets/feature-*.svg` | Diagramas individuais de tela, monitor estendido, câmera e microfone. |
| `assets/overview.svg` | Diagrama de comunicação Windows ⇄ Android da visão geral. |
| `assets/icons.svg` | Sprite de ícones (`<symbol>`), referenciados com `<use>`. |
| `assets/og-image.png` | Imagem Open Graph 1200×630. |
| `robots.txt`, `sitemap.xml` | SEO técnico (ver pendência abaixo). |

As ilustrações do painel e dos recursos são representações conceituais com dados de exemplo, identificadas como tal no texto — não são capturas de tela do aplicativo.

## Publicação na Vercel

1. Importe o repositório GitHub `theeussx/NexusBridge` em um projeto da Vercel.
2. Mantenha o campo **Root Directory** na raiz do repositório (`.`) para que a Vercel encontre o `vercel.json`.
3. Use a branch `main` como **Production Branch** e faça o deploy.

O `vercel.json` seleciona o preset **Other**, pula a instalação de dependências e o build, e publica `site/` na raiz da URL. A integração com o GitHub publica as novas alterações da `main` automaticamente.

## Pendências ao definir o domínio público

1. Descomentar e ajustar a canonical em `index.html` (marcada com `TODO`).
2. Trocar `SEU-DOMINIO` em `sitemap.xml` pelo domínio público e descomentar a linha `Sitemap:` em `robots.txt`.
3. Se o domínio for diferente da hospedagem padrão, tornar `og:image`/`twitter:image` absolutos com a URL pública final.

Inter e Space Grotesk são distribuídas sob a SIL Open Font License. Os avisos acompanham as fontes em `assets/`.
