import { defineConfig } from 'vite';

// relative base so the built site works from any folder (GitHub Pages sub path, local file server)
export default defineConfig({
  base: './',
  build: { outDir: 'dist', emptyOutDir: true, chunkSizeWarningLimit: 800 },
});
