/**
 * Interações do site: menu mobile, scrollspy, abas de configuração
 * e revelação progressiva de seções.
 * Sem dependências — o site funciona sem este script (progressive enhancement).
 */

export {};

const header = document.querySelector<HTMLElement>(".site-header");
const menu = document.querySelector<HTMLButtonElement>(".menu-toggle");
const nav = document.querySelector<HTMLElement>(".site-nav");

if (header && menu && nav) {
  const mobile = matchMedia("(max-width: 899px)");
  const navItems = [...nav.querySelectorAll<HTMLAnchorElement>('a[href^="#"]')].map((link) => ({
    link,
    section: document.getElementById(link.hash.slice(1)),
  }));

  const setMenu = (open: boolean) => {
    menu.setAttribute("aria-expanded", String(open));
    menu.setAttribute("aria-label", open ? "Fechar menu" : "Abrir menu");
  };
  const menuIsOpen = () => menu.getAttribute("aria-expanded") === "true";

  header.classList.add("menu-enhanced");
  menu.hidden = false;
  menu.addEventListener("click", () => setMenu(!menuIsOpen()));
  mobile.addEventListener("change", ({ matches }) => {
    if (matches && nav.contains(document.activeElement)) {
      setMenu(true);
      return;
    }
    if (!matches && document.activeElement === menu) {
      navItems[0]?.link.focus();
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
    if (menuIsOpen() && !header.contains(event.target as Node)) {
      setMenu(false);
      if (nav.contains(document.activeElement)) menu.focus();
    }
  });

  document.addEventListener("focusin", (event) => {
    if (menuIsOpen() && !header.contains(event.target as Node)) setMenu(false);
  });

  for (const { link, section } of navItems) {
    link.addEventListener("click", () => {
      if (!mobile.matches || !section) return;
      setMenu(false);
      section.tabIndex = -1;
      section.focus({ preventScroll: true });
    });
  }

  let activeSection: (typeof navItems)[number] | undefined;
  let scrollFrame: number | undefined;

  const updateNavigation = () => {
    const threshold = header.offsetHeight + 32;
    let current: (typeof navItems)[number] | undefined;

    for (const item of navItems) {
      if (!item.section || item.section.getBoundingClientRect().top > threshold) break;
      current = item;
    }

    if (current !== activeSection) {
      activeSection?.link.removeAttribute("aria-current");
      current?.link.setAttribute("aria-current", "location");
      activeSection = current;
    }
    scrollFrame = undefined;
  };

  const scheduleNavigation = () => {
    if (scrollFrame === undefined) scrollFrame = requestAnimationFrame(updateNavigation);
  };

  addEventListener("scroll", scheduleNavigation, { passive: true });
  addEventListener("resize", scheduleNavigation);
  scheduleNavigation();
  document.fonts.ready.then(scheduleNavigation);
}

/* Abas de configuração por recurso (com suporte a teclado). */
for (const setup of document.querySelectorAll<HTMLElement>("[data-tabs]")) {
  const list = setup.querySelector<HTMLElement>("[data-tab-list]");
  if (!list) continue;
  const tabs = [...list.querySelectorAll<HTMLButtonElement>("[data-tab]")];
  const panels = tabs.map((tab) => document.getElementById(tab.getAttribute("aria-controls") ?? ""));
  if (panels.some((p) => !p)) continue;
  let selected = 0;

  const selectTab = (index: number, focus = false) => {
    selected = index;
    tabs.forEach((tab, position) => {
      const active = position === index;
      tab.setAttribute("aria-selected", String(active));
      tab.tabIndex = active ? 0 : -1;
      panels[position]!.hidden = !active;
    });
    if (focus) tabs[index].focus();
  };

  list.setAttribute("role", "tablist");
  list.setAttribute("aria-label", "Requisitos por recurso");
  tabs.forEach((tab, index) => {
    tab.setAttribute("role", "tab");
    tab.addEventListener("click", () => selectTab(index));
    const panel = panels[index]!;
    panel.setAttribute("role", "tabpanel");
    panel.setAttribute("aria-labelledby", tab.id);
    panel.tabIndex = 0;
  });

  list.addEventListener("keydown", (event) => {
    let next: number | undefined;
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

/* Revelação progressiva (CSS cuida da animação; aqui só o gatilho). */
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
