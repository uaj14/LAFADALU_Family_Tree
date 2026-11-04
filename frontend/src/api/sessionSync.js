// Cookie sessions may never write a bearer token. A separate, non-sensitive signal
// ensures other tabs revalidate after every local authentication transition.
export const SESSION_CHANGE_KEY = 'lafadalu-session-change'

export function publishSessionChange() {
  try {
    localStorage.setItem(SESSION_CHANGE_KEY, crypto.randomUUID())
  } catch { /* Authentication still works when browser storage is unavailable. */ }
}

export function isSessionStorageEvent(event) {
  return event.key === null || [SESSION_CHANGE_KEY, 'lafadalu-token', 'lafadalu-mock-session'].includes(event.key)
}
