const fs=require('fs'),path=require('path'),crypto=require('crypto'),assert=require('node:assert/strict')
const {chromium}=require('playwright')
const dst=process.argv[2]
const js=['index.html','style.css','gpu.js','camera.js','viewer.js','lab.js','discovery.js','hunt.js','game.json']
const digest=file=>crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex')
const data=dir=>JSON.parse(fs.readFileSync(path.join(dir,'checksums.json'),'utf8').replace(/^\ufeff/,''))
async function test(){
 const browser=await chromium.launch()
 try{
 for(const dir of ['bank100','world10','world30','world100','photo13','web10'].filter(Boolean)){
  const root=dir==='web10'||dir.startsWith('lab')?dir:path.join(dst,dir)
  if(root!==dir){
    const hashes=data(root)
    for(const [k,value] of Object.entries(hashes))assert.equal(digest(path.join(root,k)),value,k)
    for(const f of js)assert.equal(digest(path.join(root,f)),digest(path.join('viewer',f)))
  }
  const q=await browser.newPage({viewport:{width:1080,height:670}})
  const errors=[]
  q.on('pageerror',e=>errors.push(e.message))
  await q.route('http://localhost/**',route=>{
   const f=new URL(route.request().url()).pathname.slice(1)||'index.html'
   return route.fulfill({path:path.join(dir==='web10'&&js.includes(f)?'viewer':root,f)})
  })
  await q.goto('http://localhost/')
  await q.waitForFunction(()=>window.lab&&lab.metrics().loaded>=2)
  if(dir==='photo13'){
   await q.mouse.move(550,342)
   for(let i=0;i<3;i++)await q.mouse.wheel(0,-260)
   await q.waitForFunction(()=>lab.metrics().displayPx>=128,null,{timeout:6000})
   console.log('HYBRID detail',await q.evaluate(()=>lab.metrics().displayPx))
  }
  await q.evaluate(()=>{document.querySelector('footer input').value=3;lab.replay()})
  await q.waitForFunction(()=>lab.metrics().depth>=2,null,{timeout:8500})
  await q.waitForFunction(()=>!document.querySelector('#portal9').hidden)
  const m=await q.evaluate(()=>lab.metrics())
  if(dir==='photo13'){
   await q.evaluate(()=>document.querySelector('#stop').click())
   for(let i=0;i<9;i++){
    await q.mouse.wheel(0,300);await q.waitForTimeout(120)
    if(await q.evaluate(d=>lab.metrics().depth<d,m.depth))break
   }
   assert(await q.evaluate(d=>lab.metrics().depth<d,m.depth))
   console.log('reverse zoom OK')
  }
  assert.equal(m.errors,0);assert.equal(errors.length,0)
  console.log(dir,'depth',m.depth,'mode',m.mode,'OK')
  await q.close()
 }
 }finally{await browser.close()}
}
test().catch(e=>{console.error(e);process.exitCode=1})
