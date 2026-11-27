import { Link } from 'react-router-dom'

export function Loading({ label = 'Loading…' }) {
  return (
    <div className="state" aria-busy="true">
      <div className="spinner" aria-hidden="true" />
      <p>{label}</p>
    </div>
  )
}

export function ErrorState({ error, onRetry }) {
  const forbidden = error?.status === 403
  const missing = error?.status === 404
  return (
    <div className="state" role="alert">
      <h2>{forbidden ? 'No access' : missing ? 'Not found' : 'Something went wrong'}</h2>
      <p>{error?.message || 'The request failed.'}</p>
      <div style={{ display: 'flex', gap: '0.5rem' }}>
        {onRetry && !forbidden && !missing && (
          <button className="btn" onClick={onRetry}>
            Try again
          </button>
        )}
        <Link className="btn" to="/trees">
          Back to your trees
        </Link>
      </div>
    </div>
  )
}

export function Empty({ title, children, action }) {
  return (
    <div className="state">
      <h2>{title}</h2>
      {children && <p>{children}</p>}
      {action}
    </div>
  )
}

export function FormError({ error }) {
  if (!error) return null
  return (
    <div className="alert alert-error" role="alert">
      {error.message}
    </div>
  )
}
