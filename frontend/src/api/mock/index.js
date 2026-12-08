// Browser-only demo adapter. This is not an authentication or privacy boundary:
// production must enforce the same contract on the server, outside the browser.
import { ApiError } from '../errors'
import { createSeed } from './seed'
import { VISIBILITY_GROUPS } from '../../utils/format'
import { buildIndex, relationshipBetween, relationshipsFrom, createsCycle } from './relationships'

const KEY = 'lafadalu-mock-db-v3'
const SESSION_KEY = 'lafadalu-mock-session'
const ROLE_KEY = 'lafadalu-mock-role-override'
const LATENCY = 180
const RANK = { public: -1, viewer: 0, contributor: 1, owner: 2 }
const LEVEL = { members: 0, contributors: 1, owners: 2 }
const DEFAULT_VISIBILITY = { birth: 'members', death: 'members', photo: 'members', biography: 'contributors' }
const MEMBER_FIELDS = ['firstName', 'lastName', 'gender', 'birthDate', 'deathDate', 'birthPlace', 'biography', 'photoUrl']
const TREE_FIELDS = ['name', 'description', 'visibility', 'theme', 'rootMemberId', 'defaultFieldVisibility']
const normalizeEmail = (email) => typeof email === 'string' ? email.trim().toLowerCase() : ''
const isEmail = (email) => /^\S+@\S+\.\S+$/.test(email)
const today = () => new Date().toISOString().slice(0, 10)
const addDays = (n) => new Date(Date.now() + n * 864e5).toISOString().slice(0, 10)
let db = load()

