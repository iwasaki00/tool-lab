const fs=require('fs'),assert=require('assert/strict'),read=p=>JSON.parse(fs.readFileSync(p,'utf8').replace(/^\uFEFF/,''))
async function test(){
 const {Graph,levels,mark}=await import('../viewer/hunt.js')
 const results=[]
 for(const d of ['world10','bank100','lab/v7/web300','lab/v7/web1000']){
  let start=performance.now()
  const m=read(d+'/manifest.json'),g=new Graph(m),truth=new Map
  for(const w of m.works){
   const map=read(d+'/'+w.map);assert(fs.statSync(d+'/'+w.image).size>0)
   truth.set(w.id,map.layout.Cells.map(c=>[c.MaterialId,c.NextWorkId]))
   g.add(w,map)
  }
  g.finish()
  const index=performance.now()-start
  const dist=new Map([[m.start,0]]),photos=new Map
  for(const [id,n] of dist)for(const [p,k] of truth.get(id)){
   if(!photos.has(p))photos.set(p,n+1)
   if(truth.has(k)&&!dist.has(k))dist.set(k,n+1)
  }
  assert.equal(g.photos.size,photos.size)
  let bad=0,rejected=0,ok=0,seed=0,unique=new Set,groups={},modes={},ms=0
  while(ok<2500&&seed<25000){
   let mode=seed%11,level=levels[Math.floor(seed/11)%6],exact=seed%3===1
   seed++
   const t0=performance.now()
   let q
   try{q=g.make(mode,level,seed,{exact,min:1,max:8,seconds:60})}catch{rejected++;continue}
   ms+=performance.now()-t0
   groups[q.level]=(groups[q.level]||0)+1;modes[mode]=(modes[mode]||0)+1
   unique.add(mode+':'+q.targets.map(t=>g.key(t,t.exact)).join('/'))
   let from=m.start
   for(const t of q.targets){
    const route=g.path(from,t)
    assert(route)
    for(let i=1;i<route.chain.length;i++)assert(truth.get(route.chain[i-1]).some(c=>c[1]===route.chain[i]))
    if(t.p)assert.equal(truth.get(t.id)[t.i][0],t.p)
    assert.equal(t.d,t.p?(exact?dist.get(t.id)+1:photos.get(t.p)):dist.get(t.id))
    if(mode!==9&&['EASY','NORMAL','HARD'].includes(level)){
     const [a,b]=[[1,2],[3,5],[6,10]][levels.indexOf(level)];assert(t.d>=a&&t.d<=b)
    }
    if(mode===3)from=t.id
    if(!q.done)assert(mark(q,t.id,t.i??null,t.p))
   }
   if(!q.done)bad++
   ok++
  }
  const r={d,works:m.works.length,reachable:dist.size,photos:photos.size,indexMs:index,generated:ok,rejected,invalid:bad,duplicates:ok-unique.size,groups,modes,generateMs:ms}
  console.log(JSON.stringify(r));results.push(r);assert.equal(ok,2500);assert.equal(bad,0)
 }
 const mini=(extra,deny=false)=>{
  const g=new Graph({start:'A'},{exclude:deny?['p']:[]})
  for(const [id,list] of Object.entries({A:['A','B','miss'],B:['C'],C:['B'],D:['D'],...extra}))
   g.add({id},{layout:{WorkId:id,Rows:1,Columns:list.length,Cells:list.map((k,i)=>({X:i/list.length,Y:0,Row:0,Column:i,NextWorkId:k,MaterialId:id==='E'?'new':'p',Crop:[0,0,1,1],Width:1/list.length,Height:1}))}})
  return g.finish()
 }
 const a=mini(),b=mini({C:['E'],E:['A']})
 assert.equal(a.root.dist.size,3);assert.equal(a.path('C',{id:'A'}),null);assert(!a.nodes.get('A').edges.has('miss'))
 assert.equal(a.photos.size,1);assert.equal(b.photos.size,2);assert.notEqual(a.rev,b.rev)
 assert.throws(()=>a.make(6,'EASY',1));assert.throws(()=>mini({},true).make(0,'EASY',1))
 assert.deepEqual(a.make(5,'EASY',4),a.make(5,'EASY',91))
 const q=a.make(0,'EASY',4,{exact:true})
 assert(!mark(q,'D',0,'p'));assert(mark(q,q.targets[0].id,q.targets[0].i,'p'));assert(!mark(q,'A',0,'p'))
 fs.writeFileSync('evidence/v0.9/graph.json',JSON.stringify(results,null,2));console.log('fixtures PASS')
}
test().catch(e=>{console.error(e);process.exitCode=1})
