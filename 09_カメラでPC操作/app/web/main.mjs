import {defaults,bindings,Mapping,limits,describe,mapPoint} from './engine.mjs'
import {lab,profiles} from './lab.mjs'
import {Camera} from './camera.mjs'
import {practice} from './practice.mjs'
import {setup} from './easy.mjs'
import {browserLab} from './browser.mjs'
import {HandLock,sidesOf,controlPoint,inBounds,jp,sideName,hint} from './assist.mjs'
const lock=new HandLock()
let easy,browser,why='',lastFailure='',nativeStop=false,waiting=false
const unlock=()=>{lock.reset();wrist=null;found=false;mapping=new Mapping()}
const $=id=>document.getElementById(id), video=document.querySelector('video')
const c={...defaults},game=practice($('board'),$('task'),$('result'))
const camera=new Camera(video,recognize,reason=>{
 if(compare.testing)compare.fail(reason)
 const fallback=c.delegate==='GPU'&&!compare.testing
 closeCamera(reason)
 lastFailure=reason;easy.state()
 if(fallback){
  c.delegate='CPU';c.profile='CUSTOM';sync();save()
  banner(reason+' ・ CPU に戻しました。カメラを再開してください')
 }
})
let ws,session,seq=0,ack=0,tab,run=false,active=false,mapping=new Mapping(),lastFrame=0,found=false,loss=0
let frames=0,renders=0,drawFPS=0,rt=0,judge=0,server={},detail='',lastAction=''
camera.onReady=()=>{banner((compare.testing?'性能測定中':'認識中')+'　／　Windows 入力なし');log('推論開始 '+c.delegate);easy.state()}
let before,wire=0,wrist=null
const compare=lab(camera,()=>({...server,rtt:rt}),async config=>{
 const reuse=!!camera.stream&&config.resolution===c.resolution&&config.fps===c.fps
 Object.assign(c,config);mapping=new Mapping();found=false
 await openCamera(reuse)
},(best,auto,cancelled)=>{
 Object.assign(c,before)
 if(best){c.auto=best;if(auto||c.profile==='AUTO')Object.assign(c,best)}
 lockLab(false);sync();save();closeCamera('測定終了')
 if(!cancelled&&best&&auto){show('home');openCamera()}
 else if(easy.kind){
  if(!cancelled&&auto&&!best){
   Object.assign(c,profiles.BALANCED);c.profile='BALANCED';sync()
   show('home');openCamera();return
  }
  lastFailure='測定を中断しました。カメラの使用許可を確認してください。';easy.state()
 }
})
function lockLab(on){
 document.querySelectorAll('aside input,aside select,aside button,nav button,#bench,#single,#actions select').forEach(el=>el.disabled=on)
 $('cancel').disabled=!on;$('end').disabled=false
 if(!on)show(tab)
}
function startLab(auto,custom=false){
 if(compare.testing||!session)return
 stop('性能比較');show('lab');before={...c};lockLab(true)
 compare.run(auto,custom?Object.fromEntries(Object.keys(profiles.BALANCED).map(k=>[k,c[k]])):null)
 easy.state()
}
$('single').onclick=()=>startLab(false,true)
$('bench').onclick=()=>startLab(false)
$('seeLab').onclick=()=>show('lab')
$('cancel').onclick=()=>{compare.abort();closeCamera('中断')}
const historyLog=[]
function log(text){
 historyLog.unshift(new Date().toLocaleTimeString()+'  '+text)
 historyLog.length=Math.min(historyLog.length,150)
 if(tab==='debug')$('logs').textContent=historyLog.join('\n')
}
function send(type,data={}){
 if(browser?.active&&type==='frame')return
 if(!session||ws.readyState!==1)return
 if(seq-ack>12){ws.close();return}
 const payload=JSON.stringify({v:1,session,seq:++seq,time:Date.now(),type,...data})
 wire+=new TextEncoder().encode(payload).length;ws.send(payload)
}
function banner(message){
 $('banner').textContent=message
 $('banner').classList.toggle('live',active)
}
function stop(reason='停止中'){
 why=reason
 run=active=false;wrist=null
 send('stop')
 mapping=new Mapping()
 game.release()
 banner(reason+'　／　Windows 入力なし')
  log(reason)
}
function show(page){
 if(run)stop()
 tab=page
 document.querySelectorAll('[data-tab]').forEach(b=>b.classList.toggle('active',b.dataset.tab===page))
 document.querySelectorAll('.page').forEach(p=>p.hidden=p.id!==page)
 document.body.classList.toggle('compact',page==='practice'||page==='debug')
 if(page==='practice')$('mode').value='practice'
 $('mode').disabled=page!=='home'
 $('go').disabled=!['home','practice'].includes(page)
 $('advanced').querySelector('details').open=page==='debug'
 $('source').parentElement.open=['cal','debug'].includes(page)
 document.querySelectorAll('.act,.check').forEach(el=>el.classList.remove('act','check'))

 if(page==='debug')$('logs').textContent=historyLog.join('\n')
}
document.querySelectorAll('[data-tab]').forEach(b=>b.onclick=()=>show(b.dataset.tab))
show('home')
const fields={
 profiles:{profile:['認識モード',Object.keys(profiles)]},
 source:{camera:['カメラ',['']],resolution:['希望解像度',['320x240','640x480','960x540','1280x720','1920x1080']],fps:['希望 FPS',[15,24,30,60]],mirror:['左右反転'],flip:['上下反転']},
 control:{hand:['操作する手',['Auto','Right','Left']],method:['座標方式',['abs','rel']],monitor:['対象モニター',[0]],gain:['移動感度',.2,3,.1]},
 range:{cx:['中心 X',0,100],cy:['中心 Y',0,100],width:['左右の幅',15,100],height:['上下の幅',15,100]},
 tuning:{filter:['平滑化',['なし','平均','EMA','One Euro']],dead:['デッドゾーン',0,.05,.001],accel:['相対加速度',0,5,.1],scroll:['スクロール感度',.2,5,.1],enter:['ピンチ開始',.1,.6,.01],exit:['ピンチ解除',.2,.9,.01],hold:['ドラッグ ms',250,1500,10],confirm:['確定 ms',30,300,5],release:['解除 ms',20,250,5],cool:['再クリック ms',150,800,10],score:['左右の信頼度',.65,.99,.01],hz:['認識上限 FPS',[10,15,20,25,30,45,60]],delegate:['推論',['CPU','GPU']]}}
