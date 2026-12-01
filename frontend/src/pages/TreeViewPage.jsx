import { useEffect, useId, useMemo, useRef, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { api, USE_DOTNET } from '../api'
import { useApi } from '../hooks/useApi'
import { useTree } from './TreeShell'
import { useToast } from '../context/ToastContext'
import FamilyTreeChart, { PANEL_INSET } from '../components/FamilyTreeChart'
import { Empty, ErrorState, Loading } from '../components/States'
import { layoutFamily, pathBetween } from '../utils/familyLayout'
import { CATEGORY_LABEL, CATEGORY_ORDER, fullName, lifespan } from '../utils/format'
import { THEMES } from '../utils/themes'
import './TreeViewPage.css'

const panelInset = () => PANEL_INSET

export default function TreeViewPage() {
  const { tree, treeId, canEdit, setTree } = useTree()
  const toast = useToast()
  const [params, setParams] = useSearchParams()
  const chartRef = useRef(null)

  const graph = useApi(() => api.getGraph(treeId), [treeId])
  const prepared = useMemo(() => {
    if (!graph.data) return { layout: null, error: null }
    try { return { layout: layoutFamily(graph.data), error: null } }
    catch (error) { return { layout: null, error } }
  }, [graph.data])
  const layout = prepared.layout

  // Perspective (whose point of view labels are from) and selection live in the URL so they can be shared
  const perspectiveId = [Number(params.get('from')), tree.viewerMemberId, tree.rootMemberId, layout?.nodes[0]?.id].find((id) => layout?.byId.has(id)) ?? null
  const selectedId = Number(params.get('focus')) || null
  const setParam = (key, value) => {
    const next = new URLSearchParams(params)
    if (value == null) next.delete(key)
    else next.set(key, String(value))
    setParams(next, { replace: true })
  }

  const rels = useApi(() => (perspectiveId ? api.getRelationships(treeId, perspectiveId) : Promise.resolve([])), [treeId, perspectiveId])
  const relations = useMemo(() => new Map((rels.data || []).map((r) => [r.memberId, r])), [rels.data])

  const [category, setCategory] = useState('')
  const [previewTheme, setPreviewTheme] = useState(null)
  const [themePending, setThemePending] = useState(false)
  const theme = (!canEdit && previewTheme) || tree.theme || 'ink'

  const path = useMemo(() => (layout && selectedId ? pathBetween(layout, perspectiveId, selectedId) : { nodes: new Set(), edges: new Set(), order: [] }), [layout, perspectiveId, selectedId])

  // Center on ?focus= when arriving from another page (after first layout)
  const centred = useRef(false)
  useEffect(() => {
    if (layout && selectedId && !centred.current) {
      centred.current = true
      requestAnimationFrame(() => chartRef.current?.centerOn(selectedId, panelInset()))
    }
  }, [layout, selectedId])

  const categories = useMemo(() => CATEGORY_ORDER.filter((c) => (rels.data || []).some((r) => r.category === c)), [rels.data])

  const changeTheme = async (value) => {
    if (!canEdit) { setPreviewTheme(value); return }
    setThemePending(true)
    try {
      const t = await api.updateTree(treeId, { theme: value })
      setTree(t)
    } catch (e) {
      toast(e.message, 'error')
    } finally {
      setThemePending(false)
    }
  }

  if (graph.loading && !graph.data) return <Loading label="Drawing the tree…" />
  if (graph.error || prepared.error) return <ErrorState error={graph.error || prepared.error} onRetry={graph.reload} />
  if (!layout) return <Loading label="Drawing the tree…" />
  if (layout.nodes.length === 0) {
    return (
      <main className="page">
        <Empty
          title="This tree is empty"
          action={canEdit && <Link className="btn btn-primary" to={`/trees/${treeId}/people/new?first=1`}>Add the first person</Link>}
        >
          {canEdit ? 'Start with yourself. Then add parents, a spouse and children from your profile.' : 'Nobody has been added yet.'}
        </Empty>
      </main>
    )
  }

  const selected = selectedId ? layout.byId.get(selectedId) : null
  const perspective = layout.byId.get(perspectiveId)

  return (
    <div className="treeview">
      <div className="treeview-bar" role="toolbar" aria-label="Tree controls">
        <PersonSearch
          nodes={layout.nodes}
          relations={relations}
          onPick={(id) => {
            setParam('focus', id)
            chartRef.current?.centerOn(id, panelInset())
          }}
        />
        <label className="ctl">
          <span>Seen from</span>
          <select className="input" value={perspectiveId ?? ''} onChange={(e) => setParam('from', e.target.value)}>
            {[...layout.nodes].sort((a, b) => fullName(a).localeCompare(fullName(b))).map((n) => (
              <option key={n.id} value={n.id}>{fullName(n)}</option>
            ))}
          </select>
        </label>
        <label className="ctl">
          <span>Highlight</span>
          <select className="input" value={category} onChange={(e) => setCategory(e.target.value)}>
            <option value="">Everyone</option>
            {categories.map((c) => <option key={c} value={c}>{CATEGORY_LABEL[c]}</option>)}
          </select>
        </label>
        {!USE_DOTNET && <label className="ctl">
          <span>Template</span>
          <select className="input" value={theme} disabled={themePending} onChange={(e) => changeTheme(e.target.value)}>
            {THEMES.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
          </select>
        </label>}
        <span className="treeview-bar-spacer" />
        <div className="zoom" role="group" aria-label="Zoom">
          <button className="btn btn-icon" onClick={() => chartRef.current?.zoomOut()} aria-label="Zoom out">−</button>
          <button className="btn btn-icon" onClick={() => chartRef.current?.zoomIn()} aria-label="Zoom in">+</button>
          <button className="btn btn-sm" onClick={() => chartRef.current?.fit(selected ? panelInset() : 0)}>Fit</button>
          {perspective && <button className="btn btn-sm" onClick={() => chartRef.current?.centerOn(perspective.id, selected ? panelInset() : 0)}>Go to {perspective.firstName}</button>}
        </div>
      </div>

      <div className="treeview-body">
        <FamilyTreeChart
          key={treeId}
          ref={chartRef}
          layout={layout}
          relations={relations}
          perspectiveId={perspectiveId}
          selectedId={selectedId}
          highlightCategory={category}
          path={path}
          theme={theme}
          onSelect={(id) => setParam('focus', id)}
        />
        <Legend />
        {(layout.warnings?.length > 0 || rels.error) && (
          <div className="treeview-alert">
            {layout.warnings?.length > 0 && <div className="alert alert-warn" role="status">Some family links need attention. {layout.warnings.join(' ')}</div>}
            {rels.error && <div className="alert alert-error" role="alert">Relationships couldn’t be calculated: {rels.error.message}</div>}
          </div>
        )}

        {selected && (
          <aside className="person-panel" aria-label={`${fullName(selected)} details`}>
            <button className="btn btn-ghost btn-sm close" onClick={() => setParam('focus', null)} aria-label="Close details">✕</button>
            <h2>{fullName(selected)}</h2>
            <p className="dates">{lifespan(selected) || 'Dates unknown'}</p>
            <RelationSummary
              selected={selected}
              perspective={perspective}
              relation={relations.get(selected.id)}
              pathOrder={path.order}
              byId={layout.byId}
            />
            <div className="panel-actions">
              <Link className="btn btn-primary" to={`/trees/${treeId}/people/${selected.id}`}>Open profile</Link>
              {selected.id !== perspectiveId && (
                <button className="btn" onClick={() => setParams(new URLSearchParams({ from: selected.id, focus: selected.id }), { replace: true })}>
                  See the tree from {selected.firstName}
                </button>
              )}
            </div>
            {canEdit && (
              <div className="panel-add">
                <span className="small muted">Add to {selected.firstName}’s family</span>
                <div>
                  {(layout.parentsOf.get(selected.id)?.length ?? 0) < 2 && <Link className="btn btn-sm" to={`/trees/${treeId}/people/new?parentOf=${selected.id}`}>Parent</Link>}
                  {!layout.spouseOf.has(selected.id) && <Link className="btn btn-sm" to={`/trees/${treeId}/people/new?spouseOf=${selected.id}`}>Spouse</Link>}
                  <Link className="btn btn-sm" to={`/trees/${treeId}/people/new?childOf=${selected.id}`}>Child</Link>
                </div>
              </div>
            )}
          </aside>
        )}
      </div>
    </div>
  )
}

function RelationSummary({ selected, perspective, relation, pathOrder, byId }) {
  if (!perspective) return null
  if (selected.id === perspective.id) {
    return <p className="rel-line">Labels in the tree are from {selected.firstName}’s point of view.</p>
  }
  const via = pathOrder.slice(1, -1).map((id) => byId.get(id)?.firstName).filter(Boolean)
  return (
    <div className="rel-summary">
      <p className="rel-line">
        {relation ? (
          <>
            <strong>{relation.label}</strong> of {perspective.firstName}
          </>
        ) : (
          <>No calculated relationship to {perspective.firstName}</>
        )}
      </p>
      <div className="tree-meta">
        {relation?.side && <span className="tag">{relation.side === 'paternal' ? 'Father’s side' : 'Mother’s side'}</span>}
        {relation?.isInLaw && <span className="tag tag-inlaw">In-law</span>}
        {relation?.isAdoptive && <span className="tag tag-adoptive">Through adoption</span>}
      </div>
      {via.length > 0 && <p className="small muted">Connected through {listJoin(via)}. The path is highlighted in the tree.</p>}
      {!relation && pathOrder.length === 0 && <p className="small muted">They aren’t connected by any family links yet.</p>}
      {!relation && pathOrder.length > 0 && <p className="small muted">They’re connected, but this relationship is outside what the tree calculates (for example, a cousin’s in-law).</p>}
    </div>
  )
}

const listJoin = (xs) => (xs.length <= 1 ? xs.join('') : `${xs.slice(0, -1).join(', ')} and ${xs[xs.length - 1]}`)

function Legend() {
  return (
    <div className="legend" aria-hidden="true">
      <span><svg width="26" height="8"><line x1="0" y1="4" x2="26" y2="4" className="lg-bio" /></svg>Parent and child</span>
      <span><svg width="26" height="8"><line x1="0" y1="4" x2="26" y2="4" className="lg-adopt" /></svg>Adoptive</span>
      <span><svg width="26" height="10"><line x1="0" y1="5" x2="26" y2="5" className="lg-mar" /><circle cx="13" cy="5" r="3" className="lg-mar-c" /></svg>Married</span>
      <span><svg width="26" height="8"><line x1="0" y1="4" x2="26" y2="4" className="lg-path" /></svg>How they’re related</span>
    </div>
  )
}

// Accessible combobox: type a name, arrow through matches, Enter to jump to them.
function PersonSearch({ nodes, relations, onPick }) {
  const [q, setQ] = useState('')
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(0)
  const listId = useId()
  const matches = useMemo(() => {
    const n = q.trim().toLowerCase()
    if (!n) return []
    return nodes
      .filter((p) => fullName(p).toLowerCase().includes(n) || (relations.get(p.id)?.label || '').toLowerCase().includes(n))
      .slice(0, 8)
  }, [q, nodes, relations])

  const pick = (p) => {
    onPick(p.id)
    setQ('')
    setOpen(false)
  }
  return (
    <div className="search">
      <input
        className="input"
        type="search"
        role="combobox"
        aria-expanded={open && matches.length > 0}
        aria-controls={listId}
        aria-activedescendant={open && matches[active] ? `${listId}-${matches[active].id}` : undefined}
        aria-label="Find a person"
        placeholder="Find a person or “cousin”"
        value={q}
        onChange={(e) => {
          setQ(e.target.value)
          setOpen(true)
          setActive(0)
        }}
        onFocus={() => setOpen(true)}
        onBlur={() => setTimeout(() => setOpen(false), 120)}
        onKeyDown={(e) => {
          if (e.key === 'ArrowDown') {
            e.preventDefault()
            setActive((a) => Math.min(a + 1, matches.length - 1))
          } else if (e.key === 'ArrowUp') {
            e.preventDefault()
            setActive((a) => Math.max(a - 1, 0))
          } else if (e.key === 'Enter' && matches[active]) {
            e.preventDefault()
            pick(matches[active])
          } else if (e.key === 'Escape') setOpen(false)
        }}
      />
      {open && q && (
        <ul className="search-list" role="listbox" id={listId}>
          {matches.length === 0 && <li className="search-empty">No one matches “{q}”</li>}
          {matches.map((p, i) => (
            <li
              key={p.id}
              id={`${listId}-${p.id}`}
              role="option"
              aria-selected={i === active}
              className={i === active ? 'active' : ''}
              onMouseDown={(e) => {
                e.preventDefault()
                pick(p)
              }}
              onMouseEnter={() => setActive(i)}
            >
              <span>{fullName(p)}</span>
              <span className="small muted">{relations.get(p.id)?.label || lifespan(p)}</span>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
