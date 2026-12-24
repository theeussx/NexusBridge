import { DOCS, SITE } from "../config/site";

/** Conteúdo editorial separado dos componentes visuais.
 *  Strings com <strong> são HTML confiável do próprio repositório
 *  e renderizadas com set:html nos componentes. */

export type Accent = "screen" | "extend" | "camera" | "mic";
export type IconKey =
  | "screen" | "extend" | "mic" | "camera" | "phone" | "windows"
  | "sound" | "download" | "archive" | "check" | "play" | "usb"
  | "terminal" | "android" | "grid" | "history" | "shield";

/* ---------- Recursos ---------- */
export interface Feature {
  accent: Accent;
  number: string;
  eyebrow: string;
  title: string;
  description: string;
  requirements: string[];
  image: string;
  guideUrl?: string;
  guideLabel?: string;
  noteChip?: string;
}

export const FEATURES: Feature[] = [
  {
    accent: "screen",
    number: "01",
    eyebrow: "Tela",
    title: "Veja seu Windows no Android.",
    description:
      "Veja a área de trabalho do Windows no Android e ajuste o enquadramento da imagem. No cliente Android, escolha preservar o quadro inteiro, preencher a tela com recorte ou esticar a imagem às proporções do aparelho.",
    requirements: [
      "Android 7.1 ou superior",
      "Cliente Nexus Bridge instalado e aberto no telefone",
      "Cabo USB de dados e depuração autorizada",
    ],
    image: "/assets/feature-tela.svg",
    guideUrl: DOCS.androidClient,
    guideLabel: "Guia do cliente Android",
  },
  {
    accent: "extend",
    number: "02",
    eyebrow: "Monitor estendido",
    title: "Amplie sua área de trabalho.",
    description:
      "Amplie sua área de trabalho usando o telefone como uma tela adicional. A saída virtual MttVDD é configurada para estender o vídeo no Windows, e a imagem atravessa a borda da tela principal para o Android.",
    requirements: [
      "Todos os requisitos da tela espelhada",
      "Virtual Display Driver (MttVDD) instalado separadamente",
      "Configuração de saída virtual para estender no Windows",
    ],
    image: "/assets/feature-estendido.svg",
    guideUrl: DOCS.displayEngine,
    guideLabel: "Como funciona a tela estendida",
  },
  {
    accent: "camera",
    number: "03",
    eyebrow: "Câmera do Android",
    title: "Sua câmera Android no Windows.",
    description:
      "Use a câmera frontal ou traseira do celular em aplicativos Windows compatíveis. A lente é selecionada no painel do Nexus Bridge antes de ativar a captura, e o vídeo aparece como câmera DirectShow no aplicativo consumidor.",
    requirements: [
      "Android 12 ou superior",
      "Filtro Nexus Bridge Camera (DirectShow x64), instalado à parte",
      "Aplicativo Windows compatível com DirectShow x64",
    ],
    image: "/assets/feature-camera.svg",
    guideUrl: DOCS.camera,
    guideLabel: "Guia de configuração da câmera",
    noteChip: "DLL fora do ZIP desta prévia",
  },
  {
    accent: "mic",
    number: "04",
    eyebrow: "Microfone do Android",
    title: "Use seu telefone como microfone.",
    description:
      "Capture o áudio do telefone e encaminhe-o para aplicativos do Windows. O painel mostra o nível de entrada e permite ajustar o ganho; no aplicativo que recebe o áudio, selecione <strong>CABLE Output</strong> como fonte.",
    requirements: [
      "Android 11 ou superior",
      "VB-CABLE instalado separadamente",
      "CABLE Output selecionado no aplicativo consumidor",
    ],
    image: "/assets/feature-microfone.svg",
    guideUrl: DOCS.microphone,
    guideLabel: "Guia do microfone VB-CABLE",
  },
];

/* ---------- Como funciona a conexão ---------- */
export interface FlowStep {
  icon: IconKey;
  title: string;
  text: string; // HTML confiável (permite <strong>)
}

