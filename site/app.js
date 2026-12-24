const el=id=>document.getElementById(id)
const add=(parent,tag,text,cls)=>{
 const n=document.createElement(tag); n.textContent=text||''; if(cls)n.className=cls;parent.append(n);return n
}
const money=n=>'$'+(n/100).toLocaleString('ru-RU',{minimumFractionDigits:2})
const jobs={fish:'Рыбалка',truck:'Дальнобойщик',drive:'За рулем'}
let data
function display(id){
 const o=data.owners.find(x=>x.id===id)
 return (o?.nick||"Игрок №"+id)+(o?.staticId?" · #"+o.staticId:"")
}
let resourceChart=null,chartMinute
let movement='all', activeFish='', marketKey='', selectedTime
const dayMs=86400000
const fishDialog=el('fishDialog')
const priceStamp=t=>new Date(t).toLocaleString('ru-RU',{day:'2-digit',month:'2-digit',hour:'2-digit',minute:'2-digit',second:'2-digit'})
const fishEstimate=p=>p.askKg>0&&p.askAt>=data.now-dayMs?'Скан от '+money(p.askKg/10)+' / г':p.marketKg>0?'Маркет ≈ '+money(p.marketKg/10)+' / г':'Маркет · нет продаж'
function marketRows(){
 const history=new Map()
 for(const p of data.changes){
  if(!history.has(p.name))history.set(p.name,[])
  history.get(p.name).push(p)
 }
 return data.prices.map(p=>{
  const rows=(history.get(p.name)||[]).sort((a,b)=>a.changed-b.changed)
  const start=rows[0]?.previous??rows[0]?.cents??p.cents
  const diff=p.cents-start
  const kind=diff>0?'up':diff<0?'down':rows.length===1&&rows[0].previous==null?'new':'flat'
  const delta=diff?(diff>0?'↑ +':'↓ −')+money(Math.abs(diff)):kind==='new'?'Новая цена':'--'
  return {...p,rows,start,diff,kind,delta}
 })
}
function renderMarket(){
 const key=JSON.stringify([Math.floor(data.now/60000),movement,data.prices,data.changes,data.icons])
 if(key===marketKey){
  if(fishDialog.open&&Math.floor(data.now/60000)!==chartMinute)refreshChart()
  return
 }
 marketKey=key
 const list=marketRows(),filters=el('movement'),box=el('market')
 const counts={all:list.length}
 for(const p of list)counts[p.kind]=(counts[p.kind]||0)+1
 if(!counts[movement])movement='all'
 const focused=filters.contains(document.activeElement)
 const previous=box.contains(document.activeElement)&&document.activeElement.dataset.fish
 filters.replaceChildren()
 for(const [id,title] of Object.entries({all:'Все',up:'Подорожали',down:'Подешевели',flat:'Цена та же',new:'Новые'})){
  if(!counts[id])continue
  const btn=add(filters,'button',title+' · '+counts[id],id===movement?'active':'')
  btn.setAttribute('aria-pressed',String(id===movement))
  btn.onclick=()=>{movement=id;renderMarket()}
  if(focused&&id===movement)btn.focus({preventScroll:true})
 }
 box.replaceChildren()
 for(const p of list){
  if(movement!=='all'&&movement!==p.kind)continue
  const card=add(box,'button','','fishCard '+p.kind)
  card.dataset.fish=p.name
  card.setAttribute('aria-haspopup','dialog')
  add(card,'strong',p.name)
  if(data.icons.includes(p.name)){
   const img=add(card,'img');img.alt='';img.loading='lazy';img.src='/icon/'+encodeURIComponent(p.name)
  }else add(card,'small','Ожидаем снимок лавки','empty')
  const rate=add(card,'span','','rate')
  add(rate,'b',money(p.cents))
  add(rate,'small','/ г · лавка')
  const estimate=add(card,'span',fishEstimate(p),'marketEstimate')
  if(p.askKg>0&&p.askAt>=data.now-dayMs)estimate.title='Цена от · '+priceStamp(p.askAt)
  else if(p.marketAt)estimate.title='Средняя за 1 кг · '+money(p.marketKg*100)+' · '+priceStamp(p.marketAt)
  add(card,'span',p.diff?p.delta+' за 24 ч':p.delta,'delta')
  const signal=saleSignal(p)
  add(card,'small',signal,'signal '+(signal.startsWith('Выше')?'up':signal.startsWith('Ниже')?'down':''))
  add(card,'small',p.changed?'Обновлено '+priceStamp(p.changed).slice(0,-3):'Начальная цена')
  card.onclick=()=>{
   activeFish=p.name;selectedTime=undefined
   el('fishTitle').textContent=p.name
   fishDialog.showModal()
   drawPriceChart(p)
   fishDialog.scrollTop=0
  }
  if(previous===p.name)card.focus({preventScroll:true})
 }
 if(!list.length)add(box,'span','Цены пока не поступали')
 if(fishDialog.open)refreshChart()
}
function refreshChart(){
 if(resourceChart)return drawPriceChart(resourceChart)
 const p=data&&marketRows().find(p=>p.name===activeFish)
 if(p)drawPriceChart(p)
 else fishDialog.close()
}
function drawPriceChart(p){
 const now=data.now,from=now-dayMs
 chartMinute=Math.floor(now/60000)
 const points=p.rows.slice()
 if(!points.length||points[0].previous!=null)points.unshift({changed:from,cents:p.start,base:true})
 const average=marketAverage(p)
 el('averagePrice').textContent=average?'Средняя за доступное время · '+money(Math.round(average))+' / г · '+saleSignal(p):'Недостаточно данных для сравнения'
 const low=Math.min(...points.map(t=>t.cents)),high=Math.max(...points.map(t=>t.cents))
 if(p.unit)add(el('averagePrice'),'span',p.source,'marketEstimate')
 else add(el('averagePrice'),'span',fishEstimate(p)+(p.askKg>0&&p.askAt>=now-dayMs?' · '+priceStamp(p.askAt):'')+(p.marketKg?' · API '+money(p.marketKg*100)+' / кг · '+priceStamp(p.marketAt):''),'marketEstimate')
 const stats=el('priceFacts'),plot=el('pricePlot'),log=el('priceLog')
 for(const n of [stats,plot,log])n.replaceChildren()
 for(const [label,value] of [[p.unit?'Цена / шт.':'Лавка / г',money(p.cents)],['За 24 ч',p.delta],['Минимум',money(low)],['Максимум',money(high)]]){
  const cell=add(stats,'div')
  add(cell,'small',label);add(cell,'strong',value,label==='За 24 ч'?p.kind+' delta':'')
 }
 const width=Math.max(230,plot.clientWidth),left=p.unit?90:54,right=width-24
 const svg=document.createElementNS('http://www.w3.org/2000/svg','svg')
 svg.setAttribute('viewBox','0 0 '+width+' 224')
 svg.setAttribute('aria-hidden','true')
 plot.append(svg)
 function shape(tag,attrs,text){
  const n=document.createElementNS(svg.namespaceURI,tag)
  for(const [k,v] of Object.entries(attrs))n.setAttribute(k,v)
  if(text)n.textContent=text
  svg.append(n);return n
 }
 const x=t=>left+(right-left)*(t-from)/dayMs
 const y=v=>low===high?100:178-154*(v-low)/(high-low)
 const steps=width<450?2:4
 for(let i=0;i<=steps;i++){
  const t=from+dayMs*i/steps
  shape('line',{x1:x(t),x2:x(t),y1:14,y2:187,stroke:'#343434'})
  shape('text',{x:x(t),y:211,'text-anchor':'middle'},i===steps?'Сейчас':new Date(t).toLocaleTimeString('ru-RU',{hour:'2-digit',minute:'2-digit'}))
 }
 for(const v of new Set([low,Math.round((high+low)/2),high])){
  shape('line',{x1:left,x2:right,y1:y(v),y2:y(v),stroke:'#484848','stroke-dasharray':'4 5'})
  shape('text',{x:left-8,y:y(v)+4,'text-anchor':'end'},money(v))
 }
 // Horizontal tangents keep each segment within its observed price range.
 let path='M'+x(points[0].changed)+' '+y(points[0].cents)
 for(let i=1;i<points.length;i++){
  const a=points[i-1],b=points[i]
  const end=x(b.changed),start=x(a.changed),handle=(end-start)*0.4
  path+=' C'+(start+handle)+' '+y(a.cents)+' '+(end-handle)+' '+y(b.cents)+' '+end+' '+y(b.cents)
 }
 path+=' H'+right
 shape('path',{d:path,stroke:'#ff5387','stroke-width':2.5,'stroke-linecap':'round','stroke-linejoin':'round',fill:'none'})
 for(const t of points)shape('circle',{cx:x(t.changed),cy:y(t.cents),r:3.5,fill:'#ff92b2'})
 const marker=shape('circle',{r:5,stroke:'#ec195c','stroke-width':3,fill:'white'})
 const buttons=new Map()
 function select(t){
  selectedTime=t.changed
  marker.setAttribute('cx',x(t.changed));marker.setAttribute('cy',y(t.cents))
  el('pointValue').textContent=(t.base?'Начало периода · ':'')+priceStamp(t.changed)+' · '+money(t.cents)+(p.unit?' / шт.':' / г')
  for(const [point,button] of buttons)button.setAttribute('aria-pressed',String(point===t))
 }
 function nearest(e){
  const rect=svg.getBoundingClientRect(),at=(e.clientX-rect.left)*width/rect.width
  const level=(e.clientY-rect.top)*224/rect.height
  const dx=t=>Math.abs(x(t.changed)-at)
  const closest=points.reduce((best,t)=>dx(t)<dx(best)?t:best)
  // Updates seconds apart can occupy the same pixel on a 24-hour axis.
  const distance=t=>Math.hypot(dx(t),y(t.cents)-level)
  select(points.reduce((best,t)=>dx(t)<=dx(closest)+4&&distance(t)<distance(best)?t:best,closest))
 }
 svg.onpointermove=e=>{if(e.pointerType==='mouse')nearest(e)}
 svg.onclick=nearest
 for(const t of [...p.rows].reverse()){
  const button=add(log,'button')
  add(button,'time',priceStamp(t.changed))
  add(button,'span',t.previous==null?'Первая цена':money(t.previous)+' →')
  add(button,'strong',money(t.cents))
  buttons.set(t,button);button.onclick=()=>select(t)
 }
 if(!p.rows.length)add(log,'span','За последние 24 часа цена не менялась.')
 select(points.find(t=>t.changed===selectedTime)??points.at(-1))
}
fishDialog.onclose=()=>{
 if(fishDialog.open)return
 resourceChart=null
 const last=activeFish;activeFish=''
 for(const id of ['fishTitle','averagePrice','pricePlot','priceLog','priceFacts','pointValue'])el(id).replaceChildren()
 const card=[...el('market').children].find(c=>c.dataset.fish===last)
 if(card)card.focus({preventScroll:true})
}
new ResizeObserver(()=>{if(fishDialog.open)refreshChart()}).observe(el('pricePlot'))
function dateKey(d){
 return [d.getFullYear(),String(d.getMonth()+1).padStart(2,'0'),String(d.getDate()).padStart(2,'0')].join('-')
}
function periodStart(period,now){
 const d=new Date(now)
 if(period==='week')d.setDate(d.getDate()-(d.getDay()+6)%7)
 if(period==='month')d.setDate(1)
 return period==='all'?'':dateKey(d)
}
function periodRows(rows,period){
 const from=periodStart(period,data.now),to=dateKey(new Date(data.now))
 return rows.filter(r=>r.day>=from&&r.day<=to)
}
const revenue=rows=>rows.reduce((n,r)=>n+r.pay,0)
const profileRows=()=>data.rows.filter(r=>!el('player').value||r.owner===+el('player').value)
const earnings=rows=>rows.filter(r=>r.job!=='drive'&&!r.fish?.released)
function metric(root,label,value,caption){
 const box=add(root,'div','','metric')
 add(box,'small',label);add(box,'strong',value)
 if(caption)add(box,'small',caption)
}
function hourly(rows){
 const fishing=new Map()
 let income=0,seconds=0,estimated=false
 for(const r of rows){
  if(r.job==='truck'&&r.seconds>0){seconds+=r.seconds;income+=r.pay}
  if(r.job!=='fish'||!r.sessionStart||!r.clock)continue
  const key=r.owner+'/'+r.sessionStart
  const session=fishing.get(key)||{duration:0,sum:0,est:false}
  const elapsed=(Date.parse(r.day+'T'+r.clock+'Z')-Date.parse(r.sessionStart+'Z'))/1000
  if(Number.isFinite(elapsed))session.duration=Math.max(session.duration,elapsed)
  if(!r.fish?.released){
   session.sum+=r.pay
   if(r.fish&&r.fish.paid==null)session.est=true
  }
  fishing.set(key,session)
 }
 for(const s of fishing.values())if(s.duration>0){
  income+=s.sum;seconds+=s.duration;estimated||=s.est
 }
 return seconds?(estimated?'≈ ':'')+money(Math.round(income*3600/seconds)):'—'
}
function dashboard(){
 const rows=profileRows(),paid=earnings(rows),box=el('earnings')
 box.replaceChildren()
 const today=periodRows(paid,'day'),prev=new Date(data.now)
 prev.setDate(prev.getDate()-1)
 const yesterday=paid.filter(r=>r.day===dateKey(prev))
 const change=revenue(today)-revenue(yesterday)
 metric(box,'Сегодня',total(today),yesterday.length?(change===0?'Как вчера':(change>0?'+':'−')+money(Math.abs(change))+' к вчерашнему дню'):'Вчера нет записей')
 metric(box,'С понедельника',total(periodRows(paid,'week')))
 metric(box,'С начала месяца',total(periodRows(paid,'month')))
 metric(box,'В час за месяц',hourly(periodRows(rows,'month')))
 const days=+el('range').value,now=new Date(data.now)
 const points=Array.from({length:days},(_,i)=>{
  const d=new Date(now);d.setDate(d.getDate()-days+1+i)
  const day=dateKey(d),list=paid.filter(r=>r.day===day)
  return {day,list,fish:revenue(list.filter(r=>r.job==='fish')),truck:revenue(list.filter(r=>r.job==='truck'))}
 })
 const peak=Math.max(1,...points.map(d=>d.fish+d.truck))
 const graph=el('earningBars'),hint=el('earningHint')
 graph.replaceChildren()
 const describe=p=>p.day.split('-').reverse().slice(0,2).join('.')+' · Рыбалка '+total(p.list.filter(r=>r.job==='fish'))+' · Рейсы '+money(p.truck)
 const active=points.find(p=>p.day===graph.dataset.selected)||points.at(-1)
 function showDay(p){
  hint.replaceChildren()
  add(hint,'span',p.day.slice(8)+'.'+p.day.slice(5,7)+' · ')
  add(hint,'em','Рыбалка '+total(p.list.filter(r=>r.job==='fish')))
  add(hint,'strong',' · Рейсы '+money(p.truck))
 }
 showDay(active)
 for(const [i,p] of points.entries()){
  const b=add(graph,'button')
  b.title=describe(p);b.setAttribute('aria-label',b.title)
  const stack=add(b,'span','','stack')
  for(const key of ['truck','fish'])add(stack,'span','',key).style.height=p[key]/peak*100+'%'
  add(b,'small',days===7?p.day.slice(8)+'.'+p.day.slice(5,7):i%5===0||i===days-1?p.day.slice(8):'')
  const preview=()=>{showDay(p);graph.dataset.selected=p.day}
  b.onmouseenter=b.onfocus=preview
  b.onclick=()=>{preview();el('date').value=p.day;el('job').value='';car='';historyRows();el('records').scrollIntoView()}
 }
}
function rankings(){
 const board=el('board'),period=el('rankPeriod').value
 board.replaceChildren()
 const rows=periodRows(earnings(data.rows),period)
 for(const job of ['fish','truck']){
  const box=add(board,'article')
  add(box,'strong',jobs[job])
  const groups=new Map()
  for(const r of rows.filter(r=>r.job===job)){
   if(!groups.has(r.owner))groups.set(r.owner,[])
   groups.get(r.owner).push(r)
  }
  let rank=0
  for(const [id,list] of [...groups].sort((a,b)=>revenue(b[1])-revenue(a[1]))){
   const b=add(box,'button','','rankRow'+(id===data.viewer?' mine':''))
   add(b,'em',String(++rank).padStart(2,'0'))
   add(b,'span',display(id));add(b,'b',total(list))
   b.onclick=()=>{el('player').value=id;el('job').value=job;el('date').value='';car='';showPage('work');historyRows()}
  }
  if(!rank)add(box,'p','За этот период записей нет')
 }
}
function renderClients(){
 const root=el('clients');root.replaceChildren()
 if(!data.canIssue)return
 for(const c of data.clients||[]){
  const row=add(root,'div','','clientRow')
  const name=add(row,'div',display(c.owner))
  add(name,'small','ПК · '+c.pc)
  add(row,'span',c.version?'v'+c.version:'Версия неизвестна')
  const live=c.lastSync&&!c.offline&&data.now-c.lastSync<=35000
  const state=add(row,'div',live?'● На связи':!c.lastSync?'Нет данных':c.offline?'Отключён':'Нет связи',live?'connected':'')
  add(state,'small',c.lastSync?priceStamp(c.lastSync):'Ожидаем синхронизацию')
 }
 if(!root.childElementCount)add(root,'small','Нет зарегистрированных устройств')
}
function marketAverage(p){
 const now=data.now
 let t=now-dayMs,value=p.start,area=0
 if(p.rows.length&&p.rows[0].previous==null)t=p.rows[0].changed
 const duration=now-t
 for(const row of p.rows){
  area+=value*(row.changed-t);value=row.cents;t=row.changed
 }
 if(duration<=0||p.kind==='new')return null
 return (area+value*(now-t))/duration
}
function saleSignal(p){
 const average=marketAverage(p)
 if(!average)return 'Мало данных'
 const pct=(p.cents-average)/average*100
 if(Math.abs(pct)<0.05)return 'На уровне средней'
 return (pct>0?'Выше':'Ниже')+' средней на '+Math.abs(pct).toLocaleString('ru-RU',{maximumFractionDigits:1})+'%'
}
function atlas(){
 const picker=el('atlasPlayer'),grid=el('species'),stats=el('recordsFish')
 const selected=el('player').value
 const options=[['','Все игроки'],...data.owners.map(o=>[String(o.id),display(o.id)])]
 if(picker.dataset.key!==JSON.stringify(options)){
  picker.replaceChildren()
  for(const [id,title] of options)add(picker,'option',title).value=id
  picker.dataset.key=JSON.stringify(options)
 }
 picker.value=selected
 const list=profileRows().filter(r=>r.job==='fish'&&!r.fish?.released)
 const groups=new Map(data.prices.map(p=>[p.name,[]]))
 const name=r=>r.label.split(' · ')[0]
 for(const r of list){
  if(!groups.has(name(r)))groups.set(name(r),[])
  groups.get(name(r)).push(r)
 }
 const top=(items,key)=>items.reduce((best,r)=>!best||r[key]>best[key]?r:best,null)
 const weight=r=>(r.fish?.approx?'≈ ':'')+r.quantity.toLocaleString('ru-RU')+' г'
 const heavy=top(list,'quantity'),best=top(list,'pay')
 stats.replaceChildren()
 metric(stats,'Открыто видов',[...groups.values()].filter(g=>g.length).length+' / '+groups.size)
 metric(stats,'Самая тяжёлая',heavy?weight(heavy):'—',heavy&&name(heavy))
 metric(stats,'Самая дорогая',best?total([best]):'—',best&&name(best))
 grid.replaceChildren()
 for(const [species,items] of [...groups].sort((a,b)=>b[1].length-a[1].length||a[0].localeCompare(b[0],'ru'))){
  const card=add(grid,'div','',items.length?'specimen':'specimen unseen')
  add(card,'strong',species)
  if(data.icons.includes(species)){
   const img=add(card,'img');img.alt='';img.loading='lazy';img.src='/icon/'+encodeURIComponent(species)
  }else add(card,'small','Нет изображения')
  add(card,'span',items.length?'В улове · '+items.length:'Ещё не поймана')
  if(items.length){
   const record=top(items,'quantity')
   add(card,'b','Рекорд · '+weight(record))
   add(card,'small',record.day.split('-').reverse().join('.')+(selected?'':' · '+display(record.owner)))
   add(card,'small','Итого '+total(items))
  }
 }
}
el('atlasPlayer').onchange=e=>{el('player').value=e.target.value;car='';historyRows()}
el('range').onchange=dashboard
el('rankPeriod').onchange=rankings
function render(){
 el('accessTab').hidden=!data.canIssue
 renderRequests(data.canIssue?data.requests:[])
 if(!data.canIssue&&!el('access').hidden)showPage('work')
 const {owners,now}=data
 const online=el('online'),player=el('player')
 if(!owners.some(o=>String(o.id)===player.value))player.value=''
 const live=o=>now-o.seen<=35000
 online.textContent='В сети '+owners.filter(live).length+' из '+owners.length
 rankings();renderClients();renderMarket()
 const members=el('members');members.replaceChildren()
 function member(id,label,status,active){
  const pair=add(members,'div')
  const button=add(pair,'button',label,'member')
  button.dataset.owner=id
  if(status)add(button,active?'em':'small',status)
  button.onclick=()=>{
   player.value=id;car='';historyRows()
   if(innerWidth<=800)el('profile').scrollIntoView()
  }
  return pair
 }
 member('','Все игроки')
 for(const o of [...owners].sort((a,b)=>live(b)-live(a)||display(a.id).localeCompare(display(b.id),'ru'))){
  const pair=member(o.id,display(o.id),live(o)?'● '+o.job:'Не в сети',live(o))
  if(data.canRemove&&o.id!==data.viewer){
   const b=add(pair,'button','×','remove');b.title='Отозвать ключ и удалить данные'
   b.onclick=async()=>{
    if(!confirm('Отозвать доступ и навсегда удалить историю и снимки игрока '+display(o.id)+'?'))return
    const res=await fetch('/revoke',{method:'POST',headers:{'X-Remove-Owner':o.id}})
    if(!res.ok)return alert('Не удалось удалить игрока')
    location.reload()
   }
  }
 }
 filterPlayers();historyRows()
}
let car=''
const vehicle=r=>r.label.includes(' | ')?r.label.split(' | ')[0]:'Без машины'
function catchStats(rows){
 const fish=rows.filter(r=>r.job==='fish')
 if(!fish.length)return []
 const kept=fish.filter(r=>!r.fish?.released)
 const weight=kept.reduce((v,r)=>v+r.quantity,0)/1000
 const estimate=kept.reduce((v,r)=>v+(r.fish?.estimate??0),0)
 const paid=kept.reduce((v,r)=>v+(r.fish?r.fish.paid??0:r.pay),0)
 const unknown=kept.filter(r=>r.fish?.estimate==null).length
 return [['В улове',kept.length],['Отпущено',fish.length-kept.length],
  ['Вес',(kept.some(r=>r.fish?.approx)?'≈ ':'')+weight.toLocaleString('ru-RU',{maximumFractionDigits:3})+' кг'],
  ['Оценка',unknown&&unknown===kept.length?'—':money(estimate)+(unknown?' + ?':'')],
  ['Получено за рыбу',money(paid)]]
}
function total(rows){
 const approx=rows.some(r=>r.fish&&!r.fish.released&&r.fish.paid==null&&r.fish.estimate!=null)
 const missing=rows.some(r=>r.fish&&!r.fish.released&&r.fish.paid==null&&r.fish.estimate==null)
 return (approx?'≈ ':'')+money(rows.reduce((v,r)=>v+r.pay,0))+(missing?' + ?':'')
}
function fishSummary(summary,rows){
 const details=catchStats(rows)
 if(details.length)add(summary,'small',details.map(([label,value])=>label+' '+value).join(' · '),'breakdown')
}
function fitStats(){
 const grid=el('stats')
 if(!grid.clientWidth)return
 const count=grid.childElementCount
 // Keep full rows and fall back to fewer columns for wider numbers or fonts.
 for(const columns of (count===8?[4,2,1]:[3,1])){
  grid.style.setProperty('--columns',columns)
  if([...grid.children].every(card=>[...card.children].every(n=>n.scrollWidth<=n.clientWidth)))break
 }
}
new ResizeObserver(fitStats).observe(el('stats'))
function shotButton(parent,r){
 if(!r.shot)return
 add(parent,'button','Снимок').onclick=()=>{
  el('photo').src='/photo/'+r.owner+'/'+r.id
  el('modal').showModal()
 }
}
function catchTable(session,rows,offset){
 const wrap=add(session,'div','','catch-scroll')
 wrap.tabIndex=0
 const table=add(wrap,'table','','catches')
 table.setAttribute('aria-label','Улов за сессию')
 const head=table.createTHead().insertRow()
 for(const title of ['Время','Рыба','Вес, г','Цена за г','Оценка','Получено','Снимок'])add(head,'th',title).scope='col'
 const body=table.createTBody()
 const amount=n=>n==null?'—':money(n)
 for(const r of rows){
  const tr=body.insertRow(),f=r.fish
  const [name,weight,kind]=r.label.split(' · ')
  add(tr,'td',r.clock||'—')
  const fish=add(tr,'td',name)
  if(kind)add(fish,'small',kind)
  if(f?.released){
   tr.className='released'
   add(fish,'small','Отпущен','release-label')
  }
  const approx=f?.approx??weight?.includes('~')
  add(tr,'td',(approx?'≈ ':'')+r.quantity.toLocaleString('ru-RU'))
  add(tr,'td',amount(f?.rate))
  add(tr,'td',amount(f?.estimate))
  add(tr,'td',f?.released?'—':amount(f?f.paid:r.pay||null))
  const shot=add(tr,'td',r.shot?'':'—')
  shotButton(shot,r)
 }
 if(offset)wrap.scrollTo(...offset)
}
const roadNumber=(n,digits=2)=>Number(n).toLocaleString('ru-RU',{maximumFractionDigits:digits})
const roadDistance=rows=>roadNumber(rows.reduce((sum,r)=>sum+r.quantity,0))+' км'
function roadTime(seconds){
 if(!seconds)return '—'
 return [Math.floor(seconds/3600),Math.floor(seconds/60)%60,Math.floor(seconds%60)].map(n=>String(n).padStart(2,'0')).join(':')
}
function freightGroups(rows,byRoute){
 const groups=new Map(),seen=new Map()
 for(const r of rows.filter(r=>r.delivery).sort((a,b)=>b.pay-a.pay)){
  const d=r.delivery
  const key=byRoute?d.destination&&d.destination+' · '+roadNumber(r.quantity)+' км':d.cargo
  if(!key)continue
  const identity=JSON.stringify([r.owner,r.day,r.sessionStart,d.destination,d.cargo,r.quantity,r.seconds,d.skill,d.xp])
  const stamps=seen.get(identity)||[]
  const at=Date.parse(r.day+'T'+r.clock+'Z')
  if(d.cargo&&d.destination&&stamps.some(t=>Math.abs(t-at)<=1000))continue
  stamps.push(at);seen.set(identity,stamps)
  const g=groups.get(key)||{key,count:0,km:0,pay:0,fuel:0,seconds:0,excellent:0,ratings:0}
  g.count++;g.km+=r.quantity;g.pay+=r.pay
  g.fuel+=d.fuel??NaN;g.seconds+=r.seconds||NaN
  if(d.rating){g.ratings++;if(d.rating==='ОТЛИЧНО')g.excellent++}
  groups.set(key,g)
 }
 return [...groups.values()].map(g=>({...g,perKm:g.km?g.pay/g.km:null,perMinute:g.seconds?60*g.pay/g.seconds:null}))
}
let freightMode=0,freightSort='perMinute'
function freightPanel(root,rows){
 const box=add(root,'section','','freight')
 const tools=add(box,'div','','freightTools')
 const tabs=['Грузы','Маршруты'].map((name,i)=>{
  const button=add(tools,'button',name)
  button.onclick=()=>{freightMode=i;render()}
  return button
 })
 const sort=add(tools,'select')
 sort.setAttribute('aria-label','Сортировка доставок')
 for(const [k,v] of Object.entries({perMinute:'Доход за минуту',perKm:'Доход за км',pay:'Общий доход',count:'Число рейсов'}))add(sort,'option',v).value=k
 sort.value=freightSort;sort.onchange=()=>{freightSort=sort.value;render()}
 const hint=add(box,'p'),wrap=add(box,'div','','catch-scroll')
 function render(){
  tabs.forEach((b,i)=>b.setAttribute('aria-pressed',String(i===freightMode)))
  const items=freightGroups(rows,freightMode).sort((a,b)=>(b[freightSort]??-1)-(a[freightSort]??-1))
  const n=items.reduce((s,g)=>s+g.count,0)
  hint.textContent=n?'Учтено '+n+' из '+rows.length+' записей без повторов. '+(freightMode?'Маршрут определяется по пункту доставки и расстоянию. ':'')+'Доход указан до расходов на топливо.':'Для статистики синхронизируйте рейсы из FishHUD 6.7.7 или новее.'
  wrap.replaceChildren()
  if(!n)return
  const table=add(wrap,'table','','catches')
  const head=table.createTHead().insertRow()
  for(const name of [freightMode?'Пункт доставки':'Груз','Рейсы','Км','В пути','Литры','Отлично','Доход','$/км','$/мин'])add(head,'th',name).scope='col'
  const body=table.createTBody()
  for(const g of items){
   const tr=body.insertRow()
   add(tr,'th',g.key).scope='row'
   for(const v of [g.count,roadNumber(g.km),g.seconds?roadTime(g.seconds):'—',Number.isFinite(g.fuel)?g.fuel:'—',g.ratings?g.excellent+' / '+g.ratings:'—',money(g.pay),g.perKm==null?'—':money(Math.round(g.perKm)),g.perMinute==null?'—':money(Math.round(g.perMinute))])add(tr,'td',String(v))
  }
 }
 render()
}
function roadTable(session,rows,offset){
 const drive=rows[0].job==='drive'
 const wrap=add(session,'div','','catch-scroll')
 wrap.tabIndex=0
 const table=add(wrap,'table','','catches roadTable '+(drive?'driveTable':'truckTable'))
 table.setAttribute('aria-label',drive?'Расход топлива по машинам':'Доставки за сессию')
 const head=table.createTHead().insertRow()
 const labels=drive?['Автомобиль','Путь, км','В пути','Топливо, л','л/км','л/мин']:['Доставка','В пути','Путь, км','Доход за км','Заработок','Отчёт']
 for(const name of labels)add(head,'th',name).scope='col'
 const body=table.createTBody()
 let fuel=0,complete=true
 for(const [i,r] of rows.entries()){
  const line=body.insertRow()
  if(drive){
   const [carName,tank]=vehicle(r).split(' · бак ')
   const carCell=add(line,'td',carName)
   if(tank)add(carCell,'small','Бак '+tank)
   const used=r.label.split(' | ').at(-1).match(/·\s*(\d+(?:[.,]\d+)?)\s*л(?:\s|$)/)?.[1]
   const litres=used==null?null:Number(used.replace(',','.'))
   if(litres==null)complete=false
   else fuel+=litres
   add(line,'td',roadNumber(r.quantity))
   add(line,'td',roadTime(r.seconds))
   add(line,'td',litres==null?'—':roadNumber(litres))
   add(line,'td',litres!=null&&r.quantity?roadNumber(litres/r.quantity,3):'—')
   add(line,'td',litres!=null&&r.seconds?roadNumber(60*litres/r.seconds,3):'—')
  }else{
   const cell=add(line,'td',r.clock||'Рейс №'+(rows.length-i))
   const d=r.delivery
   if(d){
    cell.classList.add('shipment')
    add(cell,'strong',d.cargo||'Груз не определён')
    add(cell,'small',[d.destination,d.rating,d.fuel==null?'':d.fuel+' л'].filter(Boolean).join(' · '))
    add(cell,'small',[d.basePay==null?'':'База '+money(d.basePay*100),d.bonus?'Бонус '+money(d.bonus*100):'',d.timeBonus==null?'':'За время +'+d.timeBonus+' навыка',d.xp==null?'':d.xp+' опыта',d.skill==null?'':d.skill+' навыка всего'].filter(Boolean).join(' · '))
   }
   add(line,'td',roadTime(r.seconds))
   add(line,'td',roadNumber(r.quantity))
   add(line,'td',r.quantity?money(Math.round(r.pay/r.quantity)):'—')
   add(line,'td',money(r.pay),'roadPay')
   shotButton(add(line,'td',r.shot?'':'—'),r)
  }
 }
 if(rows.length>1){
  const foot=table.createTFoot().insertRow()
  const km=rows.reduce((n,r)=>n+r.quantity,0)
  const seconds=rows.every(r=>r.seconds>0)?rows.reduce((n,r)=>n+r.seconds,0):0
  const pay=rows.reduce((n,r)=>n+r.pay,0)
  const values=drive?[roadNumber(km),roadTime(seconds),complete?roadNumber(fuel):'—',complete&&km?roadNumber(fuel/km,3):'—',complete&&seconds?roadNumber(60*fuel/seconds,3):'—']:[roadTime(seconds),roadNumber(km),km?money(Math.round(pay/km)):'—',money(pay),'']
  add(foot,'th','Итого').scope='row'
  for(const value of values)add(foot,'td',value)
 }
 if(offset)wrap.scrollTo(...offset)
}
function historyRows(){
 dashboard();atlas()
 const root=el('history'),opened=[...root.querySelectorAll('details[open]')].map(e=>e.dataset.day)
 const offsets=new Map([...root.querySelectorAll('.catch-scroll')].map(n=>[n.parentElement.dataset.day,[n.scrollLeft,n.scrollTop]]))
 root.replaceChildren()
 const tabs=el('tabs'),cars=el('cars'),player=el('player').value,job=el('job')
 tabs.replaceChildren();cars.replaceChildren()
 el('profile').textContent=player?display(+player):'Все игроки'
 for(const b of document.querySelectorAll('.member'))b.classList.toggle('active',b.dataset.owner===player)
 for(const [id,title] of [['','Все работы'],...Object.entries(jobs)]){
  add(tabs,'button',title,id===job.value?'active':'').onclick=()=>{job.value=id;car='';historyRows()}
 }
 let list=data.rows.filter(r=>['job','date','player'].every((k,i)=>!el(k).value||el(k).value===String([r.job,r.day,r.owner][i])))
 if(player&&job.value==='drive'){
  for(const name of new Set(list.map(vehicle)))add(cars,'button',name,car===name?'active':'').onclick=()=>{car=car===name?'':name;historyRows()}
  if(car){
   list=list.filter(r=>vehicle(r)===car)
   const id=list[0]?.id
   if(id?.length===25){
    const token=id.slice(-16)
    const card=add(cars,'article')
    add(card,'strong',car)
    add(card,'small',list.reduce((sum,r)=>sum+r.quantity,0).toFixed(2)+' км · '+Math.round(list.reduce((sum,r)=>sum+r.seconds,0)/60)+' мин')
    for(const slot of [1,2]){
     const url='/car/'+player+'/'+token+'/'+slot
     const exists=data.photos.some(p=>p.owner===+player&&p.car===token&&p.slot===slot)
     if(exists){const img=add(card,'img');img.src=url;img.alt=car;img.style.width='100%'}
     if(+player===data.viewer)add(card,'button',exists?'Удалить фото '+slot:'Добавить фото '+slot).onclick=async()=>{
      try{
       if(exists){
        if(!confirm('Удалить фото?'))return
        if(!(await fetch(url,{method:'DELETE'})).ok)throw Error()
        data.photos=data.photos.filter(p=>p.owner!==+player||p.car!==token||p.slot!==slot)
       }else{
        const input=document.createElement('input');input.type='file';input.accept='image/jpeg,image/png'
        const file=await new Promise(resolve=>{input.onchange=()=>resolve(input.files[0]);input.oncancel=()=>resolve(null);input.click()})
        if(!file||!confirm('Показать этот снимок другим участникам сайта?'))return
        const src=await createImageBitmap(file),canvas=document.createElement('canvas'),k=Math.min(1,1280/src.width,960/src.height)
        canvas.width=src.width*k;canvas.height=src.height*k;canvas.getContext('2d').drawImage(src,0,0,canvas.width,canvas.height);src.close()
        const body=await new Promise(done=>canvas.toBlob(done,'image/jpeg',.84))
        if(!(await fetch(url,{method:'POST',body})).ok)throw Error()
        data.photos.push({owner:+player,car:token,slot})
       }
       historyRows()
      }catch{alert('Не удалось изменить фото')}
     }
    }
   }
  }
 }
 const stats=el('stats');stats.replaceChildren()
 const fishStats=catchStats(list)
 const metrics=[['Дней',new Set(list.map(r=>r.day)).size],['Записей',list.length],...fishStats]
 metrics.push(job.value==='drive'?['Пробег',roadDistance(list)]:['Итого',total(list)])
 for(const [label,value] of metrics){
  const box=add(stats,'article');add(box,'span',label);add(box,'strong',String(value))
 }
 fitStats()
 if(job.value==='truck'&&list.length)freightPanel(root,list)
 if(!list.length)add(root,'span','Записей нет')
 for(const [day,group] of Object.entries(Object.groupBy(list,r=>r.day))){
  const d=add(root,'details');d.dataset.day=day;d.open=opened.includes(day)
  const sessions=Object.groupBy(group,r=>[day,r.owner,r.job,r.sessionStart||'legacy'].join('/'))
  const known=Object.values(sessions).filter(rows=>rows[0].sessionStart).length
  const dayTitle=add(d,'summary','','logHeading')
  add(dayTitle,'strong',day.split('-').reverse().join('.'))
  add(dayTitle,'span',[known?'Сессий: '+known:'','Записей: '+group.length].filter(Boolean).join(' · '))
  add(dayTitle,'b',group.every(r=>r.job==='drive')?roadDistance(group):total(group))
  fishSummary(dayTitle,group)
  for(const [key,rows] of Object.entries(sessions)){
   const first=rows.at(-1),last=rows[0]
   const s=add(d,'details');s.dataset.day=key;s.open=opened.includes(key)
   const title=first.sessionStart?[...new Set([first.clock,last.clock].filter(Boolean))].join(' – '):'За день'
   const summary=add(s,'summary','','logHeading')
   add(summary,'strong',jobs[first.job])
   add(summary,'span',[title,!player?display(first.owner):'','Записей: '+rows.length].filter(Boolean).join(' · '))
   add(summary,'b',first.job==='drive'?roadDistance(rows):total(rows))
   fishSummary(summary,rows)
   if(first.job!=='fish'){
    const seconds=rows.every(r=>r.seconds>0)?rows.reduce((s,r)=>s+r.seconds,0):0
    const note=[first.job==='truck'?roadDistance(rows):'',seconds?'В пути '+roadTime(seconds):''].filter(Boolean)
    if(note.length)add(summary,'small',note.join('   ·   '),'breakdown')
   }
   const renderTable=first.job==='fish'?catchTable:roadTable
   const draw=()=>{if(s.open&&!s.querySelector('table'))renderTable(s,rows,offsets.get(key))}
   s.ontoggle=draw
   draw()
  }
 }
}
function filterPlayers(){
 const q=el('search').value.trim().toLowerCase()
 for(const b of document.querySelectorAll('.member'))b.parentElement.hidden=!!(q&&b.dataset.owner&&!display(+b.dataset.owner).toLowerCase().includes(q))
}
el('search').oninput=filterPlayers
const explorer=serverExplorer()
const pages=document.querySelectorAll('#pages button')
function showPage(id){
 if(id==='access')auditView()
 if(id==='external')explorer.open()
 if(id==='prices')explorer.prices()
 for(const b of pages){
  const active=b.dataset.page===id
  b.classList.toggle('active',active)
  b.setAttribute('aria-pressed',active)
  el(b.dataset.page).hidden=!active
 }
}
for(const b of pages)b.onclick=()=>showPage(b.dataset.page)
showPage('work')
el('date').onchange=()=>{car='';historyRows()}
el('reset').onclick=()=>{car='';el('job').value=el('date').value='';historyRows()}
function renderRequests(requests=[]){
 const box=el('requests')
 box.replaceChildren()
 el('accessTab').textContent=requests.length?'Администрирование · '+requests.length:'Администрирование'
 if(!requests.length)add(box,'span','Новых заявок нет')
 for(const r of requests){
  const row=add(box,'div','','line')
  const label=r.nick+' · #'+r.number+' · ПК '+r.pc
  const info=add(row,'strong',label)
  add(info,'small',new Date(r.created).toLocaleString('ru-RU'),'breakdown')
  const action=r.replacement?'replace':r.existing?'extra':'new'
  const title={replace:'Заменить ключ этого ПК',extra:'Разрешить ещё один ПК',new:'Подтвердить'}[action]
  for(const [decision,text] of [[action,title],['deny','Отклонить']]){
   const button=add(row,'button',text,decision==='deny'?'':'active')
   button.onclick=async()=>{
    if(!confirm(text+'? '+label))return
    button.disabled=true
    try{
     const res=await fetch('/decide',{method:'POST',headers:{'X-Request-Id':r.id,'X-Decision':decision}})
     if(!res.ok)throw Error()
     el('result').textContent=(decision==='deny'?'Отклонено · ':'Доступ разрешён · ')+label
     renderRequests(requests.filter(item=>item.id!==r.id))
    }catch{el('result').textContent='Заявка изменилась или истекла. Обновите страницу.';button.disabled=false}
   }
  }
 }
}
el('logout').onclick=async()=>{
 try{
  if(!(await fetch('/logout',{method:'POST'})).ok)throw Error()
  location.replace('/')
 }catch{alert('Не удалось выйти. Проверьте соединение и повторите попытку.')}
}
function managePassword(reset=false){
 const dialog=el('firstPass'),form=el('createPass')
 const mode=!data.account.hasPassword?'set':reset?'reset':'change'
 form.reset()
 form.dataset.mode=mode
 form.elements.number.value=data.account.staticId
 form.elements.current.disabled=mode!=='change'
 el('currentLabel').hidden=mode!=='change'
 el('forgot').hidden=mode!=='change'
 el('recoveryHelp').hidden=true
 dialog.querySelector('h2').textContent={set:'Создайте пароль',change:'Смена пароля',reset:'Восстановление через HUD'}[mode]
 dialog.querySelector('p').textContent={set:'В следующий раз можно войти без оверлея.',change:'После смены пароля остальные сеансы сайта завершатся.',reset:'Вход через HUD подтверждён. Задайте новый пароль. Остальные сеансы сайта завершатся.'}[mode]
 form.querySelector('output').textContent=''
 if(!dialog.open)dialog.showModal()
}
el('managePass').onclick=()=>managePassword()
el('forgot').onclick=()=>{
 if(data.canReset)managePassword(true)
 else el('recoveryHelp').hidden=false
}
el('firstPass').onclose=()=>el('createPass').reset()
function credentials(form,setup){
 form.onsubmit=async e=>{
  e.preventDefault()
  const {number,password,confirm,current}=Object.fromEntries(new FormData(form))
  const msg=form.querySelector('output'),submit=form.querySelector('button')
  if(setup&&password!==confirm){msg.textContent='Пароли не совпадают';return}
  submit.disabled=true
  try{
   const r=await fetch(setup?'/password/'+form.dataset.mode:'/password',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({number,password,current})})
   if(r.ok){location.replace('/');return}
   msg.textContent=r.status===429?'Слишком много попыток. Повторите через 5 минут.':setup?r.status===401?'Проверьте текущий пароль.':'Откройте сайт заново через HUD и повторите попытку.':'Проверьте статик и пароль. Для первого входа откройте сайт через HUD.'
  }catch{msg.textContent='Нет связи с сайтом'}
  finally{submit.disabled=false}
 }
}
credentials(el('signIn'),false)
credentials(el('createPass'),true)
let countedVisit=false
async function poll(){
 try{
  if(location.hash){
   const ticket=location.hash.slice(1);history.replaceState(null,'','/')
   await fetch('/login',{method:'POST',body:JSON.stringify({ticket})})
  }
  const response=await fetch('/data')
  if(!countedVisit&&(response.ok||response.status===401)){
   countedVisit=true
   fetch('/visit',{method:'POST',keepalive:true}).catch(()=>{})
  }
  if(response.status===401){data=null;throw Error()}
  if(!response.ok)throw Error()
  const next=await response.json()
  const first=next.viewer!==data?.viewer
  if(first){
   el('firstPass').close()
   el('player').value=next.viewer
   car=''
  }
  data=next
  el('managePass').hidden=!next.account?.staticId
  el('managePass').textContent=next.account?.hasPassword?'Сменить пароль':'Установить пароль'
  if(first&&next.account?.staticId&&!next.account.hasPassword&&next.canReset)managePassword()
  render()
  el('logout').hidden=false;el('content').hidden=false;el('locked').hidden=true;el('status').textContent='●  Подключено'
 }catch{
  if(data){el('status').textContent='Нет связи · повтор через 10 с';return}
  el('ipDialog').close();el('ipHistory').replaceChildren();el('auditRows').replaceChildren();el('auditStats').replaceChildren();auditSeq++;el('auditSearch').value=''
  el('managePass').hidden=true;explorer.clear();el('firstPass').close();el('createPass').reset();el('logout').hidden=true
  renderRequests([]);el('result').textContent='';data=null;el('player').value='';el('profile').textContent='История по дням';el('modal').close();fishDialog.close();marketKey='';el('photo').removeAttribute('src')
  delete el('atlasPlayer').dataset.key
  for(const k of ['clients','species','recordsFish','atlasPlayer','earnings','earningBars','earningHint','stats','members','tabs','cars','history','board','online','player','market','movement'])el(k).replaceChildren()
  el('content').hidden=true;el('locked').hidden=false;el('status').textContent='Нет доступа'
 }finally{setTimeout(poll,10000)}
}
poll()

