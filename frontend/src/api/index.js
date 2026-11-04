// Single import point for pages. Both adapters share authentication-expiry behavior.
import { mockApi } from './mock'
import { httpApi, tokenStore } from './http'
import { createApiClient } from './session'
import { publishSessionChange } from './sessionSync'

export const USE_MOCK = import.meta.env.VITE_USE_MOCK !== 'false'
const client = createApiClient(USE_MOCK ? mockApi : httpApi, () => tokenStore.set(null), publishSessionChange)
export const api = client.api
export const subscribeSessionExpired = client.subscribeSessionExpired
export const clearSession = client.clearSession
export { ApiError, fieldError } from './errors'
