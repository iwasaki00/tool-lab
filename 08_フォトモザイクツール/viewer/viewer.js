import {Camera,curves} from './camera.js'
import {Compositor} from './gpu.js'
import {Monitor,profile} from './lab.js'
const $=s=>document.querySelector(s),canvas=$('canvas'),g=canvas.getContext('2d'),note=$('output')
const manifest=await fetch('manifest.json').then(r=>{if(!r.ok)throw Error();return r.json()}).catch(()=>{note.textContent='目録を読み込めません。接続と manifest.json を確認してください。';throw Error('manifest')})
const detail=!manifest.lazy&&manifest.detail?await fetch(manifest.detail).then(r=>r.json()).catch(()=>{note.textContent='高精細素材を利用できません';return {}}):{}
const works=new Map(manifest.works.map(w=>[w.id,w]))
const settings={start:.26,end:.93,back:.72,limit:22,mb:70}
const cache=new Map(),pending=new Map(),failed=new Map(),stack=[]
let needed=new Set(),errors=0,loadMs=0,transitionMs=0,bytes=0,mode=manifest.detail?3:0,dirty=true
let W,H,id,box,focus,active=null,fade=0,enterTime=0,journey=false,paused=false,route=null
let now=0,last=0,frames=0,fps=0,stamp=0,cost=0,selection=-1,next=null,phase='',direction=0
const clamp=x=>Math.min(1,Math.max(0,x)),smooth=x=>clamp(x)**2*(3-2*clamp(x))

