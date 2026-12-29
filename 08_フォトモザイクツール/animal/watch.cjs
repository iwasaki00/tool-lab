const fs=require('fs'),path=require('path'),assert=require('assert'),{chromium}=require('playwright')
const {execFileSync}=require('child_process')
const out='artifacts/animal-world',web=out+'/web',dir=out+'/videos'
const json=f=>JSON.parse(fs.readFileSync(f,'utf8').replace(/^\uFEFF/,''))
const m=json(web+'/manifest.json')
const clips=[],traces=[]
async function main(){
 const movie=process.argv.includes('--record')
 const temp=fs.mkdtempSync('lab/animal-world/record-')
 const browser=await chromium.launch()
 try{
 for(const [i,label,speed] of [[0,'MOSAIC',0],[1,'MANUAL ZOOM',0],[2,'INFINITE FLIGHT',1.8],[3,'DREAM',3.25],[4,'CINEMA PRO',2.5],[5,'DISCOVERY',5],[6,'COMPLETE TOUR',5]]){
  const capture=movie&&i<5
  if(!movie&&!i)continue
  const p=await browser.newPage({viewport:{width:960,height:540},recordVideo:capture?{dir:temp,size:{width:960,height:540}}:undefined})
  const errs=[]
  p.on('pageerror',e=>errs.push(e.message))
  const work=m.works[[0,0,6,7,4,3,5][i]]
  await p.route('http://localhost/**',route=>{
    const f=new URL(route.request().url()).pathname.slice(1)||'index.html'
    if(!/^[\w.-]+$/.test(f))return route.abort()
    if(f==='manifest.json')return route.fulfill({json:{...m,start:work.id}})
    return route.fulfill({path:path.resolve(web,f)})
  })
  if(!i){
   await p.goto('http://localhost/'+work.image)
   await p.evaluate(async()=>{
    let im=document.images[0];await im.decode()
    const c=document.createElement('canvas');c.width=960;c.height=540
    document.body.replaceChildren(c);document.body.style='margin:0;background:#0b191b;display:grid;place-items:center;height:100vh'
    const ctx=c.getContext('2d')
    const cells=Array.from({length:48*36},(_,i)=>[i%48,Math.floor(i/48)]).sort((a,b)=>a[0]+a[1]+Math.random()*10-b[0]-b[1]-5)
    let k=0,t=performance.now()
    function draw(now){
     let end=Math.min(cells.length,Math.floor((now-t)/4550*cells.length))
     while(k<end){
      const [x,y]=cells[k++]
      ctx.drawImage(im,x*im.naturalWidth/48,y*im.naturalHeight/36,im.naturalWidth/48,im.naturalHeight/36,120+x*15,y*15,15,15)
     }
     if(k<cells.length)requestAnimationFrame(draw)
    }
    requestAnimationFrame(draw)
   })
   await p.waitForTimeout(6300)
  }else{
   await p.goto('http://localhost/')
   await p.waitForFunction(()=>window.lab&&lab.metrics().loaded>=2)
   await p.evaluate(()=>document.querySelector('#view').click())
   let detail=0
   if(i===1){
    await p.evaluate(()=>document.querySelector("#record8").click())
    const map=json(web+'/'+work.map)
    const cell=map.layout.Cells.filter(c=>c.NextWorkId&&c.NextWorkId!==work.id).sort((a,b)=>Math.hypot(a.X-.49,a.Y-.49)-Math.hypot(b.X-.49,b.Y-.49))[0]
    const b=await p.evaluate(()=>lab.metrics().box)
    await p.mouse.move(b.x+(cell.X+cell.Width/2)*b.w,b.y+(cell.Y+cell.Height/2)*b.h)
    for(let j=0;j<24;j++){
     await p.mouse.wheel(0,-105);await p.waitForTimeout(110)
     const route=await p.evaluate(()=>{document.querySelector('#end8').click();return lab.log8()})
   fs.writeFileSync(out+'/reports/route-'+i+'.json',JSON.stringify(route))
   assert(route.keys.length>1)
   const v=await p.evaluate(()=>lab.metrics())
     detail=Math.max(detail,v.displayPx)
     if(v.depth)break
    }
    await p.waitForFunction(()=>lab.metrics().depth>0,null,{timeout:5000})
    for(let j=0;j<16;j++){
     await p.mouse.wheel(0,190);await p.waitForTimeout(95)
     if(!await p.evaluate(()=>lab.metrics().depth))break
    }
    assert.equal(await p.evaluate(()=>lab.metrics().depth),0)
    console.log('Reverse OK',detail)
    await p.waitForTimeout(2200)
   }else{

    await p.evaluate(({label,i,speed})=>{
     document.querySelector('#preset').value=i===6?'STANDARD':label
     document.querySelector('#routes').value=i===6?'COMPLETE TOUR':'NO REPEAT'
     document.querySelector('#selfRate').value=0
     document.querySelector('footer input').value=speed
     document.querySelector('#record8').click()
     document.querySelector('#auto').click()
    },{label,i,speed})
    await p.waitForTimeout(capture?6800:1500)
    await p.waitForFunction(()=>lab.metrics().depth>0,null,{timeout:16000})
   }
   const v=await p.evaluate(()=>[lab.metrics(),lab.journeyLog()])
   traces.push({label,keys:route.keys.length,detail,depth:v[0].depth,errors:v[0].errors,mode:v[0].mode,journey:v[1]})
   console.log(label,v[0].depth,v[0].mode,v[0].errors,errs)
   assert(!errs.length&&!v[0].errors)
  }
  await p.close()
  if(capture)clips.push([await p.video().path(),label])
 }
 }finally{await browser.close()}
 fs.writeFileSync(out+'/reports/viewer.json',JSON.stringify(traces,null,2))
 if(movie){
  fs.mkdirSync(dir,{recursive:true})
  const args=clips.flatMap(([f])=>['-i',f])
  let filter=clips.map(([,label],i)=>'['+i+':v]trim=start=0.35:duration=6,setpts=PTS-STARTPTS,fps=25,tpad=stop_mode=clone:stop_duration=6,trim=duration=6,drawtext=text=\''+label+'\':x=22:y=24:fontsize=18:fontcolor=white:box=1:boxborderw=9:boxcolor=black@0.55,fade=in:d=0.22,fade=out:st=5.76:d=0.24[v'+i+']').join(';')+';[v0][v1][v2][v3][v4]concat=n=5:v=1:a=0[v]'
  fs.writeFileSync(temp+'/ff.json',JSON.stringify({args,filter}))
  execFileSync('ffmpeg',['-n','-loglevel','error',...args,'-filter_complex',filter,'-map','[v]','-pix_fmt','yuv420p','-c:v','libx264','-crf','19',dir+'/ANIMAL-WORLD.mp4'],{stdio:'inherit'})
 }
}
main().catch(e=>{console.error(e);process.exitCode=1})
