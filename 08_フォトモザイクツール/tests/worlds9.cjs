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
   if(f==='manifest.json'){
    const m=require('../photo13/manifest.json')
    const links=new Set(require('../photo13/'+m.works.find(w=>w.id===m.start).map).layout.Cells.map(c=>c.NextWorkId))
    const select=m.works.filter(w=>w.id!==m.start&&links.has(w.id)).slice(0,3)
    return r.fulfill({json:{...m,works:[m.works.find(w=>w.id===m.start),...select]}})
   }
   return r.fulfill({path:path.resolve(fs.existsSync('viewer/'+f)?'viewer':'photo13',f)})
  })
  await p.goto('http://localhost/');await p.click('#portal9')
  const click=a=>p.locator('[data-act="'+a+'"]:visible').first().click()
  for(const i of [3,9,10]){
   await click('game');await p.selectOption('#level9','CUSTOM');await p.fill('#max9','1')
   await click('mode:'+i);await p.waitForSelector('#tray9:visible')
   let n=0
   while(await p.locator('#tray9:visible').count()&&n++<4){
    if(n>1)await click('home')
    await p.waitForTimeout(250)
    const a=await p.evaluate(()=>{
     const s=discoveryLab.state(),g=discoveryLab.graph,q=s.game,m=lab.metrics(),box=m.box,node=g.nodes.get(m.id)
     const t=q.targets.find((a,i)=>!q.found.includes(i)),j=node.edges.get(t.id)
     return {x:box.x+box.w*(j%node.cols+.5)/node.cols,y:box.y+box.h*(Math.floor(j/node.cols)+.5)/node.rows,steps:q.steps}
    })
    if(a.y>610){await p.mouse.move(700,400);await p.mouse.down();await p.mouse.move(700,190,{steps:8});await p.mouse.up();a.y-=210}
    await p.mouse.move(a.x,a.y)
    for(let k=0;k<9;k++){
     await p.mouse.wheel(0,-290);await p.waitForTimeout(160)
     if(await p.evaluate(steps=>(discoveryLab.state().game?.steps??99)>steps,a.steps))break
    }
   }
   await p.waitForSelector('[data-act=next]')
   const result=await p.evaluate(()=>discoveryLab.state().recent[0])
   console.log(result.title,result.ok,result.found)
   assert(result.ok);results.push(result);await click('menu')
  }
  assert.deepEqual(errors,[])
  fs.writeFileSync('evidence/v0.9/worlds.json',JSON.stringify({results,errors},null,2))
 }finally{await b.close()}
}
run().catch(e=>{console.error(e);process.exitCode=1})
