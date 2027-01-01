module.exports=async (page,send)=>{
 const {spawn}=require('node:child_process'),{once}=require('node:events')
 const click=s=>page.locator(s).click()
 await page.evaluate(()=>{
  document.querySelector('.brand').textContent='操作例　／　合成映像・疑似入力'
 })
 const ff=spawn('ffmpeg',['-hide_banner','-loglevel','error','-y','-use_wallclock_as_timestamps','1','-f','image2pipe','-vcodec','mjpeg','-i','pipe:0','-vf','fps=15,scale=1280:720','-pix_fmt','yuv420p','-c:v','libx264','-preset','veryfast','-crf','20','-movflags','+faststart','docs/easy-demo.mp4'],{stdio:['pipe','ignore','inherit'],windowsHide:true})
 let running=true
 const record=(async()=>{
  while(running){
   const jpg=await page.screenshot({type:'jpeg',quality:90})
   if(!ff.stdin.write(jpg))await once(ff.stdin,'drain')
   await page.waitForTimeout(55)
  }
 })()
 try{
  await page.waitForTimeout(1700)
  await click('#welcome [data-easy=free]')
  await page.waitForTimeout(1400)
  await click('#power')
  await send({n:4})
  await page.waitForTimeout(1200)
  async function sweep(x,y,x2,y2){
   for(let i=1;i<=25;i++){
    await page.evaluate(p=>window.ch.postMessage(p),{x:x+(x2-x)*i/25,y:y+(y2-y)*i/25})
    await page.waitForTimeout(65)
   }
  }
  await sweep(.5,.5,.68,.35);await sweep(.68,.35,.36,.5)
  await page.waitForTimeout(1500)
  await page.selectOption('#pointer','B');await send({n:4,x:.5,y:.38})
  await sweep(.5,.38,.29,.38);await page.waitForTimeout(1200)
  await page.selectOption('#pointer','A');await send({n:2,x:.39})
  await page.waitForTimeout(1900)
  await send({n:1,x:.45});await sweep(.45,.38,.36,.50)
  await page.waitForTimeout(1800)
  await click('#traceButton');await page.waitForTimeout(2000);await click('#dismiss')
  await click('#panic');await page.waitForTimeout(1500)
 }finally{
  running=false;await record;ff.stdin.end()
  if((await once(ff,'exit'))[0])throw Error('ffmpeg')
 }
}
