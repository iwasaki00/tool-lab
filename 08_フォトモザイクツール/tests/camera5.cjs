const fs=require('fs'),assert=require('node:assert/strict'),path=require('path'),{chromium}=require('playwright')
;(async()=>{
 const {Camera}=await import('../viewer/camera.js')
 const result=[]
 for(let framing of [false,true])for(const [w,h,aspect,startRatio] of [[1152,720,1.5,1.5],[1152,720,.65,1.7],[390,844,1.8,.8]]){
  const camera=new Camera(),from={x:0,y:(h-w/startRatio)/2,w,h:w/startRatio}
  const route={from,t:0,c:{X:17/18,Y:0,Width:1/18,Height:1/14}},tune={framing,pan:1,curve:4,accel:1,decel:1,still:0,dwell:0}
  let old=from,peak=0,margin=0,frames=0
  for(let i=0;i<1200;i++){
   const b=camera.advance({route,dt:16.667,w,h,preset:'INFINITE FLIGHT',speed:1,tune,base:from,aspect,ready:true,end:.93,depth:1})
   camera.sample(b,old,w,h,16.667,1,w);old=b;peak=Math.max(peak,Math.abs(camera.vx))
   if(b.w>=w&&b.h>=h){frames++;if(b.x>.01||b.y>.01||b.x+b.w<w-.01||b.y+b.h<h-.01)margin++}
   if(route.t>=3100)break
  }
  assert(route.t>=3100);assert(Math.abs(old.w/old.h-aspect)<1e-6)
  result.push({framing,w,h,aspect,startRatio,peak,margin,frames})
 }
 console.log(result)
 const browser=await chromium.launch()
 try{
 const p=await browser.newPage({viewport:{width:1152,height:720}})
 const errors=[];p.on('pageerror',e=>errors.push(e.message))
 await p.route('http://localhost/**',r=>{
   let f=new URL(r.request().url()).pathname.slice(1)||'index.html'
   return r.fulfill({path:path.join(fs.existsSync('viewer/'+f)?'viewer':'photo13',f)})
 })
 await p.goto('http://localhost/');await p.waitForFunction(()=>window.lab&&lab.metrics().loaded>=2)
 assert.equal(await p.locator('#preset option').count(),13)
 await p.evaluate(()=>{document.querySelector('#preset').value='INFINITE FLIGHT';document.querySelector('footer input').value=2;lab.replay()})
 await p.waitForFunction(()=>lab.metrics().depth>=5)
 const a=await p.evaluate(()=>{document.querySelector('#stop').click();return lab.report()})
 await p.screenshot({path:'evidence/v0.5/viewer.png'})
 await p.evaluate(()=>document.querySelector('#back').click())
 const b=await p.evaluate(()=>lab.metrics())
 assert.equal(b.depth,a.depth-1);assert(a.drift<1e-7&&a.errors===0&&!errors.length)
 fs.writeFileSync('evidence/v0.5/camera.json',JSON.stringify({result,errors,a,b},null,2))
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
