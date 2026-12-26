const {chromium,webkit}=require('playwright'),fs=require('fs'),path=require('path'),http=require('http')
const dir=path.resolve(process.argv[2]),out=path.resolve(process.argv[3])
fs.mkdirSync(out,{recursive:true})
const server=http.createServer((req,res)=>{
 const name=req.url.slice(1)||'index.html'
 if(!/^[a-zA-Z0-9.-]+$/.test(name)||name.includes('..'))return res.writeHead(404).end()
 const file=path.join(dir,name)
 if(!fs.existsSync(file))return res.writeHead(404).end()
 res.setHeader('Content-Type',({js:'text/javascript',json:'application/json',css:'text/css',html:'text/html',jpg:'image/jpeg',png:'image/png'})[name.split('.').pop()])
 fs.createReadStream(file).pipe(res)
})
const log=x=>fs.appendFileSync(path.join(out,'browser.txt'),JSON.stringify(x)+'\n')
const wait=ms=>new Promise(r=>setTimeout(r,ms))
server.listen(0,'127.0.0.1',async()=>{
 let browser
 try{
 const url='http://127.0.0.1:'+server.address().port
 const long=process.argv[4]==='long'
 if(process.argv[4]==='check'){
   for(const engine of [chromium,webkit]){
     const alt=path.join(process.env.LOCALAPPDATA,'ms-playwright/webkit-2388/Playwright.exe')
     browser=await engine.launch(engine===webkit&&!fs.existsSync(webkit.executablePath())&&fs.existsSync(alt)?{executablePath:alt}:{})
     try{await require('./gestures.cjs')(browser,url,out,log)}
     catch(e){log(e.stack);process.exitCode=1}
     finally{await browser.close()}
   }
   return
 }
 browser=await chromium.launch({args:['--disable-background-timer-throttling','--disable-renderer-backgrounding']})
 const p=await browser.newPage({viewport:{width:1152,height:720},...long?{}:{recordVideo:{dir:out,size:{width:1152,height:720}}}})
 p.on('pageerror',e=>log(String(e)))
 const data=()=>p.evaluate(()=>lab.metrics())
 await p.goto(url);await p.waitForFunction(()=>window.lab&&lab.metrics().cache>1)
 await p.locator('input').evaluate(e=>e.value=2)
 await p.click('#auto')
 if(long){
  const t=Date.now()
  for(let i=1;i<=60;i++){
   await wait(Math.max(1,t+i*10000-Date.now()))
   log({seconds:(Date.now()-t)/1000,...await data()})
  }
 }else{
  await wait(5100);await p.screenshot({path:path.join(out,'web.png')})
  await p.click('#debug')
  for(let mode=0;mode<3;mode++){
   await p.selectOption('select',{index:mode})
   let a=[]
   for(let j=0;j<12;j++){await wait(500);a.push(await data())}
   log({mode,a})
  }
  await p.close()
 }
 }catch(e){log(String(e));process.exitCode=1}finally{if(browser)await browser.close();server.close()}
})
