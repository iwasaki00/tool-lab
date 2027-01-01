import test from 'node:test'
import assert from 'node:assert/strict'
import {defaults,angle,mapPoint,describe,Mapping,Filter} from '../app/web/engine.mjs'
const c={...defaults,filter:'なし'}
const pt=(x,y)=>({x,y,z:0})
function hand(n){
 const p=[pt(.5,.9),pt(.42,.78),pt(.34,.69),pt(.26,.6),pt(.18,.51)]
 for(let i=0;i<4;i++){
  const x=.35+.1*i
  p.push(pt(x,.55),pt(x,.42),pt(x,.31),pt(x,.2))
  if(i>=n)p.splice(-2,2,pt(x,.52),pt(x+.03,.65))
 }
 if(!n)p[4]=pt(.46,.62)
 return p
}
for(const [i,name] of [[0,'FIST'],[1,'POINTING'],[2,'TWO FINGERS'],[4,'OPEN PALM']]){
 test(name,()=>assert.equal(describe(hand(i),1,c).name,name))
}
test('pinch scale',()=>{
 const p=hand(4);p[4]=p[8]
 for(const k of [1,.5])assert.equal(describe(p.map(q=>pt(q.x*k,q.y*k)),1,c).name,'PINCH')
})
test('thumb direction',()=>{
 for(const sign of [-1,1]){
  const p=hand(0)
  p[3]=pt(.34,.69+sign*.12);p[4]=pt(.34,.69+sign*.24)
  assert.equal(describe(p,1,c).name,sign<0?'THUMB UP':'THUMB DOWN')
 }
})
test('hysteresis and right pinch',()=>{
 const p=hand(4);p[4]=pt(p[8].x-.13,p[8].y)
 assert.notEqual(describe(p,1,c).name,'PINCH')
 assert.equal(describe(p,1,c,'PINCH').name,'PINCH')
 p[4]=p[12];p[8]=pt(.27,.19)
 assert.equal(describe(p,1,c).name,'RIGHT PINCH')
})
test('relative motion and fist stop',()=>{
 const m=new Mapping()
 const cfg={...c,method:'rel'}
 m.step('POINTING',[.5,.5],0,cfg);m.step('POINTING',[.5,.5],70,cfg)
 assert.equal(m.step('POINTING',[.55,.5],105,cfg).action,'rel')
 m.step('FIST',[.55,.5],140,cfg)
 assert.equal(m.step('FIST',[.55,.5],220,cfg).action,'stop')
})
test('angle and calibration',()=>{
 assert.ok(Math.abs(angle(pt(0,0),pt(0,1),pt(1,1))-90)<1e-8)
 assert.deepEqual(mapPoint(pt(1,0),c),[0,0])
 assert.deepEqual(mapPoint(pt(.1,.9),c),[1,1])
})
test('EMA',()=>{
 const f=new Filter();f.apply([0,0],0,'EMA');assert.equal(f.apply([1,1],50,'EMA')[0],.9)
})
function step(){
 const m=new Mapping()
 return (n,t,x=.5,y=.5)=>m.step(n,[x,y],t,c).action
}
for(const [n,a] of [['PINCH','left'],['RIGHT PINCH','right']]){
 test(a,()=>{
  const s=step();s(n,0);s(n,70);s('NONE',110)
  assert.equal(s('NONE',160),a);assert.equal(s('NONE',190),'idle')
 })
}
test('drag release never clicks',()=>{
 const s=step();s('PINCH',0);s('PINCH',70)
 assert.equal(s('PINCH',540),'down');s('NONE',570);assert.equal(s('NONE',630),'up')
 assert.equal(s('NONE',700),'idle')
})
test('scroll and jump',()=>{
 const s=step();s('TWO FINGERS',0);s('TWO FINGERS',70)
 assert.equal(s('TWO FINGERS',110,.5,.6),'vertical')
 assert.equal(s('TWO FINGERS',210,.6,.6),'horizontal')
 assert.equal(s('TWO FINGERS',300,0,0),'stop')
})
