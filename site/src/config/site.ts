/**
 * Configuração central do site do Nexus Bridge.
 *
 * Versão, URLs e navegação vivem aqui — publicar uma nova prévia
 * significa atualizar este arquivo (e mais nada).
 */
export const SITE = {
  name: "Nexus Bridge",
  tagline: "Seu Android como extensão do Windows",
  description:
    "Transforme seu Android em uma extensão do Windows. Utilize tela, monitor estendido, câmera e microfone por meio de uma conexão USB.",
  /** TODO: preencher com o domínio público (ex.: "https://nexusbridge.com.br")
   *  para ativar canonical/og:url. Vazio = omitidos do HTML. */
  siteUrl: "",
  version: "v0.3.2-preview",
  androidVersion: "0.3.1",
  githubUrl: "https://github.com/theeussx/NexusBridge",
  releaseUrl: "https://github.com/theeussx/NexusBridge/releases/tag/v0.3.2-preview",
  downloadWindowsUrl:
    "https://github.com/theeussx/NexusBridge/releases/download/v0.3.2-preview/NexusBridge-Windows-x64-preview.zip",
  downloadAndroidUrl:
    "https://github.com/theeussx/NexusBridge/releases/download/v0.3.2-preview/NexusBridge-Android-0.3.1-debug.apk",
  sha256WindowsUrl:
    "https://github.com/theeussx/NexusBridge/releases/download/v0.3.2-preview/NexusBridge-Windows-x64-preview.zip.sha256",
  sha256AndroidUrl:
    "https://github.com/theeussx/NexusBridge/releases/download/v0.3.2-preview/NexusBridge-Android-0.3.1-debug.apk.sha256",
  issuesUrl: "https://github.com/theeussx/NexusBridge/issues",
  windowsZipSize: "≈ 75,8 MB",
  androidApkSize: "≈ 7,0 MB",
  platformToolsUrl: "https://developer.android.com/tools/releases/platform-tools",
  validatedPlatform: "Windows 10 Pro 22H2 x64",
} as const;

/** Base dos documentos Markdown na branch da prévia pública. */
export const DOCS_BASE =
  "https://github.com/theeussx/NexusBridge/blob/release/preparacao-publica-0.3.2";

export const DOCS = {
  gettingStarted: `${DOCS_BASE}/docs/GETTING_STARTED.md`,
  androidClient: `${DOCS_BASE}/docs/ANDROID_CLIENT_SETUP.md`,
  camera: `${DOCS_BASE}/docs/CAMERA_SETUP.md`,
  microphone: `${DOCS_BASE}/docs/MICROPHONE_SETUP.md`,
  compatibilityMatrix: `${DOCS_BASE}/docs/architecture/COMPATIBILITY_MATRIX.md`,
  displayEngine: `${DOCS_BASE}/docs/architecture/DISPLAY_ENGINE_INTEGRATION.md`,
  changelog: `${DOCS_BASE}/CHANGELOG.md`,
  thirdPartyNotices: `${DOCS_BASE}/THIRD_PARTY_NOTICES.md`,
  contributing: `${DOCS_BASE}/CONTRIBUTING.md`,
  /** Commit fixado da release pública, para o escopo/limitações. */
  publicRelease:
    "https://github.com/theeussx/NexusBridge/blob/dbe1a4babccc2fd12b11b00d21d03e621f54ddf8/docs/PUBLIC_RELEASE.md",
} as const;

export const NAV_ITEMS = [
  { label: "Recursos", href: "#recursos" },
  { label: "Instalação", href: "#instalacao" },
  { label: "Compatibilidade", href: "#compatibilidade" },
  { label: "Documentação", href: "#documentacao" },
] as const;
