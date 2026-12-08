import test from 'node:test'
import assert from 'node:assert/strict'
import { createApiHarness, plain } from './helpers/api-harness.mjs'
const KEY = 'lafadalu-mock-db-v3'
const owner = { email: 'demo@lafadalu.test', password: 'demo1234' }
const user = (email) => ({ email, password: 'test-pass123', displayName: 'Test Relative' })
const tokenOf = (inv) => decodeURIComponent(inv.link.split('/').at(-1))
const denied = (operation, status) => assert.rejects(operation, (e) => e.status === status)
async function setup(options = {}) {
  const h = await createApiHarness({ env: options.env })
  if (options.mutate) {
    const { createSeed } = await h.load('src/api/mock/seed.js')
    const seed = createSeed(); options.mutate(seed); h.storage.set(KEY, JSON.stringify(seed))
  }
  const module = await h.load('src/api/mock/index.js')
  const api = module.mockApi
  if (!options.anonymous) await api.login(owner)
  return { ...h, ...module, api }
}
async function family(h) {
  const tree = await h.api.createTree({ name: 'Test family' })
  const a = await h.api.createMember(tree.id, { firstName: 'One' })
  const b = await h.api.createMember(tree.id, { firstName: 'Two' })
  return { tree, a, b }
}

test('private trees deny anonymous and unrelated accounts', async () => {
  const { api } = await setup({ anonymous: true })
  await denied(api.getTree(1), 401)
  await api.register(user('stranger@example.test'))
  await denied(api.getTree(1), 403)
  await denied(api.listMembers(1), 403)
})

test('public reads expose names and topology, hiding every detail and living status', async () => {
  const { api } = await setup()
  await api.updateTree(1, { visibility: 'link' }); await api.logout()
  const tree = await api.getTree(1)
  assert.equal(tree.role, 'public'); assert.equal(tree.viewerMemberId, null); assert.equal(tree.description, '')
  const members = await api.listMembers(1)
  assert.equal(members.length, 26)
  for (const member of members) {
    assert.ok(member.firstName)
    for (const field of ['birthDate', 'birthPlace', 'deathDate', 'photoUrl', 'biography']) {
      assert.equal(member[field], null); assert.ok(member.hiddenFields.includes(field))
    }
    assert.equal(member.isLiving, null)
  }
  const graph = await api.getGraph(1)
  assert.ok(graph.parentLinks.length); assert.ok(graph.marriages.length)
  assert.ok(graph.nodes.every((n) => n.birthYear === null && n.deathYear === null && n.isLiving === null))
  assert.ok((await api.getRelationships(1, 16)).some((r) => r.category === 'cousin'))
  const links = await api.getMemberLinks(1, 9)
  assert.equal(links.spouses.length, 1); assert.equal(links.spouses[0].dateMarried, null)
  await denied(api.listAccess(1), 401); await denied(api.createMember(1, { firstName: 'Denied' }), 401)
  await api.register(user('unrelated@example.test'))
  assert.equal((await api.getTree(1)).role, 'public')
  await denied(api.listAccess(1), 403); await denied(api.listInvitations(1), 403)
  await denied(api.updateTree(1, { theme: 'orchard' }), 403)
})

test('preview can lower access but never promote real viewer or contributor', async () => {
  const h = await setup()
  h.setRoleOverride('viewer')
  assert.equal((await h.api.getTree(1)).role, 'viewer')
  await denied(h.api.createMember(1, { firstName: 'Denied' }), 403)
  await h.api.login({ email: 'biruk@example.com', password: 'x' }); h.setRoleOverride('owner')
  assert.equal((await h.api.getTree(1)).role, 'viewer')
  await denied(h.api.updateTree(1, { name: 'Denied' }), 403)
  await h.api.login({ email: 'hirut@example.com', password: 'x' }); h.setRoleOverride('owner')
  assert.equal((await h.api.getTree(1)).role, 'contributor')
  await denied(h.api.updateAccess(1, 3, { role: 'owner' }), 403)
})

