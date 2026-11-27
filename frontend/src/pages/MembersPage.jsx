import { useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api'
import { useApi } from '../hooks/useApi'
import { useTree } from './TreeShell'
import { Empty, ErrorState, Loading } from '../components/States'
import Avatar from '../components/Avatar'
import { fullName, lifespan } from '../utils/format'

export default function MembersPage() {
  const { treeId, canEdit, tree } = useTree()
  const { data: members, loading, error, reload } = useApi(() => api.listMembers(treeId), [treeId])
  const [q, setQ] = useState('')
  const [sort, setSort] = useState('name')

  const rows = useMemo(() => {
    if (!members) return []
    const needle = q.trim().toLowerCase()
    const list = needle ? members.filter((m) => fullName(m).toLowerCase().includes(needle) || (m.birthPlace || '').toLowerCase().includes(needle)) : [...members]
    list.sort((a, b) =>
      sort === 'born'
        ? (a.birthDate || '9999').localeCompare(b.birthDate || '9999')
        : (a.lastName || '').localeCompare(b.lastName || '') || a.firstName.localeCompare(b.firstName),
    )
    return list
  }, [members, q, sort])

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h2>People</h2>
          <p>{members ? `${members.length} ${members.length === 1 ? 'person' : 'people'} in ${tree.name}.` : ' '}</p>
        </div>
        {canEdit && (
          <Link className="btn btn-primary" to={`/trees/${treeId}/people/new`}>
            Add person
          </Link>
        )}
      </div>

      {loading && <Loading />}
      {error && <ErrorState error={error} onRetry={reload} />}
      {members && members.length === 0 && (
        <Empty
          title="No one here yet"
          action={canEdit && <Link className="btn btn-primary" to={`/trees/${treeId}/people/new?first=1`}>Add the first person</Link>}
        >
          {canEdit ? 'Most people start with themselves, then add parents and siblings.' : 'The owner hasn’t added anyone to this tree yet.'}
        </Empty>
      )}
      {members && members.length > 0 && (
        <>
          <div className="toolbar">
            <input className="input" type="search" placeholder="Search by name or place" aria-label="Search people" value={q} onChange={(e) => setQ(e.target.value)} />
            <label className="small muted">
              Sort by{' '}
              <select className="input" style={{ width: 'auto', display: 'inline-block' }} value={sort} onChange={(e) => setSort(e.target.value)}>
                <option value="name">Last name</option>
                <option value="born">Birth date</option>
              </select>
            </label>
          </div>
          {rows.length === 0 ? (
            <Empty title="No matches">No one matches “{q}”. Check the spelling or clear the search.</Empty>
          ) : (
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>Name</th>
                    <th>Years</th>
                    <th>Place of birth</th>
                    <th><span className="sr-only">Actions</span></th>
                  </tr>
                </thead>
                <tbody>
                  {rows.map((m) => (
                    <tr key={m.id}>
                      <td>
                        <div className="person-cell">
                          <Avatar person={m} size={32} />
                          <Link className="name" to={`/trees/${treeId}/people/${m.id}`}>{fullName(m)}</Link>
                          {tree.rootMemberId === m.id && <span className="tag">Tree starts here</span>}
                        </div>
                      </td>
                      <td>{lifespan(m) || <span className="muted">—</span>}</td>
                      <td>{m.hiddenFields.includes('birthPlace') ? <span className="hidden-val">Hidden</span> : m.birthPlace || <span className="muted">—</span>}</td>
                      <td style={{ textAlign: 'right' }}>
                        <Link className="btn btn-sm btn-ghost" to={`/trees/${treeId}?focus=${m.id}`}>Show in tree</Link>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </>
      )}
    </main>
  )
}
