const fs=require('fs'),path=require('path'),assert=require('node:assert/strict')
const desktop={width:1152,height:720},portrait={width:390,height:844}
async function setup(page,url){
 await page.goto(url)
 await page.waitForFunction(()=>window.lab&&lab.metrics().cache>=2)
}
const start=({mode=3,preset='INFINITE FLIGHT',speed=2,curve=4,ring=true,clean=true,profile=0,turn=2})=>{
 const el=id=>document.getElementById(id)
 if(el('method').options[mode].disabled)throw Error('mode unavailable '+mode)
 lab.setMode(mode);el('preset').value=preset
 document.querySelector('footer input').value=speed
 el('around').checked=ring;el('profile').selectedIndex=profile
 el('curve').selectedIndex=curve;lab.tune.curve=curve;lab.tune.turnEvery=turn
 if(clean){el('title').hidden=el('level').hidden=true;el('view').click()}
 lab.replay()
}
async function bench({browser,url,log,out,wait,webkit,task}){
 const mobile=task==='v4mobile'
 const opts={viewport:mobile?portrait:desktop,deviceScaleFactor:mobile?2:1,hasTouch:mobile,isMobile:mobile}
 let b=browser
 if(mobile)b=await webkit.launch(fs.existsSync(webkit.executablePath())?{}:{executablePath:path.join(process.env.LOCALAPPDATA,'ms-playwright/webkit-2388/Playwright.exe')})
 try{
 for(const mode of mobile?[3,4]:[0,1,2,3,4]){
  const q=await b.newPage(opts)
  q.on('pageerror',e=>log({error:String(e)}))
  await setup(q,url)
  await q.evaluate(start,{mode,speed:2,clean:false,preset:'ENDLESS'})
  await wait(15000)
  const result=await q.evaluate(()=>lab.report())
  log({mobile,requested:mode,...result})
  console.log(mode,result.mode,result.stats.fps,result.depth,result.errors)
  await q.screenshot({path:path.join(out,mode+'.png')})
  if(mobile){
   const interaction=await q.evaluate(async()=>{
    const c=document.querySelector('canvas'),m=lab.metrics()
    c.setPointerCapture=()=>{}
    const emit=(type,i,x,y)=>c.dispatchEvent(new PointerEvent('pointer'+type,{pointerType:'touch',pointerId:i,clientX:x,clientY:y,bubbles:true}))
    emit('down',1,150,422);emit('down',2,240,422)
    emit('move',1,105,422);emit('move',2,285,422)
    emit('up',1,105,422);emit('up',2,285,422)
    return [lab.metrics().box.w/m.box.w,lab.metrics().journey]
   })
   await q.setViewportSize({width:844,height:390});await wait(500)
   log({interaction,landscape:await q.evaluate(()=>lab.report().canvas)})
   await q.screenshot({path:path.join(out,mode+'-wide.png')})
  }
  await q.close()
 }
 }finally{if(mobile)await b.close()}
}
async function checks({p,out,wait,log,browser,url}){
 const report=()=>p.evaluate(()=>lab.report())
 await p.screenshot({path:path.join(out,'web.png')})
 await p.evaluate(start,{mode:4,clean:false})
 await wait(4200)
 const e=await report();log(e)
 assert.equal(e.mode,4);assert(e.textures>1&&e.gpuMiB<=48&&e.depth>0)
 await p.click('#prefs');await wait(350)
 await p.screenshot({path:path.join(out,'lab.png')})
 await p.click('#debug');await wait(400)
 await p.screenshot({path:path.join(out,'debug.png')})
 await p.evaluate(()=>{window.lose=document.querySelector('.compositor').getContext('webgl2').getExtension('WEBGL_lose_context');lose.loseContext()})
 await p.waitForFunction(()=>lab.report().mode===3&&lab.report().contextLost)
 await p.evaluate(()=>lose.restoreContext())
 await p.waitForFunction(()=>lab.report().contextLost===false)
 await p.evaluate(()=>lab.setMode(4));await wait(600)
 const restored=await report();assert(restored.textures>0)
 await p.evaluate(()=>lab.setMode(3));assert.equal((await report()).textures,0)
 await p.evaluate(start,{preset:'SPIRAL',speed:2})
 await p.waitForFunction(()=>lab.metrics().depth>=1)
 const reverse=await p.evaluate(()=>{
  document.querySelector('#stop').click()
  const a=lab.report(),x=a.box.x,y=a.box.y
  document.querySelector('#back').click()
  const b=lab.report()
  return {angle:a.cam.angle,after:b.cam.angle,drift:a.drift,depth:b.depth}
 })
 assert(reverse.angle!==0&&reverse.angle===reverse.after&&reverse.depth===0&&reverse.drift<1e-7)
 await p.evaluate(start,{preset:'BOOMERANG',speed:4})
 await p.waitForFunction(()=>lab.metrics().depth===2)
 await p.waitForFunction(()=>lab.metrics().depth===0)
 await p.waitForFunction(()=>lab.metrics().depth===1)
 await p.evaluate(start,{preset:'FREE CAMERA'})
 await p.keyboard.down('w');await wait(400);await p.keyboard.up('w')
 assert((await report()).zoom>1)
 await p.mouse.move(512,350);await p.mouse.wheel(0,150);await wait(200)
 assert(!(await report()).journey)
 const q=await browser.newPage({viewport:desktop})
 await q.addInitScript(()=>{const orig=HTMLCanvasElement.prototype.getContext;HTMLCanvasElement.prototype.getContext=function(type,...args){return type==='webgl2'?null:orig.call(this,type,...args)}})
 await setup(q,url);await q.evaluate(()=>lab.setMode(4))
 assert.equal(await q.evaluate(()=>lab.metrics().mode),3)
 await q.close()
 log({reverse,restored:restored.textures,boomerang:true,free:true,fallback:true})
}
module.exports=async ctx=>{
 if(ctx.task==='v4detail')return require('./detail4.cjs')(ctx)
 if(ctx.task==='v4checks')return checks(ctx)
 if(ctx.task==='v4video')return require('./video4.cjs')({...ctx,setup,start,desktop,portrait})
 return bench(ctx)
}
