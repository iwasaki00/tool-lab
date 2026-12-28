// Discovery graph. The two ID namespaces never share an index.
export const modes=['PHOTO HUNT','WORLD HUNT','MULTI HUNT','ORDER HUNT','SECRET HUNT','DAILY HUNT','PHOTO BINGO','MEMORY HUNT','TIME ATTACK','COMPLETE WORLD','SECRET WORLD','FREE EXPLORER']
export const levels=['EASY','NORMAL','HARD','EXPERT','ENDLESS','CUSTOM']
export const jst=()=>new Date(Date.now()+32400000).toISOString().slice(0,10)
export function hash(s,h=2166136261){for(const c of s)h=Math.imul(16777619,h^c.charCodeAt(0));return h>>>0}
export class Graph{
 constructor(manifest,config={}){
  this.cfg=config;this.start=manifest.start;this.nodes=new Map;this.photos=new Map;this.errors=[]
  this.rev=hash(JSON.stringify([manifest.movieStamp,manifest.start,config]))
  this.skip=new Set(config.exclude);this.allow=new Set(config.include)
 }
 add(w,map){
  const {Cells,Columns,Rows,WorkId}=map.layout
  if(WorkId!==w.id||!Columns||!Rows||Cells.length!==Columns*Rows)throw Error('配置不一致')
  const edges=new Map,tiles=[]
  let rev=hash(w.id+Columns+'x'+Rows)
  Cells.forEach((c,i)=>{
   const p=c.MaterialId,next=c.NextWorkId
   if(!p||c.X<0||c.Y<0||Math.abs(c.X*Columns-c.Column)>.001||Math.abs(c.Y*Rows-c.Row)>.001||!(c.Width>0&&c.Height>0)||c.Row*Columns+c.Column!==i||!c.Crop?.every(Number.isFinite)||c.Crop[2]<=0||c.Crop[3]<=0)return
   rev=hash(p+(next||''),rev)
   if(next&&!edges.has(next))edges.set(next,i)
   tiles[i]=[p,c.TintRGB||0]
  })
  this.nodes.set(w.id,{...w,edges,tiles,cols:Columns,rows:Rows,rev})
 }
 walk(id){
  const dist=new Map([[id,0]]),prev=new Map,ways=new Map([[id,1]])
  for(const [a,n] of dist)for(const b of this.nodes.get(a)?.edges.keys()||[]){
   if(!this.nodes.has(b))continue
   if(!dist.has(b)){prev.set(b,a);dist.set(b,n+1);ways.set(b,ways.get(a))}
   else if(dist.get(b)===n+1)ways.set(b,Math.min(99999,ways.get(b)+ways.get(a)))
  }
  return {id,dist,prev,ways}
 }
 finish(){
  if(!this.nodes.has(this.start))throw Error('開始作品を読み込めません')
  for(const n of this.nodes.values())for(const k of n.edges.keys())if(!this.nodes.has(k))n.edges.delete(k)
  this.root=this.walk(this.start)
  this.all=[];this.any=[];this.world=[];this.hist=new Map
  for(const [id,d] of this.root.dist){
   const n=this.nodes.get(id)
   this.rev=hash(String(n.rev),this.rev)
   if(d)this.world.push({id,d})
   n.tiles.forEach(([p,color],i)=>{
    const t={p,id,i,color,d:d+1}
    if(!this.photos.has(p))this.photos.set(p,[])
    this.photos.get(p).push(t)
    if(this.skip.has(p)||this.allow.size&&!this.allow.has(p))return
    if(this.photos.get(p).length===1)this.any.push(t)
    this.all.push(t)
    const bin=this.bin(color);this.hist.set(bin,(this.hist.get(bin)||0)+1)
   })
  }
  this.cache=new Map;this.walks=new Map
  return this
 }
 bin(c){return ((c>>20)<<8)|((c>>12&15)<<4)|(c>>4&15)}
 path(from,t){
  if(from!==this.start&&!this.walks.has(from)){
   if(this.walks.size>=8)this.walks.delete(this.walks.keys().next().value)
   this.walks.set(from,this.walk(from))
  }
  const a=from===this.start?this.root:this.walks.get(from)
  let dest=t
  if(t.p&&!t.exact){
   dest=null
   for(const v of this.photos.get(t.p)||[])if(a.dist.has(v.id)&&(!dest||a.dist.get(v.id)<a.dist.get(dest.id)))dest=v
  }
  if(!dest||!a.dist.has(dest.id))return null
  const chain=[dest.id]
  while(chain[0]!==from)chain.unshift(a.prev.get(chain[0]))
  return {chain,next:chain.length>1?this.nodes.get(from).edges.get(chain[1]):dest.i,d:chain.length-1+(t.p?1:0),ways:a.ways.get(dest.id)}
 }
 pool(mode,level,opt){
  const world=[1,3,9,10].includes(mode),exact=!!opt.exact
  const key=[world,mode===10,level,exact,opt.min,opt.max,opt.seconds,opt.noHint].join('/')
  if(this.cache.has(key))return this.cache.get(key)
  const list=world?this.world:exact?this.all:this.any
  const [lo,hi]=[[1,2],[3,5],[6,10],[1,Infinity],[1,Infinity],[opt.min||1,opt.max||Infinity]][levels.indexOf(level)]||[1,0]
  const selected=[]
  for(const t of list){
   if(t.d<lo||t.d>hi||mode===10&&this.cfg.secret&&t.id!==this.cfg.secret)continue
   const n=this.nodes.get(t.id),copies=t.p&&!exact?this.photos.get(t.p).length:1
   const score=2*t.d+Math.log2(1+n.edges.size)+Math.log2(n.tiles.length)/2+
    (t.p?Math.log2(this.hist.get(this.bin(t.color))||1)/2:0)-Math.log2(copies)+(opt.noHint?2:0)+(opt.seconds?60/opt.seconds:0)
   if(level==='EXPERT'&&(score<12||t.d<3&&n.edges.size<8))continue
   selected.push(t)
  }
  if(this.cache.size>36)this.cache.clear()
  this.cache.set(key,selected);return selected
 }
 make(mode,level,seed,opt={},previous=''){
  const daily=mode===5
  if(daily){seed=[jst(),this.start,this.rev,level,JSON.stringify(opt)].join('|');previous=''}
  const choice=mode===9||mode===11?[]:this.pool(mode,level,opt)
  let r=hash(String(seed)),targets=[],need=mode===6?9:[2,3].includes(mode)?3:1
  if(mode===9)targets=this.world.slice()
  else if(mode!==11){
   let at=r%choice.length
   for(let j=0;j<choice.length&&targets.length<need;j++){
    const t=choice[at];at=(at+1)%choice.length
    if(!j&&choice.length>need&&this.key(t,opt.exact)===previous)continue
    if(targets.some(x=>t.p?x.p===t.p:x.id===t.id))continue
    if(mode===3&&targets.length&&!this.path(targets.at(-1).id,t))continue
    targets.push({...t,exact:!!opt.exact})
    r=(Math.imul(r,1664525)+1013904223)>>>0
    if(targets.length<need&&j===0)at=r%choice.length
   }
   if(targets.length<need&&choice.length>=need){
    targets=[]
    for(const t of choice){
     if(targets.some(x=>t.p?x.p===t.p:x.id===t.id)||mode===3&&targets.length&&!this.path(targets.at(-1).id,t))continue
     targets.push({...t,exact:!!opt.exact});if(targets.length===need)break
    }
   }
  }
  if(mode!==11&&targets.length<(mode===9?1:need))throw Error('この条件では出題できません')
  return this.question(mode,level,seed,targets,opt)
 }
 key(t,exact){return t?.p&&!exact?t.p:t?.id+'@'+t?.i}
 question(mode,level,seed,targets,opt){
  let from=this.start,min=0
  for(const t of targets){
   if(t.p&&(this.nodes.get(t.id)?.tiles[t.i]?.[0]!==t.p||this.skip.has(t.p)||this.allow.size&&!this.allow.has(t.p)))throw Error('対象外の配置')
   const path=this.path(from,t);if(!path)throw Error('到達不能')
   const d=path.chain.length-1
   min=mode===3?min+d:Math.max(min,d)
   if(mode===3)from=t.id
  }
  return {mode,level:mode===9||mode===11?'ALL':level,seed,targets,min,rev:this.rev,found:[],ms:0,hints:0,wrong:0,steps:0,fresh:0,limit:mode===8?(opt.seconds||60):0,day:mode===5?jst():''}
 }
}
export function mark(q,id,i,p){
 if(!q||q.done||q.mode===11)return false
 const j=q.targets.findIndex((t,k)=>!q.found.includes(k)&&(q.mode!==3||k===q.found.length)&&
  (t.p?t.p===p&&(!t.exact||t.id===id&&t.i===i):t.id===id&&i==null))
 if(j<0){if(p&&q.targets[0]?.p)q.wrong++;return false}
 q.found.push(j);q.stage=0
 if(q.mode===6){
  const lines=['012','345','678','036','147','258','048','246']
  q.done=lines.some(s=>[...s].every(x=>q.found.includes(+x)))
 }else q.done=q.found.length===q.targets.length
 return true
}
