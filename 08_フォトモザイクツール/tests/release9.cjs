const fs=require('fs'),path=require('path'),crypto=require('crypto'),assert=require('node:assert/strict')
const {chromium}=require('playwright')
const dst='dist/PhotoMosaicLab-0.9.0-win-x64'
const js=['index.html','style.css','gpu.js','camera.js','viewer.js','lab.js','discovery.js','hunt.js','game.json']
const digest=file=>crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex')
const data=dir=>JSON.parse(fs.readFileSync(path.join(dir,'checksums.json'),'utf8').replace(/^\ufeff/,''))
async function test(){
 const browser=await chromium.launch()
 try{
 for(const dir of ['bank100','world10','world30','world100','photo13','web10',process.argv[2]].filter(Boolean)){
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
  await q.evaluate(()=>{document.querySelector('footer input').value=3;lab.replay()})
  await q.waitForFunction(()=>lab.metrics().depth>=2,null,{timeout:8500})
  await q.waitForFunction(()=>!document.querySelector('#portal9').hidden)
  const m=await q.evaluate(()=>lab.metrics())
  assert.equal(m.errors,0);assert.equal(errors.length,0)
  console.log(dir,'depth',m.depth,'mode',m.mode,'OK')
  await q.close()
 }
 }finally{await browser.close()}
}
test().catch(e=>{console.error(e);process.exitCode=1})
