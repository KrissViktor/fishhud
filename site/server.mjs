import {isIP} from 'node:net'
import {createRequire} from 'node:module'
import {existsSync} from 'node:fs'
const geoRoot='/data/geo/node_modules/'
const regions=new Intl.DisplayNames(['ru'],{type:'region'})
const databases={}
if(existsSync(geoRoot+'mmdb-lib')){
 try{
  const {Reader}=createRequire(import.meta.url)(geoRoot+'mmdb-lib')
  for(const version of [4,6])databases[version]=new Reader(readFileSync(geoRoot+'@ip-location-db/dbip-city-mmdb/dbip-city-ipv'+version+'.mmdb'))
 }catch{console.error('GeoIP database unavailable')}
}
function locationFor(req){
 const peer=req.socket.remoteAddress
 const forwarded=req.headers['x-forwarded-for']?.split(',').at(-1).trim()
 const address=secure&&peer==='127.0.0.1'&&forwarded?forwarded:peer
 if(!isIP(address))return [null,null,null]
 const ip=address.startsWith('::ffff:')&&isIP(address.slice(7))===4?address.slice(7):address
 try{
  const record=databases[isIP(ip)]?.get(ip)
  return [ip,record?.country_code?regions.of(record.country_code):null,record?.city||null]
 }catch{return [ip,null,null]}
}
import {startFeed,lotSize} from './ext.mjs'
import {promisify} from 'node:util'
import {scrypt,timingSafeEqual} from 'node:crypto'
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
for(const col of ['sessionStart','clock','fish','delivery']){
 if(!sql('PRAGMA table_info(events)').all().some(c=>c.name===col))db.exec('ALTER TABLE events ADD COLUMN '+col+' TEXT')
}
if(!sql('PRAGMA table_info(owners)').all().some(c=>c.name==='staticId'))db.exec('ALTER TABLE owners ADD COLUMN staticId TEXT')
db.exec('CREATE UNIQUE INDEX IF NOT EXISTS static_owner ON owners(staticId)')
db.exec('CREATE TABLE IF NOT EXISTS devices(owner INTEGER REFERENCES owners ON DELETE CASCADE, code TEXT PRIMARY KEY, hash TEXT UNIQUE NOT NULL)')
db.exec('CREATE TABLE IF NOT EXISTS deleted_fish(owner INTEGER REFERENCES owners ON DELETE CASCADE,id TEXT,PRIMARY KEY(owner,id))')
db.exec("CREATE TABLE IF NOT EXISTS registrations(id TEXT PRIMARY KEY, code TEXT UNIQUE, hash TEXT UNIQUE, number TEXT, nick TEXT, created INTEGER, state TEXT)")
const requestsForAdmin=()=>sql("SELECT r.id,r.number,r.nick,r.created,substr(r.code,1,10) AS pc,o.id AS existing,d.owner AS replacement FROM registrations r LEFT JOIN owners o ON o.staticId=r.number LEFT JOIN devices d ON d.code=r.code WHERE r.state='pending' AND r.created>? ORDER BY r.created").all(Date.now()-7*day)
const validCode=v=>typeof v==='string'&&/^[a-f0-9]{64}$/.test(v)
function canonical(id){
 if(typeof id!=='string')return ''
 if(/^f[a-f0-9]{8}-(?:[a-f0-9]{4}-){3}[a-f0-9]{12}$/i.test(id))return id.replaceAll('-','').toLowerCase()
 return id
}
if(process.argv[2]==='invite'){
 if(secure)throw Error('Use the owner dashboard')
 const key=token()
 writeFileSync(process.argv[3]||'site.txt',origin+'\n'+key+'\n',{flag:'wx',mode:0o600})
 console.log('Owner',sql('INSERT INTO owners(hash,seen) VALUES(?,0)').run(digest(key)).lastInsertRowid)
 process.exit()
}
if(process.argv[2]==='revoke'){
 sql('DELETE FROM owners WHERE id=?').run(Number(process.argv[3]))
 process.exit()
}
db.exec('CREATE TABLE IF NOT EXISTS buyer_prices(id TEXT PRIMARY KEY,cents INTEGER,at INTEGER); CREATE TABLE IF NOT EXISTS buyer_history(id TEXT,cents INTEGER,at INTEGER); CREATE INDEX IF NOT EXISTS buyer_dates ON buyer_history(id,at)')
db.exec('CREATE TABLE IF NOT EXISTS prices(name TEXT PRIMARY KEY,cents INTEGER,changed INTEGER); CREATE TABLE IF NOT EXISTS price_log(name TEXT,previous INTEGER,cents INTEGER,changed INTEGER); CREATE INDEX IF NOT EXISTS price_date ON price_log(changed)')
const buyerItems=JSON.parse(readFileSync(new URL('./buyer.json',import.meta.url),'utf8'))
if(!sql('PRAGMA table_info(buyer_prices)').all().some(c=>c.name==='screenshot'))db.exec('ALTER TABLE buyer_prices ADD COLUMN screenshot INTEGER DEFAULT 0')
const catalog=JSON.parse(readFileSync(new URL('./catalog.json',import.meta.url),'utf8'))
for(const [name,cents] of Object.entries(catalog))if(cents)sql('INSERT OR IGNORE INTO prices VALUES(?,?,0)').run(name,cents)
const day=86400000
const purge=()=>sql('DELETE FROM price_log WHERE changed<=?').run(Date.now()-day)
purge()
setInterval(purge,60000).unref()
// HUD uses baseline JPEG. A flat crop contains almost nothing but the
// header and the minimum codes for each 16×16 block.
function emptyIcon(img){
 const i=img.indexOf(Buffer.from([0xff,0xc0]))
 if(i<0||i+9>img.length)return false
 const h=img.readUInt16BE(i+5),w=img.readUInt16BE(i+7)
 return img.length<600+Math.ceil(w/16)*Math.ceil(h/16)*6
}
db.exec('CREATE TABLE IF NOT EXISTS listings(id TEXT PRIMARY KEY,price INTEGER,at INTEGER)')
db.exec(`CREATE TABLE IF NOT EXISTS listing_history(id TEXT,price INTEGER,at INTEGER,PRIMARY KEY(id,at));
 INSERT OR IGNORE INTO listing_history SELECT id,price,at FROM listings WHERE NOT EXISTS(SELECT 1 FROM listing_history h WHERE h.id=listings.id)`)
