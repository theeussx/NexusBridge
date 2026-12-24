/* Aplica a configuração central (site-config.js): URLs de download
   e versão exibida. Sem este script, os hrefs padrão do HTML
   apontam para a página da release no GitHub. */
const siteConfig = window.NEXUS_SITE_CONFIG;
if (siteConfig) {
  const linkMap = {
    "download-windows": siteConfig.downloadWindowsUrl,
    "download-android": siteConfig.downloadAndroidUrl,
    "release": siteConfig.releaseTagUrl,
    "sha256-windows": siteConfig.sha256WindowsUrl,
    "sha256-android": siteConfig.sha256AndroidUrl
  };
  document.querySelectorAll("[data-link]").forEach((el) => {
    const url = linkMap[el.dataset.link];
    if (url) el.href = url;
  });
  document.querySelectorAll("[data-version]").forEach((el) => {
    el.textContent = siteConfig.version;
  });
}

const header = document.querySelector(".site-header");
const menu = document.querySelector(".menu-toggle");
const nav = document.querySelector(".site-nav");
const mobile = matchMedia("(max-width: 899px)");
const navItems = [...nav.querySelectorAll('a[href^="#"]')].map((link) => ({
  link,
  section: document.getElementById(link.hash.slice(1)),
}));

function setMenu(open) {
  menu.setAttribute("aria-expanded", String(open));
  menu.setAttribute("aria-label", open ? "Fechar menu" : "Abrir menu");
}

function menuIsOpen() {
  return menu.getAttribute("aria-expanded") === "true";
}

header.classList.add("menu-enhanced");
menu.hidden = false;
menu.addEventListener("click", () => setMenu(!menuIsOpen()));
mobile.addEventListener("change", ({ matches }) => {
  if (matches && nav.contains(document.activeElement)) {
    setMenu(true);
    return;
  }
  if (!matches && document.activeElement === menu) {
    navItems[0].link.focus();
  }
  setMenu(false);
});

document.addEventListener("keydown", (event) => {
  if (event.key === "Escape" && menuIsOpen()) {
    setMenu(false);
    menu.focus();
  }
});

document.addEventListener("click", (event) => {
  if (menuIsOpen() && !header.contains(event.target)) {
    setMenu(false);
    if (nav.contains(document.activeElement)) menu.focus();
  }
});

document.addEventListener("focusin", (event) => {
  if (menuIsOpen() && !header.contains(event.target)) setMenu(false);
});

for (const { link, section } of navItems) {
  link.addEventListener("click", () => {
    if (!mobile.matches) return;
    setMenu(false);
    section.tabIndex = -1;
    section.focus({ preventScroll: true });
  });
}

let activeSection;
let scrollFrame;

function updateNavigation() {
  const threshold = header.offsetHeight + 32;
  let current;

  for (const item of navItems) {
    if (item.section.getBoundingClientRect().top > threshold) break;
    current = item;
  }

  if (current !== activeSection) {
    activeSection?.link.removeAttribute("aria-current");
    current?.link.setAttribute("aria-current", "location");
    activeSection = current;
  }
  scrollFrame = undefined;
}

function scheduleNavigation() {
  if (scrollFrame === undefined) scrollFrame = requestAnimationFrame(updateNavigation);
}

addEventListener("scroll", scheduleNavigation, { passive: true });
addEventListener("resize", scheduleNavigation);

for (const setup of document.querySelectorAll("[data-tabs]")) {
  const list = setup.querySelector("[data-tab-list]");
  const tabs = [...list.querySelectorAll("[data-tab]")];
  const panels = tabs.map((tab) => document.getElementById(tab.getAttribute("aria-controls")));
  let selected = 0;

  function selectTab(index, focus = false) {
    selected = index;
    tabs.forEach((tab, position) => {
      const active = position === index;
      tab.setAttribute("aria-selected", String(active));
      tab.tabIndex = active ? 0 : -1;
      panels[position].hidden = !active;
    });
    if (focus) tabs[index].focus();
    scheduleNavigation();
  }

  list.setAttribute("role", "tablist");
  list.setAttribute("aria-label", "Requisitos por recurso");
  tabs.forEach((tab, index) => {
    tab.setAttribute("role", "tab");
    tab.addEventListener("click", () => selectTab(index));
    panels[index].setAttribute("role", "tabpanel");
    panels[index].setAttribute("aria-labelledby", tab.id);
    panels[index].tabIndex = 0;
  });

  list.addEventListener("keydown", (event) => {
    let next;
    switch (event.key) {
      case "ArrowRight": next = (selected + 1) % tabs.length; break;
      case "ArrowLeft": next = (selected - 1 + tabs.length) % tabs.length; break;
      case "Home": next = 0; break;
      case "End": next = tabs.length - 1; break;
      default: return;
    }
    event.preventDefault();
    selectTab(next, true);
  });

  selectTab(0);
  setup.dataset.enhanced = "";
  list.hidden = false;
}

if ("IntersectionObserver" in window && !matchMedia("(prefers-reduced-motion: reduce)").matches) {
  const reveal = new IntersectionObserver((entries, observer) => {
    for (const { isIntersecting, target } of entries) {
      if (!isIntersecting) continue;
      target.classList.add("in-view");
      observer.unobserve(target);
    }
  }, { threshold: 0.12 });

  document.querySelectorAll("[data-reveal]").forEach((element) => reveal.observe(element));
}

scheduleNavigation();
document.fonts.ready.then(scheduleNavigation);
