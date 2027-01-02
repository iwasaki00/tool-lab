import test from 'node:test'
import assert from 'node:assert/strict'
import {HandLock,sidesOf,controlPoint,inBounds,hint,proposal} from '../app/web/assist.mjs'
import {defaults,mapPoint} from '../app/web/engine.mjs'
const right={side:'Right',score:.97},left={side:'Left',score:.96}
test('stable first hand, no replacement, explicit reset',()=>{
 const l=new HandLock()
 assert.equal(l.select([right],defaults,0).id,-1)
 l.select([right],defaults,70)
 assert.equal(l.select([right],defaults,140).id,0)
 assert.equal(l.select([left,right],defaults,250).id,1)
 assert.equal(l.select([left],defaults,320).id,-1)
 assert.equal(l.select([right,right],defaults,390).id,-1)
 l.reset();for(const t of [0,70,140])l.select([left],defaults,t)
 assert.equal(l.lock,'Left')
})
test('mirror only changes the position',()=>{
 const fixture={handedness:[[{categoryName:'Right',score:.97}]]}
 for(const mirror of [true,false]){
  assert.equal(sidesOf(fixture)[0].side,'Right')
  assert.equal(mapPoint({x:.2,y:.5},{...defaults,mirror})[0]>.5,mirror)
 }
})
test('fixed hand mismatch and low score',()=>{
 const l=new HandLock()
 assert.match(l.select([left],{...defaults,hand:'Right'},1).why,/異なります/)
 assert.match(l.select([{...right,score:.4}],defaults,2).why,/不安定/)
})
test('palm and fingertip use independent points',()=>{
 const a=Array.from({length:21},()=>({x:.5,y:.5}));a[8]={x:1,y:.5}
 assert.equal(inBounds(controlPoint(a,'B'),defaults),true)
 assert.equal(inBounds(controlPoint(a,'C'),defaults),false)
})
test('pointing reason and pinch priority',()=>{
 const hand={open:[false,true,true,false,false],name:'TWO FINGERS'}
 assert.match(hint(hand,'POINTING',defaults),/中指/)
 assert.match(hint({...hand,name:'PINCH'},'POINTING',defaults),/親指/)
})
test('five point calibration rejects crossed corners',()=>{
 const a=[[.5,.5],[.2,.2],[.8,.2],[.2,.8],[.8,.8]]
 assert.deepEqual(proposal(a),{cx:50,cy:50,width:60,height:60})
 ;[a[1],a[2]]=[a[2],a[1]]
 assert.equal(proposal(a),null)
})
