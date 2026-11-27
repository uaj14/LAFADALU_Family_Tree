// Turns the graph from GET /trees/{id}/graph into x/y positions for D3.
// A family tree isn't a tree (two parents, marriages across branches), so this is a small
// layered-graph layout: assign generations, order people within each generation so families
// stay together, then nudge x positions so parents sit above their children.

export const NODE_W = 176
export const NODE_H = 64
const COUPLE_GAP = 26
const UNIT_GAP = 44
export const ROW_H = 160

// Shared, testable camera geometry. Even a tiny viewport must never produce a
// negative/zero scale (for example when a details panel covers most of a phone).
export const MIN_SCALE = 0.005
export const MAX_SCALE = 2.5
export const clampScale = (value) => Math.max(MIN_SCALE, Math.min(MAX_SCALE, Number.isFinite(value) ? value : 1))
export function viewportSize(width, height, inset = 0, phone = false) {
  const w = Number.isFinite(width) && width > 0 ? width : 800
  const h = Number.isFinite(height) && height > 0 ? height : 600
  return { w: Math.max(1, w - (phone ? 0 : Math.max(0, inset))), h: Math.max(1, phone && inset ? h * 0.45 : h) }
}
export function fitScale(bounds, width, height) {
  const pad = Math.min(60, Math.max(0, Math.min(width, height) / 6))
  return clampScale(Math.min(1.2, Math.max(1, width - pad * 2) / Math.max(1, bounds.maxX - bounds.minX), Math.max(1, height - pad * 2) / Math.max(1, bounds.maxY - bounds.minY)))
}

// Longest-path generations on a DAG. A couple can optionally share a group.
// Unlike repeated relaxation this detects impossible constraints immediately.
function generations(nodes, parentLinks, marriages) {
  const groupOf = new Map(nodes.map((n) => [n.id, n.id]))
  for (const m of marriages) groupOf.set(m.spouse2Id, m.spouse1Id)
  const groups = new Map([...groupOf.values()].map((id) => [id, { children: new Set(), incoming: 0, gen: 0 }]))
  for (const link of parentLinks) {
    const parent = groupOf.get(link.parentId)
    const child = groupOf.get(link.childId)
    if (parent === child) return null
    if (!groups.get(parent).children.has(child)) {
      groups.get(parent).children.add(child)
      groups.get(child).incoming++
    }
  }
  const roots = [...groups.keys()].filter((id) => groups.get(id).incoming === 0)
  const queue = [...roots]
  for (let cursor = 0; cursor < queue.length; cursor++) {
    const group = groups.get(queue[cursor])
    for (const id of group.children) {
      const child = groups.get(id)
      child.gen = Math.max(child.gen, group.gen + 1)
      if (--child.incoming === 0) queue.push(id)
    }
  }
  if (queue.length !== groups.size) return null
  // A parentless married-in branch sits just above its first recorded child.
  for (const id of roots) {
    const group = groups.get(id)
    if (group.children.size) group.gen = Math.min(...[...group.children].map((child) => groups.get(child).gen)) - 1
  }
  return new Map(nodes.map((n) => [n.id, groups.get(groupOf.get(n.id)).gen]))
}

