const {chromium}=require('playwright'),fs=require('fs'),path=require('path'),assert=require('node:assert/strict')
async function test(){
 const browser=await chromium.launch()
 try{
  const q=await browser.newPage({viewport:{width:1280,height:720}})
  const errors=[]
  q.on('pageerror',e=>{errors.push(e.message);console.error(e.message)})
  await q.route('http://localhost/**',r=>{
   let f=new URL(r.request().url()).pathname.slice(1)||'index.html'
   return r.fulfill({path:path.join(['index.html','viewer.js','camera.js','gpu.js','lab.js','style.css'].includes(f)?'viewer':'photo13',f)})
  })
  await q.goto('http://localhost/')
  await q.waitForFunction(()=>window.lab&&lab.metrics().loaded>=2)
  const click=id=>q.evaluate(id=>document.getElementById(id).click(),id)
  await q.evaluate(()=>{document.querySelector('footer input').value=2;document.querySelector('#routes').value='DISCOVERY';document.querySelector('#idle').checked=false})
  await click('record8');await click('auto')
  await q.waitForFunction(()=>lab.metrics().depth>=1,null,{timeout:20000})
  await click('pause8');await q.waitForTimeout(120);await click('pause8')
  await q.waitForFunction(()=>lab.metrics().depth>=3,null,{timeout:25000})
  await click('stop');await click('back');await q.waitForTimeout(300)
  await click('end8')
  const dl=q.waitForEvent('download');await click('save8')
  await (await dl).saveAs('evidence/v0.8/route.json')
  const a=JSON.parse(fs.readFileSync('evidence/v0.8/route.json'))
  await click('prefs');await q.waitForTimeout(300)
  await q.evaluate(()=>document.querySelector('#record8').scrollIntoView())
  await q.screenshot({path:'evidence/v0.8/web.png'})
  await click('play8');await q.waitForTimeout(a.keys.at(-1).t*1000+900)
  const end=await q.evaluate(()=>lab.metrics())
  console.log(a.keys.length,a.keys.at(-1).t,end.id,a.keys.at(-1).id,end.errors,errors)
  assert.equal(end.id,a.keys.at(-1).id);assert.equal(end.errors+errors.length,0)
  assert(a.keys.some(k=>k.action==='link'));assert(a.keys.some(k=>k.action==='return'))
 }finally{await browser.close()}
}
test().catch(e=>{console.error(e);process.exitCode=1})
