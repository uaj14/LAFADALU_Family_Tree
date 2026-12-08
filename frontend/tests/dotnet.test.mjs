import test from 'node:test'
import assert from 'node:assert/strict'
import fs from 'node:fs/promises'
import { createApiHarness, plain } from './helpers/api-harness.mjs'

// fixtures-dotnet.json models tree-scoped API responses using camelCase JSON.
const data = JSON.parse(await fs.readFile(new URL('./fixtures-dotnet.json', import.meta.url), 'utf8'))
const TREE = data.trees[0].id
const API_USER = { id: 41, email: 'ada@example.test', displayName: 'Ada Lovelace' }

function calculatedRelationship(from, to) {
  const parentLink = data.parentChild.find((link) =>
    (link.parentId === from && link.childId === to) ||
    (link.parentId === to && link.childId === from))
  if (!parentLink) return null

  const targetId = parentLink.parentId === from ? parentLink.childId : parentLink.parentId
  const target = data.members.find((member) => member.id === targetId)
  const isParent = parentLink.childId === from
  const label = isParent
    ? (target.gender === 1 ? 'Father' : 'Mother')
    : (target.gender === 1 ? 'Son' : 'Daughter')
  return {
    memberId: targetId,
    lineage: isParent ? (target.gender === 1 ? 110 : 210) : 1,
    label,
    category: isParent ? 'parent' : 'child',
    side: null,
    isInLaw: false,
    isAdoptive: parentLink.type === 1,
  }
}

