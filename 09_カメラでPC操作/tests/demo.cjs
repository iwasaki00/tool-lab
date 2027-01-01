// Only the mock host uses this test fixture. No video or OS device is opened.
module.exports=async page=>{
 const {spawn}=require('node:child_process')
 const {once}=require('node:events')
 await page.route('**/tracker.mjs',route=>route.fulfill({contentType:'text/javascript',body:`
 let start
 onmessage=({data})=>{
  if(data.delegate){postMessage({ready:true});return}
  data.image.close()
  start??=data.time
  const t=(data.time-start)/1000, x=.52+.15*Math.sin(t*1.3),y=.44+.1*Math.cos(t)
  const p=(dx,dy)=>({x:x+dx,y:y+dy,z:0})
  const a=[p(-.108,.44),p(-.05,.4),p(.015,.33),p(.065,.25),p(.118,.18)]
  for(let i=0;i<4;i++){
   const dx=-i*.071
   a.push(p(dx,.23),p(dx,.145),p(dx,.077),p(dx,0))
   if(i>0)a.splice(-2,2,p(dx,.216),p(dx-.02,.275))
  }
  if(t%4>2.9&&t%4<3.25){a[4]=p(.012,0);a[3]=p(.064,.117)}
  postMessage({frame:data.frame,ms:0,landmarks:[a],handedness:[[{categoryName:'Left',score:.98}]]})
 }
 `}))
 await page.click('[data-tab=home]')
 await page.evaluate(()=>{
  document.querySelector('.brand').textContent='DEMO　／　合成映像・疑似ランドマーク'
 })
 const ff=spawn('ffmpeg',['-hide_banner','-loglevel','error','-y','-use_wallclock_as_timestamps','1','-f','image2pipe','-vcodec','mjpeg','-i','pipe:0','-vf','fps=15,scale=1152:800','-pix_fmt','yuv420p','-c:v','libx264','-preset','veryfast','-crf','21','-movflags','+faststart','docs/demo.mp4'],{stdio:['pipe','ignore','inherit'],windowsHide:true})
 let running=true
 const record=(async()=>{
  while(running){
   const jpg=await page.screenshot({type:'jpeg',quality:86})
   if(!ff.stdin.write(jpg))await once(ff.stdin,'drain')
   await page.waitForTimeout(70)
  }
 })()
 try{
  await page.waitForTimeout(1700)
  await page.click('[data-tab=home]')
  await page.click('#start')
  await page.waitForSelector('#stable:text("人差し指だけ")')
  await page.waitForTimeout(4100)
  await page.click('#go')
  await page.waitForTimeout(5600)
  await page.click('#stop')
  await page.click('#end')
  await page.click('[data-tab=bind]')
  await page.screenshot({path:'docs/assign.png'})
  await page.waitForTimeout(1700)
 }finally{
  running=false;await record;ff.stdin.end()
  if((await once(ff,'exit'))[0])throw Error('ffmpeg')
 }
}
