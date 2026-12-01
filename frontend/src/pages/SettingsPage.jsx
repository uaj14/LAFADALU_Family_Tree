import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, USE_DOTNET } from '../api'
import { useApi } from '../hooks/useApi'
import { useTree } from './TreeShell'
import { useAuth } from '../context/AuthContext'
import { useToast } from '../context/ToastContext'
import Field from '../components/Field'
import Modal from '../components/Modal'
import { ErrorState, FormError, Loading } from '../components/States'
import { ROLE_LABEL, VISIBILITY_GROUPS, VISIBILITY_LABEL } from '../utils/format'
import { THEMES } from '../utils/themes'

export default function SettingsPage() {
  const { tree, treeId, isOwner, canEdit, setTree } = useTree()
  if (tree.role === 'public') return <ErrorState error={{ status: 403, message: 'Tree settings are available to members only.' }} />
  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h2>Settings</h2>
          <p>{isOwner ? 'Manage how the tree looks, who can see what, and who has access.' : 'Only the tree owner can change most settings. Here’s how this tree is set up.'}</p>
        </div>
      </div>
      {isOwner && <GeneralSection key={JSON.stringify([tree.name, tree.description])} tree={tree} treeId={treeId} setTree={setTree} />}
      {!USE_DOTNET && <TemplateSection tree={tree} treeId={treeId} canEdit={canEdit} setTree={setTree} />}
      {!USE_DOTNET && <PrivacySection key={JSON.stringify([tree.visibility, tree.defaultFieldVisibility])} tree={tree} treeId={treeId} isOwner={isOwner} setTree={setTree} />}
      {!USE_DOTNET && <AccessSection treeId={treeId} isOwner={isOwner} />}
      {isOwner && <DangerSection tree={tree} treeId={treeId} />}
    </main>
  )
}

function useSave(treeId, setTree) {
  const toast = useToast()
  const [pending, setPending] = useState(false)
  const [error, setError] = useState(null)
  const save = async (patch, msg = 'Settings saved') => {
    setPending(true)
    setError(null)
    try {
      const t = await api.updateTree(treeId, patch)
      setTree(t)
      toast(msg)
      return true
    } catch (e) {
      setError(e)
      return false
    } finally {
      setPending(false)
    }
  }
  return { save, pending, error }
}

function GeneralSection({ tree, treeId, setTree }) {
  const [form, setForm] = useState({ name: tree.name, description: tree.description || '' })
  const { save, pending, error } = useSave(treeId, setTree)
  return (
    <section className="panel" aria-labelledby="gen-h">
      <div className="panel-head"><h2 id="gen-h">Name and description</h2></div>
      <form
        className="form-grid"
        onSubmit={(e) => {
          e.preventDefault()
          save(form)
        }}
      >
        <FormError error={error} />
        <Field label="Tree name">{(p) => <input {...p} className="input" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} />}</Field>
        <Field label="Description">{(p) => <textarea {...p} className="input" rows={2} value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} />}</Field>
        <div className="form-actions"><button className="btn btn-primary" disabled={pending}>{pending ? 'Saving…' : 'Save changes'}</button></div>
      </form>
    </section>
  )
}

function TemplateSection({ tree, treeId, canEdit, setTree }) {
  const { save, pending, error } = useSave(treeId, setTree)
  return (
    <section className="panel" aria-labelledby="tpl-h">
      <div className="panel-head">
        <div>
          <h2 id="tpl-h">Tree template</h2>
          <p>How the tree looks for everyone in it.{!canEdit && ' You can try other templates on the Tree tab without saving them.'}</p>
        </div>
      </div>
      <FormError error={error} />
      <fieldset className="theme-options" disabled={!canEdit || pending}>
        <legend className="sr-only">Template</legend>
        {THEMES.map((t) => (
          <label key={t.id} className="theme-option">
            <input type="radio" name="theme" value={t.id} checked={tree.theme === t.id} onChange={() => save({ theme: t.id }, `Template changed to ${t.name}`)} />
            <ThemeSwatch colors={t.swatch} radius={t.id === 'orchard' ? 10 : t.id === 'print' ? 0 : 4} />
            <span>
              {t.name}
              <small>{t.description}</small>
            </span>
          </label>
        ))}
      </fieldset>
    </section>
  )
}

