import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// Сборка кладётся прямо в WebAPI/wwwroot, откуда её отдаёт .NET.
// В режиме разработки (npm run dev) запросы /api и /uploads уходят на запущенный API.
const apiUrl = process.env.ILMTOP_API_URL || "http://localhost:5267";

export default defineConfig({
  plugins: [react()],
  build: {
    outDir: "../WebAPI/wwwroot",
    emptyOutDir: true
  },
  server: {
    port: 5173,
    proxy: {
      "/api": apiUrl,
      "/uploads": apiUrl
    }
  }
});
