const fs=require('fs')
const read=dir=>fs.readFileSync('evidence/v0.4/'+dir+'/data.jsonl','utf8').trim().split('\n').map(s=>JSON.parse(s))
const round=v=>typeof v==='number'?Number(v.toFixed(3)):v
const row=(...a)=>console.log('|'+a.map(round).join('|')+'|')
for (const d of ['pc-final','mobile-final']){
 for(const m of read(d)){
  if(!m.stats)continue
  const {fps,p50,p95,p99,max,over50,over100,times,meanLayers,changes}=m.stats
  row(d,'ABCDE'[m.mode],fps,p50,p95,p99,max,over50,over100,m.mb,m.gpuMiB,m.textures,meanLayers,changes,m.canvas,m.errors)
  row('ms','ABCDE'[m.mode],...['fetch','decode','render','upload','transition','fade'].map(k=>times[k]?.mean??'—'))
 }
}
for(const v of read('video').filter(v=>v.samples)){
 const x=v.cam.crossings
 row(v.name,x.length,x.reduce((a,[p,q])=>a+Math.abs(q-p),0)/x.length,v.cam.stops,v.cam.turns,v.cam.stillMs,v.cam.wideMs,...[0,1,2].map(i=>Math.max(...v.samples.map(a=>Math.abs(a[i])))))
}
const logs=read('long')
console.log('1000 reached',logs.find(v=>v.depth>=1000).seconds)
for (const k of ['cache','mb','drift','scaleDelta'])row(k,Math.min(...logs.map(a=>a[k])),Math.max(...logs.map(a=>a[k])),logs.at(-1)[k])
for (const d of ['check4','video','long','mobile-final','pc-final'])console.log(d,read(d).filter(v=>v.error))
