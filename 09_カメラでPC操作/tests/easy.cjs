const {chromium}=require('../.tools/node_modules/playwright-core')
const assert=require('node:assert/strict')
;(async()=>{
 const b=await chromium.launch({channel:'msedge',headless:true})
 try{
 const page=await b.newPage({viewport:{width:1366,height:768}})
 page.setDefaultTimeout(6000)
 page.on('pageerror',e=>console.log('ERROR',e.message))
 await page.addInitScript(()=>{
  navigator.mediaDevices.enumerateDevices=async()=>[]
  navigator.mediaDevices.getUserMedia=async()=>{
   const v=document.createElement('canvas');v.width=640;v.height=480
   const ctx=v.getContext('2d');setInterval(()=>{ctx.fillStyle='#132335';ctx.fillRect(0,0,640,480)},40)
   return v.captureStream(25)
  }
  const arc=CanvasRenderingContext2D.prototype.arc
  CanvasRenderingContext2D.prototype.arc=function(x,y,r,...rest){
   if(this.canvas.id==='board'&&r===6)window.cursor=[x,y]
   return arc.call(this,x,y,r,...rest)
  }
  window.ch=new BroadcastChannel('fixture')
 })
 await page.route('**/tracker.mjs',r=>r.fulfill({contentType:'text/javascript',body:`
 let opt={side:'Right',n:1,x:.5,y:.5}
 new BroadcastChannel('fixture').onmessage=e=>Object.assign(opt,e.data)
 self.onmessage=({data})=>{
  if(data.delegate){postMessage({ready:true});return}
  data.image.close()
  const {side,n,x,y,pinch,score}=opt
  const p=(dx,dy)=>({x:1-x+dx,y:y+dy,z:0})
  const a=[p(-.075,.36),p(-.02,.31),p(.03,.24),p(.08,.17),p(.13,.10)]
  for(let i=0;i<4;i++){
   const dx=-i*.06
   a.push(p(dx,.21),p(dx,.12),p(dx,.06),p(dx,0))
   if(i>=n)a.splice(-2,2,p(dx,.19),p(dx-.02,.24))
  }
  if(opt.middle)a[4]=p(-.05,0);else if(pinch)a[4]=p(.012,0)
  postMessage({frame:data.frame,ms:0,landmarks:side?[a]:[],handedness:side?[[{categoryName:side,score:score??.98}]]:[]})
 }`}))
 await page.goto(process.env.LAB_URL)
 const click=s=>page.locator(s).click()
 const send=async patch=>{await page.evaluate(p=>window.ch.postMessage(p),patch);await page.waitForTimeout(420)}
 const report=async tag=>console.log(tag,await page.evaluate(()=>[...['handInfo','stable','banner'].map(k=>document.getElementById(k).textContent),window.cursor]))
 await page.waitForSelector('text=ローカル接続')
 if(process.env.BROWSER_TEST){await require('./browser-lab.cjs')(page,send);return}
 if(process.env.FILM){await require('./film.cjs')(page,send);return}
 if(!process.env.BASELINE){
  await page.screenshot({path:'docs/start-021.png'})
  await click('#welcome [data-easy=free]')
  await click('#power')
  await page.waitForFunction(()=>!!document.querySelector('#field').dataset.cursor)
  const cursor=async()=>JSON.parse(await page.locator('#field').getAttribute('data-cursor')||'null')
  const feedback=async()=>page.locator('#feedback').innerText()
  await send({n:4,x:.61});assert.ok((await cursor())[0]>.6)
  console.log('PASS C',await cursor(),await feedback())
  for(const [width,height] of [[1920,1200],[1366,768],[1024,575],[914,490]]){
   await page.setViewportSize({width,height})
   const rects=await page.evaluate(()=>['feed','field','feedback','bottom'].map(id=>{const {top,bottom,left,right}=document.getElementById(id).getBoundingClientRect();return [id,top,bottom,left,right]}))
   console.log(width,height,rects)
   assert.ok(rects.every(([,t,b,l,r])=>t>=0&&b<=height+1&&l>=0&&r<=width+1))
   if(width===1366)await page.screenshot({path:'docs/practice-021.png'})
  }
  await page.setViewportSize({width:1366,height:768})
  await send({side:'Left'});assert.equal(await cursor(),null)
  console.log('PASS lock',await feedback())
  await click('#relock');await send({side:'Left'});assert.ok(await cursor())
  await page.selectOption('#choose','Right');await send({})
  assert.match(await feedback(),/設定した手/)
  await page.selectOption('#choose','Auto');await send({side:'Right',y:.34})
  await page.selectOption('#pointer','B');await send({x:.5});await send({x:.62})
  assert.ok((await cursor())[0]>.6);console.log('PASS B',await cursor())
  await page.selectOption('#pointer','A');await send({n:2})
  assert.match(await feedback(),/中指/);await send({n:1,x:.45});assert.ok(await cursor())
  console.log('PASS A',await feedback())
  await click('#traceButton');await page.screenshot({path:'docs/trace-021.png'});await click('#dismiss')
  await click('#panic');await send({x:.57});assert.equal(await cursor(),null)
  console.log('PASS panic',await feedback())
  await click('#menu');await click('#welcome [data-easy=check]');await click('#power');await send({n:4});await send({n:4})
  console.log('check',await feedback())
  await page.screenshot({path:'docs/check-021.png'})
  await click('#menu')
  await click('#welcome [data-easy=learn]')
  await click('#power')
  const passed=async n=>{
   await page.waitForSelector('#easy.pass',{timeout:20000})
   console.log('PASS step',n,await feedback())
  }
  await passed(1);await click('#forward');await send({n:4});await passed(2)
  await page.screenshot({path:'docs/learn-021.png'})
  await page.check('#advance')
  await page.waitForFunction(()=>document.getElementById('stepNo').textContent.includes('3 / 14'))
  await page.uncheck('#advance')
  await send({x:.41,y:.33});await send({x:.57,y:.48});await passed(3)
  await click('#forward');await send({x:.5});await send({x:.36});await passed(4)
  await click('#forward');await send({n:1});await passed(5)
  await click('#forward');await send({x:.36,y:.5});await passed(6)
  await click('#forward');await send({pinch:false})
  await page.evaluate(()=>window.ch.postMessage({pinch:true}));await page.waitForTimeout(230);await send({pinch:false})
  await passed(7)
  await click('#forward');await send({pinch:false});await send({pinch:true});await send({})
  await send({x:.50});await send({x:.65});await send({pinch:false});await passed(8)
  await click('#forward');await send({n:2});await send({y:.39});await passed(9)
  await click('#forward');await click('#panic');await passed(10)
  await click('#forward');await send({});await passed(11)
  await click('#forward');await send({side:'Left'});await passed(12)
  await click('#forward');await send({});await send({side:null});await send({side:'Left'});await passed(13)
  await click('#forward');await send({});assert.match(await feedback(),/ブラウザー練習/)
  console.log('PASS explicit boundary')
  await click('#menu');await click('#welcome [data-easy=range]');await click('#power');await page.waitForTimeout(480)
  for(const [x,y] of [[.5,.45],[.32,.3],[.68,.3],[.32,.59],[.68,.59]]){
   await send({x,y,n:1});await click('#playBtn')
  }
  await send({});console.log('range',await feedback())
  assert.match(await feedback(),/提案/)
  await click('#playBtn');await page.waitForTimeout(250)
  assert.equal(await page.inputValue('#width'),'36')
  await click('#menu');await click('#expert');await click('#reset')
  await page.waitForTimeout(300)
 }else{
  await click('#reset');await click('#start');await page.waitForTimeout(500)
  await send({side:'Left'});await click('#go');await report('wrong hand')
  await send({side:'Right',n:4});await click('#go');await send({x:.62});await report('open')
  await send({n:1,x:.51});await send({x:.37});await report('point')
  console.log('rectangles',await page.evaluate(()=>['preview','board','go'].map(k=>{const r=document.getElementById(k).getBoundingClientRect();return [k,r.top,r.bottom]})))
  await send({side:null});await send({side:'Right',x:.50});await report('return')
  await click('#go');await send({x:.59});await report('restart')
  await page.selectOption('#method','rel');await send({x:.42});await report('settings')
  await click('#reset')
 }
 }catch(e){console.log(await pageText());throw e}
 finally{await b.close()}
 async function pageText(){return (await b.contexts()[0].pages()[0].locator('body').innerText()).slice(0,650)}
})().catch(e=>{console.error(e);process.exitCode=1})
