# Landing page do Nexus Bridge

Sirva esta pasta com qualquer servidor estático. Na raiz do repositório, execute:

```powershell
python -m http.server 8080 --bind 127.0.0.1 --directory site
```

Abra <http://127.0.0.1:8080>. A página pode ser hospedada na raiz de um domínio ou em um subdiretório. Os guias são documentos Markdown da branch da prévia. Os botões de download apontam para o ZIP Windows x64 e o APK de teste publicados na release correspondente.

Ao definir o domínio público da landing page, acrescente a URL canônica e `og:url` no `index.html`. A imagem Open Graph atual usa o símbolo do produto no repositório público.

Inter e Space Grotesk são distribuídas sob a SIL Open Font License. Os avisos acompanham as fontes em `assets/`.
