import { defineConfig } from 'vite';

export default defineConfig({
  build: {
    outDir: '../GalleFort.Api/wwwroot',
    // This directory contains only generated website files.
    emptyOutDir: true,
  },
});
