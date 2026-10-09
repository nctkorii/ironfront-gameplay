import { defineConfig } from 'vite';
import preact from '@preact/preset-vite';

export default defineConfig({
  base: './',
  plugins: [preact()],
  worker: { format: 'es' },
  // (NO_HMR=1 for the browser tests: no hot reload, and no reload when the dev server's socket is slow to answer)
  server: { port: 5173, hmr: process.env.NO_HMR ? false : undefined },
  build: { target: 'es2022', chunkSizeWarningLimit: 4000 },
});