const attempts=new Map(),blocked=new Set(),historyLimit=32
let spilled=0,lost=0,recordKey='mosaic3:'+manifest.start,seq=Date.now()+'-',loaded=0
const depth=()=>spilled+lost+stack.length
const monitor=new Monitor(),camera=new Camera()
let policy=profile(0,1),dpr=1,gpu=null,useGL=false,clip=null,lastUI=0,uiDirty=true
let playingBack=false,randomState=0
const levelsByCell=new Map()
const pref=$('#preset'),method=$('#method'),section=$('section'),debug=$('pre'),profileSelect=$('#profile')
const speedControl=$('footer input'),around=$('#around')
let cacheCap=policy.cache
const speed=()=>+speedControl.value
const random=()=>{
 if(!playingBack)return Math.random()
 return ((randomState=(Math.imul(randomState,1664525)+1013904223)>>>0)/4294967296)
}
function fallback(message){
 mode=manifest.detail?3:0;method.selectedIndex=mode
 useGL=false;dirty=uiDirty=true
 if(gpu)gpu.canvas.hidden=true
 canvas.style.opacity='1';note.textContent=message
}
function setMode(n){
 mode=n;method.selectedIndex=n
 if(n===4){
   try{
    if(!gpu)gpu=new Compositor(canvas,restored=>{
      if(restored){note.textContent='WebGL2 復帰。詳細設定で再選択できます';dirty=true}
      else fallback('WebGL2を失ったためCanvasに変更しました')
    })
    if(gpu.lost)throw Error()
   }catch{fallback('WebGL2を利用できないためCanvasで描画します')}
 }else if(gpu){gpu.purge();gpu.canvas.hidden=true;canvas.style.opacity='1'}
 dirty=uiDirty=true
}
function selectPolicy(){
 const next=profile(profileSelect.selectedIndex,quality)
 if(policy!==next){policy=next;resize()}
 cacheCap=Math.min(settings.limit,policy.cache)
}
function setClip(b){
 clip=b
 if(!useGL){
   g.save()
   if(b){g.beginPath();g.rect(b.x,b.y,b.w,b.h);g.clip()}
 }
}
function endClip(){if(!useGL)g.restore();clip=null}
function beginLayers(im,parent){
 monitor.layers=0;clip=null;useGL=mode===4&&gpu&&!gpu.lost
 if(useGL){
   gpu.begin(canvas,W,H,camera.angle,now,policy)
   if(!gpu.prepare(im,monitor)){dirty=true;return false}
   if(parent)gpu.prepare(parent,monitor)
   gpu.clear()
 }
 const opacity=useGL?'0':'1'
 if(canvas.style.opacity!==opacity)canvas.style.opacity=opacity
 if(gpu&&gpu.canvas.hidden===!!useGL)gpu.canvas.hidden=!useGL
 if(!useGL){
   g.setTransform(dpr,0,0,dpr,0,0);g.clearRect(0,0,W,H)
   if(camera.angle){g.translate(W/2,H/2);g.rotate(camera.angle);g.translate(-W/2,-H/2)}
 }
 return true
}
function visible(b){
 if(!camera.angle)return b.x<W&&b.y<H&&b.x+b.w>0&&b.y+b.h>0
 const co=Math.cos(camera.angle),si=Math.sin(camera.angle),x=b.x+b.w/2-W/2,y=b.y+b.h/2-H/2
 return Math.abs(co*x-si*y)*2<W+Math.abs(co)*b.w+Math.abs(si)*b.h&&Math.abs(si*x+co*y)*2<H+Math.abs(si)*b.w+Math.abs(co)*b.h
}
function draw(im,b,alpha=1,c=null,mix=0){
 if(!im||alpha<=0||!visible(b))return
 const t=performance.now()
 if(useGL){
   if(!gpu.prepare(im,monitor)){dirty=true;return}
   gpu.layer(im,b,alpha,clip,c,mix)
 }else{
   // Restrict very large magnification to the visible source region.
   const extra=camera.angle?Math.hypot(W,H):2
   let l=Math.max(b.x,-extra),r=Math.min(b.x+b.w,W+extra),top=Math.max(b.y,-extra),bottom=Math.min(b.y+b.h,H+extra)
   if(r<=l||bottom<=top)return
   g.globalAlpha=mix>=1?0:alpha*(1-mix)/Math.max(1e-7,1-alpha*mix)
   if(b.w>W*3||b.h>H*3)g.drawImage(im,(l-b.x)/b.w*im.width,(top-b.y)/b.h*im.height,(r-l)/b.w*im.width,(bottom-top)/b.h*im.height,l,top,r-l,bottom-top)
   else g.drawImage(im,b.x,b.y,b.w,b.h)
   if(c&&mix>0){
     const fill=performance.now()
     g.fillStyle='#'+c.TintRGB.toString(16).padStart(6,'0');g.globalAlpha=alpha*mix;g.fillRect(l,top,r-l,bottom-top)
     monitor.add('tint',performance.now()-fill)
   }
   g.globalAlpha=1
 }
 monitor.layers++;monitor.add('draw',performance.now()-t)
}
function cover(c,map,b,dt,distance=0){
 if(!visible(b))return
 const key=(c.DetailId||c.MaterialId)+'-'+map.layout.BackgroundRGB.toString(16).toUpperCase().padStart(6,'0')+'-'+(map.layout.CropMode==='contain'?1:0)
 const levels=map.levels?.[key]||detail[key]
 if(!levels?.length)return
 const size=Math.max(b.w,b.h)*dpr
 const basePx=works.get(id).width/map.layout.Columns
 const opacity=smooth((size/basePx-1)/1.45)*Math.max(.1,1-distance*.58)
 if(opacity<=0)return
 const maximum=Math.min(policy.max,[128,512,2048][quality],distance>0?512:2048)
 const desired=size*(distance?Math.max(.35,.8-distance*.35):1.05+Math.min(.42,Math.abs(camera.velocity)*.08))
 let best
 for(const a of levels){
   if(a.px>maximum||a.px<=basePx||a.px*a.px*4>settings.mb*1048576/4||blocked.has(a.src))continue
   best=a;if(a.px>=desired)break
 }
 if(!best)return
 let h=levelsByCell.get(c)
 if(!h){h={cur:null,prior:null,f:0};levelsByCell.set(c,h)}
 h.tick=now
 const image=resource(best.src)
 if(image&&h.cur!==best&&(!useGL||gpu.prepare(image,monitor))){
    h.prior=h.cur;h.cur=best;h.f=0
 }else if(image&&h.cur!==best)dirty=true
 if(!h.cur)return
 const current=resource(h.cur.src)
 if(!current)return
 h.f=clamp(h.f+dt/(distance?260:155))
 const k=smooth(h.f)
 if(h.f<1){
    if(h.prior)draw(resource(h.prior.src),b,opacity*(1-k)/Math.max(.000001,1-opacity*k),c,c.DetailId?0:c.TintPercent/100)
    dirty=true
 }else h.prior=null
 draw(current,b,opacity*k,c,c.DetailId?0:c.TintPercent/100)
 if(!distance)displayPx=h.cur.px
}
function ring(m,map,dt){
 const n=around.checked?Math.min(policy.ring,quality===0?1:quality===1?5:12):0
 if(!n||box.w/works.get(id).width*dpr<=1.02||selection<0)return
 const list=[],row=Math.floor(selection/m.Columns),col=selection%m.Columns
 for(let y=Math.max(0,row-2);y<=Math.min(m.Rows-1,row+2);y++){
   for(let x=Math.max(0,col-2);x<=Math.min(m.Columns-1,col+2);x++){
    const i=y*m.Columns+x
    if(i===selection)continue
    const c=m.Cells[i],b=rect(box,cellRect(c))
    if(!visible(b))continue
    const dx=b.x+b.w/2-focus.x,dy=b.y+b.h/2-focus.y
    const distance=Math.hypot(dx,dy)/Math.max(b.w,b.h)
    const along=(dx*camera.vx+dy*camera.vy)/Math.max(1,Math.hypot(dx,dy)*camera.speed)
    list.push({c,b,distance,rank:distance+.38*along})
   }
 }
 list.sort((a,b)=>a.rank-b.rank)
 for(let i=0;i<Math.min(n,list.length);i++){
   const v=list[i]
   if(needed.size>=cacheCap-1)break
   cover(v.c,map,v.b,dt,v.distance*.48)
 }
}
function travel(dt,m){
 const p=pref.value
 if(p==='FREE CAMERA'){
   if(keys.size)freeStep(dt)
   return
 }
 if(p==='BOOMERANG'&&depth()>=tune.turnEvery)camera.returning=true
 if(camera.returning&&camera.rewind){
   const saved=camera.rewind,src=works.get(id)
   saved.t=Math.max(0,saved.t-dt*speed()*(tune.lowMotion?.55:1))
   route={c:m.Cells[saved.cell],from:saved.from,t:saved.t}
   box=camera.advance({route,dt:0,w:W,h:H,preset:p,speed:speed(),tune,base:base(id),aspect:src.width/src.height,ready:true,end:settings.end,depth:depth()})
   direction=-1;focus={x:W/2,y:H/2}
   if(saved.t<=0){camera.rewind=route=null;if(!stack.length)camera.returning=false}
   return
 }
 if(camera.returning){
   if(!stack.length&&camera.reverse?.elapsed>=2400){camera.returning=false;camera.rewind=null;camera.reverse=null;route=null;return}
   const parent=stack.at(-1)
   box=camera.retreat({dt,box,parent,w:W,h:H,speed:speed()*(tune.lowMotion?.55:1),base:base(parent?.id||id)})
   direction=-1;focus={x:W/2,y:H/2}
   return
 }
 if(route&&!available(route.c.NextWorkId))route=null
 if(!route){
   const c=choose(m)
   if(!c){stop();note.textContent=routes.value==='COMPLETE TOUR'?$('#tour').textContent:'現在の作品から移動できる候補がありません';return}
   route={c,t:0,from:{...box}}
 }
 const w=works.get(route.c.NextWorkId)
 const nextMap=resource(w.map),im=resource(w.image)
 const start=performance.now()
 const src=works.get(id)
 box=camera.advance({route,dt,w:W,h:H,preset:p,speed:speed(),tune,base:base(id),aspect:src.width/src.height,ready:!!(im&&nextMap),end:settings.end,depth:depth()})
 monitor.add('scale',performance.now()-start)
 focus={x:W/2,y:H/2};direction=1
}
function readRecord(){
  try{const a=JSON.parse(localStorage.getItem(recordKey));if(a?.visits)return a}catch{}
  return {visits:{},total:0,peak:0,ms:0,recent:[]}
}
let record=readRecord()
function journeyLog(){return {start:manifest.start,visits:record.autoVisits||{},paths:Object.keys(record.autoPaths||{}).length}}
$('#journeyLog').onclick=()=>{
 const url=URL.createObjectURL(new Blob([JSON.stringify(journeyLog())],{type:'application/json'}))
 const a=document.createElement('a');a.href=url;a.download='journey-'+manifest.start+'.json';a.click();setTimeout(()=>URL.revokeObjectURL(url),1000)
}
function saveRecord(){const t=performance.now();try{localStorage.setItem(recordKey,JSON.stringify(record))}catch{note.textContent='記録はこのタブ内のみ保持されます'}monitor.add('history',performance.now()-t)}
function visit(k,advance){
  discovery9.visit(k,advance)
  record.visits[k]=(record.visits[k]||0)+1
  ;(record.lastVisit??={})[k]=Date.now();tourStatus()
  if(advance)record.total++
  record.peak=Math.max(record.peak,depth())
  record.recent=[...record.recent.slice(-19),k]
  saveRecord()
}
function pushFrame(p){
  stack.push(p)
  if(stack.length>historyLimit){
    const old=stack.shift()
    try{sessionStorage.setItem(recordKey+seq+spilled,JSON.stringify(old));spilled++}
    catch{dropArchive();lost++;note.textContent='履歴上限。階層 '+lost+' より前は復元できません'}
  }
}
function refill(){
  if(stack.length>=8||!spilled)return
  try{
    while(spilled&&stack.length<16){
      const k=recordKey+seq+(spilled-1),frame=JSON.parse(sessionStorage.getItem(k))
      if(!frame)throw Error()
      stack.unshift(frame);sessionStorage.removeItem(k);spilled--
    }
  }catch{dropArchive();note.textContent='階層 '+lost+' より前は復元できません'}
}
function dropArchive(){
  lost+=spilled
  try{while(spilled)sessionStorage.removeItem(recordKey+seq+(--spilled))}catch{spilled=0}
}
let idleAt=0,lastSaved=0
function wake(){if(document.body.classList.contains('quiet'))document.body.classList.remove('quiet');idleAt=performance.now()}
function quiet(){document.body.classList.add('quiet');$('section').hidden=true}
document.addEventListener('pointermove',wake)
document.addEventListener('keydown',wake)
document.addEventListener('pointerdown',e=>{
  if(document.body.classList.contains('quiet')&&e.target===canvas){wake();return}
  wake()
},true)
$('#view').onclick=quiet
$('#prefs').onclick=()=>{$('section').hidden=false;dirty=uiDirty=true;showStats()}
$('#dismiss').onclick=()=>$('section').hidden=true
$('#names').onchange=e=>$('#title').hidden=!e.target.checked
$('#depth').onchange=e=>$('#level').hidden=!e.target.checked
$('#clear').onclick=()=>{if(confirm('探索記録を消去しますか？')){
  record={visits:{},total:0,peak:0,ms:0,recent:[]};reset();visit(id,false);showStats()
}}
function showStats(){
  const known=Object.keys(record.visits).filter(k=>works.has(k))
  $('#stats').textContent='累計 '+record.total+' 階層　最大 '+record.peak+' 階層\n探索 '+Math.floor(record.ms/1000)+' 秒\n発見 '+known.length+'/'+works.size+' ('+(100*known.length/works.size).toFixed(1)+'%)　未発見 '+(works.size-known.length)+'\n最近 '+record.recent.slice(-6).map(k=>works.get(k)?.name).join(' → ')+'\n'+known.map(k=>works.get(k).name+' '+record.visits[k]+'回').join(' / ')
}
const performanceLog={hist:new Uint32Array(2001),sum:0,count:0,max:0,stops:0,p95:0,drift:0,scaleDelta:0}
let quality=1,loadAvg=0,nextCheck=0,good=0,frameAvg=16,frameCost=0,displayPx=0,hd=null
const tune={curve:4,rotate:false,lowMotion:false,spin:6,panoramas:3,turnEvery:3,accel:1,decel:1,pan:1,center:1,dwell:0,still:0,random:1,novel:1,recent:5}
Object.assign(settings,{period:2000,cool:5000,slow:29,fast:20})
function fields(dest,obj,list){
  for(const [k,label,min,max,step] of list){
    const l=document.createElement('label'),n=document.createElement('input')
    l.textContent=label;n.type='number';Object.assign(n,{min,max,step,value:obj[k]})
    n.onchange=()=>{obj[k]=Math.max(min,Math.min(max,Number(n.value)));n.value=obj[k];dirty=true}
    l.append(n);$(dest).append(l)
  }
}
fields('#params',settings,[['start','移行開始',.1,.5,.01],['end','移行完了',.8,1.4,.01],['back','逆方向',.5,.79,.01],['mb','画像予算 MiB',18,200,1],['limit','キャッシュ件数',10,64,1],['period','判定間隔 ms',500,8000,100],['cool','変更後の待機 ms',1000,15000,100],['slow','品質低下 ms',24,80,1],['fast','品質向上 ms',16,23,1]])
fields('#tuning',tune,[['spin','回転 °/秒',-36,36,.5],['panoramas','全景の間隔（階層）',1,20,1],['turnEvery','折り返す階層',1,100,1],['accel','加速',.5,2,.1],['decel','減速',.5,2,.1],['pan','視点速度',.5,2,.1],['center','中央への速度',.5,2,.1],['dwell','滞在 ms',0,5000,100],['still','静止 ms',0,5000,100],['random','ランダム性',0,4,.1],['novel','未発見の優先度',0,5,.1],['recent','再訪回避件数',0,18,1]])
$('#quality').onchange=()=>{dirty=true;nextCheck=now+settings.cool}
function tickStats(ms){
  const a=performanceLog
  a.sum+=ms;a.count++;a.max=Math.max(a.max,ms);if(ms>100)a.stops++
  a.hist[Math.min(2000,Math.round(ms*10))]++
  if(a.count%30===0){
    let n=Math.ceil(a.count*.95),i=0
    while(i<2000&&(n-=a.hist[i])>0)i++
    a.p95=i/10
  }
  frameAvg=.95*frameAvg+.05*ms;frameCost=.95*frameCost+.05*cost
  const manual=$('#quality').selectedIndex
  if(manual){quality=manual-1;return}
  if(now<nextCheck)return
  nextCheck=now+settings.period
  const fraction=bytes/1048576/settings.mb
  const bad=frameAvg>settings.slow||frameCost>12||fraction>.93||loadAvg>650
  const healthy=frameAvg<settings.fast&&frameCost<6&&fraction<.7&&loadAvg<200
  good=healthy?good+1:0
  const q=Math.max(0,Math.min(2,quality+(bad?-1:good>=2?1:0)))
  if(q!==quality){quality=q;good=0;nextCheck=now+settings.cool}
}
function available(k){
  const w=works.get(k)
  return w&&!blocked.has(w.map)&&!blocked.has(w.image)
}
const routes=$('#routes'),selfRate=$('#selfRate')
const incoming=new Map([...works.keys()].map(k=>[k,[]])),reachable=new Set([manifest.start])
for(const [k,to] of Object.entries(manifest.edges||{}))for(const dst of to)incoming.get(dst)?.push(k)
for(const key of reachable)for(const dest of manifest.edges?.[key]||[])if(works.has(dest))reachable.add(dest)
function route7(items,style){
 const visits=k=>record.visits[k]||0
 const unseen=[...reachable].filter(k=>!visits(k)&&available(k))
 const complete=style==='COMPLETE TOUR'
 if(complete&&!unseen.length){
   $('#tour').textContent='到達可能な '+reachable.size+' 作品を発見しました'
   if(!$('#continue').checked)return null
 }
 const fresh=unseen.filter(k=>works.get(k).fresh)
 const goals=style==='GROWING WORLD'&&fresh.length?fresh:unseen
 if(goals.length&&['DISCOVERY','COMPLETE TOUR','GROWING WORLD'].includes(style)){
   const dist=new Map(goals.map(k=>[k,0])),queue=goals.slice()
   for(const k of queue)for(const prev of incoming.get(k)||[])if(!dist.has(prev)&&available(prev)){
     queue.push(prev);dist.set(prev,dist.get(k)+1)
   }
   const shortest=Math.min(...items.map(c=>dist.get(c.NextWorkId)??Infinity))
   if(Number.isFinite(shortest))items=items.filter(c=>dist.get(c.NextWorkId)===shortest)
   else if(complete){$('#tour').textContent='現在地から未訪問作品への経路なし。開始位置に戻ってください';return null}
 }
 const different=items.filter(c=>c.NextWorkId!==id)
 if(different.length&&Math.random()*100>=Number(selfRate.value))items=different
 const recent=record.recent.slice(-8),loop=recent.length>=4&&new Set(recent).size<=2
 let best=-Infinity,winner
 for(const c of items){
    const k=c.NextWorkId,n=visits(k)
    const age=Math.min(60,(Date.now()-(record.lastVisit?.[k]||0))/1000)
    const cost=Math.abs(c.X+c.Width/2-.5)+Math.abs(c.Y+c.Height/2-.5)
    let score=Math.random()
    if(style!=='RANDOM')score+=(!n?4:0)-Math.log1p(n)+age/120-cost*.5-(recent.includes(k)?style==='NO REPEAT'?12:2:0)
    if(style==='DEEP EXPLORER')score+=Math.log1p(manifest.edges?.[k]?.length||0)
    if(loop&&recent.includes(k))score-=6
    if(score>best){best=score;winner=c}
 }
 return winner
}
function tourStatus(){
 const seen=[...reachable].filter(k=>record.visits[k]).length
 $('#tour').textContent=(seen===reachable.size?'達成　':'')+seen+'/'+reachable.size+' 作品　到達不能 '+(works.size-reachable.size)+' 件（開始点からのリンク経路なし）'
}
routes.onchange=()=>{route=null;playingBack=false;tourStatus()}
function choose(m){
  const preset=$('#preset').value
  let items=m.Cells.filter(c=>available(c.NextWorkId))
  if(!items.length)return null
  if(routes.value!=="演出に従う")return route7(items,routes.value)
  if(playingBack)return items[Math.floor(random()*items.length)]
  const recent=record.recent.slice(-Math.max(1,tune.recent)),loop=recent.length>=4&&new Set(recent).size<=2
  const all=[...works.keys()].every(k=>record.visits[k])
  if(preset==='DISCOVERY'&&all&&!$('#continue').checked)return null
  if(preset==='DISCOVERY'&&!all&&manifest.edges){
    const dist=new Map(),queue=[...works.keys()].filter(k=>!record.visits[k]&&available(k))
    for(const k of queue)dist.set(k,0)
    for(const k of queue)for(const [src,to] of Object.entries(manifest.edges))if(!dist.has(src)&&available(src)&&to.includes(k)){
      dist.set(src,dist.get(k)+1);queue.push(src)
    }
    const d=Math.min(...items.map(c=>dist.get(c.NextWorkId)??Infinity))
    if(isFinite(d))items=items.filter(c=>dist.get(c.NextWorkId)===d)
  }
  let winner,maximum=-Infinity
  for(const c of items){
    const k=c.NextWorkId,n=record.visits[k]||0
    const score=Math.random()*tune.random+(preset==='RANDOM'?0:(!n?tune.novel*(preset==='DISCOVERY'?8:.6):0)-(tune.recent&&recent.includes(k)?2:0)-(preset==='ENDLESS'?Math.log1p(n)*.5:0))-(loop&&recent.includes(k)?5:0)
    if(score>maximum){winner=c;maximum=score}
  }
  return winner
}

