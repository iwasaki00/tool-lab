const pw=require('playwright'),fs=require('fs'),path=require('path'),assert=require('assert/strict'),exec=require('child_process').execFileSync
const read=p=>JSON.parse(fs.readFileSync(p,'utf8').replace(/^\uFEFF/,''))
async function run(engine){
 const wk=engine==='webkit',cache=path.join(process.env.LOCALAPPDATA,'ms-playwright')
 const binary=fs.readdirSync(cache).filter(x=>x.startsWith(wk?'webkit-':'ffmpeg-')).sort().at(-1)
 const browser=await pw[engine].launch(wk?{executablePath:path.join(cache,binary,'Playwright.exe')}:{})
 const viewport=wk?{width:390,height:844}:{width:1280,height:800}
 const ctx=await browser.newContext({viewport,hasTouch:wk,isMobile:wk,...(wk?{}:{recordVideo:{dir:'lab/v9',size:viewport}})})
 const p=await ctx.newPage();p.setDefaultTimeout(7000)
 let errors=[],grown=false,bad=false
 p.on('pageerror',e=>{console.log('pageerror',e);errors.push(e.message)})
 p.on('dialog',d=>d.accept())
 const m=read('photo13/manifest.json'),first=m.works.find(w=>w.id===m.start),map=read('photo13/'+first.map)
 const extra=m.works.find(w=>w.id!==m.start)
 await p.route('http://localhost/**',async r=>{
  const f=new URL(r.request().url()).pathname.slice(1)||'index.html'
  if(f==='manifest.json')return r.fulfill({json:{...m,works:grown?m.works:m.works.filter(w=>w!==extra)}})
  if(bad&&f===extra.image)return r.fulfill({status:404})
  return r.fulfill({path:path.resolve(fs.existsSync('viewer/'+f)?'viewer':'photo13',f)})
 })
 const click=a=>p.locator('[data-act="'+a+'"]:visible').first().click()
 const shot=async n=>{await p.waitForTimeout(450);if(!wk)await p.screenshot({path:'evidence/v0.9/'+n+'.png'})}
 const enter=async()=>{await p.goto('http://localhost/');await p.locator('#portal9').click();await p.waitForSelector('[data-act="game"]')}
 try{
  await enter();await click('game')
  await p.check('#exact9')
  
  await p.selectOption('#level9','CUSTOM')
  await p.fill('#max9','1')
  await click('mode:0');await p.waitForSelector('#tray9:visible')
  await p.waitForFunction(()=>document.querySelector('#tray9 canvas')?.getContext('2d').getImageData(24,24,1,1).data[3]>0)
  await shot('hunt')
  const target=await p.evaluate(()=>discoveryLab.state().game.targets[0])
  assert.equal(target.id,first.id)
  assert.equal(await p.evaluate(()=>Object.keys(discoveryLab.state().photos).length),0)
  await click('enlarge');await p.waitForTimeout(400);await click('close');await click('hint');await click('hint');await click('hint')
  const area=await p.locator('#guide9').boundingBox()
  if(!area)await p.waitForTimeout(200)
  const tile=await p.locator('#guide9').boundingBox()
  let x=tile.x+tile.width/2,y=tile.y+tile.height/2
  if(await p.evaluate(([x,y])=>document.elementFromPoint(x,y)!==document.querySelector('body>canvas'),[x,y])){await p.mouse.move(viewport.width/2,viewport.height/2);await p.mouse.down();await p.mouse.move(viewport.width/2,viewport.height/2-160,{steps:8});await p.mouse.up();y-=160}
  if(!wk){
   await p.mouse.move(x,y)
   await p.mouse.wheel(0,-480);await p.waitForTimeout(350)
   await p.mouse.wheel(0,-380);await p.waitForTimeout(400)
   await p.mouse.click(x,y)
  }else await p.touchscreen.tap(x,y)
  await p.waitForTimeout(450);await click('collect')
  await p.waitForSelector('[data-act="next"]')
  await p.waitForTimeout(1500);await shot('clear')
  const route=await p.evaluate(()=>discoveryLab.state().route)
  assert(route.keys.length>=2)
  if(!wk)fs.writeFileSync('evidence/v0.9/route.json',JSON.stringify(route))
  await click('book');await click('photo:'+target.p);await click('fav:'+target.p);await click('book');await shot('collection')
  await click('menu');await click('dash');await click('menu');await click('map');await shot('map')
  await click('menu');await click('game');await click('mode:5');await shot('daily')
  await click('menu');await click('game');await click('mode:6');await shot('bingo')
  await click('pause');await p.waitForTimeout(350);await click('pause')
  await p.evaluate(()=>discoveryLab.save())
  const before=await p.evaluate(()=>discoveryLab.state().game)
  assert.equal(before.mode,6)
  await enter();await click('resume')
  assert.deepEqual(await p.evaluate(()=>discoveryLab.state().game.targets),before.targets)
  await click('menu')
  const download=p.waitForEvent('download');await click('backup')
  const file=await (await download).path()
  const chooser=p.waitForEvent('filechooser');await click('restore');await (await chooser).setFiles(file)
  await p.waitForSelector('[data-act="resume"]')
  if(wk){await p.setViewportSize({width:844,height:390});await p.waitForTimeout(300)}
  grown=true
  await enter();assert.equal(await p.locator('[data-act="resume"]').count(),0)
  await click('book');await shot('growth')
  assert(await p.evaluate(k=>discoveryLab.state().photos[k].fav,target.p))
  assert.equal(await p.evaluate(()=>discoveryLab.graph.nodes.size),m.works.length)
  bad=true;await enter();assert.equal(await p.evaluate(()=>discoveryLab.stats.missing),1)
  assert.deepEqual(errors,[])
  console.log(engine,'PASS',route.keys.length,await p.evaluate(()=>discoveryLab.stats))
 }catch(e){console.log(engine,await p.locator('body').innerText().then(s=>s.slice(-480)));throw e}
 finally{await ctx.close();await browser.close()}
 if(!wk)exec('ffmpeg',['-loglevel','error','-y','-i',await p.video().path(),'-an','-c:v','libx264','-pix_fmt','yuv420p','-crf','19','evidence/v0.9/play.mp4'])
}
(async()=>{for(const e of process.argv.slice(2))await run(e)})().catch(e=>{console.error(e);process.exitCode=1})
