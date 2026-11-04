import fs from 'node:fs/promises'
import path from 'node:path'
import vm from 'node:vm'
import { fileURLToPath } from 'node:url'
import { webcrypto } from 'node:crypto'

const projectRoot = fileURLToPath(new URL('../../', import.meta.url))

// Execute the app's actual ES modules with isolated browser globals. No source rewriting.
export async function createApiHarness(options = {}) {
  const storage = new Map(Object.entries(options.storage || {}))
  const records = []
  const replies = []
  const env = { BASE_URL: '/', VITE_USE_MOCK: 'true', ...options.env }
  const localStorage = {
    getItem: (key) => storage.get(key) ?? null,
    setItem: (key, value) => storage.set(key, String(value)),
    removeItem: (key) => storage.delete(key),
    clear: () => storage.clear(),
  }
  const fetch = async (url, init = {}) => {
    records.push({ url, ...init })
    const reply = replies.shift()
    if (!reply) throw new Error(`No response fixture for ${url}`)
    if (reply.error) throw reply.error
    const status = reply.status ?? 200
    return {
      status, ok: status >= 200 && status < 300,
      headers: new Headers(reply.headers || { 'Content-Type': 'application/json' }),
      text: async () => {
        if (reply.textError) throw reply.textError
        return 'raw' in reply ? reply.raw : JSON.stringify(reply.data)
      },
    }
  }
  const context = vm.createContext({
    console, structuredClone, Date, Math, URL, URLSearchParams, crypto: webcrypto,
    Headers, AbortController, location: { origin: 'https://example.test' },
    localStorage, fetch,
    setTimeout: options.realTimers ? setTimeout : (fn) => { fn(); return 0 },
    clearTimeout,
    ...options.globals,
  })
  const modules = new Map()
  async function resolve(filename) {
    let target = path.resolve(filename)
    const candidates = path.extname(target) ? [target] : [target + '.js', path.join(target, 'index.js')]
    for (const candidate of candidates) {
      if (modules.has(candidate)) return modules.get(candidate)
      try {
        const source = await fs.readFile(candidate, 'utf8')
        const module = new vm.SourceTextModule(source, {
          context, identifier: candidate, initializeImportMeta: (meta) => { meta.env = env },
        })
        modules.set(candidate, module)
        return module
      } catch (error) {
        if (error.code !== 'ENOENT') throw error
      }
    }
    throw new Error(`Cannot resolve ${filename}`)
  }
  async function load(relativePath) {
    const module = await resolve(path.resolve(projectRoot, relativePath))
    if (module.status === 'unlinked') {
      await module.link((specifier, owner) => resolve(path.resolve(path.dirname(owner.identifier), specifier)))
    }
    if (module.status === 'linked') await module.evaluate()
    return module.namespace
  }
  return { load, storage, records, replies, context, env, localStorage }
}

export const plain = (value) => JSON.parse(JSON.stringify(value))
