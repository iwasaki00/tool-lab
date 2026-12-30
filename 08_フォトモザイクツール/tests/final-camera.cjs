// Test-only clock and route injection. Run on a copy of the bundled artificial world.
const fs=require('fs'),path=require('path'),assert=require('node:assert/strict'),{chromium}=require('playwright')
const dir=process.argv[2],read=f=>JSON.parse(fs.readFileSync(path.join(dir,f),'utf8').replace(/^\uFEFF/,''))
async function compare(){
 const b=await chromium.launch()
 try{
  const p=await b.newPage({viewport:{width:960,height:540}})
  const script=fs.readFileSync('viewer/viewer.js','utf8').replace('const time=(performance.now()-zero8)/1000','const time=window.sampleTime')+
   '\nwindow.sample=(keys,t)=>{track8=keys;play8=true;hold8=false;next8=0;window.sampleTime=t;playback8();play8=false;return {id,x:(W/2-box.x)/box.w,y:(H/2-box.y)/box.h,z:box.w/base(id).w,r:camera.angle}};window.prime=k=>!!(resource(works.get(k).map)&&resource(works.get(k).image))'
  await p.route('http://localhost/**',r=>{
   const f=new URL(r.request().url()).pathname.slice(1)||'index.html'
   if(f==='viewer.js')return r.fulfill({body:script,contentType:'text/javascript'})
   return r.fulfill({path:path.resolve(fs.existsSync('viewer/'+f)?'viewer':'photo13',f)})
  })
  await p.goto('http://localhost/')
  const source=JSON.parse(fs.readFileSync('evidence/v0.8/route.json','utf8')).keys
  const keys=read('project.json').Track.map((k,i)=>({...k,aspect:source[i].aspect})),rows=read('camera.json')
  await p.waitForFunction(()=>window.sample!=null)
  const ids=[...new Set(keys.map(k=>k.id))]
  for(const id of ids)await p.waitForFunction(k=>window.prime(k),id,{timeout:10000})
  const obs=await p.evaluate(([keys,rows])=>rows.map(a=>sample(keys,a.t)),[keys,rows])
  const errors={x:0,y:0,z:0,r:0}
  let mismatch=0
  for(const [i,a] of rows.entries()){
   const o=obs[i]
   if(a.id!==o.id)mismatch++
   for(const k in errors)errors[k]=Math.max(errors[k],Math.abs(a[k]-o[k]))
  }
  const result={samples:rows.length,works:ids.length,rotationRad:Math.max(...keys.map(x=>Math.abs(x.r))),mismatch,errors}
  console.log(JSON.stringify(result))
  assert(!mismatch&&Math.max(...Object.values(errors))<1e-6&&result.rotationRad>.1&&result.works>=2)
 }finally{await b.close()}
}
compare().catch(e=>{console.error(e);process.exitCode=1})
