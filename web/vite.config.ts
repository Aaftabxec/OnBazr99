import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig({
  plugins: [react()],
  // The project lives in OneDrive, which sometimes locks a file for a moment while it syncs (EBUSY).
  // That is harmless, so do not cover the page with an error box; the next save or a reload picks the file up.
  server: { hmr: { overlay: false }, proxy: { '/api': 'http://localhost:5175', '/sites': 'http://localhost:5175' } },
})