function resource(url){
  needed.add(url)
  if(cache.has(url)){
    const v=cache.get(url);cache.delete(url);cache.set(url,v);return v.data
  }
  if(blocked.has(url)||pending.has(url)||failed.get(url)>performance.now())return
  if(pending.size>=policy.requests)return
  const ctrl=new AbortController(), t=performance.now()
  pending.set(url,ctrl);const timeout=setTimeout(()=>ctrl.abort('timeout'),12000)
  ;(async()=>{
    let data,size=0
    try{
      const r=await fetch(url,{signal:ctrl.signal})
      if(!r.ok)throw Error(url)
      if(url.endsWith('.json')){data=await r.json();size=Number(r.headers.get('content-length')||0)*2}
      else{
        const blob=await r.blob(),fetched=performance.now()
        monitor.add('fetch',fetched-t)
        if(window.createImageBitmap)data=await createImageBitmap(blob)
        else{
          data=new Image();data.src=URL.createObjectURL(blob)
          try{await data.decode()}finally{URL.revokeObjectURL(data.src)}
        }
        monitor.add('decode',performance.now()-fetched);size=data.width*data.height*4
      }
      if(ctrl.signal.aborted){data?.close?.();return}
      cache.set(url,{data,size});bytes+=size;loadMs=performance.now()-t;loaded++;loadAvg=.8*loadAvg+.2*loadMs;attempts.delete(url);failed.delete(url)
      if(!failed.size&&note.textContent.startsWith('読み込みを再試行'))note.textContent=''
    }catch(e){
      if(!ctrl.signal.aborted||ctrl.signal.reason==='timeout'){
        const count=(attempts.get(url)||0)+1;attempts.set(url,count);errors++
        if(count>=3){blocked.add(url);note.textContent='読み込めないデータをスキップします'}
        else{failed.set(url,performance.now()+count*600);note.textContent='読み込みを再試行します';setTimeout(()=>dirty=true,count*600+50)}
      }
    }finally{clearTimeout(timeout);pending.delete(url);dirty=true}
  })()
}
function trim(){
  for(const [k,c] of pending)if(!needed.has(k))c.abort()
  for(const [k,v] of cache){
    if(cache.size<=cacheCap&&bytes<=settings.mb*1048576)break
    if(needed.has(k))continue
    gpu?.release(v.data);v.data.close?.();cache.delete(k);bytes-=v.size
  }
}
function rect(parent,r){return {x:parent.x+r.x*parent.w,y:parent.y+r.y*parent.h,w:parent.w*r.w,h:parent.h*r.h}}
function inverse(child,r){
  const w=child.w/r.w,h=child.h/r.h
  return {x:child.x-w*r.x,y:child.y-h*r.y,w,h}
}
const cellRect=c=>({x:c.X,y:c.Y,w:c.Width,h:c.Height})
function geometry(c,map){
  let [x,y,w,h]=c.Crop
  if(map.layout.CropMode==='contain'){
    const a=map.shapes[c.MaterialId]||1
    const u=Math.min(1,a),v=Math.min(1,1/a)
    return rect(cellRect(c),{x:(1-u)/2,y:(1-v)/2,w:u,h:v})
  }
  return rect(cellRect(c),{x:-x/w,y:-y/h,w:1/w,h:1/h})
}
function base(key){
  const w=works.get(key),s=Math.min(W/w.width,H/w.height)
  return {x:(W-w.width*s)/2,y:(H-w.height*s)/2,w:w.width*s,h:w.height*s}
}
function resize(){
  let oldW=W,oldH=H,w=canvas.clientWidth,h=canvas.clientHeight,d=Math.min(devicePixelRatio,policy.dpr);dpr=d
  if(box){const s=Math.min(w/W,h/H);box={x:w/2+(box.x-W/2)*s,y:h/2+(box.y-H/2)*s,w:box.w*s,h:box.h*s}}
  W=w;H=h;canvas.width=w*d;canvas.height=h*d;g.setTransform(d,0,0,d,0,0)
  if(w!==oldW||h!==oldH)route=null;focus={x:W/2,y:H/2};dirty=true
}
function stop(){play8=false;playingBack=camera.returning=false;camera.reverse=camera.rewind=null;camera.spin=0;journey=paused=false;route=null;$('#auto').textContent='▶ AUTO JOURNEY'}
function reset(){
  stop();camera.reset();camera.angle=+$("#angle").value*Math.PI/180;dropArchive();lost=0;id=manifest.start;stack.length=0;box=base(id);focus={x:W/2,y:H/2}
  active=null;fade=direction=0;dirty=true
}
function zoom(f,x,y,nx=x,ny=y){
  const a=camera.point(x,y,W,H),b=camera.point(nx,ny,W,H)
  x=a.x;y=a.y;nx=b.x;ny=b.y
  const min=stack.length?base(id).w*.05:base(id).w*.45
  if(!stack.length&&lost&&f<1)note.textContent='階層 '+lost+' より前は復元できません'
  f=Math.max(min/box.w,Math.min(f,Math.max(1,base(id).w*5000/box.w)))
  // Match the crop exactly at entry, then restore the native aspect over one octave.
  // Both directions evaluate the same curve at the old and new widths.
  const parent=stack.at(-1),w=works.get(id)
  let fy=f
  if(parent&&parent.entry){
    const boundary=parent.entry*Math.min(W,H)
    const blend=width=>smooth(Math.log2(width/boundary))
    const delta=blend(box.w*f)-blend(box.w)
    fy*=Math.pow(parent.aspect*w.height/w.width,delta)
  }
  box={x:nx+(box.x-x)*f,y:ny+(box.y-y)*fy,w:box.w*f,h:box.h*fy}
  focus={x:nx,y:ny};if(f!==1)direction=Math.sign(f-1);dirty=true
}
function pop(){
  const p=stack.pop();if(!p)return
  capture8('return',true)
  camera.reverse=null;box=inverse(box,p.rel);id=p.id;visit(id,false);refill();active=p.cell;fade=1;direction=-1;route=null;dirty=true
}
function back(){
  stop();if(!stack.length){reset();discovery9.visit(id,false);return}
  let p=stack.at(-1);pop();box=p.before;focus=p.focus;fade=0;active=null;direction=0
}
function extras(w,m){
  if(!mode||mode>=3)return
  if(mode===1){
    for(let y=0;y<w.height;y+=256)for(let x=0;x<w.width;x+=256){
      const b=rect(box,{x:x/w.width,y:y/w.height,w:Math.min(256,w.width-x)/w.width,h:Math.min(256,w.height-y)/w.height})
      if(!visible(b))continue
      const tile=resource(w.id+'-'+x/256+'-'+y/256+'.jpg')
      if(tile)draw(tile,b)
    }
  }else if(box.w/m.layout.Columns>28){
    for(const c of m.layout.Cells){
      const b=rect(box,cellRect(c))
      if(!visible(b))continue
      const url=m.direct[c.MaterialId]
      if(!url||(!needed.has(url+'.png')&&needed.size>=settings.limit-5))continue
      const im=resource(url+'.png')
      if(im){draw(im,b,1,c,c.DetailId?0:c.TintPercent/100)}
    }
  }
}
function hit(m){
  const x=Math.floor((focus.x-box.x)/box.w*m.Columns),y=Math.floor((focus.y-box.y)/box.h*m.Rows)
  return x<0||y<0||x>=m.Columns||y>=m.Rows?-1:y*m.Columns+x
}
function ratio(b){return Math.min(b.w/W,b.h/H)}
function render(dt){
  needed.clear();displayPx=0
  let parent=stack.at(-1)
  if(parent&&!camera.rewind&&direction<0&&ratio(rect(inverse(box,parent.rel),parent.tile))<settings.back){
    const pw=works.get(parent.id)
    if(resource(pw.image)&&resource(pw.map)){pop();parent=stack.at(-1)}
    else{resource(pw.map);dirty=true}
  }
  if(journey&&!paused&&pref.value==='BOOMERANG'&&depth()>=tune.turnEvery)camera.returning=true
  if(journey&&!paused&&camera.returning&&!camera.rewind&&parent?.path){
    const pw=works.get(parent.id)
    if(!resource(pw.image)||!resource(pw.map)){dirty=true;return}
    camera.rewind=parent.path
    pop();parent=stack.at(-1)
  }
  const w=works.get(id),map=resource(w.map),im=resource(mode===1?w.preview:w.image)
  if(!map||!im){phase='読込中';if(!available(id)){stop();note.textContent='読み込み失敗。初期位置に戻るか再読み込みしてください'}return}
  const m=map.layout
  const old=box,ts=performance.now()
  if(journey&&!paused){camera.updateSpin(dt,pref.value,tune);travel(dt,m)}
  camera.sample(box,old,W,H,dt,depth(),base(id).w)
  monitor.add('coords',performance.now()-ts)
  const prev=parent?inverse(box,parent.rel):null
  let region=null,backdrop=null
  if(parent){
    const pb=rect(prev,parent.tile),pad=smooth((ratio(pb)-settings.end)/.5)*Math.max(W,H)
    region={x:pb.x-pad,y:pb.y-pad,w:pb.w+2*pad,h:pb.h+2*pad}
    const covers=b=>b.x<=0&&b.y<=0&&b.x+b.w>=W&&b.y+b.h>=H
    resource(works.get(parent.id).map)
    if(camera.angle||!covers(region)||!covers(box)||direction<0)backdrop=resource(works.get(parent.id).image)
  }
  if(!beginLayers(im,backdrop))return
  if(backdrop)draw(backdrop,prev)
  setClip(region)
  draw(im,box);extras(w,map)
  selection=hit(m)
  const c=m.Cells[selection],child=works.get(c?.NextWorkId)
  next=child?.id;phase='閲覧'
  if(mode>=3&&c){
    cover(c,map,rect(box,cellRect(c)),dt)
    if(child&&(journey||box.w*c.Width>W*.065)){
      const a=resource(child.image);resource(child.map)
      if(a&&useGL)gpu.prepare(a,monitor)
    }
    ring(m,map,dt)
  }
  endClip()
  for(const [k,h] of levelsByCell)if(h.tick!==now)levelsByCell.delete(k)
  if(active!==selection){active=selection;fade=0;enterTime=now}
  if(child&&(!journey||!route||route.c===c)){
    const tile=cellRect(c),b=rect(box,tile),r=ratio(b)
    const manual=child.target!==c.MaterialId
    const projected=rect(box,geometry(c,map))
    const inside=focus.x>=projected.x&&focus.x<=projected.x+projected.w&&focus.y>=projected.y&&focus.y<=projected.y+projected.h
    if((r>.065||journey)&&inside){
      const ci=resource(child.image),cm=resource(child.map)
      if(!ci||!cm||(useGL&&!gpu.prepare(ci,monitor))){phase='先読み';enterTime=now}
      else{
        const rel=geometry(c,map),cb=rect(box,rel)
        const start=manual?settings.start+.18:settings.start
        const target=smooth((r-start)/(settings.end-start))
        if(!target)enterTime=now
        fade=mode>=3?Math.max(fade-dt/155,Math.min(target,fade+dt/155)):Math.min(target,fade+dt/220)
        if(fade!==target)dirty=true
        if(fade>0){
          phase=manual?'手動リンク':'重ね合わせ'
          setClip(b);draw(ci,cb,fade,c,c.TintPercent/100*(1-(mode>=3?smooth(fade):fade)));endClip()
          if(fade>=1&&direction>0&&r>=settings.end&&(!journey||!paused)){
            capture8('link',true);const crossing=performance.now();camera.cross();pushFrame({id,path:pref.value==='BOOMERANG'&&route?{from:route.from,t:route.t,cell:selection}:null,cell:selection,tile,rel,crop:c.Crop,before:{...box},focus:{...focus},scale:box.w/base(id).w,fade,entry:cb.w/Math.min(W,H),aspect:cb.w/cb.h})
            const un=inverse(cb,rel)
            performanceLog.drift=Math.hypot(un.x-box.x,un.y-box.y)
            performanceLog.scaleDelta=Math.abs(un.w/box.w-1)
            if(journey){
              const counts=record.autoVisits??={},pairs=record.autoPaths??={}
              counts[child.id]=(counts[child.id]||0)+1
              pairs[id+'-'+child.id]=1
            }
            box=cb;id=child.id;visit(id,true);transitionMs=now-enterTime;active=null;route=null;fade=0;dirty=true;phase='移行';monitor.add('transition',performance.now()-crossing);monitor.add('fade',transitionMs)
          }
        }
      }
    }else fade=0
  }else fade=0
  const start=performance.now();trim();monitor.add("cache",performance.now()-start)
}

