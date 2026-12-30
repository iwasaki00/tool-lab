const fs=require('fs'),path=require('path'),assert=require('node:assert/strict')
const viewport={width:1152,height:720}
async function prepare(p,url){
 await p.goto(url)
 await p.waitForFunction(()=>window.lab&&lab.metrics().cache>=2)
}
async function center(p){
 const where=await p.evaluate(async()=>{
   const m=await fetch('manifest.json').then(r=>r.json())
   const w=m.works[0]
   const layout=(await fetch(w.map).then(r=>r.json())).layout
   const cells=layout.Cells.filter(c=>c.MaterialId===w.target)
   const distance=c=>Math.hypot(c.X+c.Width/2-.5,c.Y+c.Height/2-.5)
   const c=cells.sort((a,b)=>distance(a)-distance(b))[0]
   const b=lab.metrics().box
   return {x:b.x+(c.X+c.Width/2)*b.w,y:b.y+(c.Y+c.Height/2)*b.h,w:c.Width*b.w}
 })
 await p.mouse.move(where.x,where.y)
 await p.mouse.down();await p.mouse.move(viewport.width/2,viewport.height/2,{steps:8});await p.mouse.up()
 return where
}
async function record(ctx,name,run,dims=viewport){
 const {browser,out,url,log}=ctx
 const q=await browser.newPage({viewport:dims,recordVideo:{dir:out,size:dims}})
 const video=q.video()
 q.on('pageerror',e=>log({name,error:String(e)}))
 try{
  await q.addInitScript(()=>{let seed=9804;Math.random=()=>((seed=(Math.imul(seed,1664525)+1013904223)>>>0)/4294967296)})
  if(name!=='A-D')await prepare(q,url)
  await run(q)
 }finally{
  await q.close()
  await video.saveAs(path.join(out,name+'.webm'))
  await video.delete()
 }
}
async function videos(ctx){
 const {url,log,wait,out}=ctx
 await record(ctx,'A-D',async q=>{
  await q.setContent('<style>body{margin:0;background:#101a28;font:600 23px system-ui;color:#a3ece1}main{display:flex;text-align:center;line-height:60px}iframe{display:block;border:0}</style><main>'+['A   /   MOSAIC   ·   48 px','D   /   HYBRID SEAMLESS'].map(t=>'<div>'+t+'<iframe width="840" height="700" src="'+url+'"></iframe></div>').join('')+'</main>')
  const frames=q.frames().filter(f=>f!==q.mainFrame())
  for(let i=0;i<frames.length;i++){
    const f=frames[i]
    await f.waitForFunction(()=>window.lab&&lab.metrics().cache>=2)
    await f.selectOption('#method',{index:i===0?0:3})
    await f.evaluate(async()=>{
      lab.settings.start=.5
      const m=await fetch('manifest.json').then(r=>r.json()),w=m.works[0]
      const l=(await fetch(w.map).then(r=>r.json())).layout,b=lab.metrics().box
      const dist=c=>Math.hypot(c.X-.5,c.Y-.5)
      const c=l.Cells.filter(c=>c.MaterialId===w.target).sort((a,b)=>dist(a)-dist(b))[0]
      const x=b.x+(c.X+c.Width/2)*b.w,y=b.y+(c.Y+c.Height/2)*b.h
      const el=document.querySelector('canvas')
      el.setPointerCapture=()=>{}
      for(const [type,clientX,clientY] of [['down',x,y],['move',420,350],['up',420,350]])
        el.dispatchEvent(new PointerEvent('pointer'+type,{clientX,clientY,pointerId:1,pointerType:'mouse'}))
      document.querySelector('#view').click()
      window.step=amount=>{el.dispatchEvent(new WheelEvent('wheel',{clientX:420,clientY:350,deltaY:amount}));document.querySelector('#view').click()}
    })
  }
  await wait(800)
  const tick=async (count,dy)=>{for(let i=0;i<count;i++){await Promise.all(frames.map(f=>f.evaluate(y=>window.step(y),dy)));await wait(34)}}
  await tick(76,-14);await wait(1000)
  await q.screenshot({path:path.join(out,'comparison.png')})
  for(const f of frames)log({compare:await f.evaluate(()=>{
    let data=document.querySelector('canvas').getContext('2d').getImageData(275,205,290,290).data
    let v=0
    for(let y=0;y<290;y++)for(let x=0;x<289;x++){
       const i=4*(290*y+x)
       for(let j=0;j<3;j++)v+=Math.abs(data[i+j]-data[i+j+4])
    }
    return {...lab.metrics(),gradient:v/(3*289*290)}
  })})
  await wait(1200);await tick(39,-14);await wait(1000)
 },{width:1680,height:760})
 if(ctx.task==='compare')return
 for(const reverse of [false,true]){
   await record(ctx,reverse?'reverse':'manual',async q=>{
     await center(q)
     const wheels=async(direction,count)=>{for(let i=0;i<count;i++){await q.mouse.wheel(0,direction*23);await wait(19)}}
     await wait(400)
     if(reverse){await wheels(-1,144);await wait(600);log({reverseStart:await q.evaluate(()=>lab.metrics())});await wheels(1,144)}
     else await wheels(-1,209)
     await wait(600);log({reverse,final:await q.evaluate(()=>lab.metrics())})
   })
 }
 for(const [preset,speed,ms] of [['RELAX',1,17000],['CINEMA',1,15700],['SPEED',4,9500]]){
  await record(ctx,preset,async q=>{
   await q.selectOption('#preset',preset)
   await q.locator('input').first().evaluate((e,v)=>e.value=v,speed)
   await q.click('#auto');await wait(1100)
   await q.click('#view');await wait(ms)
   log({preset,final:await q.evaluate(()=>lab.metrics())})
  })
 }
}
async function performanceTest(ctx){
 const {p,url,wait,log,out}=ctx
 await p.addInitScript(()=>{let seed=2803;Math.random=()=>((seed=(Math.imul(seed,1664525)+1013904223)>>>0)/4294967296)})
 for(const idx of [0,1,2,3]){
   await p.context().clearCookies()
   await p.evaluate(()=>localStorage.clear())
   await prepare(p,url)
   if(await p.evaluate(i=>document.querySelector('#method').options[i].disabled,idx))continue
   await p.selectOption('#method',{index:idx})
   await p.locator('input').first().evaluate(e=>e.value=2)
   await p.click('#auto')
   let samples=[]
   for(let t=0;t<20;t++){
     await wait(500);samples.push(await p.evaluate(()=>lab.metrics()))
     if(idx===3&&t===1)await p.screenshot({path:path.join(out,'viewer.png')})
   }
   log({idx,samples})
 }
}
module.exports=async ctx=>{
 if(ctx.task==='videos'||ctx.task==='compare')return videos(ctx)
 if(ctx.task==='perf')return performanceTest(ctx)
 return require('./world-check.cjs')(ctx,prepare)
}
