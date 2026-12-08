import test from 'node:test'
import assert from 'node:assert/strict'
import { createApiHarness, plain } from './helpers/api-harness.mjs'
const user = { id: 1, email: 'person@example.test', displayName: 'Person' }
const tree = { id: 7, name: 'Family', role: 'owner', rootMemberId: null }
const person = { id: 12, firstName: 'Alex', hiddenFields: [] }
const link = { id: 5, parentId: 11, childId: 12 }
const marriage = { id: 8, spouse1Id: 11, spouse2Id: 12 }
const relation = { memberId: 12, label: 'Child', category: 'child' }
const invite = { id: 9, email: user.email, role: 'viewer', status: 'pending', link: 'https://example.test/invite/token' }
const invitationPreview = { treeName: 'Family', invitedBy: 'Owner', invitedEmail: user.email, role: 'viewer', status: 'pending' }
const access = { userId: 4, displayName: user.displayName, email: user.email, role: 'viewer' }
const cases = [
 ['me', [], 'GET', '/auth/me', user], ['listTrees', [], 'GET', '/trees', [tree]],
 ['createTree', [{name:'Family'}], 'POST', '/trees', tree, {name:'Family'}],
 ['getTree', [7], 'GET', '/trees/7', tree], ['updateTree', [7,{rootMemberId:12}], 'PATCH', '/trees/7', tree, {rootMemberId:12}],
 ['deleteTree', [7], 'DELETE', '/trees/7', null],
 ['listMembers', [7], 'GET', '/trees/7/members', [person]], ['getMember', [7,12], 'GET', '/trees/7/members/12', person],
 ['createMember', [7,{firstName:'Alex'}], 'POST', '/trees/7/members', person, {firstName:'Alex'}],
 ['updateMember', [7,12,{firstName:'Alex'}], 'PUT', '/trees/7/members/12', person, {firstName:'Alex'}],
 ['deleteMember', [7,12], 'DELETE', '/trees/7/members/12', null],
 ['getMemberLinks', [7,12], 'GET', '/trees/7/members/12/links', {parents:[link],children:[],spouses:[]}],
 ['addParentLink', [7,{parentId:11,childId:12}], 'POST', '/trees/7/parent-links', link, {parentId:11,childId:12}],
 ['removeParentLink', [7,5], 'DELETE', '/trees/7/parent-links/5', null],
 ['addMarriage', [7,{spouse1Id:11,spouse2Id:12}], 'POST', '/trees/7/marriages', marriage, {spouse1Id:11,spouse2Id:12}],
 ['updateMarriage', [7,8,{dateDivorced:'2026-11-04'}], 'PATCH', '/trees/7/marriages/8', marriage, {dateDivorced:'2026-11-04'}],
 ['getGraph', [7], 'GET', '/trees/7/graph', {treeId:7,nodes:[person],parentLinks:[],marriages:[]}],
 ['getRelationships', [7,12], 'GET', '/trees/7/members/12/relationships', [relation]],
 ['getRelationship', [7,11,12], 'GET', '/trees/7/relationship?from=11&to=12', relation],
 ['listInvitations', [7], 'GET', '/trees/7/invitations', [invite]],
 ['createInvitation', [7,{email:user.email,role:'viewer'}], 'POST', '/trees/7/invitations', invite, {email:user.email,role:'viewer'}],
 ['revokeInvitation', [7,9], 'DELETE', '/trees/7/invitations/9', null],
 ['getInvitation', ['a/b?#'], 'GET', '/invitations/a%2Fb%3F%23', invitationPreview],
 ['acceptInvitation', ['a/b?#'], 'POST', '/invitations/a%2Fb%3F%23/accept', tree, {}],
 ['listAccess', [7], 'GET', '/trees/7/access', [access]],
 ['updateAccess', [7,4,{role:'viewer'}], 'PATCH', '/trees/7/access/4', access, {role:'viewer'}],
 ['removeAccess', [7,4], 'DELETE', '/trees/7/access/4', null],
]
async function http(options) { const h=await createApiHarness(options); return {...h,...await h.load('src/api/http.js')} }
for(const [method,args,verb,url,result,body] of cases) test(`HTTP contract: ${method}`,async()=>{
 const h=await http(); h.replies.push(result===null?{status:204}:{data:result})
 assert.deepEqual(plain(await h.httpApi[method](...args)),result)
 assert.equal(h.records[0].url,'/api'+url); assert.equal(h.records[0].method,verb)
 assert.equal(h.records[0].credentials,'include'); assert.equal(h.records[0].body,body===undefined?undefined:JSON.stringify(body))
})
test('HTTP invitation preview maps PascalCase recipient email', async () => {
 const h=await http()
 h.replies.push({data:{treeName:'Family',invitedBy:'Owner',InvitedEmail:user.email,role:'viewer',status:'pending'}})
 assert.equal((await h.httpApi.getInvitation('token')).invitedEmail,user.email)
})
for(const raw of ['', '<html>SPA fallback</html>', 'null', '{}', '[]', '"wrong shape"']) test(`Required tree rejects invalid success: ${JSON.stringify(raw)}`,async()=>{
 const h=await http(); h.replies.push({raw}); await assert.rejects(h.httpApi.getTree(7),e=>e.name==='ApiError'&&e.status===502)
})
test('Graph rejects missing arrays, invalid nodes, and unexpected 204',async()=>{
 const h=await http()
 for(const reply of [{data:{treeId:7}},{data:{treeId:7,nodes:[null],parentLinks:[],marriages:[]}},{status:204}]){
  h.replies.push(reply); await assert.rejects(h.httpApi.getGraph(7),e=>e.status===502)
 }
})
test('Nullable relationship accepts JSON null but not an empty response',async()=>{
 const h=await http(); h.replies.push({data:null}); assert.equal(await h.httpApi.getRelationship(7,1,2),null)
 h.replies.push({raw:''}); await assert.rejects(h.httpApi.getRelationship(7,1,2),e=>e.status===502)
})
test('Login and register validate users and support bearer or cookie sessions',async()=>{
 const h=await http(); h.replies.push({data:{token:'token-one',user}})
 assert.deepEqual(plain(await h.httpApi.login({email:user.email,password:'test-password'})),{token:'token-one',user})
 assert.equal(h.tokenStore.get(),'token-one'); h.replies.push({data:user}); await h.httpApi.me()
 assert.equal(h.records[1].headers.Authorization,'Bearer token-one')
 h.replies.push({data:{user}}); await h.httpApi.register({email:user.email,displayName:user.displayName,password:'test-password'})
 assert.equal(h.tokenStore.get(),null); h.replies.push({data:{token:'bad',user:null}})
 await assert.rejects(h.httpApi.login({}),e=>e.status===502); assert.equal(h.tokenStore.get(),null)
})
test('ProblemDetails, HTML error pages, and offline failures become actionable errors',async()=>{
 const h=await http(); h.replies.push({status:400,data:{title:'Invalid',detail:'Name required',errors:{FirstName:['Enter a name']}}})
 await assert.rejects(h.httpApi.createMember(7,{}),e=>e.status===400&&e.message==='Name required'&&e.errors.FirstName[0]==='Enter a name')
 h.replies.push({error:new Error('offline')}); await assert.rejects(h.httpApi.listTrees(),e=>e.status===0&&e.message.includes('connection'))
 h.replies.push({status:403,raw:'<html>Forbidden</html>'}); await assert.rejects(h.httpApi.getTree(7),e=>e.status===403&&!e.message.includes('<html>'))
})
test('Logout clears stale token on failure; base URLs tolerate trailing slash',async()=>{
 const h=await http({env:{VITE_API_URL:'/family/api/'}}); h.tokenStore.set('old'); h.replies.push({status:500,data:{message:'Failed'}})
 await assert.rejects(h.httpApi.logout()); assert.equal(h.tokenStore.get(),null); assert.equal(h.records[0].url,'/family/api/auth/logout')
})
test('Omitted private values remain omitted in edit payload',async()=>{
 const h=await http(); h.replies.push({data:person}); await h.httpApi.updateMember(7,12,{firstName:'Changed',deathDate:null})
 const body=JSON.parse(h.records[0].body); assert.equal('birthDate' in body,false); assert.equal('biography' in body,false); assert.equal(body.deathDate,null)
})
test('Public role is a valid read-only tree response',async()=>{
 const h=await http(); h.replies.push({data:{...tree,role:'public'}}); assert.equal((await h.httpApi.getTree(7)).role,'public')
})
test('Authenticated 401 expires session for direct mutations; repeated 401 notifies once',async()=>{
 const h=await createApiHarness(); const {createApiClient}=await h.load('src/api/session.js')
 const unauthorized=Object.assign(new Error('Expired'),{status:401}); let cleared=0, expired=0
 const {api,subscribeSessionExpired}=createApiClient({login:async()=>({user}),updateMember:async()=>{throw unauthorized},updateTree:async()=>{throw unauthorized}},()=>{cleared++})
 subscribeSessionExpired(()=>{expired++}); await api.login({}); await assert.rejects(api.updateMember()); await assert.rejects(api.updateTree())
 assert.equal(expired,1); assert.equal(cleared,2)
})
test('Anonymous reads and failed credentials do not emit expiry',async()=>{
 const h=await createApiHarness(); const {createApiClient}=await h.load('src/api/session.js')
 const unauthorized=Object.assign(new Error('Sign in'),{status:401}); let expired=0, cleared=0
 const {api,subscribeSessionExpired}=createApiClient({login:async()=>{throw unauthorized},register:async()=>{throw unauthorized},getTree:async()=>{throw unauthorized}},()=>{cleared++})
 subscribeSessionExpired(()=>{expired++}); await assert.rejects(api.login()); await assert.rejects(api.register()); await assert.rejects(api.getTree())
 assert.equal(expired,0); assert.equal(cleared,1)
})
test('A stale response cannot expire a newer login',async()=>{
 const h=await createApiHarness(); const {createApiClient}=await h.load('src/api/session.js'); let rejectOld, expired=0
 const {api,subscribeSessionExpired}=createApiClient({login:async()=>({user}),updateMember:()=>new Promise((resolve,reject)=>{rejectOld=reject})})
 subscribeSessionExpired(()=>{expired++}); await api.login(); const old=api.updateMember(); await api.login()
 rejectOld(Object.assign(new Error('Old session'),{status:401})); await assert.rejects(old); assert.equal(expired,0)
})

test('Exported API client expires HTTP-backed sessions after a direct write',async()=>{
 const h=await createApiHarness({env:{VITE_BACKEND:'http'}})
 const {api,subscribeSessionExpired}=await h.load('src/api/index.js')
 let expired=0
 const unsubscribe=subscribeSessionExpired(()=>{expired++})
 h.replies.push({data:{token:'real-token',user}})
 await api.login({email:user.email,password:'test-password'})
 h.replies.push({status:401,data:{message:'Expired'}})
 await assert.rejects(api.updateTree(7,{name:'Updated'}),e=>e.status===401)
 assert.equal(expired,1)
 assert.equal(h.storage.has('lafadalu-token'),false)
 unsubscribe()
})
