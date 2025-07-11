import { defineConfig } from 'vite';
import path from 'path';
import react from '@vitejs/plugin-react';

export default defineConfig({
  root: 'Client', // Vite source lives here
  plugins: [react()],
  build: {
    outDir: './wwwroot', // Output to wwwroot
    emptyOutDir: false, // Do not empty wwwroot
  },
  server: {
    port: 5173,
    proxy: {
      '/transpile': 'http://localhost:5185' // Proxy API requests to .NET backend
    }
  },
  resolve: {
    alias: {
      '@': path.resolve(__dirname, 'Client')
    }
  },
});