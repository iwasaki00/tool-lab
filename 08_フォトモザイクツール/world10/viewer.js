const $=s=>document.querySelector(s),canvas=$('canvas'),g=canvas.getContext('2d'),note=$('output')
const manifest=await fetch('manifest.json').then(r=>{if(!r.ok)throw Error();return r.json()}).catch(()=>{note.textContent='目録を読み込めません。接続と manifest.json を確認してください。';throw Error('manifest')})
const detail=manifest.detail?await fetch(manifest.detail).then(r=>r.json()).catch(()=>{note.textContent='高精細素材を利用できません';return {}}):{}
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
function readRecord(){
  try{const a=JSON.parse(localStorage.getItem(recordKey));if(a?.visits)return a}catch{}
  return {visits:{},total:0,peak:0,ms:0,recent:[]}
}
let record=readRecord()
function saveRecord(){try{localStorage.setItem(recordKey,JSON.stringify(record))}catch{note.textContent='記録はこのタブ内のみ保持されます'}}
function visit(k,advance){
  record.visits[k]=(record.visits[k]||0)+1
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
function wake(){document.body.classList.remove('quiet');idleAt=performance.now()}
function quiet(){document.body.classList.add('quiet');$('section').hidden=true}
document.addEventListener('pointermove',wake)
document.addEventListener('keydown',wake)
document.addEventListener('pointerdown',e=>{
  if(document.body.classList.contains('quiet')&&e.target===canvas){e.stopPropagation();wake();return}
  wake()
},true)
$('#view').onclick=quiet
$('#prefs').onclick=()=>{$('section').hidden=false;showStats()}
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
const tune={accel:1,decel:1,pan:1,center:1,dwell:0,still:0,random:1,novel:1,recent:5}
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
fields('#tuning',tune,[['accel','加速',.5,2,.1],['decel','減速',.5,2,.1],['pan','視点速度',.5,2,.1],['center','中央への速度',.5,2,.1],['dwell','滞在 ms',0,5000,100],['still','静止 ms',0,5000,100],['random','ランダム性',0,4,.1],['novel','未発見の優先度',0,5,.1],['recent','再訪回避件数',0,18,1]])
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
function hybrid(c,map,b,dt){
  const key=c.MaterialId+'-'+map.layout.BackgroundRGB.toString(16).toUpperCase().padStart(6,'0')+'-'+(map.layout.CropMode==='contain'?1:0)
  const levels=detail[key]
  if(!levels?.length)return
  const size=Math.max(b.w,b.h)*Math.min(devicePixelRatio,2)
  const basePx=works.get(id).width/map.layout.Columns
  const alpha=smooth((size/basePx-1)/1.4)
  if(!alpha||!visible(b)){hd=null;return}
  const budget=[128,512,1024][quality]
  const desired=size*[.65,1,1.35][quality]
  const allowed=levels.filter(a=>a.px<=budget&&a.px>basePx&&a.px*a.px*4<settings.mb*1048576/5&&!blocked.has(a.src))
  const best=allowed.find(a=>a.px>=desired)||allowed.at(-1)
  if(!best)return
  if(!hd||hd.key!==key||hd.cell!==c)hd={key,cell:c,cur:null,prior:null,t:0}
  const im=resource(best.src)
  if(im&&hd.cur!==best){
    hd.prior=hd.cur;hd.cur=best;hd.t=0
  }
  if(!hd.cur)return
  hd.t=clamp(hd.t+dt/145)
  const paint=(level,v)=>{
    if(!level||v<=0)return
    const img=resource(level.src)
    if(!img)return
    g.globalAlpha=v;draw(img,b);g.globalAlpha=1;tint(c,b,v);displayPx=level.px
  }
  if(hd.t<1){paint(hd.prior,alpha);dirty=true}else hd.prior=null
  paint(hd.cur,alpha*smooth(hd.t))
}
function available(k){
  const w=works.get(k)
  return w&&!blocked.has(w.map)&&!blocked.has(w.image)
}
function choose(m){
  const preset=$('#preset').value
  let items=m.Cells.filter(c=>available(c.NextWorkId))
  if(!items.length)return null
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
  if(pending.size>=6)return
  const ctrl=new AbortController(), t=performance.now()
  pending.set(url,ctrl);const timeout=setTimeout(()=>ctrl.abort('timeout'),12000)
  ;(async()=>{
    let data,size=0
    try{
      const r=await fetch(url,{signal:ctrl.signal})
      if(!r.ok)throw Error(url)
      if(url.endsWith('.json'))data=await r.json()
      else{
        const blob=await r.blob()
        if(window.createImageBitmap)data=await createImageBitmap(blob)
        else{
          data=new Image();data.src=URL.createObjectURL(blob)
          try{await data.decode()}finally{URL.revokeObjectURL(data.src)}
        }
        size=data.width*data.height*4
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
    if(cache.size<=settings.limit&&bytes<=settings.mb*1048576)break
    if(needed.has(k))continue
    v.data.close?.();cache.delete(k);bytes-=v.size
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
  let w=canvas.clientWidth,h=canvas.clientHeight,d=Math.min(devicePixelRatio,2)
  if(box){const s=Math.min(w/W,h/H);box={x:w/2+(box.x-W/2)*s,y:h/2+(box.y-H/2)*s,w:box.w*s,h:box.h*s}}
  W=w;H=h;canvas.width=w*d;canvas.height=h*d;g.setTransform(d,0,0,d,0,0)
  route=null;focus={x:W/2,y:H/2};dirty=true
}
function stop(){journey=paused=false;route=null;$('#auto').textContent='▶ AUTO JOURNEY'}
function reset(){
  stop();dropArchive();lost=0;id=manifest.start;stack.length=0;box=base(id);focus={x:W/2,y:H/2}
  active=null;fade=direction=0;dirty=true
}
function zoom(f,x,y,nx=x,ny=y){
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
  box=inverse(box,p.rel);id=p.id;visit(id,false);refill();active=p.cell;fade=1;direction=-1;route=null;dirty=true
}
function back(){
  stop();if(!stack.length)return reset()
  let p=stack.at(-1);pop();box=p.before;focus=p.focus;fade=0;active=null;direction=0
}
function draw(img,b){g.drawImage(img,b.x,b.y,b.w,b.h)}
function visible(b){return b.x<W&&b.y<H&&b.x+b.w>0&&b.y+b.h>0}
function tint(c,b,a){
  if(a<=0)return
  g.fillStyle='#'+c.TintRGB.toString(16).padStart(6,'0')
  g.globalAlpha=a*c.TintPercent/100;g.fillRect(b.x,b.y,b.w,b.h);g.globalAlpha=1
}
function extras(w,m){
  if(!mode||mode===3)return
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
      if(im){draw(im,b);tint(c,b,1)}
    }
  }
}
function hit(m){
  const x=Math.floor((focus.x-box.x)/box.w*m.Columns),y=Math.floor((focus.y-box.y)/box.h*m.Rows)
  return x<0||y<0||x>=m.Columns||y>=m.Rows?-1:y*m.Columns+x
}
function ratio(b){return Math.min(b.w/W,b.h/H)}
function render(dt){
  needed=new Set();displayPx=0
  let parent=stack.at(-1)
  if(parent&&direction<0&&ratio(rect(inverse(box,parent.rel),parent.tile))<settings.back){
    const pw=works.get(parent.id)
    if(resource(pw.image)&&resource(pw.map)){pop();parent=stack.at(-1)}
    else{resource(pw.map);dirty=true}
  }
  const w=works.get(id),map=resource(w.map),im=resource(mode===1?w.preview:w.image)
  if(!map||!im){phase='読込中';if(!available(id)){stop();note.textContent='読み込み失敗。初期位置に戻るか再読み込みしてください'}return}
  const m=map.layout
  if(journey&&!paused)travel(dt,m)
  const prev=parent?inverse(box,parent.rel):null
  if(parent){resource(works.get(parent.id).map);resource(works.get(parent.id).image)}
  g.clearRect(0,0,W,H)
  if(parent){
    const img=resource(works.get(parent.id).image)
    if(img)draw(img,prev)
  }
  g.save()
  if(parent){
    const pb=rect(prev,parent.tile)
    const k=smooth((ratio(pb)-settings.end)/.5)
    const pad=k*Math.max(W,H)
    g.beginPath();g.rect(pb.x-pad,pb.y-pad,pb.w+2*pad,pb.h+2*pad);g.clip()
  }
  draw(im,box);extras(w,map)
  g.restore()
  selection=hit(m)
  const c=m.Cells[selection],child=works.get(c?.NextWorkId)
  next=child?.id;phase='閲覧';if(mode===3&&c)hybrid(c,map,rect(box,cellRect(c)),dt)
  if(active!==selection){active=selection;fade=0;enterTime=now}
  if(child&&(!journey||!route||route.c===c)){
    const tile=cellRect(c),b=rect(box,tile),r=ratio(b)
    const manual=child.target!==c.MaterialId
    const projected=rect(box,geometry(c,map))
    const inside=focus.x>=projected.x&&focus.x<=projected.x+projected.w&&focus.y>=projected.y&&focus.y<=projected.y+projected.h
    if((r>.065||journey)&&inside){
      const ci=resource(child.image),cm=resource(child.map)
      if(!ci||!cm){phase='先読み';enterTime=now}
      else{
        const rel=geometry(c,map),cb=rect(box,rel)
        const start=manual?settings.start+.18:settings.start
        const target=smooth((r-start)/(settings.end-start))
        if(!target)enterTime=now
        fade=mode===3?Math.max(fade-dt/180,Math.min(target,fade+dt/180)):Math.min(target,fade+dt/220)
        if(fade!==target)dirty=true
        if(fade>0){
          phase=manual?'手動リンク':'重ね合わせ'
          g.save();g.beginPath();g.rect(b.x,b.y,b.w,b.h);g.clip()
          g.globalAlpha=fade;draw(ci,cb);g.globalAlpha=1;tint(c,cb,mode===3?fade*(1-smooth(fade)):fade*(1-fade));g.restore()
          if(fade>=1&&direction>0&&r>=settings.end&&(!journey||!paused)){
            pushFrame({id,cell:selection,tile,rel,crop:c.Crop,before:{...box},focus:{...focus},scale:box.w/base(id).w,fade,entry:cb.w/Math.min(W,H),aspect:cb.w/cb.h})
            const un=inverse(cb,rel)
            performanceLog.drift=Math.hypot(un.x-box.x,un.y-box.y)
            performanceLog.scaleDelta=Math.abs(un.w/box.w-1)
            box=cb;id=child.id;visit(id,true);transitionMs=now-enterTime;active=null;route=null;fade=0;dirty=true;phase='移行'
          }
        }
      }
    }else fade=0
  }else fade=0
  trim()
}

function travel(dt,m){
  const preset=$('#preset').value
  if(route&&!available(route.c.NextWorkId))route=null
  if(!route){
    const c=choose(m)
    if(!c){stop();note.textContent='探索終了：移行可能な候補がありません、または全作品を発見しました';return}
    route={c,t:0,from:{...box}}
  }
  const {c,from}=route
  const w=works.get(c.NextWorkId)
  resource(w.map);resource(w.image)
  const speed=Number($('input').value)*({RELAX:.54,STANDARD:1,SPEED:2,DISCOVERY:1.25,RANDOM:1,CINEMA:.83,ENDLESS:1.08})[preset]
  route.t+=dt*speed
  const cinema=preset==='CINEMA',intro=cinema?1250/tune.center:0
  const elapsed=route.t-tune.still
  const origin=cinema?base(id):from
  if(cinema&&elapsed<intro+800){
    const f=smooth(elapsed/intro)
    box=Object.fromEntries(Object.keys(from).map(k=>[k,from[k]*(1-f)+origin[k]*f]))
    focus={x:W/2,y:H/2};direction=0;return
  }
  const time=Math.max(0,elapsed-intro-(cinema?800:0)-tune.dwell)
  const center=1450/tune.pan
  const t=smooth(time/center),u=c.X+c.Width/2,v=c.Y+c.Height/2
  const initial=origin.w
  const aspect=works.get(id).width/works.get(id).height
  const goal=Math.max(W/c.Width,H/c.Height*aspect)*(settings.end+.16)
  const f=clamp((time-center*.34)/3400)
  const z=smooth(f**tune.accel/(f**tune.accel+(1-f)**tune.decel))
  const width=Math.exp(Math.log(initial)*(1-z)+Math.log(goal)*z)
  const h=width*origin.h/origin.w*Math.pow(origin.w/origin.h/aspect,smooth(time/center))
  box={x:(W/2-(W/2-origin.x)*width/origin.w)*(1-t)+(W/2-u*width)*t,y:(H/2-(H/2-origin.y)*h/origin.h)*(1-t)+(H/2-v*h)*t,w:width,h}
  focus={x:W/2,y:H/2};direction=1
}
function metrics(){
  const a=performanceLog,visits=Object.values(record.visits)
  return {id,depth:depth(),quality:['LOW','STANDARD','HIGH'][quality],displayPx,loaded,pending:pending.size,drift:a.drift,scaleDelta:a.scaleDelta,avgFPS:1000*a.count/a.sum,p95:a.p95,maxFrame:a.max,stops:a.stops,history:stack.length,spilled,lost,found:visits.length,share:Math.max(0,...visits)/Math.max(1,visits.reduce((a,b)=>a+b,0)),tile:selection,next,zoom:box.w/base(id).w,fps,cost,cache:cache.size,mb:bytes/1048576,loadMs,transitionMs,phase,fade,mode,errors,box,journey}
}
function frame(t){
  requestAnimationFrame(frame)
  const raw=t-last,dt=Math.max(1,Math.min(80,raw));last=now=t
  if(!document.hidden){
    record.ms+=dt
    if(t-lastSaved>5000){saveRecord();lastSaved=t;if(!$('section').hidden)showStats()}
    if(t-idleAt>8000&&$('#idle').checked&&$('section').hidden&&$('pre').hidden)quiet()
  }
  if(document.hidden||(!dirty&&(!journey||paused)&&$('pre').hidden))return
  dirty=false
  if(raw>0&&last!==raw)tickStats(raw)
  const start=performance.now();render(dt);cost=performance.now()-start
  if(++frames&&t-stamp>700){fps=Math.round(frames*1000/(t-stamp));frames=0;stamp=t}
  const v=metrics()
  $('#title').textContent=works.get(id).name
  $('#level').textContent='階層 '+depth()+'  /  '+v.zoom.toFixed(2)+'×'
  if(!$('pre').hidden)$('pre').textContent=[
    id,'階層 '+depth()+'   タイル '+selection,'→ '+(next||'—'),v.zoom.toFixed(2)+'×   '+fps+' FPS   '+cost.toFixed(2)+' ms',
    'LRU '+cache.size+'   推定 '+v.mb.toFixed(1)+' MiB','読込 '+loadMs.toFixed(1)+' ms   移行 '+transitionMs.toFixed(0)+' ms',
    phase+'   '+Math.round(fade*100)+'%   ABCD'.charAt(mode)+'   エラー '+errors,
    v.quality+'   素材 '+(displayPx||'—')+'px  読込完了 '+loaded+' 待ち '+pending.size,
    '平均 '+(v.avgFPS||0).toFixed(1)+' FPS   P95 '+v.p95.toFixed(1)+' ms',
    '往復誤差 '+v.drift.toExponential(1)+' px   倍率差 '+v.scaleDelta.toExponential(1),
    '履歴 '+v.history+' / 退避 '+spilled+'   発見 '+(100*v.found/works.size).toFixed(1)+'%   最多 '+(v.share*100).toFixed(1)+'%'].join('\n')
}
const points=new Map()
function gesture(){
  const [a,b]=points.values()
  return b?{x:(a.x+b.x)/2,y:(a.y+b.y)/2,d:Math.hypot(a.x-b.x,a.y-b.y)}:{...a,d:1}
}
let tap=0,down
canvas.onpointerdown=e=>{
  stop();note.textContent='';canvas.setPointerCapture(e.pointerId)
  points.set(e.pointerId,{x:e.clientX,y:e.clientY});down=points.size===1?gesture():null
}
canvas.onpointermove=e=>{
  if(!points.has(e.pointerId))return
  let a=gesture();points.set(e.pointerId,{x:e.clientX,y:e.clientY});let b=gesture()
  zoom(Math.max(.4,Math.min(2.5,b.d/Math.max(1,a.d))),a.x,a.y,b.x,b.y)
}
canvas.onpointerup=e=>{
  points.delete(e.pointerId)
  if(e.pointerType==='touch'&&down&&Math.hypot(e.clientX-down.x,e.clientY-down.y)<9){
    if(e.timeStamp-tap<310&&tap)zoom(2,e.clientX,e.clientY)
    tap=e.timeStamp
  }
}
canvas.onpointercancel=e=>{points.delete(e.pointerId);down=null}
canvas.ondblclick=e=>{if(tap&&e.timeStamp-tap<450)return;stop();zoom(2,e.clientX,e.clientY)}
canvas.oncontextmenu=e=>e.preventDefault()
canvas.addEventListener('wheel',e=>{
  e.preventDefault();wake();stop();note.textContent=''
  zoom(Math.exp(Math.max(-.6,Math.min(.6,-e.deltaY*(e.deltaMode? .045:.002)))),e.clientX,e.clientY)
},{passive:false})
$('#auto').onclick=()=>{
  note.textContent=''
  if(journey)paused=!paused
  journey=true;$('#auto').textContent=paused?'▶ 再開':'Ⅱ 一時停止';dirty=true
}
$('#stop').onclick=stop;$('#home').onclick=reset;$('#back').onclick=back
$('#full').hidden=!document.fullscreenEnabled
$('#full').onclick=()=>document.fullscreenElement?document.exitFullscreen():document.documentElement.requestFullscreen()
$('#debug').onclick=()=>{$('pre').hidden=!$('pre').hidden;dirty=true}
$('#method').options[1].disabled=$('#method').options[2].disabled=!manifest.experiments
$('#method').options[3].disabled=!manifest.detail
$('#method').selectedIndex=mode
$('#preset').onchange=()=>{route=null;dirty=true}
window.addEventListener('pagehide',()=>{saveRecord();dropArchive()})
$('select').onchange=e=>{mode=e.target.selectedIndex;dirty=true}
window.onresize=resize;document.onvisibilitychange=()=>{dirty=true;last=performance.now();points.clear();down=null;saveRecord()}
window.lab={metrics,settings,geometry,rect,inverse}
resize();reset();visit(id,false);requestAnimationFrame(frame)
setTimeout(()=>{if(note.textContent.startsWith('ホイール'))note.textContent=''},4000)