test('invitation previews require a signed-in invited account', async () => {
  const anonymous = await setup({ anonymous: true })
  await denied(anonymous.api.getInvitation('demo-invite-selam'), 401)

  const h = await setup()
  await denied(h.api.getInvitation('demo-invite-selam'), 403)
  await h.api.register(user('selam@example.com'))
  const preview = await h.api.getInvitation('demo-invite-selam')
  assert.equal(preview.treeName, 'Bekele family')
  assert.equal(preview.invitedEmail, 'selam@example.com')
})

test('unknown stored role and visibility enum fail closed', async () => {
  const h = await setup({ mutate: (s) => { s.access[2].role = 'administrator'; s.members[0].fieldVisibility = { birth: 'everyone' } } })
  assert.equal((await h.api.getMember(1, 1)).birthDate, null)
  await h.api.login({ email: 'biruk@example.com', password: 'x' })
  await denied(h.api.getTree(1), 403)
})

test('member validation is atomic for invalid names, dates, gender and URL', async () => {
  const { api } = await setup()
  const before = plain(await api.getMember(1, 1))
  for (const input of [{ firstName: ' ' }, { firstName: 1 }, { birthDate: '2024-02-30' }, { gender: 'unexpected' }, { photoUrl: 'javascript:alert(1)' }, { deathDate: '1900-01-01' }, { lastName: null }]) {
    await denied(api.updateMember(1, 1, input), 400)
    assert.deepEqual(plain(await api.getMember(1, 1)), before)
  }
  const member = await api.createMember(1, { firstName: '  Ada  ', birthDate: '2024-02-29' })
  assert.equal(member.firstName, 'Ada'); assert.equal(member.birthDate, '2024-02-29')
})

test('hidden-field edits are rejected before mutation and omitted fields survive saves', async () => {
  const { api } = await setup()
  await api.updateMember(1, 1, { fieldVisibility: { birth: 'owners' } })
  await api.login({ email: 'hirut@example.com', password: 'x' })
  assert.equal((await api.getMember(1, 1)).birthDate, null)
  await api.updateMember(1, 1, { firstName: 'Changed' })
  await denied(api.updateMember(1, 1, { firstName: 'Not saved', birthDate: null }), 403)
  await denied(api.updateMember(1, 1, { firstName: 'Not saved', fieldVisibility: {} }), 403)
  await denied(api.createMember(1, { firstName: 'Denied', fieldVisibility: { birth: 'owners' } }), 403)
  await api.login(owner)
  const saved = await api.getMember(1, 1)
  assert.equal(saved.firstName, 'Changed'); assert.equal(saved.birthDate, '1938-05-02')
})

test('tree patches reject unsupported fields and invalid settings without changing data', async () => {
  const { api } = await setup()
  const original = plain(await api.getTree(1))
  for (const input of [{ name: '' }, { visibility: 'public' }, { theme: 'unknown' }, { id: 9 }, { defaultFieldVisibility: { birth: 'all' } }]) {
    await denied(api.updateTree(1, input), 400)
    assert.deepEqual(plain(await api.getTree(1)), original)
  }
  await denied(api.updateTree(1, { name: 'Not saved', rootMemberId: 9000 }), 404)
  assert.equal((await api.getTree(1)).name, original.name)
})

test('cross-tree links, marriages, member reads and deletions are rejected', async () => {
  const h = await setup(); const { api } = h
  const { tree, a, b } = await family(h)
  const link = await api.addParentLink(tree.id, { parentId: a.id, childId: b.id })
  await denied(api.addParentLink(1, { parentId: 1, childId: a.id }), 404)
  await denied(api.addMarriage(1, { spouse1Id: 11, spouse2Id: a.id }), 404)
  await denied(api.removeParentLink(1, link.id), 404)
  await denied(api.deleteMember(1, a.id), 404)
  await denied(api.getMemberLinks(1, a.id), 404)
  await denied(api.getRelationships(1, a.id), 404)
  assert.equal((await api.getMemberLinks(tree.id, b.id)).parents.length, 1)
})

