// A stand-in for Dev 1's relationship engine so the UI can be built before the real API is wired.
// It follows the same rules as the checklist: current spouses only, full siblings only,
// biological and adoptive links are traversed identically (but flagged), gendered labels.
// The real labels/lineage codes come from the backend — this file is deleted from the
// picture once VITE_BACKEND=dotnet.

export function buildIndex(members, parentLinks, marriages) {
  const byId = new Map(members.filter((p) => p && p.id != null).map((p) => [p.id, p]))
  const parents = new Map()
  const children = new Map()
  const seenLinks = new Set()
  for (const l of parentLinks) {
    if (!l || !byId.has(l.parentId) || !byId.has(l.childId) || l.parentId === l.childId) continue
    const key = `${l.parentId}:${l.childId}`
    if (seenLinks.has(key)) continue
    seenLinks.add(key)
    if (!parents.has(l.childId)) parents.set(l.childId, [])
    if (!children.has(l.parentId)) children.set(l.parentId, [])
    parents.get(l.childId).push(l)
    children.get(l.parentId).push(l)
  }
  const spouse = new Map()
  for (const mm of marriages) {
    if (!mm || mm.dateDivorced || mm.spouse1Id === mm.spouse2Id || !byId.has(mm.spouse1Id) || !byId.has(mm.spouse2Id)) continue
    // The API supports one current spouse. Do not build asymmetric indexes for bad data.
    if (spouse.has(mm.spouse1Id) || spouse.has(mm.spouse2Id)) continue
    spouse.set(mm.spouse1Id, mm.spouse2Id)
    spouse.set(mm.spouse2Id, mm.spouse1Id)
  }
  return { byId, parents, children, spouse }
}

// BFS upward. Returns Map(ancestorId -> { dist, via, adoptive })
// `via` is the start person's parent the path goes through (decides paternal/maternal).
function ancestors(idx, start) {
  const out = new Map([[start, { dist: 0, via: null, below: null, adoptive: false }]])
  const queue = [start]
  for (let cursor = 0; cursor < queue.length; cursor++) {
    const cur = queue[cursor]
    const info = out.get(cur)
    for (const link of idx.parents.get(cur) || []) {
      if (out.has(link.parentId)) continue // first visit is shortest; also stops cycles
      out.set(link.parentId, {
        dist: info.dist + 1,
        via: info.dist === 0 ? link.parentId : info.via,
        below: cur,
        adoptive: info.adoptive || link.type === 'adoptive',
      })
      queue.push(link.parentId)
    }
  }
  return out
}

const g = (gender, male, female, neutral) => (gender === 'male' ? male : gender === 'female' ? female : neutral)
const greats = (n) => (n <= 0 ? '' : n === 1 ? 'Great-' : `${'Great-'.repeat(n)}`)
const ordinal = (n) => ['Zeroth', 'First', 'Second', 'Third', 'Fourth', 'Fifth'][n] || `${n}th`
const removed = (n) => (n === 0 ? '' : n === 1 ? ' once removed' : n === 2 ? ' twice removed' : ` ${n} times removed`)
const cap = (s) => s.charAt(0).toUpperCase() + s.slice(1)

function fullSiblings(idx, a, b) {
  const pa = (idx.parents.get(a) || []).map((l) => l.parentId).sort()
  const pb = (idx.parents.get(b) || []).map((l) => l.parentId).sort()
  return pa.length === 2 && pb.length === 2 && pa[0] === pb[0] && pa[1] === pb[1]
}

