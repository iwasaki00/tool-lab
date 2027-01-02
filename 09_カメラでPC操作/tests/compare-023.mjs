import {Motion,initial,fixed} from '../app/web/precision.mjs'
import {defaults} from '../app/web/engine.mjs'
import {presets} from '../app/web/grip.mjs'
import {compare} from '../app/web/review.mjs'
import fs from 'node:fs'
const {frames}=JSON.parse(fs.readFileSync('.tools/replay.json'))
const comparisons=[]
for(const hold of [390,900]){
 const decisions=compare(frames,{...presets,hold})
 comparisons.push({hold,frames:frames.length,down:decisions.filter(r=>r.action==='down').length,up:decisions.filter(r=>r.action==='up').length,cancel:decisions.filter(r=>r.action==='cancel').length})
}
const offsets={},deformation={}
for(const lock of ['A','B','C','D']){
 const history=[0,50,100,140].map((t,i)=>({t,xy:[i===3?.37:.3,.4]}))
 offsets[lock]=Math.round(1000*(fixed(history,160,lock,[.41,.4],[.37,.4])[0]-.3))
}
for(const base of ['tip','palm','mix','hybrid']){
 const cfg={...initial,...presets,base,filter:'なし'}
 const m=new Motion(),h=structuredClone(frames.find(r=>r.hand)?.hand)
 m.drag(h,cfg,defaults,0,true)
 h[8].x+=.07
 deformation[base]=Math.round(1000*Math.abs(m.drag(h,cfg,defaults,50,false)[0]))
}
const report={source:'synthetic Edge fixture, no camera',comparisons,offsets,deformation}
console.log(report)
fs.writeFileSync('docs/comparison-023.json',JSON.stringify(report,null,2))
