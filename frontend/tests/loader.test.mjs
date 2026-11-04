import test from 'node:test'
import assert from 'node:assert/strict'
import { createLatestLoader } from '../src/api/latestLoader.js'
const deferred=()=>{let resolve,reject;const promise=new Promise((yes,no)=>{resolve=yes;reject=no});return{promise,resolve,reject}}
const callbacks=(states)=>({onStart:()=>states.push('loading'),onSuccess:data=>states.push(data),onError:error=>states.push(error.message)})
test('Slower earlier reload cannot overwrite newer data',async()=>{
 const loader=createLatestLoader(),first=deferred(),second=deferred(),states=[]
 const a=loader.run(()=>first.promise,callbacks(states));const b=loader.run(()=>second.promise,callbacks(states))
 second.resolve('new data');await b;first.resolve('stale data');await a
 assert.deepEqual(states,['loading','loading','new data'])
})
test('Earlier failure cannot replace a newer successful load',async()=>{
 const loader=createLatestLoader(),first=deferred(),states=[]
 const a=loader.run(()=>first.promise,callbacks(states));await loader.run(async()=>'current',callbacks(states))
 first.reject(new Error('obsolete failure'));await a;assert.deepEqual(states,['loading','loading','current'])
})
test('Unmount or local edit invalidates pending responses, while subsequent scope can load',async()=>{
 const loader=createLatestLoader(),first=deferred(),states=[]
 const a=loader.run(()=>first.promise,callbacks(states));loader.invalidate();first.resolve('private old data');await a
 assert.deepEqual(states,['loading']);await loader.run(async()=>'public data',callbacks(states));assert.deepEqual(states,['loading','loading','public data'])
})
test('Synchronous loader errors use normal error handling',async()=>{
 const loader=createLatestLoader(),states=[];await loader.run(()=>{throw new Error('Invalid loader')},callbacks(states))
 assert.deepEqual(states,['loading','Invalid loader'])
})


test('cross-tab resynchronization invalidates old sessions without erasing the new token', async () => {
  const { createApiClient } = await import('../src/api/session.js')
  let cleared = 0
  let rejectOld
  const oldWrite = new Promise((_, reject) => { rejectOld = reject })
  const client = createApiClient({ login: async () => ({}), save: () => oldWrite, me: async () => ({ id: 2 }) }, () => { cleared++ })
  await client.api.login()
  const pending = client.api.save()
  client.clearSession({ preserveToken: true })
  await client.api.me()
  rejectOld({ status: 401 })
  await assert.rejects(pending)
  assert.equal(cleared, 0)
  client.clearSession()
  assert.equal(cleared, 1)
})