function metrics(){
  const a=performanceLog,visits=Object.values(record.visits)
  return {id,depth:depth(),quality:['LOW','STANDARD','HIGH'][quality],displayPx,loaded,pending:pending.size,drift:a.drift,scaleDelta:a.scaleDelta,avgFPS:1000*a.count/a.sum,p95:a.p95,maxFrame:a.max,stops:a.stops,history:stack.length,spilled,lost,found:visits.length,share:Math.max(0,...visits)/Math.max(1,visits.reduce((a,b)=>a+b,0)),tile:selection,next,zoom:box.w/base(id).w,fps,cost,cache:cache.size,mb:bytes/1048576,loadMs,transitionMs,phase,fade,mode,errors,box,journey}
}

let recording8=false,hold8=false,play8=false,zero8=0,pause8=0,last8=-1,track8=[],next8=0,settings8={}
const status8=msg=>$('#status8').textContent=msg
function capture8(action='',force=false){
 if(!recording8||hold8||!box)return
 const t=(performance.now()-zero8)/1000,prior=track8.at(-1)
 if(!force&&t-last8<.10&&prior?.id===id)return
 const k={id,t:+t.toFixed(4),x:(W/2-box.x)/box.w,y:(H/2-box.y)/box.h,z:box.w/base(id).w,r:camera.angle,tile:selection,depth:depth(),aspect:box.w/box.h,action}
 if(!force&&prior&&prior.id===id&&Math.max(...['x','y','z','r'].map(p=>Math.abs(k[p]-prior[p])))<1e-6&&t-last8<1)return
 if(prior&&!action)k.action=prior.id!==id?(prior.depth>k.depth?'back':'enter'):prior.r!==k.r?'rotate':prior.z!==k.z?'zoom':'pan'
 track8.push(k);last8=t
 status8('記録中 '+t.toFixed(1)+' 秒　'+track8.length+' 点')
 if(track8.length>=36000)end8()
}
function end8(){
 if(recording8&&!hold8&&track8.length<36000)capture8('end',true)
 recording8=hold8=play8=false;$('#pause8').textContent='一時停止'
 status8('停止　'+track8.length+' 点')
}
function log8(){return {version:8,start:manifest.start,stamp:manifest.movieStamp||'',...settings8,keys:track8}}
$('#record8').onclick=()=>{
 if(track8.length&&!confirm('現在の記録をクリアして新しく記録しますか？'))return
 play8=hold8=false;recording8=true;track8=[];last8=-1;zero8=performance.now()
 settings8={mode:pref.value,route:routes.value,speed:speed(),selfRate:+selfRate.value}
 capture8('start',true)
}
$('#pause8').onclick=()=>{
 if(!recording8&&!play8)return
 if(!hold8){capture8('pause',true);pause8=performance.now()}
 else zero8+=performance.now()-pause8
 hold8=!hold8;$('#pause8').textContent=hold8?'再開':'一時停止'
 if(hold8)status8('一時停止中')
}
$('#end8').onclick=end8
$('#save8').onclick=()=>{
 if(!track8.length)return
 const url=URL.createObjectURL(new Blob([JSON.stringify(log8())],{type:'application/json'}))
 const a=document.createElement('a');a.href=url;a.download='cinema-'+manifest.start+'.json';a.click();setTimeout(()=>URL.revokeObjectURL(url),2000)
}
$('#play8').onclick=()=>{
 if(track8.length<2)return
 end8();reset();next8=0;play8=true;zero8=performance.now();dirty=true
}
function playback8(){
 if(!play8||hold8)return
 const time=(performance.now()-zero8)/1000
 while(next8+1<track8.length&&track8[next8+1].t<=time)next8++
 const k=track8[next8],b=track8[next8+1]||k
 const w=works.get(k.id)
 if(!available(k.id)){end8();status8('作品を読み込めません');return}
 if(!resource(w.map)||!resource(w.image)){zero8+=Math.min(80,now-last);dirty=true;return}
 const f=k.id===b.id?clamp((time-k.t)/Math.max(.00001,b.t-k.t)):0
 const val=p=>k[p]+(b[p]-k[p])*f
 id=k.id;const width=base(id).w*k.z*Math.pow(b.z/k.z,f),height=width/val('aspect')
 box={x:W/2-val('x')*width,y:H/2-val('y')*height,w:width,h:height}
 direction=0;camera.angle=val('r');dirty=true;status8('再生 '+time.toFixed(1)+' 秒')
 if(next8===track8.length-1)end8()
}

