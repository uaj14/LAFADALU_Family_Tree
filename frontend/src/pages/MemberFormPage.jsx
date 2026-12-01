import { useEffect, useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { api, fieldError, USE_DOTNET } from '../api'
import { useApi } from '../hooks/useApi'
import { useTree } from './TreeShell'
import { useToast } from '../context/ToastContext'
import Field from '../components/Field'
import { ErrorState, FormError, Loading } from '../components/States'
import { fullName, VISIBILITY_GROUPS, VISIBILITY_LABEL } from '../utils/format'

const EMPTY = { firstName: '', lastName: '', gender: 'unspecified', birthDate: '', deathDate: '', birthPlace: '', biography: '', photoUrl: '' }
const CONNECT_LABEL = { parentOf: 'parent', childOf: 'child', spouseOf: 'spouse' }

export default function MemberFormPage() {
  const { memberId } = useParams()
  const editing = Boolean(memberId)
  const { treeId, canEdit, isOwner, tree, reloadTree } = useTree()
  const navigate = useNavigate()
  const toast = useToast()
  const [params] = useSearchParams()

  // Optional "add this person as X of Y" from the profile page / tree
  const connectKey = Object.keys(CONNECT_LABEL).find((k) => params.get(k))
  const connectTo = connectKey ? Number(params.get(connectKey)) : null
  const isFirst = params.get('first') === '1'

  const existing = useApi(() => (editing ? api.getMember(treeId, Number(memberId)) : Promise.resolve(null)), [treeId, memberId])
  const anchor = useApi(() => (connectTo ? api.getMember(treeId, connectTo) : Promise.resolve(null)), [treeId, connectTo])

  const [form, setForm] = useState(EMPTY)
  const [visibility, setVisibility] = useState({})
  const [linkType, setLinkType] = useState('biological')
  const [error, setError] = useState(null)
  const [pending, setPending] = useState(false)

  useEffect(() => {
    if (existing.data) {
      const d = existing.data
      setForm({
        firstName: d.firstName || '', lastName: d.lastName || '', gender: d.gender || 'unspecified',
        birthDate: d.birthDate || '', deathDate: d.deathDate || '', birthPlace: d.birthPlace || '', biography: d.biography || '', photoUrl: d.photoUrl || '',
      })
    }
  }, [existing.data])

  // Prefill last name when adding a child of someone
  useEffect(() => {
    if (!editing && connectKey === 'childOf' && anchor.data && !form.lastName) setForm((f) => ({ ...f, lastName: anchor.data.lastName || '' }))
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [anchor.data])

  if (!canEdit) return <ErrorState error={{ status: 403, message: 'Viewers can’t add or edit people. Ask the tree owner to make you a contributor.' }} />
  if (existing.loading || anchor.loading) return <Loading />
  if (existing.error) return <ErrorState error={existing.error} onRetry={existing.reload} />
  if (anchor.error) return <ErrorState error={anchor.error} onRetry={anchor.reload} />

  const hidden = existing.data?.hiddenFields || []
  const set = (k) => (e) => setForm({ ...form, [k]: e.target.value })

  const submit = async (e) => {
    e.preventDefault()
    setPending(true)
    setError(null)
    try {
      // Never send fields the backend hid from us — that would overwrite them with blanks.
      const body = Object.fromEntries(Object.entries(form).filter(([k]) => !hidden.includes(k)))
      for (const k of ['birthDate', 'deathDate']) if (k in body && !body[k]) body[k] = null
      if (isOwner && Object.keys(visibility).length) {
        const overrides = existing.data?.fieldVisibilityOverrides ?? existing.data?.fieldVisibility ?? {}
        body.fieldVisibility = Object.fromEntries(Object.entries({ ...overrides, ...visibility }).filter(([, value]) => value !== 'inherit'))
      }
      let saved
      if (editing) {
        saved = await api.updateMember(treeId, Number(memberId), body)
      } else {
        saved = await api.createMember(treeId, body)
        if (connectTo) {
          try {
            if (connectKey === 'parentOf') await api.addParentLink(treeId, { parentId: saved.id, childId: connectTo, type: linkType })
            if (connectKey === 'childOf') await api.addParentLink(treeId, { parentId: connectTo, childId: saved.id, type: linkType })
            if (connectKey === 'spouseOf') await api.addMarriage(treeId, { spouse1Id: connectTo, spouse2Id: saved.id })
          } catch (linkErr) {
            toast(`${fullName(saved)} was added, but not linked: ${linkErr.message}`, 'error')
          }
        }
        reloadTree()
      }
      toast(editing ? 'Changes saved' : `${fullName(saved)} added`)
      navigate(`/trees/${treeId}/people/${saved.id}`)
    } catch (err) {
      setError(err)
    } finally {
      setPending(false)
    }
  }

  const back = editing ? `/trees/${treeId}/people/${memberId}` : connectTo ? `/trees/${treeId}/people/${connectTo}` : `/trees/${treeId}/people`
  const title = editing
    ? `Edit ${fullName(existing.data)}`
    : anchor.data
      ? `Add a ${CONNECT_LABEL[connectKey]} of ${fullName(anchor.data)}`
      : isFirst
        ? 'Add the first person'
        : 'Add a person'

  const dateInput = (k) => (p) =>
    hidden.includes(k) ? (
      <input {...p} className="input" disabled value="" placeholder="Hidden from you" />
    ) : (
      <input {...p} className="input" type="date" value={form[k]} onChange={set(k)} />
    )

  return (
    <main className="page page-narrow">
      <div className="crumbs"><Link to={back}>Back</Link></div>
      <h2 style={{ marginBottom: isFirst ? '0.4rem' : '1.25rem' }}>{title}</h2>
      {isFirst && !editing && <p className="muted" style={{ marginBottom: '1.25rem' }}>Most people start with themselves. The tree will open from this person’s point of view.</p>}

      <form className="panel form-grid" onSubmit={submit} noValidate>
        <FormError error={error} />
        <div className="form-row">
          <Field label="First name" error={fieldError(error, 'firstName')}>
            {(p) => <input {...p} className="input" autoComplete="off" value={form.firstName} onChange={set('firstName')} />}
          </Field>
          <Field label="Last name" error={fieldError(error, 'lastName')}>
            {(p) => <input {...p} className="input" autoComplete="off" value={form.lastName} onChange={set('lastName')} />}
          </Field>
        </div>

        <fieldset className="field">
          <legend className="label">Gender</legend>
          <div className="segmented">
            {[['male', 'Male'], ['female', 'Female'], ['unspecified', 'Not specified']].map(([v, l]) => (
              <label key={v}>
                <input type="radio" name="gender" value={v} checked={form.gender === v} onChange={set('gender')} />
                {l}
              </label>
            ))}
          </div>
          <span className="hint">Used for labels like “aunt” or “uncle”. “Not specified” shows neutral labels.</span>
        </fieldset>

        <div className="form-row">
          <Field label="Date of birth" error={fieldError(error, 'birthDate')}>{dateInput('birthDate')}</Field>
          <Field label="Date of death" hint="Leave empty if living." error={fieldError(error, 'deathDate')}>{dateInput('deathDate')}</Field>
        </div>
        {!USE_DOTNET && <Field label="Place of birth" error={fieldError(error, 'birthPlace')}>
          {(p) =>
            hidden.includes('birthPlace')
              ? <input {...p} className="input" disabled placeholder="Hidden from you" />
              : <input {...p} className="input" value={form.birthPlace} onChange={set('birthPlace')} />}
        </Field>}
        <Field label="Photo link (optional)" hint="A link to an image, for example from a shared album." error={fieldError(error, 'photoUrl')}>
          {(p) =>
            hidden.includes('photoUrl')
              ? <input {...p} className="input" disabled placeholder="Hidden from you" />
              : <input {...p} className="input" type="url" inputMode="url" placeholder="https://" value={form.photoUrl} onChange={set('photoUrl')} />}
        </Field>
        <Field label="Biography" error={fieldError(error, 'biography')}>
          {(p) =>
            hidden.includes('biography')
              ? <input {...p} className="input" disabled placeholder="Hidden from you" />
              : <textarea {...p} className="input" rows={4} value={form.biography} onChange={set('biography')} />}
        </Field>

        {!editing && (connectKey === 'parentOf' || connectKey === 'childOf') && (
          <fieldset className="field">
            <legend className="label">Parent link</legend>
            <div className="segmented">
              <label><input type="radio" name="lt" checked={linkType === 'biological'} onChange={() => setLinkType('biological')} />Biological</label>
              <label><input type="radio" name="lt" checked={linkType === 'adoptive'} onChange={() => setLinkType('adoptive')} />Adoptive</label>
            </div>
          </fieldset>
        )}

        {isOwner && !USE_DOTNET && (
          <details className="field">
            <summary className="label" style={{ cursor: 'pointer' }}>Who can see these details</summary>
            <p className="hint" style={{ margin: '0.4rem 0 0.6rem' }}>Names are always visible to tree members. Everything else follows the tree’s defaults unless you change it here.</p>
            <div className="form-grid">
              {Object.entries(VISIBILITY_GROUPS).map(([f, g]) => {
                const overrides = existing.data?.fieldVisibilityOverrides ?? existing.data?.fieldVisibility ?? {}
                const current = visibility[f] ?? overrides[f] ?? 'inherit'
                return (
                  <Field key={f} label={g.label}>
                    {(p) => (
                      <select {...p} className="input" value={current} onChange={(e) => setVisibility({ ...visibility, [f]: e.target.value })}>
                        <option value="inherit">Use tree default ({VISIBILITY_LABEL[tree.defaultFieldVisibility?.[f] || 'members']})</option>
                        {Object.entries(VISIBILITY_LABEL).map(([v, l]) => <option key={v} value={v}>{l}</option>)}
                      </select>
                    )}
                  </Field>
                )
              })}
            </div>
          </details>
        )}

        <div className="form-actions">
          <Link className="btn" to={back}>Cancel</Link>
          <button className="btn btn-primary" disabled={pending}>{pending ? 'Saving…' : editing ? 'Save changes' : 'Add person'}</button>
        </div>
      </form>
    </main>
  )
}