function ThemeSwatch({ colors: [bg, card, ink, rel, mar], radius }) {
  return (
    <svg className="theme-swatch" viewBox="0 0 160 72" aria-hidden="true" style={{ background: bg, width: '100%' }}>
      <path d="M48 26V40H112V54M80 40V40" fill="none" stroke={ink} strokeOpacity="0.35" strokeWidth="1.5" />
      <line x1="62" y1="16" x2="98" y2="16" stroke={mar} strokeWidth="2" />
      {[[18, 6], [98, 6], [82, 50]].map(([x, y], i) => (
        <g key={i}>
          <rect x={x} y={y} width="44" height="20" rx={radius} fill={card} stroke={ink} strokeOpacity="0.4" />
          <rect x={x + 6} y={y + 6} width="26" height="3" fill={ink} />
          <rect x={x + 6} y={y + 12} width="18" height="2.5" fill={rel} />
        </g>
      ))}
    </svg>
  )
}

function PrivacySection({ tree, treeId, isOwner, setTree }) {
  const [vis, setVis] = useState(tree.defaultFieldVisibility || {})
  const [visibility, setVisibility] = useState(tree.visibility)
  const { save, pending, error } = useSave(treeId, setTree)

  return (
    <section className="panel" aria-labelledby="priv-h">
      <div className="panel-head">
        <div>
          <h2 id="priv-h">Privacy</h2>
          <p>Link access shares names, gender, and family connections. Dates, places, photos, and biographies stay restricted to members according to the settings below. You can override those settings for an individual person.</p>
        </div>
      </div>
      <form
        className="form-grid"
        onSubmit={(e) => {
          e.preventDefault()
          save({ visibility, defaultFieldVisibility: vis }, 'Privacy settings saved')
        }}
      >
        <FormError error={error} />
        <fieldset className="field" disabled={!isOwner}>
          <legend className="label">Who can open the tree</legend>
          <div className="segmented">
            <label><input type="radio" name="tv" checked={visibility === 'private'} onChange={() => setVisibility('private')} />Only invited people</label>
            <label><input type="radio" name="tv" checked={visibility === 'link'} onChange={() => setVisibility('link')} />Anyone with the link can view</label>
          </div>
        </fieldset>
        {tree.visibility === 'link' && (
          <Field label="Tree link" hint="Share this link to let someone browse the public view.">
            {(props) => <input {...props} className="input" readOnly value={new URL(`${import.meta.env.BASE_URL}trees/${treeId}`, window.location.origin).href} onFocus={(event) => event.target.select()} />}
          </Field>
        )}
        <table className="table vis-table">
          <thead><tr><th>Detail</th><th>Who can see it by default</th></tr></thead>
          <tbody>
            {Object.entries(VISIBILITY_GROUPS).map(([f, g]) => (
              <tr key={f}>
                <td>{g.label}</td>
                <td>
                  {isOwner ? (
                    <select className="input" aria-label={`${g.label} visibility`} value={vis[f] || 'members'} onChange={(e) => setVis({ ...vis, [f]: e.target.value })}>
                      {Object.entries(VISIBILITY_LABEL).map(([v, l]) => <option key={v} value={v}>{l}</option>)}
                    </select>
                  ) : (
                    VISIBILITY_LABEL[vis[f] || 'members']
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        {isOwner && <div className="form-actions"><button className="btn btn-primary" disabled={pending}>{pending ? 'Saving…' : 'Save privacy settings'}</button></div>}
      </form>
    </section>
  )
}

function AccessSection({ treeId, isOwner }) {
  const { user } = useAuth()
  const toast = useToast()
  const access = useApi(() => api.listAccess(treeId), [treeId])
  const [removing, setRemoving] = useState(null)

  const changeRole = async (a, role) => {
    try {
      const updated = await api.updateAccess(treeId, a.userId, { role })
      access.setData((list) => list.map((x) => (x.userId === a.userId ? updated : x)))
      toast(`${a.displayName} is now ${ROLE_LABEL[role].toLowerCase()}`)
    } catch (e) {
      toast(e.message, 'error')
    }
  }

  return (
    <section className="panel" aria-labelledby="acc-h">
      <div className="panel-head">
        <div>
          <h2 id="acc-h">People with access</h2>
          <p>Accounts that can open this tree.</p>
        </div>
      </div>
      {access.loading && <Loading />}
      {access.error && <FormError error={access.error} />}
      {access.data && (
        <div className="table-wrap" style={{ border: 0 }}>
          <table className="table">
            <thead><tr><th>Name</th><th>Email</th><th>Access</th><th><span className="sr-only">Actions</span></th></tr></thead>
            <tbody>
              {access.data.map((a) => (
                <tr key={a.userId}>
                  <td>{a.displayName}{a.userId === user?.id && <span className="muted"> (you)</span>}</td>
                  <td>{a.email}</td>
                  <td>
                    {isOwner && a.userId !== user?.id ? (
                      <select className="input" style={{ width: 'auto' }} aria-label={`Access for ${a.displayName}`} value={a.role} onChange={(e) => changeRole(a, e.target.value)}>
                        {Object.entries(ROLE_LABEL).filter(([v]) => v !== 'public').map(([v, l]) => <option key={v} value={v}>{l}</option>)}
                      </select>
                    ) : (
                      <span className={`tag tag-${a.role}`}>{ROLE_LABEL[a.role]}</span>
                    )}
                  </td>
                  <td style={{ textAlign: 'right' }}>
                    {isOwner && a.userId !== user?.id && <button className="btn btn-sm btn-ghost" onClick={() => setRemoving(a)}>Remove</button>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {removing && (
        <Modal title={`Remove ${removing.displayName}?`} onClose={() => setRemoving(null)}>
          <p>They won’t be able to open this tree anymore. People they added stay in the tree.</p>
          <div className="form-actions" style={{ marginTop: '1.25rem' }}>
            <button className="btn" onClick={() => setRemoving(null)}>Cancel</button>
            <button
              className="btn btn-danger"
              onClick={async () => {
                try {
                  await api.removeAccess(treeId, removing.userId)
                  access.setData((list) => list.filter((x) => x.userId !== removing.userId))
                  toast(`${removing.displayName} removed`)
                } catch (e) {
                  toast(e.message, 'error')
                }
                setRemoving(null)
              }}
            >
              Remove access
            </button>
          </div>
        </Modal>
      )}
    </section>
  )
}

function DangerSection({ tree, treeId }) {
  const navigate = useNavigate()
  const toast = useToast()
  const [open, setOpen] = useState(false)
  const [typed, setTyped] = useState('')
  return (
    <section className="panel" aria-labelledby="del-h" style={{ borderColor: '#e9c3bf' }}>
      <div className="panel-head">
        <div>
          <h2 id="del-h">Delete this tree</h2>
          <p>Deletes every person, link and invitation in {tree.name}. This can’t be undone.</p>
        </div>
        <button className="btn btn-danger" onClick={() => setOpen(true)}>Delete tree</button>
      </div>
      {open && (
        <Modal title={`Delete ${tree.name}?`} onClose={() => setOpen(false)}>
          <div className="form-grid">
            <p>Type the tree’s name to confirm.</p>
            <input className="input" value={typed} onChange={(e) => setTyped(e.target.value)} aria-label="Tree name" />
            <div className="form-actions">
              <button className="btn" onClick={() => setOpen(false)}>Cancel</button>
              <button
                className="btn btn-danger"
                disabled={typed !== tree.name}
                onClick={async () => {
                  try {
                    await api.deleteTree(treeId)
                    toast(`${tree.name} deleted`)
                    navigate('/trees')
                  } catch (e) {
                    toast(e.message, 'error')
                  }
                }}
              >
                Delete tree
              </button>
            </div>
          </div>
        </Modal>
      )}
    </section>
  )
}
