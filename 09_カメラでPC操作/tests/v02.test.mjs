import test from 'node:test'
import assert from 'node:assert/strict'
import {Mapping,defaults,Filter} from '../app/web/engine.mjs'
import {profiles,stats,pick} from '../app/web/lab.mjs'
const c={...defaults,filter:'なし'}
function simulate(config=c){
 const m=new Mapping()
 return (n,t,x=.5)=>m.step(n,[x,.5],t,config)
}
test('ambiguous cancels',()=>{
 const s=simulate();s('PINCH',0);s('PINCH',80)
 assert.equal(s('AMBIGUOUS',95).action,'stop')
})
test('left right conflict cancels',()=>{
 const s=simulate();s('PINCH',0);s('PINCH',80)
 assert.equal(s('RIGHT PINCH',95).action,'stop')
})
test('hold at pinch stays anchored during drag',()=>{
 const s=simulate();s('PINCH',0);s('PINCH',80)
 assert.equal(s('PINCH',550,.61).action,'down')
 assert.equal(s('PINCH',590,.61).action,'idle')
 const a=s('PINCH',650,.65)
 assert.equal(a.action,'rel');assert.ok(Math.abs(a.x-.04)<1e-6)
})
test('disabled and remapped',()=>{
 for(const [value,expected] of [['off','idle'],['right','right'],['left','left']]){
  const s=simulate({...c,assign:{...c.assign,PINCH:value}})
  s('PINCH',0);s('PINCH',100);s('NONE',150);assert.equal(s('NONE',220).action,expected)
 }
})
test('dead zone stillness',()=>{
 const s=simulate();s('POINTING',0);s('POINTING',80)
 assert.equal(s('POINTING',120,.502).x,.5)
 assert.equal(s('POINTING',800,.502).action,'idle')
})
test('filter static jitter and fast reversal',()=>{
 for(const mode of ['One Euro','平均','EMA']){
  const f=new Filter();f.apply([.5,0],0,mode)
  assert.ok(f.apply([.504,0],40,mode)[0]<.504)
  assert.ok(f.apply([.68,0],80,mode)[0]>.65)
  assert.ok(f.apply([.45,0],120,mode)[0]<.5)
 }
})
test('comparison statistics',()=>assert.deepEqual(stats(Array.from({length:20},(_,i)=>i+1)),{mean:10.5,p95:19,max:20}))
test('AUTO rejects failed GPU and dual conditions',()=>{
 const rows=[{config:{count:1},fps:15},{config:{count:1},fps:30,error:'failed'},{config:{count:2},fps:25}]
 assert.equal(pick(rows),rows[0]);assert.equal(profiles['DUAL HAND'].count,2)
})