function serverExplorer(){
 const gender=el('clothesGender'),gov=el('clothesGov')
 const permission=r=>r.wiki?.state===true?'yes':r.wiki?.state===false?'no':'unknown'
 let scanSource=false
 const source=el('itemSource')
 function sourceSort(){
  sort.replaceChildren()
  const options=scanSource?{askAt:'Сначала свежие',ask:'Сначала дорогие'}:{soldCount:'По продажам',averagePrice:'Сначала дорогие'}
  for(const [key,label] of Object.entries({...options,name:'По названию'}))sort.add(new Option(label,key))
 }
 Array.from(source.children).forEach((btn,i)=>btn.onclick=()=>{
  scanSource=i===1
  for(const other of source.children)other.setAttribute('aria-pressed',String(other===btn))
  limit=30;sourceSort();paint()
 })
 const activeKind=()=>kind
 function preview(parent,r,large=false,kind=activeKind()){
  let path
  if(kind==='clothes'&&r.wiki?.image)path='clothesImages/'+r.wiki.image+'.webp'
  if(kind==='vehicles'&&/^[a-z0-9_-]+$/i.test(r.id))path='img/vehicles/'+r.id+'.png'
  if(kind==='items'&&/^[0-9]+$/.test(r.id))path='img/inventory/items/'+r.id+'.webp'
  if(!path&&!['items','vehicles','clothes'].includes(kind))return
  const box=add(parent,'span',large?'Нет изображения':'—','asset')
  if(!path)return
  const img=new Image()
  img.alt=large?r.name:''
  img.loading=large?'eager':'lazy'
  img.decoding='async'
  img.referrerPolicy='no-referrer'
  img.onerror=()=>{box.textContent=large?'Нет изображения':'—'}
  box.replaceChildren(img)
  img.src='https://cdn.majestic-files.net/public/master/static/'+path
 }
 function clothing(parent,r){
  const meta=add(parent,'span','','clothesMeta')
  const code=String(r.gender)
  const tag=add(meta,'span',code==='0'?'Мужская':code==='1'?'Женская':'Пол не указан','genderTag')
  tag.dataset.gender=code
  add(meta,'span','ID '+r.id)
  const flag=permission(r)
  add(meta,'span','Госструктуры · '+({yes:'разрешено',no:'не разрешено',unknown:'нет данных'})[flag],'gov '+flag)
  if(parent===body&&r.wiki){
   const link=add(meta,'a','Majestic Wiki ↗')
   link.href='https://wiki.majestic-rp.ru/ru/clothes/'+(code==='1'?'female':'male')+'/'+r.wiki.type+'/'+r.wiki.drawable+'?texture='+r.id.split('-')[2]
   link.target='_blank';link.rel='noopener noreferrer'
  }
 }
 const types={items:'Предметы',vehicles:'Транспорт',clothes:'Одежда',houses:'Дома',apartments:'Квартиры',offices:'Офисы',warehouses:'Склады',mansions:'Особняки',multipurpose:'ПСН',captures:'Капты','rating-organizations':'Организации'}
 const view=el('feedView'),body=el('feedBody'),query=el('feedQuery'),sort=el('feedSort'),list=el('feedList'),more=el('feedMore'),status=el('feedStatus')
 const fmt=x=>Number(x).toLocaleString('ru-RU'),price=x=>x==null?'—':'$'+fmt(x)
 const time=t=>new Date(t).toLocaleString('ru-RU',{dateStyle:'short',timeStyle:'medium'})
 const family=r=>r.familyName||'Свободно'
 let kind='items',rows=[],limit=30,version=0,stamp='',ranking,market
 async function read(path){
  const res=await fetch('/external/'+path)
  if(!res.ok)throw Error()
  return res.json()
 }
 function lotLabel(r){
  if(!(r.lotSize>1))return ''
  const weight=r.lotSize===1000
  const label=weight?'За 1 кг':'Пачка · '+r.lotSize+' шт.'
  if(!r.soldCount||!r.averagePrice)return label
  const unit=(r.averagePrice/r.lotSize).toLocaleString('ru-RU',{minimumFractionDigits:2,maximumFractionDigits:3})
  return label+' · ≈ $'+unit+(weight?' / г':' / патрон')
 }
 function paint(){
  list.replaceChildren()
  const term=query.value.trim().toLowerCase()
  const scans=kind==='items'&&scanSource
  const filtered=(scans?rows.filter(r=>r.ask>0):rows).filter(r=>(kind!=='clothes'||!gender.value||String(r.gender)===gender.value)&&(kind!=='clothes'||!gov.value||permission(r)===gov.value)&&[r.name,r.id,r.familyName,r.tag,r.familyTag,r.model,r.real].join(' ').toLowerCase().includes(term))
  filtered.sort((a,b)=>sort.value==='name'?a.name.localeCompare(b.name,'ru',{numeric:true}):sort.value==='rank'?a.rank-b.rank:(b[sort.value]||0)-(a[sort.value]||0))
  status.textContent=(scans?'Минимальные цены со сканов':stamp)+'  ·  Найдено '+fmt(filtered.length)
  for(const r of filtered.slice(0,limit)){
   const btn=add(list,'button')
   const wrap=add(btn,'b','','product')
   preview(wrap,r)
   const title=add(wrap,'span',r.name,'productName')

   if(kind==='items'&&r.lotSize>1)add(title,'span',lotLabel(scans?{...r,soldCount:1,averagePrice:r.ask}:r),'realName')
   if(kind==='clothes')clothing(title,r)
   if(r.real&&r.real!==r.name)add(title,'span',r.real,'realName')
   add(btn,'span',scans?time(r.askAt):market?'Продано '+fmt(r.soldCount):ranking?'Влияние '+fmt(r.influence):'Зона №'+r.zoneId)
   add(btn,'em',scans?'от '+price(r.ask):market?r.soldCount?price(r.averagePrice):'Нет продаж':ranking?'№ '+r.rank:family(r))
   add(btn,'span','›')
   btn.onclick=()=>scans?scanDetails(r):details(r)
  }
  more.hidden=limit>=filtered.length
 }
 async function scanDetails(r){
  body.replaceChildren()
  add(body,'small','Предметы · Сканирование · ID '+r.id)
  add(body,'h2',r.name)
  preview(body,r,true,'items')
  add(body,'h3','Цена от '+price(r.ask))
  add(body,'p',time(r.askAt))
  if(r.lotSize>1)add(body,'p',lotLabel({...r,soldCount:1,averagePrice:r.ask}))
  const content=add(body,'div')
  view.showModal();view.scrollTop=0
  try{
   const {rows:h}=await read('scans?id='+encodeURIComponent(r.id))
   add(content,'h3','Изменения минимальной цены')
   if(h.length>1)chart(content,h.map(x=>({...x,averagePrice:x.price})).reverse())
   for(const p of h)add(content,'p',time(p.at)+' · '+price(p.price))
  }catch{add(content,'p','История недоступна')}
 }
 async function load(type){
  source.hidden=type!=='items'
  const seq=++version
  if(type!==kind||!sort.length){
   gov.value='';gov.hidden=gender.hidden=type!=='clothes';gender.value=''
   kind=type;query.value='';limit=30;rows=[];sort.replaceChildren();list.replaceChildren();more.hidden=true
   ranking=kind==='rating-organizations'
   market=!ranking&&!['mansions','captures','multipurpose'].includes(kind)
   const opts=market?{soldCount:'По продажам',averagePrice:'Сначала дорогие'}:ranking?{rank:'По месту'}:{controlStartTime:'Смена владельца'}
   for(const [key,label] of Object.entries({...opts,name:'По названию'}))sort.add(new Option(label,key))
   if(kind==='items')sourceSort()
   for(const btn of el('feedNav').querySelectorAll('button'))btn.classList.toggle('selected',btn.dataset.type===kind)
   status.textContent='Загрузка…'
  }
  try{
   const result=await read(kind)
   if(seq!==version)return
   rows=result.rows
   stamp=(result.status?.error?'Сбой обновления · ':'')+(result.status?.success?'Проверено '+time(result.status.success):'Ожидаем первую загрузку')
   paint()
  }catch{if(seq===version)status.textContent='Не удалось обновить данные'}
 }
 let selectedMarket='fish',resourceSeq=0
 const buyerPrice=cents=>'$'+(cents/100).toLocaleString('ru-RU',{minimumFractionDigits:2,maximumFractionDigits:2})
 async function resources(tab=selectedMarket){
  selectedMarket=tab
  const seq=++resourceSeq,grid=el('materialGrid'),info=el('materialInfo')
  for(const btn of el('priceTabs').children)btn.setAttribute('aria-pressed',String(btn.dataset.market===tab))
  el('fishPrices').hidden=tab!=='fish'
  el('materials').hidden=tab==='fish'
  if(tab==='fish')return
  grid.replaceChildren()
  info.textContent='Загружаем цены RU9…'
  try{
   const [result,buyer]=await Promise.all([read('items').catch(()=>({rows:[],status:{error:true}})),read('buyer')])
   if(resourceSeq!==seq)return
   const byId=new Map(result.rows.map(r=>[String(r.id),r]))
   for(const quote of buyer)byId.set(quote.id,{...byId.get(quote.id),name:quote.name,id:quote.id,quote})
   const items=[...byId.values()].filter(x=>tab==='ore'?/ руда$/i.test(x.name):x.quote&&!/ руда$/i.test(x.name)).sort((a,b)=>Number(!!b.quote)-Number(!!a.quote)||a.name.localeCompare(b.name,'ru'))
   info.textContent='Скупщик · цена с экрана за штуку, бонус игрока может отличаться. Маркет RU9 · средняя за штуку'+(result.status?.success?' · '+time(result.status.success):'')+(result.status?.error?' · сбой обновления':'')
   if(!items.length)add(grid,'p','Пока нет данных')
   let previousGroup
   for(const r of items){
    if(tab==='ore'&&previousGroup!==!!r.quote){
     previousGroup=!!r.quote
     const count=items.filter(x=>!!x.quote===previousGroup).length
     add(grid,'h3',(previousGroup?'Скупщик и маркетплейс':'Только маркетплейс')+' · '+count,'oreGroup')
    }
    const btn=add(grid,'button','','fishCard')
    add(btn,'strong',r.name)
    preview(btn,r,false,'items')
    if(r.quote){
     add(btn,'b','Скупщик '+(r.quote.cents?buyerPrice(r.quote.cents):'—'))
     add(btn,'small',r.quote.at?(r.quote.screenshot?'Снимок +31% · ':'')+time(r.quote.at):'Ещё не считано')
    }else{
     add(btn,'b',r.soldCount&&r.averagePrice>0?'Маркет ≈ '+buyerPrice(r.averagePrice):'Нет продаж','marketOnly')
     add(btn,'small','Средняя за штуку')
    }
    add(btn,'span',r.quote?(r.soldCount&&r.averagePrice>0?'Маркет ≈ '+buyerPrice(r.averagePrice):'Маркет · нет продаж'):'Скупщик не принимает',r.quote?'marketEstimate':'notAccepted')
    const offer=add(btn,'small',r.ask?'Скан от '+price(r.ask):'Продано '+fmt(r.soldCount||0))
    if(r.ask)offer.title=time(r.askAt)
    add(btn,'small','История цен  →')
    btn.onclick=()=>openResource(r)
   }
  }catch{if(resourceSeq===seq)info.textContent='Не удалось получить цены RU9'}
 }
 async function openResource(r){
  const q=r.quote
  const seq=++resourceSeq
  let history=q?.history||[]
  if(!q){
   try{
    const result=await read('items?id='+encodeURIComponent(r.id))
    history=result.rows.filter(x=>x.averagePrice>0&&x.soldCount>0).map(x=>({at:x.at,cents:Math.round(x.averagePrice*100)}))
   }catch{el('materialInfo').textContent='Не удалось загрузить историю цен';return}
   if(seq!==resourceSeq||fishDialog.open||el('materials').hidden)return
  }
  const cents=q?.cents||history[0]?.cents
  if(!cents)return details(r,'items')
  const rows=[]
  let prev=null
  for(const t of [...history].reverse()){
   if(t.cents===prev)continue
   if(t.at>=data.now-dayMs)rows.push({changed:t.at,previous:prev,cents:t.cents})
   prev=t.cents
  }
  const start=rows[0]?.previous??rows[0]?.cents??cents,diff=cents-start
  const source=q?'Скупщик'+(q.screenshot?' · снимок +31%':'')+' · '+time(q.at)+(r.averagePrice>0?' · Маркет ≈ '+buyerPrice(r.averagePrice):''):'Маркетплейс · средняя API · '+time(history[0].at)
  selectedTime=undefined;activeFish=''
  resourceChart={unit:true,source,rows,start,cents,kind:diff>0?'up':diff<0?'down':'flat',delta:diff?(diff>0?'+':'−')+money(Math.abs(diff)):'Без изменений'}
  el('fishTitle').textContent=r.name
  fishDialog.showModal()
  drawPriceChart(resourceChart)
  fishDialog.scrollTop=0
 }
 for(const btn of el('priceTabs').children)btn.onclick=()=>resources(btn.dataset.market)
 setInterval(()=>{if(data&&!el('prices').hidden&&selectedMarket!=='fish'&&!view.open&&!document.hidden)resources()},180000)
 async function details(r,kind=activeKind()){
  const ranking=kind==='rating-organizations',market=!ranking&&!['mansions','captures','multipurpose'].includes(kind)
  body.replaceChildren()
  add(body,'small','RU9  /  '+types[kind].toUpperCase()+(kind==='clothes'?'':'  /  '+r.id))
  add(body,'h2',r.name)
  preview(body,r,true,kind)
  if(r.quote){
   add(body,'h3','Скупщик')
   add(body,'p',r.quote.at?buyerPrice(r.quote.cents)+' за шт. · '+(r.quote.screenshot?'скриншот с бонусом +31% · ':'проверено ')+time(r.quote.at):'Откройте скупщика в игре и прокрутите список с включённой синхронизацией.')
   if(r.quote.history.length>1){
    const changes=add(body,'details')
    add(changes,'summary','Последние изменения цены')
    for(const p of r.quote.history)add(changes,'p',time(p.at)+' · '+buyerPrice(p.cents))
   }
   add(body,'h3','Маркетплейс')
   if(r.averagePrice==null){add(body,'p','Нет данных');view.showModal();return}
  }
  if(kind==='clothes')clothing(body,r)
  if(r.real&&r.real!==r.name)add(body,'p',r.real)
  const grid=add(body,'div','','metrics')

  if(kind==='items'&&r.lotSize>1)add(body,'p',lotLabel(r)+' · цены и график за '+(r.lotSize===1000?'килограмм':'пачку'),'marketEstimate')
  const metrics=market?{'Средняя цена':price(r.averagePrice),'Минимум':price(r.minPrice),'Максимум':price(r.maxPrice),'Продано':fmt(r.soldCount)}:ranking?{'Место':'№ '+r.rank,'Ранее':String(r.prevRank??'—'),'Влияние':fmt(r.influence)}:{'Семья':family(r),'Контроль с':r.controlStartTime?time(r.controlStartTime):'—'}
  for(const [label,value] of Object.entries(metrics)){
   const cell=add(grid,'div','','metric')
   add(cell,'span',label);add(cell,'b',market&&!r.soldCount&&label!=='Продано'?'—':value)
  }
  const content=add(body,'div')
  view.showModal();view.scrollTop=0
  try{
   const {rows:h}=await read(kind+'?id='+encodeURIComponent(r.id))
   if(market){
    add(content,'h3','Средняя цена')
    const points=h.filter(a=>a.soldCount>0&&Number.isFinite(a.averagePrice)).reverse()
    if(points.length>=2)chart(content,points)
    else add(content,'p','График появится после двух наблюдений с продажами.')
   }
   add(content,'h3',market?'История рынка':ranking?'История рейтинга':'История владения')
   add(content,'p','Время наблюдения по местному времени · до 500 последних записей')
   for(const [i,x] of h.entries()){
    const prev=h[i+1]
    if(!market&&!ranking&&prev&&prev.familyId===x.familyId&&prev.controlStartTime===x.controlStartTime)continue
    const line=add(content,'div','','observation')
    add(line,'span',time(x.at))
    add(line,'b',market?x.soldCount?price(x.averagePrice)+' · продано '+fmt(x.soldCount):'Нет продаж':ranking?'№ '+x.rank+' · влияние '+fmt(x.influence):(prev?family(prev)+' → ':'')+family(x))
   }
  }catch{add(content,'p','Не удалось загрузить историю')}
 }
 function chart(parent,points){
  const svg=document.createElementNS('http://www.w3.org/2000/svg','svg')
  svg.setAttribute('viewBox','0 0 640 220');parent.append(svg)
  function draw(tag,attrs,label){
   const n=document.createElementNS(svg.namespaceURI,tag)
   for(const [key,val] of Object.entries(attrs))n.setAttribute(key,val)
   if(label)n.textContent=label
   svg.append(n);return n
  }
  const values=points.map(p=>p.averagePrice),min=Math.min(...values),max=Math.max(...values)
  const first=points[0].at,last=points.at(-1).at
  const xy=points.map(p=>[12+616*(p.at-first)/(last-first||1),min===max?105:178-140*(p.averagePrice-min)/(max-min)])
  for(const y of [38,108,178])draw('path',{d:'M12 '+y+'H628',stroke:'#424242'})
  draw('text',{x:12,y:18,fill:'white'},price(min)+' — '+price(max))
  draw('text',{x:12,y:210,fill:'#ccc'},time(first))
  draw('text',{x:628,y:210,fill:'#ccc','text-anchor':'end'},time(last))
  let d='M'+xy[0]
  xy.slice(1).forEach(([x,y],i)=>{
   const [a,b]=xy[i],m=(x+a)/2
   d+=' C'+m+' '+b+' '+m+' '+y+' '+x+' '+y
  })
  draw('path',{d,fill:'none',stroke:'#ff5083','stroke-width':3})
  const cursor=draw('circle',{r:5,fill:'white',stroke:'#ff5083','stroke-width':3})
  const hint=add(parent,'p')
  function show(i){
   cursor.setAttribute('cx',xy[i][0]);cursor.setAttribute('cy',xy[i][1])
   hint.textContent=time(points[i].at)+'  ·  '+price(values[i])
  }
  show(points.length-1)
  svg.onpointermove=e=>{
   const rect=svg.getBoundingClientRect(),x=(e.clientX-rect.left)*640/rect.width
   show(xy.reduce((best,p,i)=>Math.abs(p[0]-x)<Math.abs(xy[best][0]-x)?i:best,0))
  }
 }
 for(const [type,label] of Object.entries(types)){
  const group=['items','vehicles','clothes'].includes(type)?0:['houses','apartments','offices','warehouses'].includes(type)?1:2
  const btn=add(el('feedNav').children[group],'button',label);btn.dataset.type=type;btn.onclick=()=>load(type)
 }
 more.onclick=()=>{limit+=30;paint()}
 gov.onchange=gender.onchange=query.oninput=sort.onchange=()=>{limit=30;paint()}
 setInterval(()=>{if(data&&!el('external').hidden&&!view.open&&!document.hidden)load(kind)},180000)
 return {open:()=>load(kind),prices:resources,clear(){resourceSeq++;el("materialGrid").replaceChildren();version++;rows=[];view.close();body.replaceChildren();list.replaceChildren();sort.replaceChildren();query.value='';status.textContent=''}}
}
let auditSeq=0,auditDelay
async function auditView(before=0){
 const seq=++auditSeq,panel=el('auditRows'),more=el('auditMore')
 const params=new URLSearchParams({before,days:el('auditDays').value,type:el('auditType').value,q:el('auditSearch').value})
 more.hidden=true
 if(!before)panel.textContent='Загрузка…'
 try{
  const response=await fetch('/audit?'+params)
  if(!response.ok)throw Error()
  const info=await response.json()
  if(seq!==auditSeq||!data?.canIssue)return
  const grid=el('auditStats')
  grid.replaceChildren()
  const total=name=>info.totals.reduce((n,x)=>n+((name?x.action===name&&x.status===200:x.status>=400)?x.n:0),0)
  for(const [label,value] of Object.entries({'База SQLite':(info.size/1048576).toFixed(1)+' МБ','Профили':info.owners,'Сеансы':info.sessions,'Снимки работ':info.shots,'Визитка':total('Визитка'),'Кабинет':total('Открытие кабинета'),'По паролю':total('Вход по паролю'),'Через HUD':total('Вход через HUD'),'Ошибки':total()})){
   const box=add(grid,'div','','metric');add(box,'span',label);add(box,'b',String(value))
  }
  if(!before)panel.replaceChildren()
  if(!info.logs.length&&!before){panel.textContent='Нет событий за выбранный период';return}
  for(const a of info.logs.slice(0,100)){
   const line=add(panel,'details'),head=add(line,'summary')
   const failed=a.status>=400
   add(head,'time',new Date(a.at).toLocaleString('ru-RU'))
   add(head,'b',a.number?(failed?'Введён ':a.nick?a.nick+' · ':'')+'#'+a.number:'Гость')
   add(head,'span',a.action)
   add(head,'strong',failed?'Ошибка '+a.status:'Успешно',failed?'failed':'passed')
   if(a.ip){
    const location=add(head,'div','','auditLocation')
    const ip=add(location,'button',a.ip)
    ip.onclick=e=>{e.preventDefault();e.stopPropagation();ipHistory(a)}
    add(location,'span',[a.country,a.city].filter(Boolean).join(' · ')||'Геолокация недоступна')
   }
   const details=add(line,'div','','auditDetail')
   add(details,'span',a.agent+' · '+(a.device||'—'))
   add(details,'span','Способ входа · '+(a.via||'—'))
   add(details,'code',a.cookies||(a.hadCookie?'hud=----':'Нет cookie'))
   if(a.visitor){
    const link=add(details,'button','Сеанс браузера · '+a.visitor)
    link.onclick=()=>{el('auditSearch').value=a.visitor;el('auditType').value='';auditView()}
   }
  }
  more.hidden=info.logs.length<=100
  more.onclick=()=>auditView(info.logs[99].id)
 }catch{if(seq===auditSeq)panel.textContent='Журнал недоступен'}
}
el('refreshAudit').onclick=el('auditDays').onchange=el('auditType').onchange=()=>auditView()
el('auditSearch').oninput=()=>{clearTimeout(auditDelay);auditDelay=setTimeout(()=>auditView(),300)}
async function ipHistory(event){
 const dialog=el('ipDialog'),box=el('ipHistory')
 box.replaceChildren()
 add(box,'small','ПОДТВЕРЖДЁННЫЕ ВХОДЫ · 90 ДНЕЙ')
 add(box,'h2',event.ip)
 add(box,'p',[event.country,event.city].filter(Boolean).join(' · ')||'Местоположение неизвестно')
 const result=add(box,'div','Загрузка…')
 dialog.showModal();dialog.scrollTop=0
 try{
  const response=await fetch('/audit?ip='+encodeURIComponent(event.ip))
  if(!response.ok)throw Error()
  const {rows}=await response.json()
  if(!data?.canIssue)return
  const groups=new Map()
  for(const entry of rows){
   if(!groups.has(entry.number))groups.set(entry.number,[])
   groups.get(entry.number).push(entry)
  }
  result.textContent='Статиков · '+groups.size+'   /   Входов · '+rows.length
  if(!rows.length)add(result,'p','Подтверждённых входов с этого адреса пока нет.')
  for(const [number,entries] of groups){
   const section=add(result,'details'),summary=add(section,'summary')
   const latest=entries[0]
   add(summary,'b','#'+number+'  '+(latest.nick||''))
   add(summary,'span','Входов · '+entries.length)
   add(summary,'time','Последний · '+new Date(latest.at).toLocaleString('ru-RU'))
   section.open=groups.size===1
   for(const entry of entries){
    const row=add(section,'div','','observation')
    add(row,'time',new Date(entry.at).toLocaleString('ru-RU'))
    add(row,'span',entry.action+(entry.nick&&entry.nick!==latest.nick?' · '+entry.nick:''))
   }
  }
  add(result,'p','Один адрес может использоваться несколькими людьми. Время указано по вашему часовому поясу.')
 }catch{result.textContent='Не удалось загрузить историю входов.'}
}
