const path=require('path'),fs=require('fs'),assert=require('node:assert/strict')
const root=process.argv[2]
let json=0,jpg=0
for(const item of fs.readdirSync(root,{recursive:true,withFileTypes:true})){
 const f=path.join(item.parentPath,item.name)
 if(!item.isFile())continue
 assert(!/\.(mp4|webm|zip|sqlite|pml|part|bak)$|^(ffmpeg|ffprobe)\.exe$/i.test(item.name),item.name)
 if(/\.json$/i.test(f)){
  const text=fs.readFileSync(f,'utf8').replace(/^\uFEFF/,'')
  const check=v=>{
   if(typeof v==='string')assert(!/(?:[A-Za-z]:[\\/]|file:\/\/|^\\\\)/.test(v),item.name)
   else if(v&&typeof v==='object')for(const [k,x] of Object.entries(v)){
    assert(!/^(GPS.*|Exif.*|localpath|filepath)$/i.test(k),item.name);check(x)
   }
  }
  check(JSON.parse(text));json++
 }else if(/\.jpg$/i.test(f)){
  const buf=fs.readFileSync(f)
  assert(!buf.includes(Buffer.from('Exif\0\0'))&&!buf.includes(Buffer.from('http://ns.adobe.com/xap/1.0/')),item.name);jpg++
 }else if(/\.(cmd|ps1|html|js|css)$/i.test(f))assert(!/[A-Z]:\\(?:Users|_wk)\\/i.test(fs.readFileSync(f,'utf8')),item.name)
}
console.log('No local paths / GPS fields in JSON',json,'no EXIF/XMP signatures in JPEG',jpg)
