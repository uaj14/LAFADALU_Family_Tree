import test from 'node:test'
import assert from 'node:assert/strict'
import fs from 'node:fs/promises'
import { createApiHarness, plain } from './helpers/api-harness.mjs'

// fixtures-dotnet.json is the feature-tree backend's synthetic_family_backup.sql,
// serialized the way ASP.NET returns it (camelCase, numeric enums, null navigations).
const data = JSON.parse(await fs.readFile(new URL('./fixtures-dotnet.json', import.meta.url), 'utf8'))
const TREE = data.trees[0].id

function route(url) {
  const path = url.replace(/^\/api/, '')
  if (path === '/FamilyTrees') return { data: data.trees }
  const tree = path.match(/^\/FamilyTrees\/(\d+)$/)
  if (tree) {
    const found = data.trees.find((t) => t.id === Number(tree[1]))
    return found ? { data: found } : { status: 404, raw: '' }
  }
  if (path === '/FamilyMembers') return { data: data.members }
  if (path === '/ParentChild') return { data: data.parentChild }
  if (path === '/Marriages') return { data: data.marriages }
  return { status: 404, raw: '<html>' }
}

async function dotnet(override) {
  const records = []
  const fetch = async (url) => {
    records.push(url)
    const reply = override?.(url) ?? route(url)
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

test('lists backend trees with member counts as read-only', async () => {
  const { api } = await dotnet()
  const trees = plain(await api.listTrees())
  assert.equal(trees.length, 1)
  assert.equal(trees[0].name, 'Synthetic Family Test')
  assert.equal(trees[0].memberCount, 62)
  assert.equal(trees[0].role, 'viewer')
  assert.match(trees[0].createdAt, /^\d{4}-\d{2}-\d{2}$/)
})

test('maps members with numeric enums to contract members', async () => {
  const { api } = await dotnet()
  const members = plain(await api.listMembers(TREE))
  assert.equal(members.length, 62)
  for (const m of members) {
    assert.ok(['male', 'female'].includes(m.gender), `gender for ${m.id}`)
    assert.ok(m.firstName)
    assert.deepEqual(m.hiddenFields, [])
  }
  const raw = data.members[0]
  const one = plain(await api.getMember(TREE, raw.id))
  assert.equal(one.firstName, raw.firstName)
  assert.equal(one.birthDate, raw.birthDate)
})

test('graph includes every parent link and current marriage from the database', async () => {
  const { api } = await dotnet()
  const graph = plain(await api.getGraph(TREE))
  assert.equal(graph.treeId, TREE)
  assert.equal(graph.nodes.length, 62)
  assert.equal(graph.parentLinks.length, data.parentChild.length)
  assert.equal(graph.marriages.length, data.marriages.filter((m) => !m.dateDivorced).length)
  const ids = new Set(graph.parentLinks.map((l) => l.id))
  assert.equal(ids.size, graph.parentLinks.length, 'synthetic link ids are unique')
  assert.ok(graph.parentLinks.every((l) => ['biological', 'adoptive'].includes(l.type)))
})

test('member links and relationship labels are derived from backend rows', async () => {
  const { api } = await dotnet()
  const child = data.parentChild[0].childId
  const links = plain(await api.getMemberLinks(TREE, child))
  assert.ok(links.parents.some((l) => l.parentId === data.parentChild[0].parentId))
  const rels = plain(await api.getRelationships(TREE, child))
  const parentRel = rels.find((r) => r.memberId === data.parentChild[0].parentId)
  assert.equal(parentRel?.category, 'parent')
  const single = plain(await api.getRelationship(TREE, child, data.parentChild[0].parentId))
  assert.equal(single.category, 'parent')
})

test('always signed in as the local developer', async () => {
  const { api } = await dotnet()
  assert.equal((await api.me()).displayName, 'Local developer')
})

test('missing tree is a 404 and writes are a clear 501', async () => {
  const { api } = await dotnet()
  await assert.rejects(api.getTree(999), (e) => e.status === 404)
  await assert.rejects(api.createMember(TREE, { firstName: 'X' }), (e) => e.status === 501 && /read-only/.test(e.message))
})

test('HTML fallback from a wrong BACKEND_URL becomes a readable error', async () => {
  const { api } = await dotnet(() => ({ raw: '<!doctype html>' }))
  await assert.rejects(api.listTrees(), (e) => e.status === 502 && /BACKEND_URL/.test(e.message))
})