export const FLOW_STEPS: FlowStep[] = [
  {
    icon: "phone",
    title: "Conecte o Android",
    text: "Use um cabo USB de dados e mantenha o telefone desbloqueado.",
  },
  {
    icon: "usb",
    title: "Detecte por USB",
    text: "Clique em <strong>Detectar USB</strong>. O ADB pode ser necessário para localizar o aparelho.",
  },
  {
    icon: "check",
    title: "Autorize e conecte",
    text: "Autorize a depuração USB no Android, selecione o dispositivo e clique em <strong>Conectar</strong>. Se houver código de pareamento, compare-o nos dois aparelhos.",
  },
  {
    icon: "play",
    title: "Selecione o recurso",
    text: "Inicie a tela, o monitor estendido, a câmera ou o microfone. Eles permanecem desligados até você ativá-los.",
  },
  {
    icon: "windows",
    title: "Use no Windows",
    text: "Abra o aplicativo consumidor e selecione o recurso — por exemplo, <strong>CABLE Output</strong> para o microfone ou <strong>Nexus Bridge Camera</strong> para a câmera.",
  },
];

/* ---------- Instalação ---------- */
export interface InstallStep {
  icon: IconKey;
  title: string;
  text: string; // HTML confiável
  link?: { label: string; href: string; external?: boolean };
}

export const INSTALL_STEPS: InstallStep[] = [
  {
    icon: "download",
    title: "Baixe o pacote Windows",
    text: 'Use o ZIP portátil para Windows x64, na <a class="text-link-inline" href="#download">seção de download</a>.',
  },
  {
    icon: "phone",
    title: "Instale e abra o cliente Android",
    text: "Instale o APK de teste e abra o Nexus Bridge no celular.",
    link: { label: "Baixar APK", href: SITE.downloadAndroidUrl },
  },
  {
    icon: "archive",
    title: "Extraia o ZIP completo",
    text: "Extraia tudo antes de abrir o <code>NexusBridge.exe</code> na pasta extraída. Os motores e o runtime acompanham o executável.",
  },
  {
    icon: "usb",
    title: "Conecte o Android por USB",
    text: "Use um cabo de dados — cabos apenas de carga não estabelecem conexão — e mantenha o Android desbloqueado.",
  },
  {
    icon: "check",
    title: "Autorize e detecte o USB",
    text: "Autorize a depuração USB no Android e clique em <strong>Detectar USB</strong> no painel.",
  },
  {
    icon: "play",
    title: "Conecte e inicie o recurso",
    text: "Selecione o dispositivo, clique em <strong>Conectar</strong> e inicie o recurso desejado no painel.",
  },
];

/* ---------- Configuração por recurso (abas) ---------- */
export interface SetupRouteNode {
  icon: IconKey;
  label: string;
}

export interface SetupPanel {
  id: string;
  tabId: string;
  accent: Accent;
  tabLabel: string;
  tabIcon: IconKey;
  title: string;
  intro: string;
  requirements: string[]; // HTML confiável
  guideUrl: string;
  guideLabel: string;
  route: [SetupRouteNode, SetupRouteNode];
}

