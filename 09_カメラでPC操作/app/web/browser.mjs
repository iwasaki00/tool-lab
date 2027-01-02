import {Grip,presets,methods,delays,row,result,rate,signal} from './grip.mjs'
import {Surface,scenes} from './scenes.mjs'
import {sideName,overlay,inBounds,jp} from './assist.mjs'
import {clamp,mapPoint,describe} from './engine.mjs'
const $=id=>document.getElementById(id)
import {basis,Motion,initial,extra,assist,Dwell,pointer,continuity,Chime,fixed,dist} from './precision.mjs'
import {personal} from './personal.mjs'
import {Trace,review} from './review.mjs'
const fields={...extra,
 pointer:['移動方式',{A:'A 人差し指',B:'B 手のひら',C:'C 指先追従',D:'D リラックス'}],
 grip:['つかむ方法',methods],delay:['解除保留 ms',delays],loss:['消失許容 ms',delays],
 enter:['開始距離',.1,.6,.01],exit:['解除距離',.2,.9,.01],confirm:['確定 ms',30,300,5],hold:['保持 ms',100,1200,10],
 gain:['感度',.3,2,.1],filter:['手ブレ補正',['なし','平均','EMA','One Euro']]
}

export function browserLab(c,api){
 const root=$('browserLab'),stage=document.querySelector('.stage')
 const surface=new Surface($('surface')),cfg={...presets,...initial},grip=new Grip(cfg)
 let active=false,halted=true,scene='DRAG',x=.5,y=.5,motion=new Motion(),last=0,history=[],rows={},lost=null,identity,actionHand,prevWrist
 let heldAt=0,second=null,scroll,lastDetail={},pendingDouble=0,trial=0,lastId='',right=false,simulation=false
 
 const trace=new Trace(),player=review(trace,cfg),chime=new Chime(),dwell=new Dwell()
 let log,no=0,mode='',task='',locked=false,returning=false,ready=false,nowState='',prevHand,prevCtrl,profile='手動',before,lockId,pressAt
 const key=()=>[scene,task,profile,cfg.pointer,methods[cfg.grip],cfg.base,cfg.lock,cfg.click,cfg.enter,cfg.exit,cfg.confirm,cfg.hold,cfg.delay,cfg.loss,cfg.gain,cfg.filter,cfg.relax,cfg.dwell,cfg.shake,cfg.deadzone,cfg.snap,cfg.power,cfg.extend,cfg.magnet,cfg.fine,cfg.axis,cfg.large].join(' / ')
 const pixels=(a,b)=>Math.hypot((a[0]-b[0])*surface.el.clientWidth,(a[1]-b[1])*surface.el.clientHeight)
 const lastResult=text=>$('bcLast').textContent='前回　'+text
 function capture(reason){
  if(log){log.reason=reason;log.stop=reason;return}
  trace.push({t:Date.now(),no:++no,stop:reason,landmarks:[],xy:[x,y],phase:grip.phase,held:grip.down,profile,config:{...cfg},reason,failed:grip.down})
 }
 function frame(data,sides,selection){
  if(!active||halted||simulation||$('bcReport').open||mode==='review'){if(active&&!halted)last=data.frame;return}
  const t=data.frame,hand=data.landmarks[selection.id],aspect=$('overlay').width/$('overlay').height
  const r=stats()
  log={t,no:++no,aspect,ms:data.ms,fps:last&&t>last?Math.round(1000/(t-last)):0,sides,side:selection.side,hand,landmarks:data.landmarks,profile,config:{...cfg},scene,task,from:grip.phase,camera:true}
  if(!mode)r.frames=(r.frames||0)+1
  nowState=''
  try{process(data,sides,selection)}
  finally{
   Object.assign(log,{phase:grip.phase,held:grip.down,confirmed:grip.confirmed,lostMs:lost==null?0:t-lost,xy:[x,y],target:log.target||surface.hover?.dataset.hit,state:$('bcState').textContent,recognition:$('bcReading').textContent})
   if(mode==='personal')measure.sample(log)
   else{
    if(!log.g)r.missed=(r.missed||0)+1
    trace.push(log)
   }
   log=null
  }
 }
 function stats(){
  const id=key()
  if(!rows[id]&&Object.keys(rows).length>=160)delete rows[Object.keys(rows)[0]]
  return rows[id]??={...row(),settings:{...cfg},scene,task,profile}
 }
 function event(why){
  history.unshift({time:new Date().toISOString(),profile:key(),phase:grip.phase,reason:why,config:{...cfg},...lastDetail})
  history.length=Math.min(history.length,250)
  $('bcHistory').textContent=history.slice(0,14).map(r=>r.time.slice(11,23)+'　'+r.reason+'　'+(r.gesture||'')+' '+(r.ratio??'')).join('\n')
 }
 function flash(text){$('bcNote').textContent=text}
 function count(ok,type,t){
  if(ok==null)return
  result(stats(),ok,type,t-trial);trial=t
  if(log)Object.assign(log,{action:type,ok,failed:!ok})
  const r=stats()
  if(['left','right','double'].includes(type)){
   r.clicks=(r.clicks||0)+1;r.shift=(r.shift||0)+(pressAt?pixels(pressAt,[x,y]):0)
   if(ok)chime.play('tap',cfg,t)
  }
  if(['up','cancel'].includes(type))r.drops=(r.drops||0)+1
  lastResult((ok?'成功　':'未達　')+({left:'左クリック',right:'右クリック',double:'ダブルクリック',up:'ドロップ',cancel:'途中解除',vertical:'縦スクロール',horizontal:'横スクロール'}[type]||type))
 }
 function emit(a,t){
  if(['freeze','idle','move'].includes(a.action))return
  if(log){log.action=a.action;log.target=surface.hover?.dataset.hit}
  if(a.action==='down'){
   if(!surface.execute('down')){
    if(log)log.reason='つかめる対象なし'
    grip.finish('つかめる対象なし');count(false,'down',t);event('つかめる対象なし');lastResult('操作対象外 ・ 保持キャンセル');return
   }
   const r=stats();r.starts=(r.starts||0)+1;r.offset=(r.offset||0)+(pressAt?pixels(pressAt,[x,y]):0)
   heldAt=t;chime.play('start',cfg,t);event('保持開始');return
  }
  if(a.action==='up'||a.action==='cancel'){
   const ok=surface.execute(a.action)
   const reason=a.action==='up'&&!ok?a.reason+'・対象外で離した':a.reason
   const r=stats();r.heldMs+=Math.max(0,t-heldAt);r.reasons[reason]=(r.reasons[reason]||0)+1
   chime.play(a.action==='cancel'?'cancel':'end',cfg,t)
   count(ok,a.action,t);event(reason);if(log)log.reason=reason
   lastResult((ok?'ドラッグ成功 ・ ':'途中解除 ・ ')+reason);returning=true;flash((ok?'離しました ・ 成功　':'解除 ・ ')+reason);heldAt=0;return
  }
  const id=surface.hover?.dataset.hit
  let type=a.action
  if(type==='left'&&id==='double'&&pendingDouble&&t-pendingDouble<=600){type='double';pendingDouble=0}
  const ok=surface.execute(type,a.amount)
  if(ok===null){pendingDouble=t;flash('もう一度ピンチしてください');return}
  count(ok,type,t);event(type+(ok?' 成功':' 未達'))
 }
 function recover(t,returned=true){
  if(lost!=null){stats().lostMs+=Math.max(0,t-lost);lost=null;motion=new Motion();if(returned)event('再認識')}
 }
 function force(reason,t=Date.now()){
  if(!mode&&active&&!halted){
   capture(reason)
   if(!log&&grip.down)Object.assign(trace.frames.at(-1),{action:'cancel',held:false,phase:'強制解除'})
  }
  dwell.reset();locked=false;ready=false;prevHand=prevCtrl=null;pressAt=null
  if(grip.down)emit(grip.finish(reason),t)
  else{grip.clear();if(reason!==lastId)event(reason)}
  lastId=reason;scroll=null;right=false;second=null;prevWrist=null;motion=new Motion();pendingDouble=0
 }
 function stop(reason){
  if(!active)return
  if(mode==='personal')measure.pause()
  player.stop()
  force(reason);recover(Date.now(),false);halted=true;simulation=false;identity=null;actionHand=null
  $('bcReading').textContent='カメラ停止中';$('bcGo').textContent='カメラ開始';$('bcState').textContent=reason
  $('bcNote').textContent='練習停止中 ・ カメラ開始で再開';$('bcCursor').hidden=true;$('bcGauge').value=0
 }
 function display(msg){
  const cursor=$('bcCursor')
  cursor.style.left=x*100+'%';cursor.style.top=y*100+'%';cursor.hidden=halted
  cursor.className=lost!=null?'unseen':grip.down?'held':grip.press!=null?'ready':''
  $('bcState').textContent=lost!=null?'認識消失中 ・ 操作停止中':nowState||(grip.down?(scene==='SLIDER'?'スライダー調整中':cfg.grip==='toggle'?'切替 ・ ドラッグ保持中':'つかみました ・ ドラッグ保持中'):locked?'クリック位置固定中':surface.hover?'操作対象を選択中':'カーソル移動中')
  $('bcGauge').value=dwell.progress||grip.progress
  cursor.style.setProperty('--arc',$('bcGauge').value*100+'%')
  $('bcNote').textContent=grip.down&&lost===null?(cfg.grip==='toggle'?'保持継続中 ・ もう一度つまんで解除':cfg.grip==='fist'?'保持継続中 ・ 手を開いて解除':'保持継続中 ・ 指を離して解除'):msg
  const r=stats()
  $('bcScore').textContent='成功 '+r.success+' / '+r.attempts+'　'+rate(r)+'　途中解除 '+r.interrupted
 }
 function missing(reason,t,immediate=false){
  if(!active||halted)return
  if(log){log.reason=reason;log.jump=immediate;log.failed=immediate||!!identity}
  $('bcReading').textContent=log?.landmarks.length?'認識が不安定です ・ '+reason:'手を探しています'
  nowState='操作停止中';dwell.reset();ready=false;locked=false;motion.df=null
  if(mode==='personal')return
  if(!identity&&!grip.down){display(reason);return}
  scroll=null;second=null;right=false
  if(lost==null){lost=t;stats().losses++;event(reason)}
  if(immediate)force(reason,t)
  else if(grip.down||grip.press!=null)emit(grip.gap(t),t)
  display(reason+' ・ カーソル停止中')
 }
 function process(data,sides,selection){
  if(!active||halted||simulation)return
  const t=data.frame
  if(Date.now()-t>210||t<=last||document.hidden){missing('古い認識データ',Date.now(),true);return}
  if(last&&t-last>280){api.close('フレーム更新停止');return}
  last=t
  if($('bcReport').open)return
  const {id,side}=selection,hand=data.landmarks[id]
  const dual=!mode&&cfg.grip==='dual'&&cfg.click==='grip'
  const other=sides.findIndex(s=>s.side!==side&&s.score>=c.score)
  if(!hand||dual&&other<0){
   const replaced=identity&&sides.length&&!sides.some(s=>s.side===identity)
   missing(replaced?'別の手を検出':dual?'両手を映してください':selection.why||'手の認識消失',t,replaced||sides.length>1)
   return
  }
  if(identity&&identity!==side){missing('操作対象変更',t,true);return}
  const ctrl=dual?data.landmarks[other]:hand
  const aspect=$('overlay').width/$('overlay').height
  const g=describe(ctrl,aspect,{...c,...cfg,hand:dual?sides[other].side:side})
  const move=dual?describe(hand,aspect,{...c,...cfg,hand:side}):g
  if(!move||!g){missing('点不足・無効値・手が小さい可能性。手全体を近くに映してください',t);return}
  const wrist=hand[0],p=pointer(hand,cfg)
  Object.assign(log,{g,ratio:+g.ratios[0].toFixed(3),raw:mapPoint(p,c),other:dual?ctrl:null,quality:'21点・サイズ確認済み'})
  if(mode==='personal'){$('bcReading').textContent=sideName(side)+'を認識しました ・ '+jp[g.name];return}
  if(!continuity(prevHand,hand,lost!=null)||!continuity(prevCtrl,ctrl,lost!=null)){
   missing('手の連続性を確認できません',t,true);return
  }
  prevHand=hand;prevCtrl=ctrl
  const jump=(a,b)=>a&&Math.hypot(a.x-b.x,a.y-b.y)>.21
  if(jump(prevWrist,wrist)||dual&&jump(actionHand,ctrl[0])){missing('手首座標の急変',t,true);return}
  if(lost!==null&&grip.down&&t-lost>=cfg.loss)force('認識消失',t)
  recover(t);identity=side;prevWrist=wrist;actionHand=ctrl[0];lastId=''
  lastDetail={gesture:g.name,ratio:+g.ratios[0].toFixed(3),middle:+g.ratios[1].toFixed(3),size:+g.size.toFixed(3),distance:+g.distances[0].toFixed(3),orientation:g.orientation,side}
  $('bcReading').textContent=sideName(side)+'を認識しました　'+jp[g.name]
  if(!inBounds(grip.down?basis(hand,cfg.base):p,c)){log.out=true;log.failed=true;nowState='操作停止中';force('操作範囲外',t);display('操作範囲外 ・ 点線の内側に戻してください');return}
  const {xy}=motion.sample(hand,cfg,c,t)
  const allowed=['C','D'].includes(cfg.pointer)||move.name===(cfg.pointer==='A'?'POINTING':'OPEN PALM')
  if(cfg.click!=='grip'||scene==='SCROLL'){
   if(grip.down||grip.press!=null)force('スクロール競合',t)
   if(scene==='SCROLL'&&move.name==='TWO FINGERS'){
    nowState='スクロール中';scroll??=xy
    const dx=xy[0]-scroll[0],dy=xy[1]-scroll[1]
    if(Math.max(Math.abs(dx),Math.abs(dy))>.04){
     emit({action:Math.abs(dx)>Math.abs(dy)?'horizontal':'vertical',amount:Math.sign(Math.abs(dx)>Math.abs(dy)?dx:dy)*95},t);scroll=xy
    }
   }else{
    scroll=null
    if(allowed)moveTo(...motion.abs)
    const node=surface.hover,id=node?.dataset.hit
    if(!dwell.id)pressAt=[x,y]
    const valid=allowed&&cfg.click==='dwell'&&['BUTTON','MENU','PHOTO'].includes(scene)&&node?.tagName==='BUTTON'&&!['right','double'].includes(id)
    if(dwell.update(t,valid?id:null,x*surface.el.clientWidth,y*surface.el.clientHeight,cfg))emit({action:'left'},t)
    nowState=!allowed?'操作停止中':dwell.id?'滞在クリック判定中':'カーソル移動中'
   }
   overlay($('overlay'),p,xy,c,side,nowState)
   display(nowState==='スクロール中'?'2本指で上下・左右に移動':!allowed?'A は人差し指だけ、B は開いた手で移動':scene==='SCROLL'?'記事に合わせてから人差し指と中指を立ててください':cfg.click==='move'?'移動のみ ・ クリックしません':'左ボタン上に静止 ・ もう一度押すには一度外へ')
   return
  }
  scroll=null
  const sig=signal(g,cfg,grip)
  let msg=cfg.grip==='fist'?'握って保持 ・ 開いて解除':cfg.grip==='toggle'?'一度つまんで保持 ・ 再度つまんで解除':dual?sideName(sides[other].side)+'の指を合わせてください':'親指と人差し指を合わせてください'
  const rPinch=g.name==='RIGHT PINCH'&&!dual&&cfg.grip==='pinch'
  const prior=grip.phase
  if(!grip.down&&!motion.points.length&&(sig==='close'||rPinch)&&cfg.grip!=='fist'){
   grip.blocked=true;nowState='操作停止中';display('指を離して、移動先に合わせてからつまんでください');return
  }
  log.candidate=sig
  if(cfg.pointer==='D'&&!ready&&!grip.down){
   if(sig==='open'&&g.ratios[0]>=cfg.exit)ready=true
   else{moveTo(...motion.abs);display('誤入力防止 ・ 一度指を離してください');return}
  }
  if(!grip.down&&grip.press==null&&!second&&sig==='conflict'&&!rPinch){
   nowState='操作停止中';log.reason='ジェスチャー競合';display('指が重なっています。中指を親指から離してください');return
  }
  if(!locked&&!grip.down&&!grip.blocked&&grip.press==null&&(sig==='close'||rPinch)){
   pressAt=motion.points.at(-1)?.xy||[x,y]
   const pos=fixed(motion.points,t,cfg.lock,motion.abs,[x,y])
   if(cfg.lock!=='A')moveTo(...pos,true)
   lockId=surface.hover;locked=true
  }
  if(locked&&cfg.lock==='D'&&(surface.hit()?.closest('[data-hit]')||null)!==(lockId||null)){
   force('選択対象変更 ・ キャンセル',t);grip.blocked=true;lastResult('対象変更でキャンセル');return
  }
  if(!grip.blocked&&!grip.down&&grip.press===null&&(rPinch||second!=null)){
   if(rPinch){second??=t;right=t-second>=cfg.confirm;msg='親指と中指を離すと右クリック'}
   else{
    if(right&&g.ratios[1]>=cfg.exit&&sig==='open')emit({action:'right'},t)
    if(g.ratios[1]>=cfg.exit||sig==='close'){second=null;right=false}
   }
  }else{
   const a=grip.tick(t,sig)
   if(prior!==grip.phase)event(grip.phase)
   if(a.reason&&!grip.down&&a.action==='idle'){log.reason=a.reason;log.failed=true;lastResult(a.reason+' ・ キャンセル')}
   if(a.action==='down'){motion.drag(hand,cfg,c,t,true);locked=false}
   if(a.action==='move'){
    if(prior==='解除候補')motion.df=null
    const delta=motion.drag(hand,cfg,c,t,false)
    moveTo(x+delta[0],y+(scene==='SLIDER'&&cfg.axis==='on'?0:delta[1]))
    if(prior==='一時認識消失'||prior==='解除候補')flash('保持継続中')
   }else if(a.action==='idle'&&!grip.down&&!grip.blocked){
    if(allowed){
     moveTo(...motion.abs);motion.record(t,[x,y],surface.hover?.dataset.hit)
    }else{nowState='操作停止中';msg=cfg.pointer==='A'?'人差し指だけを伸ばして移動':'手のひらを開いて移動'}
   }
   if(grip.blocked)msg='手を開いてから、もう一度つかんでください'
   emit(a,t)
  }
  if(locked&&grip.press==null&&second==null){locked=false;returning=true}
  if(locked)nowState='クリック位置固定中 ・ '+(grip.confirmed?'つかむ準備中':'クリック判定中')
  if(grip.phase==='解除候補')nowState='解除を確認中'
  if(grip.blocked)nowState='操作停止中'
  overlay($('overlay'),p,xy,c,side,grip.phase)
  display(msg)
 }
 function moveTo(nx,ny,exact=false){
  const w=surface.el.clientWidth,h=surface.el.clientHeight
  if(!w||!h)return
  if(!exact){
   const d=Math.hypot(nx-x,ny-y)
   if(returning&&!grip.down){
    if(d>.065){nx=x+(nx-x)*.065/d;ny=y+(ny-y)*.065/d}
    else returning=false
   }
   if(!grip.down&&d<cfg.deadzone/1000){nx=x;ny=y}
   if(cfg.snap||cfg.extend||cfg.fine==='on'){
    const r=surface.el.getBoundingClientRect()
    const rects=[...surface.el.querySelectorAll('[data-hit]')].filter(n=>n!==surface.drag).map(n=>{
     const b=n.getBoundingClientRect()
     return {left:b.left-r.left,right:b.right-r.left,top:b.top-r.top,bottom:b.bottom-r.top}
    })
    const [a,b,near]=assist(nx*w,ny*h,rects,cfg,grip.down)
    const k=near&&cfg.fine==='on'&&d<.035?.55:1
    nx=x+(a/w-x)*k;ny=y+(b/h-y)*k
   }
  }
  if(log&&!grip.down&&motion.points.length&&dist(motion.abs,motion.points.at(-1).xy)<.012){
   const r=stats();r.samples=(r.samples||0)+1;r.jitter=(r.jitter||0)+pixels([nx,ny],[x,y])
  }
  nx=clamp(nx,.003,.997);ny=clamp(ny,.003,.997)
  const el=surface.el
  stats().travelPx+=Math.round(Math.hypot((nx-x)*el.clientWidth,(ny-y)*el.clientHeight))
  x=nx;y=ny
  if(surface.point(x,y)==='target'&&cfg.click==='grip'&&surface.game==='追従'&&performance.now()-surface.follow>350){
   surface.follow=performance.now();surface.execute('left');count(true,'追従',Date.now())
  }
 }
 function sync(){
  $('bcHand').value=c.hand
  $('bcSwap').textContent=c.swap?'左右判定を戻す':'左右判定を交換'
  surface.el.classList.toggle('large',cfg.large==='on')
  $('fatigue').value=stats().fatigue||0
  for(const k of Object.keys(fields))$('bc-'+k).value=cfg[k]
  $('bcRate').value=stats().rating
  $('bcSettingsText').textContent=profile+' ・ '+(cfg.click==='dwell'?'BUTTON / MENU / PHOTO の左クリック専用':cfg.click==='move'?'移動だけ試せます':cfg.grip==='dual'?'移動する手を先に映し、次に反対の手を映します。':'短いつまみで左クリック。長くつまむとドラッグ。')
 }
 const initialCfg={...presets,...initial}
 function restore(){
  Object.assign(cfg,initialCfg)
  profile=c.browser?.label||'手動'
  for(const [k,v] of Object.entries(c.browser||{})){
   if(!Object.hasOwn(fields,k)||typeof v!==typeof initialCfg[k])continue
   const el=$('bc-'+k);el.value=v
   if(el.value!==''&&el.validity.valid)cfg[k]=v
  }
  cfg.exit=Math.max(cfg.exit,+(cfg.enter+.05).toFixed(2))
  sync()
 }
 function change(){
  force('設定変更');recover(Date.now(),false);grip.clear();api.unlock();identity=null;actionHand=null
  c.prior=before||c.browser||initialCfg;before=null;c.browser={...cfg,label:profile};api.save();sync();trial=Date.now()
 }
 for(const [k,[name,choices,max,step]] of Object.entries(fields)){
  const label=document.createElement('label'),input=document.createElement(max?'input':'select')
  label.textContent=name;input.id='bc-'+k
  if(max)Object.assign(input,{type:'number',min:choices,max,step})
  else for(const [id,text] of Array.isArray(choices)?choices.map(v=>[v,v]):Object.entries(choices))input.add(new Option(text,id))
  input.onchange=()=>{
   if(!input.validity.valid||input.value==='')return sync()
   const value=typeof initialCfg[k]==='number'?Number(input.value):input.value
   if(k==='grip'&&(cfg.grip==='dual'||value==='dual')&&!halted)api.close('手数変更 ・ 再開してください')
   force('方式変更');profile='手動';cfg[k]=value;
   if(k==='pointer'&&value==='D')cfg.click='move'
   if(k==='sound'&&value==='on')chime.enable();cfg.exit=Math.max(cfg.exit,+(cfg.enter+.05).toFixed(2));change()
  }
  label.append(input);$(max||k==='filter'||Object.hasOwn(extra,k)&&!['base','click','lock'].includes(k)?'bcTune':'bcControls').append(label)
 }
 $('bcHand').onchange=()=>{c.hand=$('bcHand').value;$('choose').value=$('hand').value=c.hand;change()}
 $('bcReset').onclick=()=>{api.close('設定初期化');apply(initialCfg,'従来')}
 $('bcSwap').onclick=()=>{c.swap=!c.swap;change();flash('左右判定を交換しました')}
 $('bcFlip').onclick=()=>{
  c.mirror=!c.mirror;document.querySelector('video').style.transform='scale('+(c.mirror?-1:1)+','+(c.flip?-1:1)+')'
  $('mirror').checked=c.mirror;change();flash('プレビューと移動方向を反転しました')
 }
 function select(name){
  if(mode)leavePanel()
  force('画面変更');surface.afterRender=null;task='';$('challenge').hidden=true;recover(Date.now(),false);scene=name;surface.load(scene);sync();trial=Date.now()
  $('bcTip').textContent=scenes[name];$('bcSafety').hidden=name!=='SAFETY'
  for(const b of $('bcTabs').children)b.classList.toggle('selected',b.textContent===name)
 }
 for(const name of Object.keys(scenes)){
  const b=document.createElement('button');b.textContent=name;b.onclick=()=>select(name);$('bcTabs').append(b)
 }
 $('bcGo').onclick=async()=>{
  if(mode==='review')return
  if(cfg.sound==='on')chime.enable()
  if(!halted){api.close('カメラ停止');return}
  $('bcGo').disabled=true
  try{
   await api.open(cfg.grip==='dual'?2:c.count)
   if(active&&api.running()){
    halted=false;last=0;grip.clear();trial=Date.now();$('bcGo').textContent='カメラ停止';$('bcState').textContent='手を映してください'
   }
  }finally{$('bcGo').disabled=false}
 }
 $('fatigue').onchange=()=>stats().fatigue=+$('fatigue').value
 $('bcRate').onchange=()=>stats().rating=Number($('bcRate').value)
 $('bcExport').onclick=()=>{
  const a=document.createElement('a')
  a.href=URL.createObjectURL(new Blob([JSON.stringify({rows,history,settings:cfg},null,2)],{type:'application/json'}))
  a.download='browser-control.json';a.click();setTimeout(()=>URL.revokeObjectURL(a.href),3000)
 }
 $('bcShow').onclick=()=>{
  force('比較画面を開きました');recover(Date.now(),false)
  const avg=(a,b)=>b?(a/b).toFixed(2):'—',pct=(a,b)=>b?Math.round(a*100/b)+'%':'—'
  const table=$('bcTable');table.replaceChildren()
  function line(values){const tr=table.insertRow();for(const v of values)tr.insertCell().textContent=v}
  line(['画面 / 課題 / 設定 / 移動 / 保持 / 基準 / 固定 / 入力 / 数値順は JSON 参照','試行','成功','失敗','成功率','誤クリック','途中解除','消失','消失ms','保持ms','平均完了ms','移動px','評価','解除理由','誤クリック率','途中解除率','未取得率','クリック差px','開始差px','微動px','疲労'])
  for(const [k,r] of Object.entries(rows))if(r.attempts||r.losses||r.rating||r.travelPx)line([k,r.attempts,r.success,r.failed,rate(r),r.misclick,r.interrupted,r.losses,r.lostMs,r.heldMs,r.attempts?Math.round(r.completionMs/r.attempts):'—',r.travelPx,r.rating||'—',JSON.stringify(r.reasons),pct(r.misclick,r.clicks),pct(r.interrupted,r.drops),pct(r.missed||0,r.frames),avg(r.shift,r.clicks),avg(r.offset,r.starts),avg(r.jitter,r.samples),r.fatigue||'—'])
  $('bcReport').showModal()
 }
 $('bcHide').onclick=()=>$('bcReport').close()
 $('bcInterrupt').onclick=()=>{simulation=true;force('推論停止試験');api.close('推論停止試験')}
 setInterval(()=>{
  if(!active)return
  if(trace.frames.length&&Date.now()-trace.frames[0].t>10000)trace.frames=trace.recent(Date.now())
  if(halted)return
  const t=Date.now()
  if(last&&t-last>280){api.close('フレーム更新停止');return}
  if(lost!==null&&grip.down&&t-lost>=cfg.loss){force('認識消失',t);display('認識消失によって解除しました')}
  if(pendingDouble&&t-pendingDouble>600){pendingDouble=0;count(false,'double',t)}
 },30)
 function valid(values){
  if(!values||typeof values!=='object'||!Number.isFinite(values.enter)||!(values.exit>=values.enter+.049))return false
  return Object.entries(values).every(([k,v])=>{
   if(!Object.hasOwn(fields,k)||typeof v!==typeof initialCfg[k])return false
   const el=$('bc-'+k).cloneNode(true);el.value=v
   return el.value!==''&&el.validity.valid
  })
 }
 function apply(values,label){
  if(!valid(values))return
  if(values.grip&&values.grip!==cfg.grip&&!halted)api.close('方式変更')
  force('設定変更');before={...cfg,label:profile};Object.assign(cfg,values);profile=label;change()
 }
 $('baseline').onclick=()=>apply(initialCfg,'従来')
 $('undo23').onclick=()=>{const {label,...v}=c.prior||initialCfg;apply({...initialCfg,...v},label||'変更前')}
 const measure=personal(c,cfg,apply,api.save,leavePanel,valid)
 function panel(next,diagnosis=false){
  if(mode==='personal')measure.pause();force('モード変更');recover(Date.now(),false);player.stop()
  if(next==='review'&&!halted)api.close('再生のためカメラ停止')
  mode=next;task='';$('challenge').hidden=true
  $('personal').hidden=next!=='personal';$('review').hidden=next!=='review'
  $('bcGo').disabled=next==='review'
  for(const id of ['bcBox','bcTip','bcSafety','bcNote','bcLast','rSave','bcGauge','bcScore','bcState'])$(id).hidden=!!mode||id==='bcSafety'&&scene!=='SAFETY'
  if(mode==='personal')measure.reset(diagnosis)
  if(mode==='review')player.update()
  if(!mode){$('bcState').textContent=halted?'カメラ停止中':'手を映してください';trial=Date.now();sync()}
 }
 function leavePanel(){panel('')}
 $('pBack').onclick=$('rBack').onclick=leavePanel
 $('pCal').onclick=()=>panel('personal')
 $('diag').onclick=()=>panel('personal',true)
 $('replay').onclick=()=>panel('review')
 const tasks=['直線','曲線','長距離','途中で2秒静止','途中で手を回す','細かな調整','5回繰り返し','途中で手を隠す']
 $('bcTask').replaceChildren(...tasks.map(v=>new Option(v)))
 $('compare23').onclick=$('bcTask').onchange=()=>{
  select('DRAG');task=$('bcTask').value;$('challenge').hidden=false
  $('taskHint').textContent='カードを右枠へ ・ '+task+'（自己実施）'
  surface.afterRender=decorate;decorate();sync()
 }
 function decorate(){
  if(scene!=='DRAG'||!task)return
  const drop=surface.el.querySelector('.dropzone')
  if(task===tasks[2]){surface.el.querySelector('.movable').style.left='12%';drop.style.left='87%'}
  if(task===tasks[5]){drop.style.width='12%';drop.style.height='18%'}
  surface.el.querySelector('svg').style.visibility=task===tasks[1]?'visible':'hidden'
  sync()
 }
 $('endTask').onclick=()=>{task='';$('challenge').hidden=true;select('DRAG')}
 return {
  enter(){active=true;root.hidden=false;document.body.classList.add('bc');$('bcLens').append(stage);restore();select('DRAG');stop('練習待機中')},
  leave(){if(!active)return;stop('LAB 終了');leavePanel();trace.frames=[];active=false;root.hidden=true;document.body.classList.remove('bc');$('preview').insertBefore(stage,$('preview').querySelector('.stats'))},
  get active(){return active},frame,stop
 }
}
