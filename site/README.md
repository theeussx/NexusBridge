# Landing page do Nexus Bridge

Sirva esta pasta com qualquer servidor estático. Na raiz do repositório, execute:

```powershell
python -m http.server 8080 --bind 127.0.0.1 --directory site
```

Abra <http://127.0.0.1:8080>. A página pode ser hospedada na raiz de um domínio ou em um subdiretório. Os guias são documentos Markdown da branch da prévia. Os botões de download apontam para o ZIP Windows x64 e o APK de teste publicados na release correspondente.

## Publicação na Vercel

1. Importe o repositório GitHub `theeussx/NexusBridge` em um projeto da Vercel.
2. Mantenha o campo **Root Directory** na raiz do repositório (`.`) para que a Vercel encontre o `vercel.json`.
3. Use a branch `main` como **Production Branch** e faça o deploy.

O `vercel.json` seleciona o preset **Other**, pula a instalação de dependências e o build, e publica `site/` na raiz da URL. A integração com o GitHub publica as novas alterações da `main` automaticamente.

Ao definir o domínio público da landing page, acrescente a URL canônica e `og:url` no `index.html`. A imagem Open Graph atual usa o símbolo do produto no repositório público.

Inter e Space Grotesk são distribuídas sob a SIL Open Font License. Os avisos acompanham as fontes em `assets/`.
