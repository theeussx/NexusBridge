import { defineConfig } from "astro/config";
import tailwindcss from "@tailwindcss/vite";

// Site estático do Nexus Bridge.
// TODO: ao definir o domínio público, adicionar `site: "https://SEU-DOMINIO"`
// aqui para ativar canonical/og:url automáticos (ver src/config/site.ts).
export default defineConfig({
  vite: {
    plugins: [tailwindcss()],
  },
});
