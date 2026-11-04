// Session events belong at the API boundary so every mutation handles expiry consistently.
// The caller's request generation prevents an old 401 from clearing a newer login.
export function createApiClient(adapter, clearToken = () => {}, publishChange = () => {}) {
  let authenticated = false
  let generation = 0
  const listeners = new Set()
  const announce = () => {
    try { publishChange() } catch { /* A failed cross-tab signal must not fail authentication. */ }
  }
  const clearSession = ({ preserveToken = false } = {}) => {
    authenticated = false
    generation += 1
    if (!preserveToken) clearToken()
  }
  const subscribeSessionExpired = (listener) => {
    listeners.add(listener)
    return () => listeners.delete(listener)
  }
  const api = Object.fromEntries(Object.entries(adapter).map(([name, fn]) => [name, async (...args) => {
    const requestGeneration = generation
    try {
      const result = await fn(...args)
      if (name === 'login' || name === 'register') {
        generation += 1
        authenticated = true
        announce()
      } else if (name === 'me' && requestGeneration === generation) {
        authenticated = true
      }
      return result
    } catch (error) {
      if (error?.status === 401 && name !== 'login' && name !== 'register' && requestGeneration === generation) {
        const notify = authenticated
        if (notify) {
          clearSession()
          announce()
          for (const listener of listeners) listener()
        } else {
          clearToken()
        }
      }
      throw error
    } finally {
      if (name === 'logout' && requestGeneration === generation) {
        clearSession()
        announce()
      }
    }
  }]))
  return { api, subscribeSessionExpired, clearSession }
}
