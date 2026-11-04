import test from 'node:test'
import assert from 'node:assert/strict'
import { performance } from 'node:perf_hooks'
import { buildIndex, relationshipBetween, relationshipsFrom, createsCycle } from '../src/api/mock/relationships.js'
import { layoutFamily, pathBetween, NODE_W, MIN_SCALE, MAX_SCALE, fitScale, viewportSize } from '../src/utils/familyLayout.js'

const person = (id, gender = 'unspecified') => ({ id, gender, firstName: `Person${id}`, lastName: 'Test', birthYear: null })
const link = (parentId, childId, type = 'biological') => ({ id: `${parentId}-${childId}`, parentId, childId, type })
const graph = (nodes, parentLinks = [], marriages = []) => ({ treeId: 1, nodes, parentLinks, marriages })
const marriage = (spouse1Id, spouse2Id) => ({ id: `${spouse1Id}-${spouse2Id}`, spouse1Id, spouse2Id })
const family = [person(1, 'male'), person(2, 'female'), person(3, 'male'), person(4, 'female'), person(5, 'male'), person(6, 'female'), person(7, 'male'), person(8, 'female'), person(9, 'male')]
const links = [link(1, 3), link(2, 3), link(1, 4), link(2, 4), link(3, 5), link(4, 6), link(5, 7), link(6, 8), link(8, 9)]
const idx = buildIndex(family, links, [])

test('ordinary relatives, gendered labels and cousin removal remain correct', () => {
  for (const [from, to, expected] of [[3, 1, 'Father'], [3, 4, 'Sister'], [5, 4, 'Paternal aunt'], [1, 5, 'Grandson'], [5, 6, 'Paternal first cousin'], [7, 9, 'Paternal second cousin once removed']]) {
    assert.equal(relationshipBetween(idx, from, to)?.label, expected)
  }
})

test('single recorded parent supports arbitrary ancestor and descendant depth', () => {
  assert.equal(relationshipBetween(idx, 7, 1)?.category, 'grandparent')
  assert.equal(relationshipBetween(idx, 1, 7)?.label, 'Great-grandson')
  assert.equal(relationshipBetween(buildIndex([person(1), person(2)], [link(1, 2)], []), 2, 1)?.label, 'Parent')
})

test('parent cycle detection rejects direct and indirect ancestors', () => {
  assert.equal(createsCycle(idx, 7, 1), true)
  assert.equal(createsCycle(idx, 1, 1), true)
  assert.equal(createsCycle(idx, 7, 9), false)
})

test('adoptive parent and child in-laws preserve adoption metadata in both directions', () => {
  const adoptive = buildIndex([person(1, 'male'), person(2, 'female'), person(3, 'male')], [link(3, 2, 'adoptive')], [marriage(1, 2)])
  assert.equal(relationshipBetween(adoptive, 1, 3)?.label, 'Father-in-law')
  assert.equal(relationshipBetween(adoptive, 1, 3)?.isAdoptive, true)
  assert.equal(relationshipBetween(adoptive, 3, 1)?.label, 'Son-in-law')
  assert.equal(relationshipBetween(adoptive, 3, 1)?.isAdoptive, true)
})

test('adoptive sibling-in-law retains the adoptive path', () => {
  const index = buildIndex([1, 2, 3, 4, 5].map(id => person(id)), [link(3, 2, 'adoptive'), link(4, 2, 'adoptive'), link(3, 5), link(4, 5)], [marriage(1, 2)])
  assert.equal(relationshipBetween(index, 1, 5)?.label, 'Sibling-in-law')
  assert.equal(relationshipBetween(index, 1, 5)?.isAdoptive, true)
})

test('full-sibling scope consistently excludes half-sibling collateral paths', () => {
  const index = buildIndex([1, 2, 3, 4, 5, 6, 7].map(id => person(id)), [link(1, 3), link(2, 3), link(1, 4), link(5, 4), link(4, 6), link(3, 7)], [])
  for (const [from, to] of [[3, 4], [3, 6], [6, 3], [6, 7]]) assert.equal(relationshipBetween(index, from, to), null)
  assert.equal(relationshipBetween(index, 6, 1)?.category, 'grandparent')
})

test('invalid member ids and dangling spouses do not manufacture relationships', () => {
  const index = buildIndex([person(1), person(2)], [link(1, 999)], [marriage(1, 999)])
  assert.equal(relationshipBetween(index, 999, 999), null)
  assert.equal(relationshipBetween(index, 999, 1), null)
  assert.deepEqual(relationshipsFrom(index, 999), [])
  assert.equal(index.spouse.size, 0)
})

test('former spouses are excluded and conflicting marriages do not corrupt the index', () => {
  const index = buildIndex([person(1), person(2), person(3)], [], [{ ...marriage(1, 3), dateDivorced: '2020-01-01' }, marriage(1, 2), marriage(2, 3)])
  assert.equal(index.spouse.get(1), 2)
  assert.equal(index.spouse.get(2), 1)
  assert.equal(index.spouse.has(3), false)
})

