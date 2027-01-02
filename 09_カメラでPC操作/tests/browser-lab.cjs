const assert=require('node:assert/strict')
module.exports=async(page,send)=>{
 const click=s=>page.locator(s).click()
 const pause=n=>page.waitForTimeout(n)
 const sample=async(p,ms=200)=>{await page.evaluate(v=>window.ch.postMessage(v),p);await pause(ms)}
 const tab=async name=>page.locator('#bcTabs button').getByText(name,{exact:true}).click()
 const text=id=>page.locator('#'+id).innerText()
 const snap=name=>page.screenshot({path:'docs/'+name+'-023.png'})
 await snap('home');await click('#openBrowser')
 await click('.bcPanel summary');await click('#bcReset');await click('.bcPanel summary')
 await page.selectOption('#bc-base','hybrid');await page.selectOption('#bc-lock','C')
 await page.evaluate(()=>document.querySelector('.settingsPane').scrollTop=0)
 await click('#bcGo')
 await page.waitForSelector('#bcReading:text("右手")')
 await page.evaluate(()=>document.querySelector('.brand').textContent='合成映像 ・ 疑似入力　／　v0.2.3')
 const video=process.env.VIDEO?await record(page):null
 try{
  await sample({x:.40,y:.42});await send({x:.297,y:.395})
  await snap('drag')
  await send({pinch:true});await pause(600)
  console.log('hold',await text('bcState'),await text('bcNote'))
  assert.match(await text('bcState'),/つかみました/)
  await snap('held')
  await sample({pinch:false},65);await sample({pinch:true})
  assert.match(await text('bcState'),/つかみました/)
  for(let i=1;i<=16;i++)await sample({x:.297+.413*i/16,y:.395+.119*i/16},110)
  await pause(400)
  await send({pinch:false});console.log('drop',await text('bcScore'),await text('bcNote'))
  assert.match(await text('bcScore'),/成功 1 \/ 1　/)
  await sample({x:.57});await sample({x:.44});await send({x:.297,y:.395})
  await send({pinch:true});await pause(300)
  await send({side:null});await pause(500)
  console.log('loss',await text('bcScore'),await text('bcNote'))
  assert.match(await text('bcScore'),/途中解除 1/)
  await send({side:'Right',pinch:false})
  await click('#bcShow');await snap('results');await pause(1200)
  assert.match(await text('bcTable'),/認識消失/)
  const download=page.waitForEvent('download')
  await click('#bcExport');await (await download).saveAs('docs/trial-023.json')
  await click('#bcHide')
  await page.locator('#bcTabs button').filter({hasText:'BUTTON'}).click()
  await snap('button')
  const d=page.waitForEvent('download');await click('#rSave');await (await d).saveAs('.tools/replay.json')
  await click('#replay');await page.setInputFiles('#rFile','.tools/replay.json')
  await page.waitForSelector('#rInfo:text("再判定")');await click('#rFail');await page.locator('#rSeek').press('ArrowLeft');await snap('replay');console.log('review',await text('rInfo'))
  assert.match(await text('rInfo'),/再判定/)
  await pause(900);await click('#rBack')
  await click('#pCal');await snap('calibration')
  await page.setInputFiles('#pIn',{name:'test.json',mimeType:'application/json',buffer:Buffer.from(JSON.stringify({name:'テスト',side:'Right',camera:'camera',date:'2027',values:{enter:.23,exit:.45}}))})
  await page.waitForSelector('#pStatus:text("保存しました")');await click('#pApply')
  assert.equal(await page.inputValue('#bc-enter'),'0.23')
  await click('#undo23');assert.equal(await page.inputValue('#bc-enter'),'0.32')
  await click('#pCal');await click('#pDelete');await click('#pBack')
  await page.evaluate(()=>document.querySelector('.settingsPane').scrollTop=0)
  await page.selectOption('#bc-pointer','D');assert.equal(await page.inputValue('#bc-click'),'move')
  await page.selectOption('#bc-click','dwell');await click('#bcGo')
  await page.waitForSelector('#bcReading:text("右手")')
  await send({x:.39,y:.35});await send({x:.36,y:.23});await sample({y:.12});await sample({x:.29,y:.005},500)
  await snap('dwell');await pause(1500);console.log('dwell',await text('bcScore'),await text('bcReading'))
  assert.match(await text('bcScore'),/成功 1 \/ 1　/)
  await click('#panic');assert.equal(await text('bcState'),'緊急停止')
  await pause(800)
 }finally{if(video)await video()}
 if(process.env.MEASURE){
  await click('#pCal');await click('#bcGo')
  const finish=async()=>page.waitForFunction(()=>!document.querySelector('#pMeasure').disabled,null,{timeout:8500})
  for(let i=0;i<8;i++){
   await send({n:i===6?0:4,side:'Right',x:.42,y:.4,pinch:[2,5].includes(i),middle:i===4})
   await click('#pMeasure')
   if(i===3)for(let j=0;j<5;j++){await send({pinch:true});await send({pinch:false})}
   if(i===6){await pause(1300);await send({n:4})}
   if(i===5||i===7)for(const [x,y] of [[.25,.19],[.64,.19],[.64,.5],[.25,.5]])await send({x,y})
   await finish();console.log('step',i+1,await text('pStatus'))
  }
  await snap('measured');await click('#pSave');await click('#pApply');await click('#pCal');await click('#pDelete')
  await click('#diag');await click('#pMeasure');await finish();console.log(await text('pResults'));await click('#pBack');await click('#bcGo')
 }
 await click('#compare23');await page.selectOption('#bcTask','細かな調整');assert.equal(await page.locator('.dropzone').evaluate(e=>e.style.width),'12%')
 await click('#endTask')
 const checks=await page.evaluate(async()=>{
  const {Surface}=await import('/scenes.mjs')
  const s=new Surface(document.querySelector('#surface')),passed=[]
  const expect=(v,label)=>{if(!v)throw Error(label);passed.push(label)}
  function at(selector){
   const el=s.el.querySelector(selector),r=el.getBoundingClientRect(),a=s.el.getBoundingClientRect()
   s.point((r.left+r.width/2-a.left)/a.width,(r.top+r.height/2-a.top)/a.height)
  }
  const hit=k=>at('[data-hit="'+k+'"]')
  s.load('BUTTON')
  for(const k of ['left','right','double']){hit(k);expect(s.execute(k),k)}
  hit('near1');expect(!s.execute('left'),'misclick')
  s.load('DRAG');hit('card');s.execute('down');hit('drop');expect(s.execute('up'),'drag')
  s.load('SCROLL');s.point(.5,.65);expect(s.execute('vertical',60),'vertical')
  at('.reel');expect(s.execute('horizontal',90),'horizontal')
  s.load('MENU');hit('check');expect(s.execute('left')&&s.checked,'check')
  s.load('SLIDER');hit('range0');s.execute('down');s.point(.7,.5);expect(s.execute('up')&&+s.el.querySelector('input').value>60,'slider')
  s.load('FILE');hit('file0');s.execute('left');hit('file1');s.execute('down');hit('dir1');expect(s.execute('up')&&s.files.filter(f=>f.folder===1).length===2,'file')
  return passed
 })
 console.log('PASS DOM',checks)
 await click('#menu')
 await click('#welcome [data-easy=learn]')
 for(let i=0;i<13;i++)await click('#forward')
 await click('#forward')
 await page.waitForSelector('#browserLab:visible')
 console.log('PASS guided LAB entry')
}
async function record(page){
 const {spawn}=require('node:child_process'),{once}=require('node:events')
 const ff=spawn('ffmpeg',['-hide_banner','-loglevel','error','-y','-use_wallclock_as_timestamps','1','-f','image2pipe','-vcodec','mjpeg','-i','pipe:0','-vf','fps=15,scale=1280:720','-pix_fmt','yuv420p','-c:v','libx264','-preset','veryfast','-crf','20','-movflags','+faststart','docs/precision-demo.mp4'],{stdio:['pipe','ignore','inherit'],windowsHide:true})
 let running=true
 const loop=(async()=>{while(running){
  const image=await page.screenshot({type:'jpeg',quality:85})
  if(!ff.stdin.write(image))await once(ff.stdin,'drain')
  await page.waitForTimeout(65)
 }})()
 return async()=>{running=false;await loop;ff.stdin.end();if((await once(ff,'exit'))[0])throw Error('ffmpeg')}
}
