import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'
import { defineConfig, loadEnv } from 'vite'

// https://vite.dev/config/
export default defineConfig(({ mode }) => {
  // Reads .env (and .env.local). The '' prefix loads every name, not only VITE_ ones,
  // so API_PROXY_TARGET is available here without being exposed to the browser.
  const env = loadEnv(mode, process.cwd(), '')
  const apiTarget = env.API_PROXY_TARGET || 'https://localhost:7227'

  return {
    plugins: [react(), tailwindcss()],
    server: {
      // Forward API calls to the ASP.NET Core app so the browser sees one origin and the
      // SameSite auth cookie works in development.
      proxy: {
        '/api': {
          target: apiTarget,
          changeOrigin: true,
          secure: false, // the local dev certificate is self-signed
        },
        // The SignalR hub (live notifications). ws: true forwards the WebSocket upgrade too,
        // so the long-lived connection also goes through the same origin and carries the cookie.
        '/hubs': {
          target: apiTarget,
          changeOrigin: true,
          secure: false,
          ws: true,
        },
      },
    },
  }
})
