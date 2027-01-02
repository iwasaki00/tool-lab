import {jp,sideName,proposal,handArt,hint,overlay,viewPoint,inBounds} from './assist.mjs'
import {Filter,defaults,clamp,mapPoint} from './engine.mjs'
const $=id=>document.getElementById(id)
const lessons=[
 ['片手をカメラに映しましょう','カメラ開始を押し、手首から指先まで映します。','OPEN PALM','C'],
 ['5本の指を開きましょう','手のひらをカメラに向け、少し静止します。','OPEN PALM','C'],
 ['手を左右と上下に動かしましょう','人差し指の先の橙色の輪を、縦と横の両方に動かします。','OPEN PALM','C'],
 ['右側のカーソルを動かしましょう','指の形は自由です。白い点を画面幅の約 15% 動かします。','POINTING','C'],
 ['人差し指だけを伸ばしましょう','中指・薬指・小指を曲げ、親指は人差し指から離します。','POINTING','A'],
 ['白い点を水色の円に入れましょう','人差し指だけを伸ばし、指先をゆっくり円へ動かします。','POINTING','A'],
 ['円の上で短くつまみましょう','円に合わせてから親指と人差し指を合わせ、すぐに離します。','PINCH','A'],
 ['水色の円から黄色の円まで運びましょう','水色の円でつまんで保持。つかんだら右へ運び、黄色の円で離します。','PINCH','A'],
 ['2本指で上下にスクロールしましょう','人差し指と中指を伸ばし、ほかの指を曲げて上下に動かします。','TWO FINGERS','A'],
 ['緊急停止を試しましょう','上の赤いボタンを押すか、Ctrl + Alt + F11 を押してください。','FIST','A'],
 ['右手だけを映してください','表示が逆なら「左右判定を交換」。映像の反転とは独立しています。','OPEN PALM','C'],
 ['左手だけを映してください','右手を下ろし、左手の表示を確認します。逆なら判定を交換してください。','OPEN PALM','C'],
 ['一度手を映してから外しましょう','白い点が消えたら、同じ手を戻して再認識を確認してください。','POINTING','C'],
 ['Browser Control Lab で試しましょう','DRAG でカードを右へ。途中で離れたら比較結果の理由を確認し、保持方式を変えて試します。','PINCH','C']
]
const corners=['中央','左上','右上','左下','右下']
const label={free:'操作練習',check:'手の形を確認',range:'操作範囲の測定',live:'Windows 操作'}
export function setup(c,api){
 const stage=document.querySelector('.stage'),ctx=$('field').getContext('2d')
 let kind='',i=0,mode='C',paused=false,ok=false,until=0,points=[],current,extents,start,held=false,offset=0
 let xy=[.5,.5],visible=false,filter=new Filter(),panic=false
 let lossStep=0
 const goal=()=>kind==='check'?$('goal').value:kind==='learn'?lessons[i][2]:mode==='B'?'OPEN PALM':'POINTING'
 const number=()=>kind==='learn'?i:-1
 handArt($('hero'),'OPEN PALM')
 for(const [k,title] of Object.entries(jp))if(!['NONE','AMBIGUOUS'].includes(k))$('goal').add(new Option(title,k))
 function status(s,r){
  $('status').textContent=s;$('reason').textContent=r
 }
 function reset(){
  ok=false;until=0;held=false;extents=null;start=null;current=null;offset=0;visible=false;filter=new Filter()
  $('easy').classList.remove('pass')
  api.clear()
 }
 function draw(){
  const n=number(),x=xy[0]*760,y=xy[1]*450
  ctx.clearRect(0,0,760,450)
  const disc=(x,y,r,fill)=>{ctx.fillStyle=fill;ctx.beginPath();ctx.arc(x,y,r,0,7);ctx.fill()}
  for(let u=20;u<760;u+=40)for(let v=25;v<450;v+=40)disc(u,v,1.6,'#253546')
  function text(s,x,y,color='#9fc1da',size=22){ctx.font='600 '+size+'px "Yu Gothic UI"';ctx.textAlign='center';ctx.fillStyle=color;ctx.fillText(s,x,y)}
  if(kind==='range'){
   const [a,b]=[[380,225],[62,62],[698,62],[62,388],[698,388]][points.length]||[380,225]
   disc(a,b,40,'#23474a');disc(a,b,20,'#6cebd6')
  }else if(n===2||n===3){
   text(n===2?'←　左右と上下に動かします　→':'白い点が指先を追いかけます',380,65)
  }else if(n===8){
   for(let j=-3;j<4;j++){
    const v=225+j*86+offset
    text('↕　スクロール　'+(j+4),380,v,j?'#537a94':'#57e7cb',30)
   }
  }else if(n>=10){
   text(n===12?'手を外して、同じ手を戻す':'ピンチ ／ グー・パー ／ 切替 ／ 両手',380,110,'#65e7cc')
  }else if(kind==='live'||n>8){
   text(kind==='live'?'Windows 操作':'安全の確認',380,170,'#61e3cf',29)
   text('緊急停止　Ctrl + Alt + F11',380,248,'#ffc194',27)
   text('手をカメラから外しても停止します',380,306)
  }else{
   if(n===7){disc(550,225,75,'#634e25');disc(550,225,56,'#ffb853');text('離す',550,233,'#332309')}
   const tx=held?x:230,ty=held?y:225
   disc(tx,ty,75,ok?'#25865b':'#1d5254');disc(tx,ty,57,ok?'#69ffac':'#55e5d0')
   text(held?'保持中':n===6?'クリック':n===7?'つかむ':'ここへ',tx,ty+8,'#102c36')
   if(!visible)text('手を映すと白い点が現れます',380,379)
  }
  if(visible&&kind!=='live'&&(n<9||n===12)){
   disc(x,y,22,'#102136');disc(x,y,18,'#57eccf');disc(x,y,14,'#234970');disc(x,y,9,'white')
  }
  $('position').textContent=visible&&kind!=='live'?'X '+Math.round(x)+'　Y '+Math.round(y):''
  $('field').dataset.cursor=visible?JSON.stringify(xy):''
 }
 function refresh(){
  reset()
  if(kind==='learn')mode=lessons[i][3]
  const g=goal()
  const [title,condition]=kind==='learn'?lessons[i]:kind==='check'?[jp[g],'見本をまねて、緑の枠が出るまで手の形を保ちます。']:kind==='range'?[points.length===5?'測定結果を確認してください':corners[points.length]+'に人差し指を移動','楽に届く位置で静止し、反対の手で「この位置を記録」を押します。']:kind==='live'?['手を映し「操作開始」を押します','次に上部または Windows アプリの「実操作を許可」を押します。']:[mode==='C'?'人差し指の先を動かしましょう':mode==='B'?'手を開いて、手のひらを動かしましょう':'人差し指だけを伸ばして動かしましょう','右の白い点が水色の円に入れば成功です。'+(mode==='C'?' 指の形は自由です。':'')]
  $('stepNo').textContent=kind==='learn'?'ステップ '+(i+1)+' / 14':label[kind]
  $('instruction').textContent=title;$('criterion').textContent=condition
  handArt($('sample'),g);handArt($('example'),g)
  $('goal').hidden=kind!=='check';$('progress').hidden=kind!=='learn'
  const sample=kind==='check'||[0,1,4,10,11].includes(number())
  $('example').hidden=!sample;$('field').hidden=sample
  $('back').disabled=!i;$('forward').textContent=i===13?'LABへ →':'次へ →'
  $('pointer').hidden=!['free','live'].includes(kind)
  $('pointer').options[0].disabled=kind==='live';$('pointer').value=mode
  $('rightTitle').textContent=sample?'見本　'+jp[g]:kind==='range'?'測定する位置':kind==='live'?'安全の確認':'練習エリア'
  $('security').textContent=kind==='live'?'実操作には Windows 側の許可が必要です':'練習専用　・　Windows のマウスは動きません'
  $('footnote').textContent=sample?'見本と現在の手の形を比べてください':kind==='live'?'操作を止めるには手を外してください':'橙の輪＝検出位置　 緑の点＝補正後　 白い点＝カーソル'
  $('playBtn').hidden=kind==='check'
  $('playBtn').textContent=kind==='live'?'操作開始':kind==='range'?(points.length===5?'範囲を適用':'この位置を記録'):[10,11].includes(number())?'左右判定を交換':number()===13?'LAB へ進む':paused?'練習再開':'一時停止'
  $('choose').value=c.hand
  status('カメラ停止中','「カメラ開始」を押して、カメラの使用を許可してください。')
  draw()
 }
 function enter(name){
  api.stop('画面切り替え')
  kind=name;i=0;points=[];paused=false;panic=false;mode=name==='live'?'A':'C'
  document.body.classList.add('simple');$('easy').hidden=false;$('welcome').hidden=true
  $('feed').append(stage);$('mode').value=name==='live'?'live':'practice'
  api.unlock();refresh();state()
 }
 function leave(){
  kind='';api.stop('画面切り替え');$('mode').value='practice'
  $('preview').insertBefore(stage,$('preview').querySelector('.stats'))
  $('easy').hidden=true;$('welcome').hidden=true;document.body.classList.remove('simple')
 }
 function change(j){
  if(j>=10){api.unlock();lossStep=0}
  api.stop('ステップ変更');i=j;paused=false;panic=false;refresh();state()
 }
 function success(){
  if(!ok){ok=true;until=performance.now()+1500;$('easy').classList.add('pass')}
  status(kind==='check'||[1,4].includes(number())?'認識成功':'成功しました',kind==='learn'?'「次へ」で進めます。':kind==='check'?'別の形も試してください。':'円に入りました。ほかの方式も試してください。')
 }
 function state(){
  if(!kind)return
  const s=api.state()
  $('power').textContent=s.camera?'カメラ停止':'カメラ開始'
  $('power').disabled=s.busy||!s.connected
  for(const k of ['device','choose','relock','playBtn','back','forward','pointer'])$(k).disabled=!!s.busy||k==='back'&&!i
  if(panic)return
  if(!s.connected)return status('未接続','Windows アプリから開き直してください。')
  if(s.busy)return status('準備中',s.busy)
  if(!s.camera)return status('カメラ停止中',s.error||'「カメラ開始」を押して、カメラの使用を許可してください。')
  if(!s.ready)return status('認識を準備中','片手を映してお待ちください。')
  if(paused)return status('一時停止中','「練習再開」を押してください。')
 }
 function invalid(why,sides){
  if(!kind)return
  if(number()===12&&lossStep===1&&!sides.length&&api.state().ready)lossStep=2
  if(kind==='live'){$('security').textContent='Windows 入力は停止中です';$('playBtn').textContent='操作開始'}
  current=null;held=false;visible=false;filter=new Filter();draw()
  $('detected').textContent=sides.map(s=>sideName(s.side)+'を検出しました').join('、')||'手を探しています'
  $('poseText').textContent=why
  if(kind==='check'){ok=false;$('easy').classList.remove('pass')}
  if(!paused&&!api.state().busy)status('手を探しています',why)
 }
 function update({hand,g,side,mapping,e,t,live,run}){
  if(!kind||api.state().busy||panic)return
  const n=number(),goalName=goal(),stable=mapping.stable
  const p=api.point(hand,mode),raw=viewPoint(p,c),inside=inBounds(p,c)
  current={raw,t}
  $('detected').textContent=sideName(side)+'を検出しました ・ 操作対象'
  $('poseText').textContent='現在　'+jp[g.name]+'　／　確定　'+jp[stable]
  const fixed=mode==='C'?filter.apply(mapPoint(p,c),t,c.filter):mapping.xy
  const tracked=stable===goalName&&g.name===goalName
  const canMove=mode==='C'||tracked||mapping.drag
  overlay($('overlay'),p,fixed,c,side,paused?'一時停止中':!inside?'操作範囲の外':kind==='check'?'手の形を確認中':kind==='range'?'測定中':kind==='live'&&!live?'実操作は停止中':canMove?'操作できます':'手の形を確認中')
  if(kind==='range'){
   const range=points.length===5&&proposal(points)
   status('実操作は無効です',range?'提案　幅 '+range.width+'%　高さ '+range.height+'%':points.length===5?'位置が重なっています。もう一度記録してください。':'橙の輪を '+corners[points.length]+' に移動してください。')
   return
  }
  if(kind==='live'){
   $('playBtn').textContent=run?'操作停止':'操作開始'
   $('security').textContent=live?'● Windows 操作中　・　緊急停止 Ctrl + Alt + F11':'実操作には Windows 側の許可が必要です'
   const reason=api.state().reason
   if(!run&&reason&&!['準備中','画面切り替え','カメラ停止','停止中'].includes(reason))return status('一時停止中',reason+'　枠内に手を映し、もう一度「操作開始」を押してください。')
   status(live?'Windows操作中':run?'Windows操作の許可待ち':'手を認識しました',run&&!live?'指を構えたまま Windows 側の許可ボタンを押してください。':!inside?'水色の操作範囲に戻してください。':!canMove?hint(g,goalName,c):live?'停止するには手を外してください。':'「操作開始」を押してください。')
   return
  }
  if(kind==='check'){
   if(tracked)success()
   else{ok=false;$('easy').classList.remove('pass');status('ジェスチャーを確認しています',hint(g,goalName,c))}
   return
  }
  if(paused)return
  if(ok&&kind==='learn'&&n<9&&$('advance').checked&&performance.now()>until){change(i+1);return}
  if(n===10||n===11){
   if(side===(n===10?'Right':'Left'))success()
   else status('左右を確認してください','今の表示は'+sideName(side)+'です。実際と逆なら判定を交換してください。')
   return
  }
  if(n===12){
   xy=fixed;visible=true;draw()
   if(lossStep===2)success()
   else{lossStep=1;status('手を認識しました','カメラから手を外してください。')}
   return
  }
  if(n===13)return status('次はブラウザー練習です','LAB で「カメラ開始」を押してください。')
  if(n===9)return status('緊急停止の練習','赤い「緊急停止」を押してください。')
  if(mode==='C'){
   xy=fixed;visible=true
  }else if(e.action==='abs'){xy=[e.x,e.y];visible=true}
  else if(e.action==='rel'&&visible)xy=[clamp(xy[0]+e.x),clamp(xy[1]+e.y)]
  const hit=(x)=>visible&&Math.hypot(xy[0]*760-x,xy[1]*450-225)<=75
  const moving=visible&&inside&&canMove
  if(n===2){
   extents??=[...raw,...raw]
   for(let j=0;j<2;j++){extents[j]=Math.min(extents[j],raw[j]);extents[j+2]=Math.max(extents[j+2],raw[j])}
  }
  start??=xy
  if(n===7&&e.action==='down')held=hit(230)
  if(n===8&&['vertical','horizontal'].includes(e.action))offset+=e.y*55
  const pass=n===0||([1,4].includes(n)&&tracked)||(n===2&&extents[2]-extents[0]>.1&&extents[3]-extents[1]>.1)||
    (n===3&&Math.hypot(...xy.map((v,k)=>v-start[k]))>.15)||
    ((n===5||n===-1)&&moving&&hit(230))||(n===6&&hit(230)&&e.action==='left')||
    (n===7&&held&&hit(550)&&e.action==='up')||(n===8&&e.action==='vertical')
  if(e.action==='up'||e.action==='stop')held=false
  if(n===-1&&!pass){ok=false;$('easy').classList.remove('pass')}
  if(pass||ok)success()
  else if(!inside)status('操作範囲から外れています','橙の輪を水色の点線の内側に戻してください。')
  else if(n===6||n===7)status('練習モードで操作中',held?'そのまま右へ運んでから離します。':hit(230)?(n===6?'短くつまんで離してください。':'つまんだまま '+c.hold+' ms 保持してください。'):'人差し指で白い点を水色の円に合わせてください。')
  else if(!canMove||n===1&&!tracked)status('ジェスチャーを確認しています',hint(g,goalName,c))
  else if(n===8)status('2本指を認識しました','そのまま上下に動かしてください。')
  else status('練習モードで操作中',n===2?'縦と横にもう少し大きく動かしてください。':'カーソル操作できます。白い点を動かしてください。')
  draw()
 }
 function emergency(){
  if(!kind)return
  if(kind==='live')$('security').textContent='Windows 入力は停止中です'
  paused=true;panic=true;held=false;visible=false;draw()
  if(number()===9)success()
  status('緊急停止中',number()===9?'停止に成功しました。「次へ」で進めます。':'再開するには、メニューから選び直してください。')
  $('playBtn').hidden=true
 }
 $('forward').onclick=()=>i===13?api.openBrowser():change(i+1)
 $('back').onclick=()=>change(i-1)
 $('goal').onchange=refresh
 $('pointer').onchange=()=>{api.stop('方式変更');mode=$('pointer').value;paused=false;refresh();state()}
 $('playBtn').onclick=()=>{
  if(panic)return
  if(kind==='live'){api.live();return}
  if(kind==='range'){
   if(points.length===5){
    const result=proposal(points)
    if(result){api.apply(result);enter('free');return}
    points=[]
   }else if(current&&Date.now()-current.t<210)points.push(current.raw)
   else return status('手を確認してください','先にカメラに片手を映してください。')
   refresh();return
  }
  if([10,11].includes(number())){api.apply({swap:!c.swap});api.unlock();refresh();return}
  if(number()===13){api.openBrowser();return}
  paused=!paused;refresh();state()
 }
 $('choose').onchange=()=>{api.apply({hand:$('choose').value});api.unlock();refresh();state()}
 $('relock').onclick=()=>{api.stop('手を選び直しています');api.unlock();refresh();state()}
 $('device').onchange=()=>{const el=$('camera');el.value=$('device').value;el.onchange()}
 $('power').onclick=()=>{api.power();state()}
 return {enter,leave,update,state,invalid,emergency,get sideCheck(){return number()>=10},get kind(){return kind},get mode(){return mode},get cursor(){return visible?xy:null},get blocked(){return panic}}
}
