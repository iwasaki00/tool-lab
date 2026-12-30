const {chromium}=require('playwright'),fs=require('fs'),path=require('path'),assert=require('assert/strict')
async function run(){
 const b=await chromium.launch()
 try{
  const p=await b.newPage({viewport:{width:1400,height:800}})
  const errors=[],results=[]
  p.on('pageerror',e=>errors.push(e.message));p.on('dialog',d=>d.accept())
  p.setDefaultTimeout(5000)
  await p.route('http://localhost/**',r=>{
   const f=new URL(r.request().url()).pathname.slice(1)||'index.html'
   return r.fulfill({path:path.resolve(fs.existsSync('viewer/'+f)?'viewer':'photo13',f)})
  })
  await p.goto('http://localhost/');await p.click('#portal9')
  const click=a=>p.locator('[data-act="'+a+'"]:visible').first().click()
  for(const i of [2,4,5,6,7,8]){
   await click('game');await p.selectOption('#level9','CUSTOM');await p.fill('#max9','1')
   await click('mode:'+i)
   await p.waitForSelector('#tray9:visible')
   if(i===7){await p.waitForTimeout(5200);assert.equal(await p.locator('#tray9 canvas').count(),0)}
   let n=0
   while(await p.locator('#tray9:visible').count()&&n++<4){
    const a=await p.evaluate(()=>{
     const s=discoveryLab.state(),g=discoveryLab.graph,q=s.game,m=lab.metrics(),box=m.box,node=g.nodes.get(m.id)
     const t=q.targets.find((a,i)=>!q.found.includes(i))
     for(const v of g.photos.get(t.p).filter(v=>v.id===m.id)){
      const x=box.x+box.w*(v.i%node.cols+.5)/node.cols,y=box.y+box.h*(Math.floor(v.i/node.cols)+.5)/node.rows
      if(document.elementFromPoint(x,y)===document.querySelector('body>canvas'))return {x,y}
     }
    })
    assert(a);await p.mouse.click(a.x,a.y);await click('collect')
   }
   await p.waitForSelector('[data-act=next]')
   const result=await p.evaluate(()=>discoveryLab.state().recent[0])
   console.log(result.title,result.ok,result.found)
   assert(result.ok);results.push(result)
   await click('menu')
  }
  await click('game');await p.fill('#seconds9','5');await click('mode:8');await p.waitForTimeout(5300)
  assert.equal(await p.evaluate(()=>discoveryLab.state().recent[0].ok),false)
  assert.deepEqual(errors,[])
  fs.writeFileSync('evidence/v0.9/modes.json',JSON.stringify({results,timeout:true,errors},null,2))
 }finally{await b.close()}
}
run().catch(e=>{console.error(e);process.exitCode=1})