test('layout assigns finite nonoverlapping nodes in valid generation order without mutating input', () => {
  const input = graph(family, links)
  const before = structuredClone(input)
  const layout = layoutFamily(input)
  assert.deepEqual(input, before)
  assert.equal(layout.nodes.length, family.length)
  assert.ok(layout.nodes.every(n => Number.isFinite(n.x) && Number.isFinite(n.y)))
  assert.ok(links.every(l => layout.byId.get(l.parentId).y < layout.byId.get(l.childId).y))
  assert.ok(layout.nodes.every(a => layout.nodes.every(b => a.id === b.id || a.gen !== b.gen || Math.abs(a.x - b.x) >= NODE_W)))
})

test('mixed biological and adoptive parents have distinct correctly styled connectors', () => {
  const layout = layoutFamily(graph([person(1), person(2), person(3)], [link(1, 3), link(2, 3, 'adoptive')], [marriage(1, 2)]))
  assert.equal(layout.childEdges.length, 2)
  const bio = layout.childEdges.find(e => e.parents.includes(1))
  const adoptive = layout.childEdges.find(e => e.parents.includes(2))
  assert.equal(bio.adoptive, false)
  assert.equal(adoptive.adoptive, true)
  assert.deepEqual([...pathBetween(layout, 1, 3).edges], [bio.id])
  assert.deepEqual([...pathBetween(layout, 2, 3).edges], [adoptive.id])
})

test('matching two-parent links retain a shared couple connector', () => {
  const layout = layoutFamily(graph([person(1), person(2), person(3)], [link(1, 3), link(2, 3)], [marriage(1, 2)]))
  assert.equal(layout.childEdges.length, 1)
  assert.deepEqual(layout.childEdges[0].parents, [1, 2])
})

test('highlighted paths join endpoints and disconnected people have no path', () => {
  const result = pathBetween(layoutFamily(graph(family, links)), 7, 9)
  assert.equal(result.order[0], 7)
  assert.equal(result.order.at(-1), 9)
  assert.equal(result.order.length, 8)
  assert.equal(pathBetween(layoutFamily(graph([person(1), person(2)])), 1, 2).order.length, 0)
})

test('dangling and duplicate graph data are omitted with a visible warning', () => {
  const layout = layoutFamily(graph([person(1), person(2), person(2)], [link(1, 2), link(1, 2), link(99, 2)], [marriage(1, 99)]))
  assert.equal(layout.nodes.length, 2)
  assert.equal(layout.childEdges.length, 1)
  assert.equal(layout.marriageEdges.length, 0)
  assert.ok(layout.warnings.length > 0)
})

test('parent-child cycles produce an actionable error instead of runaway generations', () => {
  assert.throws(() => layoutFamily(graph([person(1), person(2)], [link(1, 2), link(2, 1)])), /parent-child cycle/)
  assert.throws(() => layoutFamily(graph([person(1)], [link(1, 1)])), /parent-child cycle/)
})

test('conflicting spouse constraints fall back to parent generations and diagonal marriage', () => {
  const layout = layoutFamily(graph([person(1), person(2)], [link(1, 2)], [marriage(1, 2)]))
  assert.equal(layout.maxGen, 1)
  assert.ok(layout.byId.get(1).y < layout.byId.get(2).y)
  assert.notEqual(layout.marriageEdges[0].y1, layout.marriageEdges[0].y2)
  assert.ok(layout.warnings.some(w => w.includes('diagonally')))
})

test('empty and incomplete graph responses are handled explicitly', () => {
  assert.equal(layoutFamily(graph([])).nodes.length, 0)
  assert.throws(() => layoutFamily(null), /incomplete/)
  assert.throws(() => layoutFamily({ nodes: [] }), /incomplete/)
})

test('fit scale stays positive and within the supported zoom range at tiny sizes', () => {
  for (const [w, h, inset, phone] of [[320, 200, 384, false], [320, 200, 384, true], [1, 1, 384, true], [0, 0, 0, false], [1400, 800, 0, false]]) {
    const size = viewportSize(w, h, inset, phone)
    assert.ok(size.w > 0 && size.h > 0)
    const k = fitScale({ minX: -10000, maxX: 10000, minY: 0, maxY: 1600 }, size.w, size.h)
    assert.ok(Number.isFinite(k) && k >= MIN_SCALE && k <= MAX_SCALE)
  }
})

test('a 1000-person fixture has bounded layout and complete finite coordinates', { timeout: 20000 }, t => {
  const nodes = Array.from({ length: 1000 }, (_, i) => person(i + 1))
  const edges = nodes.slice(1).map(n => link(Math.floor(n.id / 2), n.id))
  const start = performance.now()
  const layout = layoutFamily(graph(nodes, edges))
  assert.equal(layout.nodes.length, nodes.length)
  assert.ok(layout.nodes.every(n => Number.isFinite(n.x) && Number.isFinite(n.y)))
  assert.ok(layout.maxGen <= 10)
  t.diagnostic(`1000-person layout computation: ${(performance.now() - start).toFixed(1)} ms; browser rendering is tested separately.`)
})
