import {clamp} from './engine.mjs'
import {dist} from './precision.mjs'
import {sideName} from './assist.mjs'
const $=id=>document.getElementById(id)
export const q=(a,p=.5)=>a.slice().sort((x,y)=>x-y)[Math.round((a.length-1)*p)]??0
const steps=['自然に構えて静止','手を開いて静止','親指と人差し指を合わせて静止','つまんで離す × 5 回','親指と中指を合わせる','つまんだまま上下左右へ','握って開く','指先で無理のない範囲の四隅へ']
const conditions=['手のひら','手の甲','少し傾ける','横向き','近距離','遠距離','中央','画面端','指の重なり']
const labels={enter:'開始距離',exit:'解除距離',confirm:'確定 ms',hold:'保持 ms',delay:'解除保留 ms',loss:'消失許容 ms',deadzone:'静止域 ‰',gain:'感度',filter:'手ブレ補正'}
const settings=(v,old)=>Object.entries(v).map(([k,a])=>(labels[k]||k)+' '+(old?old[k]+' → ':'')+a).join('　／　')
const round=x=>+x.toFixed(3)
export function summary(frames){
 const valid=frames.filter(f=>f.g),ratios=valid.map(f=>f.g.ratios[0])
 const intervals=[],loss=[],moves=[]
 let missing,prev
 for(const f of frames){
  if(!f.g){missing??=f.t;continue}
  if(missing!=null){loss.push(f.t-missing);missing=null}
  if(prev){intervals.push(f.t-prev.t);moves.push(dist(f.raw,prev.raw))}
  prev=f
 }
 const ms=frames.at(-1).t-frames[0].t
 if(missing!=null)loss.push(frames.at(-1).t-missing)
 return {ms,frames:frames.length,fps:round((frames.length-1)*1000/(ms||1)),landmarks:round(frames.filter(f=>f.hand?.length===21).length/frames.length),
 usable:round(valid.length/frames.length),gesture:round(valid.filter(f=>!['NONE','AMBIGUOUS'].includes(f.g.name)).length/frames.length),
 losses:loss.length,lostMs:loss.reduce((a,b)=>a+b,0),loss90:q(loss,.9),interval:q(intervals),jitter:round(q(moves)),pinch:[.1,.5,.9].map(p=>round(q(ratios,p))),
 middle:round(q(valid.map(f=>f.g.ratios[1]))),size:round(q(valid.map(f=>f.g.size))),orientation:[...new Set(valid.map(f=>f.g.orientation))],
 angles:[0,1,2,3,4].map(i=>Math.round(q(valid.map(f=>f.g.angles[i])))),
 range:[0,1].map(i=>round(q(valid.map(f=>f.raw[i]),.95)-q(valid.map(f=>f.raw[i]),.05)))}
}
export function recommend(a){
 if(a.length!==8||a.some(v=>v.usable<.65||v.frames*v.usable<8||v.ms<900))return null
 const low=Math.max(a[2].pinch[2],a[5].pinch[2]),high=a[1].pinch[0]
 if(high-low<.16||low>.55||high<.27||Math.min(...a[7].range)<.15)return null
 const enter=+clamp(low+Math.min(.1,(high-low)*.24),.1,.6).toFixed(2)
 const exit=+clamp(enter+Math.min(.18,(high-low)*.4),.2,.9).toFixed(2)
 if(exit>=high||exit-enter<.055)return null
 const ms=q(a.map(v=>v.interval)),j=a[0].jitter
 return {enter,exit,confirm:clamp(Math.round(ms/4)*5,45,120),hold:clamp(Math.round(((a[3].closedMs??300)+100)/10)*10,300,700),
 delay:clamp(Math.round(ms/20)*50,100,250)===250?300:clamp(Math.round(ms/20)*50,100,200),
 loss:q(a.map(v=>v.loss90),.9)>100?150:100,deadzone:clamp(Math.round(j*1100),1,24),
 gain:+clamp(.85/Math.max(...a[7].range),.8,1.5).toFixed(1),filter:j>.012?'平均':'One Euro'}
}
export function download(name,data){
 const a=document.createElement('a')
 a.href=URL.createObjectURL(new Blob([JSON.stringify(data)],{type:'application/json'}));a.download=name;a.click();setTimeout(()=>URL.revokeObjectURL(a.href),2000)
}
export function personal(c,cfg,apply,save,leave,validate){
 let frames=[],results=[],index=0,recording=false,diag=false,side,camera,proposal
 const report=s=>$('pStatus').textContent=s
 const list=()=>c.people??=[]
 function refresh(){
  $('pList').replaceChildren(...list().map((p,i)=>new Option([p.name,sideName(p.side),p.camera,p.date].join(' / '),i)))
  $('pList').selectedIndex=list().length-1;show()
 }
 const selected=()=>list()[$('pList').selectedIndex]
 function show(){
  const p=selected()
  $('pValues').textContent=p?settings(p.values):'未保存'
  $('pName').value=p?.name||'マイ設定'
 }
 function store(p){
  if(list().length>=12)return report('上限12件。不要な設定を削除してください。')
  if(!p||!['Left','Right'].includes(p.side)||![p.name,p.camera,p.date].every(v=>typeof v==='string'&&v.length<=100)||!validate(p.values))return report('設定形式または値が不正です')
  list().push({name:p.name.slice(0,24),camera:p.camera,side:p.side,date:p.date,values:p.values})
  refresh();save();report('保存しました。適用して従来方式と比べてください。')
 }
 const name=()=>$('pName').value.trim().slice(0,24)||'マイ設定'
 $('pList').onchange=show
 $('pApply').onclick=()=>{const p=selected();if(p){apply(p.values,p.name);leave()}}
 $('pClone').onclick=()=>{if(selected())store({...selected(),name:name()+' 複製'})}
 $('pRename').onclick=()=>{if(selected()){selected().name=name();refresh();save()}}
 $('pDelete').onclick=()=>{if(selected()){list().splice($('pList').selectedIndex,1);refresh();save()}}
 $('pOut').onclick=()=>{if(selected())download('profile.json',selected())}
 $('pIn').onchange=async e=>{try{const file=e.target.files[0];if(file.size>16000)throw Error();store(JSON.parse(await file.text()))}catch{report('プロファイルを読み込めません')}e.target.value=''}
 $('pSave').onclick=()=>{if(proposal)store({name:name(),side,camera,date:new Date().toLocaleString(),values:proposal})}
 $('pData').onclick=()=>download('measure.json',results)
 function prompt(){
  $('pStep').textContent=diag?'条件を選び、同じ姿勢を3秒保持':index<8?(index+1)+' / 8　'+steps[index]:'測定終了'
  $('pMeasure').hidden=!diag&&index===8
  $('pMeasure').textContent=recording?'記録中…':'測定開始'
  $('pMeasure').disabled=recording
  $('pSave').hidden=!proposal
  $('pSummary').textContent=proposal?'現在 → 推奨候補　'+settings(proposal,cfg):''
  $('pResults').textContent=results.map((r,i)=>(r.condition||steps[i])+'　点取得 '+Math.round(r.landmarks*100)+'%　判定 '+Math.round(r.gesture*100)+'%　消失 '+r.losses+'回　距離 '+r.pinch.join('/')+'　揺れ '+r.jitter+'　'+r.fps+' fps '+(r.target?'申告 '+r.target+' 一致 '+r.match+'%':'')).join('\n')
 }
 function reset(d){
  diag=d;recording=false;index=0;side=null;proposal=null;frames=[];results=[]
  $('pDiag').hidden=!d;$('pProfiles').hidden=d
  $('pTitle').textContent=d?'姿勢・距離診断':'PERSONAL CALIBRATION'
  refresh();prompt();report('カメラ開始後、片手を映して測定してください。')
 }
 $('pCondition').replaceChildren(...conditions.map(v=>new Option(v)))
 $('pRestart').onclick=()=>reset(diag)
 let condition,target
 $('pMeasure').onclick=()=>{
  if($('bcGo').textContent!=='カメラ停止')return report('先に右上のカメラ開始を押してください。')
  condition=$('pCondition').value;target=$('pGoal').value;frames=[];recording=true;prompt()
 }
 function pause(){recording=false;frames=[];prompt();report('測定停止。カメラと手を確認して再測定してください。')}
 function sample(f){
  if(!recording)return
  const device=(document.querySelector('video').srcObject?.getVideoTracks()[0]?.label||c.camera||'標準').slice(0,100)
  if(f.g&&!side){side=f.side;camera=device}
  if(side&&(device!==camera||f.g&&f.side!==side)){pause();report('カメラまたは手が変わりました。最初から再測定してください。');return}
  frames.push(f)
  const duration=diag?3000:[2200,2200,2200,6500,2200,4500,3500,5000][index]
  const left=duration-f.t+frames[0].t
  report((left/1000).toFixed(1)+' 秒　'+(f.g?sideName(f.side)+' ・ '+f.g.orientation:'手全体を映してください'))
  if(left>0&&frames.length<480)return
  const r=summary(frames);recording=false
  if(index===3&&!diag){
   const closed=results[2].pinch[2],gap=results[1].pinch[0]-closed
   let start=null
   const cycles=[]
   for(const f of frames){
    const v=f.g?.ratios[0]
    if(v<closed+gap*.3)start??=f.t
    if(start!=null&&v>closed+gap*.65){cycles.push(f.t-start);start=null}
   }
   if(cycles.length<3){prompt();report('つまみと開きの往復が3回未満です。大きく離し、再測定してください。');return}
   r.cycles=cycles.length;r.closedMs=q(cycles)
  }
  if(diag){
   r.condition=condition;r.target=target;r.match=Math.round(100*frames.filter(v=>v.g?.name===target).length/frames.length)
   results.unshift(r);results.length=Math.min(results.length,60);report('判定は検出頻度です。申告との一致率は指定した形を保持した場合のみ有効です。')
  }else if(r.usable<.65||r.usable*r.frames<8)report('取得不足です。明るい場所で同じステップを再測定してください。')
  else if(index===2&&results[1].pinch[0]-r.pinch[2]<.16)report('開いた距離と重なっています。指を合わせて再測定するか、最初からやり直してください。')
  else{
   results.push(r);index++;report('次の動作を準備して測定開始')
   if(index===8){proposal=recommend(results);report(proposal?'候補を保存し、一覧から適用してください。':'分離・範囲・測定量が不十分です。再測定または手動調整してください。')}
  }
  frames=[];prompt()
 }
 return {reset,pause,sample}
}
