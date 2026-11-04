import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { useAuth } from '../context/AuthContext'
import { createLatestLoader } from '../api/latestLoader'

// Session changes clear the previous user's data before the replacement request completes.
// Expiry handling lives in the shared API client, including calls outside these hooks.
export function useApi(loader, deps = []) {
  const { user, status } = useAuth()
  // eslint-disable-next-line react-hooks/exhaustive-deps
  const scope = useMemo(() => ({}), [...deps, user?.id, status])
  const [state, setState] = useState({ scope, data: null, loading: true, error: null })
  const loaderRef = useRef(loader)
  useEffect(() => { loaderRef.current = loader }, [loader])
  const latestRef = useRef(null)
  if (!latestRef.current) latestRef.current = createLatestLoader()

  const run = useCallback(() => latestRef.current.run(() => loaderRef.current(), {
    onStart: () => setState((previous) => ({
      scope, data: previous.scope === scope ? previous.data : null, loading: true, error: null,
    })),
    onSuccess: (data) => setState({ scope, data, loading: false, error: null }),
    onError: (error) => setState({ scope, data: null, loading: false, error }),
  }), [scope])

  useEffect(() => {
    run()
    const latest = latestRef.current
    return () => latest.invalidate()
  }, [run])

  const setData = useCallback((fn) => {
    latestRef.current.invalidate()
    setState((previous) => {
      const data = previous.scope === scope ? previous.data : null
      return { scope, data: typeof fn === 'function' ? fn(data) : fn, loading: false, error: null }
    })
  }, [scope])
  const visible = state.scope === scope ? state : { data: null, loading: true, error: null }
  return { data: visible.data, loading: visible.loading, error: visible.error, reload: run, setData }
}

export function useAction(fn) {
  const [pending, setPending] = useState(false)
  const [error, setError] = useState(null)
  const active = useRef(true)
  const running = useRef(false)
  useEffect(() => {
    active.current = true
    return () => { active.current = false }
  }, [])
  const run = useCallback(async (...args) => {
    if (running.current) return undefined
    running.current = true
    setPending(true)
    setError(null)
    try {
      return await fn(...args)
    } catch (e) {
      if (active.current) setError(e)
      return undefined
    } finally {
      running.current = false
      if (active.current) setPending(false)
    }
  }, [fn])
  return { run, pending, error, setError }
}
