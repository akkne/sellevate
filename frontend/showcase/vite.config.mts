import { fileURLToPath } from "node:url";
import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import { narration } from "./narration";

const here = (path: string) => fileURLToPath(new URL(path, import.meta.url));

export default defineConfig(({ mode }) => ({
    root: here("./"),
    envDir: false,
    publicDir: here("../public"),
    resolve: { alias: { "@": here("../") } },
    plugins: [react(), narration(mode === "narration")],
    build: { outDir: here("../../.local-run/demo"), emptyOutDir: true, assetsInlineLimit: 0 },
}));
