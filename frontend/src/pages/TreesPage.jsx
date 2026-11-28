import { useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { api, fieldError, USE_DOTNET } from '../api'
import { useApi, useAction } from '../hooks/useApi'
import { Empty, ErrorState, FormError } from '../components/States'
import Field from '../components/Field'
import Modal from '../components/Modal'
import { ROLE_LABEL } from '../utils/format'

export default function TreesPage() {
  const { data: trees, loading, error, reload } = useApi(() => api.listTrees(), [])
  const [creating, setCreating] = useState(false)

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1>Your family trees</h1>
          <p>Trees you own, and trees relatives have invited you to.</p>
        </div>
        <button className="btn btn-primary" onClick={() => setCreating(true)}>
          New tree
        </button>
      </div>

      {loading && (
        <div className="tree-list" aria-busy="true">
          {[0, 1].map((i) => (
            <div key={i} className="tree-item">
              <div className="skeleton" style={{ height: 28, width: '60%' }} />
              <div className="skeleton" style={{ height: 14, width: '90%' }} />
              <div className="skeleton" style={{ height: 14, width: '40%' }} />
            </div>
          ))}
        </div>
      )}
      {error && <ErrorState error={error} onRetry={reload} />}
      {trees && trees.length === 0 && (
        <Empty title="Start your first tree" action={<button className="btn btn-primary" onClick={() => setCreating(true)}>New tree</button>}>
          Begin with yourself, then add parents, siblings and children. You can invite relatives to help later.
        </Empty>
      )}
      {trees && trees.length > 0 && (
        <div className="tree-list">
          {trees.map((t) => (
            <Link key={t.id} to={`/trees/${t.id}`} className="tree-item">
              <h3>{t.name}</h3>
              {t.description && <p>{t.description}</p>}
              <div className="tree-meta">
                <span className={`tag tag-${t.role}`}>{ROLE_LABEL[t.role]}</span>
                <span>{t.memberCount} {t.memberCount === 1 ? 'person' : 'people'}</span>
                <span>{t.visibility === 'private' ? 'Private' : 'Anyone with the link can view'}</span>
              </div>
            </Link>
          ))}
        </div>
      )}
      {creating && <CreateTreeModal onClose={() => setCreating(false)} />}
    </main>
  )
}

function CreateTreeModal({ onClose }) {
  const navigate = useNavigate()
  const [form, setForm] = useState({ name: '', description: '', visibility: 'private' })
  const { run, pending, error } = useAction(api.createTree)
  const submit = async (e) => {
    e.preventDefault()
    const t = await run(form)
    if (t) navigate(`/trees/${t.id}/people/new?first=1`)
  }
  return (
    <Modal title="New family tree" onClose={onClose}>
      <form className="form-grid" onSubmit={submit} noValidate>
        <FormError error={error && !fieldError(error, 'name') ? error : null} />
        <Field label="Tree name" hint="For example, “Bekele family” or “Mom’s side”." error={fieldError(error, 'name')}>
          {(p) => <input {...p} className="input" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} />}
        </Field>
        <Field label="Description (optional)">
          {(p) => <textarea {...p} className="input" rows={2} value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} />}
        </Field>
        {!USE_DOTNET && <fieldset className="field">
          <legend className="label">Who can see it</legend>
          <div className="segmented">
            <label>
              <input type="radio" name="vis" checked={form.visibility === 'private'} onChange={() => setForm({ ...form, visibility: 'private' })} />
              Only invited people
            </label>
            <label>
              <input type="radio" name="vis" checked={form.visibility === 'link'} onChange={() => setForm({ ...form, visibility: 'link' })} />
              Anyone with the link
            </label>
          </div>
        </fieldset>}
        {!USE_DOTNET && form.visibility === 'link' && <p className="hint">Link visitors can see names, gender, and family connections. Personal details stay restricted to members.</p>}
        <div className="form-actions">
          <button type="button" className="btn" onClick={onClose}>Cancel</button>
          <button className="btn btn-primary" disabled={pending}>{pending ? 'Creating…' : 'Create tree'}</button>
        </div>
      </form>
    </Modal>
  )
}
