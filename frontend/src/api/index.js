// Single import point for pages. Both adapters share authentication-expiry behavior.
import { mockApi } from './mock'
import { httpApi, tokenStore } from './http'
import { dotnetApi } from './dotnet'
import { createApiClient } from './session'
import { publishSessionChange } from './sessionSync'

// VITE_BACKEND=dotnet reads the feature-tree ASP.NET tables directly (read-only).
export const USE_DOTNET = import.meta.env.VITE_BACKEND === 'dotnet'
export const USE_MOCK = !USE_DOTNET && import.meta.env.VITE_USE_MOCK !== 'false'
const adapter = USE_DOTNET ? dotnetApi : USE_MOCK ? mockApi : httpApi
const client = createApiClient(adapter, () => tokenStore.set(null), publishSessionChange)
export const api = client.api
export const subscribeSessionExpired = client.subscribeSessionExpired
export const clearSession = client.clearSession
export { ApiError, fieldError } from './errors'
