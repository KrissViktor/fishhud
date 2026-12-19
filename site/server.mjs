import {createServer} from 'node:http'
import {randomBytes,createHash} from 'node:crypto'
import {DatabaseSync} from 'node:sqlite'
import {readFileSync,writeFileSync} from 'node:fs'
const port=Number(process.env.PORT||8787)
const origin=new URL(process.env.HUD_URL||'http://127.0.0.1:'+port).origin
const secure=origin.startsWith('https:')
if(!secure && !origin.startsWith('http://127.0.0.1:'))throw Error('HTTPS required')
const token=()=>randomBytes(32).toString('hex')
const digest=s=>createHash('sha256').update(s).digest('hex')
const db=new DatabaseSync(process.env.HUD_DB||'hud.sqlite')
db.exec('PRAGMA foreign_keys=ON; CREATE TABLE IF NOT EXISTS owners(id INTEGER PRIMARY KEY AUTOINCREMENT, hash TEXT UNIQUE, nick TEXT, job TEXT, seen INTEGER); CREATE TABLE IF NOT EXISTS events(owner INTEGER REFERENCES owners ON DELETE CASCADE,id TEXT, day TEXT,job TEXT,label TEXT,pay INTEGER,quantity REAL,seconds INTEGER,photo BLOB,PRIMARY KEY(owner,id))')
const sql=s=>db.prepare(s)
if(process.argv[2]==='invite'){
 const key=token()
 writeFileSync(process.argv[3]||'site.txt',origin+'\n'+key+'\n',{flag:'wx',mode:0o600})
 console.log('Owner',sql('INSERT INTO owners(hash,seen) VALUES(?,0)').run(digest(key)).lastInsertRowid)
 process.exit()
}
if(process.argv[2]==='revoke'){
 sql('DELETE FROM owners WHERE id=?').run(Number(process.argv[3]))
 process.exit()
}
const pages=new Map(), tickets=new Map()
const clear=id=>{for(const map of [pages,tickets])for(const [k,v] of map)if(v.id===id)map.delete(k)}
const live=id=>!!sql('SELECT id FROM owners WHERE id=? AND seen>?').get(id,Date.now()-35000)
setInterval(()=>{for(const map of [pages,tickets])for(const [k,v] of map)if(v.end<Date.now()||!live(v.id))map.delete(k)},5000).unref()
const html=readFileSync(new URL('./index.html',import.meta.url))
const script=readFileSync(new URL('./app.js',import.meta.url))
const clean=s=>typeof s==='string' && s.length<=150
const server=createServer(async(req,res)=>{
 const send=(code,data='',type='application/json')=>{
  res.writeHead(code,{'Content-Type':type,'Cache-Control':'no-store','X-Content-Type-Options':'nosniff','Referrer-Policy':'no-referrer','Content-Security-Policy':"default-src 'self'; style-src 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'"})
  res.end(typeof data==='object'&&!Buffer.isBuffer(data)?JSON.stringify(data):data)
 }
 try{
 const path=req.url
 if(req.method==='GET'){
  if(path==='/')return send(200,html,'text/html; charset=utf-8')
  if(path==='/app.js')return send(200,script,'text/javascript')
  const session=pages.get((req.headers.cookie||'').match(/(?:^|; )hud=([a-f0-9]+)/)?.[1])
  if(!session||session.end<Date.now()||!live(session.id))return send(401)
  if(path==='/data')return send(200,{
   owners:sql('SELECT id,nick,job,seen FROM owners WHERE seen>0 OR EXISTS(SELECT 1 FROM events WHERE owner=owners.id)').all(),
   rows:sql('SELECT owner,id,day,job,label,pay,quantity,seconds,photo IS NOT NULL AS shot FROM events ORDER BY day DESC').all(),
   now:Date.now()
  })
  const m=path.match(/^\/photo\/(\d+)\/([ftd][a-f0-9]+)$/)
  if(m){
   const image=sql('SELECT photo FROM events WHERE owner=? AND id=?').get(+m[1],m[2])?.photo
   if(image)return send(200,image,image[0]===137?'image/png':'image/jpeg')
  }
  return send(404)
 }
 if(req.method!=='POST'||(req.headers.origin&&req.headers.origin!==origin))return send(403)
 const owner=sql('SELECT id FROM owners WHERE hash=?').get(digest((req.headers.authorization||'').replace(/^Bearer /,'')))?.id
 if(!owner&&path!=='/login')return send(401)
 const chunks=[];let n=0
 for await(const c of req){n+=c.length;if(n>(owner?8000000:256))return send(413);chunks.push(c)}
 const body=JSON.parse(Buffer.concat(chunks).toString())
 if(path==='/login'){
  const t=tickets.get(body.ticket)
  tickets.delete(body.ticket)
  if(!t||t.end<Date.now()||!live(t.id))return send(401)
  const sid=token()
  pages.set(sid,{id:t.id,end:Date.now()+86400000})
  res.setHeader('Set-Cookie','hud='+sid+'; HttpOnly; SameSite=Strict; Path=/'+(secure?'; Secure':''))
  return send(200,{})
 }
 if(path==='/offline'){
  clear(owner);sql('UPDATE owners SET seen=0 WHERE id=?').run(owner)
  return send(200,{})
 }
 if(path==='/image'){
  const img=Buffer.from(body.bytes,'base64')
  if(img.length>3000000||![137,255].includes(img[0]))return send(400)
  sql('UPDATE events SET photo=? WHERE owner=? AND id=?').run(img,owner,body.id)
  return send(200,{})
 }
 if(path!=='/sync'||!Array.isArray(body.data)||!clean(body.who)||!clean(body.job))return send(400)
 if(!live(owner))clear(owner)
 const put=sql('INSERT INTO events(owner,id,day,job,label,pay,quantity,seconds) VALUES(?,?,?,?,?,?,?,?) ON CONFLICT(owner,id) DO UPDATE SET pay=excluded.pay,label=excluded.label,quantity=excluded.quantity,seconds=excluded.seconds')
 db.exec('BEGIN')
 try{
  sql('UPDATE owners SET nick=?,job=?,seen=? WHERE id=?').run(body.who,body.job,Date.now(),owner)
  for(const e of body.data){
   if(!/^[ftd][a-f0-9]{1,40}$/.test(e.id)||!/^\d{4}-\d\d-\d\d$/.test(e.day)||!['truck','fish','drive'].includes(e.job)||!clean(e.label)||![e.pay,e.quantity,e.seconds].every(Number.isFinite))throw Error()
   put.run(owner,e.id,e.day,e.job,e.label,Math.round(e.pay*100),e.quantity,e.seconds)
  }
  if(!body.shots)sql('UPDATE events SET photo=NULL WHERE owner=? AND photo IS NOT NULL').run(owner)
  db.exec('COMMIT')
 }catch{db.exec('ROLLBACK');return send(400)}
 const ticket=body.open?token():''
 if(ticket)tickets.set(ticket,{id:owner,end:Date.now()+30000})
 const need=body.shots?sql("SELECT id FROM events WHERE owner=? AND job!='drive' AND photo IS NULL ORDER BY day DESC LIMIT 1").get(owner)?.id:''
 return send(200,{ticket,need:need||''})
 }catch{return send(400)}
})
server.listen(port,'127.0.0.1',()=>console.log(origin))