test('parent validation rejects duplicates, third parents, cycles, invalid types and self-links', async () => {
  const { api } = await setup()
  for (const link of [{ parentId: 5, childId: 16 }, { parentId: 14, childId: 16 }, { parentId: 16, childId: 1 }, { parentId: 11, childId: 14, type: 'step' }, { parentId: 11, childId: 11 }]) await denied(api.addParentLink(1, link), 400)
})

test('both marriage creation and parent-link creation reject ancestor-spouse contradictions', async () => {
  const h = await setup(); const { api } = h
  const { tree, a, b } = await family(h)
  await api.addParentLink(tree.id, { parentId: a.id, childId: b.id })
  await denied(api.addMarriage(tree.id, { spouse1Id: a.id, spouse2Id: b.id }), 400)
  const c = await api.createMember(tree.id, { firstName: 'Three' })
  const d = await api.createMember(tree.id, { firstName: 'Four' })
  await api.addMarriage(tree.id, { spouse1Id: c.id, spouse2Id: d.id })
  await denied(api.addParentLink(tree.id, { parentId: c.id, childId: d.id }), 400)
  assert.equal((await api.getMemberLinks(tree.id, d.id)).parents.length, 0)
})

test('marriage checks reject current-spouse conflicts and end-before-start dates', async () => {
  const h = await setup(); const { api } = h
  const { tree, a, b } = await family(h)
  const marriage = await api.addMarriage(tree.id, { spouse1Id: a.id, spouse2Id: b.id, dateMarried: '2020-01-01' })
  const c = await api.createMember(tree.id, { firstName: 'Third' })
  await denied(api.addMarriage(tree.id, { spouse1Id: a.id, spouse2Id: c.id }), 400)
  await denied(api.updateMarriage(tree.id, marriage.id, { dateDivorced: '2019-01-01' }), 400)
  await denied(api.updateMarriage(tree.id, marriage.id, { dateDivorced: null }), 400)
  await api.updateMarriage(tree.id, marriage.id, { dateDivorced: '2021-01-01' })
  assert.equal((await api.getGraph(tree.id)).marriages.length, 0)
  await api.addMarriage(tree.id, { spouse1Id: a.id, spouse2Id: c.id })
})

