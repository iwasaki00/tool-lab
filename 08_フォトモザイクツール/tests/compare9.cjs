const fs=require('fs'),assert=require('node:assert/strict'),read=f=>JSON.parse(fs.readFileSync('evidence/v0.9/'+f+'.json','utf8').replace(/^\uFEFF/,''))
const samples=read('camera'),keys=read('route').keys
const error={x:0,y:0,z:0,r:0},jumps={...error}
for(const [i,a] of samples.entries()){
 let n=0
 while(n+1<keys.length&&keys[n+1].t<=a.t)n++
 const k=keys[n],b=keys[n+1]||k
 const f=k.id===b.id?Math.max(0,Math.min(1,(a.t-k.t)/Math.max(.00001,b.t-k.t))):0
 assert.equal(k.id,a.id)
 for(const p of Object.keys(error)){
  const value=p==='z'?k.z*Math.pow(b.z/k.z,f):k[p]+(b[p]-k[p])*f
  error[p]=Math.max(error[p],Math.abs(value-a[p]))
  if(i)jumps[p]=Math.max(jumps[p],Math.abs(a[p]-samples[i-1][p]))
 }
}
console.log({error,jumps})
assert(Math.max(...Object.values(error))<1e-6)
fs.writeFileSync('evidence/v0.9/comparison.json',JSON.stringify({samples:samples.length,error,jumps},null,2))
