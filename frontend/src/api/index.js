// Single import point for pages. All adapters share authentication-expiry behavior.
import { mockApi } from './mock'
import { httpApi, tokenStore } from './http'
import { dotnetApi } from './dotnet'
import { createApiClient } from './session'
import { publishSessionChange } from './sessionSync'

const backend = import.meta.env.VITE_BACKEND || 'dotnet'
if (!['dotnet', 'http', 'mock'].includes(backend)) {
  throw new Error(`Unknown VITE_BACKEND value "${backend}". Expected "dotnet", "http", or "mock".`)
}
export const USE_MOCK = backend === 'mock'
export const USE_DOTNET = backend === 'dotnet'
const adapter = USE_MOCK ? mockApi : USE_DOTNET ? dotnetApi : httpApi
const client = createApiClient(adapter, () => tokenStore.set(null), publishSessionChange)
export const api = client.api
export const subscribeSessionExpired = client.subscribeSessionExpired
export const clearSession = client.clearSession
export { ApiError, fieldError } from './errors'