function attachListings(rows){
 const prices=new Map(sql('SELECT * FROM listings').all().map(row=>[row.id,row]))
 for(const row of rows){
  const found=prices.get(row.id)
  if(found){row.ask=found.price;row.askAt=found.at}
 }
 return rows
}
function withFishMarket(prices,includeMissing=false){
 const normalize=s=>s.toLowerCase().replaceAll('ё','е')
 const names=new Map(prices.map(p=>[normalize(p.name),p]))
 for(const {body:raw,at,ask,askAt} of sql("SELECT f.body,f.at,l.price ask,l.at askAt FROM feed_now f LEFT JOIN listings l ON l.id=f.id WHERE f.kind='items' AND f.id BETWEEN '862' AND '893' AND length(f.id)=3").all()){
  const item=JSON.parse(raw)
  let p=names.get(normalize(item.name))
  if(!p&&includeMissing&&Object.hasOwn(catalog,item.name)){
   p={name:item.name,cents:0,changed:0}
   prices.push(p)
  }
  if(p&&ask>0){p.askKg=ask;p.askAt=askAt}
  if(p&&item.soldCount>0&&item.averagePrice>0){
   p.marketKg=item.averagePrice
   p.marketAt=at
  }
 }
 return prices
}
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
db.exec('CREATE TABLE IF NOT EXISTS admins(owner INTEGER PRIMARY KEY REFERENCES owners ON DELETE CASCADE); CREATE TABLE IF NOT EXISTS icons(name TEXT PRIMARY KEY, jpeg BLOB,owner INTEGER REFERENCES owners ON DELETE CASCADE)')
db.exec('CREATE TABLE IF NOT EXISTS revoked(hash TEXT PRIMARY KEY); CREATE TABLE IF NOT EXISTS carphotos(owner INTEGER REFERENCES owners ON DELETE CASCADE,car TEXT, slot INTEGER, jpeg BLOB,PRIMARY KEY(owner,car,slot))')
const admin=id=>!!sql('SELECT owner FROM admins WHERE owner=?').get(id)
db.exec("CREATE TABLE IF NOT EXISTS browser_sessions(hash TEXT PRIMARY KEY,owner INTEGER REFERENCES owners ON DELETE CASCADE,device TEXT REFERENCES devices(hash) ON DELETE CASCADE,login TEXT,expires INTEGER)")
const tickets=new Map()
const clear=(id,device)=>{
 for(const [k,v] of tickets)if(v.id===id&&(!device||device===v.device))tickets.delete(k)
 if(device)sql('DELETE FROM browser_sessions WHERE device=?').run(device)
 else sql('DELETE FROM browser_sessions WHERE owner=?').run(id)
}
const live=id=>!!sql('SELECT id FROM owners WHERE id=? AND seen>?').get(id,Date.now()-35000)
setInterval(()=>{
 for(const [k,v] of tickets)if(v.end<Date.now()||!live(v.id))tickets.delete(k)
 sql('DELETE FROM browser_sessions WHERE expires<?').run(Date.now())
},30000).unref()
db.exec("CREATE TABLE IF NOT EXISTS hud_sync(device TEXT PRIMARY KEY REFERENCES devices(hash) ON DELETE CASCADE,version TEXT,lastSync INTEGER,offline INTEGER)")
const issuer=id=>admin(id)&&sql('SELECT staticId FROM owners WHERE id=?').get(id)?.staticId==='276490'
db.exec('CREATE TABLE IF NOT EXISTS passwords(owner INTEGER PRIMARY KEY REFERENCES owners ON DELETE CASCADE,salt TEXT,secret TEXT)')
db.exec('CREATE TABLE IF NOT EXISTS audit(id INTEGER PRIMARY KEY,at INTEGER,action TEXT,number TEXT,status INTEGER,agent TEXT,hadCookie INTEGER);CREATE INDEX IF NOT EXISTS audit_time ON audit(at)')
for(const field of ['visitor','cookies','nick','via','device','ip','country','city']){
 if(!sql('PRAGMA table_info(audit)').all().some(c=>c.name===field))db.exec('ALTER TABLE audit ADD COLUMN '+field+' TEXT')
}
db.exec('CREATE INDEX IF NOT EXISTS audit_ip ON audit(ip,at)')
db.function('audit_lower',value=>value.toLowerCase())
const actions={'/visit':'Визитка','/password':'Вход по паролю','/login':'Вход через HUD','/logout':'Выход','/password/change':'Смена пароля','/password/set':'Создание пароля','/password/reset':'Восстановление','/decide':'Решение по заявке','/revoke':'Отзыв доступа'}
function logAccess(req,code){
 if(req.method!=='POST'||!Object.hasOwn(actions,req.url)||req.headers.origin!==origin)return
 const visit=req.url==='/visit'
 const account=req.auditId?sql('SELECT staticId,nick FROM owners WHERE id=?').get(req.auditId):null
 const verified=code===200&&(account||req.authenticatedPassword)
 const number=account?.staticId||req.auditNumber||null
 const nick=verified?(account?.nick||sql('SELECT nick FROM owners WHERE staticId=?').get(number)?.nick):null
 const ua=req.headers['user-agent']||''
 const agent=(ua.match(/(?:Edg|Firefox|OPR|CriOS|FxiOS)\/[0-9]+/)||ua.match(/(?:Chrome|Safari)\/[0-9]+/)||['Другой'])[0]+' · '+(ua.match(/Android|iPhone|iPad|Windows|Macintosh|Linux/)||['—'])[0]
 const device=/bot|crawler|spider/i.test(ua)?'Робот':/iPad|Tablet/i.test(ua)?'Планшет':/Mobile|Android|iPhone/i.test(ua)?'Телефон':'Компьютер'
 const raw=req.headers.cookie||''
 const visitor=raw.match(/(?:^|;\s*)hud_visit=([a-f0-9]{32})(?:;|$)/)?.[1]
 const cookies=[...new Set(raw.split(';').map(pair=>pair.trim().split('=')[0]).filter(Boolean).map(k=>['hud','hud_visit'].includes(k)?k+'=----':'прочие=----'))].join('; ')
 const action=visit&&account?'Открытие кабинета':actions[req.url]
 const via=req.url==='/login'?'HUD':req.url==='/password'?'Пароль':req.via||null
 sql('INSERT INTO audit(at,action,number,status,agent,hadCookie,visitor,cookies,nick,via,device,ip,country,city) VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,?)').run(Date.now(),action,number,code,agent,+!!req.hadCookie,visitor?digest(visitor).slice(0,12):null,cookies,nick||null,via,device,...locationFor(req))
}
setInterval(()=>sql('DELETE FROM audit WHERE at<?').run(Date.now()-90*day),3600000).unref()
const setup=new Map(), attempts=new Map()
setInterval(()=>{
 for(const map of [setup,attempts])for(const [k,v] of map)if(v.until<Date.now())map.delete(k)
},60000).unref()
let hashing=0
async function password(req,res,send,sessionHash,flags){
 if(req.method!=='POST'||req.headers.origin!==origin)return send(403)
 let size=0;const chunks=[]
 for await(const chunk of req){if((size+=chunk.length)>2048)return send(413);chunks.push(chunk)}
 const {number,password,current}=JSON.parse(Buffer.concat(chunks).toString())
 if(typeof number!=='string'||!/^\d{1,12}$/.test(number)||typeof password!=='string'||password.length<8||password.length>128)return send(400)
 req.auditId=null;req.auditNumber=number;req.authenticatedPassword=true
 const creating=req.url==='/password/set',changing=req.url==='/password/change',writing=req.url!=='/password'
 const lookup=()=>sql('SELECT o.id,d.hash,p.salt,p.secret FROM owners o JOIN devices d ON d.owner=o.id LEFT JOIN passwords p ON p.owner=o.id WHERE o.staticId=? AND o.seen>0 ORDER BY d.rowid LIMIT 1').get(number)
 const user=lookup()
 const session=()=>sessionHash&&user&&sql('SELECT login FROM browser_sessions WHERE hash=? AND owner=? AND expires>?').get(sessionHash,user.id,Date.now())
 const allowed=()=>{
  const active=session()
  if(!active)return false
  if(creating)return active.login!=='password'&&!user.secret
  return !!user.secret&&(changing||(active.login!=='password'&&setup.get(sessionHash)?.until>Date.now()))
 }
 if(writing&&!allowed())return send(403)
 if(changing&&(typeof current!=='string'||current.length>128))return send(400)
 if(hashing>=2)return send(429)
 const key=digest(number+(writing?req.url:'')),now=Date.now()
 if(attempts.size>5000)return send(429)
 const limit=attempts.get(key)
 if(limit?.until>now&&limit.count>=6)return send(429)
 attempts.set(key,limit?.until>now?{...limit,count:limit.count+1}:{until:now+300000,count:1})
 const salt=writing?token():user?.salt||token()
 const derive=(value,s)=>promisify(scrypt)(value,s,64,{N:131072,r:8,p:1,maxmem:160*1024*1024})
 hashing++
 let result
 try{
  if(changing&&!timingSafeEqual(await derive(current,user.salt),Buffer.from(user.secret,'hex')))return send(401)
  result=await derive(password,salt)
 }finally{hashing--}
 const latest=lookup()
 if(!user||latest?.id!==user.id||latest.secret!==user.secret)return send(401)
 if(writing){
  if(!allowed())return send(403)
  db.exec('BEGIN')
  try{
   sql('INSERT INTO passwords VALUES(?,?,?) ON CONFLICT(owner) DO UPDATE SET salt=excluded.salt,secret=excluded.secret').run(user.id,salt,result.toString('hex'))
   if(!creating)sql('DELETE FROM browser_sessions WHERE owner=? AND hash<>?').run(user.id,sessionHash)
   db.exec('COMMIT')
  }catch(e){db.exec('ROLLBACK');throw e}
  if(!creating)for(const [k,v] of tickets)if(v.id===user.id)tickets.delete(k)
  setup.delete(sessionHash)
 }else{
  if(!user.secret||!timingSafeEqual(result,Buffer.from(user.secret,'hex'))||lookup()?.hash!==user.hash)return send(401)
  const sid=token()
  if(sessionHash)sql('DELETE FROM browser_sessions WHERE hash=?').run(sessionHash)
  sql('INSERT INTO browser_sessions VALUES(?,?,?,?,?)').run(digest(sid),user.id,user.hash,'password',Date.now()+7*day)
  res.setHeader('Set-Cookie','hud='+sid+flags)
 }
 attempts.delete(key)
 return send(200,{})
}
const external=startFeed(db)
const html=readFileSync(new URL('./index.html',import.meta.url))
const script=readFileSync(new URL('./app.js',import.meta.url))
const clean=s=>typeof s==='string' && s.length<=150
const server=createServer(async(req,res)=>{
 const send=(code,data='',type='application/json')=>{
  try{logAccess(req,code)}catch{console.error("Audit write failed")}
  res.writeHead(code,{'Content-Type':type,'Cache-Control':'no-store','X-Content-Type-Options':'nosniff','Referrer-Policy':'no-referrer','Content-Security-Policy':"default-src 'self'; img-src 'self' https://*.majestic-files.net; style-src 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'"})
  res.end(typeof data==='object'&&!Buffer.isBuffer(data)?JSON.stringify(data):data)
 }
 try{
 const path=req.url
 const cookie=(req.headers.cookie||'').match(/(?:^|; *)hud=([a-f0-9]{64})(?:;|$)/)?.[1]
 const sessionHash=cookie&&digest(cookie)
 const browser=cookie&&sql('SELECT owner AS id,expires AS end,login FROM browser_sessions WHERE hash=? AND expires>?').get(sessionHash,Date.now())
 req.via=browser?(browser.login==='password'?'Пароль':'HUD'):null
 req.hadCookie=!!cookie;req.auditId=path==='/login'?null:browser?.id
 const flags='; HttpOnly; SameSite=Strict; Path=/'+(secure?'; Secure':'')
 if(path==='/visit'&&req.method==='POST')return send(req.headers.origin===origin?200:403,{})
 if(path==='/password'||['/password/set','/password/change','/password/reset'].includes(path))return await password(req,res,send,sessionHash,flags)
 if(path==='/logout'&&req.method==='POST'){
  if(req.headers.origin!==origin)return send(403)
  if(cookie)sql('DELETE FROM browser_sessions WHERE hash=?').run(sessionHash)
  res.setHeader('Set-Cookie','hud=; Max-Age=0'+flags)
  return send(200,{})
 }
 if(browser&&path==='/data'&&browser.end<Date.now()+6*day)
  sql('UPDATE browser_sessions SET expires=? WHERE hash=?').run(Date.now()+7*day,sessionHash)
 if(req.method==='POST'&&path==='/revoke'){
  if(req.headers.origin!==origin||!browser||browser.end<Date.now()||!admin(browser.id))return send(403)
  const target=Number(req.headers['x-remove-owner'])
  if(!Number.isSafeInteger(target)||target<1||admin(target))return send(400)
  sql('INSERT OR IGNORE INTO revoked SELECT hash FROM devices WHERE owner=?').run(target)
  sql('INSERT OR IGNORE INTO revoked SELECT hash FROM owners WHERE id=?').run(target)
  clear(target)
  sql('DELETE FROM owners WHERE id=?').run(target)
  return send(200,{})
 }
 if(req.method==='POST'&&path==='/decide'){
  if(req.headers.origin!==origin||!browser||browser.end<Date.now()||!issuer(browser.id))return send(403)
  const id=req.headers['x-request-id'],action=req.headers['x-decision']
  if(!validCode(id))return send(400)
  const r=sql("SELECT * FROM registrations WHERE id=? AND state='pending' AND created>?").get(id,Date.now()-7*day)
  if(!r)return send(404)
  if(action==='deny'){
   sql("UPDATE registrations SET state='denied' WHERE id=?").run(id)
   return send(200,{})
  }
  const current=sql('SELECT id FROM owners WHERE staticId=?').get(r.number)
  const existing=sql('SELECT owner FROM devices WHERE code=?').get(r.code)
  if(action!==(existing?'replace':current?'extra':'new')||existing&&existing.owner!==current?.id)return send(409)
  db.exec('BEGIN IMMEDIATE')
  try{
   const owner=current?.id??sql('INSERT INTO owners(hash,seen,staticId,nick) VALUES(?,0,?,?)').run(r.hash,r.number,r.nick).lastInsertRowid
   if(existing){
    sql('INSERT OR IGNORE INTO revoked SELECT hash FROM devices WHERE code=?').run(r.code)
    sql('DELETE FROM devices WHERE code=?').run(r.code)
    clear(owner)
   }
   sql('INSERT INTO devices VALUES(?,?,?)').run(owner,r.code,r.hash)
   sql('DELETE FROM registrations WHERE id=?').run(id)
   db.exec('COMMIT')
  }catch{db.exec('ROLLBACK');return send(409)}
  return send(200,{})
 }
 const carPhoto=path.match(/^\/car\/(\d+)\/([0-9a-f]{16})\/([12])$/)
 if(carPhoto){
  if(!browser||browser.end<Date.now())return send(401)
  const [,id,car,slot]=carPhoto
  const args=[+id,car,+slot]
  if(req.method==='GET'){
   const pic=sql('SELECT jpeg FROM carphotos WHERE owner=? AND car=? AND slot=?').get(...args)
   return pic?send(200,Buffer.from(pic.jpeg),'image/jpeg'):send(404)
  }
  if(req.headers.origin!==origin||browser.id!==+id)return send(403)
  if(req.method==='DELETE'){
   sql('DELETE FROM carphotos WHERE owner=? AND car=? AND slot=?').run(...args)
   return send(200,{})
  }
  if(req.method!=='POST'||!sql("SELECT 1 FROM events WHERE owner=? AND job='drive' AND substr(id,-16)=?").get(+id,car))return send(400)
  const parts=[];let size=0
  for await(const part of req){size+=part.length;if(size>1500000)return send(413);parts.push(part)}
  const jpg=Buffer.concat(parts)
  if(jpg[0]!==255||jpg[1]!==216)return send(400)
  sql('INSERT OR REPLACE INTO carphotos VALUES(?,?,?,?)').run(...args,jpg)
  return send(200,{})
 }
 if(req.method==='GET'){

  if(path==='/favicon.svg')return send(200,readFileSync(new URL('./favicon.svg',import.meta.url)),'image/svg+xml')
  if(path==='/'){
   if(!/(?:^|; *)hud_visit=[a-f0-9]{32}(?:;|$)/.test(req.headers.cookie||''))res.setHeader('Set-Cookie','hud_visit='+token().slice(0,32)+flags)
   return send(200,html,'text/html; charset=utf-8')
  }
  if(path==='/app.js')return send(200,script,'text/javascript')
  const session=browser
  if(!session||session.end<Date.now())return send(401)
  if(path.startsWith('/icon/')){
   const icon=sql('SELECT jpeg FROM icons WHERE name=?').get(decodeURIComponent(path.slice(6)))
   return icon?send(200,Buffer.from(icon.jpeg),'image/jpeg'):send(404)
  }
  if(path==='/audit'||path.startsWith('/audit?')){
   if(!issuer(session.id))return send(403)
   const params=new URL(path,origin).searchParams
   if(params.has('ip')){
    const ip=params.get('ip')
    if(!isIP(ip))return send(400)
    const rows=sql("SELECT number,nick,at,action FROM audit WHERE ip=? AND at>=? AND status=200 AND number IS NOT NULL AND action IN ('Вход через HUD','Вход по паролю') ORDER BY at DESC,id DESC").all(ip,Date.now()-90*day)
    return send(200,{rows})
   }
   const before=Number(params.get('before'))||Number.MAX_SAFE_INTEGER
   const days=[1,7,30,90].includes(+params.get('days'))?+params.get('days'):90
   const since=Date.now()-day*days
   const filter=params.get('type')||''
   const term=(params.get('q')||'').trim().slice(0,80).toLowerCase()
   const where=({home:"action='Визитка'",account:"action='Открытие кабинета'",hud:"action='Вход через HUD' AND status=200",pass:"action='Вход по паролю' AND status=200",error:"status>=400"})[filter]
   const query='SELECT * FROM audit WHERE at>=? AND id<?'+(typeof where==='string'?' AND '+where:'')+" AND instr(audit_lower(coalesce(number,'')||' '||coalesce(nick,'')||' '||coalesce(visitor,'')||' '||coalesce(ip,'')||' '||coalesce(country,'')||' '||coalesce(city,'')||' '||agent||' '||action||' '||status),?)>0 ORDER BY id DESC LIMIT 101"
   return send(200,{totals:sql('SELECT action,status,count(*) n FROM audit WHERE at>=? GROUP BY action,status').all(since),
    size:sql('PRAGMA page_count').get().page_count*sql('PRAGMA page_size').get().page_size,
    sessions:sql('SELECT count(*) n FROM browser_sessions WHERE expires>?').get(Date.now()).n,
    owners:sql('SELECT count(*) n FROM owners').get().n,
    shots:sql('SELECT count(*) n FROM events WHERE photo IS NOT NULL').get().n,
    logs:sql(query).all(since,before,term)})
  }
  if(path==='/external/buyer'){
   const prices=new Map(sql('SELECT * FROM buyer_prices').all().map(row=>[row.id,row]))
   return send(200,Object.entries(buyerItems).map(([id,name])=>({id,name,...prices.get(id),
    history:sql('SELECT cents,at FROM buyer_history WHERE id=? AND (at>=? OR at=(SELECT max(at) FROM buyer_history WHERE id=? AND at<?)) ORDER BY at DESC,rowid DESC').all(id,Date.now()-86400000,id,Date.now()-86400000)})))
  }
  if(path.startsWith('/external/scans?')){
   const id=new URL(path,origin).searchParams.get('id')
   return send(200,{rows:sql('SELECT price,at FROM listing_history WHERE id=? ORDER BY at DESC LIMIT 500').all(id)})
  }
  if(path==='/external/items'){
   const url=new URL(path,origin),result=external(url)
   if(!url.searchParams.has('id'))attachListings(result.rows)
   return send(200,result)
  }
  if(path.startsWith('/external/'))return send(200,external(new URL(path,origin)))
  if(path==='/data')return send(200,{
   account:sql('SELECT staticId,EXISTS(SELECT 1 FROM passwords WHERE owner=owners.id) AS hasPassword FROM owners WHERE id=?').get(session.id),
   canReset:setup.get(sessionHash)?.until>Date.now(),
   clients:issuer(session.id)?sql("SELECT d.owner,substr(d.code,1,10) AS pc,s.version,s.lastSync,s.offline FROM devices d LEFT JOIN hud_sync s ON s.device=d.hash ORDER BY s.lastSync DESC").all():undefined,
   canIssue:issuer(session.id),requests:issuer(session.id)?requestsForAdmin():[],photos:sql('SELECT owner,car,slot FROM carphotos').all(),canRemove:admin(session.id),viewer:session.id,icons:sql('SELECT name FROM icons').all().map(r=>r.name),
   owners:sql('SELECT id,nick,job,seen,staticId FROM owners WHERE seen>0 OR EXISTS(SELECT 1 FROM events WHERE owner=owners.id)').all(),
   rows:sql('SELECT owner,id,day,job,label,pay,quantity,seconds,sessionStart,clock,fish,delivery,photo IS NOT NULL AS shot FROM events ORDER BY day DESC,sessionStart DESC,clock DESC').all().map(r=>({...r,fish:JSON.parse(r.fish),delivery:JSON.parse(r.delivery)})),
   prices:withFishMarket(sql('SELECT * FROM prices ORDER BY name').all()),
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
 const auth=digest((req.headers.authorization||'').replace(/^Bearer /,''))
 const device=req.headers['x-hud-device']
 if(path==='/register'){
  if(!validCode(device)||!/^Bearer [a-f0-9]{64}$/.test(req.headers.authorization||''))return send(400)
  const parts=[];let size=0
  for await(const part of req){size+=part.length;if(size>1024)return send(413);parts.push(part)}
  const {number,nick}=JSON.parse(Buffer.concat(parts).toString())
  if(typeof number!=='string'||!/^[1-9][0-9]{0,9}$/.test(number)||typeof nick!=='string'||!/^[\p{L}0-9_ .'-]{2,40}$/u.test(nick))return send(400)
  const code=digest(device)
  if(sql('SELECT 1 FROM devices WHERE code=? AND hash=?').get(code,auth))return send(200,{state:'approved'})
  if(sql('SELECT 1 FROM revoked WHERE hash=?').get(auth))return send(403)
  const prior=sql('SELECT * FROM registrations WHERE code=?').get(code)
  if(prior?.hash===auth)return send(200,{state:prior.created<Date.now()-7*day?'expired':prior.state})
  if(sql('SELECT 1 FROM devices d JOIN owners o ON d.owner=o.id WHERE d.code=? AND o.staticId<>?').get(code,number))return send(409)
  sql('DELETE FROM registrations WHERE created<?').run(Date.now()-8*day)
  if(!prior&&sql('SELECT COUNT(*) AS n FROM registrations').get().n>=500)return send(429)
  sql("INSERT INTO registrations VALUES(?,?,?,?,?,?,'pending') ON CONFLICT(code) DO UPDATE SET id=excluded.id,hash=excluded.hash,number=excluded.number,nick=excluded.nick,created=excluded.created,state='pending'").run(token(),code,auth,number,nick,Date.now())
  return send(200,{state:'pending'})
 }
 if(!secure&&validCode(device)){
  sql('INSERT OR IGNORE INTO devices SELECT id,?,hash FROM owners WHERE hash=? AND NOT EXISTS(SELECT 1 FROM devices WHERE owner=owners.id)').run(digest(device),auth)
 }
 const owner=sql('SELECT owner FROM devices WHERE hash=? AND code=?').get(auth,validCode(device)?digest(device):'')?.owner
 if(!owner&&path!=='/login'){
  const hash=digest((req.headers.authorization||'').replace(/^Bearer /,''))
  if(sql('SELECT 1 FROM revoked WHERE hash=?').get(hash))return send(410,{error:'owner_revoked'})
  if(sql('SELECT 1 FROM devices WHERE hash=?').get(auth))return send(403,{error:'device'})
  return send(401)
 }
 const chunks=[];let n=0
 for await(const c of req){n+=c.length;if(n>(owner?8000000:256))return send(413);chunks.push(c)}
 const body=JSON.parse(Buffer.concat(chunks).toString())
 if(owner&&!sql('SELECT 1 FROM devices WHERE hash=? AND owner=?').get(auth,owner))return send(401)
 if(path==='/listing-items'){
  // Resolve duplicate names only if a single ID has market activity.
  const groups=new Map()
  for(const {id,body} of sql("SELECT id,body FROM feed_now WHERE kind='items'").all()){
   const item=JSON.parse(body),name=item.name.toLowerCase().replaceAll('ё','е').trim()
   if(!groups.has(name))groups.set(name,[])
   groups.get(name).push({id,active:item.totalCount>0||item.soldCount>0})
  }
  const catalog=Object.create(null)
  for(const [name,items] of groups){
   const choices=items.length>1?items.filter(x=>x.active):items
   if(choices.length===1)catalog[name]=choices[0].id
  }
  return send(200,catalog)
 }
 if(path==='/listings'){
  const rows=body?.rows
  if(!Array.isArray(rows)||!rows.length||rows.length>24||new Set(rows.map(r=>r?.id)).size!==rows.length)return send(400)
  const known=sql("SELECT 1 FROM feed_now WHERE kind='items' AND id=?")
  if(rows.some(r=>typeof r?.id!=='string'||!Number.isSafeInteger(r.price)||r.price<1||r.price>999999999||!known.get(r.id)))return send(400)
  const at=Date.now(),save=sql('INSERT OR REPLACE INTO listings VALUES(?,?,?)')
  db.exec('BEGIN')
  try{
   const history=sql('INSERT OR REPLACE INTO listing_history VALUES(?,?,?)')
   const prior=sql('SELECT price FROM listings WHERE id=?')
   for(const r of rows){
    if(prior.get(r.id)?.price!==r.price)history.run(r.id,r.price,at)
    save.run(r.id,r.price,at)
   }
   db.exec('COMMIT')
  }catch(error){db.exec('ROLLBACK');throw error}
  return send(200,{received:rows.length})
 }
 if(path==='/trade-quotes'){
  const quotes=sql(`SELECT f.id,f.kind,f.at,json_extract(f.body,'$.name') AS name,
   json_extract(f.body,'$.averagePrice') AS avg,json_extract(f.body,'$.minPrice') AS low,
   json_extract(f.body,'$.maxPrice') AS high,coalesce(json_extract(f.body,'$.soldCount'),0) AS sold,
   (SELECT json_extract(h.body,'$.averagePrice') FROM feed_history h
    WHERE h.kind=f.kind AND h.id=f.id AND h.at<=? ORDER BY h.at DESC LIMIT 1) AS prior
   FROM feed_now f WHERE f.kind IN ('items','clothes','vehicles')`).all(Date.now()-7*86400000)
  if(body.includeBuyer===true){
   const items=new Map(quotes.filter(q=>q.kind==='items').map(q=>[q.id,q]))
   const prices=new Map(sql('SELECT * FROM buyer_prices').all().map(row=>[row.id,row]))
   for(const [id,name] of Object.entries(buyerItems)){
    const q=items.get(id)??{id,name,kind:'items',sold:0,at:0}
    if(!items.has(id))quotes.push(q)
    q.buyerItem=true
    const price=prices.get(id)
    if(price){q.buyerCents=price.cents;q.buyerAt=price.at}
   }
  }
  if(body.includeWiki){
   const key=q=>q.id.split('-')[3]+q.name.toLowerCase().replaceAll('ё','е')
   const priced=new Set(quotes.filter(q=>q.kind==='clothes').map(key))
   for(const row of external(null))if(!priced.has(key(row))){
    priced.add(key(row))
    quotes.push({...row,kind:'wiki'})
   }
  }
  attachListings(quotes.filter(q=>q.kind==='items'))
  for(const q of quotes)if(q.kind==='items')q.lotSize=lotSize(q.id)
  return send(200,quotes)
 }
 if(path==='/check-static'){
  const bound=sql('SELECT staticId FROM owners WHERE id=?').get(owner).staticId
  return send((bound&&bound!==body.staticId)||sql('SELECT 1 FROM owners WHERE staticId=? AND id<>?').get(body.staticId,owner)?409:200,{})
 }
 if(path==='/icon'){
  const img=Buffer.from(body.bytes,'base64')
  if(img.length>150000||img[0]!==255||img[1]!==216||!sql('SELECT name FROM prices WHERE name=?').get(body.name))return send(400)
  if(emptyIcon(img)||sql('SELECT 1 FROM icons WHERE jpeg=? AND name<>?').get(img,body.name))return send(400)
  const existing=sql('SELECT jpeg FROM icons WHERE name=?').get(body.name)
  if(!existing||emptyIcon(Buffer.from(existing.jpeg)))sql('INSERT OR REPLACE INTO icons VALUES(?,?,?)').run(body.name,img,owner)
  return send(200,{})
 }
 if(path==='/buyer'){
  const rows=body?.rows
  if(!Array.isArray(rows)||!rows.length||rows.length>41||rows.some(r=>typeof r?.id!=='string'||!Object.hasOwn(buyerItems,r.id)||!Number.isSafeInteger(r.cents)||r.cents<100||r.cents>9999999)||new Set(rows.map(r=>r.id)).size!==rows.length)return send(400)
  const at=Date.now()
  db.exec('BEGIN')
  try{
   for(const {id,cents} of rows){
    const previous=sql('SELECT cents FROM buyer_prices WHERE id=?').get(id)
    if(previous?.cents!==cents)sql('INSERT INTO buyer_history VALUES(?,?,?)').run(id,cents,at)
    sql('INSERT OR REPLACE INTO buyer_prices(id,cents,at) VALUES(?,?,?)').run(id,cents,at)
   }
   db.exec('COMMIT')
  }catch(error){db.exec('ROLLBACK');throw error}
  return send(200,{received:rows.length})
 }
 if(path==='/prices'){
  const result=exchange(owner,body.changes)
  if(result&&body.fishMarket===true)withFishMarket(result.prices,body.includeMissing===true)
  return result?send(200,result):send(400)
 }
 if(path==='/login'){
  const t=tickets.get(body.ticket)
  tickets.delete(body.ticket)
  if(!t||t.end<Date.now()||!live(t.id))return send(401)
  const sid=token()
  if(cookie)sql('DELETE FROM browser_sessions WHERE hash=?').run(sessionHash)
  sql('INSERT INTO browser_sessions VALUES(?,?,?,?,?)').run(digest(sid),t.id,t.device,t.login,Date.now()+7*day)
  req.auditId=t.id
  setup.set(digest(sid),{until:Date.now()+600000})
    res.setHeader('Set-Cookie','hud='+sid+flags)
  return send(200,{})
 }
 if(path==='/offline'){
  if(body.logout===true)clear(owner,auth)
  sql('UPDATE hud_sync SET offline=1 WHERE device=?').run(auth)
  sql('UPDATE owners SET seen=coalesce((SELECT max(lastSync) FROM hud_sync JOIN devices ON hash=device WHERE owner=? AND offline=0),0) WHERE id=?').run(owner,owner)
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
 if(number!==null&&(typeof number!=='string'||!/^[1-9][0-9]{0,9}$/.test(number)))return send(400)
 const bound=sql('SELECT staticId FROM owners WHERE id=?').get(owner).staticId
 if(number&&((bound&&number!==bound)||sql('SELECT id FROM owners WHERE staticId=? AND id<>?').get(number,owner)))return send(409,{error:'static_conflict'})
 const original=new Map()
 const login=validCode(body.login)?body.login:''
 if(login){
  sql('DELETE FROM browser_sessions WHERE device=? AND login<>? AND login<>\'password\'').run(auth,login)
  for(const [k,v] of tickets)if(v.device===auth&&v.login!==login)tickets.delete(k)
 }
 const put=sql('INSERT INTO events(owner,id,day,job,label,pay,quantity,seconds,sessionStart,clock,fish,delivery) VALUES(?,?,?,?,?,?,?,?,?,?,?,?) ON CONFLICT(owner,id) DO UPDATE SET delivery=coalesce(excluded.delivery,events.delivery),fish=coalesce(excluded.fish,events.fish),pay=CASE WHEN excluded.fish IS NULL AND events.fish IS NOT NULL THEN events.pay ELSE excluded.pay END,label=excluded.label,quantity=excluded.quantity,seconds=excluded.seconds,sessionStart=coalesce(excluded.sessionStart,events.sessionStart),clock=coalesce(excluded.clock,events.clock)')
 db.exec('BEGIN')
 try{
  const version=typeof body.version==='string'&&/^\d{1,4}\.\d{1,4}\.\d{1,4}$/.test(body.version)?body.version:null
  sql('INSERT OR REPLACE INTO hud_sync VALUES(?,?,?,0)').run(auth,version,Date.now())
  sql('UPDATE owners SET nick=?,job=?,seen=?,staticId=coalesce(staticId,?) WHERE id=?').run(body.who,body.job,Date.now(),number,owner)
  if(!Array.isArray(body.deleted??[]))throw Error()
  for(const id of body.deleted??[]){
   if(typeof id!=='string'||!/^f[a-f0-9]{32}$/.test(id))throw Error()
   sql('INSERT OR IGNORE INTO deleted_fish VALUES(?,?)').run(owner,id)
   sql("DELETE FROM events WHERE owner=? AND id=? AND job='fish'").run(owner,id)
  }
  const removed=new Set(sql('SELECT id FROM deleted_fish WHERE owner=?').all(owner).map(r=>r.id))
  for(const e of body.data){
   const id=canonical(e.id)
   if(body.shots && e.job!=='drive' && e.hasPhoto!==false)original.set(id,e.id)
   if(!/^[ftd][a-f0-9]{1,40}$/.test(id)||!/^\d{4}-\d\d-\d\d$/.test(e.day)||!['truck','fish','drive'].includes(e.job)||!clean(e.label)||![e.pay,e.quantity,e.seconds].every(Number.isFinite))throw Error()
   if(e.sessionStart!=null||e.clock!=null){
    if(!clean(e.sessionStart)||!clean(e.clock)||!/^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d$/.test(e.sessionStart)||!/^\d\d:\d\d:\d\d$/.test(e.clock))throw Error()
   }
   if(removed.has(id))continue
   let pay=Math.round(e.pay*100),fish=null
   if(e.job==='fish'&&e.fish!=null){
    const {released,paid,estimate,rate,approx}=e.fish
    if(typeof released!=='boolean'||typeof approx!=='boolean'||![paid,estimate,rate].every(n=>n===null||Number.isSafeInteger(n)&&n>=0))throw Error()
    pay=released?0:paid??estimate??0
    fish=JSON.stringify({released,paid,estimate,rate,approx})
   }
   let delivery=null
   if(e.job==='truck'&&e.delivery!=null){
    const d=e.delivery,detail={}
    for(const k of ['cargo','destination','rating'])detail[k]=clean(d[k])?d[k].trim():null
    for(const k of ['fuel','basePay','bonus','skill','xp','timeBonus'])detail[k]=Number.isSafeInteger(d[k])&&d[k]>=0&&d[k]<=100000000?d[k]:null
    delivery=JSON.stringify(detail)
   }
   put.run(owner,id,e.day,e.job,e.label,pay,e.quantity,e.seconds,e.sessionStart??null,e.clock??null,fish,delivery)
  }
  if(!body.shots)sql('UPDATE events SET photo=NULL WHERE owner=? AND photo IS NOT NULL').run(owner)
  db.exec('COMMIT')
 }catch{db.exec('ROLLBACK');return send(400)}
 const ticket=body.open?token():''
 if(ticket)tickets.set(ticket,{id:owner,device:auth,login,end:Date.now()+30000})
 const pending=body.shots?sql("SELECT id FROM events WHERE owner=? AND job!='drive' AND photo IS NULL ORDER BY day DESC,rowid DESC").all(owner)
  .map(r=>original.get(r.id)).filter(Boolean).slice(0,8):[]
 return send(200,{ticket,need:pending[0]||'',pending,staticId:bound||number||''})
 }catch{return send(400)}
})
server.listen(port,'127.0.0.1',()=>console.log(origin))
