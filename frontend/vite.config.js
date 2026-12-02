import { defineConfig, loadEnv } from 'vite'
import react from '@vitejs/plugin-react'
import { resolve } from 'node:path'

// Dev: /api is proxied to the ASP.NET backend so cookies and CORS behave like production.
// Build into dist, then publish the generated files deliberately. Custom output
// directories are never emptied automatically; see README for ASP.NET deployment.
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '')
  const outDir = env.VITE_OUT_DIR || 'dist'
  const base = env.VITE_BASE || '/'
  if (!base.startsWith('/') || base.startsWith('//') || !base.endsWith('/')) {
    throw new Error('VITE_BASE must be a pathname starting and ending with /, for example /family/.')
  }
  return {
    plugins: [react()],
    base,
    build: {
      outDir,
      emptyOutDir: resolve(outDir) === resolve('dist'),
    },
    server: {
      port: 5173,
      strictPort: true,
      proxy: {
        '/api': {
          target: env.BACKEND_URL || 'https://localhost:7180',
          changeOrigin: true,
          secure: false,
        },
      },
    },
  }
})
