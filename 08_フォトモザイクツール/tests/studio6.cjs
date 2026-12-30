const fs=require('fs'),path=require('path'),assert=require('node:assert/strict'),{chromium}=require('playwright')
async function main(){
const root=fs.readFileSync('evidence/v0.6/demo.txt','utf8').trim()
const m=JSON.parse(fs.readFileSync(root+'/manifest.json'))
const levels=JSON.parse(fs.readFileSync(root+'/detail.json'))
const variants=new Set()
for(const w of m.works){
 const map=JSON.parse(fs.readFileSync(root+'/'+w.map)).layout
 for(const c of map.Cells)if(c.DetailId){const v=levels[c.DetailId+'-FFFFFF-0'];assert(fs.existsSync(root+'/'+v[0].src));variants.add(v[0].src)}
}
assert(variants.size>0)
const browser=await chromium.launch()
try{
const q=await browser.newPage({viewport:{width:1080,height:720}})
const errors=[],requests=new Set()
q.on('pageerror',e=>errors.push(e.message))
await q.route('http://localhost/**',route=>{
const f=new URL(route.request().url()).pathname.slice(1)||'index.html';requests.add(f)
return route.fulfill({path:path.join(['index.html','viewer.js'].includes(f)?'viewer':root,f)})})
await q.goto('http://localhost/')
await q.waitForFunction(()=>window.lab&&lab.metrics().loaded>=2)
await q.evaluate(()=>{document.querySelector('#preset').value='DISCOVERY';document.querySelector('footer input').value=2;lab.replay()})
const start=Date.now(),frames=[]
for(let i=0;i<220;i++){
 const status=await q.evaluate(()=>lab.metrics())
 frames.push({ms:Date.now()-start,id:status.id,depth:status.depth})
 await q.screenshot({path:'lab/v6/zoom'+String(i).padStart(3,'0')+'.jpg',quality:91})
 if(status.depth>=3&&status.found>=2||status.depth>=7)break
 await q.waitForTimeout(40)
}
const a=await q.evaluate(()=>{document.querySelector('#stop').click();return lab.metrics()})
await q.screenshot({path:'evidence/v0.6/viewer.png'})
await q.evaluate(()=>document.querySelector('#back').click())
const b=await q.evaluate(()=>lab.metrics())
const journey=await q.evaluate(()=>lab.journeyLog())
fs.writeFileSync('evidence/v0.6/visits.json',JSON.stringify(journey))
assert(Object.values(journey.visits).reduce((a,b)=>a+b,0)>=3)
const seen=[...variants].filter(v=>requests.has(v)).length
const result={variants:variants.size,seen,depth:a.depth,back:b.depth,errors,mode:a.mode,found:a.found,frames}
console.log({...result,frames:frames.length})
fs.writeFileSync('evidence/v0.6/journey.json',JSON.stringify(result))
fs.writeFileSync('lab/v6/zoom.txt',frames.map((r,i)=>"file 'zoom"+String(i).padStart(3,'0')+".jpg'\nduration "+((frames[i+1]?.ms??r.ms+500)-r.ms)/1000).join('\n'))
assert(a.depth>=3&&a.depth===b.depth+1&&errors.length===0&&seen>0)
}finally{await browser.close()}
}
main().catch(e=>{console.error(e);process.exitCode=1})
