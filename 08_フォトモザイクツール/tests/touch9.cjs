const fs=require('fs'),assert=require('node:assert/strict'),path=require('path')
const read=f=>JSON.parse(fs.readFileSync(f,'utf8').replace(/^\uFEFF/,''))
async function main(){
 const {webkit}=require('playwright')
 const dir=path.join(process.env.LOCALAPPDATA,'ms-playwright')
 const b=await webkit.launch({executablePath:path.join(dir,fs.readdirSync(dir).filter(x=>x.startsWith('webkit-')).sort().at(-1),'Playwright.exe')})
 const p=await b.newPage({viewport:{width:390,height:844},hasTouch:true,isMobile:true})
 let errors=[]
 p.on('pageerror',e=>errors.push(e.message))
 p.on('dialog',d=>d.accept())
 try{
  await p.route('http://localhost/**',async r=>{
   const f=new URL(r.request().url()).pathname.slice(1)||'index.html'
   return r.fulfill({path:path.resolve(fs.existsSync('viewer/'+f)?'viewer':'photo13',f)})
  })
  await p.goto('http://localhost/');await p.click('#portal9')
  const click=a=>p.locator('[data-act="'+a+'"]:visible').first().click({timeout:5000})
  await click('game');await click('mode:11')
  await p.waitForSelector('#tray9:visible')
  const gesture=await p.evaluate(()=>{
   const c=document.querySelector('body>canvas')
   const send=(type,id,x,y)=>c.dispatchEvent(new PointerEvent('pointer'+type,{clientX:x,clientY:y,pointerType:'touch',pointerId:id,bubbles:true}))
   // Synthetic pointers cannot be captured by WebKit.
   c.setPointerCapture=()=>{}
   send('down',1,140,400);send('down',2,240,400);send('move',1,70,400);send('move',2,310,400);send('up',1,70,400);send('up',2,310,400)
   const zoom=lab.metrics().zoom,x=lab.metrics().box.x
   send('down',3,180,390);send('move',3,216,390);send('up',3,216,390)
   return {zoom,pan:lab.metrics().box.x-x,hidden:document.querySelector('#panel9').hidden}
  })
  assert(gesture.zoom>2&&gesture.pan>30&&gesture.hidden)
  for(let i=0;i<2;i++){await p.touchscreen.tap(193,417);await click('collect')}
  const a=await p.evaluate(()=>Object.values(discoveryLab.state().photos))
  assert.equal(a.length,1);assert.equal(a[0].count,2)
  await click('pause')
  const t=await p.evaluate(()=>discoveryLab.state().game.ms)
  await p.waitForTimeout(400);assert.equal(await p.evaluate(()=>discoveryLab.state().game.ms),t)
  await click('pause');await click('menu');await click('book')
  await p.selectOption('#kind9','未発見')
  const scroll=await p.evaluate(()=>{const panel=document.querySelector('#panel9');panel.scrollTop=260;return panel.scrollTop})
  assert(scroll>0)
  assert.deepEqual(errors,[])
  console.log({gesture,scroll,duplicate:'2 selections = 1 photo',paused:true})
  fs.writeFileSync('evidence/v0.9/touch.json',JSON.stringify({gesture,scroll,duplicate:'2 selections = 1 photo',paused:true},null,2))
 }finally{await b.close()}
}
main().catch(e=>{console.error(e);process.exitCode=1})