export function layoutFamily(graph) {
  if (!graph || !Array.isArray(graph.nodes) || !Array.isArray(graph.parentLinks) || !Array.isArray(graph.marriages)) {
    throw new Error('The server returned incomplete family-tree data. Please retry.')
  }
  const warnings = []
  const nodes = [...new Map(graph.nodes.filter((n) => n && n.id != null).map((n) => [n.id, { ...n }])).values()]
  const byId = new Map(nodes.map((n) => [n.id, n]))
  const parentLinks = [...new Map(graph.parentLinks.filter((l) => l && byId.has(l.parentId) && byId.has(l.childId)).map((l) => [`${l.parentId}:${l.childId}`, l])).values()]
  const marriages = []
  const married = new Set()
  for (const m of graph.marriages) {
    if (!m || m.dateDivorced || !byId.has(m.spouse1Id) || !byId.has(m.spouse2Id) || m.spouse1Id === m.spouse2Id) continue
    if (married.has(m.spouse1Id) || married.has(m.spouse2Id)) continue
    marriages.push(m)
    married.add(m.spouse1Id)
    married.add(m.spouse2Id)
  }
  if (nodes.length !== graph.nodes.length || parentLinks.length !== graph.parentLinks.length || marriages.length !== graph.marriages.length) {
    warnings.push('Some invalid or duplicate family links were omitted. Review the source data.')
  }
  const parentsOf = new Map()
  const childrenOf = new Map()
  const linkTypesOf = new Map()
  for (const l of parentLinks) {
    if (!parentsOf.has(l.childId)) parentsOf.set(l.childId, [])
    if (!linkTypesOf.has(l.childId)) linkTypesOf.set(l.childId, new Map())
    linkTypesOf.get(l.childId).set(l.parentId, l.type)
    if (!childrenOf.has(l.parentId)) childrenOf.set(l.parentId, [])
    parentsOf.get(l.childId).push(l.parentId)
    childrenOf.get(l.parentId).push(l.childId)
  }
  const spouseOf = new Map()
  for (const m of marriages) {
    spouseOf.set(m.spouse1Id, m.spouse2Id)
    spouseOf.set(m.spouse2Id, m.spouse1Id)
  }

  // ---- 1. generations ----
  let gen = generations(nodes, parentLinks, marriages)
  if (!gen) {
    gen = generations(nodes, parentLinks, [])
    if (!gen) throw new Error('This family tree contains a parent-child cycle. Correct the family links before drawing it.')
    warnings.push('Some spouses belong to different generation rows; their marriage links are drawn diagonally.')
  }
  // Disconnected people (no links at all) go to their own row group at the end of gen 0
  for (const n of nodes) {
    n.gen = gen.get(n.id)
    n.isolated = !parentsOf.has(n.id) && !childrenOf.has(n.id) && !spouseOf.has(n.id)
  }
  const maxGen = Math.max(0, ...nodes.map((n) => n.gen))

  // ---- 2. units: a current couple or a single person, per generation ----
  const unitOf = new Map()
  const rows = Array.from({ length: maxGen + 1 }, () => [])
  const birthKey = (n) => n.birthYear ?? 9999
  for (const n of [...nodes].sort((a, b) => birthKey(a) - birthKey(b) || a.id - b.id)) {
    if (unitOf.has(n.id)) continue
    const s = spouseOf.get(n.id)
    const members = s !== undefined && byId.get(s).gen === n.gen && !unitOf.has(s) ? [n.id, s] : [n.id]
    const unit = { members, gen: n.gen, x: 0, width: members.length * NODE_W + (members.length - 1) * COUPLE_GAP }
    members.forEach((id) => unitOf.set(id, unit))
    rows[n.gen].push(unit)
  }

  // Initial order: depth-first from the oldest generation so siblings start out together
  const order = new Map()
  let counter = 0
  const visit = (id, seen) => {
    const stack = [id]
    while (stack.length) {
      const current = stack.pop()
      if (seen.has(current)) continue
      const u = unitOf.get(current)
      u.members.forEach((member) => seen.add(member))
      if (!order.has(u)) order.set(u, counter++)
      const kids = [...new Set(u.members.flatMap((m) => childrenOf.get(m) || []))].sort((a, b) => birthKey(byId.get(a)) - birthKey(byId.get(b)))
      for (let i = kids.length - 1; i >= 0; i--) stack.push(kids[i])
    }
  }
  const seen = new Set()
  for (let g = 0; g <= maxGen; g++) for (const u of rows[g]) for (const m of u.members) visit(m, seen)
  for (const row of rows) {
    row.sort((a, b) => order.get(a) - order.get(b))
    // Isolated people at the far right
    row.sort((a, b) => Number(isolatedUnit(a)) - Number(isolatedUnit(b)))
  }
  function isolatedUnit(u) {
    return u.members.every((m) => byId.get(m).isolated)
  }

  // ---- 3. barycenter sweeps to reduce crossings ----
  const place = () => {
    for (const row of rows) {
      let x = 0
      for (const u of row) {
        u.x = x
        x += u.width + UNIT_GAP
      }
    }
  }
  const centerOf = (id) => {
    const u = unitOf.get(id)
    const i = u.members.indexOf(id)
    return u.x + i * (NODE_W + COUPLE_GAP) + NODE_W / 2
  }
  const mean = (arr) => (arr.length ? arr.reduce((s, v) => s + v, 0) / arr.length : null)
  place()
  // Sort key: where this unit's parents are; for people with no parents in the tree
  // (oldest generation, married-in spouses' families) where their children are.
  // Unlinked people always go to the far right.
  const keyFor = (u) => {
    if (isolatedUnit(u)) return Infinity
    return (
      mean(u.members.flatMap((m) => (parentsOf.get(m) || []).map(centerOf))) ??
      mean(u.members.flatMap((m) => (childrenOf.get(m) || []).map(centerOf))) ??
      u.x + u.width / 2
    )
  }
  for (let sweep = 0; sweep < 6; sweep++) {
    const gens = sweep % 2 === 0 ? [...rows.keys()] : [...rows.keys()].reverse()
    for (const g of gens) {
      const key = new Map(rows[g].map((u) => [u, keyFor(u)]))
      rows[g].sort((a, b) => key.get(a) - key.get(b))
      placeRow(rows[g])
    }
  }
  function placeRow(row) {
    let x = 0
    for (const u of row) {
      u.x = x
      x += u.width + UNIT_GAP
    }
  }

  // Inside a couple, put each spouse on the side of their own parents
  for (const row of rows) {
    for (const u of row) {
      if (u.members.length !== 2) continue
      const [a, b] = u.members
      const pa = mean((parentsOf.get(a) || []).map(centerOf))
      const pb = mean((parentsOf.get(b) || []).map(centerOf))
      if ((pa !== null && pb !== null && pa > pb) || (pa === null && pb !== null && pb < u.x + u.width / 2) || (pb === null && pa !== null && pa > u.x + u.width / 2)) {
        u.members = [b, a]
      }
    }
  }

  // ---- 4. x refinement: pull units toward the middle of their parents/children, no overlaps ----
  const unitCenter = (u) => u.x + u.width / 2
  // Keep row order and gaps; place each block of touching units as close as possible to where
  // its units want to be (merge overlapping clusters, centre each cluster on its mean wish).
  const resolve = (row, desired) => {
    const clusters = []
    for (const u of row) {
      const want = desired.get(u) - u.width / 2
      clusters.push({ units: [{ u, want, offset: 0 }], width: u.width, x: want })
      while (clusters.length > 1) {
        const cur = clusters[clusters.length - 1]
        const prev = clusters[clusters.length - 2]
        if (prev.x + prev.width + UNIT_GAP <= cur.x) break
        const base = prev.width + UNIT_GAP
        const units = [...prev.units, ...cur.units.map((x) => ({ ...x, offset: x.offset + base }))]
        const merged = { units, width: base + cur.width, x: mean(units.map((x) => x.want - x.offset)) }
        clusters.splice(clusters.length - 2, 2, merged)
      }
    }
    for (const c of clusters) for (const { u, offset } of c.units) u.x = c.x + offset
  }
  for (let iter = 0; iter < 8; iter++) {
    for (let g = 1; g <= maxGen; g++) {
      const desired = new Map(rows[g].map((u) => [u, (isolatedUnit(u) ? null : mean(u.members.flatMap((m) => (parentsOf.get(m) || []).map(centerOf)))) ?? unitCenter(u)]))
      resolve(rows[g], desired)
    }
    for (let g = maxGen - 1; g >= 0; g--) {
      const desired = new Map(rows[g].map((u) => [u, mean(u.members.flatMap((m) => (childrenOf.get(m) || []).map(centerOf))) ?? unitCenter(u)]))
      resolve(rows[g], desired)
    }
  }

  // ---- 5. final positions ----
  for (const row of rows) {
    for (const u of row) {
      u.members.forEach((id, i) => {
        const n = byId.get(id)
        n.x = u.x + i * (NODE_W + COUPLE_GAP)
        n.y = n.gen * ROW_H
      })
    }
  }

  // ---- edges ----
  const coupleKey = (a, b) => (a < b ? `${a}-${b}` : `${b}-${a}`)
  const couples = new Set(marriages.map((m) => coupleKey(m.spouse1Id, m.spouse2Id)))
  const marriageEdges = marriages
    .map((m) => {
      const a = byId.get(m.spouse1Id)
      const b = byId.get(m.spouse2Id)
      const [l, r] = a.x < b.x ? [a, b] : [b, a]
      return { id: `m-${coupleKey(a.id, b.id)}`, a: a.id, b: b.id, x1: l.x + NODE_W, x2: r.x, y1: l.y + NODE_H / 2, y2: r.y + NODE_H / 2 }
    })
    .filter(Boolean)

  const childEdges = []
  for (const [childId, parents] of parentsOf) {
    const c = byId.get(childId)
    const types = linkTypesOf.get(childId)
    // A shared connector is accurate only when both parent links have the same type
    // and the couple occupies the same generation. Mixed adoption stays separate.
    const isCouple = parents.length === 2 && couples.has(coupleKey(parents[0], parents[1])) && types.get(parents[0]) === types.get(parents[1]) && byId.get(parents[0]).gen === byId.get(parents[1]).gen
    const groups = isCouple ? [parents] : parents.map((p) => [p])
    for (const grp of groups) {
      const ps = grp.map((id) => byId.get(id))
      const sx = isCouple ? (Math.min(...ps.map((p) => p.x)) + NODE_W + Math.max(...ps.map((p) => p.x))) / 2 : ps[0].x + NODE_W / 2
      const sy = isCouple ? ps[0].y + NODE_H / 2 : ps[0].y + NODE_H
      const ex = c.x + NODE_W / 2
      const ey = c.y
      const busY = ey - (ROW_H - NODE_H) / 2
      childEdges.push({
        id: `c-${grp.join('-')}-${childId}`,
        parents: grp,
        child: childId,
        adoptive: grp.some((p) => types.get(p) === 'adoptive'),
        d: `M${sx},${sy}V${busY}H${ex}V${ey}`,
      })
    }
  }

  const xs = nodes.map((n) => n.x)
  const bounds = nodes.length
    ? { minX: Math.min(...xs), maxX: Math.max(...xs) + NODE_W, minY: 0, maxY: maxGen * ROW_H + NODE_H }
    : { minX: 0, maxX: 0, minY: 0, maxY: 0 }

  return { nodes, byId, marriageEdges, childEdges, maxGen, bounds, parentsOf, childrenOf, spouseOf, warnings }
}

