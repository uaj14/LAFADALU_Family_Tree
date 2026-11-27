// Read-only adapter for the ASP.NET backend on the feature-tree branch.
// That backend exposes plain table endpoints (/api/FamilyTrees, /api/FamilyMembers,
// /api/ParentChild, /api/Marriages) rather than the CONTRACT.md routes, and has no
// authentication yet. This adapter reads those tables and reshapes them into the
// contract shapes the pages already use. Writes are reported as not yet supported.
// Delete this file once the backend implements CONTRACT.md and use http.js instead.
import { ApiError } from './errors'
import { buildIndex, relationshipBetween, relationshipsFrom } from './mock/relationships'

const BASE = (import.meta.env.VITE_API_URL || '/api').replace(/\/+$/, '')
const ROLE = 'viewer'
const DEFAULT_VISIBILITY = { birth: 'members', death: 'members', photo: 'members', biography: 'contributors' }
const LOCAL_USER = { id: 1, email: 'local@lafadalu.dev', displayName: 'Local developer' }

async function getJson(path, notFoundMessage) {
  let response
  let raw
  try {
    response = await fetch(`${BASE}${path}`, { headers: { Accept: 'application/json' }, credentials: 'include' })
    raw = await response.text()
  } catch {
    throw new ApiError(0, 'Can’t reach the backend. Is the ASP.NET app running?')
  }
  if (response.status === 404) throw new ApiError(404, notFoundMessage || 'Not found.')
  if (!response.ok) throw new ApiError(response.status, `Backend request failed (${response.status}) for ${path}.`)
  try {
    return JSON.parse(raw)
  } catch {
    throw new ApiError(502, `Backend returned non-JSON for ${path}. Check BACKEND_URL and that the API route exists.`)
  }
}

const list = (value) => (Array.isArray(value) ? value : [])
const date = (value) => (typeof value === 'string' && /^\d{4}-\d{2}-\d{2}/.test(value) ? value.slice(0, 10) : null)
const year = (value) => (value ? Number(value.slice(0, 4)) : null)

// System.Text.Json sends enums as numbers unless a string converter is registered; accept both.
function gender(value) {
  const v = typeof value === 'string' ? value.toLowerCase() : value
  if (v === 1 || v === 'male') return 'male'
  if (v === 2 || v === 'female') return 'female'
  return 'unspecified'
}
function linkType(value) {
  const v = typeof value === 'string' ? value.toLowerCase() : value
  return v === 1 || v === 'adoptive' ? 'adoptive' : 'biological'
}

function shapeMember(m) {
  const birthDate = date(m.birthDate)
  const deathDate = date(m.deathDate)
  return {
    id: m.id,
    firstName: m.firstName || '',
    lastName: m.lastName || '',
    gender: gender(m.gender),
    birthDate,
    deathDate,
    birthPlace: '',
    photoUrl: m.photoUrl || '',
    biography: m.biography || '',
    isLiving: !deathDate,
    fieldVisibility: { ...DEFAULT_VISIBILITY },
    fieldVisibilityOverrides: {},
    hiddenFields: [],
  }
}

// The backend keys links and marriages by composite keys, so give each a stable
// synthetic id (position in a sorted list) for the UI's list rendering.
function treeData(treeId, members, parentRows, marriageRows) {
  const people = list(members).filter((m) => m.familyTreeId === treeId && !m.isArchived).map(shapeMember)
  const ids = new Set(people.map((p) => p.id))
  const parentLinks = list(parentRows)
    .filter((l) => l.familyTreeId === treeId && ids.has(l.parentId) && ids.has(l.childId))
    .sort((a, b) => a.parentId - b.parentId || a.childId - b.childId)
    .map((l, i) => ({ id: i + 1, parentId: l.parentId, childId: l.childId, type: linkType(l.type) }))
  const marriages = list(marriageRows)
    .filter((m) => m.familyTreeId === treeId && ids.has(m.spouse1Id) && ids.has(m.spouse2Id))
    .sort((a, b) => a.spouse1Id - b.spouse1Id || a.spouse2Id - b.spouse2Id)
    .map((m, i) => ({ id: i + 1, spouse1Id: m.spouse1Id, spouse2Id: m.spouse2Id, dateMarried: date(m.dateMarried), dateDivorced: date(m.dateDivorced) }))
  return { people, parentLinks, marriages }
}

