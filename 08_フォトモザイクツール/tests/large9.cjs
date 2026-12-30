const {chromium}=require('playwright'),fs=require('fs'),path=require('path'),assert=require('assert/strict'),http=require('http')
async function run(){
 const root='lab/v7/web1000'
 const server=http.createServer((req,res)=>{
  const f=req.url.slice(1)||'index.html'
  if(!/^[a-zA-Z0-9_.-]+$/.test(f)||f.includes('..'))return res.writeHead(404).end()
  const p=path.join(fs.existsSync('viewer/'+f)?'viewer':root,f)
  if(!fs.existsSync(p))return res.writeHead(404).end()
  res.writeHead(200,{'content-type':({js:'text/javascript',css:'text/css',json:'application/json',html:'text/html',jpg:'image/jpeg'})[f.split('.').at(-1)]||'application/octet-stream','content-length':fs.statSync(p).size})
  if(req.method==='HEAD')res.end()
  else fs.createReadStream(p).pipe(res)
 })
 await new Promise(r=>server.listen(0,'127.0.0.1',r))
 const b=await chromium.launch()
 try{
  const p=await b.newPage({viewport:{width:1152,height:760}})
  const errors=[];let images=0
  p.on('pageerror',e=>{console.log(e);errors.push(e.message)})
  p.on('request',r=>{if(r.method()==='GET'&&r.url().endsWith('.jpg'))images++})
  await p.goto('http://127.0.0.1:'+server.address().port)
  const click=a=>p.locator('[data-act="'+a+'"]:visible').first().click({timeout:4000})
  await p.click('#portal9')
  await p.waitForSelector('[data-act=game]',{timeout:120000})
  const index=await p.evaluate(()=>({works:discoveryLab.graph.nodes.size,materials:discoveryLab.graph.photos.size,reachable:discoveryLab.graph.root.dist.size,...discoveryLab.stats}))
  index.imageGets=images;console.log(index,images);assert.equal(index.works,1000);assert(images<1000)
  await click('map');await click('menu');await click('debug');await click('test')
  const results=await p.evaluate(()=>discoveryLab.stats)
  await click('menu');await click('game')
  await p.selectOption('#level9','CUSTOM');await p.fill('#max9','1');await click('mode:1')
  await click('hint');await click('hint');await click('hint');await p.waitForSelector('#guide9:visible')
  const box=await p.locator('#guide9').boundingBox()
  const x=box.x+box.width/2,y=box.y+box.height/2
  if(await p.evaluate(([x,y])=>document.elementFromPoint(x,y)!==document.querySelector('body>canvas'),[x,y])){await p.mouse.move(576,380);await p.mouse.down();await p.mouse.move(576,200,{steps:8});await p.mouse.up();await p.waitForTimeout(250)}
  const a=await p.locator('#guide9').boundingBox()
  await p.mouse.move(a.x+a.width/2,a.y+a.height/2)
  for(let i=0;i<8;i++){
   await p.mouse.wheel(0,-295);await p.waitForTimeout(170)
   if(await p.locator('[data-act=next]').count())break
  }
  await p.waitForSelector('[data-act=next]',{timeout:4000})
  const solve=await p.evaluate(()=>discoveryLab.state().recent[0])
  assert(solve.ok);assert.equal(solve.steps,1);assert(!errors.length)
  console.log(solve)
  fs.writeFileSync('evidence/v0.9/large.json',JSON.stringify({index,images,results,solve},null,2))
 }finally{await b.close();server.close()}
}
run().catch(e=>{console.error(e);process.exitCode=1})