function readSaved() {
  try {
    const raw = JSON.parse(localStorage.getItem(KEY) || 'null')
    if (raw && ['users', 'trees', 'access', 'members', 'parentLinks', 'marriages', 'invitations'].every((k) => Array.isArray(raw[k])) && raw.nextIds) return raw
  } catch { /* Keep the current in-memory demo if storage cannot be read. */ }
  return null
}
function load() {
  return readSaved() || createSeed()
}
function save() {
  try { localStorage.setItem(KEY, JSON.stringify(db)) } catch { /* Demo still works in memory when storage is unavailable. */ }
}
export function resetMockData() {
  db = createSeed()
  setSession(null)
  setRoleOverride('')
  save()
}
const wait = (value) => {
  // Capture the result now, before another request can mutate the in-memory store.
  const snapshot = structuredClone(value)
  return new Promise((resolve) => setTimeout(() => resolve(snapshot), LATENCY))
}
const handler = (fn) => async (...args) => {
  // Other tabs may have signed in, accepted an invitation, or edited the demo.
  // Refresh before every operation so a stale tab does not overwrite newer data.
  // Unavailable/corrupt storage leaves this tab's in-memory fallback intact.
  const saved = readSaved()
  if (saved) db = saved
  try { return await fn(...args) } catch (error) {
    if (error instanceof ApiError) return new Promise((_, reject) => setTimeout(() => reject(error), LATENCY))
    throw error
  }
}
function currentUser() {
  try { return db.users.find((u) => u.id === Number(localStorage.getItem(SESSION_KEY))) || null } catch { return null }
}
function requireUser() {
  const user = currentUser()
  if (!user) throw new ApiError(401, 'Sign in to continue.')
  return user
}
function setSession(userId) {
  try {
    if (userId) localStorage.setItem(SESSION_KEY, String(userId))
    else localStorage.removeItem(SESSION_KEY)
  } catch { /* Browser-only demo storage. */ }
}
const publicUser = ({ id, email, displayName }) => ({ id, email, displayName })
export function getRoleOverride() {
  try { return localStorage.getItem(ROLE_KEY) || '' } catch { return '' }
}
export function setRoleOverride(role) {
  try {
    if (['viewer', 'contributor', 'owner'].includes(role)) localStorage.setItem(ROLE_KEY, role)
    else localStorage.removeItem(ROLE_KEY)
  } catch { /* Browser-only preview control. */ }
}
function roleFor(treeId) {
  const user = currentUser()
  const membership = user && db.access.find((a) => a.treeId === treeId && a.userId === user.id)
  if (!membership || !['viewer', 'contributor', 'owner'].includes(membership.role)) return null
  const preview = getRoleOverride()
  // Preview can reduce actual access, never turn an existing viewer into an owner.
  return Object.hasOwn(RANK, preview) && RANK[preview] < RANK[membership.role] ? preview : membership.role
}
const treeById = (id) => db.trees.find((t) => t.id === id)
function requireTree(treeId) {
  const tree = treeById(treeId)
  if (!tree) throw new ApiError(404, 'This tree does not exist.')
  return tree
}
function readGuard(treeId) {
  const tree = requireTree(treeId)
  const role = roleFor(treeId)
  if (role) return role
  if (tree.visibility === 'link') return 'public'
  if (!currentUser()) throw new ApiError(401, 'Sign in to open this private tree.')
  throw new ApiError(403, 'You do not have access to this tree.')
}
function guard(treeId, need = 'viewer') {
  requireTree(treeId)
  requireUser()
  const role = roleFor(treeId)
  if (!role || !Object.hasOwn(RANK, need) || RANK[role] < RANK[need]) {
    throw new ApiError(403, need === 'owner' ? 'Only a tree owner can do this.' : need === 'contributor' ? 'Only contributors and owners can do this.' : 'Only tree members can do this.')
  }
  return role
}
function requireMember(treeId, id) {
  const member = db.members.find((m) => m.treeId === treeId && m.id === id)
  if (!member) throw new ApiError(404, 'This person is not in the tree.')
  return member
}
const membersOf = (treeId) => db.members.filter((m) => m.treeId === treeId)
const linksOf = (treeId) => db.parentLinks.filter((l) => l.treeId === treeId)
const marriagesOf = (treeId) => db.marriages.filter((m) => m.treeId === treeId)
const indexOf = (treeId, links = linksOf(treeId)) => buildIndex(membersOf(treeId), links, marriagesOf(treeId))
const visibilityFor = (tree, member) => ({ ...DEFAULT_VISIBILITY, ...tree.defaultFieldVisibility, ...member.fieldVisibility })
function shapeMember(tree, member, role) {
  const visibility = visibilityFor(tree, member)
  const out = { ...member, fieldVisibility: visibility, fieldVisibilityOverrides: role === 'owner' ? { ...member.fieldVisibility } : {}, isLiving: !member.deathDate, hiddenFields: [] }
  for (const [group, { fields }] of Object.entries(VISIBILITY_GROUPS)) {
    // Unknown saved visibility values fail closed, including for malformed demo data.
    if (!Object.hasOwn(LEVEL, visibility[group]) || (RANK[role] ?? -1) < LEVEL[visibility[group]]) {
      for (const field of fields) { out[field] = null; out.hiddenFields.push(field) }
    }
  }
  if (out.hiddenFields.includes('deathDate')) out.isLiving = null
  return out
}
function shapeTree(tree, role) {
  const membership = currentUser() && db.access.find((a) => a.treeId === tree.id && a.userId === currentUser().id)
  return { ...tree, description: role === 'public' ? '' : tree.description, role, memberCount: membersOf(tree.id).length, viewerMemberId: role === 'public' ? null : membership?.memberId ?? null }
}
function validation(errors) {
  if (Object.keys(errors).length) throw new ApiError(400, 'Check the highlighted fields.', errors)
}
function isDate(value) {
  if (!value) return value === null || value === '' || value === undefined
  if (typeof value !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(value)) return false
  const parsed = new Date(`${value}T00:00:00Z`)
  return !Number.isNaN(parsed.getTime()) && parsed.toISOString().slice(0, 10) === value
}
function validateVisibility(value, field) {
  if (value === null && field === 'fieldVisibility') return
  if (!value || typeof value !== 'object' || Array.isArray(value) || Object.entries(value).some(([k, v]) => !Object.hasOwn(VISIBILITY_GROUPS, k) || !Object.hasOwn(LEVEL, v))) {
    throw new ApiError(400, 'Choose valid visibility settings.', { [field]: ['Use members, contributors, or owners for each detail group.'] })
  }
}
function validateKeys(input, allowed) {
  if (!input || typeof input !== 'object' || Array.isArray(input) || Object.keys(input).some((key) => !allowed.includes(key))) throw new ApiError(400, 'The request contains an unsupported field.')
}
function memberValues(input, previous = {}) {
  const values = { ...previous }
  for (const field of MEMBER_FIELDS) {
    if (field in input) values[field] = field.endsWith('Date') ? input[field] || null : input[field]
  }
  const errors = {}
  if (typeof values.firstName !== 'string' || !values.firstName.trim()) errors.firstName = ['First name is required.']
  for (const field of ['lastName', 'birthPlace', 'biography', 'photoUrl']) {
    if (values[field] !== undefined && typeof values[field] !== 'string') errors[field] = ['Enter text for this field.']
  }
  if (values.gender !== undefined && !['male', 'female', 'unspecified'].includes(values.gender)) errors.gender = ['Choose a listed gender.']
  for (const field of ['birthDate', 'deathDate']) if (!isDate(values[field])) errors[field] = ['Use a valid date in YYYY-MM-DD format.']
  if (values.birthDate && values.deathDate && values.deathDate < values.birthDate) errors.deathDate = ['Date of death is before date of birth.']
  if (values.photoUrl) {
    try { if (!['https:', 'http:'].includes(new URL(values.photoUrl).protocol)) throw new Error() } catch { errors.photoUrl = ['Use a valid http:// or https:// image link.'] }
  }
  validation(errors)
  values.firstName = values.firstName.trim()
  values.lastName = (values.lastName || '').trim()
  return values
}
function validateTree(input) {
  const errors = {}
  if ('name' in input && (typeof input.name !== 'string' || !input.name.trim())) errors.name = ['Give the tree a name.']
  if ('description' in input && typeof input.description !== 'string') errors.description = ['Enter a text description.']
  if ('visibility' in input && !['private', 'link'].includes(input.visibility)) errors.visibility = ['Choose private or link visibility.']
  if ('theme' in input && !['ink', 'orchard', 'dusk', 'print'].includes(input.theme)) errors.theme = ['Choose a listed template.']
  validation(errors)
  if ('defaultFieldVisibility' in input) validateVisibility(input.defaultFieldVisibility, 'defaultFieldVisibility')
}
function ensureNoAncestorMarriage(treeId, idx, marriages = marriagesOf(treeId)) {
  if (marriages.some((m) => !m.dateDivorced && (createsCycle(idx, m.spouse1Id, m.spouse2Id) || createsCycle(idx, m.spouse2Id, m.spouse1Id)))) throw new ApiError(400, 'A current spouse cannot also be an ancestor or descendant.')
}
const inviteStatus = (inv) => inv.status === 'pending' && inv.expiresAt < today() ? 'expired' : inv.status
function findInvite(token) {
  const inv = db.invitations.find((i) => i.token === token)
  if (!inv || !treeById(inv.treeId)) throw new ApiError(404, 'This invitation link is not valid. Ask for a new one.')
  return inv
}
function shapeInvite(inv) {
  const { token, invitedByUserId: _inviter, acceptedByUserId: _acceptor, ...rest } = inv
  const base = import.meta.env.BASE_URL || '/'
  const prefix = new URL(base, location.origin).pathname.replace(/\/?$/, '/')
  return { ...rest, status: inviteStatus(inv), link: `${location.origin}${prefix}invite/${encodeURIComponent(token)}` }
}

