const $=s=>document.querySelector(s),canvas=$('canvas'),g=canvas.getContext('2d'),note=$('output')
const manifest=await fetch('manifest.json').then(r=>r.json())
const works=new Map(manifest.works.map(w=>[w.id,w]))
const settings={start:.26,end:.93,back:.72,limit:22,mb:70}
const cache=new Map(),pending=new Map(),failed=new Map(),stack=[]
let needed=new Set(),errors=0,loadMs=0,transitionMs=0,bytes=0,mode=0,dirty=true
let W,H,id,box,focus,active=null,fade=0,enterTime=0,journey=false,paused=false,route=null
let now=0,last=0,frames=0,fps=0,stamp=0,cost=0,selection=-1,next=null,phase='',direction=0
const clamp=x=>Math.min(1,Math.max(0,x)),smooth=x=>clamp(x)**2*(3-2*clamp(x))
function resource(url){
  needed.add(url)
  if(cache.has(url)){
    const v=cache.get(url);cache.delete(url);cache.set(url,v);return v.data
  }
  if(pending.has(url)||failed.get(url)>performance.now())return
  if(pending.size>=6)return
  const ctrl=new AbortController(), t=performance.now()
  pending.set(url,ctrl)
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
      cache.set(url,{data,size});bytes+=size;loadMs=performance.now()-t
    }catch(e){
      if(!ctrl.signal.aborted){errors++;failed.set(url,performance.now()+5000);note.textContent='読み込み失敗。再試行します';setTimeout(()=>dirty=true,5100)}
    }finally{pending.delete(url);dirty=true}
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
  focus={x:W/2,y:H/2};dirty=true
}
function stop(){journey=paused=false;route=null;$('#auto').textContent='▶ AUTO JOURNEY'}
function reset(){
  stop();id=manifest.start;stack.length=0;box=base(id);focus={x:W/2,y:H/2}
  active=null;fade=direction=0;dirty=true
}
function zoom(f,x,y,nx=x,ny=y){
  const min=stack.length?0:base(id).w*.45
  f=Math.max(min/box.w,Math.min(f,Math.max(1,base(id).w*5000/box.w)))
  box={x:nx+(box.x-x)*f,y:ny+(box.y-y)*f,w:box.w*f,h:box.h*f}
  focus={x:nx,y:ny};if(f!==1)direction=Math.sign(f-1);dirty=true
}
function pop(){
  const p=stack.pop();if(!p)return
  box=inverse(box,p.rel);id=p.id;active=p.cell;fade=1;direction=-1;route=null;dirty=true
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
  if(!mode)return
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
  needed=new Set()
  let parent=stack.at(-1)
  if(parent&&direction<0&&ratio(rect(inverse(box,parent.rel),parent.tile))<settings.back){
    const pw=works.get(parent.id)
    if(resource(pw.image)&&resource(pw.map)){pop();parent=stack.at(-1)}
    else{resource(pw.map);dirty=true}
  }
  const w=works.get(id),map=resource(w.map),im=resource(mode===1?w.preview:w.image)
  if(!map||!im){phase='読込中';return}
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
  next=child?.id;phase='閲覧'
  if(active!==selection){active=selection;fade=0;enterTime=now}
  if(child){
    const tile=cellRect(c),b=rect(box,tile),r=ratio(b)
    const manual=child.target!==c.MaterialId
    const projected=rect(box,geometry(c,map))
    const inside=focus.x>=projected.x&&focus.x<=projected.x+projected.w&&focus.y>=projected.y&&focus.y<=projected.y+projected.h
    if((r>.065||journey)&&inside){
      const ci=resource(child.image),cm=resource(child.map)
      if(!ci||!cm){phase='先読み';enterTime=now}
      else{
        const rel=geometry(c,map),cb=rect(box,rel)
        const start=manual?settings.start+.22:settings.start
        const target=smooth((r-start)/(settings.end-start))
        if(!target)enterTime=now
        fade=Math.min(target,fade+dt/220)
        if(fade<target)dirty=true
        if(fade>0){
          phase=manual?'手動リンク':'重ね合わせ'
          g.save();g.beginPath();g.rect(b.x,b.y,b.w,b.h);g.clip()
          g.globalAlpha=fade;draw(ci,cb);g.globalAlpha=1;tint(c,cb,fade*(1-fade));g.restore()
          if(fade>=1&&direction>0&&r>=settings.end){
            stack.push({id,cell:selection,tile,rel,crop:c.Crop,before:{...box},focus:{...focus},scale:box.w/base(id).w,fade})
            box=cb;id=child.id;transitionMs=now-enterTime;active=null;route=null;fade=0;dirty=true;phase='移行'
          }
        }
      }
    }else fade=0
  }else fade=0
  trim()
}
function travel(dt,m){
  if(!route){
    const candidates=m.Cells.filter(c=>works.has(c.NextWorkId))
    if(!candidates.length){stop();note.textContent='移行できるタイルがありません';return}
    const recent=new Set([id,...stack.slice(-4).map(p=>p.id)])
    const fresh=candidates.filter(c=>!recent.has(c.NextWorkId))
    const list=fresh.length?fresh:candidates
    const c=list[Math.floor(Math.random()*list.length)]
    route={c,t:0,from:{...box}}
  }
  const {c,from}=route
  const speed=Number($('input').value)
  route.t+=dt*speed
  const t=smooth(route.t/1550),u=c.X+c.Width/2,v=c.Y+c.Height/2
  const initial=from.w
  const goal=Math.max(W/c.Width,H/c.Height)*1.04
  const z=smooth((route.t-650)/3400)
  const width=Math.exp(Math.log(initial)*(1-z)+Math.log(goal)*z)
  const h=width*from.h/from.w
  box={x:(W/2-(W/2-from.x)*width/from.w)*(1-t)+(W/2-u*width)*t,y:(H/2-(H/2-from.y)*h/from.h)*(1-t)+(H/2-v*h)*t,w:width,h}
  focus={x:W/2,y:H/2};direction=1
}
function metrics(){
  return {id,depth:stack.length,tile:selection,next,zoom:box.w/base(id).w,fps,cost,cache:cache.size,mb:bytes/1048576,loadMs,transitionMs,phase,fade,mode,errors,box,journey}
}
function frame(t){
  requestAnimationFrame(frame)
  const dt=Math.max(1,Math.min(80,t-last));last=now=t
  if(document.hidden||(!dirty&&(!journey||paused)&&$('pre').hidden))return
  dirty=false
  const start=performance.now();render(dt);cost=performance.now()-start
  if(++frames&&t-stamp>700){fps=Math.round(frames*1000/(t-stamp));frames=0;stamp=t}
  const v=metrics()
  $('#title').textContent=works.get(id).name
  $('#level').textContent='階層 '+stack.length+'  /  '+v.zoom.toFixed(2)+'×'
  if(!$('pre').hidden)$('pre').textContent=[
    id,'階層 '+stack.length+'   タイル '+selection,'→ '+(next||'—'),v.zoom.toFixed(2)+'×   '+fps+' FPS   '+cost.toFixed(2)+' ms',
    'LRU '+cache.size+'   推定 '+v.mb.toFixed(1)+' MiB','読込 '+loadMs.toFixed(1)+' ms   移行 '+transitionMs.toFixed(0)+' ms',
    phase+'   '+Math.round(fade*100)+'%   ABC'.charAt(mode)+'   エラー '+errors].join('\n')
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
  zoom(b.d/Math.max(1,a.d),a.x,a.y,b.x,b.y)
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
  e.preventDefault();stop();note.textContent=''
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
$('select').hidden=!manifest.experiments
$('select').onchange=e=>{mode=e.target.selectedIndex;dirty=true}
window.onresize=resize;document.onvisibilitychange=()=>{dirty=true;last=performance.now()}
window.lab={metrics,settings,geometry,rect,inverse}
resize();reset();requestAnimationFrame(frame)
setTimeout(()=>{if(note.textContent.startsWith('ホイール'))note.textContent=''},4000)
