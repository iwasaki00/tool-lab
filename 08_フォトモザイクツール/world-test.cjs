const {chromium,webkit}=require('playwright'),fs=require('fs'),path=require('path'),http=require('http')
const [dir,out,task]=process.argv.slice(2)
fs.mkdirSync(out,{recursive:true})
const server=http.createServer((req,res)=>{
 const name=req.url.slice(1)||'index.html'
 if(!/^[a-zA-Z0-9._-]+$/.test(name)||name.includes('..'))return res.writeHead(404).end()
 const file=path.join(dir,name)
 if(!fs.existsSync(file))return res.writeHead(404).end()
 res.setHeader('Content-Type',({js:'text/javascript',json:'application/json',css:'text/css',html:'text/html',jpg:'image/jpeg',png:'image/png'})[name.split('.').pop()])
 fs.createReadStream(file).pipe(res)
})
const log=x=>{fs.appendFileSync(path.join(out,'data.jsonl'),JSON.stringify(x)+'\n')}
const wait=ms=>new Promise(r=>setTimeout(r,ms))
server.listen(0,'127.0.0.1',async()=>{
 let browser
 try{
 const url='http://127.0.0.1:'+server.address().port
 browser=await chromium.launch({args:['--disable-background-timer-throttling','--disable-renderer-backgrounding']})
 const p=await browser.newPage({viewport:{width:1152,height:720}})
 p.on('pageerror',e=>log({error:String(e)}))
 const data=()=>p.evaluate(()=>({...lab.metrics(),blank:window.blank,checks:window.checks}))
 await p.goto(url);await p.waitForFunction(()=>window.lab&&lab.metrics().cache>1,null,{timeout:10000})
 await p.evaluate(()=>{
  window.blank=0;window.checks=0
  const a=document.createElement('canvas');a.width=8;a.height=6
  const c=a.getContext('2d',{willReadFrequently:true})
  let prev=-1
  function test(){
   const depth=lab.metrics().depth
   if(depth!==prev){
     prev=depth
     c.drawImage(document.querySelector('canvas'),0,0,8,6)
     const pixels=c.getImageData(0,0,8,6).data
     let sum=0
     for(let i=0;i<pixels.length;i+=4)sum+=pixels[i]+pixels[i+1]+pixels[i+2]
     window.checks++;if(sum<144||sum>254*144)window.blank++
   }
   requestAnimationFrame(test)
  }
  test()
 })
 if(task.startsWith('v4'))return await require('./v4-test.cjs')({p,browser,webkit,chromium,log,task,out,wait,url,data})
 if(task==='long'||task==='smoke'){
  await p.locator('input').first().evaluate(e=>e.value=3)
  await p.selectOption('#preset','ENDLESS')
  await p.click('#auto')
  const t=Date.now(),seconds=task==='long'?1800:12,step=task==='long'?10:1
  for(let i=step;i<=seconds;i+=step){
   await wait(Math.max(1,t+i*1000-Date.now()))
   const m=await data()
   const report=await p.evaluate(()=>lab.report?.())
   if(report)fs.writeFileSync(path.join(out,'report.json'),JSON.stringify(report,null,2))
   log({seconds:(Date.now()-t)/1000,...m})
   if(i===step&&(!m.journey||m.mode!==3||m.errors||m.depth<1&&step>1))throw Error('initial failure')
  }
  console.log(await data())
 }else await require('./world-cases.cjs')({p,browser,webkit,chromium,log,task,out,wait,url,data})
 }catch(e){log({error:e.stack});console.error(e);process.exitCode=1}finally{if(browser)await browser.close();server.close()}
})
