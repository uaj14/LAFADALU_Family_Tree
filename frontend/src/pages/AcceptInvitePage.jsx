import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api } from '../api'
import { useAuth } from '../context/AuthContext'
import { useApi } from '../hooks/useApi'
import { FormError, Loading } from '../components/States'
import Logo from '../components/Logo'
import { formatDate, ROLE_LABEL } from '../utils/format'

export default function AcceptInvitePage() {
  const { token } = useParams()
  const { status, user, logout } = useAuth()
  const navigate = useNavigate()
  const preview = useApi(() => api.getInvitation(token), [token])
  const [error, setError] = useState(null)
  const [pending, setPending] = useState(false)

  const accept = async () => {
    setPending(true)
    setError(null)
    try {
      const tree = await api.acceptInvitation(token)
      navigate(`/trees/${tree.id}`, { replace: true })
    } catch (e) {
      setError(e)
    } finally {
      setPending(false)
    }
  }

  const here = `/invite/${token}`
  const switchAccount = async () => {
    setPending(true)
    setError(null)
    try {
      await logout()
      navigate('/login', { state: { from: here } })
    } catch (err) { setError(err) }
    finally { setPending(false) }
  }
  return (
    <main className="page accept">
      <Link to="/" className="brand" style={{ color: 'var(--ink)', textDecoration: 'none', display: 'inline-flex', gap: '0.5rem', alignItems: 'center', fontFamily: 'var(--font-record)', fontWeight: 700, fontSize: '1.25rem' }}>
        <span style={{ color: 'var(--accent)' }}><Logo size={26} /></span> LAFADALU
      </Link>
      <div className="panel" style={{ marginTop: '1.5rem' }}>
        {(preview.loading || status === 'loading') && <Loading />}
        {preview.error && (
          <>
            <h1>Invitation not found</h1>
            <p className="muted">{preview.error.message}</p>
          </>
        )}
        {preview.data && status !== 'loading' && (
          <div className="form-grid">
            <p className="muted small">{preview.data.invitedBy} invited you to</p>
            <h1>{preview.data.treeName}</h1>
            <p>
              You’ll join as a <strong>{ROLE_LABEL[preview.data.role].toLowerCase()}</strong>
              {preview.data.memberName && <> and be linked to <strong>{preview.data.memberName}</strong> in the tree</>}.
            </p>
            {preview.data.status !== 'pending' ? (
              <div className="alert alert-warn">
                This invitation is {preview.data.status === 'accepted' ? 'already used' : preview.data.status}. Ask {preview.data.invitedBy} to send a new one.
              </div>
            ) : status === 'signed-in' ? (
              <>
                <FormError error={error} />
                <p className="small muted">Signed in as {user.email}. Use the email address this invitation was sent to. Expires {formatDate(preview.data.expiresAt)}.</p>
                <div className="form-actions" style={{ justifyContent: 'flex-start' }}>
                  <button className="btn btn-primary" onClick={accept} disabled={pending}>{pending ? 'Joining…' : 'Join the tree'}</button>
                  <button className="btn" onClick={switchAccount} disabled={pending}>Use another account</button>
                  <Link className="btn" to="/trees">Not now</Link>
                </div>
              </>
            ) : (
              <div className="form-grid">
                <p className="small muted">Use the email address this invitation was sent to.</p>
                <Link className="btn btn-primary" to="/register" state={{ from: here }}>Create an account to join</Link>
                <Link className="btn" to="/login" state={{ from: here }}>I already have an account</Link>
              </div>
            )}
          </div>
        )}
      </div>
    </main>
  )
}