function frame(t){
  requestAnimationFrame(frame)
  playback8()
  const raw=t-last,dt=Math.max(1,Math.min(80,raw));last=now=t
  if(!document.hidden){
    record.ms+=dt
    if(t-lastSaved>5000){saveRecord();lastSaved=t;if(!$('section').hidden)showStats()}
    if(!document.body.classList.contains('quiet')&&t-idleAt>8000&&$('#idle').checked&&$('section').hidden&&$('pre').hidden)quiet()
  }
  if(document.hidden||(!dirty&&(!journey||paused)&&$('pre').hidden))return
  dirty=false
  const q=quality
  if(raw>0&&last!==raw){tickStats(raw);monitor.frame(raw,depth(),phase)}
  if(quality!==q)monitor.switches++
  selectPolicy()
  const start=performance.now()
  try{render(dt)}catch(e){if(mode!==4)throw e;fallback('GPU描画を停止しました '+e.message)}
  capture8()
  cost=performance.now()-start;monitor.add('render',cost)
  if(++frames&&t-stamp>700){fps=Math.round(frames*1000/(t-stamp));frames=0;stamp=t}
  if(!uiDirty&&journey&&t-lastUI<policy.ui)return
  lastUI=t;uiDirty=false
  const a=performance.now()
  if(!document.body.classList.contains('quiet')||$('#names').checked||$('#depth').checked){
   if(!$('#title').hidden)$('#title').textContent=works.get(id).name
   if(!$('#level').hidden)$('#level').textContent='階層 '+depth()+'  /  '+(box.w/base(id).w).toFixed(2)+'×'
  }
  if(!debug.hidden||!section.hidden){
   const v=report(),m=v.cam,r=v.stats
   const lines=[
   'ABCDE'[mode]+'  '+id+' → '+(next||'—')+'  階層 '+depth()+'  '+phase,
   r.fps.toFixed(1)+' FPS  P50/95/99 '+[r.p50,r.p95,r.p99].join('/')+' ms',
   '最大 '+r.max.toFixed(1)+' ms  >50/100 '+r.over50+'/'+r.over100,
   v.canvas+'  '+v.quality+'  変更 '+r.changes+'  素材 '+displayPx+'px',
   '画像 '+cache.size+' ('+v.mb.toFixed(1)+' MiB)  描画 '+r.layers,
   'GL '+v.textures+' ('+v.gpuMiB.toFixed(1)+' MiB)  上限 '+(v.textureLimit||'—'),
   '待ち '+pending.size+'  失敗 '+errors+'  退避 '+spilled+'  誤差 '+v.drift.toExponential(1),
   '平均 ms（GPUはCPU発行時間）',
   ...Object.entries(r.times).map(([k,v])=>k+' '+v.mean.toFixed(3))]
   if(!debug.hidden)debug.textContent=lines.join('\n')
   if(!section.hidden){
    camera.graph($('#graph'))
    $('#telemetry').textContent='移動 '+m.speed.toFixed(0)+' px/s  拡大 '+m.velocity.toFixed(2)+' ln/s\n加速度 '+m.ax.toFixed(2)+'  回転 '+m.spin.toFixed(2)+'°/s\n停止 '+m.stops+'  反転 '+m.turns+'  全景 '+Math.round(m.wideMs)+'ms\n静止 '+Math.round(m.stillMs)+'ms  移行 '+(m.crossings.at(-1)?.map(x=>x.toFixed(2)).join('→')||'—')
   }
  }
  monitor.add('ui',performance.now()-a)
}
function report(){
 const {velocity,ax,speed,spin,angle,crossings,stops,turns,wideMs,stillMs}=camera
 return {...metrics(),stats:monitor.report(),canvas:canvas.width+'×'+canvas.height,textures:gpu?.textures.size||0,gpuMiB:(gpu?.bytes||0)/1048576,device:gpu?.device,textureLimit:gpu?.maxSize,contextLost:gpu?.lost,cam:{velocity,ax,speed,spin:spin*180/Math.PI,angle,crossings,stops,turns,wideMs,stillMs}}
}
const keys=new Set()
function freeStep(dt){
 const axis=(a,b)=>Number(keys.has(a))-Number(keys.has(b))
 const step=dt*speed()
 camera.angle+=axis('e','q')*step*.001
 zoom(Math.exp(axis('w','s')*step*.001),W/2,H/2,W/2+axis('ArrowRight','ArrowLeft')*step*.4,H/2+axis('ArrowDown','ArrowUp')*step*.4)
}
window.addEventListener('keydown',e=>{
 if(document.body.classList.contains('hunt9')||!$('#panel9')?.hidden)return
 if(pref.value!=='FREE CAMERA'||!section.hidden||!['q','e','w','s','ArrowLeft','ArrowRight','ArrowUp','ArrowDown'].includes(e.key))return
 e.preventDefault();keys.add(e.key);if(!journey||paused)$('#auto').click()
})
window.addEventListener('keyup',e=>keys.delete(e.key))
window.addEventListener('blur',()=>keys.clear())
const points=new Map()
function gesture(){
  const [a,b]=points.values()
  return b?{x:(a.x+b.x)/2,y:(a.y+b.y)/2,d:Math.hypot(a.x-b.x,a.y-b.y)}:{...a,d:1}
}
let tap=0,down
canvas.onpointerdown=e=>{
  if(discovery9.blocked())return
  stop();note.textContent='';canvas.setPointerCapture(e.pointerId)
  points.set(e.pointerId,{x:e.clientX,y:e.clientY});down=points.size===1?gesture():null
}
canvas.onpointermove=e=>{
  if(!points.has(e.pointerId))return
  if(down&&Math.hypot(e.clientX-down.x,e.clientY-down.y)>8)down=null
  let a=gesture();points.set(e.pointerId,{x:e.clientX,y:e.clientY});let b=gesture()
  if(e.shiftKey&&!document.body.classList.contains('hunt9')){camera.angle+=(b.x-a.x)*.008;dirty=true;return}
  zoom(Math.max(.4,Math.min(2.5,b.d/Math.max(1,a.d))),a.x,a.y,b.x,b.y)
}
canvas.onpointerup=e=>{
  points.delete(e.pointerId)
  if(down&&Math.hypot(e.clientX-down.x,e.clientY-down.y)<7)discovery9.pick(e.clientX,e.clientY)
  if(e.pointerType==='touch'&&down&&Math.hypot(e.clientX-down.x,e.clientY-down.y)<9){
    if(e.timeStamp-tap<310&&tap)zoom(2,e.clientX,e.clientY)
    tap=e.timeStamp
  }
}
canvas.onpointercancel=e=>{points.delete(e.pointerId);down=null}
canvas.ondblclick=e=>{if(discovery9.blocked())return;if(tap&&e.timeStamp-tap<450)return;stop();zoom(2,e.clientX,e.clientY)}
canvas.oncontextmenu=e=>e.preventDefault()
canvas.addEventListener('wheel',e=>{
  e.preventDefault();if(discovery9.blocked())return;wake();stop();note.textContent=''
  zoom(Math.exp(Math.max(-.6,Math.min(.6,-e.deltaY*(e.deltaMode? .045:.002)))),e.clientX,e.clientY)
},{passive:false})
$('#auto').onclick=()=>{
  note.textContent=''
  if(journey)paused=!paused
  journey=true;$('#auto').textContent=paused?'▶ 再開':'Ⅱ 一時停止';dirty=true
}
$('#stop').onclick=stop;$('#home').onclick=()=>{reset();discovery9.visit(id,false)};$('#back').onclick=back
$('#full').hidden=!document.fullscreenEnabled
$('#full').onclick=()=>document.fullscreenElement?document.exitFullscreen():document.documentElement.requestFullscreen()
$('#debug').onclick=()=>{section.hidden=true;uiDirty=true;$('pre').hidden=!$('pre').hidden;dirty=true}
$('#method').options[1].disabled=$('#method').options[2].disabled=!manifest.experiments
$('#method').options[3].disabled=method.options[4].disabled=!manifest.detail
$('#method').selectedIndex=mode
$('#preset').onchange=()=>{camera.returning=false;camera.rewind=null;camera.reverse=null;route=null;dirty=true}
window.addEventListener('pagehide',()=>{saveRecord();dropArchive()})
method.onchange=()=>setMode(method.selectedIndex)
profileSelect.onchange=()=>{monitor.switches++;selectPolicy();dirty=uiDirty=true}
around.onchange=()=>dirty=true
$('#rotate').onchange=e=>tune.rotate=e.target.checked
$('#angle').onchange=e=>{camera.angle=+e.target.value*Math.PI/180;dirty=true}
$('#reduced').onchange=e=>{tune.lowMotion=e.target.checked;if(tune.lowMotion)camera.spin=0}
curves.forEach(c=>$('#curve').add(new Option(c)))
$('#curve').selectedIndex=tune.curve
$('#curve').onchange=e=>tune.curve=e.target.selectedIndex
function replay(seed=31){
 reset();monitor.reset();playingBack=true;randomState=seed;last=performance.now();$('#auto').click()
}
$('#replay').onclick=()=>replay()
window.onresize=resize;document.onvisibilitychange=()=>{dirty=true;last=performance.now();points.clear();down=null;saveRecord()}
window.lab={log8,journeyLog,metrics,settings,geometry,rect,inverse,report,replay,setMode,tune,camera,monitor}

