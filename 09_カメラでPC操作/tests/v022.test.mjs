import {test} from 'node:test'
import assert from 'node:assert/strict'
import {Grip,presets,methods,delays,signal,row,rate,result} from '../app/web/grip.mjs'
import {sidesOf,HandLock} from '../app/web/assist.mjs'
import {mapPoint,defaults} from '../app/web/engine.mjs'
function held(opts={}){
 const g=new Grip({...presets,...opts})
 g.tick(0,'close')
 const a=g.tick(70,'close')
 assert.equal((opts.grip==='toggle'?a:g.tick(480,'close')).action,'down')
 return g
}
for(const mode of Object.keys(methods)){
 test(mode+' holds and releases once',()=>{
  const g=held({grip:mode})
  if(mode==='toggle'){
   g.tick(500,'open');g.tick(670,'open');g.tick(710,'close')
   assert.equal(g.tick(800,'close').action,'up')
  }else{
   assert.equal(g.tick(510,'open').action,'freeze')
   assert.equal(g.tick(690,'open').action,'up')
  }
  assert.ok(!g.down);assert.notEqual(g.tick(920,'open').action,'up')
 })
}
for(const delay of delays){
 test('release '+delay,()=>{
  const g=held({delay})
  assert.equal(g.tick(500,'open').action,delay?'freeze':'up')
  if(delay){
   assert.equal(g.tick(500+delay-1,'close').action,'move')
   g.tick(900,'open');assert.equal(g.tick(900+delay,'open').action,'up')
  }
 })
 test('loss '+delay,()=>{
  const g=held({loss:delay})
  assert.equal(g.gap(500).action,delay?'freeze':'cancel')
  if(delay){
   assert.equal(g.tick(500+delay-1,'close').action,'move')
   g.gap(920);assert.equal(g.tick(920+delay,'close').action,'cancel')
  }
  assert.ok(!g.down)
 })
}
for(const hand of ['Auto','Left','Right'])for(const mirror of [true,false]){
 test(hand+' mirror '+mirror,()=>{
  const c={...defaults,mirror,hand}
  const raw={handedness:[[{categoryName:'Right',score:.98}]]}
  const s=sidesOf(raw);assert.equal(s[0].side,'Right')
  assert.equal(sidesOf(raw,true)[0].side,'Left')
  const lock=new HandLock()
  for(const t of [0,65,130])lock.select(s,c,t)
  assert.equal(lock.lock,hand==='Left'?undefined:'Right')
  assert.equal(mapPoint({x:.35,y:.5},c)[0]>.5,mirror)
 })
}
test('competition is buffered then cancelled',()=>{
 const g=held();g.tick(520,'conflict');assert.equal(g.tick(560,'close').action,'move')
 g.tick(600,'conflict');assert.equal(g.tick(800,'conflict').action,'cancel')
})
test('fist has separate signal',()=>{
 const g=held({grip:'fist'})
 assert.equal(signal({name:'FIST'},g.c,g),'close')
 assert.equal(signal({name:'OPEN PALM'},g.c,g),'open')
})
test('counts',()=>{
 const r=row();result(r,true,'up',400);result(r,false,'cancel',300)
 assert.equal(rate(r),'50%');assert.equal(r.interrupted,1)
})
