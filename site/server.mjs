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
for(const col of ['sessionStart','clock']){
 if(!sql('PRAGMA table_info(events)').all().some(c=>c.name===col))db.exec('ALTER TABLE events ADD COLUMN '+col+' TEXT')
}
if(!sql('PRAGMA table_info(owners)').all().some(c=>c.name==='staticId'))db.exec('ALTER TABLE owners ADD COLUMN staticId TEXT')
db.exec('CREATE UNIQUE INDEX IF NOT EXISTS static_owner ON owners(staticId)')
function canonical(id){
 if(typeof id!=='string')return ''
 if(/^f[a-f0-9]{8}-(?:[a-f0-9]{4}-){3}[a-f0-9]{12}$/i.test(id))return id.replaceAll('-','').toLowerCase()
 return id
}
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
db.exec('CREATE TABLE IF NOT EXISTS prices(name TEXT PRIMARY KEY,cents INTEGER,changed INTEGER); CREATE TABLE IF NOT EXISTS price_log(name TEXT,previous INTEGER,cents INTEGER,changed INTEGER); CREATE INDEX IF NOT EXISTS price_date ON price_log(changed)')
const catalog=JSON.parse(readFileSync(new URL('./catalog.json',import.meta.url),'utf8'))
for(const [name,cents] of Object.entries(catalog))if(cents)sql('INSERT OR IGNORE INTO prices VALUES(?,?,0)').run(name,cents)
const day=86400000
const purge=()=>sql('DELETE FROM price_log WHERE changed<=?').run(Date.now()-day)
purge()
setInterval(purge,60000).unref()
function exchange(owner,changes){
 if(!Array.isArray(changes)||changes.length>Object.keys(catalog).length)return null
 const names=new Set()
 for(const c of changes){
  if(!c||typeof c.name!=='string'||!Object.hasOwn(catalog,c.name)||names.has(c.name)||!Number.isInteger(c.cents)||c.cents<1||c.cents>=500||!Number.isSafeInteger(c.base))return null
  names.add(c.name)
 }
 if(changes.length){
  db.exec('BEGIN IMMEDIATE')
  try{
   for(const c of changes){
    const old=sql('SELECT * FROM prices WHERE name=?').get(c.name)
    if(old?.cents===c.cents||(old?.changed??0)!==c.base)continue
    const time=Math.max(Date.now(),c.base+1)
    sql('INSERT OR REPLACE INTO prices VALUES(?,?,?)').run(c.name,c.cents,time)
    sql('INSERT INTO price_log VALUES(?,?,?,?)').run(c.name,old?.cents??null,c.cents,time)
   }
   db.exec('COMMIT')
  }catch(e){db.exec('ROLLBACK');throw e}
 }
 return {prices:sql('SELECT * FROM prices ORDER BY name').all(),staticId:sql('SELECT staticId FROM owners WHERE id=?').get(owner).staticId||''}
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
   owners:sql('SELECT id,nick,job,seen,staticId FROM owners WHERE seen>0 OR EXISTS(SELECT 1 FROM events WHERE owner=owners.id)').all(),
   rows:sql('SELECT owner,id,day,job,label,pay,quantity,seconds,sessionStart,clock,photo IS NOT NULL AS shot FROM events ORDER BY day DESC,sessionStart DESC,clock DESC').all(),
   prices:sql('SELECT * FROM prices ORDER BY name').all(),
   changes:sql('SELECT * FROM price_log WHERE changed>? ORDER BY changed DESC').all(Date.now()-day),
   now:Date.now()
  })
  const m=path.match(/^\/photo\/(\d+)\/([ftd][a-f0-9]+)$/)
  if(m){
   const image=sql('SELECT photo FROM events WHERE owner=? AND id=?').get(+m[1],m[2])?.photo
   if(image)return send(200,Buffer.from(image),image[0]===137?'image/png':'image/jpeg')
  }
  return send(404)
 }
 if(req.method!=='POST'||(req.headers.origin&&req.headers.origin!==origin))return send(403)
 const owner=sql('SELECT id FROM owners WHERE hash=?').get(digest((req.headers.authorization||'').replace(/^Bearer /,'')))?.id
 if(!owner&&path!=='/login')return send(401)
 const chunks=[];let n=0
 for await(const c of req){n+=c.length;if(n>(owner?8000000:256))return send(413);chunks.push(c)}
 const body=JSON.parse(Buffer.concat(chunks).toString())
 if(path==='/prices'){
  const result=exchange(owner,body.changes)
  return result?send(200,result):send(400)
 }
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
  sql('UPDATE events SET photo=? WHERE owner=? AND id=?').run(img,owner,canonical(body.id))
  return send(200,{})
 }
 if(path!=='/sync'||!Array.isArray(body.data)||!clean(body.who)||!clean(body.job))return send(400)
 const number=body.staticId||null
 if(number!==null&&(typeof number!=='string'||!/^[0-9]{1,10}$/.test(number)))return send(400)
 const bound=sql('SELECT staticId FROM owners WHERE id=?').get(owner).staticId
 if(number&&((bound&&number!==bound)||sql('SELECT id FROM owners WHERE staticId=? AND id<>?').get(number,owner)))return send(409,{error:'static_conflict'})
 const original=new Map()
 if(!live(owner))clear(owner)
 const put=sql('INSERT INTO events(owner,id,day,job,label,pay,quantity,seconds,sessionStart,clock) VALUES(?,?,?,?,?,?,?,?,?,?) ON CONFLICT(owner,id) DO UPDATE SET pay=excluded.pay,label=excluded.label,quantity=excluded.quantity,seconds=excluded.seconds,sessionStart=coalesce(excluded.sessionStart,events.sessionStart),clock=coalesce(excluded.clock,events.clock)')
 db.exec('BEGIN')
 try{
  sql('UPDATE owners SET nick=?,job=?,seen=?,staticId=coalesce(staticId,?) WHERE id=?').run(body.who,body.job,Date.now(),number,owner)
  for(const e of body.data){
   const id=canonical(e.id)
   if(body.shots && e.job!=='drive' && e.hasPhoto!==false)original.set(id,e.id)
   if(!/^[ftd][a-f0-9]{1,40}$/.test(id)||!/^\d{4}-\d\d-\d\d$/.test(e.day)||!['truck','fish','drive'].includes(e.job)||!clean(e.label)||![e.pay,e.quantity,e.seconds].every(Number.isFinite))throw Error()
   if(e.sessionStart!=null||e.clock!=null){
    if(!clean(e.sessionStart)||!clean(e.clock)||!/^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d$/.test(e.sessionStart)||!/^\d\d:\d\d:\d\d$/.test(e.clock))throw Error()
   }
   put.run(owner,id,e.day,e.job,e.label,Math.round(e.pay*100),e.quantity,e.seconds,e.sessionStart??null,e.clock??null)
  }
  if(!body.shots)sql('UPDATE events SET photo=NULL WHERE owner=? AND photo IS NOT NULL').run(owner)
  db.exec('COMMIT')
 }catch{db.exec('ROLLBACK');return send(400)}
 const ticket=body.open?token():''
 if(ticket)tickets.set(ticket,{id:owner,end:Date.now()+30000})
 const pending=body.shots?sql("SELECT id FROM events WHERE owner=? AND job!='drive' AND photo IS NULL ORDER BY day DESC,rowid DESC").all(owner)
  .map(r=>original.get(r.id)).filter(Boolean).slice(0,8):[]
 return send(200,{ticket,need:pending[0]||'',pending,staticId:bound||number||''})
 }catch{return send(400)}
})
server.listen(port,'127.0.0.1',()=>console.log(origin))
