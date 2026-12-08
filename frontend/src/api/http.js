// Real HTTP implementation of CONTRACT.md. Validate responses at the boundary so a
// missing API route returning an HTML fallback becomes a useful error, not a blank page.
import { ApiError } from './errors'

const BASE = (import.meta.env.VITE_API_URL || '/api').replace(/\/+$/, '')
const TOKEN_KEY = 'lafadalu-token'
export const tokenStore = {
  get() {
    try { return localStorage.getItem(TOKEN_KEY) } catch { return null }
  },
  set(token) {
    try {
      if (token) localStorage.setItem(TOKEN_KEY, token)
      else localStorage.removeItem(TOKEN_KEY)
    } catch { /* Storage can be unavailable; cookie sessions still work. */ }
  },
}

const record = (value) => value !== null && typeof value === 'object' && !Array.isArray(value)
const id = (value) => Number.isSafeInteger(value) && value > 0
const text = (value) => typeof value === 'string'
const arrayOf = (check) => (value) => Array.isArray(value) && value.every(check)
const role = (value) => ['public', 'viewer', 'contributor', 'owner'].includes(value)
const user = (value) => record(value) && id(value.id) && text(value.displayName) && text(value.email)
const tree = (value) => record(value) && id(value.id) && text(value.name) && role(value.role)
const member = (value) => record(value) && id(value.id) && text(value.firstName) && Array.isArray(value.hiddenFields) && value.hiddenFields.every(text)
const node = (value) => record(value) && id(value.id) && text(value.firstName)
const parentLink = (value) => record(value) && id(value.id) && id(value.parentId) && id(value.childId)
const marriage = (value) => record(value) && id(value.id) && id(value.spouse1Id) && id(value.spouse2Id)
const relationship = (value) => record(value) && id(value.memberId) && text(value.label) && text(value.category)
const graph = (value) => record(value) && id(value.treeId) && arrayOf(node)(value.nodes) && arrayOf(parentLink)(value.parentLinks) && arrayOf(marriage)(value.marriages)
const links = (value) => record(value) && arrayOf(parentLink)(value.parents) && arrayOf(parentLink)(value.children) && arrayOf(marriage)(value.spouses)
const invite = (value) => record(value) && id(value.id) && text(value.email) && text(value.link) && text(value.status) && role(value.role)
const preview = (value) => record(value) && text(value.treeName) && text(value.status) && role(value.role)
const access = (value) => record(value) && id(value.userId) && text(value.displayName) && text(value.email) && role(value.role)
const auth = (value) => record(value) && user(value.user) && (value.token == null || text(value.token))
const invalidResponse = () => new ApiError(502, 'The server returned an unexpected response. Please try again. If this continues, contact the tree administrator.')

async function request(method, path, body, validate) {
  const headers = { Accept: 'application/json' }
  if (body !== undefined) headers['Content-Type'] = 'application/json'
  const token = tokenStore.get()
  if (token) headers.Authorization = `Bearer ${token}`
  let response
  let raw
  try {
    response = await fetch(`${BASE}${path}`, {
      method, headers, credentials: 'include',
      body: body === undefined ? undefined : JSON.stringify(body),
    })
    if (response.status !== 204) raw = await response.text()
  } catch {
    throw new ApiError(0, 'Can’t reach the server. Check your connection and try again.')
  }
  if (response.status === 204) {
    if (validate) throw invalidResponse()
    return null
  }
  let data
  let parsed = false
  try {
    if (raw?.trim()) {
      data = JSON.parse(raw)
      parsed = true
    }
  } catch { /* Error responses may be HTML; use a safe status-specific message below. */ }
  if (!response.ok) {
    const message = data?.message || data?.detail || data?.title ||
      (response.status === 401 ? 'Sign in to continue.' : response.status === 403 ? 'You don’t have access to this.' : `Request failed (${response.status}).`)
    throw new ApiError(response.status, text(message) ? message : `Request failed (${response.status}).`, record(data?.errors) ? data.errors : null)
  }
  if (validate && (!parsed || !validate(data))) throw invalidResponse()
  // Empty-response mutations accept 204 or an empty 200; malformed nonempty JSON is still an error.
  if (!validate && raw?.trim() && !parsed) throw invalidResponse()
  return validate ? data : null
}

