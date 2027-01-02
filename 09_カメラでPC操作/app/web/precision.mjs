import {clamp,mapPoint,Filter} from './engine.mjs'
import {controlPoint} from './assist.mjs'
export const extra={
 lock:['クリック固定',{A:'A 従来',B:'B 候補時',C:'C 安定点',D:'D 直前の対象'}],
 base:['ドラッグ基準',{tip:'指先',palm:'手のひら',mix:'手首＋手のひら',hybrid:'ハイブリッド'}],
 relax:['D の基準',{mix:'手首＋手のひら',palm:'手のひら',wrist:'手首',roots:'指の付け根'}],
 click:['入力',{grip:'つかむ・クリック',dwell:'滞在のみ',move:'移動のみ'}],
 dwell:['滞在 ms',300,2000,50],shake:['滞在許容 px',2,70,1],deadzone:['静止域 ‰',0,40,1],
 snap:['吸着 px（0で無効）',0,80,1],power:['吸着強度 %',0,100,5],extend:['判定拡張 px',0,40,1],
 ...Object.fromEntries(Object.entries({magnet:'保持中も吸着',fine:'低速精密補助',axis:'スライダー横固定',large:'拡大 UI',sound:'効果音',tap:'クリック音',start:'保持開始音',end:'終了音',cancel:'強制解除音'}).map(([k,v])=>[k,[v,{off:'OFF',on:'ON'}]])),
 volume:['音量 %',0,100,5]
}
export const initial={lock:'A',base:'tip',relax:'mix',click:'grip',dwell:800,shake:16,deadzone:0,snap:0,power:55,extend:0,magnet:'off',fine:'off',axis:'off',large:'off',sound:'off',tap:'on',start:'on',end:'on',cancel:'on',volume:30}
export function basis(h,k){
 const palm=controlPoint(h,'B')
 if(k==='palm'||k==='hybrid')return palm
 if(k==='wrist')return h[0]
 if(k==='tip')return h[8]
 return Object.fromEntries(['x','y'].map(a=>[a,k==='roots'?(5*palm[a]-h[0][a])/4:(h[0][a]+palm[a])/2]))
}
export function pointer(h,c){
 return c.pointer==='D'?basis(h,c.relax):c.base==='hybrid'?h[8]:controlPoint(h,c.pointer)
}
export function continuity(a,b,recovering){
 if(!a)return true
 const size=h=>Math.hypot(h[0].x-h[9].x,h[0].y-h[9].y)+Math.hypot(h[5].x-h[17].x,h[5].y-h[17].y)
 const r=size(b)/size(a)
 return r>.59&&r<1.7&&[0,5,9,17].every(i=>Math.hypot(a[i].x-b[i].x,a[i].y-b[i].y)<(recovering?.11:.21))
}
export class Dwell{
 reset(){this.id=null;this.progress=0}
 update(t,id,x,y,c){
  if(id!==this.done)this.done=null
  if(!id||this.done){this.reset();return false}
  if(this.id!==id||Math.hypot(x-this.x,y-this.y)>c.shake)Object.assign(this,{x,y,id,t})
  this.progress=clamp((t-this.t)/c.dwell)
  if(this.progress<1)return false
  this.done=id;this.reset();return true
 }
}
export function assist(x,y,rects,c,drag){
 const sorted=rects.map(({left:l,right:r,top:u,bottom:b})=>{
  const dx=clamp(x,l,r)-x,dy=clamp(y,u,b)-y
  return {dx,dy,d:Math.hypot(dx,dy)}
 }).sort((a,b)=>a.d-b.d)
 const [a,b]=sorted
 if(!a||b&&b.d-a.d<3||drag&&c.magnet!=='on')return [x,y,false]
 const near=a.d<=Math.max(22,c.snap)
 if(!a.d||a.d>Math.max(c.snap,drag?0:c.extend))return [x,y,near]
 const factor=!drag&&a.d<=c.extend?1+1/a.d:c.power/100
 return [x+a.dx*factor,y+a.dy*factor,near]
}
export const dist=(a,b)=>Math.hypot(a[0]-b[0],a[1]-b[1])
export function fixed(history,t,mode,current,previous){
 const points=history.filter(v=>t-v.t<=200)
 if(mode==='B')return current
 if(mode==='D')return points.at(-1)?.xy||previous
 if(mode==='C'){
  const stable=points.filter(v=>t-v.t>=50)
  let best=Infinity,out=previous
  for(let i=1;i<stable.length;i++){
   const d=dist(stable[i-1].xy,stable[i].xy)
   if(d<best){best=d;out=stable[i].xy}
  }
  return out
 }
 return previous
}
export class Motion{
 constructor(){this.filter=new Filter();this.points=[]}
 sample(hand,c,map,t){
  const p=pointer(hand,c),xy=this.filter.apply(mapPoint(p,map),t,c.filter)
  this.abs=xy.map(v=>clamp(.5+(v-.5)*c.gain))
  return {p,xy}
 }
 record(t,xy,id){
  this.points=this.points.filter(v=>t-v.t<=200)
  this.points.push({t,xy,id})
 }
 drag(hand,c,map,t,start){
  if(start||!this.df){this.df=new Filter();this.anchor=null}
  const ref=basis(hand,c.base),pt=this.df.apply(c.base==='hybrid'?[(map.mirror?-1:1)*ref.x*100/map.width,(map.flip?-1:1)*ref.y*100/map.height]:mapPoint(ref,map),t,c.filter)
  const delta=pt.map((v,i)=>this.anchor?(v-this.anchor[i])*c.gain:0)
  this.anchor=pt
  return delta
 }
}
export class Chime{
 enable(){if(globalThis.AudioContext){this.ctx??=new AudioContext();this.ctx.resume()}}
 play(k,c,t){
  if(!this.ctx||c.sound!=='on'||c[k]!=='on'||this.key===k&&t-this.last<140)return
  this.key=k;this.last=t
  const a=this.ctx,o=a.createOscillator(),g=a.createGain(),s=a.currentTime
  o.frequency.value={tap:850,start:520,end:680,cancel:175}[k]
  g.gain.setValueAtTime(.001,s);g.gain.linearRampToValueAtTime(c.volume*.001,s+.008);g.gain.exponentialRampToValueAtTime(.0001,s+.115)
  o.connect(g).connect(a.destination);o.start();o.stop(s+.12)
 }
}
