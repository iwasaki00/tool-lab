const path=require('path')
module.exports=async({browser,url,log,wait,out,setup,start,desktop,portrait})=>{
 async function film(name,size,run,mobile=false){
  const q=await browser.newPage({viewport:size,isMobile:mobile,hasTouch:mobile,recordVideo:{dir:out,size}})
  q.on('pageerror',e=>log({name,error:String(e)}))
  const video=q.video()
  try{await run(q)}finally{await q.close();await video.saveAs(path.join(out,name+'.webm'));await video.delete()}
  console.log(name)
 }
 async function compare(name,options,labels){
  await film(name,{width:1440,height:664},async q=>{
   await q.setContent('<style>body{margin:0;background:#101a29;color:#83ead4;font:600 18px system-ui}main{display:flex;text-align:center;line-height:44px}iframe{border:0;display:block}</style><main>'+labels.map(v=>'<div>'+v+'<iframe src="'+url+'" width="720" height="620"></iframe></div>').join('')+'</main>')
   const parts=q.frames().slice(1)
   await Promise.all(parts.map(f=>f.waitForFunction(()=>window.lab&&lab.metrics().loaded>=2)))
   await Promise.all(parts.map((f,i)=>f.evaluate(start,{speed:1,profile:1,...options[i]})))
   await wait(10800)
   for(const f of parts)log({name,...await f.evaluate(()=>lab.report())})
  })
 }
 if(!process.env.ONLY_RETURN){
 await compare('01-render',[{mode:3},{mode:4}],['D   /   CANVAS','E   /   WEBGL2'])
 await compare('02-detail',[{ring:false},{ring:true}],['CENTER','CENTER + NEIGHBORS'])
 await compare('03-motion',[{curve:0},{curve:4}],['ORIGINAL','CONTINUOUS'])
 }
 for(const [i,preset] of ['INFINITE FLIGHT','DREAM','SPIRAL','BOOMERANG','CINEMA PRO'].entries()){
  if(process.env.ONLY_RETURN&&preset!=='BOOMERANG')continue
  const name='0'+(4+i)+'-'+preset.replace(' ','-')
  await film(name,desktop,async q=>{
   await setup(q,url);await q.evaluate(start,{preset,speed:preset==='BOOMERANG'?1.5:1})
   await wait(13200);log({name,...await q.evaluate(()=>lab.report())})
  })
 }
 if(process.env.ONLY_RETURN)return
 await film('09-touch',portrait,async q=>{
   await setup(q,url);await wait(850)
   const c=await q.context().newCDPSession(q)
   const send=(type,pts)=>c.send('Input.dispatchTouchEvent',{type,touchPoints:pts.map(([x,y],id)=>({id,x,y}))})
   for(const [initial,final] of [[20,125],[25,108],[120,42]]){
    for(let i=0;i<=36;i++){
     const d=initial+(final-initial)*i/36
     await send(i?'touchMove':'touchStart',[[195-d,422],[195+d,422]])
     await wait(22)
    }
    await send('touchEnd',[]);await wait(650)
    log({touchZoom:await q.evaluate(()=>lab.metrics().zoom)})
   }
   await q.tap('#home');await q.tap('#auto');await wait(5000)
 },true)
 for(let curve=0;curve<5;curve++){
  const name='curve-'+curve
  await film(name,{width:896,height:630},async q=>{
   await setup(q,url)
   await q.evaluate(start,{curve,speed:1.5})
   await wait(9800)
   log({name,...await q.evaluate(()=>({...lab.report(),samples:lab.camera.samples}))})
  })
 }
}
