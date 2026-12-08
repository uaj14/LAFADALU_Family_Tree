// Adapter for the tree-scoped ASP.NET API and its cookie-based authentication.
import { ApiError } from './errors'

const BASE = (import.meta.env.VITE_API_URL || '/api').replace(/\/+$/, '')
const DEFAULT_VISIBILITY = { birth: 'members', death: 'members', photo: 'members', biography: 'contributors' }

async function request(method, path, body, notFoundMessage) {
  let response
  let raw
  try {
    response = await fetch(`${BASE}${path}`, {
      method,
      headers: {
        Accept: 'application/json',
        ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
      },
      credentials: 'include',
      body: body === undefined ? undefined : JSON.stringify(body),
    })
    if (response.status === 204) return null
    raw = await response.text()
  } catch {
    throw new ApiError(0, 'Can’t reach the backend. Is the ASP.NET app running?')
  }

  let data
  try {
    data = raw ? JSON.parse(raw) : null
  } catch {
    if (response.ok) {
      throw new ApiError(
        502,
        `The API returned a non-JSON response for ${path}. Check VITE_API_URL and the backend proxy configuration.`,
      )
    }
    if (response.status === 502 || response.status === 503) {
      throw new ApiError(
        response.status,
        `The API proxy could not reach the ASP.NET backend for ${path}. Start the backend and verify BACKEND_URL (default https://localhost:7180).`,
      )
    }
    if (response.status >= 500) {
      throw new ApiError(
        response.status,
        `The server returned a non-JSON error (${response.status}) for ${path}. Check the ASP.NET terminal output, database connection string, and BACKEND_URL.`,
      )
    }
  }
  if (!response.ok) {
    throw new ApiError(
      response.status,
      response.status === 404
        ? notFoundMessage || 'Not found.'
        : data?.detail || data?.title || data?.message || `Backend request failed (${response.status}) for ${path}.`,
    )
  }
  return data
}

const getJson = (path, notFoundMessage) => request('GET', path, undefined, notFoundMessage)
const sendJson = (method, path, body) => request(method, path, body)
const list = (value) => (Array.isArray(value) ? value : [])
const date = (value) => (typeof value === 'string' && /^\d{4}-\d{2}-\d{2}/.test(value) ? value.slice(0, 10) : null)
const year = (value) => (value ? Number(value.slice(0, 4)) : null)

function gender(value) {
  const normalized = String(value).toLowerCase()
  if (normalized === 'male' || value === 1) return 'male'
  if (normalized === 'female' || value === 2) return 'female'
  return 'unspecified'
}

function linkType(value) {
  return String(value).toLowerCase() === 'adoptive' || value === 1 ? 'adoptive' : 'biological'
}

function shapeMember(member) {
  const birthDate = date(member.birthDate)
  const deathDate = date(member.deathDate)
  return {
    id: member.id,
    firstName: member.firstName || '',
    lastName: member.lastName || '',
    gender: gender(member.gender),
    birthDate,
    deathDate,
    birthPlace: '',
    photoUrl: member.photoUrl || '',
    biography: member.biography || '',
    isLiving: member.isLiving ?? null,
    fieldVisibility: { ...DEFAULT_VISIBILITY },
    fieldVisibilityOverrides: {},
    hiddenFields: [],
  }
}

function shapeRelationship(relationship) {
  return {
    memberId: relationship.memberId,
    lineage: relationship.lineage,
    label: relationship.label,
    category: relationship.category,
    side: relationship.side || null,
    isInLaw: Boolean(relationship.isInLaw),
    isAdoptive: Boolean(relationship.isAdoptive),
  }
}

function shapeInvitation(invitation) {
  return {
    id: invitation.id,
    email: invitation.email,
    role: invitation.role,
    status: invitation.status,
    link: invitation.link ?? null,
    createdAt: invitation.createdAt,
    expiresAt: invitation.expiresAt,
    memberId: null,
  }
}

function shapeInvitationPreview(preview) {
  return {
    treeName: preview.treeName,
    invitedBy: preview.invitedBy,
    invitedEmail: Object.hasOwn(preview, 'invitedEmail') ? preview.invitedEmail : preview.InvitedEmail,
    role: preview.role,
    memberName: preview.memberName ?? null,
    status: preview.status,
    expiresAt: preview.expiresAt,
  }
}

