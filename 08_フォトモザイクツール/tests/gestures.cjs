const assert=require('node:assert/strict')
async function check(browser,url,out,log){
 const p=await browser.newPage({viewport:{width:1000,height:700},hasTouch:true})
 const data=()=>p.evaluate(()=>lab.metrics())
 const wait=ms=>p.waitForTimeout(ms)
 await p.goto(url);await p.waitForFunction(()=>window.lab&&lab.metrics().cache>1)
 const start=await data()
 const geom=await p.evaluate(()=>{
   const b={x:70,y:45,w:1240,h:525}
   const c={X:.25,Y:.5,Width:.1,Height:.1,Crop:[.125,0,.75,1],MaterialId:'id'}
   const rel=lab.geometry(c,{layout:{CropMode:'cover'}})
   const un=lab.inverse(lab.rect(b,rel),rel)
   const contain=lab.geometry(c,{layout:{CropMode:'contain'},shapes:{id:2}})
   return {un,rel,contain}
 })
 assert.ok(Math.abs(geom.un.w-1240)<1e-7&&Math.abs(geom.un.x-70)<1e-6&&Math.abs(geom.contain.h-.05)<1e-5)
 await p.mouse.move(470,320)
 await p.mouse.wheel(0,-180);await wait(350)
 assert.ok((await data()).zoom>1.2)
 await p.mouse.down();await p.mouse.move(520,345);await p.mouse.up()
 await wait(150)
 const drag=await data();assert.ok(drag.box.x>470+(start.box.x-470)*drag.zoom+35)
 await p.click('#home');await p.mouse.dblclick(470,320);await wait(250)
 assert.ok((await data()).zoom>1.5)
 await p.click('#home');await p.mouse.move(470,320)
 for(let i=0;i<8;i++){await p.mouse.wheel(0,-200);await wait(110)}
 await p.waitForFunction(()=>lab.metrics().depth===1,null,{timeout:5000})
 const entered=await data()
 for(let i=0;i<3;i++){await p.mouse.wheel(0,20);await wait(90);await p.mouse.wheel(0,-20);await wait(90)}
 assert.equal((await data()).depth,1)
 for(let i=0;i<8;i++){await p.mouse.wheel(0,200);await wait(110)}
 await wait(300)
 const restored=await data()
 assert.equal(restored.depth,0)
 let drift=Math.hypot(restored.box.x-start.box.x,restored.box.y-start.box.y)
 assert.ok(drift<1)
 log({engine:browser.browserType().name(),drift,entered,restored})
 await p.setViewportSize({width:390,height:844});await p.click('#home')
 await p.evaluate(()=>{
   const c=document.querySelector('canvas')
   const fire=(type,id,x,y)=>c.dispatchEvent(new PointerEvent('pointer'+type,{pointerId:id,clientX:x,clientY:y,pointerType:'touch'}))
   c.setPointerCapture=()=>{}
   fire('down',11,145,422);fire('down',12,245,422);fire('move',11,95,422);fire('move',12,295,422)
   fire('up',11,95,422);fire('up',12,295,422)
 })
 await wait(120)
 assert.ok(Math.abs((await data()).zoom-2)<.01)
 await p.screenshot({path:out+'/mobile-'+browser.browserType().name()+'.png'})
 await p.setViewportSize({width:844,height:390});await wait(150)
 await p.click('#home');await p.click('#auto');await wait(800);await p.click('#auto')
 const paused=await data();await wait(300);assert.equal((await data()).zoom,paused.zoom)
 await p.click('#auto');await wait(700);assert.notEqual((await data()).zoom,paused.zoom)
 await p.click('#stop');assert.equal((await data()).journey,false)
 log(browser.browserType().name()+' gestures PASS')
}
module.exports=check
