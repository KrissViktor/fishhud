import {createHash} from 'node:crypto'
import {spawn,execFileSync} from 'node:child_process'
import {mkdtempSync,readFileSync,rmSync} from 'node:fs'
import {tmpdir} from 'node:os'
import {join} from 'node:path'
import {once} from 'node:events'
import {DatabaseSync} from 'node:sqlite'
import assert from 'node:assert/strict'
import {fileURLToPath} from 'node:url'
const dir=mkdtempSync(join(tmpdir(),'fishhud-'))
const entry=fileURLToPath(new URL('server.mjs',import.meta.url))
const env={...process.env,PORT:'18879',HUD_URL:'http://127.0.0.1:18879',HUD_DB:join(dir,'test.sqlite')}
const config=join(dir,'key')
execFileSync(process.execPath,[entry,'invite',config],{env})
const [base,key]=readFileSync(config,'utf8').trim().split('\n')
const hash=x=>createHash('sha256').update(x).digest('hex')
const register=(id,key,device)=>{
 const db=new DatabaseSync(env.HUD_DB)
 db.prepare('INSERT INTO devices VALUES(?,?,?)').run(id,hash(device),hash(key))
 db.close()
}
const server=spawn(process.execPath,[entry],{env,stdio:['ignore','pipe','inherit']})
try{
 await once(server.stdout,'data')
 register(1,key,'a'.repeat(64))
 const post=(path,payload,k=key,d='a'.repeat(64))=>fetch(base+path,{method:'POST',headers:{'X-Hud-Device':d,Authorization:'Bearer '+k},body:JSON.stringify(payload)})
 const row={id:'f12345678-0000-4000-abcd-0123456789ab',job:'fish',day:'2026-12-19',label:'Рыба',pay:15.23,quantity:817,seconds:0}
 const info={version:'6.3.9',login:"a".repeat(64),staticId:'123456',who:'Example User',job:'Рыбалка',shots:true,open:true,data:[row]}
 assert.equal((await fetch(base+'/data')).status,401)
 assert.equal((await post('/sync',info,'wrong')).status,401)
 const timing={sessionStart:'2026-12-19T19:07:02',clock:'19:44:41'}
 const {ticket,need}=await (await post('/sync',{...info,data:[{...row,...timing}]})).json()
 assert.equal(need,row.id)
 await post('/image',{id:need,bytes:'/9j/2Q=='})
 const login=await post('/login',{ticket},'')
 assert.equal(login.status,200)
 assert.equal((await post('/login',{ticket},'')).status,401)
 const headers={Cookie:login.headers.get('set-cookie').split(';')[0]}
 const get=path=>fetch(base+path,{headers})
 await post('/sync',{...info,who:'Updated User',open:false})
 const data=await (await get('/data')).json()
 const pass=(path,cookie={},password='test-pass-long',number='123456')=>fetch(base+path,{method:'POST',headers:{Origin:base,...cookie},body:JSON.stringify({number,password})})
 assert.equal(data.setup,'123456')
 assert.equal((await pass('/password/set')).status,403)
 assert.equal((await pass('/password/set',headers,undefined,'654321')).status,403)
 assert.equal((await pass('/password/set',headers)).status,200)
 assert.equal((await pass('/password/set',headers)).status,403)
 assert.equal((await pass('/password',{},'incorrect-password')).status,401)
 const signed=await pass('/password')
 assert.equal(signed.status,200)
 const authHeaders={Cookie:signed.headers.get('set-cookie').split(';')[0]}
 assert.equal((await (await fetch(base+'/data',{headers:authHeaders})).json()).viewer,data.viewer)
 assert.equal((await fetch(base+'/external/items')).status,401)
 const feedDb=new DatabaseSync(env.HUD_DB)
 const {save}=await import('./ext.mjs')
 for(const [at,averagePrice] of [[1,100],[2,100],[3,200]])save(feedDb,'items',{itemStatistics:[{itemId:42,itemName:'Fish',averagePrice}]},at)
 for(const [at,familyName] of [[1,'A'],[2,'B']])save(feedDb,'mansions',{mansions:[{zoneId:5,mansionName:'Test',familyName}]},at)
 feedDb.close()
 assert.deepEqual((await (await get('/external/items?id=42')).json()).rows.map(x=>x.averagePrice),[200,100])
 assert.deepEqual((await (await get('/external/mansions?id=5')).json()).rows.map(x=>x.familyName),['B','A'])
 assert.equal(data.clients,undefined)
 assert.equal(data.owners[0].nick,'Updated User')
 assert.equal(data.owners[0].staticId,'123456')
 assert.equal((await post('/sync',{...info,staticId:'654321'})).status,409)
 assert.equal(data.rows.length,1);assert.equal(data.rows[0].pay,1523)
 assert.equal(data.rows[0].sessionStart,timing.sessionStart)
 assert.equal(data.rows[0].clock,timing.clock)
 const photo=await get('/photo/1/f1234567800004000abcd0123456789ab')
 assert.equal(photo.status,200)
 assert.equal(photo.headers.get('content-type'),'image/jpeg')
 assert.equal(Buffer.from(await photo.arrayBuffer()).toString('base64'),'/9j/2Q==')
 const batch={...info,open:false,data:[row,{...row,id:'fa'},{...row,id:'fb'},{...row,id:'fc',hasPhoto:false}]}
 assert.deepEqual((await (await post('/sync',batch)).json()).pending,['fb','fa'])
 assert.deepEqual((await (await post('/sync',info)).json()).pending,[])
 const second=join(dir,'second')
 execFileSync(process.execPath,[entry,'invite',second],{env})
 const key2=readFileSync(second,'utf8').trim().split('\n')[1]
 register(2,key2,'b'.repeat(64))
 const changes=[{name:'Альбула',base:0,cents:81}]
 assert.equal((await post('/prices',{changes},'bad')).status,401)
 assert.equal((await post('/prices',{changes})).status,200)
 const snapshot=await (await post('/prices',{changes:[]},key2,'b'.repeat(64))).json()
 assert.equal(snapshot.prices.find(p=>p.name==='Альбула').cents,81)
 await post('/prices',{changes:[{...changes[0],cents:79}]},key2,'b'.repeat(64))
 const fresh=await (await get('/data')).json()
 assert.equal(fresh.changes.length,1)
 assert.equal(fresh.changes[0].cents,81)
 assert.equal((await post('/sync',info,key2,'b'.repeat(64))).status,409)
 const car='1234567812345678'
 await post('/sync',{...info,data:[{...row,job:'drive',id:'d20261219'+car}]})
 const url='/car/1/'+car+'/1'
 const options={headers:{...headers,Origin:base},method:'POST',body:Buffer.from('/9j/2Q==','base64')}
 assert.equal((await fetch(base+url,options)).status,200)
 assert.equal((await fetch(base+url.replace('/1/','/2/'),options)).status,403)
 assert.equal((await get(url)).status,200)
 assert.equal((await fetch(base+url,{...options,method:'DELETE'})).status,200)
 assert.equal((await get(url)).status,404)
 const revoke=id=>fetch(base+'/revoke',{method:'POST',headers:{...headers,Origin:base,'X-Remove-Owner':String(id)}})
 assert.equal((await revoke(2)).status,403)
 const signup=(number,d,k)=>post('/register',{number,nick:'Test User'},k,d.repeat(64))
 const decide=(id,decision)=>fetch(base+'/decide',{method:'POST',headers:{...headers,Origin:base,'X-Request-Id':id,'X-Decision':decision}})
 const pending=async()=> (await (await get('/data')).json()).requests
 assert.equal((await fetch(base+'/favicon.svg')).headers.get('content-type'),'image/svg+xml')
 assert.equal((await decide(key,'new')).status,403)
 assert.equal((await post('/sync',info,key,'c'.repeat(64))).status,403)
 const db=new DatabaseSync(env.HUD_DB)
 db.exec('INSERT INTO admins VALUES(1)')
 assert.equal((await decide(key,'new')).status,403)
 db.exec("UPDATE owners SET staticId='276490' WHERE id=1")
 db.close()
 const first=hash('first'),next=hash('next')
 assert.equal((await signup('0276490','e',first)).status,400)
 assert.equal((await (await signup('357','e',first)).json()).state,'pending')
 assert.equal((await post('/sync',info,first,'e'.repeat(64))).status,401)
 const req=(await pending())[0]
 assert.equal((await decide(req.id,'new')).status,200)
 assert.equal((await decide(req.id,'new')).status,404)
 assert.equal((await (await signup('357','e',first)).json()).state,'approved')
 assert.equal((await post('/check-static',{staticId:'276490'},first,'e'.repeat(64))).status,409)
 assert.equal((await post('/sync',{...info,staticId:'357'},first,'f'.repeat(64))).status,403)
 assert.equal((await post('/sync',{...info,staticId:'357'},first,'e'.repeat(64))).status,200)
 await signup('357','f',next)
 const extra=(await pending())[0]
 assert.equal((await decide(extra.id,'new')).status,409)
 assert.equal((await decide(extra.id,'extra')).status,200)
 assert.equal((await post('/sync',{...info,staticId:'357'},next,'f'.repeat(64))).status,200)
 await signup('357','f',hash('replace'))
 assert.equal((await decide((await pending())[0].id,'replace')).status,200)
 assert.equal((await post('/prices',{changes:[]},next,'f'.repeat(64))).status,410)
 await signup('654','c',hash('deny'))
 assert.equal((await decide((await pending())[0].id,'deny')).status,200)
 assert.equal((await (await signup('654','c',hash('deny'))).json()).state,'denied')
 assert.equal((await revoke(1)).status,400)
 assert.equal((await post('/icon',{name:'Альбула',bytes:'/9j/2Q=='},key2,'b'.repeat(64))).status,200)
 assert.equal((await post('/icon',{name:'Плотва',bytes:'/9j/2Q=='},key2,'b'.repeat(64))).status,400)
 const blank=Buffer.from([255,216,255,192,0,17,8,0,222,1,119,255,217]).toString('base64')
 assert.equal((await post('/icon',{name:'Плотва',bytes:blank},key2,'b'.repeat(64))).status,400)
 const icon='/icon/'+encodeURIComponent('Альбула')
 assert.equal((await get(icon)).status,200)
 assert.equal((await fetch(base+icon)).status,401)
 assert.equal((await revoke(2)).status,200)
 assert.equal((await get(icon)).status,404)
 assert.equal((await post('/prices',{changes:[]},key2,'b'.repeat(64))).status,410)
 const fid='f'+'a'.repeat(32)
 const fish={released:false,paid:null,rate:80,estimate:65360,approx:false}
 const syncFish=async(f,deleted=[])=>{
  const res=await post('/sync',{...info,staticId:'276490',open:false,deleted,data:[{...row,id:fid,fish:f}]})
  assert.equal(res.status,200)
  return (await (await get('/data')).json()).rows.find(r=>r.id===fid&&r.owner===1)
 }
 assert.equal((await syncFish(fish)).pay,65360)
 assert.equal((await syncFish({...fish,paid:0})).pay,0)
 assert.equal((await syncFish({...fish,paid:250})).pay,250)
 const released=await syncFish({...fish,paid:250,released:true})
 assert.equal(released.pay,0);assert.equal(released.fish.released,true)
 assert.equal(await syncFish(fish,[fid]),undefined)
 assert.equal(await syncFish(fish),undefined)
 const clients=(await (await get('/data')).json()).clients
 assert.ok(clients.some(c=>c.owner===1&&c.version==='6.3.9'&&c.lastSync>0&&c.offline===0))
 assert.ok(clients.every(c=>!c.hash&&!c.device))
 await post('/offline',{})
 assert.ok((await (await get('/data')).json()).clients.some(c=>c.owner===1&&c.offline===1))
 assert.equal((await get('/data')).status,200)
 const resumed={...info,staticId:'276490',open:false}
 assert.equal((await post('/sync',resumed)).status,200)
 assert.equal((await get('/data')).status,200)
 assert.equal((await post('/sync',{...resumed,login:'b'.repeat(64)})).status,200)
 assert.equal((await get('/data')).status,401)
 assert.equal((await get('/photo/1/f1234567800004000abcd0123456789ab')).status,401)
 if(process.argv[2]){
  const client=spawn(process.argv[2],['--test','--sync-test',config],{windowsHide:true})
  const [code]=await once(client,'exit')
  assert.equal(code,0)
 }
 console.log('Site tests passed')
}finally{
 server.kill();await once(server,'exit');rmSync(dir,{recursive:true})
}
