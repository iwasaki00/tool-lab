export class Monitor {
 constructor(){
  this.reset()
  if(PerformanceObserver.supportedEntryTypes?.includes('longtask')){
    this.observer=new PerformanceObserver(list=>{for(const entry of list.getEntries())this.add('longTask',entry.duration)})
    this.observer.observe({type:'longtask'})
  }
 }
 reset(){
  this.timers={};this.slow=[];this.hist=new Uint32Array(10001)
  this.sum=this.count=this.max=this.over50=this.over100=this.switches=this.layers=this.totalLayers=0
 }
 add(k,d){
  const v=this.timers[k]??={n:0,sum:0,max:0}
  v.n++;v.sum+=d;v.max=Math.max(v.max,d)
 }
 frame(d,depth,phase){
  if(d<=0)return
  this.hist[Math.min(10000,Math.round(d*10))]++
  this.sum+=d;this.count++;this.max=Math.max(this.max,d)
  if(d>50)this.over50++
  if(d>100){
   this.over100++
   this.slow.push({ms:d,depth,phase,at:performance.now()})
   if(this.slow.length>40)this.slow.shift()
  }
  this.totalLayers+=this.layers
 }
 report(){
  let count=0,p50,p95,p99
  if(this.count)for(let i=0;i<this.hist.length;i++){
    count+=this.hist[i]
    if(count>=this.count*.5)p50??=i/10
    if(count>=this.count*.95)p95??=i/10
    if(count>=this.count*.99){p99=i/10;break}
  }
  const times={}
  for(const [key,v] of Object.entries(this.timers))times[key]={count:v.n,mean:v.sum/v.n,max:v.max}
  return {fps:this.sum?this.count*1000/this.sum:0,frames:this.count,p50,p95,p99,max:this.max,over50:this.over50,over100:this.over100,changes:this.switches,layers:this.layers,meanLayers:this.totalLayers/Math.max(1,this.count),times,slow:this.slow,longTaskAvailable:!!this.observer}
 }
}
const profiles=[
 // dpr, tile limit, neighbors, requests, cache, uploads, upload budget, GPU MiB, UI interval
 [1.75,2048,12,6,32,3,3,64,140],[1.25,1024,6,4,22,2,2,48,200],
 [1.35,1024,5,4,20,2,2,36,250],[1,512,3,3,17,1,1.6,26,320],[.75,256,1,2,12,1,1,20,450]
].map(([dpr,max,ring,requests,cache,uploads,uploadMs,gpu,ui])=>({dpr,max,ring,requests,cache,uploads,uploadMs,gpu,ui}))
export function profile(n,quality){
 if(n)return profiles[n-1]
 const mobile=matchMedia('(pointer: coarse)').matches||Math.min(innerWidth,innerHeight)<560
 return profiles[mobile?(quality===0?4:3):(quality===0?3:1)]
}