const get = (path, validate) => request('GET', path, undefined, validate)
const post = (path, body, validate) => request('POST', path, body ?? {}, validate)
const put = (path, body, validate) => request('PUT', path, body, validate)
const patch = (path, body, validate) => request('PATCH', path, body, validate)
const del = (path) => request('DELETE', path)
const T = (treeId) => `/trees/${encodeURIComponent(treeId)}`

export const httpApi = {
  login: async (body) => {
    const result = await post('/auth/login', body, auth)
    tokenStore.set(result.token)
    return result
  },
  register: async (body) => {
    const result = await post('/auth/register', body, auth)
    tokenStore.set(result.token)
    return result
  },
  logout: async () => {
    const previousToken = tokenStore.get()
    try { return await post('/auth/logout') }
    finally { if (tokenStore.get() === previousToken) tokenStore.set(null) }
  },
  me: () => get('/auth/me', user),
  listTrees: () => get('/trees', arrayOf(tree)),
  createTree: (body) => post('/trees', body, tree),
  getTree: (treeId) => get(T(treeId), tree),
  updateTree: (treeId, body) => patch(T(treeId), body, tree),
  deleteTree: (treeId) => del(T(treeId)),
  listMembers: (t) => get(`${T(t)}/members`, arrayOf(member)),
  getMember: (t, memberId) => get(`${T(t)}/members/${memberId}`, member),
  createMember: (t, body) => post(`${T(t)}/members`, body, member),
  updateMember: (t, memberId, body) => put(`${T(t)}/members/${memberId}`, body, member),
  deleteMember: (t, memberId) => del(`${T(t)}/members/${memberId}`),
  getMemberLinks: (t, memberId) => get(`${T(t)}/members/${memberId}/links`, links),
  addParentLink: (t, body) => post(`${T(t)}/parent-links`, body, parentLink),
  removeParentLink: (t, linkId) => del(`${T(t)}/parent-links/${linkId}`),
  addMarriage: (t, body) => post(`${T(t)}/marriages`, body, marriage),
  updateMarriage: (t, marriageId, body) => patch(`${T(t)}/marriages/${marriageId}`, body, marriage),
  getGraph: (t) => get(`${T(t)}/graph`, graph),
  getRelationships: (t, memberId) => get(`${T(t)}/members/${memberId}/relationships`, arrayOf(relationship)),
  getRelationship: (t, from, to) => get(`${T(t)}/relationship?from=${encodeURIComponent(from)}&to=${encodeURIComponent(to)}`, (value) => value === null || relationship(value)),
  listInvitations: (t) => get(`${T(t)}/invitations`, arrayOf(invite)),
  createInvitation: (t, body) => post(`${T(t)}/invitations`, body, invite),
  revokeInvitation: (t, inviteId) => del(`${T(t)}/invitations/${inviteId}`),
  getInvitation: async (token) => {
    const response = await get(`/invitations/${encodeURIComponent(token)}`, preview)
    return {
      ...response,
      invitedEmail: Object.hasOwn(response, 'invitedEmail') ? response.invitedEmail : response.InvitedEmail,
    }
  },
  acceptInvitation: (token) => post(`/invitations/${encodeURIComponent(token)}/accept`, {}, tree),
  listAccess: (t) => get(`${T(t)}/access`, arrayOf(access)),
  updateAccess: (t, userId, body) => patch(`${T(t)}/access/${userId}`, body, access),
  removeAccess: (t, userId) => del(`${T(t)}/access/${userId}`),
}
