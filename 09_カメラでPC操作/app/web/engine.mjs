export const bindings={'POINTING':'move','PINCH':'primary','RIGHT PINCH':'right','TWO FINGERS':'scroll','FIST':'pause','OPEN PALM':'off','THUMB UP':'off','THUMB DOWN':'off'}
export const defaults={camera:'',resolution:'640x480',fps:30,hz:30,delegate:'CPU',mirror:true,flip:false,
 profile:'BALANCED',count:1,infer:640,skeleton:true,assign:{...bindings},auto:null,
 hand:'Auto',monitor:0,method:'abs',filter:'One Euro',cx:50,cy:50,width:70,height:70,gain:1,accel:0,
 scroll:1,dead:0.004,enter:.32,exit:.48,confirm:65,release:45,hold:460,cool:190,score:.72}
export const clamp=(x,a=0,b=1)=>Math.max(a,Math.min(x,b))
const dist=(a,b)=>Math.hypot(a.x-b.x,a.y-b.y,a.z-b.z)
export function angle(a,b,c){
 let u=dist(a,b),v=dist(c,b)
 return Math.acos(clamp((u*u+v*v-dist(a,c)**2)/(2*u*v),-1,1))*180/Math.PI
}
export function describe(points,aspect,c,previous='NONE'){
 if(points?.length!==21)return null
 const p=points.map(({x,y,z})=>({x:x*aspect,y,z:z*aspect}))
 if(p.some(q=>!Object.values(q).every(Number.isFinite)))return null
 const size=(dist(p[0],p[9])+dist(p[5],p[17]))/2
 if(size<.055)return null
 const angles=[3,6,10,14,18].map(i=>angle(p[i-1],p[i],p[i===3?4:i+2]))
 const open=angles.map((a,i)=>a>(i?145:148)&&dist(p[4+i*4],p[i?0:17])>dist(p[2+i*4],p[i?0:17])*1.08)
 const distances=[8,12,16,20].map(i=>dist(p[4],p[i]))
 const ratios=distances.map(d=>d/size)
 const up=(p[2].y-p[4].y)/size
 const verticalThumb=angles[0]>148&&Math.abs(up)>.45&&Math.abs(p[4].x-p[2].x)<Math.abs(up)*size*.8
 open[0] ||= verticalThumb
 const [thumb,index,middle,ring,little]=open
 let name='NONE'
 if(!index&&!middle&&!ring&&!little && dist(p[8],p[0])<size*1.35)
  name=verticalThumb?(up>0?'THUMB UP':'THUMB DOWN'):'FIST'
 else if(Math.max(ratios[0],ratios[1])<c.enter&&Math.abs(ratios[0]-ratios[1])<.09)name='AMBIGUOUS'
 else if(ratios[1]<c.enter&&ratios[1]+.09<ratios[0])name='RIGHT PINCH'
 else if(ratios[0]<(previous==='PINCH'?c.exit:c.enter))name='PINCH'
 else if(ratios[1]<(previous==='RIGHT PINCH'?c.exit:c.enter))name='RIGHT PINCH'
 else if(index&&middle&&ring&&little&&thumb)name='OPEN PALM'
 else if(index&&!middle&&!ring&&!little)name='POINTING'
 else if(index&&middle&&!ring&&!little)name='TWO FINGERS'
 const cross=(p[5].x-p[0].x)*(p[17].y-p[0].y)-(p[5].y-p[0].y)*(p[17].x-p[0].x)
 return {name,angles,open,size,distances,ratios,orientation:Math.abs(cross)<size*size*.18?'側面':(cross<0)===(c.hand==='Right')?'手のひら':'手の甲'}
}
export function limits(c){
 return ['width','height'].map((k,i)=>{
  const length=c[k]/100
  return [clamp(c[i?'cy':'cx']/100-length/2,0,1-length),length]
 })
}
export function mapPoint(p,c){
 return [c.mirror?1-p.x:p.x,c.flip?1-p.y:p.y].map((v,i)=>{
  const [a,b]=limits(c)[i]
  return clamp((v-a)/b)
 })
}
export class Filter {
 history=[]
 apply(point,t,mode){
  this.history.push(point)
  if(this.history.length>5)this.history.shift()
  const dt=clamp((t-(this.time??t))/1000,.001,.2)
  this.time=t
  this.speed??=[0,0]
  this.value=point.map((x,i)=>{
   const last=this.value?.[i]??x
   if(mode==='なし')return x
   const distance=Math.abs(x-last)
   const fast=clamp((distance-.008)/.085)
   if(mode==='平均')return (1-fast)*this.history.reduce((s,v,j)=>s+v[i]*(j+1),0)*2/(this.history.length*(this.history.length+1))+fast*x
   const alpha=f=>1/(1+1/(2*Math.PI*f*dt))
   this.speed[i]+=alpha(1)*((x-(this.prev?.[i]??x))/dt-this.speed[i])
   const weight=mode==='EMA'?.27:alpha(1.1+5*Math.abs(this.speed[i]))
   return last+(x-last)*(weight+(.9-weight)*fast)
  })
  this.prev=point
  return this.value
 }
}
export class Mapping {
 phase='待機'
 filter=new Filter()
 candidate='NONE'; stable='NONE'; since=0; changed=0; lastClick=-Infinity
 step(name,point,t,c){
  const command=n=>c.assign[n]||'off'
  const isPress=n=>['primary','left','right','drag'].includes(command(n))
  if(name==='AMBIGUOUS'||(this.raw && Math.hypot(...point.map((x,i)=>x-this.raw[i]))>.36)){
   this.phase='キャンセル';return {action:'stop'}
  }
  this.raw=point
  const xy=this.xy=this.filter.apply(point,t,c.filter)
  if(name!==this.candidate){this.candidate=name;this.since=t}
  const idle={action:'idle'}
  if(name!==this.stable){
   const pinch=isPress(this.stable)
   this.phase=pinch?'解除候補':'候補'
   if(pinch&&isPress(name)){this.phase='キャンセル';return {action:'stop'}}
   if(t-this.since<(pinch?c.release:c.confirm))return idle
   const duration=this.since-this.changed
   const old=this.stable
   this.stable=name;this.changed=t;this.anchor=xy;this.sc=[0,0]
   this.phase='確定'
   if(command(name)==='pause'){this.phase='キャンセル';return {action:'stop'}}
   if(this.drag){this.drag=false;this.phase='解除';this.lastClick=t;return {action:'up'}}
   if(pinch && command(old)!=='drag' && !isPress(name) && duration<c.hold && t-this.lastClick>=c.cool){
    this.phase='解除'
    this.lastClick=t
    return {action:command(old)==='right'?'right':'left'}
   }
   return idle
  }
  this.phase=name==='NONE'?'待機':'保持'
  if((command(name)==='primary'||command(name)==='drag')&&!this.drag&&t-this.changed>=c.hold&&t-this.lastClick>=c.cool){
   this.drag=true;this.anchor=xy;return {action:'down'}
  }
  if(command(name)!=='move'&&!this.drag&&command(name)!=='scroll')return idle
  const delta=xy.map((v,i)=>v-this.anchor[i])
  const length=Math.hypot(...delta)
  if(length<c.dead && !(c.method==='abs'&&!this.drag&&command(name)==='move'&&t-this.changed<600))return idle
  if(c.method==='abs'&&length<c.dead&&!this.drag){
   const [x,y]=this.anchor.map(v=>clamp(.5+(v-.5)*c.gain))
   return {action:'abs',x,y}
  }
  this.anchor=xy
  if(command(name)==='scroll'){
   this.sc=this.sc.map((v,i)=>v+delta[i]*c.scroll)
   const i=+(Math.abs(this.sc[1])>=Math.abs(this.sc[0]))
   if(Math.abs(this.sc[i])<.045 || t-(this.wheel??0)<80)return idle
   this.wheel=t
   const y=Math.sign(this.sc[i])*(i?-1:1)
   this.sc=[0,0]
   return {action:i?'vertical':'horizontal',y}
  }
  const [x,y]=delta.map((d,i)=>c.method==='abs'&&!this.drag?clamp(.5+(xy[i]-.5)*c.gain):clamp(d*c.gain*(1+c.accel*length*10),-1,1))
  if(this.drag)return {action:'rel',x,y}
  return {action:c.method,x,y}
 }
}