// Shortest path between two people over parent/child and marriage links.
// Returns { nodes:Set, edges:Set } of ids used by the chart for highlighting.
export function pathBetween(layout, from, to) {
  const empty = { nodes: new Set(), edges: new Set(), order: [] }
  if (from == null || to == null || from === to || !layout.byId.has(from) || !layout.byId.has(to)) return empty
  const prev = new Map([[from, null]])
  const queue = [from]
  const neighbours = (id) => [
    ...(layout.parentsOf.get(id) || []).map((p) => ({ id: p, kind: 'pc', parent: p, child: id })),
    ...(layout.childrenOf.get(id) || []).map((c) => ({ id: c, kind: 'pc', parent: id, child: c })),
    ...(layout.spouseOf.has(id) ? [{ id: layout.spouseOf.get(id), kind: 'm' }] : []),
  ]
  for (let cursor = 0; cursor < queue.length; cursor++) {
    const cur = queue[cursor]
    if (cur === to) break
    for (const n of neighbours(cur)) {
      if (prev.has(n.id)) continue
      prev.set(n.id, { from: cur, ...n })
      queue.push(n.id)
    }
  }
  if (!prev.has(to)) return empty
  const nodes = new Set([to])
  const edges = new Set()
  const order = [to]
  let cur = to
  while (prev.get(cur)) {
    const step = prev.get(cur)
    nodes.add(step.from)
    order.push(step.from)
    if (step.kind === 'm') {
      const [a, b] = step.from < cur ? [step.from, cur] : [cur, step.from]
      edges.add(`m-${a}-${b}`)
    } else {
      // match the child edge drawn from this parent (couple or single)
      for (const e of layout.childEdges) if (e.child === step.child && e.parents.includes(step.parent)) edges.add(e.id)
    }
    cur = step.from
  }
  return { nodes, edges, order: order.reverse() }
}