async function loadTree(treeId) {
  const [tree, members, parentRows, marriageRows] = await Promise.all([
    getJson(`/FamilyTrees/${encodeURIComponent(treeId)}`, 'This tree does not exist.'),
    getJson('/FamilyMembers'),
    getJson('/ParentChild'),
    getJson('/Marriages'),
  ])
  return { tree, ...treeData(tree.id, members, parentRows, marriageRows) }
}

function shapeTree(tree, people) {
  return {
    id: tree.id,
    name: tree.name || `Tree ${tree.id}`,
    description: tree.description || '',
    visibility: 'private',
    theme: 'ink',
    role: ROLE,
    rootMemberId: people[0]?.id ?? null,
    viewerMemberId: null,
    memberCount: people.length,
    createdAt: date(tree.createdAt) || '',
    defaultFieldVisibility: { ...DEFAULT_VISIBILITY },
  }
}

function requirePerson(people, id) {
  const person = people.find((p) => p.id === id)
  if (!person) throw new ApiError(404, 'This person is not in the tree.')
  return person
}

const unsupported = () => {
  throw new ApiError(501, 'Editing isn’t connected to the database backend yet. This view is read-only.')
}

export const dotnetApi = {
  // The backend has no accounts yet, so a fixed local user is always signed in.
  login: async () => ({ token: null, user: LOCAL_USER }),
  register: async () => ({ token: null, user: LOCAL_USER }),
  logout: async () => null,
  me: async () => LOCAL_USER,

  listTrees: async () => {
    const [trees, members] = await Promise.all([getJson('/FamilyTrees'), getJson('/FamilyMembers')])
    return list(trees).map((t) => shapeTree(t, treeData(t.id, members, [], []).people))
  },
  getTree: async (treeId) => {
    const { tree, people } = await loadTree(treeId)
    return shapeTree(tree, people)
  },
  listMembers: async (treeId) => (await loadTree(treeId)).people,
  getMember: async (treeId, memberId) => requirePerson((await loadTree(treeId)).people, memberId),
  getMemberLinks: async (treeId, memberId) => {
    const { people, parentLinks, marriages } = await loadTree(treeId)
    requirePerson(people, memberId)
    return {
      parents: parentLinks.filter((l) => l.childId === memberId),
      children: parentLinks.filter((l) => l.parentId === memberId),
      spouses: marriages.filter((m) => m.spouse1Id === memberId || m.spouse2Id === memberId),
    }
  },
  getGraph: async (treeId) => {
    const { tree, people, parentLinks, marriages } = await loadTree(treeId)
    return {
      treeId: tree.id,
      nodes: people.map((p) => ({ id: p.id, firstName: p.firstName, lastName: p.lastName, gender: p.gender, birthYear: year(p.birthDate), deathYear: year(p.deathDate), isLiving: p.isLiving })),
      parentLinks,
      marriages: marriages.filter((m) => !m.dateDivorced).map(({ id, spouse1Id, spouse2Id }) => ({ id, spouse1Id, spouse2Id })),
    }
  },
  // Relationship labels are computed in the browser until the backend exposes them.
  getRelationships: async (treeId, memberId) => {
    const { people, parentLinks, marriages } = await loadTree(treeId)
    requirePerson(people, memberId)
    return relationshipsFrom(buildIndex(people, parentLinks, marriages), memberId)
  },
  getRelationship: async (treeId, from, to) => {
    const { people, parentLinks, marriages } = await loadTree(treeId)
    requirePerson(people, from)
    requirePerson(people, to)
    return relationshipBetween(buildIndex(people, parentLinks, marriages), from, to)
  },
  listAccess: async () => [{ userId: LOCAL_USER.id, displayName: LOCAL_USER.displayName, email: LOCAL_USER.email, role: ROLE, memberId: null }],
  listInvitations: async () => [],

  createTree: unsupported,
  updateTree: unsupported,
  deleteTree: unsupported,
  createMember: unsupported,
  updateMember: unsupported,
  deleteMember: unsupported,
  addParentLink: unsupported,
  removeParentLink: unsupported,
  addMarriage: unsupported,
  updateMarriage: unsupported,
  createInvitation: unsupported,
  revokeInvitation: unsupported,
  getInvitation: unsupported,
  acceptInvitation: unsupported,
  updateAccess: unsupported,
  removeAccess: unsupported,
}
