import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import path from "path";
import { fileURLToPath } from "url";

// The setup wizard (src/hosts/Sentium.Setup): a second entry of this package that shares the design system and UI
// kit but none of the portal's routes. For `pnpm dev:setup`, run Sentium.Setup on :5299 (SETUP_API_TARGET).
const apiTarget = process.env.SETUP_API_TARGET ?? "http://localhost:5299";

export default defineConfig({
  root: fileURLToPath(new URL("./src/setup", import.meta.url)),
  publicDir: fileURLToPath(new URL("./public", import.meta.url)),
  plugins: [react({ compiler: true })],
  resolve: {
    alias: {
      "@": fileURLToPath(new URL("./src", import.meta.url)),
    },
  },
  css: {
    transformer: "lightningcss",
  },
  server: {
    port: 5174,
    proxy: { "/api": { target: apiTarget, changeOrigin: true } },
  },
  build: {
    outDir: path.resolve(import.meta.dirname, "../../hosts/Sentium.Setup/wwwroot"),
    emptyOutDir: true,
    // Fonts stay separate files: the wizard's Content-Security-Policy allows its own origin, not data: URIs.
    assetsInlineLimit: (file) => (/\.woff2?$/.test(file) ? false : undefined),
  },
});