Object.assign(fields.source,{count:['最大の手数',[1,2]],infer:['推論幅上限 px',[320,480,640,960,1280,1920]],skeleton:['骨格描画']})
function options(el,list){
 el.replaceChildren(...list.map(([k,v])=>new Option(v,k)))
}
const names={Auto:'自動選択',Right:'右手固定',Left:'左手固定',abs:'絶対',rel:'相対','':'既定のカメラ'}
for(const [group,items] of Object.entries(fields)){
 for(const [k,[title,a,b,step=1]] of Object.entries(items)){
  const label=document.createElement('label'),el=document.createElement(Array.isArray(a)?'select':'input')
  label.textContent=title;el.id=k
  if(Array.isArray(a))options(el,a.map(v=>[v,names[v]??v]))
  else if(a===undefined)el.type='checkbox'
  else Object.assign(el,{type:'number',min:a,max:b,step})
  label.append(el);$(group).append(label)
  el.onchange=async()=>{
   if(compare.testing)return
   const previous={...c}
   stop('設定変更')
   unlock()
   const v=el.type==='checkbox'?el.checked:typeof defaults[k]==='number'?Number(el.value):el.value
   if(el.value!==''&&el.validity.valid||k==='camera')c[k]=v
   c.exit=Math.max(c.exit,+(c.enter+.05).toFixed(2))
   if(k==='camera')c.auto=null
   if(k==='profile')Object.assign(c,c.profile==='AUTO'?c.auto||profiles.AUTO:profiles[c.profile])
   else if(k in profiles.BALANCED)c.profile='CUSTOM'
   sync();save()
   if(k==='profile'&&c.profile==='AUTO'&&!c.auto&&camera.stream)return startLab(true)
   const restart=['camera','resolution','fps'].some(n=>previous[n]!==c[n])
   if(camera.stream&&(restart||previous.count!==c.count||previous.delegate!==c.delegate))await openCamera(!restart)
  }
 }
}
const labels={off:'割り当てなし',move:'移動',primary:'左クリック・長押しドラッグ',left:'左クリック',right:'右クリック',drag:'長押しドラッグ',scroll:'縦横スクロール',pause:'一時停止'}
function renderBindings(){
 $('actions').replaceChildren()
 const used=new Set(),warnings=new Set()
 for(const [name,a] of Object.entries(c.assign)){
  const label=document.createElement('label'),el=document.createElement('select')
  label.textContent=name;options(el,Object.entries(labels));el.value=a
  el.onchange=()=>{
   stop('割り当て変更');c.assign={...c.assign,[name]:el.value};renderBindings();save()
  }
  label.append(el);$('actions').append(label)
  for(const op of a==='primary'?['left','drag']:[a]){
   if(op!=='off'&&used.has(op))warnings.add(labels[op])
   used.add(op)
  }
 }
 $('conflict').textContent=(warnings.size?'重複あり ・ '+[...warnings].join('、'):'重複なし')+(!used.has('pause')?'　注意 ・ 一時停止の割り当てなし':'')
}
$('restore').onclick=()=>{stop();c.assign={...bindings};sync();save()}
function sync(){
 renderBindings()
 $('summary').textContent=c.delegate+' ・ '+c.count+' 手 ・ '+c.resolution+' → 幅 '+c.infer+' 以下 ・ '+c.hz+' fps ・ '+c.filter+(c.skeleton?' ・ 骨格あり':' ・ 骨格なし')+(c.profile==='HIGH ACCURACY'?'（精度向上は未確認）':c.profile==='AUTO'&&!c.auto?'（開始時に比較）':'')
 for(const [k,v] of Object.entries(c)){
  const el=$(k)
  if(!el)continue
  if(el.type==='checkbox')el.checked=v
  else el.value=v
 }
 video.style.transform='scale('+(c.mirror?-1:1)+','+(c.flip?-1:1)+')'
}
function save(){send('settings',{settings:JSON.stringify(c)})}
async function devices(){
 const list=(await navigator.mediaDevices.enumerateDevices()).filter(d=>d.kind==='videoinput'&&d.deviceId)
 options($('camera'),[['',names['']],...list.map((d,i)=>[d.deviceId,d.label||'カメラ '+(i+1)])])
 if(!list.some(d=>d.deviceId===c.camera))c.camera=''
 $('camera').value=c.camera
 options($('device'),Array.from($('camera').options,o=>[o.value,o.textContent]))
 $('device').value=c.camera
}
const traceNames=['カメラ','ランドマーク','左右判定','操作対象','形の候補','形の確定','操作開始','操作範囲','変換後 X / Y','仮想カーソル','Windows イベント','Windows 許可','Windows 実行']
let trace=[],issued='未送信'
function pipeline(info=[]){
 const practiceOnly=easy?.kind?easy.kind!=='live':$('mode').value==='practice'
 trace=[camera.stream?'映像あり':'停止中',...info]
 trace[6]=easy?.kind&&practiceOnly?$('status').textContent:run?'開始済み':why+' ・ 操作開始が必要です'
 trace[9]=easy?.kind?(easy.cursor?easy.cursor.map(v=>Math.round(v*100)+'%').join(' / '):'未更新'):game.position()
 trace[10]=practiceOnly?'練習のため送信しません':issued
 trace[11]=server.active?'許可済み':'無効'
 trace[12]=server.executions?'成功 '+server.executions+' 件 ・ 直近 '+server.executed:'実行なし'
 if($('traces').open)traceNames.forEach((k,i)=>$('pipeline').children[i].lastChild.textContent=trace[i]||'—')
}
for(const label of traceNames){
 const row=document.createElement('li'),b=document.createElement('b')
 b.textContent=label;row.append(b,document.createElement('span'));$('pipeline').append(row)
}
$('traceButton').onclick=$('detailsTrace').onclick=()=>{$('traces').showModal();pipeline(trace.slice(1))}
$('dismiss').onclick=()=>$('traces').close()
browser=browserLab(c,{save,unlock,close:closeCamera,open:n=>openCamera(false,n),running:()=>!!camera.stream&&!!session})
function openBrowser(){
 if(!session||compare.testing)return
 closeCamera('LAB 切り替え');easy.leave();send('labEnter');browser.enter()
}
$('openBrowser').onclick=openBrowser
for(const b of document.querySelectorAll('[data-lab]'))b.onclick=()=>{openBrowser();if(browser.active)$(b.dataset.lab).click()}
easy=setup(c,{
 openBrowser,
 stop,unlock,point:controlPoint,clear(){mapping=new Mapping()},
 apply(p){stop('設定変更');Object.assign(c,p);sync();save()},
 live(){if(run)stop('操作停止');else $('go').click()},
 state(){return {reason:why,camera:!!camera.stream,ready:camera.ready,connected:!!session,error:lastFailure,busy:compare.testing?'安全な練習状態で CPU と GPU を比較中です。'+$('report').textContent:waiting?'カメラの使用を許可してください。':''}},
 power(){
  if(camera.stream){$('end').click();return}
  lastFailure=''
  if(easy.kind==='learn'){
   c.profile='AUTO'
   if(!c.auto){startLab(true);return}
   Object.assign(c,c.auto);sync();save()
  }
  $('start').click()
 }
})
function menu(){
 if(browser.active){closeCamera('LAB 終了');browser.leave();send('labExit')}
 if(compare.testing)compare.abort()
 if(camera.stream||waiting)closeCamera()
 easy.leave();show('home');$('welcome').hidden=false;document.body.classList.add('simple')
}
$('menu').onclick=menu
$('expert').onclick=()=>{easy.leave();show('home')}
$('diagnose').onclick=()=>{easy.leave();show('debug')}
for(const b of document.querySelectorAll('[data-easy]'))b.onclick=()=>{
 if(compare.testing)return
 show('home');easy.enter(b.dataset.easy)
}
menu()
sync()
navigator.mediaDevices.ondevicechange=devices
devices().catch(e=>log(e.message))
$('reset').onclick=()=>{closeCamera();Object.assign(c,defaults);sync();save()}
$('retry').onclick=game.reset
$('mode').onchange=()=>stop('モード変更')
$('panic').onclick=()=>{if(compare.testing)$('cancel').click();if(browser.active)closeCamera('緊急停止');stop('緊急停止');easy.emergency()}
$('pause').onclick=()=>stop('一時停止')
$('stop').onclick=()=>stop()
$('zoom').onclick=()=>{$('preview').classList.toggle('large')}
$('go').onclick=()=>{
 if(!camera.ready||!session||easy.blocked&&easy.kind)return banner('カメラと認識エンジンの起動を確認してください')
 if(!found||Date.now()-lastFrame>220)return banner('操作する手を映し、左右と信頼度を確認してください')
 why=''
 if(run||compare.testing||!['home','practice'].includes(tab))return
 if($('mode').value==='practice'){show('practice');banner('操作練習中　／　Windows 入力なし')}
 else banner('許可待ち　／　人差し指を伸ばし、Windows アプリで許可してください')
 run=true;mapping=new Mapping();lastFrame=Date.now()
}
function closeCamera(reason='カメラ停止'){
 browser?.stop(reason)
 waiting=false;unlock()
 stop(reason);camera.close();found=false
 $('cameraState').textContent=reason;$('empty').hidden=false
 $('overlay').width=1
 for(const k of ['cam','rec','ms','hands'])$(k).textContent='—'
 $('candidate').textContent=$('stable').textContent='未確定'
 $('handInfo').textContent='手を画面に映してください'
 if(easy?.kind){easy.invalid('カメラ停止中',[]);easy.state()}
 pipeline()
}
async function openCamera(reuse=false,count=c.count){
 if(!reuse)closeCamera('準備中')
 else stop('推論変更')
 $('start').disabled=true
 waiting=true;easy.state()
 await camera.open(browser.active?{...c,count}:c,reuse)
 waiting=false;easy.state()
 $('start').disabled=compare.testing
 if(!camera.stream)return
 $('empty').hidden=true
 const s=camera.stream.getVideoTracks()[0].getSettings()
 $('cameraState').textContent=s.width+'×'+s.height+'  /  '+Math.round(s.frameRate||0)+' FPS'
 await devices()
}
$('start').onclick=()=>c.profile==='AUTO'&&!c.auto?startLab(true):openCamera()
$('end').onclick=()=>{compare.abort();closeCamera()}
document.onvisibilitychange=()=>{if(document.hidden){if(compare.testing)$('cancel').click();if(browser.active)closeCamera('画面非表示');stop('画面非表示')}}
window.onpagehide=()=>{closeCamera();ws?.close()}
function connect(){
 const token=location.hash.slice(1)
 if(!token)return banner('Windows アプリから認識画面を開いてください')
 history.replaceState(null,'','/')
 ws=new WebSocket('ws://'+location.host+'/ws',token)
 ws.onclose=()=>{session=null;compare.abort();closeCamera('通信切断 ・ アプリから開き直してください');$('link').textContent='未接続'}
 ws.onmessage=({data})=>{
  const m=JSON.parse(data)
  if(m.v!==1)return ws.close()
  if(!session){
   session=m.session;$('link').textContent='● ローカル接続'
   options($('monitor'),m.monitors.map((name,i)=>[i,(i+1)+' ・ '+name.split(' ').pop()]))
   try{
    const saved=JSON.parse(m.settings||'{}')
    c.swap=saved.swap===true
    c.people=Array.isArray(saved.people)?saved.people.slice(0,12):[];c.prior=saved.prior;c.browser=saved.browser||{}
    c.assign={...bindings}
    for(const k of Object.keys(bindings))if(Object.hasOwn(labels,saved.assign?.[k]))c.assign[k]=saved.assign[k]
    for(const k of Object.keys(c)){
     const v=saved[k],el=$(k)
     if(!el)continue
     if(typeof v!==typeof defaults[k])continue
     if(k==='camera'||typeof v==='boolean'){c[k]=v;continue}
     el.value=v
     if(el.value!==''&&el.validity.valid)c[k]=v
    }
    if(c.enter>=c.exit)c.exit=c.enter+.05
    if(!saved.profile&&Object.keys(saved).length)c.profile='CUSTOM'
    if(!saved.easyVersion)c.hand='Auto'
    c.easyVersion=1
    if(saved.auto&&Object.keys(profiles.BALANCED).every(k=>{const e=$(k);return typeof saved.auto[k]===typeof defaults[k]&&(e.type==='checkbox'||Array.from(e.options).some(o=>o.value===String(saved.auto[k]))) }))c.auto=Object.fromEntries(Object.keys(profiles.BALANCED).map(k=>[k,saved.auto[k]]))
   }catch{log('設定読み込み失敗')}
   sync();$('openBrowser').disabled=false;$('choose').value=c.hand;devices();send('beat');easy.state();return
  }
  if(m.session!==session||m.seq!==ack+1)return ws.close()
  ack=m.seq;rt=Date.now()-m.echo;server=m
  if(m.state==='緊急停止'&&!nativeStop){nativeStop=true;if(browser.active)closeCamera('緊急停止');stop('緊急停止');easy.emergency();return}
  if(m.state!=='緊急停止')nativeStop=false
  if(m.last!==lastAction){log(m.last);lastAction=m.last}
  if(!run||$('mode').value!=='live')return
  if(active&&!m.active){stop(m.state);return}
  if(!active&&m.active){
   const safePose=easy.kind==='live'?mapping.candidate===(easy.mode==='B'?'OPEN PALM':'POINTING'):['move','off'].includes(c.assign[mapping.candidate]||'off')
   if(!found||Date.now()-lastFrame>220||!safePose){
    stop(easy.kind==='live'&&easy.mode==='B'?'許可時は手を開いてください':'許可時は人差し指を伸ばしてください');return
   }
   mapping=new Mapping();active=true;banner('● Windows 操作中　／　緊急停止 Ctrl + Alt + F11')
  }
 }
}
connect()
setInterval(()=>{
 if(run&&Date.now()-lastFrame>280)stop('認識タイムアウト')
 send('beat')
 if(compare.testing)easy.state()
 if($('traces').open)pipeline(trace.slice(1))
},180)
function draw(data){
 const canvas=$('overlay'),ctx=canvas.getContext('2d')
 const w=video.videoWidth,h=video.videoHeight
 if(canvas.width!==w||canvas.height!==h){canvas.width=w;canvas.height=h}
 else ctx.clearRect(0,0,w,h)
 const [[x,a],[y,b]]=limits(c)
 ctx.lineWidth=2;ctx.strokeStyle='#57e7db';ctx.setLineDash([8,6]);ctx.strokeRect(x*w,y*h,a*w,b*h);ctx.setLineDash([])
 if(!c.skeleton&&!easy.kind&&!browser.active)return
 data.landmarks.forEach((hand,i)=>{
  const pts=hand.map(p=>[(c.mirror?1-p.x:p.x)*w,(c.flip?1-p.y:p.y)*h])
  const xs=pts.map(p=>p[0]),ys=pts.map(p=>p[1])
  ctx.strokeStyle=i?'#ffb161':'#64f7d3'
  ctx.strokeRect(Math.min(...xs),Math.min(...ys),Math.max(...xs)-Math.min(...xs),Math.max(...ys)-Math.min(...ys))
  for(const chain of [[0,5,9,13,17,0],[0,1,2,3,4],[5,6,7,8],[9,10,11,12],[13,14,15,16],[17,18,19,20]]){
   ctx.beginPath();chain.forEach(j=>ctx.lineTo(...pts[j]));ctx.stroke()
  }
  ctx.fillStyle='white'
  for(const p of pts){ctx.beginPath();ctx.arc(...p,4,0,7);ctx.fill()}
 })
 renders++
}
const fmt=arr=>arr?.map(x=>x.toFixed(3)).join('  ')||'—'
function recognize(data){
 const now=Date.now()
 frames++;draw(data)
 $('ms').textContent=data.ms.toFixed(1)+' ms'
 $('hands').textContent=data.landmarks.length+' / '+c.count
 const start=performance.now()
 // Unmirrored pixels are passed to MediaPipe, which assumes selfie input.
 const sides=sidesOf(data,c.swap),selection=lock.select(sides,easy.sideCheck?{...c,hand:'Auto'}:c,data.frame)
 if(browser.active){browser.frame(data,sides,selection);return}
 const {id,side}=selection,hand=data.landmarks[id]
 const g=describe(hand,video.videoWidth/video.videoHeight,{...c,hand:side},mapping.candidate)
 const summary=sides.map(s=>sideName(s.side)+' '+(s.score*100).toFixed(0)+'%').join('  ')||'手が見つかりません'
 const info=[data.landmarks.length+' 手',summary,selection.why||sideName(side)]
 $('handInfo').textContent=summary
 const valid=g&&now-data.frame<210&&!document.hidden&&[0,4,8].every(i=>hand[i].x>=0&&hand[i].x<=1&&hand[i].y>=0&&hand[i].y<=1)
 if(!valid){
  if(compare.testing)compare.frame(data,null,c.skeleton)
  if(found){loss++;log('対象消失')}
  wrist=null
  found=false
  const reason=selection.why||(now-data.frame>=210?'認識が遅れています。解像度を下げてください。':document.hidden?'画面を表示してください。':'手首と指先が映る位置へ移動してください。')
  if(run)stop(reason+' 再度「操作開始」を押してください。')
  else mapping=new Mapping()
  easy.invalid(reason,sides);pipeline(info)
  $('handInfo').textContent=reason
   $('candidate').textContent=$('stable').textContent='未確定';detail=''
  return
 }
 if((run||easy.kind)&&wrist&&Math.hypot(wrist.x-hand[0].x,wrist.y-hand[0].y)>.21){
  stop('操作対象の急変');easy.invalid('手が急に移動しました。ゆっくり動かしてください。',sides);return
 }
 wrist=hand[0]
 if(!found)log('対象認識 '+c.hand)
 found=true;lastFrame=now
 const old=mapping.stable
 const mode=easy.kind?easy.mode:'A',p=controlPoint(hand,mode)
 const cfg=easy.kind&&easy.kind!=='live'?{...c,method:'abs',gain:1,assign:defaults.assign}:c
 const effective=mode==='B'?{...cfg,assign:{...cfg.assign,POINTING:'off','OPEN PALM':'move'}}:cfg
 const e=mapping.step(g.name,mapPoint(p,c),data.frame,effective)
 if(easy.kind&&!compare.testing)easy.update({hand,g,side,mapping,e,t:data.frame,live:active,run})
 info.push(jp[g.name],jp[mapping.stable],null,inBounds(p,c)?'範囲内':'範囲外',fmt(mapPoint(p,c)))
 pipeline(info)
 if(compare.testing)compare.frame(data,mapping.xy,c.skeleton)
 judge=performance.now()-start
 if(old!==mapping.stable)log('確定 '+mapping.stable)
 $('candidate').textContent=jp[g.name];$('stable').textContent=jp[mapping.stable]
 $('handInfo').textContent+=' ・ '+g.orientation+' ・ '+Math.round(g.size*video.videoHeight)+' px'
 if(tab==='debug')detail='対象 '+c.hand+'　保持 '+(mapping.changed?data.frame-mapping.changed:0)+' ms\n開閉 '+g.open.map(x=>x?'開':'閉').join(' ')+'\n角度 '+fmt(g.angles)+'\n距離 (高さ比) '+fmt(g.distances)+'\n正規化 '+fmt(g.ratios)+'\n補正前 '+fmt(mapping.raw)+' → '+fmt(mapping.xy)+'\n'+data.landmarks.map((h,j)=>sides[j].side+'   x / y / z\n'+h.map((p,i)=>String(i).padStart(2)+'  '+fmt([p.x,p.y,p.z])).join('\n')).join('\n')
 if(easy.kind&&easy.kind!=='live'){
  if(e.action==='stop'&&g.name!=='FIST')mapping=new Mapping()
  return
 }
 if(e.action==='stop'||effective.assign[mapping.stable]==='pause'&&run){
  if(run)stop(g.name==='AMBIGUOUS'?'つまむ指を区別できません':effective.assign[mapping.stable]==='pause'?'一時停止中':'急な移動または押下の競合で停止')
  else if(g.name!=='FIST')mapping=new Mapping()
  return
 }
 if(!run)return
 if($('mode').value==='live'&&!inBounds(p,c)){stop('操作範囲の外です。枠内に戻して操作開始を押してください。');return}
 if(e.action!=='idle'&&e.action!=='abs'&&e.action!=='rel')log('入力 '+e.action)
 if($('mode').value==='practice')game.input(e)
 else {
  issued=active?e.action:'許可待ち ・ 入力なし'
  send('frame',{...(active?e:{action:'idle'}),monitor:c.monitor,score:sides[id].score,frame:data.frame})
 }
}
let stamp=performance.now(),seconds=0
setInterval(()=>{
 const now=performance.now(),dt=(now-stamp)/1000;stamp=now
 if(camera.stream){
  $('cam').textContent=(camera.frames/dt).toFixed(1);$('rec').textContent=(frames/dt).toFixed(1)
  drawFPS=(renders/dt).toFixed(1)
  camera.frames=renders=frames=0
  if(++seconds%10===0)log('認識 '+$('rec').textContent+' fps / '+$('ms').textContent)
 }
 if(tab==='debug'){
  $('metrics').textContent='描画 '+drawFPS+' fps　破棄 '+(camera.dropped||0)+'　応答待ち '+(seq-ack)+'\n判定 '+judge.toFixed(3)+' ms　RTT '+rt+' ms　C# 処理 '+server.ms?.toFixed(3)+' ms\nホスト CPU '+server.cpu?.toFixed(1)+'%　RAM '+server.mb+' MB　GPU 使用率未取得\n消失 '+loss+' 回　'+c.delegate+' / '+c.filter+'　'+server.state
  $('metrics').textContent+='\nWindows 入力（直近） '+(server.inputMs?server.inputMs.toFixed(3)+' ms':'未計測')
  $('metrics').textContent+='　送信 '+Math.round(wire/dt)+' B/s　画像準備 '+(camera.transfer||0).toFixed(2)+' ms'
  $('points').textContent=mapping.phase+'　開始 < '+c.enter+'　解除 ≥ '+c.exit+'　確定 '+c.confirm+' ms　保持 '+c.hold+' ms　解除 '+c.release+' ms\n'+(detail||'対象の手を映してください')
 }
 wire=0
},1000)
