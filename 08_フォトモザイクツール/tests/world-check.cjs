const path=require('node:path'),fs=require('node:fs'),assert=require('node:assert/strict')
module.exports=async function(ctx,prepare){
 const {p,url,out,task,data,wait,browser,webkit,log}=ctx
 const wake=async q=>q.mouse.move(60,33)
 const settings=async(q,name,value)=>q.locator(name).evaluate((el,value)=>{el.value=value;el.dispatchEvent(new Event('change'))},value)
 const start=async(q,preset,speed)=>{
   await wake(q)
   await q.selectOption('#preset',preset);await settings(q,'input[type=range]',speed)
   await q.click('#auto')
 }
 const lab=q=>q.evaluate(()=>window.lab.metrics())
 if(task==='mobile'){
   const alt=path.join(process.env.LOCALAPPDATA,'ms-playwright/webkit-2388/Playwright.exe')
   const engine=await webkit.launch(!fs.existsSync(webkit.executablePath())&&fs.existsSync(alt)?{executablePath:alt}:{})
   try{
     const q=await engine.newPage({viewport:{width:390,height:844},hasTouch:true,isMobile:true,deviceScaleFactor:2})
     q.on('pageerror',e=>log({error:e.message}))
     await prepare(q,url)
     await start(q,'ENDLESS',2)
     for(let i=1;i<=12;i++){
       await wait(2500)
       const m=await lab(q)
       log({t:i*2.5,m})
       if(i===4||i===8)await q.setViewportSize(i===4?{width:844,height:390}:{width:390,height:844})
       if(i===11)await q.screenshot({path:path.join(out,'watch.png')})
     }
     const m=await lab(q)
     assert.ok(m.depth>5&&m.journey&&m.errors===0)
     await q.touchscreen.tap(170,360)
     await wait(300)
     assert.ok(await q.isVisible('#home'))
     log('Playwright WebKit mobile profile PASS')
   }finally{await engine.close()}
   return
 }
 if(task==='adaptive'){
   await p.evaluate(()=>{lab.settings.period=550;lab.settings.cool=1200})
   await start(p,'ENDLESS',1.6)
   await wait(5200)
   const a=await data();log({a})
   const client=await p.context().newCDPSession(p)
   await client.send('Network.enable')
   await client.send('Network.setCacheDisabled',{cacheDisabled:true})
   await client.send('Network.emulateNetworkConditions',{offline:false,latency:950,downloadThroughput:1000000,uploadThroughput:1000000})
   for(let i=1;i<=18;i++){await wait(1000);const m=await data();log({slow:i,quality:m.quality,ms:m.loadMs,depth:m.depth,mb:m.mb})}
   const b=await data()
   await client.send('Network.emulateNetworkConditions',{offline:false,latency:0,downloadThroughput:-1,uploadThroughput:-1})
   await wait(14500)
   const c=await data();log({b,c})
   assert.ok(a.quality==='HIGH'&&b.quality==='LOW'&&c.quality!=='LOW')
   const inactive=await p.evaluate(async()=>{
     Object.defineProperty(document,'hidden',{configurable:true,value:true});document.dispatchEvent(new Event('visibilitychange'))
     const b=lab.metrics()
     await new Promise(r=>setTimeout(r,1100))
     const a=lab.metrics()
     delete document.hidden;document.dispatchEvent(new Event('visibilitychange'))
     return {from:b.depth,to:a.depth,zoomDiff:Math.abs(b.zoom-a.zoom)}
   })
   await wait(3500);const active=await data()
   log({inactive,active})
   assert.equal(inactive.zoomDiff,0);assert.ok(active.depth>inactive.to)
   return
 }
 if(task==='quality'){
   await p.setViewportSize({width:840,height:700})
   await prepare(p,url)
   const map=await p.evaluate(async()=>{
     const root=await fetch('manifest.json').then(r=>r.json())
     const first=root.works[0]
     const m=(await fetch(first.map).then(r=>r.json())).layout
     const target=m.Cells.filter(t=>t.MaterialId===first.target).sort((a,b)=>Math.hypot(a.X-.5,a.Y-.5)-Math.hypot(b.X-.5,b.Y-.5))[0]
     lab.settings.start=.5
     const b=lab.metrics().box
     return {target,x:b.x+(target.X+target.Width/2)*b.w,y:b.y+(target.Y+target.Height/2)*b.h}
   })
   await p.mouse.move(map.x,map.y);await p.mouse.down();await p.mouse.move(420,350,{steps:8});await p.mouse.up()
   await p.selectOption('#method',{index:0})
   for(let i=0;i<8;i++)await p.mouse.wheel(0,-133)
   await wait(800)
   const source='data:image/png;base64,'+fs.readFileSync('testing3/bird.png').toString('base64')
   const results=[]
   for(const method of [0,3]){
     await p.selectOption('#method',{index:method})
     await wait(1250)
     const report=await p.evaluate(async({source,c})=>{
       const src=new Image();src.src=source;await src.decode()
       const view=lab.metrics(),r=lab.rect(view.box,{x:c.X,y:c.Y,w:c.Width,h:c.Height})
       const temp=document.createElement('canvas');temp.width=840;temp.height=700
       const g=temp.getContext('2d')
       g.imageSmoothingQuality='high'
       g.drawImage(src,r.x,r.y,r.w,r.h)
       g.fillStyle='#'+c.TintRGB.toString(16).padStart(6,'0')
       g.globalAlpha=c.TintPercent/100;g.fillRect(r.x,r.y,r.w,r.h)
       const truth=g.getImageData(245,175,350,350).data
       const actual=document.querySelector('canvas').getContext('2d').getImageData(245,175,350,350).data
       let err=0
       for(let i=0;i<truth.length;i++)if((i%4)!==3)err+=(truth[i]-actual[i])**2
       return {tile:view.tile,mode:view.mode,fade:view.fade,pixels:view.displayPx,zoom:view.zoom,rect:r,rmse:Math.sqrt(err/(350*350*3))}
     },{source,c:map.target})
     log(report);results.push(report)
   }
   assert.equal(results[0].tile,results[1].tile);assert.deepEqual(results[0].rect,results[1].rect);assert.ok(results[1].rmse<results[0].rmse)
   return
 }
 if(task==='discover'){
   await start(p,'DISCOVERY',6)
   let last
   for(let n=0;n<60;n++){
     await wait(5000)
     last=await data()
     log(last)
     if(last.found>=100||!last.journey)break
   }
   assert.equal(last.found,100)
   assert.ok(last.depth>=40)
   assert.ok(last.history<=32&&last.spilled>0)
   await wake(p);await p.click('#stop')
   const before=await data()
   for(let i=0;i<36;i++){await p.click('#back');await wait(45)}
   const restored=await data()
   log({before,restored})
   assert.equal(restored.depth,before.depth-36)
   assert.ok(restored.spilled<before.spilled)
   await p.reload();await p.waitForFunction(()=>window.lab&&lab.metrics().cache>1)
   const after=await data();assert.equal(after.found,100);assert.equal(after.depth,0)
   p.once('dialog',d=>d.accept())
   await p.click('#prefs');await p.click('#clear')
   assert.equal((await data()).found,1)
   log('Discovery, spill, restore, persistent record and reset PASS');return
 }
 if(task==='input'){
   const alt=path.join(process.env.LOCALAPPDATA,'ms-playwright/webkit-2388/Playwright.exe')
   const other=await webkit.launch(!fs.existsSync(webkit.executablePath())&&fs.existsSync(alt)?{executablePath:alt}:{})
   try{
    for(const engine of [browser,other]){
     const tag=engine.browserType().name()
     const q=await engine.newPage({hasTouch:true,viewport:{width:390,height:844},deviceScaleFactor:2})
     q.on('pageerror',e=>log({tag,error:e.stack}))
     await prepare(q,url)
     await q.screenshot({path:path.join(out,tag+'-portrait.png')})
     const pinch=await q.evaluate(()=>{
       const canvas=document.querySelector('canvas')
       canvas.setPointerCapture=()=>{}
       const fire=(kind,k,x,y)=>canvas.dispatchEvent(new PointerEvent('pointer'+kind,{pointerType:'touch',pointerId:k,clientX:x,clientY:y}))
       const b=lab.metrics().box
       fire('down',1,134,400);fire('move',1,144,410);fire('down',2,244,410)
       const start=lab.metrics().box
       fire('move',1,94,410);fire('move',2,294,410)
       const zoom=lab.metrics().box
       fire('up',2,294,410);fire('move',1,108,413)
       const after=lab.metrics().box
       fire('up',1,108,413)
       fire('down',3,185,420);fire('down',4,205,420)
       for(let i=0;i<24;i++){fire('move',3,185-i*5,420);fire('move',4,205+i*5,420)}
       fire('up',3,70,420);fire('up',4,320,420)
       return {pan:start.x-b.x,scale:zoom.w/start.w,midpoint:Math.hypot(zoom.x-194-2*(start.x-194),zoom.y-410-2*(start.y-410)),endScale:after.w/zoom.w,rapid:lab.metrics().zoom}
     })
     log({tag,pinch})
     assert.ok(Math.abs(pinch.scale-2)<1e-6&&pinch.endScale===1&&pinch.midpoint<1e-6&&pinch.pan===10)
     await wait(600)
     await q.setViewportSize({width:844,height:390});await wait(500)
     await q.screenshot({path:path.join(out,tag+'-landscape.png')})
     await q.close()
     await require('./gestures.cjs')(engine,url,out,log)
    }
   }finally{await other.close()}
   return
 }
 if(task==='faults'){
   const info=await p.evaluate(async()=>await (await fetch('manifest.json')).json())
   const root=info.works.find(w=>w.id===info.start)
   for(const kind of ['delay','offline','image','json','rapid']){
     const q=await browser.newPage()
     const session=await q.context().newCDPSession(q)
     await session.send('Network.enable')
     await session.send('Network.setCacheDisabled',{cacheDisabled:true})
     if(kind==='delay')await session.send('Network.emulateNetworkConditions',{offline:false,latency:120,downloadThroughput:400000,uploadThroughput:200000})
     let failures=0,target
     await q.route('**/*',async route=>{
       const entry=route.request().url().split('/').pop()
       const match=info.works.find(w=>w.id!==root.id&&(kind==='json'?w.map===entry:w.image===entry))
       if(match&&['image','json'].includes(kind)){
         if(!target)target=match.id
         if(match.id===target){failures++;await route.fulfill({status:404,body:'missing'});return}
       }
       if(kind==='delay'&&match)await wait(390)
       await route.continue().catch(()=>{})
     })
     await prepare(q,url)
     if(kind==='offline')await q.context().setOffline(true)
     await start(q,'DISCOVERY',4)
     if(kind==='offline'){await wait(1050);await q.context().setOffline(false)}
     if(kind==='rapid'){
       await wait(300)
       await q.mouse.move(640,360)
       for(let i=0;i<60;i++)await q.mouse.wheel(0,i%10<6?-140:120)
     }
     await wait(8500)
     const m=await lab(q);log({kind,failures,target,m})
     if(['image','json'].includes(kind))assert.ok(failures===3&&m.depth>=1)
     if(kind!=='rapid')assert.ok(m.journey&&m.depth>0)
     await q.close()
   }
   log('fault tests PASS');return
 }
 if(task==='presets'){
   for(const preset of ['RELAX','STANDARD','SPEED','DISCOVERY','RANDOM','CINEMA','ENDLESS']){
     await prepare(p,url);await start(p,preset,3);await wait(7700)
     const m=await data()
     log({preset,m});assert.ok(m.depth>0&&m.journey&&!m.errors)
   }
   for(const name of ['LOW','STANDARD','HIGH','AUTO']){
     await settings(p,'#quality',name);await wait(850)
     const m=await data();log({quality:name,m})
     if(name!=='AUTO')assert.equal(m.quality,name)
   }
   return
 }
 if(task==='legacy'){
   const m=await data()
   assert.equal(m.mode,0);await start(p,'STANDARD',2);await wait(4500)
   const result=await data();log(result);assert.ok(result.depth>0&&!result.errors);return
 }
 throw Error(task)
}