function route(url, init = {}) {
  const path = url.replace(/^\/api/, '')
  if (path === '/auth/login' && init.method === 'POST') return { data: { token: null, user: API_USER } }
  if (path === '/auth/register' && init.method === 'POST') return { data: { token: null, user: { ...API_USER, id: 42 } } }
  if (path === '/auth/me') return { data: API_USER }
  if (path === '/auth/logout' && init.method === 'POST') return { status: 204 }
  const invitationPreview = path.match(/^\/invitations\/([^/]+)$/)
  if (invitationPreview && init.method === 'GET') {
    return {
      data: {
        treeName: 'Synthetic Family Test',
        invitedBy: 'Ada Lovelace',
        invitedEmail: 'ada@example.test',
        role: 'contributor',
        memberName: null,
        status: 'pending',
        expiresAt: '2026-12-22T00:00:00Z',
      },
    }
  }
  const invitationAccept = path.match(/^\/invitations\/([^/]+)\/accept$/)
  if (invitationAccept && init.method === 'POST') {
    return { data: { id: TREE, name: 'Synthetic Family Test', description: '' } }
  }
  const relationships = path.match(/^\/trees\/(\d+)\/members\/(\d+)\/relationships$/)
  if (relationships) {
    const from = Number(relationships[2])
    return {
      data: data.members
        .map((member) => calculatedRelationship(from, member.id))
        .filter(Boolean),
    }
  }
  const relationship = path.match(/^\/trees\/(\d+)\/relationship\?from=(\d+)&to=(\d+)$/)
  if (relationship) {
    return { data: calculatedRelationship(Number(relationship[2]), Number(relationship[3])) }
  }
  if (path === '/trees' && init.method === 'POST') {
    const body = JSON.parse(init.body)
    return { data: { id: 99, name: body.name, description: body.description, role: 'owner' } }
  }
  if (path === '/trees') return { data: data.trees.map(({ id, name, description }) => ({ id, name, description, role: 'owner' })) }
  const tree = path.match(/^\/trees\/(\d+)(?:\/(.*))?$/)
  if (tree && !tree[2]) {
    const treeData = data.trees.find((t) => t.id === Number(tree[1]))
    const found = treeData && { ...treeData, role: 'owner' }
    if (init.method === 'PUT') return { data: { ...found, ...JSON.parse(init.body) } }
    if (init.method === 'DELETE') return { status: 204 }
    return found ? { data: found } : { status: 404, raw: '' }
  }
  const treePath = path.match(/^\/trees\/\d+\/(.*)$/)
  if (treePath?.[1] === 'invitations' && init.method === 'GET') {
    return {
      data: [{
        id: 8,
        email: 'q@q.com',
        role: 'viewer',
        status: 'pending',
        link: null,
        createdAt: '2026-12-08T00:00:00Z',
        expiresAt: '2026-12-22T00:00:00Z',
      }],
    }
  }
  if (treePath?.[1] === 'invitations' && init.method === 'POST') {
    const body = JSON.parse(init.body)
    return {
      data: {
        id: 9,
        email: body.email,
        role: body.role,
        status: 'pending',
        link: 'http://localhost:5173/invite/opaque-token',
        createdAt: '2026-12-08T00:00:00Z',
        expiresAt: '2026-12-22T00:00:00Z',
      },
    }
  }
  if (/^invitations\/\d+$/.test(treePath?.[1] || '') && init.method === 'DELETE') {
    return { status: 204 }
  }
  if (treePath?.[1] === 'members' && init.method === 'POST') {
    return { data: { id: 999, familyTreeId: TREE, ...JSON.parse(init.body) } }
  }
  const member = treePath?.[1].match(/^members\/(\d+)$/)
  if (member && init.method === 'PUT') {
    return { data: { id: Number(member[1]), familyTreeId: TREE, ...JSON.parse(init.body) } }
  }
  if (member && init.method === 'DELETE') return { status: 204 }
  const parentLink = treePath?.[1].match(/^parent-links\/(\d+)\/(\d+)$/)
  if (parentLink && init.method === 'PUT') {
    return { data: { parentId: Number(parentLink[1]), childId: Number(parentLink[2]), ...JSON.parse(init.body) } }
  }
  if (parentLink && init.method === 'DELETE') return { status: 204 }
  if (treePath?.[1] === 'parent-links' && init.method === 'POST') return { data: JSON.parse(init.body) }
  const marriage = treePath?.[1].match(/^marriages\/(\d+)\/(\d+)$/)
  if (marriage && init.method === 'PUT') {
    return { data: { spouse1Id: Number(marriage[1]), spouse2Id: Number(marriage[2]), ...JSON.parse(init.body) } }
  }
  if (marriage && init.method === 'DELETE') return { status: 204 }
  if (treePath?.[1] === 'marriages' && init.method === 'POST') return { data: JSON.parse(init.body) }
  if (treePath?.[1] === 'members') return { data: data.members }
  if (treePath?.[1] === 'parent-links') return { data: data.parentChild }
  if (treePath?.[1] === 'marriages') return { data: data.marriages }
  if (treePath?.[1] === 'graph') {
    return {
      data: {
        nodes: data.members.map((member) => ({
          id: member.id,
          name: `${member.firstName} ${member.lastName}`,
          gender: member.gender === 1 ? 'Male' : 'Female',
          birthDate: member.birthDate,
          deathDate: member.deathDate,
          familyTreeId: member.familyTreeId,
        })),
        links: [
          ...data.parentChild.map((link) => ({
            source: link.parentId,
            target: link.childId,
            relationship: link.type === 1 ? 'Adoptive' : 'Biological',
          })),
          ...data.marriages.filter((marriage) => !marriage.dateDivorced).map((marriage) => ({
            source: marriage.spouse1Id,
            target: marriage.spouse2Id,
            relationship: 'spouse',
          })),
        ],
      },
    }
  }
  return { status: 404, raw: '<html>' }
}

async function dotnet(override) {
  const records = []
  const fetch = async (url, init) => {
    records.push({ url, ...init })
    const reply = override?.(url, init) ?? route(url, init)
    const status = reply.status ?? 200
    return { status, ok: status >= 200 && status < 300, text: async () => ('raw' in reply ? reply.raw : JSON.stringify(reply.data)) }
  }
  const h = await createApiHarness({ env: { VITE_BACKEND: 'dotnet' }, globals: { fetch } })
  return { ...h, records, ...(await h.load('src/api/index.js')) }
}

test('dotnet mode is selected by VITE_BACKEND and disables the demo bar', async () => {
  const { USE_DOTNET, USE_MOCK } = await dotnet()
  assert.equal(USE_DOTNET, true)
  assert.equal(USE_MOCK, false)
})

