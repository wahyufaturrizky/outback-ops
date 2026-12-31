/// <reference types="vitest/config" />
import { fileURLToPath, URL } from 'node:url'
import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'
import vuetify from 'vite-plugin-vuetify'
import { templateCompilerOptions } from '@tresjs/core'

// The dev server forwards API and SignalR calls to the .NET API, so the browser sees one origin.
const api = process.env.API_URL ?? 'http://localhost:5080'

export default defineConfig({
  plugins: [vue({ ...templateCompilerOptions }), vuetify({ autoImport: true })],
  resolve: { alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) } },
  server: {
    port: 5173,
    proxy: {
      '/api': api,
      '/hubs': { target: api, ws: true },
    },
  },
  build: {
    rollupOptions: {
      // auth-redirect.html is the page Microsoft sends the sign-in popup back to.
      input: { main: 'index.html', authRedirect: 'auth-redirect.html' },
      output: {
        manualChunks: {
          charts: ['echarts', 'vue-echarts'],
          map: ['maplibre-gl'],
          three: ['three'],
          tres: ['@tresjs/core'],
        },
      },
    },
    chunkSizeWarningLimit: 1200,
  },
  test: { environment: 'jsdom', server: { deps: { inline: ['vuetify'] } } },
})
