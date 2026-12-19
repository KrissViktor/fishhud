import {spawn,execFileSync} from 'node:child_process'
import {mkdtempSync,readFileSync,rmSync} from 'node:fs'
import {tmpdir} from 'node:os'
import {join} from 'node:path'
import {once} from 'node:events'
import assert from 'node:assert/strict'
import {fileURLToPath} from 'node:url'
const dir=mkdtempSync(join(tmpdir(),'fishhud-'))
const entry=fileURLToPath(new URL('server.mjs',import.meta.url))
const env={...process.env,PORT:'18879',HUD_URL:'http://127.0.0.1:18879',HUD_DB:join(dir,'test.sqlite')}
const config=join(dir,'key')
execFileSync(process.execPath,[entry,'invite',config],{env})
const [base,key]=readFileSync(config,'utf8').trim().split('\n')
const server=spawn(process.execPath,[entry],{env,stdio:['ignore','pipe','inherit']})
try{
 await once(server.stdout,'data')
 const post=(path,payload,k=key)=>fetch(base+path,{method:'POST',headers:{Authorization:'Bearer '+k},body:JSON.stringify(payload)})
 const row={id:'f123',job:'fish',day:'2026-12-19',label:'Рыба',pay:15.23,quantity:817,seconds:0}
 const info={who:'Example User',job:'Рыбалка',shots:true,open:true,data:[row]}
 assert.equal((await fetch(base+'/data')).status,401)
 assert.equal((await post('/sync',info,'wrong')).status,401)
 const {ticket,need}=await (await post('/sync',info)).json()
 assert.equal(need,row.id)
 await post('/image',{id:need,bytes:'/9j/2Q=='})
 const login=await post('/login',{ticket},'')
 assert.equal(login.status,200)
 assert.equal((await post('/login',{ticket},'')).status,401)
 const headers={Cookie:login.headers.get('set-cookie').split(';')[0]}
 const get=path=>fetch(base+path,{headers})
 await post('/sync',{...info,who:'Updated User',open:false})
 const data=await (await get('/data')).json()
 assert.equal(data.owners[0].nick,'Updated User')
 assert.equal(data.rows.length,1);assert.equal(data.rows[0].pay,1523)
 assert.equal((await get('/photo/1/f123')).status,200)
 await post('/offline',{})
 assert.equal((await get('/data')).status,401)
 assert.equal((await get('/photo/1/f123')).status,401)
 if(process.argv[2]){
  const client=spawn(process.argv[2],['--test','--sync-test',config],{windowsHide:true})
  const [code]=await once(client,'exit')
  assert.equal(code,0)
 }
 console.log('Site tests passed')
}finally{
 server.kill();await once(server,'exit');rmSync(dir,{recursive:true})
}

