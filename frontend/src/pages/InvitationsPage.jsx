import { useState } from 'react'
import { api, fieldError } from '../api'
import { useApi, useAction } from '../hooks/useApi'
import { useTree } from './TreeShell'
import { useToast } from '../context/ToastContext'
import Field from '../components/Field'
import { ErrorState, FormError, Loading } from '../components/States'
import { formatDate, fullName, ROLE_LABEL } from '../utils/format'

const STATUS_LABEL = { pending: 'Waiting', accepted: 'Joined', revoked: 'Revoked', expired: 'Expired' }

export default function InvitationsPage() {
  const { treeId, canEdit, tree } = useTree()
  const toast = useToast()
  const invites = useApi(() => api.listInvitations(treeId), [treeId])
  const members = useApi(() => api.listMembers(treeId), [treeId])
  const [form, setForm] = useState({ email: '', role: 'viewer', memberId: '' })
  const [created, setCreated] = useState(null)
  const create = useAction(api.createInvitation)

  if (!canEdit) return <ErrorState error={{ status: 403, message: 'Only contributors and owners can invite people.' }} />

  const byId = new Map((members.data || []).map((m) => [m.id, m]))

  const submit = async (e) => {
    e.preventDefault()
    const inv = await create.run(treeId, { email: form.email.trim(), role: form.role, memberId: form.memberId ? Number(form.memberId) : null })
    if (inv) {
      setCreated(inv)
      setForm({ email: '', role: form.role, memberId: '' })
      invites.setData((list) => [inv, ...(list || [])])
      toast('Invitation created')
    }
  }

  const copy = async (link) => {
    try {
      await navigator.clipboard.writeText(link)
      toast('Link copied')
    } catch {
      toast('Couldn’t copy. Select the link and copy it manually.', 'error')
    }
  }

  const revoke = async (inv) => {
    try {
      await api.revokeInvitation(treeId, inv.id)
      invites.setData((list) => list.map((x) => (x.id === inv.id ? { ...x, status: 'revoked' } : x)))
      toast('Invitation revoked')
    } catch (e) {
      toast(e.message, 'error')
    }
  }

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h2>Invite relatives</h2>
          <p>Send someone a link to join {tree.name}. Viewers can look around; contributors can add and edit people.</p>
        </div>
      </div>

      <form className="panel form-grid" onSubmit={submit} noValidate>
        <FormError error={create.error && !fieldError(create.error, 'email') ? create.error : null} />
        <div className="form-row">
          <Field label="Their email" error={fieldError(create.error, 'email')}>
            {(p) => <input {...p} className="input" type="email" autoComplete="off" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} />}
          </Field>
          <Field label="They can">
            {(p) => (
              <select {...p} className="input" value={form.role} onChange={(e) => setForm({ ...form, role: e.target.value })}>
                <option value="viewer">View the tree</option>
                <option value="contributor">View and edit the tree</option>
              </select>
            )}
          </Field>
          <Field label="Who they are in the tree (optional)" hint="Links their account to their person in the tree.">
            {(p) => (
              <select {...p} className="input" value={form.memberId} onChange={(e) => setForm({ ...form, memberId: e.target.value })}>
                <option value="">Not in the tree / not sure</option>
                {(members.data || []).slice().sort((a, b) => fullName(a).localeCompare(fullName(b))).map((m) => (
                  <option key={m.id} value={m.id}>{fullName(m)}</option>
                ))}
              </select>
            )}
          </Field>
        </div>
        <div className="form-actions">
          <button className="btn btn-primary" disabled={create.pending || !form.email.trim()}>{create.pending ? 'Creating…' : 'Create invitation'}</button>
        </div>
        {created && (
          <div className="alert alert-info" role="status">
            <p style={{ marginBottom: '0.5rem' }}>Send this link to {created.email}. It expires {formatDate(created.expiresAt)}.</p>
            <div className="invite-link">
              <input className="input" readOnly value={created.link} onFocus={(e) => e.target.select()} aria-label="Invitation link" />
              <button type="button" className="btn" onClick={() => copy(created.link)}>Copy link</button>
            </div>
          </div>
        )}
      </form>

      <section className="panel" aria-labelledby="sent-h">
        <div className="panel-head"><h2 id="sent-h">Sent invitations</h2></div>
        {invites.loading && <Loading />}
        {invites.error && <FormError error={invites.error} />}
        {invites.data && invites.data.length === 0 && <p className="muted">No invitations yet.</p>}
        {invites.data && invites.data.length > 0 && (
          <div className="table-wrap" style={{ border: 0 }}>
            <table className="table">
              <thead>
                <tr><th>Email</th><th>Person</th><th>Access</th><th>Status</th><th>Expires</th><th><span className="sr-only">Actions</span></th></tr>
              </thead>
              <tbody>
                {invites.data.map((inv) => (
                  <tr key={inv.id}>
                    <td>{inv.email || 'Shareable link'}</td>
                    <td>{inv.memberId ? fullName(byId.get(inv.memberId)) : <span className="muted">—</span>}</td>
                    <td>{ROLE_LABEL[inv.role]}</td>
                    <td><span className={`status status-${inv.status}`}>{STATUS_LABEL[inv.status]}</span></td>
                    <td>{inv.status === 'pending' ? formatDate(inv.expiresAt) : <span className="muted">—</span>}</td>
                    <td style={{ textAlign: 'right', whiteSpace: 'nowrap' }}>
                      {inv.status === 'pending' && (
                        <>
                          {inv.link && <button className="btn btn-sm btn-ghost" onClick={() => copy(inv.link)}>Copy link</button>}
                          <button className="btn btn-sm btn-ghost" onClick={() => revoke(inv)}>Revoke</button>
                        </>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </main>
  )
}
