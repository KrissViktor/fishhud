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
function render(){
 const {owners,rows,now}=data
 const name=display
 const online=el('online'),board=el('board'),player=el('player')
 const selected=player.value
 online.replaceChildren();board.replaceChildren();player.replaceChildren(new Option('Все игроки',''))
 for(const o of owners){
  player.add(new Option(name(o.id),o.id))
  if(now-o.seen>35000)continue
  const card=add(online,'article')
  add(card,'strong',name(o.id));add(card,'em','●  '+o.job)
 }
 player.value=selected
 if(!online.children.length)add(online,'span','Нет активных игроков')
 for(const [key,title] of Object.entries(jobs)){
  if(key==="drive")continue
  const box=add(board,'article');add(box,'strong',title)
  const totals=new Map()
  for(const r of rows.filter(r=>r.job===key))totals.set(r.owner,(totals.get(r.owner)||0)+r.pay)
  let rank=0
  for(const [id,pay] of [...totals].sort((a,b)=>b[1]-a[1])){
   const line=add(box,'div','','line')
   add(line,'span',++rank);add(line,'strong',name(id));add(line,'b',money(pay))
  }
  if(!rank)add(box,'span','Пока нет записей')
 }
 for(const key of ['market','changes']){
  const box=el(key)
  box.replaceChildren()
  for(const p of (key==='market'?data.prices:data.changes)){
   const row=add(box,'div','','line')
   add(row,'strong',p.name)
   if(p.previous)add(row,'span',money(p.previous)+' →')
   add(row,'b',money(p.cents))
   add(row,'small',p.changed?new Date(p.changed).toLocaleString('ru-RU'):'Начальная цена')
  }
  if(!box.children.length)add(box,'span','Изменений не было')
 }
 historyRows()
}
function historyRows(){
 const root=el('history'),opened=[...root.querySelectorAll('details[open]')].map(e=>e.dataset.day)
 root.replaceChildren()
 const list=data.rows.filter(r=>['job','date','player'].every((k,i)=>!el(k).value||el(k).value===String([r.job,r.day,r.owner][i])))
 if(!list.length)add(root,'span','Записей нет')
 for(const [day,group] of Object.entries(Object.groupBy(list,r=>r.day))){
  const d=add(root,'details');d.dataset.day=day;d.open=opened.includes(day)
  const sessions=Object.groupBy(group,r=>[day,r.owner,r.job,r.sessionStart||'legacy'].join('/'))
  const known=Object.values(sessions).filter(rows=>rows[0].sessionStart).length
  const total=rows=>money(rows.reduce((sum,r)=>sum+r.pay,0))
  add(d,'summary',[day.split('-').reverse().join('.'),known?'Сессий: '+known:'','Записей: '+group.length,total(group)].filter(Boolean).join('   ·   '))
  for(const [key,rows] of Object.entries(sessions)){
   const first=rows.at(-1),last=rows[0]
   const s=add(d,'details');s.dataset.day=key;s.open=opened.includes(key)
   const title=first.sessionStart?'Сессия '+first.clock+' – '+last.clock:first.job==='fish'?'Без данных о сессии':'За день'
   const summary=add(s,'summary',[title,jobs[first.job],display(first.owner),'Записей: '+rows.length].join('   ·   '))
   if(first.job!=='drive')add(summary,'b','   ·   '+total(rows))
   for(const r of rows){
   const line=add(s,'div','','line')
   if(r.clock)add(line,'time',r.clock)
   add(line,'span',r.label);if(r.job!=='drive')add(line,'b',money(r.pay))
   if(r.shot)add(line,'button','Снимок').onclick=()=>{el('photo').src='/photo/'+r.owner+'/'+r.id;el('modal').showModal()}
   }
  }
 }
}
for(const k of ['job','date','player'])el(k).onchange=historyRows
el('reset').onclick=()=>{for(const k of ['job','date','player'])el(k).value='';historyRows()}
async function poll(){
 try{
  if(location.hash){
   const ticket=location.hash.slice(1);history.replaceState(null,'','/')
   if(!(await fetch('/login',{method:'POST',body:JSON.stringify({ticket})})).ok)throw Error()
  }
  data=await (await fetch('/data')).json();render()
  el('content').hidden=false;el('locked').hidden=true;el('status').textContent='●  Подключено'
 }catch{
  data=null;el('modal').close();el('photo').removeAttribute('src')
  for(const k of ['history','board','online','player','market','changes'])el(k).replaceChildren()
  el('content').hidden=true;el('locked').hidden=false;el('status').textContent='Нет доступа'
 }finally{setTimeout(poll,10000)}
}
poll()

