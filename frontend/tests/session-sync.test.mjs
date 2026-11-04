import test from 'node:test'
import assert from 'node:assert/strict'
import { createApiHarness } from './helpers/api-harness.mjs'
import { createApiClient } from '../src/api/session.js'
import { isSessionStorageEvent, SESSION_CHANGE_KEY } from '../src/api/sessionSync.js'

const user = { id: 4, email: 'cookie@example.test', displayName: 'Cookie user' }
const unauthorized = () => Object.assign(new Error('Expired'), { status: 401 })

test('cookie-only login, registration and logout publish distinct cross-tab signals without a token', async () => {
  const h = await createApiHarness({ env: { VITE_USE_MOCK: 'false' } })
  const { api } = await h.load('src/api/index.js')
  const signals = []
  for (const method of ['login', 'register', 'logout']) {
    h.replies.push(method === 'logout' ? { status: 204 } : { data: { user } })
    await api[method]({ email: user.email, password: 'test-password', displayName: user.displayName })
    const signal = h.storage.get(SESSION_CHANGE_KEY)
    assert.equal(typeof signal, 'string')
    assert.ok(signal.length > 0)
    assert.equal(h.storage.has('lafadalu-token'), false)
    assert.equal(isSessionStorageEvent({ key: SESSION_CHANGE_KEY }), true)
    signals.push(signal)
  }
  assert.equal(new Set(signals).size, 3)
})

test('failed credentials do not announce a session change', async () => {
  const h = await createApiHarness({ env: { VITE_USE_MOCK: 'false' } })
  const { api } = await h.load('src/api/index.js')
  h.replies.push({ status: 401, data: { message: 'Wrong credentials' } })
  await assert.rejects(api.login({}), error => error.status === 401)
  assert.equal(h.storage.has(SESSION_CHANGE_KEY), false)
})

test('incoming cross-tab synchronization preserves the replacement token and never broadcasts back', async () => {
  let signalCount = 0, cleared = 0, rejectOld
  const pending = new Promise((resolve, reject) => { rejectOld = reject })
  const client = createApiClient({ login: async () => ({ user }), me: async () => user, save: () => pending }, () => { cleared++ }, () => { signalCount++ })
  await client.api.login()
  const oldRequest = client.api.save()
  const beforeSync = signalCount
  client.clearSession({ preserveToken: true })
  await client.api.me()
  rejectOld(unauthorized())
  await assert.rejects(oldRequest)
  assert.equal(cleared, 0)
  assert.equal(signalCount, beforeSync)
})

test('an anonymous revalidation after a remote logout does not broadcast another logout', async () => {
  let signals = 0
  const client = createApiClient({ me: async () => { throw unauthorized() } }, () => {}, () => { signals++ })
  client.clearSession({ preserveToken: true })
  await assert.rejects(client.api.me())
  assert.equal(signals, 0)
})

test('authenticated expiry announces once; repeated anonymous failures do not ping-pong', async () => {
  let signals = 0
  const client = createApiClient({ login: async () => ({ user }), save: async () => { throw unauthorized() } }, () => {}, () => { signals++ })
  await client.api.login()
  await assert.rejects(client.api.save())
  await assert.rejects(client.api.save())
  assert.equal(signals, 2)
})

test('failed logout still announces the local session being cleared', async () => {
  const h = await createApiHarness({ env: { VITE_USE_MOCK: 'false' } })
  const { api } = await h.load('src/api/index.js')
  h.replies.push({ data: { token: 'old-token', user } })
  await api.login({})
  const previousSignal = h.storage.get(SESSION_CHANGE_KEY)
  h.replies.push({ error: new Error('offline') })
  await assert.rejects(api.logout())
  assert.equal(h.storage.has('lafadalu-token'), false)
  assert.notEqual(h.storage.get(SESSION_CHANGE_KEY), previousSignal)
})

test('a stale logout completion cannot clear or announce over a newer login', async () => {
  let signals = 0, cleared = 0, finishLogout
  const pending = new Promise(resolve => { finishLogout = resolve })
  const client = createApiClient({ login: async () => ({ user }), logout: () => pending }, () => { cleared++ }, () => { signals++ })
  await client.api.login()
  const oldLogout = client.api.logout()
  await client.api.login()
  finishLogout(null)
  await oldLogout
  assert.equal(cleared, 0)
  assert.equal(signals, 2)
})

test('session storage events include cookie signal, token, mock session and storage clear only', () => {
  for (const key of [SESSION_CHANGE_KEY, 'lafadalu-token', 'lafadalu-mock-session', null]) assert.equal(isSessionStorageEvent({ key }), true)
  for (const key of ['lafadalu-mock-db-v3', 'theme', 'unrelated']) assert.equal(isSessionStorageEvent({ key }), false)
})

test('unavailable browser storage never turns successful authentication into a failure', async () => {
  const h = await createApiHarness({ env: { VITE_USE_MOCK: 'false' }, globals: { localStorage: {
    getItem: () => { throw new Error('Storage blocked') },
    setItem: () => { throw new Error('Storage blocked') },
    removeItem: () => { throw new Error('Storage blocked') },
  } } })
  const { api } = await h.load('src/api/index.js')
  h.replies.push({ data: { user } })
  assert.equal((await api.login({})).user.id, user.id)
})