test('tree API is the default and browser demo requires explicit opt-in', async () => {
  const backend = await createApiHarness({ env: { VITE_BACKEND: undefined, VITE_USE_MOCK: 'true' } })
  const backendMode = await backend.load('src/api/index.js')
  assert.equal(backendMode.USE_DOTNET, true)
  assert.equal(backendMode.USE_MOCK, false)

  const demo = await createApiHarness({ env: { VITE_BACKEND: 'mock' } })
  const demoMode = await demo.load('src/api/index.js')
  assert.equal(demoMode.USE_DOTNET, false)
  assert.equal(demoMode.USE_MOCK, true)
})

test('lists backend trees with member counts', async () => {
  const { api } = await dotnet()
  const trees = plain(await api.listTrees())
  assert.equal(trees.length, 1)
  assert.equal(trees[0].name, 'Synthetic Family Test')
  assert.equal(trees[0].memberCount, 62)
  assert.equal(trees[0].role, 'owner')
})

test('uses the role returned by the backend and fails closed if it is missing', async () => {
  const viewer = await dotnet((url) => url === '/api/trees'
    ? { data: [{ id: TREE, name: 'Synthetic Family Test', description: '', role: 'viewer' }] }
    : undefined)
  assert.equal(plain(await viewer.api.listTrees())[0].role, 'viewer')

  const missingRole = await dotnet((url) => url === `/api/trees/${TREE}`
    ? { data: { id: TREE, name: 'Synthetic Family Test', description: '' } }
    : undefined)
  await assert.rejects(
    missingRole.api.getTree(TREE),
    (error) => error.status === 502 && /role for this tree/.test(error.message),
  )
})

test('maps members with numeric enums to contract members', async () => {
  const { api } = await dotnet()
  const members = plain(await api.listMembers(TREE))
  assert.equal(members.length, 62)
  for (const m of members) {
    assert.ok(['male', 'female', 'unspecified'].includes(m.gender), `gender for ${m.id}`)
    assert.ok(m.firstName)
    assert.deepEqual(m.hiddenFields, [])
  }
  const raw = data.members[0]
  const one = plain(await api.getMember(TREE, raw.id))
  assert.equal(one.firstName, raw.firstName)
  assert.equal(one.birthDate, raw.birthDate)
})

test('graph includes every parent link and current marriage from the database', async () => {
  const { api, records } = await dotnet()
  const graph = plain(await api.getGraph(TREE))
  assert.equal(graph.treeId, TREE)
  assert.equal(graph.nodes.length, 62)
  assert.equal(graph.parentLinks.length, data.parentChild.length)
  assert.equal(graph.marriages.length, data.marriages.filter((m) => !m.dateDivorced).length)
  assert.equal(graph.links.length, data.parentChild.length + data.marriages.filter((m) => !m.dateDivorced).length)
  const ids = new Set(graph.parentLinks.map((l) => l.id))
  assert.equal(ids.size, graph.parentLinks.length, 'synthetic link ids are unique')
  assert.ok(graph.parentLinks.every((link) => link.id === `${link.parentId}-${link.childId}`))
  assert.ok(graph.marriages.every((marriage) => marriage.id === `${marriage.spouse1Id}-${marriage.spouse2Id}`))
  assert.ok(graph.parentLinks.every((l) => ['biological', 'adoptive'].includes(l.type)))
  assert.deepEqual(records.map(({ url }) => url).sort(), [
    `/api/trees/${TREE}/marriages`,
    `/api/trees/${TREE}/members`,
    `/api/trees/${TREE}/parent-links`,
  ])
})

test('relationship labels are requested from the backend relationship engine', async () => {
  const { api, records } = await dotnet()
  const child = data.parentChild[0].childId
  const rels = plain(await api.getRelationships(TREE, child))
  const parentRel = rels.find((r) => r.memberId === data.parentChild[0].parentId)
  assert.equal(parentRel?.category, 'parent')
  assert.ok(parentRel?.label === 'Father' || parentRel?.label === 'Mother')
  const single = plain(await api.getRelationship(TREE, child, data.parentChild[0].parentId))
  assert.equal(single.category, 'parent')
  assert.equal(single.label, parentRel.label)
  assert.deepEqual(records.map(({ url }) => url), [
    `/api/trees/${TREE}/members/${child}/relationships`,
    `/api/trees/${TREE}/relationship?from=${child}&to=${data.parentChild[0].parentId}`,
  ])
})

