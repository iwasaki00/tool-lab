import {Grip,signal} from './grip.mjs'
import {describe} from './engine.mjs'
import {download} from './personal.mjs'
const $=id=>document.getElementById(id)
export class Trace{
 frames=[]
 push(f){
  if(this.frames.at(-1)?.t>f.t){f.capturedAt=f.t;f.t=this.frames.at(-1).t}
  this.frames.push(f)
  while(this.frames.length>600||f.t-this.frames[0].t>10000)this.frames.shift()
 }
 recent(t){return this.frames.filter(f=>f.t>=t-10000)}
}
export function compare(frames,c){
 const grip=new Grip(c)
 return frames.map(f=>{
  const hand=c.grip==='dual'?f.other:f.hand
  const g=describe(hand,f.aspect,{...c,hand:f.side})
  let a
  if(f.stop||f.out||f.jump){a=grip.finish(f.stop||'停止')}
  else if(!g||!f.hand)a=grip.gap(f.t)
  else a=grip.tick(f.t,signal(g,c,grip))
  return {phase:grip.phase,action:a.action,ratio:g?.ratios[0],reason:a.reason}
 })
}
export function review(trace,cfg){
 let data=[],i=0,timer,alt=[]
 const stop=()=>{clearTimeout(timer);timer=null;$('rPlay').textContent='再生'}
 $('rSave').onclick=()=>{
  const frames=trace.recent(Date.now())
  if(!frames.length){$('bcLast').textContent='直近10秒にデータがありません';return}
  download('motion-023.json',{version:23,frames})
 }
 function render(){
  if(!data.length)return
  const f=data[i],cv=$('rCanvas'),ctx=cv.getContext('2d')
  ctx.clearRect(0,0,800,360)
  function line(x,y,a,b,color,width=2){
   ctx.beginPath();ctx.moveTo(x,y);ctx.lineTo(a,b);ctx.strokeStyle=color;ctx.lineWidth=width;ctx.stroke()
  }
  for(const h of f.landmarks||[]){
   for(const chain of [[0,1,2,3,4],[0,5,6,7,8],[5,9,10,11,12],[9,13,14,15,16],[13,17,18,19,20],[17,0]])
    for(let j=1;j<chain.length;j++){
     const a=h[chain[j-1]],b=h[chain[j]]
     line((1-a.x)*380,a.y*255,(1-b.x)*380,b.y*255,'#75dfd0',4)
    }
  }
  ctx.strokeStyle='#547596';ctx.strokeRect(400,3,390,250)
  const X=n=>n*795/Math.max(1,data.length-1)
  const Y=r=>350-Math.min(1,r)*80
  for(let j=0;j<data.length;j++){
   const v=data[j],p=data[j-1]
   if(p?.ratio!=null&&v.ratio!=null)line(X(j-1),Y(p.ratio),X(j),Y(v.ratio),'#79baff')
   if(v.xy&&['down','cancel','up'].includes(v.action)){
    ctx.fillStyle=v.action==='down'?'#74f8ae':'#ff9775';ctx.fillRect(396+v.xy[0]*390,v.xy[1]*250,9,9)
   }
  }
  for(const k of ['enter','exit'])line(0,Y(cfg[k]),800,Y(cfg[k]),'#dab16c',1)
  line(X(i),264,X(i),356,'white')
  if(f.xy){ctx.beginPath();ctx.arc(400+f.xy[0]*390,3+f.xy[1]*250,10,0,7);ctx.fillStyle='white';ctx.fill()}
  $('rSeek').value=i
  $('rInfo').textContent='#'+f.no+'　'+(f.t-data[0].t)+' ms　距離 '+(f.ratio??'—')+'　記録 '+[f.phase,f.action,f.reason,f.target].filter(Boolean).join(' / ')+'　再判定 '+alt[i].phase+' / '+alt[i].action+'　保持開始 '+data.filter(v=>v.action==='down').length+' → '+alt.filter(v=>v.action==='down').length
 }
 function update(){alt=compare(data,cfg);render()}
 function step(){
  if(i>=data.length-1)return stop()
  timer=setTimeout(()=>{i++;render();step()},(data[i+1].t-data[i].t)/+$('rSpeed').value)
 }
 $('rPlay').onclick=()=>{if(timer)return stop();if(i===data.length-1)i=0;$('rPlay').textContent='一時停止';step()}
 $('rNext').onclick=()=>{stop();if(i<data.length-1)i++;render()}
 $('rFail').onclick=()=>{stop();const j=data.findIndex((f,j)=>j>i&&f.failed);if(j<0){$('rInfo').textContent='以降に失敗記録なし';return}i=j;render()}
 $('rSeek').oninput=e=>{stop();i=+e.target.value;render()}
 $('rUpdate').onclick=update
 $('rFile').onchange=async e=>{
  stop()
  try{
   const file=e.target.files[0]
   if(file.size>16e6)throw Error()
   const {version,frames}=JSON.parse(await file.text())
   const valid=h=>Array.isArray(h)&&h.length===21&&h.every(p=>[p.x,p.y,p.z].every(Number.isFinite))
   if(version!==23||!Array.isArray(frames)||!frames.length||frames.length>600||frames.some((v,j)=>!Number.isFinite(v.t)||j&&v.t<frames[j-1].t||v.hand&&!valid(v.hand)||v.other&&!valid(v.other)||!Array.isArray(v.landmarks)||!v.landmarks.every(valid)))throw Error()
   data=frames;i=0;$('rSeek').max=data.length-1;update()
  }catch{$('rInfo').textContent='読み込めません。v0.2.3 の直前ログ JSON を指定してください。'}
  e.target.value=''
 }
 return {stop,update}
}