export const mockApi = {
  login: handler(async ({ email, password }) => {
    const user = db.users.find((u) => normalizeEmail(u.email) === normalizeEmail(email))
    if (!user || user.password !== password) throw new ApiError(400, 'That email and password do not match an account.')
    setSession(user.id); setRoleOverride('')
    return wait({ token: `mock-${user.id}`, user: publicUser(user) })
  }),
  register: handler(async ({ email, password, displayName }) => {
    const normalized = normalizeEmail(email)
    const errors = {}
    if (typeof displayName !== 'string' || !displayName.trim()) errors.displayName = ['Enter your name.']
    if (!isEmail(normalized)) errors.email = ['Enter a valid email address.']
    if (typeof password !== 'string' || password.length < 8) errors.password = ['Use at least 8 characters.']
    if (db.users.some((u) => normalizeEmail(u.email) === normalized)) errors.email = ['An account with this email already exists.']
    validation(errors)
    const user = { id: db.nextIds.user++, email: normalized, password, displayName: displayName.trim() }
    db.users.push(user); save(); setSession(user.id); setRoleOverride('')
    return wait({ token: `mock-${user.id}`, user: publicUser(user) })
  }),
  logout: handler(async () => { setSession(null); setRoleOverride(''); return wait(null) }),
  me: handler(async () => wait(publicUser(requireUser()))),
  listTrees: handler(async () => {
    const user = requireUser()
    return wait(db.access.filter((a) => a.userId === user.id && treeById(a.treeId) && roleFor(a.treeId)).map((a) => shapeTree(treeById(a.treeId), roleFor(a.treeId))))
  }),
  createTree: handler(async (input) => {
    const user = requireUser()
    validateKeys(input, ['name', 'description', 'visibility', 'theme'])
    const values = { name: '', description: '', visibility: 'private', theme: 'ink', ...input }
    validateTree(values)
    const tree = { id: db.nextIds.tree++, ...values, name: values.name.trim(), rootMemberId: null, defaultFieldVisibility: { ...DEFAULT_VISIBILITY }, createdAt: today() }
    db.trees.push(tree); db.access.push({ treeId: tree.id, userId: user.id, role: 'owner', memberId: null }); save()
    return wait(shapeTree(tree, 'owner'))
  }),
  getTree: handler(async (treeId) => wait(shapeTree(requireTree(treeId), readGuard(treeId)))),
  updateTree: handler(async (treeId, patch) => {
    validateKeys(patch, TREE_FIELDS)
    const ownerFields = ['name', 'description', 'visibility', 'defaultFieldVisibility']
    const role = guard(treeId, Object.keys(patch).some((key) => ownerFields.includes(key)) ? 'owner' : 'contributor')
    validateTree(patch)
    if ('rootMemberId' in patch && patch.rootMemberId !== null) requireMember(treeId, patch.rootMemberId)
    const tree = requireTree(treeId)
    Object.assign(tree, patch, 'name' in patch ? { name: patch.name.trim() } : {})
    save(); return wait(shapeTree(tree, role))
  }),
  deleteTree: handler(async (treeId) => {
    guard(treeId, 'owner')
    db.trees = db.trees.filter((t) => t.id !== treeId)
    for (const key of ['access', 'members', 'parentLinks', 'marriages', 'invitations']) db[key] = db[key].filter((entry) => entry.treeId !== treeId)
    save(); return wait(null)
  }),
  listMembers: handler(async (treeId) => {
    const role = readGuard(treeId)
    return wait(membersOf(treeId).map((m) => shapeMember(requireTree(treeId), m, role)))
  }),
  getMember: handler(async (treeId, id) => {
    const role = readGuard(treeId)
    return wait(shapeMember(requireTree(treeId), requireMember(treeId, id), role))
  }),
  createMember: handler(async (treeId, input) => {
    const role = guard(treeId, 'contributor')
    validateKeys(input, [...MEMBER_FIELDS, 'fieldVisibility'])
    if ('fieldVisibility' in input) {
      if (role !== 'owner') throw new ApiError(403, 'Only owners can change detail visibility.')
      validateVisibility(input.fieldVisibility, 'fieldVisibility')
    }
    const values = memberValues(input, { lastName: '', gender: 'unspecified', birthDate: null, deathDate: null, birthPlace: '', biography: '', photoUrl: '' })
    const member = { ...values, id: db.nextIds.member++, treeId, fieldVisibility: input.fieldVisibility ?? null }
    db.members.push(member)
    const tree = requireTree(treeId)
    if (!tree.rootMemberId) tree.rootMemberId = member.id
    save(); return wait(shapeMember(tree, member, role))
  }),
  updateMember: handler(async (treeId, id, input) => {
    const role = guard(treeId, 'contributor')
    validateKeys(input, [...MEMBER_FIELDS, 'fieldVisibility'])
    const member = requireMember(treeId, id)
    const tree = requireTree(treeId)
    if ('fieldVisibility' in input) {
      if (role !== 'owner') throw new ApiError(403, 'Only owners can change detail visibility.')
      validateVisibility(input.fieldVisibility, 'fieldVisibility')
    }
    const hidden = shapeMember(tree, member, role).hiddenFields
    if (hidden.some((field) => field in input)) throw new ApiError(403, 'You cannot change details that are hidden from you.')
    const values = memberValues(input, member)
    if ('fieldVisibility' in input) values.fieldVisibility = input.fieldVisibility
    // Commit only after all authorization and validation checks have passed.
    Object.assign(member, values)
    save(); return wait(shapeMember(tree, member, role))
  }),
  deleteMember: handler(async (treeId, id) => {
    guard(treeId, 'contributor'); requireMember(treeId, id)
    db.members = db.members.filter((m) => !(m.treeId === treeId && m.id === id))
    db.parentLinks = db.parentLinks.filter((l) => !(l.treeId === treeId && (l.parentId === id || l.childId === id)))
    db.marriages = db.marriages.filter((m) => !(m.treeId === treeId && (m.spouse1Id === id || m.spouse2Id === id)))
    for (const key of ['access', 'invitations']) for (const row of db[key]) if (row.treeId === treeId && row.memberId === id) row.memberId = null
    const tree = requireTree(treeId)
    if (tree.rootMemberId === id) tree.rootMemberId = membersOf(treeId)[0]?.id ?? null
    save(); return wait(null)
  }),
  getMemberLinks: handler(async (treeId, id) => {
    const role = readGuard(treeId); requireMember(treeId, id)
    const spouses = marriagesOf(treeId).filter((m) => m.spouse1Id === id || m.spouse2Id === id)
    return wait({ parents: linksOf(treeId).filter((l) => l.childId === id), children: linksOf(treeId).filter((l) => l.parentId === id), spouses: role === 'public' ? spouses.filter((m) => !m.dateDivorced).map((m) => ({ ...m, dateMarried: null, dateDivorced: null })) : spouses })
  }),
  addParentLink: handler(async (treeId, { parentId, childId, type = 'biological' }) => {
    guard(treeId, 'contributor'); requireMember(treeId, parentId); requireMember(treeId, childId)
    if (!['biological', 'adoptive'].includes(type)) throw new ApiError(400, 'Choose a biological or adoptive link.')
    const existing = linksOf(treeId).filter((l) => l.childId === childId)
    if (existing.some((l) => l.parentId === parentId)) throw new ApiError(400, 'These people are already linked as parent and child.')
    if (existing.length >= 2) throw new ApiError(400, 'This person already has two parents. Remove one first.')
    if (createsCycle(indexOf(treeId), parentId, childId)) throw new ApiError(400, 'That link would make someone their own ancestor.')
    const link = { id: db.nextIds.link, treeId, parentId, childId, type }
    ensureNoAncestorMarriage(treeId, indexOf(treeId, [...linksOf(treeId), link]))
    db.nextIds.link++; db.parentLinks.push(link); save(); return wait(link)
  }),
  removeParentLink: handler(async (treeId, id) => {
    guard(treeId, 'contributor')
    if (!linksOf(treeId).some((l) => l.id === id)) throw new ApiError(404, 'Parent link not found in this tree.')
    db.parentLinks = db.parentLinks.filter((l) => !(l.treeId === treeId && l.id === id))
    save(); return wait(null)
  }),
  addMarriage: handler(async (treeId, { spouse1Id, spouse2Id, dateMarried = null }) => {
    guard(treeId, 'contributor'); requireMember(treeId, spouse1Id); requireMember(treeId, spouse2Id)
    if (spouse1Id === spouse2Id) throw new ApiError(400, 'Choose two different people.')
    if (!isDate(dateMarried)) throw new ApiError(400, 'Enter a valid marriage date.')
    if (marriagesOf(treeId).some((m) => !m.dateDivorced && [m.spouse1Id, m.spouse2Id].some((id) => id === spouse1Id || id === spouse2Id))) throw new ApiError(400, 'One of these people already has a current spouse. Mark that marriage as ended first.')
    const marriage = { id: db.nextIds.marriage, treeId, spouse1Id, spouse2Id, dateMarried: dateMarried || null, dateDivorced: null }
    ensureNoAncestorMarriage(treeId, indexOf(treeId), [marriage])
    db.nextIds.marriage++; db.marriages.push(marriage); save(); return wait(marriage)
  }),
  updateMarriage: handler(async (treeId, id, { dateDivorced }) => {
    guard(treeId, 'contributor')
    const marriage = marriagesOf(treeId).find((m) => m.id === id)
    if (!marriage) throw new ApiError(404, 'Marriage not found.')
    if (!dateDivorced || !isDate(dateDivorced) || (marriage.dateMarried && dateDivorced < marriage.dateMarried)) throw new ApiError(400, 'Enter a valid end date on or after the marriage date.')
    marriage.dateDivorced = dateDivorced
    save(); return wait(marriage)
  }),
  getGraph: handler(async (treeId) => {
    const role = readGuard(treeId)
    const tree = requireTree(treeId)
    const year = (date) => date ? Number(date.slice(0, 4)) : null
    return wait({ treeId, nodes: membersOf(treeId).map((m) => {
      const s = shapeMember(tree, m, role)
      return { id: s.id, firstName: s.firstName, lastName: s.lastName, gender: s.gender, birthYear: year(s.birthDate), deathYear: year(s.deathDate), isLiving: s.isLiving }
    }), parentLinks: linksOf(treeId).map(({ id, parentId, childId, type }) => ({ id, parentId, childId, type })), marriages: marriagesOf(treeId).filter((m) => !m.dateDivorced).map(({ id, spouse1Id, spouse2Id }) => ({ id, spouse1Id, spouse2Id })) })
  }),
  getRelationships: handler(async (treeId, memberId) => { readGuard(treeId); requireMember(treeId, memberId); return wait(relationshipsFrom(indexOf(treeId), memberId)) }),
  getRelationship: handler(async (treeId, from, to) => { readGuard(treeId); requireMember(treeId, from); requireMember(treeId, to); return wait(relationshipBetween(indexOf(treeId), from, to)) }),
  listInvitations: handler(async (treeId) => { guard(treeId, 'contributor'); return wait(db.invitations.filter((i) => i.treeId === treeId).map(shapeInvite).sort((a, b) => b.id - a.id)) }),
  createInvitation: handler(async (treeId, { email, role, memberId = null }) => {
    guard(treeId, 'contributor')
    const normalized = normalizeEmail(email)
    if (!isEmail(normalized)) throw new ApiError(400, 'Enter a valid email address.', { email: ['Enter a valid email address.'] })
    if (!['viewer', 'contributor'].includes(role)) throw new ApiError(400, 'Invitations can be for viewers or contributors.')
    if (memberId !== null) requireMember(treeId, memberId)
    const pending = db.invitations.filter((i) => i.treeId === treeId && inviteStatus(i) === 'pending')
    if (pending.some((i) => normalizeEmail(i.email) === normalized)) throw new ApiError(400, 'There is already a pending invitation for this email.', { email: ['Revoke the old invitation to send a new one.'] })
    const recipient = db.users.find((u) => normalizeEmail(u.email) === normalized)
    if (memberId !== null && (db.access.some((a) => a.treeId === treeId && a.memberId === memberId && a.userId !== recipient?.id) || pending.some((i) => i.memberId === memberId))) throw new ApiError(400, 'That person is already linked to an account or pending invitation.')
    const inv = { id: db.nextIds.invitation++, treeId, email: normalized, role, memberId, token: crypto.randomUUID(), status: 'pending', invitedByUserId: currentUser().id, expiresAt: addDays(14), createdAt: today() }
    db.invitations.push(inv); save(); return wait(shapeInvite(inv))
  }),
  revokeInvitation: handler(async (treeId, id) => {
    guard(treeId, 'contributor')
    const inv = db.invitations.find((i) => i.treeId === treeId && i.id === id)
    if (!inv) throw new ApiError(404, 'Invitation not found.')
    if (inviteStatus(inv) !== 'pending') throw new ApiError(400, 'Only a pending invitation can be revoked.')
    inv.status = 'revoked'; save(); return wait(null)
  }),
  getInvitation: handler(async (token) => {
    const user = requireUser()
    const inv = findInvite(token)
    if (inv.email && normalizeEmail(user.email) !== normalizeEmail(inv.email)) {
      throw new ApiError(403, 'This invitation was sent to a different email address.')
    }
    const by = db.users.find((u) => u.id === inv.invitedByUserId)
    const member = membersOf(inv.treeId).find((m) => m.id === inv.memberId)
    return wait({ treeName: requireTree(inv.treeId).name, invitedBy: by?.displayName || 'A relative', invitedEmail: inv.email ?? null, role: inv.role, memberName: member ? `${member.firstName} ${member.lastName}`.trim() : null, status: inviteStatus(inv), expiresAt: inv.expiresAt })
  }),
  acceptInvitation: handler(async (token) => {
    const user = requireUser()
    const inv = findInvite(token)
    if (normalizeEmail(user.email) !== normalizeEmail(inv.email)) throw new ApiError(403, 'Sign in with the email address this invitation was sent to.')
    let membership = db.access.find((a) => a.treeId === inv.treeId && a.userId === user.id)
    if (inv.status === 'accepted' && inv.acceptedByUserId === user.id && membership) return wait(shapeTree(requireTree(inv.treeId), roleFor(inv.treeId)))
    if (inviteStatus(inv) !== 'pending') throw new ApiError(400, `This invitation is ${inviteStatus(inv)}. Ask for a new one.`)
    if (!['viewer', 'contributor'].includes(inv.role)) throw new ApiError(400, 'This invitation has an invalid role. Ask for a new one.')
    if (inv.memberId !== null && inv.memberId !== undefined) {
      requireMember(inv.treeId, inv.memberId)
      if (db.access.some((a) => a.treeId === inv.treeId && a.memberId === inv.memberId && a.userId !== user.id) || (membership?.memberId && membership.memberId !== inv.memberId)) throw new ApiError(409, 'This account or person is already linked. Ask the owner to check the invitation.')
    }
    if (!membership) { membership = { treeId: inv.treeId, userId: user.id, role: inv.role, memberId: inv.memberId ?? null }; db.access.push(membership) }
    else if (inv.memberId != null) membership.memberId = inv.memberId
    inv.status = 'accepted'; inv.acceptedByUserId = user.id; save()
    return wait(shapeTree(requireTree(inv.treeId), roleFor(inv.treeId)))
  }),
  listAccess: handler(async (treeId) => {
    guard(treeId)
    return wait(db.access.filter((a) => a.treeId === treeId).map((a) => {
      const user = db.users.find((u) => u.id === a.userId)
      return { userId: a.userId, displayName: user?.displayName, email: user?.email, role: a.role, memberId: a.memberId ?? null }
    }))
  }),
  updateAccess: handler(async (treeId, userId, { role }) => {
    guard(treeId, 'owner')
    if (!['viewer', 'contributor', 'owner'].includes(role)) throw new ApiError(400, 'Choose a listed access role.')
    const membership = db.access.find((a) => a.treeId === treeId && a.userId === userId)
    if (!membership) throw new ApiError(404, 'That account is not a member of this tree.')
    if (membership.role === 'owner' && role !== 'owner' && db.access.filter((a) => a.treeId === treeId && a.role === 'owner').length === 1) throw new ApiError(400, 'A tree needs at least one owner.')
    membership.role = role; save()
    const user = db.users.find((u) => u.id === userId)
    return wait({ userId, displayName: user?.displayName, email: user?.email, role, memberId: membership.memberId ?? null })
  }),
  removeAccess: handler(async (treeId, userId) => {
    guard(treeId, 'owner')
    if (currentUser().id === userId) throw new ApiError(400, 'You cannot remove your own access.')
    if (!db.access.some((a) => a.treeId === treeId && a.userId === userId)) throw new ApiError(404, 'That account is not a member of this tree.')
    db.access = db.access.filter((a) => !(a.treeId === treeId && a.userId === userId))
    save(); return wait(null)
  }),
}