test('authentication uses the backend cookie-session endpoints', async () => {
  const { api, records } = await dotnet()
  assert.equal((await api.me()).id, API_USER.id)
  assert.equal((await api.login({ email: API_USER.email, password: 'a long test password' })).user.id, API_USER.id)
  assert.equal((await api.register({
    displayName: 'Ada Lovelace',
    email: API_USER.email,
    password: 'a long test password',
  })).user.id, 42)
  await api.logout()
  assert.deepEqual(records.map(({ url, method }) => [url, method]), [
    ['/api/auth/me', 'GET'],
    ['/api/auth/login', 'POST'],
    ['/api/auth/register', 'POST'],
    ['/api/auth/logout', 'POST'],
  ])
  assert.ok(records.every((record) => record.credentials === 'include'))
})

test('invitations use the backend endpoints and map the returned one-time link', async () => {
  const { api, records } = await dotnet()

  const invitations = plain(await api.listInvitations(TREE))
  assert.equal(invitations[0].email, 'q@q.com')
  assert.equal(invitations[0].link, null)
  assert.equal(invitations[0].memberId, null)

  const created = plain(await api.createInvitation(TREE, {
    email: 'q@q.com',
    role: 'contributor',
    memberId: null,
  }))
  assert.equal(created.link, 'http://localhost:5173/invite/opaque-token')
  const createRequest = records.find((record) =>
    record.url.endsWith(`/trees/${TREE}/invitations`) && record.method === 'POST')
  assert.deepEqual(JSON.parse(createRequest.body), { email: 'q@q.com', role: 'contributor' })

  const preview = plain(await api.getInvitation('opaque-token'))
  assert.equal(preview.invitedBy, 'Ada Lovelace')
  assert.equal(preview.invitedEmail, 'ada@example.test')
  assert.equal(preview.memberName, null)
  const tree = plain(await api.acceptInvitation('opaque-token'))
  assert.equal(tree.id, TREE)
  await api.revokeInvitation(TREE, 8)

  assert.deepEqual(records.map(({ url, method }) => [url, method]), [
    [`/api/trees/${TREE}/invitations`, 'GET'],
    [`/api/trees/${TREE}/invitations`, 'POST'],
    ['/api/invitations/opaque-token', 'GET'],
    ['/api/invitations/opaque-token/accept', 'POST'],
    [`/api/trees/${TREE}/invitations/8`, 'DELETE'],
  ])
})

test('invitation preview exposes authentication and recipient authorization failures', async () => {
  const anonymous = await dotnet(() => ({
    status: 401,
    data: { message: 'Unauthorized' },
  }))
  await assert.rejects(
    anonymous.api.getInvitation('opaque-token'),
    (error) => error.status === 401,
  )

  const wrongAccount = await dotnet(() => ({
    status: 403,
    data: { error: 'wrong_account', message: 'This invitation was sent to a different email address.' },
  }))
  await assert.rejects(
    wrongAccount.api.getInvitation('opaque-token'),
    (error) => error.status === 403 && /different email/.test(error.message),
  )
})

test('invitation preview maps recipient email from either JSON casing', async () => {
  const { api } = await dotnet((url) => url === '/api/invitations/opaque-token'
    ? {
      data: {
        treeName: 'Synthetic Family Test',
        invitedBy: 'Ada Lovelace',
        InvitedEmail: 'ada@example.test',
        role: 'contributor',
        status: 'pending',
        expiresAt: '2026-12-22T00:00:00Z',
      },
    }
    : undefined)
  assert.equal((await api.getInvitation('opaque-token')).invitedEmail, 'ada@example.test')
})

test('dotnet invitations reject unsupported person associations instead of dropping them', async () => {
  const { api, records } = await dotnet()
  await assert.rejects(
    api.createInvitation(TREE, { email: 'q@q.com', role: 'viewer', memberId: 17 }),
    (error) => error.status === 501 && /tree person/.test(error.message),
  )
  assert.equal(records.length, 0)
})

test('missing tree is a 404 and member creation uses the tree-scoped API', async () => {
  const { api, records } = await dotnet()
  await assert.rejects(api.getTree(999), (e) => e.status === 404)
  await api.login({ email: API_USER.email, password: 'a long test password' })
  const created = await api.createMember(TREE, { firstName: 'X', lastName: '', gender: 'unspecified' })
  assert.equal(created.id, 999)
  assert.ok(records.some((record) =>
    record.url.endsWith(`/trees/${TREE}/members`) &&
    record.method === 'POST' &&
    JSON.parse(record.body).gender === 'Unspecified'))
})