function treeData(members, parentRows, marriageRows) {
  const people = list(members).map(shapeMember)
  const ids = new Set(people.map((person) => person.id))
  const parentLinks = list(parentRows)
    .filter((link) => ids.has(link.parentId) && ids.has(link.childId))
    .sort((a, b) => a.parentId - b.parentId || a.childId - b.childId)
    .map((link) => ({
      id: `${link.parentId}-${link.childId}`,
      parentId: link.parentId,
      childId: link.childId,
      type: linkType(link.type),
    }))
  const marriages = list(marriageRows)
    .filter((marriage) => ids.has(marriage.spouse1Id) && ids.has(marriage.spouse2Id))
    .sort((a, b) => a.spouse1Id - b.spouse1Id || a.spouse2Id - b.spouse2Id)
    .map((marriage) => ({
      id: `${marriage.spouse1Id}-${marriage.spouse2Id}`,
      spouse1Id: marriage.spouse1Id,
      spouse2Id: marriage.spouse2Id,
      dateMarried: date(marriage.dateMarried),
      dateDivorced: date(marriage.dateDivorced),
    }))
  return { people, parentLinks, marriages }
}

async function loadTree(treeId) {
  const root = `/trees/${encodeURIComponent(treeId)}`
  const [tree, members, parentLinks, marriages] = await Promise.all([
    getJson(root, 'This tree does not exist.'),
    getJson(`${root}/members`),
    getJson(`${root}/parent-links`),
    getJson(`${root}/marriages`),
  ])
  return { tree, ...treeData(members, parentLinks, marriages) }
}

function shapeTree(tree, people) {
  if (!['owner', 'contributor', 'viewer'].includes(tree.role)) {
    throw new ApiError(502, 'Backend did not return your role for this tree.')
  }
  return {
    id: tree.id,
    name: tree.name || `Tree ${tree.id}`,
    description: tree.description || '',
    visibility: 'private',
    theme: 'ink',
    role: tree.role,
    rootMemberId: people[0]?.id ?? null,
    viewerMemberId: null,
    memberCount: people.length,
    createdAt: date(tree.createdAt) || '',
    defaultFieldVisibility: { ...DEFAULT_VISIBILITY },
  }
}

function authUser(user) {
  if (!user || !Number.isSafeInteger(user.id) || typeof user.email !== 'string' || typeof user.displayName !== 'string') {
    throw new ApiError(502, 'Backend returned an invalid authenticated user.')
  }
  return user
}

function authResponse(response) {
  if (!response || !response.user) throw new ApiError(502, 'Backend returned an invalid authentication response.')
  const user = authUser(response.user)
  return { token: response.token ?? null, user }
}

function requirePerson(people, id) {
  const person = people.find((candidate) => candidate.id === id)
  if (!person) throw new ApiError(404, 'This person is not in the tree.')
  return person
}

function assertSupportedTreeInput(input) {
  if (input.visibility && input.visibility !== 'private') {
    throw new ApiError(501, 'Link-visible trees are not part of the current backend API contract.')
  }
  const unsupported = Object.keys(input).filter((key) => !['name', 'description', 'visibility'].includes(key))
  if (unsupported.length) {
    throw new ApiError(501, `Tree fields ${unsupported.join(', ')} are not part of the current backend API contract.`)
  }
}

function memberInput(input) {
  if (input.birthPlace) {
    throw new ApiError(501, 'Birth place is not part of the current backend API contract.')
  }
  if (input.fieldVisibility && Object.keys(input.fieldVisibility).length) {
    throw new ApiError(501, 'Per-member visibility editing is not part of the current backend API contract.')
  }
  return {
    firstName: input.firstName,
    lastName: input.lastName,
    gender: input.gender === 'male' ? 'Male' : input.gender === 'female' ? 'Female' : 'Unspecified',
    birthDate: input.birthDate || null,
    deathDate: input.deathDate || null,
    photoUrl: input.photoUrl || null,
    biography: input.biography || null,
  }
}

function relationshipIds(id, label) {
  const match = /^(\d+)-(\d+)$/.exec(String(id))
  if (!match) throw new ApiError(404, `${label} not found in this tree.`)
  return match.slice(1).map(Number)
}

