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
 el('accessTab').hidden=!data.canIssue
 if(!data.canIssue&&!el('access').hidden)showPage('work')
 const {owners,rows,now}=data
 const name=display
 const online=el('online'),board=el('board'),player=el('player')
 board.replaceChildren()
 if(!owners.some(o=>String(o.id)===player.value))player.value=''
 const live=o=>now-o.seen<=35000
 online.textContent='В сети '+owners.filter(live).length+' из '+owners.length
 for(const [key,title] of Object.entries(jobs)){
  if(key==="drive")continue
  const box=add(board,'article');add(box,'strong',title)
  const totals=new Map()
  for(const r of rows.filter(r=>r.job===key&&!r.fish?.released)){if(!totals.has(r.owner))totals.set(r.owner,[]);totals.get(r.owner).push(r)}
  let rank=0
  for(const [id,pay] of [...totals].sort((a,b)=>b[1].reduce((v,r)=>v+r.pay,0)-a[1].reduce((v,r)=>v+r.pay,0))){
   const line=add(box,'div','','line')
   add(line,'span',++rank);add(line,'strong',name(id));add(line,'b',total(pay))
  }
  if(!rank)add(box,'span','Пока нет записей')
 }
 for(const key of ['market','changes']){
  const box=el(key)
  box.replaceChildren()
  for(const p of (key==='market'?data.prices:data.changes)){
   const row=add(box,'div','','line')
   add(row,'strong',p.name)
   if(key==='market'){
    if(data.icons.includes(p.name)){
     const img=add(row,'img');img.alt=p.name;img.loading='lazy';img.src='/icon/'+encodeURIComponent(p.name)
    }else add(row,'small','Ожидаем снимок лавки','empty')
   }
   if(p.previous)add(row,'span',money(p.previous)+' →')
   add(row,'b',money(p.cents))
   add(row,'small',p.changed?new Date(p.changed).toLocaleString('ru-RU'):'Начальная цена')
  }
  if(!box.children.length)add(box,'span','Изменений не было')
 }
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
 if(offset)wrap.scrollLeft=offset
}
function historyRows(){
 const root=el('history'),opened=[...root.querySelectorAll('details[open]')].map(e=>e.dataset.day)
 const offsets=new Map([...root.querySelectorAll('.catch-scroll')].map(n=>[n.parentElement.dataset.day,n.scrollLeft]))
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
 metrics.push(job.value==='drive'?['Пробег',list.reduce((v,r)=>v+r.quantity,0).toFixed(2)+' км']:['Итого',total(list)])
 for(const [label,value] of metrics){
  const box=add(stats,'article');add(box,'span',label);add(box,'strong',String(value))
 }
 fitStats()
 if(!list.length)add(root,'span','Записей нет')
 for(const [day,group] of Object.entries(Object.groupBy(list,r=>r.day))){
  const d=add(root,'details');d.dataset.day=day;d.open=opened.includes(day)
  const sessions=Object.groupBy(group,r=>[day,r.owner,r.job,r.sessionStart||'legacy'].join('/'))
  const known=Object.values(sessions).filter(rows=>rows[0].sessionStart).length
  const dayTitle=add(d,'summary',[day.split('-').reverse().join('.'),known?'Сессий: '+known:'','Записей: '+group.length,total(group)].filter(Boolean).join('   ·   '))
  fishSummary(dayTitle,group)
  for(const [key,rows] of Object.entries(sessions)){
   const first=rows.at(-1),last=rows[0]
   const s=add(d,'details');s.dataset.day=key;s.open=opened.includes(key)
   const title=first.sessionStart?'Сессия '+first.clock+' – '+last.clock:first.job==='fish'?'Без данных о сессии':'За день'
   const summary=add(s,'summary',[title,jobs[first.job],display(first.owner),'Записей: '+rows.length].join('   ·   '))
   if(first.job!=='drive')add(summary,'b','   ·   '+total(rows))
   fishSummary(summary,rows)
   if(first.job==='fish'){
    const draw=()=>{if(s.open&&!s.querySelector('table'))catchTable(s,rows,offsets.get(key))}
    s.ontoggle=draw
    draw()
    continue
   }
   for(const r of rows){
   const line=add(s,'div','','line')
   if(r.clock)add(line,'time',r.clock)
   add(line,'span',r.label,'description')
   if(r.job!=='drive')add(line,'b',money(r.pay))
   shotButton(line,r)
   }
  }
 }
}
function filterPlayers(){
 const q=el('search').value.trim().toLowerCase()
 for(const b of document.querySelectorAll('.member'))b.parentElement.hidden=!!(q&&b.dataset.owner&&!display(+b.dataset.owner).toLowerCase().includes(q))
}
el('search').oninput=filterPlayers
const pages=document.querySelectorAll('#pages button')
function showPage(id){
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
el('issue').onsubmit=async e=>{
 e.preventDefault()
 const number=el('number').value.trim().replace(/^[#№]\s*/,'').replace(/^0+/,'')
 const code=el('installation').value.trim().toLowerCase()
 const kind=el('kind').value
 const result=el('result')
 if(!/^[1-9][0-9]{0,9}$/.test(number)||!/^[a-f0-9]{64}$/.test(code)){
  result.textContent='Проверьте статик и код установки из 64 символов.';return
 }
 if(!confirm(el('kind').selectedOptions[0].text+' · #'+number+' · ПК '+code.slice(0,12)+'?'))return
 const button=e.target.querySelector('button')
 button.disabled=true;result.textContent=''
 try{
  const res=await fetch('/issue',{method:'POST',headers:{'X-Static-Id':number,'X-Installation':code,'X-Access-Kind':kind}})
  if(!res.ok){
   const reason=await res.json().catch(()=>({}))
   result.textContent=reason.error==='taken'?'Статик уже занят. Для второго ПК выберите отдельное разрешение.':reason.error==='device'?'Этот ПК уже привязан.':res.status===404?'Профиль не найден.':'Не удалось выдать ключ. Проверьте права и код установки.'
   return
  }
  const link=document.createElement('a')
  link.download='site.txt';link.href=URL.createObjectURL(await res.blob());link.click()
  setTimeout(()=>URL.revokeObjectURL(link.href),30000)
  result.textContent='Ключ для #'+number+' создан. Проверьте загрузки браузера.'
  e.target.reset()
 }catch{result.textContent='Ошибка связи. Проверьте загрузки перед повторной выдачей.'}
 finally{button.disabled=false}
}
async function poll(){
 try{
  if(location.hash){
   const ticket=location.hash.slice(1);history.replaceState(null,'','/')
   if(!(await fetch('/login',{method:'POST',body:JSON.stringify({ticket})})).ok)throw Error()
  }
  const next=await (await fetch('/data')).json()
  if(next.viewer!==data?.viewer){
   el('player').value=next.viewer
   car=''
  }
  data=next
  render()
  el('content').hidden=false;el('locked').hidden=true;el('status').textContent='●  Подключено'
 }catch{
  data=null;el('player').value='';el('profile').textContent='История по дням';el('modal').close();el('photo').removeAttribute('src')
  for(const k of ['stats','members','tabs','cars','history','board','online','player','market','changes'])el(k).replaceChildren()
  el('content').hidden=true;el('locked').hidden=false;el('status').textContent='Нет доступа'
 }finally{setTimeout(poll,10000)}
}
poll()

