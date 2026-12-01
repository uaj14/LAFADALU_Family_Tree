import { useMemo, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, USE_DOTNET } from '../api'
import { useApi, useAction } from '../hooks/useApi'
import { useTree } from './TreeShell'
import { useToast } from '../context/ToastContext'
import Avatar from '../components/Avatar'
import Modal from '../components/Modal'
import Field from '../components/Field'
import { ErrorState, FormError, Loading } from '../components/States'
import { CATEGORY_LABEL, CATEGORY_ORDER, FIELD_LABEL, formatDate, fullName, groupOfField, lifespan, VISIBILITY_LABEL } from '../utils/format'

export default function MemberProfilePage() {
  const { memberId } = useParams()
  const id = Number(memberId)
  const { treeId, canEdit, isOwner, tree, reloadTree, setTree } = useTree()
  const navigate = useNavigate()
  const toast = useToast()

  const member = useApi(() => api.getMember(treeId, id), [treeId, id])
  const members = useApi(() => api.listMembers(treeId), [treeId])
  const links = useApi(() => api.getMemberLinks(treeId, id), [treeId, id])
  const rels = useApi(() => api.getRelationships(treeId, id), [treeId, id])
  const toRoot = useApi(
    () => (tree.rootMemberId && tree.rootMemberId !== id ? api.getRelationship(treeId, tree.rootMemberId, id) : Promise.resolve(null)),
    [treeId, id, tree.rootMemberId],
  )
  const [adding, setAdding] = useState(null) // 'parent' | 'child' | 'spouse'
  const [confirmDelete, setConfirmDelete] = useState(false)

  const byId = useMemo(() => new Map((members.data || []).map((m) => [m.id, m])), [members.data])

  if (member.loading || members.loading) return <Loading />
  if (member.error) return <ErrorState error={member.error} onRetry={member.reload} />
  if (members.error) return <ErrorState error={members.error} onRetry={members.reload} />
  if (!member.data) return <Loading />
  const m = member.data
  const root = byId.get(tree.rootMemberId)

  const refreshLinks = () => {
    links.reload()
    rels.reload()
    toRoot.reload()
  }

  const removeLink = async (fn, msg) => {
    try {
      await fn()
      toast(msg)
      refreshLinks()
    } catch (e) {
      toast(e.message, 'error')
    }
  }

  const makeRoot = async () => {
    try {
      const t = await api.updateTree(treeId, { rootMemberId: id })
      setTree(t)
      toast(`The tree now opens from ${fullName(m)}`)
    } catch (e) {
      toast(e.message, 'error')
    }
  }

  const groups = groupRelationships(rels.data || [])

  return (
    <main className="page">
      <div className="crumbs"><Link to={`/trees/${treeId}/people`}>People</Link></div>

      <div className="page-head">
        <div className="profile-head">
          <Avatar person={m} size={72} />
          <div>
            <h1>{fullName(m)}</h1>
            <div className="dates">{lifespan(m) || (m.hiddenFields.length ? 'Dates hidden' : 'Dates unknown')}</div>
            <div className="tree-meta" style={{ marginTop: '0.4rem' }}>
              {tree.rootMemberId === id && <span className="tag">Tree starts here</span>}
              {toRoot.data && root && (
                <span className="tag tag-contributor">{toRoot.data.label} of {root.firstName}</span>
              )}
            </div>
          </div>
        </div>
        <div style={{ display: 'flex', gap: '0.5rem', flexWrap: 'wrap' }}>
          <Link className="btn" to={`/trees/${treeId}?focus=${id}`}>Show in tree</Link>
          {canEdit && !USE_DOTNET && tree.rootMemberId !== id && <button className="btn" onClick={makeRoot}>Open tree from here</button>}
          {canEdit && <Link className="btn btn-primary" to={`/trees/${treeId}/people/${id}/edit`}>Edit</Link>}
        </div>
      </div>

      <div className="grid-2">
        <section className="panel" aria-labelledby="details-h">
          <div className="panel-head"><h2 id="details-h">Details</h2></div>
          <dl className="facts">
            <dt>Gender</dt>
            <dd>{m.gender === 'unspecified' ? 'Not specified' : m.gender === 'male' ? 'Male' : 'Female'}</dd>
            {['birthDate', 'birthPlace', 'deathDate', 'biography'].map((f) => (
              <Fact key={f} label={FIELD_LABEL[f]} hidden={m.hiddenFields.includes(f)} visibility={isOwner ? m.fieldVisibility?.[groupOfField(f)] : null}>
                {f.endsWith('Date') ? formatDate(m[f]) : m[f]}
              </Fact>
            ))}
          </dl>
        </section>

        <section className="panel" aria-labelledby="links-h">
          <div className="panel-head">
            <div>
              <h2 id="links-h">Family links</h2>
              <p>The direct links everything else is worked out from.</p>
            </div>
          </div>
          {links.loading && <Loading />}
          {links.error && <FormError error={links.error} />}
          {links.data && (
            <>
              <LinkGroup
                title="Parents"
                empty="No parents added."
                items={links.data.parents.map((l) => ({ key: l.id, person: byId.get(l.parentId), adoptive: l.type === 'adoptive', onRemove: () => removeLink(() => api.removeParentLink(treeId, l.id), 'Parent link removed') }))}
                canEdit={canEdit}
                treeId={treeId}
                action={canEdit && links.data.parents.length < 2 && <button className="btn btn-sm" onClick={() => setAdding('parent')}>Add parent</button>}
              />
              <LinkGroup
                title="Spouse"
                empty="No current spouse."
                items={links.data.spouses
                  .filter((s) => !s.dateDivorced)
                  .map((s) => ({
                    key: s.id,
                    person: byId.get(s.spouse1Id === id ? s.spouse2Id : s.spouse1Id),
                    note: s.dateMarried ? `Married ${formatDate(s.dateMarried)}` : null,
                    removeLabel: 'Mark as ended',
                    onRemove: () => removeLink(() => api.updateMarriage(treeId, s.id, { dateDivorced: new Date().toISOString().slice(0, 10) }), 'Marriage marked as ended'),
                  }))}
                canEdit={canEdit}
                treeId={treeId}
                action={canEdit && !links.data.spouses.some((s) => !s.dateDivorced) && <button className="btn btn-sm" onClick={() => setAdding('spouse')}>Add spouse</button>}
              />
              {links.data.spouses.some((s) => s.dateDivorced) && (
                <p className="small muted" style={{ marginTop: '0.4rem' }}>
                  Former spouses: {links.data.spouses.filter((s) => s.dateDivorced).map((s) => fullName(byId.get(s.spouse1Id === id ? s.spouse2Id : s.spouse1Id))).join(', ')}. Former marriages aren’t used for relationships.
                </p>
              )}
              <LinkGroup
                title="Children"
                empty="No children added."
                items={links.data.children.map((l) => ({ key: l.id, person: byId.get(l.childId), adoptive: l.type === 'adoptive', onRemove: () => removeLink(() => api.removeParentLink(treeId, l.id), 'Child link removed') }))}
                canEdit={canEdit}
                treeId={treeId}
                action={canEdit && <button className="btn btn-sm" onClick={() => setAdding('child')}>Add child</button>}
              />
            </>
          )}
        </section>
      </div>

      <section className="panel" aria-labelledby="rels-h" style={{ marginTop: '1.25rem' }}>
        <div className="panel-head">
          <div>
            <h2 id="rels-h">{m.firstName}’s relatives</h2>
            <p>Worked out automatically from the family links. Half-siblings and former spouses aren’t included.</p>
          </div>
        </div>
        {rels.loading && <Loading label="Working out relationships…" />}
        {rels.error && <FormError error={rels.error} />}
        {rels.data && rels.data.length === 0 && <p className="muted">No relatives yet. Add a parent, spouse or child to start.</p>}
        {rels.data && rels.data.length > 0 && (
          <div className="rel-groups">
            {groups.map(([cat, list]) => (
              <div key={cat} className="rel-group">
                <h3>{CATEGORY_LABEL[cat]}</h3>
                <ul>
                  {list.map((r) => (
                    <li key={r.memberId}>
                      <Link to={`/trees/${treeId}/people/${r.memberId}`}>{fullName(byId.get(r.memberId))}</Link>
                      <span className="rel-label">
                        {r.label}
                        {r.isAdoptive && <span className="tag tag-adoptive" style={{ marginLeft: 4 }}>adoptive</span>}
                      </span>
                    </li>
                  ))}
                </ul>
              </div>
            ))}
          </div>
        )}
      </section>

      {canEdit && (
        <div style={{ marginTop: '2rem', display: 'flex', justifyContent: 'flex-end' }}>
          <button className="btn btn-danger" onClick={() => setConfirmDelete(true)}>Remove {m.firstName} from the tree</button>
        </div>
      )}

      {adding && (
        <AddLinkModal
          kind={adding}
          member={m}
          members={members.data || []}
          treeId={treeId}
          onClose={() => setAdding(null)}
          onDone={() => {
            setAdding(null)
            refreshLinks()
          }}
        />
      )}
      {confirmDelete && (
        <Modal title={`Remove ${fullName(m)}?`} onClose={() => setConfirmDelete(false)}>
          <p>This removes {m.firstName} and all of their parent, child and marriage links. Relationships that went through {m.firstName} will no longer be calculated.</p>
          <div className="form-actions" style={{ marginTop: '1.25rem' }}>
            <button className="btn" onClick={() => setConfirmDelete(false)}>Cancel</button>
            <button
              className="btn btn-danger"
              onClick={async () => {
                try {
                  await api.deleteMember(treeId, id)
                  toast(`${fullName(m)} removed`)
                  reloadTree()
                  navigate(`/trees/${treeId}/people`)
                } catch (e) {
                  toast(e.message, 'error')
                }
              }}
            >
              Remove
            </button>
          </div>
        </Modal>
      )}
    </main>
  )
}