import {discovery} from './discovery.js'
const discovery9=discovery({
 manifest,canvas,works,detail,stop,reset,back,depth,
 auto:()=>$('#auto').click(),autoOn:()=>journey,
 state:()=>({id,x:(W/2-box.x)/box.w,y:(H/2-box.y)/box.h,z:box.w/base(id).w,r:camera.angle,aspect:box.w/box.h,depth:depth(),tile:selection,trail:stack.slice(-32)}),
 go(k){
  reset();id=k.id
  const w=base(id).w*(k.z||1),h=w/(k.aspect||works.get(id).width*1.0/works.get(id).height)
  box={x:W/2-(k.x??.5)*w,y:H/2-(k.y??.5)*h,w,h}
  camera.angle=k.r||0
  stack.push(...(k.trail||[]));lost=Math.max(0,(k.depth||0)-stack.length)
  visit(id,false);dirty=true
 },
 point(x,y){
  const p=camera.point(x,y,W,H)
  return {x:(p.x-box.x)/box.w,y:(p.y-box.y)/box.h}
 },
 area(x,y,w,h){
  const a=box.x+x*box.w,b=box.y+y*box.h
  return {left:a,top:b,width:w*box.w,height:h*box.h}
 },
 play(keys){end8();track8=keys;$('#play8').click()},
 log:()=>log8(),
 start(keys){
  recording8=true;hold8=play8=false;track8=keys;last8=keys.at(-1)?.t??-1
  zero8=performance.now()-Math.max(0,last8)*1000
  settings8={mode:pref.value,route:routes.value,speed:speed(),selfRate:+selfRate.value}
  capture8('start',true)
 },end:end8,
 pause(v){if(recording8&&hold8!==v)$('#pause8').click()}
})

resize();reset();visit(id,false);requestAnimationFrame(frame)
setTimeout(()=>{if(note.textContent.startsWith('ホイール'))note.textContent=''},4000)
