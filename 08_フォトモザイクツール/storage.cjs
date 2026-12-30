const fs=require('fs'),path=require('path'),crypto=require('crypto')
const r={bytes:0,count:0,folders:{},areas:{},extensions:{},types:{},top:[],zips:[],skipped:[]},sizes=new Map(),projects=[]
function add(o,k,b){let a=o[k]??={bytes:0,count:0};a.bytes+=b;a.count++}
function walk(dir){
 for(const ent of fs.readdirSync(dir||'.',{withFileTypes:true})){
 const f=dir?dir+'/'+ent.name:ent.name
 if(ent.isSymbolicLink()){r.skipped.push(f);continue}
 if(ent.isDirectory()){walk(f);continue}
 const b=fs.statSync(f).size,e=path.extname(f).toLowerCase(),a=f.split('/')
 r.bytes+=b;r.count++;add(r.folders,a.length>1?a[0]:'.',b);add(r.areas,a.slice(0,2).join('/'),b);add(r.extensions,e||"(none)",b)
 if(/^\.(jpg|jpeg|png|bmp|webp|gif|tiff?)$/.test(e))add(r.types,'images',b)
 if(/^\.(mp4|webm|mov|avi)$/.test(e))add(r.types,'video',b)
 if(/cache|thumbs/i.test(f))add(r.types,'cache',b)
 if(/^(dist\/[^/]+\/)|\/(bin|obj|test[A-Z])\/|\.(dll|exe|pdb)$/.test(f))add(r.types,'build',b)
 if(/\/web\/|^web\d|^world\d|\/viewer\/|\.html$/i.test(f))add(r.types,'web',b)
 if(/^lab\/animal-world\/photos\//.test(f))add(r.types,'animals',b)
 else if(/^(lab|artifacts|evidence)\/.*\.(jpg|png|webp)$/i.test(f))add(r.types,'labImages',b)
 if(/\.pml(ive)?$/.test(f))projects.push(f)
 if(/^dist\/.*\.zip$/.test(f))r.zips.push([f,b])
 if(r.top.length<30||b>r.top[29][1]){r.top.push([f,b]);r.top.sort((a,b)=>b[1]-a[1]);r.top.length=Math.min(30,r.top.length)}
 if(b>=1048576){if(!sizes.has(b))sizes.set(b,[]);sizes.get(b).push(f)}
 }}
walk('')
r.duplicatesOverMiB={count:0,bytes:0,examples:[]}
for(const [b,files] of sizes)if(files.length>1){let hashes=new Map();for(const f of files){let h=crypto.createHash('sha256').update(fs.readFileSync(f)).digest('hex');if(hashes.has(h)){let d=r.duplicatesOverMiB;d.count++;d.bytes+=b;if(d.examples.length<15)d.examples.push([hashes.get(h),f,b])}else hashes.set(h,f)}}
r.projects=projects
if(process.argv.includes('--json'))console.log(JSON.stringify(r,null,2))
else{
 console.log('Total bytes:',r.bytes,' Files:',r.count)
 console.table(Object.entries(r.folders).sort((a,b)=>b[1].bytes-a[1].bytes).map(([folder,v])=>({folder,...v})))
 console.table(r.types)
 console.log('Largest files (bytes)');console.table(r.top)
 console.log('Review only: duplicate files >=1 MiB');console.log(r.duplicatesOverMiB)
}