import { createContext, useContext } from 'react'
import { Link, Navigate, NavLink, Outlet, useLocation, useParams } from 'react-router-dom'
import { api } from '../api'
import { useApi } from '../hooks/useApi'
import { ErrorState, Loading } from '../components/States'
import { canEdit, isOwner, ROLE_LABEL } from '../utils/format'

const TreeContext = createContext(null)
// eslint-disable-next-line react-refresh/only-export-components
export const useTree = () => useContext(TreeContext)

export default function TreeShell() {
  const { treeId } = useParams()
  const id = Number(treeId)
  const { data: tree, loading, error, reload, setData } = useApi(() => api.getTree(id), [id])
  const location = useLocation()
  const path = location.pathname.replace(/\/+$/, '')
  const onCanvas = path === `/trees/${id}`

  if (loading && !tree) return <Loading label="Opening tree…" />
  if (error?.status === 401) return <Navigate to="/login" state={{ from: location.pathname + location.search }} replace />
  if (error) return <ErrorState error={error} onRetry={reload} />
  if (!tree) return <Loading label="Opening tree…" />

  const mayEdit = canEdit(tree.role)
  const editOnlyPage = path === `/trees/${id}/settings` ||
    path === `/trees/${id}/invitations` ||
    new RegExp(`^/trees/${id}/people/(?:new|[^/]+/edit)$`).test(path)
  if (!mayEdit && editOnlyPage) return <Navigate to={`/trees/${id}`} replace />

  const ctx = { tree, treeId: id, role: tree.role, canEdit: mayEdit, isOwner: isOwner(tree.role), reloadTree: reload, setTree: setData }
  return (
    <TreeContext.Provider value={ctx}>
      <div className={onCanvas ? 'tree-shell tree-shell-canvas' : 'tree-shell'}>
        <div className="tree-shell-head">
          <div className="tree-shell-title">
            <Link to="/trees" className="muted small">Trees</Link>
            <span className="muted small" aria-hidden="true">/</span>
            <h1>{tree.name}</h1>
            <span className={`tag tag-${tree.role}`}>{ROLE_LABEL[tree.role]}</span>
          </div>
          <nav className="tabs" aria-label="Tree sections">
            <NavLink to={`/trees/${id}`} end>Tree</NavLink>
            <NavLink to={`/trees/${id}/people`}>People</NavLink>
            {ctx.canEdit && <NavLink to={`/trees/${id}/invitations`}>Invitations</NavLink>}
            {ctx.canEdit && <NavLink to={`/trees/${id}/settings`}>Settings</NavLink>}
          </nav>
        </div>
        <Outlet key={location.pathname} />
      </div>
    </TreeContext.Provider>
  )
}
