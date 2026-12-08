import { useState } from 'react'
import { Link, Navigate, useNavigate, useParams } from 'react-router-dom'
import { api } from '../api'
import { useAuth } from '../context/AuthContext'
import { useApi } from '../hooks/useApi'
import { FormError, Loading } from '../components/States'
import Logo from '../components/Logo'
import { formatDate, ROLE_LABEL } from '../utils/format'

export default function AcceptInvitePage() {
  const { token } = useParams()
  const { status, user } = useAuth()
  const navigate = useNavigate()
  const here = `/invite/${token}`
  const preview = useApi(
    () => status === 'signed-in' ? api.getInvitation(token) : Promise.resolve(null),
    [token, status],
  )
  const isIntendedRecipient = preview.data?.invitedEmail === null ||
    (typeof preview.data?.invitedEmail === 'string' &&
      preview.data.invitedEmail.trim().toLowerCase() === user?.email?.trim().toLowerCase())
  const [error, setError] = useState(null)
  const [pending, setPending] = useState(false)

  if (status === 'signed-out') {
    return <Navigate to="/login" state={{ from: here }} replace />
  }
  if (status === 'signed-in' && preview.error?.status === 403) {
    return <Navigate to="/trees" replace />
  }
  if (status === 'signed-in' && preview.data && !isIntendedRecipient) {
    return <Navigate to="/trees" replace />
  }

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
                <p className="small muted">Invitation for {user.email}. Expires {formatDate(preview.data.expiresAt)}.</p>
                <div className="form-actions" style={{ justifyContent: 'flex-start' }}>
                  <button className="btn btn-primary" onClick={accept} disabled={pending}>{pending ? 'Joining…' : 'Join the tree'}</button>
                  <Link className="btn" to="/trees">Not now</Link>
                </div>
              </>
            ) : null}
          </div>
        )}
      </div>
    </main>
  )
}
