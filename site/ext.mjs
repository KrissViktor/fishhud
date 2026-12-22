import {startWiki} from './wiki.mjs'
const seed=JSON.parse(readFileSync(new URL('./wiki.json',import.meta.url)))
const vehicles=JSON.parse(readFileSync(new URL('./vehicles.json',import.meta.url)))
import {readFileSync,existsSync} from 'node:fs'
const groups=['items','mansions','vehicles','multipurpose','captures','rating-organizations','houses','apartments','clothes','warehouses','offices']
const keyFile='/data/majestic.key'

const ammoSizes=new Map([[39,200],[172,200],[282,50],[37,50],[38,50],[253,50],[254,250],[171,30]])
export function lotSize(id){
 const n=Number(id)
 if(n>=862&&n<=893||n>=1233&&n<=1245||n===1273||n===859||n>=599&&n<=604)return 1000
 return ammoSizes.get(n)??1
}
export function startFeed(db){
 db.exec(`
 CREATE TABLE IF NOT EXISTS feed_status(kind TEXT PRIMARY KEY,checked INTEGER,success INTEGER,error TEXT);
 CREATE TABLE IF NOT EXISTS feed_history(kind TEXT,id TEXT,at INTEGER,body TEXT,PRIMARY KEY(kind,id,at));
 CREATE TABLE IF NOT EXISTS feed_now(kind TEXT,id TEXT,at INTEGER,body TEXT,PRIMARY KEY(kind,id));
 `)
 const sql=q=>db.prepare(q)
 const lookup=existsSync(keyFile)?startWiki(db,seed):id=>Object.hasOwn(seed,id)?seed[id]:null
 if(existsSync(keyFile)){
  const key=readFileSync(keyFile,'utf8').trim()
  async function poll(){
   const last=sql('SELECT * FROM feed_status ORDER BY checked DESC LIMIT 1').get()
   const wait=(last?.checked||0)+15000-Date.now()
   if(wait>0)return setTimeout(poll,Math.min(wait,15000))
   const kind=groups[(groups.indexOf(last?.kind)+1)%groups.length]
   sql('INSERT INTO feed_status(kind,checked) VALUES(?,?) ON CONFLICT(kind) DO UPDATE SET checked=excluded.checked').run(kind,Date.now())
   const path=['mansions','multipurpose','captures','rating-organizations'].includes(kind)?kind:'marketplace/'+kind
   let delay=15000
   try{
    const response=await fetch('https://api.majestic-files.net/v1/ext/'+path+'/RU9',{headers:{'X-API-KEY':key,'X-LANGUAGE':'ru'},redirect:'error',signal:AbortSignal.timeout(20000)})
    if(response.status===429)delay=90000
    if(!response.ok)throw Error('HTTP '+response.status)
    const {result}=await response.json()
    if(result?.serverId!=='RU9')throw Error('empty')
    save(db,kind,result)
   }catch(e){
    sql('UPDATE feed_status SET error=? WHERE kind=?').run(/^HTTP \d+$/.test(e.message)?e.message:'Нет свежих данных',kind)
   }
   setTimeout(poll,delay)
  }
  setTimeout(poll,1000)
 }
 return url=>{
  if(url===null)return lookup.names?.()||[]
  const kind=url.pathname.slice(10),id=url.searchParams.get('id')
  if(!groups.includes(kind))return {}
  const status=sql('SELECT * FROM feed_status WHERE kind=?').get(kind)
  const rows=id?sql('SELECT * FROM feed_history WHERE kind=? AND id=? ORDER BY at DESC LIMIT 500').all(kind,id):sql('SELECT * FROM feed_now WHERE kind=?').all(kind)
  return {status,rows:rows.map(r=>{const row=JSON.parse(r.body)
   if(kind==='items')row.lotSize=lotSize(r.id)
   if(kind==='vehicles'&&Object.hasOwn(vehicles,r.id)){row.real=row.name;row.name=vehicles[r.id]}
   const entry=kind==='clothes'&&lookup(r.id)
   if(entry){
    const [image,state,type,drawable]=entry
    row.wiki={image,state,type,drawable}
   }
   return {...row,id:r.id,at:r.at}
  })}
 }
}

export function save(db,kind,result,now=Date.now()){
 const list=Object.values(result).find(Array.isArray)
 if(!list?.length)throw Error('empty')
 const old=new Map(db.prepare('SELECT id,body FROM feed_now WHERE kind=?').all(kind).map(r=>[r.id,r.body]))
 const insert=db.prepare('INSERT INTO feed_history VALUES(?,?,?,?)')
 const current=db.prepare('INSERT INTO feed_now VALUES(?,?,?,?)')
 db.exec('BEGIN')
 try{
  db.prepare('DELETE FROM feed_now WHERE kind=?').run(kind)
  for(const row of list){
   const {id,name}=identity(kind,row)
   if(id==null||!name)throw Error('unknown')
   const body=JSON.stringify({...row,name})
   if(old.get(String(id))!==body)insert.run(kind,String(id),now,body)
   current.run(kind,String(id),now,body)
  }
  db.prepare('UPDATE feed_status SET success=?,error=NULL WHERE kind=?').run(now,kind)
  db.exec('COMMIT')
 }catch(e){db.exec('ROLLBACK');throw e}
}

function identity(kind,r){
 if(kind==='rating-organizations')return {id:r.familyId,name:r.name}
 if(r.zoneId!=null&&['mansions','multipurpose','captures'].includes(kind))return {id:r.zoneId,name:r.mansionName||((kind==='captures'?'Зона':'ПСН')+' №'+r.zoneId)}
 if(kind==='vehicles')return {id:r.model,name:r.modelName||r.model}
 if(kind==='items')return {id:r.itemId,name:r.itemName||'Предмет №'+r.itemId}
 if(kind==='clothes')return {id:[r.component,r.drawable,r.texture,r.gender,r.isProp].join('-'),name:r.itemName||'Одежда №'+r.drawable}
 return {id:r.houseId??r.apartmentId??r.warehouseId??r.officeId,name:r.itemName}
}