export const dotnetApi = {
  login: async (input) => authResponse(await sendJson('POST', '/auth/login', input)),
  register: async (input) => authResponse(await sendJson('POST', '/auth/register', input)),
  logout: () => sendJson('POST', '/auth/logout'),
  me: async () => authUser(await getJson('/auth/me')),

  listTrees: async () => {
    const trees = list(await getJson('/trees'))
    return Promise.all(trees.map(async (tree) => {
      const members = await getJson(`/trees/${encodeURIComponent(tree.id)}/members`)
      return shapeTree(tree, list(members).map(shapeMember))
    }))
  },
  createTree: async (input) => {
    assertSupportedTreeInput(input)
    const tree = await sendJson('POST', '/trees', {
      name: input.name,
      description: input.description || null,
    })
    return shapeTree(tree, [])
  },
  getTree: async (treeId) => {
    const { tree, people } = await loadTree(treeId)
    return shapeTree(tree, people)
  },
  updateTree: async (treeId, input) => {
    assertSupportedTreeInput(input)
    const { tree } = await loadTree(treeId)
    const updated = await sendJson('PUT', `/trees/${encodeURIComponent(treeId)}`, {
      name: input.name ?? tree.name,
      description: Object.hasOwn(input, 'description') ? input.description : tree.description,
    })
    const members = await getJson(`/trees/${encodeURIComponent(treeId)}/members`)
    return shapeTree(updated, list(members).map(shapeMember))
  },
  deleteTree: (treeId) => sendJson('DELETE', `/trees/${encodeURIComponent(treeId)}`),

  listMembers: async (treeId) => (await loadTree(treeId)).people,
  getMember: async (treeId, memberId) => requirePerson((await loadTree(treeId)).people, memberId),
  createMember: async (treeId, input) =>
    shapeMember(await sendJson('POST', `/trees/${encodeURIComponent(treeId)}/members`, memberInput(input))),
  updateMember: async (treeId, memberId, input) =>
    shapeMember(await sendJson(
      'PUT',
      `/trees/${encodeURIComponent(treeId)}/members/${encodeURIComponent(memberId)}`,
      memberInput(input),
    )),
  deleteMember: (treeId, memberId) =>
    sendJson('DELETE', `/trees/${encodeURIComponent(treeId)}/members/${encodeURIComponent(memberId)}`),
  getMemberLinks: async (treeId, memberId) => {
    const { people, parentLinks, marriages } = await loadTree(treeId)
    requirePerson(people, memberId)
    return {
      parents: parentLinks.filter((link) => link.childId === memberId),
      children: parentLinks.filter((link) => link.parentId === memberId),
      spouses: marriages.filter((marriage) =>
        marriage.spouse1Id === memberId || marriage.spouse2Id === memberId),
    }
  },
  listParentLinks: async (treeId) => (await loadTree(treeId)).parentLinks,
  listMarriages: async (treeId) => (await loadTree(treeId)).marriages,

  addParentLink: async (treeId, input) => {
    await sendJson('POST', `/trees/${encodeURIComponent(treeId)}/parent-links`, {
      parentId: input.parentId,
      childId: input.childId,
      type: input.type === 'adoptive' ? 'Adoptive' : 'Biological',
    })
    return (await loadTree(treeId)).parentLinks.find((link) =>
      link.parentId === input.parentId && link.childId === input.childId)
  },
  updateParentLink: async (treeId, linkId, input) => {
    const [parentId, childId] = relationshipIds(linkId, 'Parent link')
    await sendJson(
      'PUT',
      `/trees/${encodeURIComponent(treeId)}/parent-links/${parentId}/${childId}`,
      { type: input.type === 'adoptive' ? 'Adoptive' : 'Biological' },
    )
    return (await loadTree(treeId)).parentLinks.find((candidate) =>
      candidate.parentId === parentId && candidate.childId === childId)
  },
  removeParentLink: async (treeId, linkId) => {
    const [parentId, childId] = relationshipIds(linkId, 'Parent link')
    return sendJson(
      'DELETE',
      `/trees/${encodeURIComponent(treeId)}/parent-links/${parentId}/${childId}`,
    )
  },
  addMarriage: async (treeId, input) => {
    await sendJson('POST', `/trees/${encodeURIComponent(treeId)}/marriages`, {
      spouse1Id: input.spouse1Id,
      spouse2Id: input.spouse2Id,
      dateMarried: input.dateMarried || null,
      dateDivorced: input.dateDivorced || null,
    })
    return (await loadTree(treeId)).marriages.find((marriage) =>
      marriage.spouse1Id === input.spouse1Id && marriage.spouse2Id === input.spouse2Id)
  },
  updateMarriage: async (treeId, marriageId, input) => {
    const [spouse1Id, spouse2Id] = relationshipIds(marriageId, 'Marriage')
    const marriage = list(await getJson(`/trees/${encodeURIComponent(treeId)}/marriages`))
      .find((candidate) => candidate.spouse1Id === spouse1Id && candidate.spouse2Id === spouse2Id)
    if (!marriage) throw new ApiError(404, 'Marriage not found in this tree.')
    const updated = await sendJson(
      'PUT',
      `/trees/${encodeURIComponent(treeId)}/marriages/${spouse1Id}/${spouse2Id}`,
      {
        dateMarried: Object.hasOwn(input, 'dateMarried') ? input.dateMarried : marriage.dateMarried,
        dateDivorced: Object.hasOwn(input, 'dateDivorced') ? input.dateDivorced : marriage.dateDivorced,
      },
    )
    return { id: marriageId, spouse1Id, spouse2Id, ...updated }
  },
  deleteMarriage: async (treeId, marriageId) => {
    const [spouse1Id, spouse2Id] = relationshipIds(marriageId, 'Marriage')
    return sendJson(
      'DELETE',
      `/trees/${encodeURIComponent(treeId)}/marriages/${spouse1Id}/${spouse2Id}`,
    )
  },

  getGraph: async (treeId) => {
    const root = `/trees/${encodeURIComponent(treeId)}`
    const [members, parentRows, marriageRows] = await Promise.all([
      getJson(`${root}/members`),
      getJson(`${root}/parent-links`),
      getJson(`${root}/marriages`),
    ])
    const { people, parentLinks, marriages } = treeData(members, parentRows, marriageRows)
    return {
      treeId,
      nodes: people.map((person) => ({
        ...person,
        birthYear: year(person.birthDate),
        deathYear: year(person.deathDate),
      })),
      links: [
        ...parentLinks.map(({ parentId, childId, type }) => ({
          source: parentId,
          target: childId,
          relationship: type === 'adoptive' ? 'Adoptive' : 'Biological',
        })),
        ...marriages.filter((marriage) => !marriage.dateDivorced).map(({ spouse1Id, spouse2Id }) => ({
          source: spouse1Id,
          target: spouse2Id,
          relationship: 'spouse',
        })),
      ],
      parentLinks,
      marriages: marriages
        .filter((marriage) => !marriage.dateDivorced)
        .map(({ id, spouse1Id, spouse2Id }) => ({ id, spouse1Id, spouse2Id })),
    }
  },

  getRelationships: async (treeId, memberId) =>
    list(await getJson(
      `/trees/${encodeURIComponent(treeId)}/members/${encodeURIComponent(memberId)}/relationships`,
    )).map(shapeRelationship),
  getRelationship: async (treeId, from, to) => {
    const query = new URLSearchParams({ from: String(from), to: String(to) })
    const relationship = await getJson(
      `/trees/${encodeURIComponent(treeId)}/relationship?${query}`,
    )
    return relationship ? shapeRelationship(relationship) : null
  },

  listAccess: async () => [],
  listInvitations: async (treeId) => list(await getJson(
    `/trees/${encodeURIComponent(treeId)}/invitations`,
  )).map(shapeInvitation),
  createInvitation: async (treeId, input) => {
    if (input.memberId != null) {
      throw new ApiError(501, 'Linking an invitation to a tree person is not supported by the current backend API.')
    }
    return shapeInvitation(await sendJson(
      'POST',
      `/trees/${encodeURIComponent(treeId)}/invitations`,
      { email: input.email, role: input.role },
    ))
  },
  revokeInvitation: (treeId, invitationId) =>
    sendJson(
      'DELETE',
      `/trees/${encodeURIComponent(treeId)}/invitations/${encodeURIComponent(invitationId)}`,
    ),
  getInvitation: async (token) => shapeInvitationPreview(await getJson(
    `/invitations/${encodeURIComponent(token)}`,
  )),
  acceptInvitation: (token) =>
    sendJson('POST', `/invitations/${encodeURIComponent(token)}/accept`, {}),
  updateAccess: async () => { throw new ApiError(501, 'Tree access management is not part of the current backend API contract.') },
  removeAccess: async () => { throw new ApiError(501, 'Tree access management is not part of the current backend API contract.') },
}
