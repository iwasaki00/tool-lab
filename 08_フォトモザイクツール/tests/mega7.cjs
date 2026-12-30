const fs=require('fs'),path=require('path'),{pathToFileURL}=require('url'),assert=require('node:assert/strict'),{chromium}=require('playwright')
async function run(browser,n,mode='COMPLETE TOUR'){
 const dir=n===13?fs.readFileSync('lab/v7/current.txt','utf8').trim()+'/web-after':'lab/v7/web'+n
 const q=await browser.newPage({viewport:{width:1080,height:720}})
 const errors=[],requests=[]
 q.on('pageerror',e=>{errors.push(e.message);console.error(e.message)})
 await q.route('http://localhost/**',r=>{
   let f=new URL(r.request().url()).pathname.slice(1)||'index.html'
   const file=path.join(['index.html','viewer.js'].includes(f)?'viewer':dir,f)
   requests.push({f,size:fs.statSync(file).size});return r.fulfill({path:file})
 })
 const start=Date.now()
 await q.goto('http://localhost/')
 const dom=Date.now()-start
 await q.waitForFunction(()=>window.lab&&lab.metrics().loaded>=2,undefined,{polling:'raf',timeout:10000})
 const initial={dom,ready:Date.now()-start,files:requests.length,bytes:requests.reduce((a,b)=>a+b.size,0)}
 assert(!requests.some(a=>a.f==='detail.json'))
 await q.evaluate(m=>{
   const el=document.querySelector('#routes');el.value=m;el.onchange()
   document.querySelector('#continue').checked=false;document.querySelector('footer input').value=6
   document.querySelector('#idle').checked=false;document.querySelector('#auto').click()
 },mode)
 const t=Date.now(),frames=[]
 let i=0
 while(Date.now()-t<60000){
   const a=await q.evaluate(()=>lab.metrics())
   frames.push([Date.now()-t,a.depth,a.found,a.mb,a.cache,a.transitionMs])
   if(n===13&&mode==='COMPLETE TOUR'&&i<320)await q.screenshot({path:'lab/v7/tour'+String(i++).padStart(3,'0')+'.jpg',quality:87})
   if(n===13&&a.found===13||a.depth>=(n===13?35:7)||!a.journey)break
   await q.waitForTimeout(n===13?85:200)
 }
 const result=await q.evaluate(()=>({metrics:lab.metrics(),status:document.querySelector('#tour').textContent,log:lab.journeyLog()}))
 await q.evaluate(()=>document.querySelector('#stop').click())
 const prefix='evidence/v0.7/web'+n+(mode==='COMPLETE TOUR'?'':mode.replaceAll(' ',''))
 await q.screenshot({path:prefix+'.png'})
 fs.writeFileSync(prefix+'.json',JSON.stringify({initial,errors,...result,frames,requests}))
 console.log(n,mode,initial,result.metrics,result.status,i)
 await q.close()
 assert.equal(errors.length+result.metrics.errors,0);assert(result.metrics.depth>=5)
}
async function main(){
 const browser=await chromium.launch()
 try{
 if(!process.argv[2]){
 const p='lab/v7/pyramid/',file=fs.readdirSync(p).find(x=>x.endsWith('-32000x32000-512'))
 const q=await browser.newPage({viewport:{width:1080,height:720}})
 await q.goto(pathToFileURL(path.resolve(p,file,'index.html')).href)
 for(let i=0;i<7;i++){
   await q.waitForTimeout(450)
   console.log(await q.locator('span').textContent())
   await q.screenshot({path:'evidence/v0.7/level'+i+'.png'})
   await q.locator('button').first().click()
 }
 await q.close()
 for(const n of [100,300,1000])await run(browser,n)
 }else for(const m of process.argv.slice(2))await run(browser,13,m)
 }finally{await browser.close()}
}
main().catch(e=>{console.error(e);process.exitCode=1})
