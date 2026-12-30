const {chromium,webkit}=require('playwright'),path=require('path'),fs=require('fs')
const out='evidence/v0.4'
fs.mkdirSync(out,{recursive:true})
async function run(engine,dpr){
 const alt=path.join(process.env.LOCALAPPDATA,'ms-playwright/webkit-2388/Playwright.exe')
 const browser=await engine.launch(engine===webkit&&!fs.existsSync(webkit.executablePath())?{executablePath:alt}:{})
 try{
 const q=await browser.newPage({viewport:engine===webkit?{width:390,height:844}:{width:1152,height:720},deviceScaleFactor:dpr})
 q.on('pageerror',console.error)
 await q.route('http://localhost/**',r=>{
  const file=r.request().url().split('/').pop()||'index.html'
  if(!/^[\w.-]+$/.test(file)||!fs.existsSync('photo13/'+file))return r.abort()
  let body=fs.readFileSync('photo13/'+file)
  if(file==='viewer.js'){
   body=body.toString().replace("const r=await fetch(url","const r=await fetch(url").replace("if(window.createImageBitmap)","timing('fetch',t);const decodeStart=performance.now();if(window.createImageBitmap)").replace('size=data.width','timing("decode",decodeStart);size=data.width')
   .replace("const v=metrics()","const debugT=performance.now();const v=metrics()")
   .replace("\n}\nconst points",'\n timing("ui",debugT)\n}\nconst points')
   .replace("resize();reset();requestAnimationFrame(frame)",'')
   body+='\nconst marks=window.marks={};function timing(name,start){let x=marks[name]??=[0,0,0];const d=performance.now()-start;x[0]++;x[1]+=d;x[2]=Math.max(x[2],d)}\n'
   for(const name of ['saveRecord','pushFrame','visit','rect','travel','trim','tint','draw','render','resource','hybrid','metrics','tickStats']){
     body+='const orig'+name+'='+name+';'+name+'=function(...args){const t=performance.now();try{return orig'+name+'(...args)}finally{timing("'+name+'",t)}}\n'
   }
   body+='resize();reset();requestAnimationFrame(frame)'
  }
  return r.fulfill({body,contentType:({html:'text/html',js:'text/javascript',json:'application/json',css:'text/css',png:'image/png',jpg:'image/jpeg'})[file.split('.').pop()]})
 })
 let gc=[]
 let client
 if(engine===chromium){
  client=await q.context().newCDPSession(q)
  client.on('Tracing.dataCollected',e=>gc.push(...e.value.filter(v=>/MajorGC|MinorGC/.test(v.name)&&v.dur).map(v=>v.dur/1000)))
  await client.send('Tracing.start',{categories:'v8,devtools.timeline',transferMode:'ReportEvents'})
 }
 await q.goto('http://localhost/')
 await q.waitForFunction(()=>window.lab&&lab.metrics().cache>=2)
 const info=await q.evaluate(()=>{
   window.long=[]
   if(PerformanceObserver.supportedEntryTypes.includes('longtask'))new PerformanceObserver(l=>long.push(...l.getEntries().map(e=>e.duration))).observe({type:'longtask'})
   const gl=document.createElement('canvas').getContext('webgl2')
   const ext=gl?.getExtension('WEBGL_debug_renderer_info')
   return {longTask:PerformanceObserver.supportedEntryTypes.includes('longtask'),gpu:ext?gl.getParameter(ext.UNMASKED_RENDERER_WEBGL):!!gl}
 })
 await q.locator('input').first().evaluate(e=>e.value=2)
 await q.click('#auto')
 await q.waitForTimeout(6500)
 await q.click('#debug')
 await q.waitForTimeout(6000)
 const data=await q.evaluate(()=>({marks,long,stats:lab.metrics(),width:document.querySelector('canvas').width,height:document.querySelector('canvas').height}))
 if(client){const done=new Promise(r=>client.once('Tracing.tracingComplete',r));await client.send('Tracing.end');await done}
 console.log(engine.name(),dpr,info,data.stats.avgFPS,data.stats.maxFrame)
 fs.writeFileSync(out+'/baseline-'+engine.name()+dpr+'.json',JSON.stringify({info,...data,gc:client?gc:null},null,2))
 }finally{await browser.close()}
}
;(async()=>{await run(chromium,1);await run(webkit,2);await run(webkit,1)})().catch(e=>{console.error(e);process.exitCode=1})