// Blood relationship of `to` from `from`'s point of view.
function blood(idx, from, to) {
  const A = ancestors(idx, from)
  const B = ancestors(idx, to)
  let best = null
  for (const [cid, ia] of A) {
    const ib = B.get(cid)
    if (!ib) continue
    // Every collateral path must pass through a confirmed full-sibling pair.
    // This also excludes half-aunts/nieces/cousins; direct single-parent ancestry
    // remains valid because one distance is zero in ancestor/descendant paths.
    if (ia.dist > 0 && ib.dist > 0 && !fullSiblings(idx, ia.below, ib.below)) continue
    const total = ia.dist + ib.dist
    if (!best || total < best.total) best = { cid, a: ia.dist, b: ib.dist, ia, ib, total }
  }
  if (!best) return null
  const { a, b, ia, ib } = best
  const target = idx.byId.get(to)
  const gender = target?.gender
  const viaPerson = ia.via ? idx.byId.get(ia.via) : null
  const side = a >= 2 && viaPerson ? (viaPerson.gender === 'male' ? 'paternal' : viaPerson.gender === 'female' ? 'maternal' : null) : null
  const sidePrefix = side ? `${cap(side)} ` : ''
  const adoptive = ia.adoptive || ib.adoptive
  const sideCode = side === 'maternal' ? 2 : 1
  const code = (x, y) => (x < 10 && y < 10 ? sideCode * 100 + x * 10 + y : null)

  if (a === 0 && b === 0) return null
  if (a === 0) {
    // `to` is a descendant
    const label = b === 1 ? g(gender, 'Son', 'Daughter', 'Child') : `${greats(b - 2)}${g(gender, 'Grandson', 'Granddaughter', 'Grandchild').toLowerCase()}`
    return { lineage: b, label: cap(label), category: b === 1 ? 'child' : 'grandchild', side: null, adoptive }
  }
  if (b === 0) {
    // `to` is an ancestor
    if (a === 1) return { lineage: null, label: g(gender, 'Father', 'Mother', 'Parent'), category: 'parent', side: null, adoptive }
    const base = `${greats(a - 2)}${g(gender, 'grandfather', 'grandmother', 'grandparent')}`
    return { lineage: null, label: `${sidePrefix}${sidePrefix ? base : cap(base)}`, category: 'grandparent', side, adoptive }
  }
  if (a === 1 && b === 1) {
    if (!fullSiblings(idx, from, to)) return null // half-siblings are out of scope
    return { lineage: null, label: g(gender, 'Brother', 'Sister', 'Sibling'), category: 'sibling', side: null, adoptive }
  }
  if (a === 1) {
    // niece / nephew line
    const n = b - 2
    const base = n === 0 ? g(gender, 'Nephew', 'Niece', 'Nibling') : `${greats(n - 1)}grand${g(gender, 'nephew', 'niece', 'nibling')}`
    return { lineage: code(a, b), label: cap(base), category: 'niece_nephew', side: null, adoptive }
  }
  if (b === 1) {
    // aunt / uncle line
    const n = a - 2
    const word = g(gender, 'uncle', 'aunt', 'aunt/uncle')
    const base = n === 0 ? word : `${greats(n - 1)}grand-${word}`
    return { lineage: code(a, b), label: `${sidePrefix}${sidePrefix ? base : cap(base)}`, category: 'aunt_uncle', side, adoptive }
  }
  const degree = Math.min(a, b) - 1
  const base = `${ordinal(degree).toLowerCase()} cousin${removed(Math.abs(a - b))}`
  return { lineage: code(a, b), label: `${sidePrefix}${sidePrefix ? base : cap(base)}`, category: 'cousin', side, adoptive }
}

export function relationshipBetween(idx, from, to) {
  if (!idx.byId.has(from) || !idx.byId.has(to)) return null
  if (from === to) return { memberId: to, lineage: 0, label: 'You', category: 'self', side: null, isInLaw: false, isAdoptive: false }
  const target = idx.byId.get(to)
  if (!target) return null
  const gender = target.gender

  if (idx.spouse.get(from) === to) {
    return { memberId: to, lineage: 1000, label: g(gender, 'Husband', 'Wife', 'Spouse'), category: 'spouse', side: null, isInLaw: false, isAdoptive: false }
  }

  const b = blood(idx, from, to)
  if (b) return { memberId: to, lineage: b.lineage, label: b.label, category: b.category, side: b.side, isInLaw: false, isAdoptive: b.adoptive }

  // First-degree in-laws
  const mySpouse = idx.spouse.get(from)
  if (mySpouse) {
    const viaSpouse = blood(idx, mySpouse, to)
    if (viaSpouse?.category === 'parent') return inLaw(to, g(gender, 'Father-in-law', 'Mother-in-law', 'Parent-in-law'), viaSpouse.adoptive)
    if (viaSpouse?.category === 'sibling') return inLaw(to, g(gender, 'Brother-in-law', 'Sister-in-law', 'Sibling-in-law'), viaSpouse.adoptive)
  }
  const theirSpouse = idx.spouse.get(to)
  if (theirSpouse) {
    const toSpouse = blood(idx, from, theirSpouse)
    if (toSpouse?.category === 'child') return inLaw(to, g(gender, 'Son-in-law', 'Daughter-in-law', 'Child-in-law'), toSpouse.adoptive)
    if (toSpouse?.category === 'sibling') return inLaw(to, g(gender, 'Brother-in-law', 'Sister-in-law', 'Sibling-in-law'), toSpouse.adoptive)
  }
  return null
}

const inLaw = (memberId, label, isAdoptive) => ({ memberId, lineage: null, label, category: 'in_law', side: null, isInLaw: true, isAdoptive: Boolean(isAdoptive) })

export function relationshipsFrom(idx, from) {
  const out = []
  for (const id of idx.byId.keys()) {
    if (id === from) continue
    const r = relationshipBetween(idx, from, id)
    if (r) out.push(r)
  }
  return out
}

// Would adding parent -> child create a cycle? (child is already an ancestor of parent)
export function createsCycle(idx, parentId, childId) {
  if (parentId === childId) return true
  return ancestors(idx, parentId).has(childId)
}