test('recipient-bound invitation persists selected member, supports subpath and idempotent accept', async () => {
  const { api } = await setup({ env: { BASE_URL: '/family/' } })
  const member = await api.createMember(1, { firstName: 'Invited' })
  const invite = await api.createInvitation(1, { email: ' TARGET@Example.test ', role: 'contributor', memberId: member.id })
  assert.match(invite.link, /^https:\/\/example\.test\/family\/invite\//)
  assert.equal(invite.email, 'target@example.test')
  await api.register(user('wrong@example.test'))
  await denied(api.acceptInvitation(tokenOf(invite)), 403)
  await denied(api.getInvitation(tokenOf(invite)), 403)
  const account = await api.register(user(' TARGET@example.test '))
  assert.equal((await api.getInvitation(tokenOf(invite))).status, 'pending')
  const tree = await api.acceptInvitation(tokenOf(invite))
  assert.equal(tree.viewerMemberId, member.id); assert.equal(tree.role, 'contributor')
  assert.equal((await api.listAccess(1)).find((a) => a.userId === account.user.id).memberId, member.id)
  assert.equal((await api.acceptInvitation(tokenOf(invite))).viewerMemberId, member.id)
})

test('invitation acceptance does not upgrade existing membership', async () => {
  const { api } = await setup()
  const invite = await api.createInvitation(1, { email: 'biruk@example.com', role: 'contributor', memberId: 22 })
  await api.login({ email: 'biruk@example.com', password: 'x' })
  const tree = await api.acceptInvitation(tokenOf(invite))
  assert.equal(tree.role, 'viewer'); assert.equal(tree.viewerMemberId, 22)
})

test('duplicate invite email, invalid roles and unavailable person associations are rejected', async () => {
  const { api } = await setup()
  await denied(api.createInvitation(1, { email: ' SELAM@EXAMPLE.COM ', role: 'viewer' }), 400)
  for (const role of ['owner', 'admin']) await denied(api.createInvitation(1, { email: 'other@example.test', role }), 400)
  await denied(api.createInvitation(1, { email: 'other@example.test', role: 'viewer', memberId: 9000 }), 404)
  for (const memberId of [16, 17]) await denied(api.createInvitation(1, { email: 'other@example.test', role: 'viewer', memberId }), 400)
})

test('expired and revoked invites deny acceptance while expired invites may be replaced', async () => {
  const { api } = await setup({ mutate: (s) => { s.invitations[0].expiresAt = '2000-01-01' } })
  const replacement = await api.createInvitation(1, { email: 'selam@example.com', role: 'viewer', memberId: 17 })
  await api.revokeInvitation(1, replacement.id)
  await api.register(user('selam@example.com'))
  assert.equal((await api.getInvitation('demo-invite-selam')).status, 'expired')
  await denied(api.acceptInvitation('demo-invite-selam'), 400)
  await denied(api.acceptInvitation(tokenOf(replacement)), 400)
})

test('member deletion clears links, person associations and root references', async () => {
  const { api } = await setup()
  const member = await api.createMember(1, { firstName: 'To remove' })
  const invite = await api.createInvitation(1, { email: 'remove@example.test', role: 'viewer', memberId: member.id })
  await api.deleteMember(1, member.id)
  assert.equal((await api.listInvitations(1)).find((i) => i.id === invite.id).memberId, null)
  await api.deleteMember(1, 16)
  assert.equal((await api.getTree(1)).viewerMemberId, null)
  assert.notEqual((await api.getTree(1)).rootMemberId, 16)
  const graph = await api.getGraph(1)
  assert.ok(graph.parentLinks.every((l) => l.parentId !== 16 && l.childId !== 16))
  assert.ok(graph.marriages.every((m) => m.spouse1Id !== 16 && m.spouse2Id !== 16))
  await api.register(user('remove@example.test'))
  assert.equal((await api.getInvitation(tokenOf(invite))).memberName, null)
})

test('tree deletion cascades to all records including invitation tokens', async () => {
  const h = await setup()
  await h.api.deleteTree(1)
  await denied(h.api.getInvitation('demo-invite-selam'), 404)
  const data = JSON.parse(h.storage.get(KEY))
  for (const table of ['access', 'members', 'parentLinks', 'marriages', 'invitations']) assert.equal(data[table].filter((r) => r.treeId === 1).length, 0)
  assert.equal((await h.api.listTrees()).length, 0)
})

test('registration normalizes email and catches case/whitespace duplicates', async () => {
  const { api } = await setup({ anonymous: true })
  await denied(api.register(user(' DEMO@LAFADALU.TEST ')), 400)
  const account = await api.register(user(' New@Example.test '))
  assert.equal(account.user.email, 'new@example.test')
  await api.logout()
  assert.equal((await api.login({ email: ' NEW@example.TEST ', password: 'test-pass123' })).user.id, account.user.id)
})

test('access changes validate roles, protect last owner and prevent self-removal', async () => {
  const { api } = await setup()
  await denied(api.updateAccess(1, 3, { role: 'admin' }), 400)
  await denied(api.updateAccess(1, 1, { role: 'viewer' }), 400)
  await denied(api.removeAccess(1, 1), 400)
  await api.updateAccess(1, 3, { role: 'contributor' })
  assert.equal((await api.listAccess(1)).find((a) => a.userId === 3).role, 'contributor')
})

test('reset clears stale account session and role preview', async () => {
  const h = await setup()
  await h.api.register(user('temporary@example.test')); h.setRoleOverride('viewer'); h.resetMockData()
  await denied(h.api.me(), 401); assert.equal(h.getRoleOverride(), '')
  await h.api.login(owner)
  assert.equal((await h.api.listTrees()).length, 1)
})


test('per-person overrides preserve inheritance and can be reset to tree defaults', async () => {
  const { api } = await setup()
  const tree = await api.createTree({ name: 'Visibility family' })
  const person = await api.createMember(tree.id, { firstName: 'Person', birthDate: '2000-01-01' })
  assert.deepEqual(plain(person.fieldVisibilityOverrides), {})
  const custom = await api.updateMember(tree.id, person.id, { fieldVisibility: { birth: 'owners' } })
  assert.deepEqual(plain(custom.fieldVisibilityOverrides), { birth: 'owners' })
  await api.updateTree(tree.id, { defaultFieldVisibility: { biography: 'owners', photo: 'contributors' } })
  const inherited = await api.getMember(tree.id, person.id)
  assert.equal(inherited.fieldVisibility.birth, 'owners')
  assert.equal(inherited.fieldVisibility.biography, 'owners')
  assert.equal(inherited.fieldVisibility.photo, 'contributors')
  const reset = await api.updateMember(tree.id, person.id, { fieldVisibility: {} })
  assert.deepEqual(plain(reset.fieldVisibilityOverrides), {})
  assert.equal(reset.fieldVisibility.birth, 'members')
})

test('two tab module contexts refresh shared data for new accounts and preserve sequential edits', async () => {
  const stored = new Map()
  const sharedStorage = {
    getItem: (key) => stored.get(key) ?? null,
    setItem: (key, value) => stored.set(key, String(value)),
    removeItem: (key) => stored.delete(key),
  }
  const first = await createApiHarness({ globals: { localStorage: sharedStorage } })
  const second = await createApiHarness({ globals: { localStorage: sharedStorage } })
  // Both modules are initialized before the new user or their tree exists.
  const a = (await first.load('src/api/mock/index.js')).mockApi
  const b = (await second.load('src/api/mock/index.js')).mockApi
  const account = await a.register(user('new-tab-account@example.test'))
  assert.equal((await b.me()).id, account.user.id)
  const tree = await a.createTree({ name: 'Shared tab family' })
  const firstPerson = await b.createMember(tree.id, { firstName: 'First tab person' })
  const secondPerson = await a.createMember(tree.id, { firstName: 'Second tab person' })
  await b.updateMember(tree.id, firstPerson.id, { firstName: 'Updated first' })
  await a.updateMember(tree.id, secondPerson.id, { firstName: 'Updated second' })
  const people = await b.listMembers(tree.id)
  assert.deepEqual(plain(people.map((p) => p.firstName).sort()), ['Updated first', 'Updated second'])
  assert.notEqual(firstPerson.id, secondPerson.id)
  assert.equal(JSON.parse(stored.get(KEY)).members.filter((p) => p.treeId === tree.id).length, 2)
})

test('corrupt or unavailable saved DB does not reset an active tab to seed', async () => {
  const h = await setup()
  const tree = await h.api.createTree({ name: 'Keep in memory' })
  h.storage.set(KEY, '{invalid json')
  assert.equal((await h.api.getTree(tree.id)).name, 'Keep in memory')
  h.storage.set(KEY, JSON.stringify({ users: [], nextIds: {} }))
  assert.equal((await h.api.getTree(tree.id)).name, 'Keep in memory')
  const originalGet = h.localStorage.getItem
  h.localStorage.getItem = (key) => { if (key === KEY) throw new Error('Storage blocked'); return originalGet(key) }
  assert.equal((await h.api.getTree(tree.id)).name, 'Keep in memory')
})
