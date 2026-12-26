module.exports=async ({p,wait,out,log})=>{
 const path=require('path')
 const cells=await p.evaluate(async()=>{
   const get=f=>fetch(f).then(r=>r.json())
   const m=await get('manifest.json'),w=m.works[0],map=(await get(w.map)).layout,hd=await get(m.detail)
   document.querySelector('#quality').selectedIndex=3
   document.querySelector('#profile').selectedIndex=1
   document.querySelector('#title').hidden=document.querySelector('#level').hidden=true
   document.querySelector('#view').click()
   lab.settings.start=.5
   const b=lab.metrics().box
   const material=c=>hd[c.MaterialId+'-FFFFFF-0']?.at(-1)
   const c=map.Cells.find(c=>c.MaterialId===w.target&&c.Column>0&&c.Column<map.Columns-1&&c.Row>0&&c.Row<map.Rows-1)
   const canvas=document.querySelector('canvas')
   const x=b.x+b.w*(c.X+c.Width/2),y=b.y+b.h*(c.Y+c.Height/2)
   canvas.setPointerCapture=()=>{}
   for(const [k,u,v] of [['down',x,y],['move',576,360],['up',576,360]])canvas.dispatchEvent(new PointerEvent('pointer'+k,{clientX:u,clientY:v,pointerId:1}))
   for(let i=0;i<4;i++)canvas.dispatchEvent(new WheelEvent('wheel',{clientX:576,clientY:360,deltaY:-Math.log(6)/.008}))
   document.querySelector('#view').click()
   return map.Cells.filter(t=>Math.abs(t.Column-c.Column)+Math.abs(t.Row-c.Row)<=1&&material(t)).map(t=>({b:lab.rect(lab.metrics().box,{x:t.X,y:t.Y,w:t.Width,h:t.Height}),c:t,source:material(t),center:t===c}))
 })
 for(const [name,mode,ring] of [['A',0,false],['D-center',3,false],['D',3,true],['E',4,true]]){
  await p.evaluate(([mode,ring])=>{document.querySelector('#around').checked=ring;lab.setMode(mode)},[mode,ring])
  await wait(1400)
  const png=await p.screenshot({path:path.join(out,name+'.png')})
  const errors=await p.evaluate(async({cells,png})=>{
    const ref=document.createElement('canvas');ref.width=1152;ref.height=720
    const g=ref.getContext('2d',{willReadFrequently:true})
    const shot=new Image();shot.src='data:image/png;base64,'+png;await shot.decode();g.drawImage(shot,0,0)
    const result=g.getImageData(0,0,1152,720).data,err=[]
    for(const {c,b,source,center} of cells){
      const s=new Image();s.src=source.src;await s.decode()
      g.drawImage(s,b.x,b.y,b.w,b.h)
      g.fillStyle='#'+c.TintRGB.toString(16).padStart(6,'0');g.globalAlpha=c.TintPercent/100
      g.fillRect(b.x,b.y,b.w,b.h);g.globalAlpha=1
      const refData=g.getImageData(0,0,1152,720).data
      let n=0,ss=0
      for(let y=Math.max(0,Math.ceil(b.y)+3);y<Math.min(720,b.y+b.h-3);y++)
       for(let x=Math.max(0,Math.ceil(b.x)+3);x<Math.min(1152,b.x+b.w-3);x++)
        for(let a=0;a<3;a++){const i=4*(x+1152*y)+a;ss+=(result[i]-refData[i])**2;n++}
      err.push({center,px:source.px,rmse:Math.sqrt(ss/n)})
    }
    return err
  },{cells,png:png.toString('base64')})
  log({name,errors,m:await p.evaluate(()=>lab.metrics())})
  console.log(name,errors)
 }
}
