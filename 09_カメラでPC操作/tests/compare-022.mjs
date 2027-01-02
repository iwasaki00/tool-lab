import {Grip,presets,methods,delays} from '../app/web/grip.mjs'
import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
const runs=[]
for(const grip of Object.keys(methods))for(const delay of delays){
 const held=()=>{
  const f=new Grip({...presets,grip,delay,loss:delay})
  for(const t of [0,70,480])f.tick(t,'close')
  assert.ok(f.down)
  return f
 }
 const f=held();f.tick(500,'open')
 if(grip==='toggle'){f.tick(580,'open')}else f.tick(580,'close')
 const g=held();g.gap(500);g.tick(580,'close')
 const h=held();h.gap(500);h.gap(820)
 const other=held();other.finish('別の手')
 assert.equal(g.down,delay>80);assert.ok(!h.down&&!other.down)
 runs.push({grip,delay,heldAfterOpen80:f.down,heldAfterLoss80:g.down,heldAfterLoss320:h.down,heldAfterReplacement:other.down})
}
writeFileSync('docs/comparison-022.json',JSON.stringify(runs,null,2))
console.log(runs.length+' synthetic configurations')
