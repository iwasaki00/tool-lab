import test from 'node:test'
import assert from 'node:assert/strict'
import {basis,pointer,Motion,fixed,initial,continuity,Dwell,assist,Chime} from '../app/web/precision.mjs'
import {recommend,summary} from '../app/web/personal.mjs'
import {compare,Trace} from '../app/web/review.mjs'
import {defaults} from '../app/web/engine.mjs'
import {Grip,presets} from '../app/web/grip.mjs'
const cfg={...initial,...presets,filter:'なし'}
const measurements=Array.from({length:8},(_,i)=>({usable:.95,frames:45,ms:2000,interval:44,jitter:.003,pinch:i===1?[.9,1,1.1]:[.1,.15,.21],range:[.75,.85]}))
test('calibration separation and insufficient data',()=>{
 const a=recommend(measurements)
 assert.ok(a.enter>.21&&a.exit>=a.enter+.055&&a.exit<.9)
 assert.equal(recommend(measurements.slice(1)),null)
 for(const v of [{usable:.2},{pinch:[.1,.3,.88]}])assert.equal(recommend(measurements.map((r,i)=>i===2?v:r)),null)
})
test('loss and robust quantiles',()=>{
 const r=summary(Array.from({length:30},(_,i)=>({t:i*50,g:i===2?null:{ratios:[i===5?99:.2,.3],angles:[]},raw:[.3,.3]})))
 assert.equal(r.losses,1);assert.equal(r.lostMs,50);assert.equal(r.pinch[2],.2)
})
const hand=Array.from({length:21},(_,i)=>({x:.35+(i%5)*.04,y:.65-.02*i,z:0}))
hand[4]={...hand[8]}
for(const base of ['tip','palm','mix','hybrid'])test(base+' zero at pickup and recovery',()=>{
 const m=new Motion(),c={...cfg,base}
 assert.deepEqual(m.drag(hand,c,defaults,0,true),[0,0])
 const h=structuredClone(hand);h[8].x+=.07
 const dx=m.drag(h,c,defaults,50,false)[0]
 assert.equal(Math.abs(dx)>.09,base==='tip')
 m.df=null;assert.deepEqual(m.drag(hand,c,defaults,100,false),[0,0])
})
test('D ignores fingertip shape',()=>{
 const h=structuredClone(hand);h[8].y+=.3
 for(const relax of ['palm','mix','wrist','roots'])assert.deepEqual(pointer(h,{pointer:'D',relax}),basis(hand,relax))
})
test('continuity after gap',()=>{
 const h=hand.map(p=>({...p,x:p.x+.14}))
 assert.ok(continuity(hand,h,false));assert.ok(!continuity(hand,h,true))
})
test('click lock history',()=>{
 const pts=[0,50,100,140].map((t,i)=>({t,xy:[i<3?.3:.37,.4]}))
 const errors=['A','B','C','D'].map(k=>Math.round(1000*(fixed(pts,160,k,[.41,.4],[.37,.4])[0]-.3)))
 assert.deepEqual(errors,[70,110,0,70]);console.log('synthetic offset / 1000 px',errors)
})
test('dwell cancel, movement, loss and rearm',()=>{
 const d=new Dwell(),u=(t,x=1,id='left')=>d.update(t,id,x,5,cfg)
 assert.ok(!u(0)&&!u(790,40)&&!u(800,40,null)&&!u(850))
 d.reset();assert.ok(!u(1700)&&u(2500)&&!u(3500))
 assert.ok(!u(3600,1,null)&&!u(3700)&&u(4500))
})
test('assist nearest and overlap rejection',()=>{
 const a={left:10,right:30,top:0,bottom:60},b={...a,left:40,right:60}
 assert.equal(assist(35,5,[a,b],{...cfg,extend:10})[0],35)
 assert.equal(assist(32,5,[a,b],{...cfg,extend:10})[0],29)
 assert.equal(assist(32,5,[a,b],{...cfg,snap:8,power:50})[0],31)
 assert.equal(assist(32,5,[a,b],{...cfg,snap:8},true)[0],32)
})
test('ring bounded, replay threshold comparison',()=>{
 const tr=new Trace()
 for(let t=0;t<15000;t+=5)tr.push({t,hand,aspect:1})
 assert.equal(tr.frames.length,600);assert.equal(tr.recent(30000).length,0)
 const seq=tr.frames.slice(0,120)
 assert.equal(compare(seq,cfg).filter(v=>v.action==='down').length,1)
 assert.equal(compare(seq,{...cfg,hold:900}).filter(v=>v.action==='down').length,0)
})
test('sound throttle',()=>{
 const s=new Chime();let count=0
 s.ctx={currentTime:0,createGain:()=>({gain:{setValueAtTime(){},linearRampToValueAtTime(){},exponentialRampToValueAtTime(){}},connect(){}}),createOscillator:()=>({frequency:{},connect:g=>g,start(){count++},stop(){}})}
 for(const t of [1,4,10,200])s.play('tap',{...cfg,sound:'on'},t)
 assert.equal(count,2)
})

test('conflicting click cancels without release click',()=>{
 const g=new Grip(cfg)
 g.tick(0,'close');g.tick(80,'close')
 assert.equal(g.tick(100,'conflict').reason,'ピンチ競合')
 assert.equal(g.tick(310,'open').action,'idle')
})
test('capture timestamps remain ordered across UI events',()=>{
 const trace=new Trace();trace.push({t:100});trace.push({t:90})
 assert.equal(trace.frames[1].t,100);assert.equal(trace.frames[1].capturedAt,90)
})
