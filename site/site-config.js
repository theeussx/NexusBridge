/* Configuração central do site do Nexus Bridge.
   Para publicar uma nova prévia, atualize versão e URLs aqui.
   Os elementos marcados com data-link / data-version no HTML
   recebem estes valores via site.js; sem JavaScript, os hrefs
   padrão do HTML apontam para a página da release. */
window.NEXUS_SITE_CONFIG = {
  version: "v0.3.2-preview",
  androidVersion: "0.3.1",
  releaseTagUrl: "https://github.com/theeussx/NexusBridge/releases/tag/v0.3.2-preview",
  downloadWindowsUrl: "https://github.com/theeussx/NexusBridge/releases/download/v0.3.2-preview/NexusBridge-Windows-x64-preview.zip",
  downloadAndroidUrl: "https://github.com/theeussx/NexusBridge/releases/download/v0.3.2-preview/NexusBridge-Android-0.3.1-debug.apk",
  sha256WindowsUrl: "https://github.com/theeussx/NexusBridge/releases/download/v0.3.2-preview/NexusBridge-Windows-x64-preview.zip.sha256",
  sha256AndroidUrl: "https://github.com/theeussx/NexusBridge/releases/download/v0.3.2-preview/NexusBridge-Android-0.3.1-debug.apk.sha256"
};
