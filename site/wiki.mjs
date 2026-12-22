import {workerData, parentPort, Worker} from 'node:worker_threads'
import {readFileSync,existsSync,writeFileSync,renameSync} from 'node:fs'
import {setTimeout as delay} from 'node:timers/promises'

const file='/data/clothes-wiki.json'
const day=86400000
const map={bracelet:'7p',top:'11',legs:'4',undershirt:'8',shoes:'6',watch:'6p',mask:'1',decal:'10',accessory:'7',head:'0p',bag:'5',glasses:'1p',ear:'2p',gloves:'3'}

// React Router embeds the route data as references into a flattened array.
const parse=s=>JSON.parse(JSON.parse(s.match(/streamController\.enqueue\(("(?:\\.|[^"\\])*")\)/)[1]));
export function catalog(s){const a=parse(s),obj=i=>i<0?null:Array.isArray(a[i])?a[i].map(obj):a[i]&&typeof a[i]==='object'?Object.fromEntries(Object.entries(a[i]).map(([k,v])=>[a[k.slice(1)],obj(v)])):a[i];return obj(a[a[2][Object.keys(a[2]).at(-1)]]['_'+a.indexOf('data')])}

export async function collect(ids,read){
 const wanted=new Set(ids)
 const model=id=>id.split('-').filter((_,i)=>i!==2).join('-')
 const needed=new Set(ids.map(model)),found={},names=new Map(),variants=new Map(),models=new Set()
 for(const gender of ['male','female']){
  function key(v){
   const code=map[v.type]
   return [parseInt(code),v.drawable,gender==='male'?0:1,+code.endsWith('p')].join('-')
  }
  function record(v){
   if(!Object.hasOwn(map,v.type))return
   const k=key(v)
   models.add(k)
   for(const t of v.textures)if(t.name)names.set(gender+t.name,{name:t.name,id:[parseInt(map[v.type]),v.drawable,t.textureIndex,gender==='male'?0:1,+map[v.type].endsWith('p')].join('-')})
   if(!needed.has(k))return
   for(const t of v.textures){
    const id=k.split('-')
    id.splice(2,0,t.textureIndex)
    const full=id.join('-')
    if(!wanted.has(full))continue
    const hash=t.imageUrl?.match(/clothesImages\/([a-z0-9]+)\.webp$/)?.[1]
    if(hash)found[full]=[hash,typeof t.isStateAllowed==='boolean'?t.isStateAllowed:null,v.type,v.drawable]
   }
  }
  let offset=0
  for(let page=1;page<=80;page++){
   const data=await read(gender+'?page='+page)
   if(data.skip!==offset||!data.results.length||!Number.isInteger(data.total))throw Error('Invalid catalog page')
   for(const v of data.results){
    if(v.gender!==gender)throw Error('Unexpected gender')
    record(v)
    for(const alt of v.variants||[]){
     if(!Object.hasOwn(map,alt.type))continue
     record(alt)
     if(needed.has(key(alt)))variants.set(key(alt),gender+'/'+v.type+'/'+v.drawable)
    }
   }
   offset+=data.results.length
   if(offset>=data.total)break
   if(page===80)throw Error('Incomplete catalog')
  }
  const paths=new Set(ids.filter(id=>!found[id]).map(id=>variants.get(model(id))).filter(x=>x?.startsWith(gender+'/')))
  for(const path of paths){
   const data=await read(path)
   if(!data.variants?.length)throw Error('Unexpected variant page '+path)
   for(const v of data.variants)if(v.slug.startsWith(gender+'-'))record(v)
  }
 }
 return {found,names:[...names.values()],missingModel:ids.filter(id=>!models.has(model(id))).length}
}

if(workerData?.clothes){
 const result=await collect(workerData.clothes,async path=>{
  await delay(800)
  const response=await fetch('https://wiki.majestic-rp.ru/ru/clothes/'+path,{signal:AbortSignal.timeout(30000)})
  if(!response.ok)throw Error('Wiki HTTP '+response.status)
  return catalog(await response.text())
 })
 parentPort.postMessage(result)
}

export function startWiki(db,seed){
 let rows=seed,at=0,names=[]
 if(existsSync(file)){
  try{
   const data=JSON.parse(readFileSync(file))
   if(data.at&&Object.keys(data.rows).length){rows=data.rows;names=data.names||[];at=names.length?data.at:0}
  }catch{console.warn('Wiki: using bundled catalog')}
 }
 function schedule(ms){
  setTimeout(update,ms).unref()
 }
 async function update(){
  try{
   const clothes=db.prepare("SELECT id FROM feed_now WHERE kind='clothes'").all().map(r=>r.id)
   if(!clothes.length)return schedule(600000)
   const {found,missingModel,names:catalogNames}=await new Promise((resolve,reject)=>{
    const task=new Worker(new URL(import.meta.url),{workerData:{clothes}})
    task.once('message',resolve)
    task.once('error',reject)
    task.once('exit',code=>reject(Error('Wiki worker exited '+code)))
   })
   const count=Object.keys(found).length
   if(!catalogNames.length||!count||count<clothes.filter(id=>rows[id]).length*0.9)throw Error('Incomplete wiki snapshot')
   const next={at:Date.now(),rows:found,names:catalogNames}
   writeFileSync(file+'.tmp',JSON.stringify(next))
   renameSync(file+'.tmp',file)
   names=catalogNames;rows=found
   console.log('Wiki updated',{count,missingModel,missingTexture:clothes.length-count-missingModel})
   schedule(day)
  }catch(e){
   console.warn('Wiki update failed:',e.message.slice(0,150))
   schedule(3600000)
  }
 }
 schedule(Math.min(day,Math.max(1000,at+day-Date.now())))
 const lookup=id=>Object.hasOwn(rows,id)?rows[id]:null
 lookup.names=()=>names
 return lookup
}
