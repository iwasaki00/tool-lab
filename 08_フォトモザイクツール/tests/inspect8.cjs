const fs=require('fs'),cp=require('child_process'),assert=require('assert')
for(const f of process.argv.slice(2)){
 const file='evidence/v0.8/'+f+'.mp4',stat=JSON.parse(fs.readFileSync('evidence/v0.8/'+f+'.json'))
 const info=JSON.parse(cp.execFileSync('ffprobe',['-v','error','-show_entries','format=duration:format_tags:stream=codec_name,width,height,r_frame_rate,nb_frames,pix_fmt,duration,start_time','-of','json',file]))
 assert(!JSON.stringify(info).includes('Users'))
 const [v,a]=info.streams
 const raw=cp.execFileSync('ffmpeg',['-v','error','-i',file,'-vf','scale=96:54:flags=area','-fps_mode','passthrough','-pix_fmt','gray','-f','rawvideo','-'],{maxBuffer:40000000})
 let white=0,black=0,equal=0,edge=0,delta=[],n=96*54
 assert(raw.length/n===stat.Expected)
 for(let x=0;x<raw.length;x+=n){
   let hi=0,lo=255,d=0,top=0,bottom=0,left=0,right=0
   for(let j=0;j<n;j++){
     const y=raw[x+j]
     hi=Math.max(hi,y);lo=Math.min(lo,y);d+=Math.abs(y-raw[(x+raw.length-n)%raw.length+j])
     if(j<96)top+=y;if(j>=n-96)bottom+=y;if(j%96===0)left+=y;if(j%96===95)right+=y
   }
   if(hi<6)black++;if(lo>249)white++;if(x&&d===0)equal++
   if(Math.min(top,bottom,left,right)<54*4)edge++
   delta.push(d/n)
 }
 let seam=delta.shift(),max=Math.max(...delta),cut=delta.indexOf(max)+1
 delta.sort((a,b)=>a-b)
 const result={info,frames:raw.length/n,black,white,blackEdges:edge,equalAdjacent:equal,lastFirst:seam,p95:delta[Math.floor(delta.length*.95)],max,cut,audioGap:a?+a.duration-v.duration:null}
 console.log(f,result.frames,black,white,edge,equal,seam.toFixed(3),max.toFixed(3),cut)
 fs.writeFileSync('evidence/v0.8/'+f+'.qa.json',JSON.stringify(result,null,2))
}
