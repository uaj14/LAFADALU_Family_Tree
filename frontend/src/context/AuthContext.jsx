import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react'
import { api, clearSession, subscribeSessionExpired } from '../api'
import { isSessionStorageEvent } from '../api/sessionSync'

const AuthContext = createContext(null)

export function AuthProvider({ children }) {
  const [user, setUser] = useState(null)
  const [status, setStatus] = useState('loading')
  const operation = useRef(0)

  const sessionExpired = useCallback(() => {
    operation.current += 1
    clearSession()
    setUser(null)
    setStatus('signed-out')
  }, [])

  useEffect(() => subscribeSessionExpired(sessionExpired), [sessionExpired])
  useEffect(() => {
    const lifetime = new AbortController()
    const version = operation.current
    api.me().then((u) => {
      if (!lifetime.signal.aborted && version === operation.current) {
        setUser(u)
        setStatus('signed-in')
      }
    }).catch(() => {
      if (!lifetime.signal.aborted && version === operation.current) {
        setUser(null)
        setStatus('signed-out')
      }
    })
    return () => lifetime.abort()
  }, [])

  // Switching or ending a session in another tab must not leave private data visible.
  useEffect(() => {
    const lifetime = new AbortController()
    const synchronize = (event) => {
      if (!isSessionStorageEvent(event)) return
      const version = ++operation.current
      clearSession({ preserveToken: true })
      setUser(null)
      setStatus('loading')
      api.me().then((currentUser) => {
        if (!lifetime.signal.aborted && version === operation.current) {
          setUser(currentUser)
          setStatus('signed-in')
        }
      }).catch(() => {
        if (!lifetime.signal.aborted && version === operation.current) {
          setUser(null)
          setStatus('signed-out')
        }
      })
    }
    window.addEventListener('storage', synchronize)
    return () => { lifetime.abort(); window.removeEventListener('storage', synchronize) }
  }, [])

  const authenticate = useCallback(async (method, input) => {
    const version = ++operation.current
    try {
      const result = await api[method](input)
      if (version === operation.current) {
        setUser(result.user)
        setStatus('signed-in')
      }
      return result.user
    } catch (error) {
      if (version === operation.current && status === 'loading') setStatus('signed-out')
      throw error
    }
  }, [status])
  const login = useCallback((creds) => authenticate('login', creds), [authenticate])
  const register = useCallback((input) => authenticate('register', input), [authenticate])
  const logout = useCallback(async () => {
    const version = ++operation.current
    try {
      await api.logout()
    } finally {
      if (version === operation.current) {
        clearSession()
        setUser(null)
        setStatus('signed-out')
      }
    }
  }, [])

  const value = useMemo(() => ({ user, status, login, register, logout, sessionExpired }), [user, status, login, register, logout, sessionExpired])
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

// eslint-disable-next-line react-refresh/only-export-components
export const useAuth = () => useContext(AuthContext)