test('tree, member, and relationship writes use the documented tree routes', async () => {
  const { api, records } = await dotnet()

  await api.login({ email: API_USER.email, password: 'a long test password' })
  const createdTree = await api.createTree({ name: 'New tree', description: 'Test', visibility: 'private' })
  assert.equal(createdTree.id, 99)
  const createdFirstMember = await api.createMember(createdTree.id, {
    firstName: 'Ada',
    lastName: 'Lovelace',
    gender: 'female',
  })
  assert.equal(createdFirstMember.id, 999)
  const createTreeRequest = records.find((record) => record.url.endsWith('/trees') && record.method === 'POST')
  assert.deepEqual(JSON.parse(createTreeRequest.body), {
    name: 'New tree',
    description: 'Test',
  })
  assert.ok(records.some((record) => record.url.endsWith(`/trees/${createdTree.id}/members`) && record.method === 'POST'))
  await api.updateTree(TREE, { name: 'Renamed tree' })
  await api.deleteTree(TREE)

  const createdMember = await api.createMember(TREE, {
    firstName: 'New',
    lastName: 'Person',
    gender: 'female',
  })
  await api.updateMember(TREE, createdMember.id, {
    firstName: 'Updated',
    lastName: 'Person',
    gender: 'female',
  })
  await api.deleteMember(TREE, createdMember.id)

  const parentLink = plain(await api.listParentLinks(TREE))[0]
  await api.updateParentLink(TREE, parentLink.id, { type: 'adoptive' })
  const beforeRemove = records.length
  await api.removeParentLink(TREE, parentLink.id)
  assert.deepEqual(records.slice(beforeRemove).map(({ method }) => method), ['DELETE'])
  const marriage = plain(await api.listMarriages(TREE))[0]
  await api.updateMarriage(TREE, marriage.id, { dateDivorced: '2000-01-01' })
  const marriageUpdate = records.findLast((record) =>
    record.method === 'PUT' && record.url.includes(`/trees/${TREE}/marriages/`))
  assert.equal(JSON.parse(marriageUpdate.body).dateMarried, marriage.dateMarried)
  await api.deleteMarriage(TREE, marriage.id)

  assert.ok(records.some((record) => record.url.endsWith('/trees') && record.method === 'POST'))
  assert.ok(records.some((record) => record.url.endsWith(`/trees/${TREE}`) && record.method === 'PUT'))
  assert.ok(records.some((record) => record.url.endsWith(`/trees/${TREE}`) && record.method === 'DELETE'))
  assert.ok(records.some((record) => record.url.endsWith(`/trees/${TREE}/members/${createdMember.id}`) && record.method === 'PUT'))
  assert.ok(records.some((record) => record.url.endsWith(`/trees/${TREE}/members/${createdMember.id}`) && record.method === 'DELETE'))
  assert.ok(records.some((record) => record.url.includes(`/trees/${TREE}/parent-links/`) && record.method === 'DELETE'))
  assert.ok(records.some((record) => record.url.includes(`/trees/${TREE}/marriages/`) && record.method === 'DELETE'))
})

test('HTML fallback from a wrong API URL becomes a readable error', async () => {
  const { api } = await dotnet(() => ({ raw: '<!doctype html>' }))
  await assert.rejects(api.listTrees(), (e) => e.status === 502 && /non-JSON/.test(e.message))
})

test('non-JSON proxy gateway errors explain how to restore the backend connection', async () => {
  const { api } = await dotnet(() => ({ status: 502, raw: 'Bad Gateway' }))
  await assert.rejects(
    api.login({ email: API_USER.email, password: 'a long test password' }),
    (error) => error.status === 502 && /Start the backend/.test(error.message) && /BACKEND_URL/.test(error.message),
  )
})

test('non-JSON backend errors direct users to backend and database diagnostics', async () => {
  const { api } = await dotnet(() => ({ status: 500, raw: 'Internal Server Error' }))
  await assert.rejects(
    api.login({ email: API_USER.email, password: 'a long test password' }),
    (error) => error.status === 500 && /ASP.NET terminal/.test(error.message) && /database connection string/.test(error.message),
  )
})
