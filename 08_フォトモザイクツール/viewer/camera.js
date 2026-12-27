const clamp=v=>Math.max(0,Math.min(1,v))
const smooth=x=>x*x*(3-2*x)
const smoother=x=>x*x*x*(10+x*(6*x-15))
const cubic=x=>x<.5?4*x*x*x:1-4*(1-x)**3
const spline=x=>x<.5?x*x*(2.5-x):1-(1-x)**2*(1.5+x)
const TAU=2*Math.PI
export const curves=['従来','Smoothstep','Cubic','Spline','連続加減速']
export class Camera{
 constructor(){this.angle=0;this.reset()}
 reset(){
  this.angle=0;this.target=null;this.depth=0;this.returning=false;this.reverse=null
  this.samples=[];this.stops=0;this.turns=0;this.wideMs=0;this.stillMs=0;this.crossings=[];this.before=null
  this.x=this.y=this.speed=this.velocity=this.ax=this.vx=this.vy=this.spin=this.carry=0
 }
 point(x,y,w,h){
  const a=this.angle,c=Math.cos(a),s=Math.sin(a)
  return {x:w/2+(x-w/2)*c+(y-h/2)*s,y:h/2-(x-w/2)*s+(y-h/2)*c}
 }
 updateSpin(dt,p,t){
  const limit=t.lowMotion?0:1
  const want=limit*(p==='SPIRAL'||t.rotate?t.spin:0)*Math.PI/180
  this.spin+=(want-this.spin)*(1-Math.exp(-dt/480))
  this.angle=(this.angle+this.spin*dt/1000)%TAU
 }
 // Measure the motion of the world point under the previous screen centre.
 sample(b,old,w,h,dt,depth,fit){
  if(!old||dt<=0)return
  const dx=b.x+(w/2-old.x)*b.w/old.w-w/2,dy=b.y+(h/2-old.y)*b.h/old.h-h/2
  const vx=dx*1000/dt,vy=dy*1000/dt,speed=Math.hypot(vx,vy)
  const v=Math.log(b.w/old.w)*1000/dt
  const accel=(v-this.velocity)*1000/dt
  const now=this.samples
  if(this.before!==null){this.crossings.push([this.before,v]);if(this.crossings.length>128)this.crossings.shift();this.before=null}
  if(speed<12&&this.speed>160)this.stops++
  if(speed>40&&this.speed>40&&(vx*this.vx+vy*this.vy)<-.5*speed*this.speed)this.turns++
  if(speed<2&&Math.abs(v)<.015)this.stillMs+=dt
  if(b.w<=fit*1.02&&b.x>=-3&&b.y>=-3&&b.x+b.w<=w+3&&b.y+b.h<=h+3)this.wideMs+=dt
  this.x=b.x;this.y=b.y;this.width=b.w;this.depth=depth
  this.vx=vx;this.vy=vy;this.ax=accel;this.speed=speed;this.velocity=v
  now.push([+v.toFixed(3),+accel.toFixed(2),Math.round(speed),+(this.spin*180/Math.PI).toFixed(2)])
  if(now.length>240)now.shift()
 }
 cross(){this.before=this.velocity;this.carry=Math.max(0,Math.min(5,this.velocity))}
 graph(canvas){
  const g=canvas.getContext('2d'),w=canvas.width,h=canvas.height
  g.clearRect(0,0,w,h);g.fillStyle='#0b1423';g.fillRect(0,0,w,h)
  for(const [k,s,color] of [[0,4,'#60e9cc'],[1,14,'#ffba78'],[2,950,'#78afff']]){
    g.strokeStyle=color;g.beginPath()
    this.samples.forEach((v,i)=>g.lineTo(i*w/240,h/2-Math.min(.49,Math.max(-.49,v[k]/s*.42))*h))
    g.stroke()
  }
 }
 // The entry and exit speeds are in log scale per second, independent of image resolution.
 advance(args){
  const {route,dt,w,h,speed,tune}=args
  const old=route.previous||route.from,start=route.t
  let result=this.position(args)
  // Limit apparent motion at the viewport centre by retiming the entire path.
  // Store the accepted time so BOOMERANG can rewind the same positions.
  if(dt>0&&tune.framing!==false){
   const limit=(tune.lowMotion?.42:.83)*Math.sqrt(speed)*dt/1000
   for(let i=0;i<5;i++){
    const dx=(result.x+(w/2-old.x)*result.w/old.w-w/2)/w
    const dy=(result.y+(h/2-old.y)*result.h/old.h-h/2)/h
    const move=Math.hypot(dx,dy)
    if(move<=limit*1.01)break
    route.t=start+(route.t-start)*limit/move
    result=this.position({...args,dt:0})
   }
   route.previous=result
  }
  return result
 }
 position({route,dt,w,h,preset:p,speed,tune:t,base,aspect,ready,end,depth}){
  const {from,c}=route
  this.target=c.NextWorkId
  const duration={RELAX:.54,SPEED:2,DISCOVERY:1.25,CINEMA:.83,ENDLESS:1.08,'INFINITE FLIGHT':1.18,DREAM:.52,SPIRAL:.78,'CINEMA PRO':.84}
  const rate=speed*(duration[p]||1)*(t.lowMotion?.55:1)
  const cinema=p==='CINEMA'||p==='CINEMA PRO'&&depth%t.panoramas===0
  const intro=cinema?1250/t.center:0,origin=cinema?base:from
  const hold=cinema?intro+(p==='CINEMA'?800:1500):0
  const center=1450/t.pan
  const flight=t.curve!==0&&['INFINITE FLIGHT','ENDLESS','SPIRAL','DREAM'].includes(p)
  const lead=flight?0:center*.34
  const length=flight?3100:3400
  const progress=(route.t-hold-t.dwell-t.still-lead)/length
  const brake=ready?1:1-smoother(clamp((progress-.46)/.36))
  route.t+=dt*rate*brake
  const elapsed=route.t-t.still
  if(cinema&&elapsed<hold){
   const f=smoother(clamp(elapsed/intro))
   return {x:from.x*(1-f)+base.x*f,y:from.y*(1-f)+base.y*f,w:from.w*(1-f)+base.w*f,h:from.h*(1-f)+base.h*f}
  }
  const time=Math.max(0,elapsed-hold-t.dwell)
  const f=clamp((time-lead)/length),x=clamp(time/center)
  const ease=[smooth,smooth,cubic,spline,smoother][t.curve]||smoother
  const a=f**t.accel,b=(1-f)**t.decel,r=a/(a+b)
  const pan=ease(x),u=c.X+c.Width/2,v=c.Y+c.Height/2
  const goal=Math.max(w/c.Width,h/c.Height*aspect)*(end+.16)
  const log=Math.log(goal/origin.w)
  let z=t.curve===0?smooth(r):ease(t.curve===1?f:r)
  if(flight&&t.curve===4){
   const slope=log>0?clamp(this.carry*length/(1000*rate*log)):0
   // Quintic Hermite, zero endpoint acceleration. Continue the preceding scale velocity.
   z=slope*f+(1-slope)*(6*f**3-8*f**4+3*f**5)
   z+=.24*(r-f)*smooth(f)*smooth(1-f)
  }
  const width=origin.w*Math.exp(log*z)
  const height=width*origin.h/origin.w*Math.pow(origin.w/origin.h/aspect,smoother(x))
  const drift=p==='DREAM'&&!t.lowMotion?Math.sin(f*Math.PI)**2:0
  const frame={x:(w/2-(w/2-origin.x)*width/origin.w)*(1-pan)+(w/2-u*width)*pan+Math.sin(f*TAU)*drift*w*.035,
          y:(h/2-(h/2-origin.y)*height/origin.h)*(1-pan)+(h/2-v*height)*pan+Math.sin(f*TAU*1.35)*drift*h*.035,w:width,h:height}
  if(t.framing!==false){
   // Follow the chosen edge only as it becomes visible. Never stretch to fill.
   const fit=(pos,size,screen)=>size>=screen?Math.min(0,Math.max(screen-size,pos)):(screen-size)/2
   const safe=smoother(clamp(time/350))
   frame.x+=(fit(frame.x,width,w)-frame.x)*safe
   frame.y+=(fit(frame.y,height,h)-frame.y)*safe
  }
  return frame
 }
 retreat({dt,box,parent,w,h,speed,base}){
  if(!this.reverse)this.reverse={from:box,elapsed:0}
  const r=this.reverse;r.elapsed+=dt*speed
  const f=smoother(clamp(r.elapsed/2400)),a=r.from
  const goal=parent?{x:base.x+parent.rel.x*base.w,y:base.y+parent.rel.y*base.h,w:base.w*parent.rel.w,h:base.h*parent.rel.h}:base
  const width=a.w*(goal.w/a.w)**f,height=a.h*(goal.h/a.h)**f
  // Interpolate the visible centre in screen space. A distant endpoint in
  // normalized coordinates can otherwise throw the shrinking image off screen.
  const coord=(k,d,n,size)=>(a[k]+a[d]/2)*(1-f)+(goal[k]+goal[d]/2)*f-size/2
  return {x:coord('x','w',w,width),y:coord('y','h',h,height),w:width,h:height}
 }
}
