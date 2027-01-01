const {chromium}=require('../.tools/node_modules/playwright-core')
;(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true,args:['--use-fake-device-for-media-stream','--use-fake-ui-for-media-stream']})
 try{
 const page=await browser.newPage({viewport:{width:1440,height:1000}})
 page.on('pageerror',e=>console.log('error',e.message))
 page.on('console',e=>console.log(e.text().slice(0,240)))
 page.on('response',r=>{if(r.status()>=400)console.log(r.url(),r.status())})
 await page.addInitScript(()=>{
  navigator.mediaDevices.enumerateDevices=async()=>[{kind:'videoinput',deviceId:'synthetic',label:'テスト映像'}]
  navigator.mediaDevices.getUserMedia=async({video})=>{
   const c=document.createElement('canvas');c.width=video.width.ideal;c.height=video.height.ideal
   const ctx=c.getContext('2d')
   ctx.translate(c.width,0);ctx.scale(-c.width/640,c.height/480)
   const timer=setInterval(()=>{
    ctx.fillStyle='#15283a';ctx.fillRect(0,0,640,480)
    ctx.fillStyle='#60dec9';ctx.font='24px monospace'
    ctx.fillText('SYNTHETIC VIDEO',190,230)
    ctx.fillRect(110,260,performance.now()/10%420,4)
   },33)
   const stream=c.captureStream(30)
   const track=stream.getVideoTracks()[0],stop=track.stop.bind(track)
   track.stop=()=>{clearInterval(timer);stop()}
   window.disconnect=()=>stream.getVideoTracks()[0].dispatchEvent(new Event('ended'))
   return stream
  }
 })
 await page.goto(process.env.LAB_URL)
 await page.waitForSelector('text=ローカル接続')
 await page.click('#expert')
 await page.selectOption('#profile','BALANCED')
 await page.screenshot({path:'docs/home.png'})
 if(process.env.DEMO){
  await require('./demo.cjs')(page)
  return
 }
 if(process.env.BENCH){
  await page.click('[data-tab=lab]')
  await page.click('#bench')
  await page.waitForFunction(()=>!document.querySelector('#bench').disabled,null,{timeout:210000})
  const download=page.waitForEvent('download')
  await page.click('#export')
  await (await download).saveAs('docs/performance.json')
  console.log(await page.textContent('#report'),await page.locator('#results').innerText())
  await page.screenshot({path:'docs/lab.png',fullPage:true})
  return
 }
 await page.click('[data-tab=debug]')
 await page.click('#start')
 await page.waitForTimeout(6500)
 console.log(await page.textContent('#logs'),await page.textContent('#metrics'),await page.textContent('.stats'))
 await page.click('[data-tab=home]')
 await page.screenshot({path:'docs/camera.png'})
 if(!(Number(await page.textContent('#rec'))>0))throw Error('tracking')
 await page.click('[data-tab=debug]')
 await page.waitForTimeout(1200)
 console.log(await page.textContent('#metrics'))
 await page.screenshot({path:'docs/debug.png',fullPage:true})
 await page.evaluate(()=>window.disconnect())
 await page.waitForSelector('#cameraState:text("切断")')
 await page.click('[data-tab=practice]')
 await page.screenshot({path:'docs/practice.png'})
 await page.click('[data-tab=bind]')
 await page.locator('#actions select').first().selectOption('right')
 await page.waitForSelector('#conflict:text("重複あり")')
 await page.screenshot({path:'docs/assign.png'})
 await page.selectOption('#profile','DUAL HAND')
 if(await page.inputValue('#count')!=='2')throw Error('count')
 await page.click('[data-tab=home]')
 await page.selectOption('#mode','live')
 await page.click('[data-tab=cal]')
 if(await page.isEnabled('#go'))throw Error('calibration')
 await page.fill('#gain','1.6')
 await page.locator('#gain').blur()
 await page.waitForTimeout(400)
 await page.close()
 const reopened=await browser.newPage()
 await reopened.goto(process.env.LAB_URL)
 await reopened.waitForSelector('text=ローカル接続')
 await reopened.click('#expert')
 if(await reopened.locator('#actions select').first().inputValue()!=='right'||await reopened.inputValue('#profile')!=='DUAL HAND')throw Error('assignment')
 console.log('PASS profile bindings and guide')
 if(await reopened.inputValue('#gain')!=='1.6'||await reopened.inputValue('#mode')!=='practice')throw Error('settings')
 await reopened.click('#reset')
 await reopened.waitForTimeout(300)
 console.log('PASS calibration lock and settings roundtrip')
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
