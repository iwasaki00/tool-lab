const $=id=>document.getElementById(id)
const base={count:1,infer:640,delegate:'CPU',resolution:'640x480',hz:30,fps:30,filter:'One Euro',skeleton:true}
export const profiles={
 AUTO:{...base},'HIGH SPEED':{...base,resolution:'320x240',infer:320,skeleton:false,filter:'EMA'},
 BALANCED:{...base},'HIGH ACCURACY':{...base,resolution:'1280x720',infer:1280,hz:20,filter:'平均'},
 'DUAL HAND':{...base,count:2,hz:20},CUSTOM:{}
}
export const cases=[
 ['基準',{}],['GPU',{delegate:'GPU'}],['両手',{count:2}],['GPU 両手',{delegate:'GPU',count:2}],
 ['320',{resolution:'320x240',infer:320}],['HD',{resolution:'1280x720',infer:1280}],
 ['縮小',{infer:320}],['15 Hz',{hz:15,filter:'平均'}],['20 Hz',{hz:20,filter:'EMA'}],
 ['描画なし',{skeleton:false,filter:'なし'}]
].map(([name,p])=>({name,...base,...p}))
const avg=a=>a.length?a.reduce((s,v)=>s+v,0)/a.length:null
const round=n=>n==null?null:+n.toFixed(2)
export function stats(ms){
 const all=ms.slice().sort((a,b)=>a-b)
 return {mean:round(avg(all)),p95:round(all[Math.ceil(all.length*.95)-1]),max:round(all.at(-1))}
}
export function pick(rows){
 return rows.filter(r=>!r.error&&r.config.count===1&&r.fps>0).sort((a,b)=>b.fps-a.fps||a.p95-b.p95)[0]
}
export function lab(camera,host,launch,finish){
 let rows=[],sample,testing=false,cancelled=false,error='',ready=0
 const wait=ms=>new Promise(r=>setTimeout(r,ms))
 const columns={name:'条件',camera:'映像 fps',fps:'認識 fps',draw:'描画 fps',mean:'平均',p95:'P95',max:'最大',transfer:'画像準備',cpu:'CPU %',mb:'MB',drops:'破棄',loss:'消失',jitter:'揺れ %',rtt:'RTT',error:'除外理由'}
 function render(){
  $('results').replaceChildren();$('chart').replaceChildren()
  const head=$('results').insertRow()
  for(const name of Object.values(columns)){
   const th=document.createElement('th');th.textContent=name;head.append(th)
  }
  for(const r of rows){
   const tr=$('results').insertRow()
   for(const key in columns)tr.insertCell().textContent=r[key]??'—'
   if(r.error)continue
   const line=document.createElement('div'),bar=document.createElement('i')
   bar.className=r.config.delegate==='GPU'?'gpu':''
   bar.style.width=Math.min(100,r.fps/30*100)+'%'
   line.append(r.name,bar,r.fps+' fps');$('chart').append(line)
  }
 }
 function frame(data,xy,drawn){
  ready++
  if(!sample)return
  sample.ms.push(data.ms);sample.transfer.push(camera.transfer)
  if(drawn)sample.draw++
  if(!xy&&sample.visible)sample.loss++
  sample.visible=!!xy
  if(xy)sample.points.push(xy)
 }
 async function measure(item){
  const {name,...config}=item
  error='';ready=0
  await launch(config)
  const start=performance.now()
  while(!error&&!cancelled&&ready<4&&performance.now()-start<13000)await wait(50)
  if(error||ready<4||cancelled)throw Error(error||'推論の開始待ち超過')
  const v=camera.video,actual=v.videoWidth+'x'+v.videoHeight
  if(actual!==config.resolution)throw Error('要求 '+config.resolution+' / 実際 '+actual)
  const t=performance.now(),f=camera.total,d=camera.dropped
  const s=sample={ms:[],transfer:[],points:[],draw:0,loss:0,cpu:[],ram:[],rtt:[]}
  while(!error&&!cancelled&&performance.now()-t<3000){
   const h=host();s.cpu.push(h.cpu);s.ram.push(h.mb);s.rtt.push(h.rtt)
   await wait(100)
  }
  sample=null
  const sec=(performance.now()-t)/1000
  if(error||cancelled||!s.ms.length)throw Error(error||'認識更新なし')
  const variance=i=>{
   const values=s.points.map(p=>p[i]),mean=avg(values)
   return avg(values.map(v=>(v-mean)**2))
  }
  return {name,config,actual,seconds:round(sec),camera:round((camera.total-f)/sec),fps:round(s.ms.length/sec),draw:round(s.draw/sec),
   ...stats(s.ms),transfer:round(avg(s.transfer)),cpu:round(avg(s.cpu)),mb:round(avg(s.ram)),drops:camera.dropped-d,
   loss:s.loss,jitter:s.points.length>1?round(100*Math.sqrt(variance(0)+variance(1))):null,rtt:round(avg(s.rtt))}
 }
 async function run(auto=false,custom=null){
  if(testing)return
  testing=true;cancelled=false
  if(!custom)rows=[]
  const plan=custom?[{...custom,name:'設定 '+(rows.length+1)}]:auto?cases.slice(0,2):cases.slice()
  try{
   for(let i=0;i<plan.length&&!cancelled;i++){
    const item=plan[i]
    $('report').textContent='測定中 '+(i+1)+' / '+plan.length+'　'+item.name+'　手を同じ位置に保ってください'
    try{rows.push(await measure(item))}
    catch(e){
     rows.push({name:item.name,config:item,error:String(e.message)})
     if(/カメラ権限|カメラがありません|切断されました|カメラ使用中/.test(e.message)){cancelled=true;break}
    }
    render()
    if(i===9&&pick(rows))plan.push({...pick(rows).config,name:'最速の再測定'})
   }
  }finally{
   testing=false;sample=null;render()
   const best=cancelled?null:pick(rows)
   $('report').textContent=cancelled?'中断しました':best?'AUTO 推奨　'+best.name+' ・ '+best.config.delegate+' ・ '+best.config.resolution+' ・ '+best.fps+' fps':'測定できた条件がありません'
   finish(custom?null:best?.config,auto,cancelled)
  }
 }
 $('export').onclick=()=>{
  const a=document.createElement('a')
  a.href=URL.createObjectURL(new Blob([JSON.stringify(rows,null,2)],{type:'application/json'}))
  a.download='motion-lab.json';a.click();setTimeout(()=>URL.revokeObjectURL(a.href),3000)
 }
 return {run,frame,get testing(){return testing},abort(){cancelled=true},fail(msg){error=msg}}
}