export const SETUP_PANELS: SetupPanel[] = [
  {
    id: "setup-screen",
    tabId: "tab-screen",
    accent: "screen",
    tabLabel: "Tela espelhada",
    tabIcon: "screen",
    title: "Tela espelhada",
    intro: "O modo base do Nexus Bridge: a área de trabalho do Windows no Android, com ajuste de enquadramento no cliente.",
    requirements: [
      "Android 7.1 ou superior",
      "Cliente Nexus Bridge instalado e aberto no telefone",
      "Cabo USB de dados",
      "Depuração USB autorizada (ADB)",
    ],
    guideUrl: DOCS.androidClient,
    guideLabel: "Abrir guia do cliente Android",
    route: [
      { icon: "screen", label: "Tela do Windows" },
      { icon: "phone", label: "Cliente Android" },
    ],
  },
  {
    id: "setup-extend",
    tabId: "tab-extend",
    accent: "extend",
    tabLabel: "Monitor estendido",
    tabIcon: "extend",
    title: "Monitor estendido",
    intro: "O telefone vira uma segunda tela contínua. Exige uma saída virtual ativa no Windows.",
    requirements: [
      "Requisitos da tela espelhada",
      "Driver MttVDD instalado separadamente",
      "Saída virtual configurada para estender no Windows",
      "Opção <strong>Espelhar a tela do PC</strong> desmarcada no Android",
    ],
    guideUrl: DOCS.displayEngine,
    guideLabel: "Abrir guia da tela estendida",
    route: [
      { icon: "windows", label: "Saída MttVDD" },
      { icon: "extend", label: "Segunda tela" },
    ],
  },
  {
    id: "setup-mic",
    tabId: "tab-mic",
    accent: "mic",
    tabLabel: "Microfone",
    tabIcon: "mic",
    title: "Microfone",
    intro: "O áudio do telefone chega ao Windows como entrada virtual, para ser escolhido no aplicativo de áudio ou chamada.",
    requirements: [
      "Android 11 ou superior",
      "VB-CABLE instalado separadamente",
      "<strong>CABLE Output</strong> selecionado como entrada no aplicativo consumidor",
    ],
    guideUrl: DOCS.microphone,
    guideLabel: "Abrir guia do microfone",
    route: [
      { icon: "mic", label: "Microfone Android" },
      { icon: "sound", label: "CABLE Output" },
    ],
  },
  {
    id: "setup-camera",
    tabId: "tab-camera",
    accent: "camera",
    tabLabel: "Câmera",
    tabIcon: "camera",
    title: "Câmera",
    intro: "A câmera do telefone aparece como câmera virtual DirectShow nos aplicativos Windows compatíveis.",
    requirements: [
      "Android 12 ou superior",
      "Filtro Nexus Bridge Camera instalado separadamente",
      "Aplicativo compatível com DirectShow x64",
      "Preparação e registro manual da DLL — ela fica fora do ZIP desta prévia",
    ],
    guideUrl: DOCS.camera,
    guideLabel: "Abrir guia da câmera",
    route: [
      { icon: "camera", label: "Câmera do Android" },
      { icon: "windows", label: "DirectShow x64" },
    ],
  },
];

/* ---------- Compatibilidade ---------- */
export interface CompatRow {
  icon: IconKey;
  resource: string;
  requirements: string;
}

export const COMPAT_ROWS: CompatRow[] = [
  { icon: "screen", resource: "Tela", requirements: "Android 7.1+" },
  { icon: "mic", resource: "Microfone", requirements: "Android 11+ e VB-CABLE" },
  { icon: "camera", resource: "Câmera", requirements: "Android 12+ e filtro DirectShow" },
  { icon: "extend", resource: "Monitor estendido", requirements: "MttVDD" },
];

/* ---------- Documentação ---------- */
export interface DocItem {
  icon: IconKey;
  title: string;
  description: string;
  url: string;
}

export const DOC_ITEMS: DocItem[] = [
  { icon: "terminal", title: "Instalação e diagnóstico", description: "Conexão USB, ADB e solução de problemas.", url: DOCS.gettingStarted },
  { icon: "android", title: "Cliente Android", description: "APK, ajuste da imagem e modos de tela.", url: DOCS.androidClient },
  { icon: "camera", title: "Câmera DirectShow", description: "Prepare e registre o filtro para Windows x64.", url: DOCS.camera },
  { icon: "mic", title: "Microfone VB-CABLE", description: "Configure a entrada de áudio no Windows.", url: DOCS.microphone },
  { icon: "grid", title: "Matriz de compatibilidade", description: "Consulte os requisitos e a validação por recurso.", url: DOCS.compatibilityMatrix },
  { icon: "history", title: "Histórico de versões", description: "Acompanhe as mudanças da prévia.", url: DOCS.changelog },
  { icon: "shield", title: "Avisos de terceiros", description: "Veja os componentes distribuídos e suas licenças.", url: DOCS.thirdPartyNotices },
];