function Fact({ label, hidden, visibility, children }) {
  return (
    <>
      <dt>{label}</dt>
      <dd>
        {hidden ? (
          <span className="hidden-val">
            <LockIcon /> Hidden from you
          </span>
        ) : (
          children || <span className="muted">Not recorded</span>
        )}
        {visibility && visibility !== 'members' && (
          <span className="tag" style={{ marginLeft: 6 }} title="Who can see this">
            <LockIcon /> {VISIBILITY_LABEL[visibility]}
          </span>
        )}
      </dd>
    </>
  )
}

const LockIcon = () => (
  <svg width="11" height="11" viewBox="0 0 16 16" aria-hidden="true" fill="currentColor">
    <path d="M4 7V5a4 4 0 1 1 8 0v2h.5A1.5 1.5 0 0 1 14 8.5v5a1.5 1.5 0 0 1-1.5 1.5h-9A1.5 1.5 0 0 1 2 13.5v-5A1.5 1.5 0 0 1 3.5 7H4Zm2 0h4V5a2 2 0 1 0-4 0v2Z" />
  </svg>
)

function LinkGroup({ title, items, empty, canEdit, treeId, action }) {
  return (
    <div className="link-group">
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
        <h3>{title}</h3>
        {action}
      </div>
      {items.length === 0 ? (
        <p className="small muted">{empty}</p>
      ) : (
        <ul className="link-list">
          {items.map((it) => (
            <li key={it.key}>
              <span className="person-cell">
                <Avatar person={it.person} size={28} />
                <Link to={`/trees/${treeId}/people/${it.person?.id}`}>{fullName(it.person)}</Link>
                {it.adoptive && <span className="tag tag-adoptive">adoptive</span>}
                {it.note && <span className="small muted">{it.note}</span>}
              </span>
              {canEdit && (
                <button className="btn btn-sm btn-ghost" onClick={it.onRemove} aria-label={`${it.removeLabel || 'Remove link to'} ${fullName(it.person)}`}>
                  {it.removeLabel || 'Remove'}
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}

function AddLinkModal({ kind, member, members, treeId, onClose, onDone }) {
  const toast = useToast()
  const navigate = useNavigate()
  const [otherId, setOtherId] = useState('')
  const [type, setType] = useState('biological')
  const [dateMarried, setDateMarried] = useState('')
  const action = useAction(async () => {
    const other = Number(otherId)
    if (kind === 'parent') return api.addParentLink(treeId, { parentId: other, childId: member.id, type })
    if (kind === 'child') return api.addParentLink(treeId, { parentId: member.id, childId: other, type })
    return api.addMarriage(treeId, { spouse1Id: member.id, spouse2Id: other, dateMarried: dateMarried || null })
  })
  const choices = members.filter((p) => p.id !== member.id).sort((a, b) => fullName(a).localeCompare(fullName(b)))
  const newParam = { parent: 'parentOf', child: 'childOf', spouse: 'spouseOf' }[kind]

  const submit = async (e) => {
    e.preventDefault()
    if (!otherId) return
    const r = await action.run()
    if (r) {
      toast(kind === 'spouse' ? 'Spouse added' : `${kind === 'parent' ? 'Parent' : 'Child'} linked`)
      onDone()
    }
  }

  return (
    <Modal title={`Add a ${kind} for ${member.firstName}`} onClose={onClose}>
      <form className="form-grid" onSubmit={submit}>
        <FormError error={action.error} />
        <Field label={`Choose someone already in the tree`}>
          {(p) => (
            <select {...p} className="input" value={otherId} onChange={(e) => setOtherId(e.target.value)} required>
              <option value="">Select a person</option>
              {choices.map((c) => <option key={c.id} value={c.id}>{fullName(c)}{c.birthDate ? ` (b. ${c.birthDate.slice(0, 4)})` : ''}</option>)}
            </select>
          )}
        </Field>
        {kind !== 'spouse' ? (
          <fieldset className="field">
            <legend className="label">Link type</legend>
            <div className="segmented">
              <label><input type="radio" name="t" checked={type === 'biological'} onChange={() => setType('biological')} />Biological</label>
              <label><input type="radio" name="t" checked={type === 'adoptive'} onChange={() => setType('adoptive')} />Adoptive</label>
            </div>
            <span className="hint">Both count the same when working out relationships. Adoptive links are labelled in the tree.</span>
          </fieldset>
        ) : (
          <Field label="Date married (optional)">
            {(p) => <input {...p} className="input" type="date" value={dateMarried} onChange={(e) => setDateMarried(e.target.value)} />}
          </Field>
        )}
        <div className="form-actions" style={{ justifyContent: 'space-between' }}>
          <button type="button" className="btn btn-ghost" onClick={() => navigate(`/trees/${treeId}/people/new?${newParam}=${member.id}`)}>
            Add someone new instead
          </button>
          <span style={{ display: 'flex', gap: '0.5rem' }}>
            <button type="button" className="btn" onClick={onClose}>Cancel</button>
            <button className="btn btn-primary" disabled={!otherId || action.pending}>{action.pending ? 'Linking…' : `Add ${kind}`}</button>
          </span>
        </div>
      </form>
    </Modal>
  )
}

function groupRelationships(list) {
  const map = new Map()
  for (const r of list) {
    if (!map.has(r.category)) map.set(r.category, [])
    map.get(r.category).push(r)
  }
  return CATEGORY_ORDER.filter((c) => map.has(c)).map((c) => [c, map.get(c)])
}
