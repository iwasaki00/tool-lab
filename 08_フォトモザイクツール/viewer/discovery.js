import {Graph,modes,levels,jst,mark} from './hunt.js'
const esc=x=>String(x??'').replace(/[&<>"']/g,c=>'&#'+c.charCodeAt(0)+';')
const btn=(a,s,go=false)=>`<button data-act="${esc(a)}" class="${go?'go9':''}">${s}</button>`
const opts=(list,current)=>list.map(v=>`<option ${v===current?'selected':''}>${esc(v)}</option>`).join('')
const sec=ms=>(ms/1000).toFixed(1)+'秒'
const now=()=>performance.now(),$=s=>document.querySelector(s)
const empty=()=>({photos:{},visits:{},links:{},history:[],recent:[],wins:{},badges:{},days:{},steps:0,peak:0,ms:0,options:{sound:0,low:matchMedia('(prefers-reduced-motion: reduce)').matches,hide:true}})
function download(data,name){
 const a=document.createElement('a');a.href=URL.createObjectURL(new Blob([JSON.stringify(data)],{type:'application/json'}))
 a.download=name+'.json';a.click();setTimeout(()=>URL.revokeObjectURL(a.href),3000)
}
export function discovery(v){
 const {manifest:m,works}=v,key=m.start
 let restoring=false,db,cfg,g,s=empty(),q,active=false,paused=false,ready=false,prev=key,origin='gallery',timer=now(),warn='',guide,flashTimer,audio
 let stats={},lastSave=0,select,filter='',kind='発見順',color='全色',page=0,totals=[],rev=0
 document.body.insertAdjacentHTML('beforeend','<button hidden id="portal9">◇ 探索・図鑑</button><div hidden id="tray9"></div><div hidden id="panel9"></div><div hidden id="flash9"></div><div hidden id="guide9"></div>')
 const portal=$('#portal9'),panel=$('#panel9'),tray=$('#tray9'),flash=$('#flash9'),ring=$('#guide9')
 const name=id=>esc(works.get(id)?.name||id)
 const target=()=>q?.targets.find((t,i)=>!q.found.includes(i))
 const title=()=>active?modes[q.mode]:'DISCOVERY'
 const source=()=>active?'game':v.autoOn()?'auto':'gallery'
 const blank=()=>{panel.hidden=true;panel.innerHTML='';rev++}
 function show(label,html){
  panel.hidden=false;panel.innerHTML=btn('close','× 閉じる').replace('<button','<button style="float:right"')+`<small>PHOTO MOSAIC LAB　/　1.0.0</small><h2>${label}</h2>`+html+(warn?'<p>'+esc(warn)+'</p>':'')
  panel.scrollTop=0;rev++;pictures(panel)
 }
 function alert9(msg,t){
  clearTimeout(flashTimer);flash.hidden=false;flash.className=s.options.low?'':'pulse9'
  flash.innerHTML=(t?pic(t):'')+msg;pictures(flash)
  flashTimer=setTimeout(()=>flash.hidden=true,1950)
 }
 function failure(){warn='端末に保存できません。空き容量を確認し、探索記録をJSON保存してください。';alert9(warn)}
 function io(op,val){
  return new Promise((resolve,reject)=>{
   const tx=db.transaction('worlds',op==='put'||op==='replace'?'readwrite':'readonly'),store=tx.objectStore('worlds')
   if(op==='replace'){
    tx.oncomplete=()=>resolve()
    tx.onabort=tx.onerror=()=>reject(tx.error)
    try{store.put(snapshot(),'backup:'+key);store.put(val,key)}catch(e){tx.abort();reject(e)}
    return
   }
   if(op==='all'){
    const rows=[],cursor=store.openCursor()
    cursor.onsuccess=()=>{const c=cursor.result;if(!c)return;if(!String(c.key).startsWith('backup:'))rows.push(c.value);c.continue()}
    tx.oncomplete=()=>resolve(rows);tx.onabort=tx.onerror=()=>reject(tx.error);return
   }
   const r=op==='put'?store.put(val,key):store.get(op==='backup'?'backup:'+key:key)
   tx.oncomplete=()=>resolve(r.result);tx.onabort=tx.onerror=()=>reject(tx.error)
  })
 }
 function snapshot(){
  if(active){s.game=q;s.camera=v.state();s.track=v.log().keys.slice()}
  s.id=key;s.updated=Date.now();return s
 }
 async function save(){
  if(!ready||restoring)return
  const t=lastSave=now()
  snapshot()
  try{if(db){await io('put',s);stats.saveMs=+(now()-t).toFixed(2)}}catch{failure()}
 }
 async function init(){
  cfg=await fetch('game.json').then(r=>r.json()).catch(()=>({enabled:true,hints:true}))
  if(cfg.enabled===false)return
  const t=now()
  try{
   db=await new Promise((ok,bad)=>{
    const r=indexedDB.open('PhotoMosaicDiscovery9',1)
    r.onupgradeneeded=()=>r.result.createObjectStore('worlds')
    r.onsuccess=()=>ok(r.result);r.onerror=()=>bad(r.error)
   })
   s=await io('get')||s;stats.loadMs=+(now()-t).toFixed(2)
  }catch{db?.close();db=null;failure()}
  ready=true;portal.hidden=false;visit(v.state().id,false)
 }
 async function prepare(){
  if(g)return
  show('探索の準備','<div id="progress9">作品と配置を確認中…</div>')
  const graph=new Graph(m,cfg),t=now()
  let pos=0,count=0
  async function worker(){
   while(pos<m.works.length){
    const w=m.works[pos++]
    try{
     const r=await fetch(w.map)
     if(!r.ok)throw Error()
     const map=await r.json()
     let im=await fetch(w.image,{method:'HEAD'})
     if([400,403,405,501].includes(im.status)){im=await fetch(w.image);await im.body?.cancel()}
     if(!im.ok||im.headers.get('Content-Length')==='0')throw Error()
     graph.add(w,map)
    }catch{graph.errors.push(w.id)}
    count++;if($('#progress9'))$('#progress9').textContent=count+' / '+m.works.length+' 作品'
   }
  }
  await Promise.all(Array.from({length:4},worker))
  g=graph.finish();stats.indexMs=Math.round(now()-t);stats.missing=g.errors.length
  if(s.game&&s.game.rev!==g.rev)warn='世界の変更を検出。以前の問題は元の版で再開できます。新規開始前に記録を保存してください。'
  window.discoveryLab={graph:g,stats,state:()=>s,save}
 }
 const pic=t=>t.p?`<canvas width="240" height="240" data-work="${esc(t.id)}" data-cell="${t.i}"></canvas>`:`<img loading="lazy" src="${esc(works.get(t.id)?.preview||works.get(t.id)?.image)}" alt="">`
 async function pictures(root){
  for(const c of root.querySelectorAll('canvas')){
   if(!c.isConnected)break
   const n=g.nodes.get(c.dataset.work),i=+c.dataset.cell
   if(!n)continue
   try{
    const im=new Image;im.src=n.image;await im.decode()
    const w=im.width/n.cols,h=im.height/n.rows
    c.getContext('2d').drawImage(im,i%n.cols*w,Math.floor(i/n.cols)*h,w,h,0,0,240,240)
   }catch{c.replaceWith('画像なし')}
  }
 }
 function visit(id,forward){
  if(!ready||restoring||!works.has(id))return
  const o=source(),a=s.visits[id]??={n:0}
  a.n++;a[o]=(a[o]||0)+1;a.last=Date.now()
  if(forward){s.links[prev+'>'+id]=true;s.steps++;if(active)q.steps++}
  prev=id;s.peak=Math.max(s.peak,v.depth());s.history=[...s.history.slice(-249),{id,o,t:a.last}]
  if(active&&!paused&&!q.done&&mark(q,id,null)){guide=null;ring.hidden=true;q.message='';if(q.done)finish(true);else{alert9('作品を発見　'+name(id));hud()}}
  if(active){if(q.stage>=2)guidePath(false);hud()}
  save()
 }
 function awards(){
  const w=s.wins,values={...w,depth:s.peak,photo:Object.keys(s.photos).length,world:Object.keys(s.visits).length,fav:Object.values(s.photos).filter(x=>x.fav).length,daily:Object.keys(s.days).length}
  const fresh=[]
  for(const [label,[k,n]] of Object.entries(cfg.badges||{}))if(!s.badges[label]&&values[k]>=n){s.badges[label]=Date.now();fresh.push(esc(label))}
  return fresh
 }
 function collect(){
  const t=select;if(!t||paused||active&&q.done)return
  select=null;blank()
  const o=origin,date=Date.now(),fresh=!s.photos[t.p],a=s.photos[t.p]??={first:date,count:0,fav:false}
  a.count++;a[o]=(a[o]||0)+1;Object.assign(a,{last:date,id:t.id,i:t.i,depth:v.depth()})
  if(active&&fresh)q.fresh++
  const hit=active&&mark(q,t.id,t.i,t.p)
  stats.last={id:t.id,i:t.i,hit,fresh}
  const badges=awards()
  alert9((hit?'正解！ ':active&&target()?.p?'別の写真です　':'')+(fresh?'図鑑に登録':'再発見')+(badges.length?'<br>'+badges.join('・'):''),t)
  if(s.options.sound&&audio){
   const b=audio.createOscillator(),gain=audio.createGain()
   b.frequency.value=720;b.frequency.exponentialRampToValueAtTime(1100,audio.currentTime+.11)
   gain.gain.value=.0009*s.options.sound;gain.gain.exponentialRampToValueAtTime(.0001,audio.currentTime+.21)
   b.connect(gain).connect(audio.destination);b.start();b.stop(audio.currentTime+.22)
  }
  if(hit){guide=null;ring.hidden=true;q.message=''}
  if(active&&q.done)finish(true);else{save();hud()}
 }
 function pick(x,y){
  if(!active||restoring||paused||!panel.hidden||q.done)return
  const a=v.point(x,y),n=g.nodes.get(v.state().id)
  if(!n||a.x<0||a.y<0||a.x>=1||a.y>=1)return
  inspect(n,Math.floor(a.y*n.rows)*n.cols+Math.floor(a.x*n.cols))
 }
 function inspect(n,i){
  const p=n?.tiles[i]?.[0];if(!p)return
  origin=source();v.stop();select={p,id:n.id,i}
  show('この写真を選びますか？',pic(select)+`<p>${name(n.id)}　${1+Math.floor(i/n.cols)}行 ${1+i%n.cols}列</p>`+btn('collect','確認して図鑑に登録',true)+btn('close','戻る'))
 }
 function menu(){
  awards()
  show('探索の入口',`<div class="grid9">`+[
   ['gallery','GALLERY','自由に鑑賞'],['auto','AUTO JOURNEY','自動で巡る'],['game','DISCOVERY GAME','宝探しを始める'],['book','COLLECTION','写真図鑑・お気に入り'],['map','EXPLORATION MAP','探索マップ'],['dash','ACHIEVEMENTS','実績・統計']
  ].map(([a,b,c])=>btn(a,b+'<br>'+c,a==='game')).join('')+'</div>'+
  (s.game&&s.game.rev===g.rev&&!active?btn('resume','続きから　'+modes[s.game.mode],true):'')+
  (active?btn('pause',paused?'再開':'一時停止')+btn('exit','ゲームを保存して鑑賞へ'):btn('center','画面中央の写真を確認'))+
  `<h3>探索記録</h3>`+btn('backup','JSON保存')+btn('restore','復元')+btn('prior','復元前の記録を保存')+btn('debug','DEBUG LAB')+btn('settings','設定')+
  '<small>端末内だけに保存します。ブラウザのデータ消去や接続先の変更に備えてバックアップしてください。</small>')
 }
 function setup(){
  show('DISCOVERY GAME',`<div class="grid9">`+modes.map((a,i)=>btn('mode:'+i,a+'<small>'+['写真を1枚探す','指定作品に到達','3枚すべてを発見','3作品を順番に','ヒントで写真を探す','今日の一枚・日本時間','縦横斜めの一列','5秒間覚えて探す','時間内に発見','全作品を巡る','秘密の作品を探す','時間・評価なし'][i]+'</small>',i===0)).join('')+`</div>
  <h3>出題条件</h3><label>難易度 <select id="level9">${opts(levels,s.options.level||cfg.level)}</select></label>
  <label><input type="checkbox" id="exact9" ${s.options.exact?'checked':''}>特定の配置</label>
  <p>CUSTOM　<input type="number" id="min9" value="${Number(s.options.min)||1}" min="1"> ～ <input type="number" id="max9" value="${Number(s.options.max)||10}" min="1"> 階層</p>
  TIME ATTACK　<input id="seconds9" type="number" value="${Number(s.options.seconds)||60}" min="5" max="3600"> 秒
  <small>写真の確認も1階層に数えます。日替わりは ${jst()}。全作品・自由探索は難易度指定なし。</small>`+
  (cfg.questions||[]).map((t,i)=>btn('custom:'+i,(t.auto?'自動':'手動')+' 問題 '+(i+1))).join('')+btn('menu','入口へ'))
 }
 function begin(mode,manual){
  if((active||s.game)&&!confirm('進行中の問題を新しい問題に置き換えますか？'))return
  if(cfg.hints===false&&(mode===4||mode===10))return alert9('秘密の探索にはヒントを有効にしてください')
  const level=$('#level9')?.value||s.options.level||cfg.level||'EASY'
  const opt={exact:$('#exact9')?.checked??s.options.exact,min:+$('#min9')?.value||s.options.min||1,max:+$('#max9')?.value||s.options.max||10,seconds:mode===8?Math.min(3600,Math.max(5,+$('#seconds9')?.value||s.options.seconds||60)):0,noHint:!cfg.hints}
  const t=now()
  let next
  try{
   if(manual){
    const n=g.nodes.get(manual.id),p=n?.tiles[manual.i]?.[0]
    if(!p)throw Error()
    next=g.question(0,'CUSTOM',0,[{id:n.id,i:manual.i,p,exact:true}],opt)
   }else next=g.make(mode,level,Date.now(),opt,s.last)
  }catch{
   const available=levels.filter(l=>{try{g.make(mode,l,0,opt);return true}catch{return false}})
   alert9('この条件では出題できません。利用可能　'+(available.join(' / ')||'なし'));return
  }
  stats.generateMs=now()-t;Object.assign(s.options,{level,exact:opt.exact,min:opt.min,max:opt.max,seconds:opt.seconds||s.options.seconds})
  s.last=g.key(next.targets[0],opt.exact)
  launch(next)
 }
 function launch(next,restore=false){
  if(!restore)warn=''
  active=false;v.end();blank();q=next;paused=false;guide=null
  document.body.classList.add('hunt9');v.go(restore?s.camera:{id:key})
  v.start(restore?s.track||[]:[]);active=true;timer=now()
  s.game=q;if(q.stage>=2)guidePath(false);hud();save()
 }
 function leave(){
  if(active){save();v.end()}
  active=paused=false;guide=null;ring.hidden=tray.hidden=true;document.body.classList.remove('hunt9');blank()
 }
 function finish(ok){
  if(ok&&q.mode===9)s.wins.complete=s.wins.complete||0
  q.done=true;v.end();const route=v.log()
  if(ok){
   const w=s.wins
   for(const k of ['win',q.level,...(!q.hints?['solo']:[]),...({6:['bingo'],9:['complete']}[q.mode]||[])])w[k]=(w[k]||0)+1
   if(q.day)s.days[q.day]=true
   s.route=route
  }
  const unlocked=awards()
  s.recent=[{title:title(),ok,ms:q.ms,steps:q.steps,min:q.min,hints:q.hints,wrong:q.wrong,newPhotos:q.fresh,found:q.found.length,level:q.level,day:q.day},...s.recent.slice(0,49)]
  active=false;delete s.game;delete s.track;delete s.camera;leave();save()
  show(ok?'TREASURE FOUND　/　クリア':'時間終了',`<h3>${modes[q.mode]}　·　${q.level}</h3>
  ${q.targets[0]?.p?pic(q.targets[q.found.at(-1)??0]):''}
  <p>発見 ${q.found.length}　新規 ${q.fresh}　探索 ${sec(q.ms)}<br>移行 ${q.steps} 回　${q.mode===6?'':(q.targets.length>1&&q.mode!==3?'下限':'最短')+' '+q.min+' 回　差 '+(q.steps-q.min)}<br>ヒント ${q.hints} 回　誤選択 ${q.wrong} 回</p>`+
  unlocked.join(' / ')+ '<nav>'+btn('next','次の問題',true)+btn('book','写真図鑑')+(ok?btn('route','成功経路 JSON')+btn('replay','経路再生'):'')+btn('menu','入口へ')+'</nav>')
 }

 function hud(){
  if(!active)return
  tray.hidden=false
  const t=target(),n=g.nodes.get(v.state().id),hide=(q.mode===4||q.mode===10||q.mode===7&&q.ms>=5000)&&!q.stage
  let image=t&&!hide?(t.p?pic(t):name(t.id)):hide?'？　ヒントで表示':''
  if(t?.p&&!hide&&q.mode!==6)image=btn('enlarge',image)
  if(q.mode===6)image='<div class="bingo9">'+q.targets.map((x,i)=>pic(x).replace('<canvas','<canvas class="'+(q.found.includes(i)?'got9':'')+'"')).join('')+'</div>'
  tray.innerHTML=`<div class="row9">${image}<div><b>${title()}</b>　${q.found.length} / ${q.targets.length||'∞'}　<span id="clock9"></span>
  <small>${name(n.id)}　·　${t?.exact?'指定の場所をタップして確認':t?.p?'写真をタップして確認':'リンクを拡大して移動'}</small>
  ${esc(q.message||'')}</div></div>`+
  btn('menu','メニュー')+btn('home','起点')+btn('back','戻る')+btn('map','地図')+(cfg.hints&&t?btn('hint','ヒント',true):'')+btn('pause',paused?'再開':'Ⅱ')
  pictures(tray)
 }
 function guidePath(increment){
  const t=target();if(!t||!cfg.hints)return
  if(increment){q.hints++;q.stage=(q.stage||0)+1}
  const id=v.state().id,p=g.path(id,t),n=g.nodes.get(id)
  guide=null;ring.hidden=true
  q.message=!p?'起点に戻ってください':q.stage===1?(t.p?hue(t.color??g.nodes.get(t.id).tiles[t.i][1])+'系　':'')+'残り '+p.d+' 階層':p.chain.length>1?'次は '+works.get(p.chain[1]).name:'この作品の中です'
  if(p&&q.stage>=3&&p.next!=null){
   guide={id,i:p.next}
   q.message+='　'+(Math.floor(p.next/n.cols)+1)+'行 '+(p.next%n.cols+1)+'列'
  }
  if(increment){hud();save()}
 }
 function highlight(){
  if(!active||paused||!guide||guide.id!==v.state().id||!panel.hidden){ring.hidden=true;return}
  const n=g.nodes.get(guide.id),i=guide.i
  const area=v.area(i%n.cols/n.cols,Math.floor(i/n.cols)/n.rows,1/n.cols,1/n.rows)
  for(const [k,val] of Object.entries(area))ring.style[k]=val+'px'
  ring.hidden=false
 }
 function tick(){
  const t=now(),dt=t-timer;timer=t
  if(!ready||restoring||document.hidden||paused)return
  s.ms+=dt
  if(active){
   q.ms+=dt
   if(q.limit&&q.ms>=q.limit*1000){finish(false);return}
   if(q.mode===7&&q.ms>=5000&&q.ms-dt<5000){blank();hud()}
   const clock=$('#clock9');if(clock)clock.textContent=sec(q.limit?q.limit*1000-q.ms:q.ms)
   highlight()
  }
  if(t-lastSave>(active?1800:15000))save()
 }
 function map(){
  const t=now(),id=v.state().id,n=g.nodes.get(id)
  const path=active&&q.stage>=2&&target()?g.path(id,target()):null
  const label=k=>s.options.hide&&!s.visits[k]&&k!==path?.chain[1]?'未探索':name(k)
  const items=[...n.edges].sort(([a],[b])=>Number(b===path?.chain[1])-Number(a===path?.chain[1])).slice(0,24).map(([k,i])=>{
   const seen=s.links[id+'>'+k],msg=(seen?'●':'○')+' '+label(k)+'　'+(s.visits[k]?.n||0)+'回'
   return btn((active?'edge':'jump')+':'+k,msg+'<small>'+Math.floor(1+i/n.cols)+' 行 '+(i%n.cols+1)+' 列'+(path?.chain[1]===k?'　◆ ガイド':'')+'</small>',seen)
  })
  show('EXPLORATION MAP',`<small>START　${name(key)}　/　● 通過済み　○ 未探索</small>
   <h3>現在地　${name(id)}　× ${s.visits[id]?.n||0}</h3>
   最短 ${g.root.dist.get(id)} 移行　→　${n.edges.size} 方向（先頭24件）
   ${path?'<p>目標まで '+path.d+' 階層　'+path.chain.map(label).join(' → ')+'</p>':''}
   <div class="grid9">${items.join('')}</div><h3>最近の経路</h3>`+
   s.history.slice(-10).map(a=>name(a.id)).join(' → ')+'<p>'+btn('mask',s.options.hide?'未探索名を表示':'ネタバレ防止')+btn('menu','入口へ'))
  stats.mapMs=now()-t
 }
 function hue(c){
  const a=[c>>16,c>>8&255,c&255]
  return Math.max(...a)-Math.min(...a)<25?'無彩色':['赤','緑','青'][a.indexOf(Math.max(...a))]
 }
 function book(){
  const all=[...g.photos.keys()],found=all.filter(p=>s.photos[p])
  const list=all.filter(p=>{
   const a=s.photos[p],t=g.photos.get(p)[0]
   return (kind==='未発見'?!a:kind==='お気に入り'?a?.fav:a)&&(color==='全色'||hue(t.color)===color)&&
    (!filter||[p,a?.tag,...g.photos.get(p).map(u=>works.get(u.id).name)].join(' ').includes(filter))
  }).sort((a,b)=>(s.photos[b]?.first||0)-(s.photos[a]?.first||0))
  const total=Math.max(1,Math.ceil(list.length/18));page=Math.max(0,Math.min(total-1,page))
  show('PHOTO COLLECTION',`<b>${found.length} / ${all.length}　·　${(100*found.length/(all.length||1)).toFixed(1)} %</b>　`+btn('worlds','作品図鑑')+
   `<nav><select id="kind9">${opts(['発見順','お気に入り','未発見'],kind)}</select><select id="color9">${opts(['全色','赤','緑','青','無彩色'],color)}</select>
   <input id="filter9" value="${esc(filter)}" placeholder="作品・タグ・ID">${btn('filter','検索')}</nav><div class="grid9">`+
   list.slice(page*18,page*18+18).map(p=>btn('photo:'+p,pic(g.photos.get(p)[0])+'<small>'+(s.photos[p]?.fav?'★ ':'')+esc(p.slice(0,9))+'</small>')).join('')+
   '</div>'+btn('prev','前へ')+(page+1)+' / '+total+btn('more','次へ')+btn('menu','入口へ'))
  $('#kind9').onchange=$('#color9').onchange=()=>act('filter')
 }
 function photo(p){
  const a=s.photos[p],t=g.photos.get(p).find(x=>x.id===a?.id&&x.i===a.i)||g.photos.get(p)[0]
  show('写真の詳細',pic(t)+'<p>'+name(t.id)+'　'+hue(t.color)+'系</p>'+
   (a?`初回 ${new Date(a.first).toLocaleString()}　最終 ${new Date(a.last).toLocaleString()}<br>
   発見 ${a.count} 回　深さ ${a.depth}　鑑賞 ${a.gallery||0} / 自動 ${a.auto||0} / ゲーム ${a.game||0}
   <p><input id="tag9" placeholder="タグ" maxlength="40" value="${esc(a.tag)}">${btn('tag:'+p,'タグ保存')}${btn('fav:'+p,a.fav?'★ 解除':'☆ お気に入り')}</p>`:'未発見')+
   (active?'':btn('focus:'+p,'ここから探索',true))+btn('book','図鑑へ'))
 }
 function worlds(){
  const ids=[...g.root.dist.keys()],sum=Math.ceil(ids.length/20)
  page=Math.max(0,Math.min(page,sum-1))
  show('作品図鑑','<div class="grid9">'+ids.slice(page*20,page*20+20).map(id=>{
   const a=s.visits[id]
   return a?'<div>'+btn('jump:'+id,pic({id})+name(id))+btn('star:'+id,a.fav?'★':'☆')+'</div>':'<div>未訪問</div>'
  }).join('')+'</div>'+btn('wprev','前へ')+(page+1)+' / '+sum+btn('wmore','次へ')+btn('book','写真図鑑'))
 }
 function tour(type){
  const keys=[]
  function add(id,x=.5,y=.5,z=1){
   const n=g.nodes.get(id);keys.push({id,t:keys.length*1.6,x,y,z,r:0,tile:-1,aspect:n.width/n.height,action:'pan'})
  }
  if(type==='stars'){
   for(const [id,a] of Object.entries(s.visits))if(a.fav&&g.root.dist.has(id)){add(id);add(id,.5,.5,1.4)}
  }else for(const p of Object.keys(s.photos)){
   if(!g.photos.has(p)||keys.length>=35998)continue
   const {id,i}=g.photos.get(p)[0],n=g.nodes.get(id)
   add(id);add(id,(i%n.cols+.5)/n.cols,(Math.floor(i/n.cols)+.5)/n.rows,Math.min(n.cols,n.rows)*.6)
  }
  if(!keys.length)return alert9('対象がありません')
  download({version:8,start:key,stamp:m.movieStamp||'',keys,mode:'DISCOVERY',route:'DISCOVERY'},'tour-'+type)
 }
 async function dash(){
  awards()
  await save()
  const all=db?await io('all'):[s],ids=[...g.root.dist.keys()].filter(id=>s.visits[id]),p=[...g.photos.keys()].filter(x=>s.photos[x])
  const ratio=(n,d)=>n+' / '+d+'　'+Math.round(100*n/(d||1))+'%'
  show('ACHIEVEMENTS',`<h3>この世界</h3>探索 ${sec(s.ms)}　移行 ${s.steps}　最大深度 ${s.peak}　クリア ${s.wins.win||0}　日替わり ${Object.keys(s.days).length}日<br>
   写真 ${ratio(p.length,g.photos.size)}　作品 ${ratio(ids.length,g.root.dist.size)}　お気に入り ${p.filter(x=>s.photos[x].fav).length}
   <h3>実績　${ratio(Object.keys(s.badges).length,Object.keys(cfg.badges||{}).length)}</h3>`+
   Object.entries(cfg.badges||{}).map(([label,[k,n]])=>{
    const off=k==='photo'&&g.photos.size<n||k==='bingo'&&g.any.length<9||levels.includes(k)&&!g.pool(0,k,{}).length&&!g.pool(1,k,{}).length
    return (s.badges[label]?'◆ ':off?'対象外 ':'◇ ')+esc(label)+'　'
   }).join('')+'<h3>最近の発見</h3>'+p.sort((a,b)=>s.photos[b].last-s.photos[a].last).slice(0,4).map(x=>btn('photo:'+x,pic(g.photos.get(x)[0]).replace('width="240"','style="width:72px" width="240"'))).join('')+
   '<p>よく訪れる作品　'+ids.sort((a,b)=>s.visits[b].n-s.visits[a].n).slice(0,4).map(name).join(' / ')+'</p>'+
   '<h3>この接続先の全世界　'+all.length+' 件</h3>'+sec(all.reduce((a,b)=>a+b.ms,0))+'　移行 '+all.reduce((a,b)=>a+b.steps,0)+'　最近 '+all.sort((a,b)=>b.updated-a.updated).slice(0,4).map(x=>esc(x.id.slice(0,8))).join(' / ')+
   '<h3>最近の挑戦</h3>'+s.recent.slice(0,5).map(x=>esc(x.title)+'　'+(x.ok?'成功':'時間切れ')+'　'+sec(x.ms)).join('<br>')+
   '<h3>CINEMA STUDIO 用 JSON</h3>'+btn('tour','発見写真')+btn('stars','お気に入り作品')+(s.route?btn('route','成功経路'):'')+btn('menu','入口へ'))
 }

 function debug(){
  stats.bytes=new Blob([JSON.stringify(s)]).size
  show('DEBUG LAB',btn('test','1,000問を検証',true)+btn('menu','入口へ')+'<div style="white-space:pre-wrap;overflow-wrap:anywhere">'+esc(JSON.stringify(stats,null,2))+'</div>')
 }
 function test(){
  const start=now(),set=new Set;let rejected=0,invalid=0,count=0;const groups={}
  for(let i=0;i<1000;i++){
   const l=levels[i%5]
   try{
    const a=g.make(i%2,l,i),t=a.targets[0]
    const path=g.path(key,t)
    if(!path||path.chain.some((x,j)=>j&&!g.nodes.get(path.chain[j-1]).edges.has(x)))invalid++
    set.add(g.key(t,false));count++;groups[l]=(groups[l]||0)+1
    stats.sample={shortest:path.d,paths:path.ways,placements:g.photos.get(t.p)?.length}
   }catch{rejected++}
  }
  stats.batch={ms:now()-start,valid:count-invalid,invalid,rejected,duplicates:count-set.size,groups};debug()
 }
 function restore(){
  if(!db||restoring){failure();return}
  const f=document.createElement('input');f.type='file';f.accept='.json'
  f.onchange=async()=>{
   try{
    const a=JSON.parse(await f.files[0].text())
    const valid=x=>/^[a-f0-9]{32}$/.test(x)
    if(!Object.keys(a.visits).every(valid)||!Object.keys(a.photos).every(x=>/^[a-f0-9]{64}$/.test(x))||a.history.some(h=>!valid(h.id)))throw Error()
    if(a.id!==key||!a.photos||!a.visits||!a.options||!a.wins||!a.badges||!a.links||!Array.isArray(a.history)||!Array.isArray(a.recent)||!a.days||!Number.isFinite(a.ms))throw Error()
    if(![a.photos,a.visits,a.options,a.wins,a.badges,a.links,a.days].every(o=>typeof o==='object'&&!Array.isArray(o))||
     ![a.steps,a.peak,a.ms].every(x=>Number.isFinite(x)&&x>=0)||
     Object.values(a.photos).some(p=>!valid(p.id)||!Number.isInteger(p.count)||p.count<1)||
     Object.values(a.visits).some(w=>!Number.isInteger(w.n)||w.n<1))throw Error()
    if(a.game&&a.game.rev===g.rev){
     if(![a.game.steps,a.game.ms,a.game.hints,a.game.wrong,a.game.fresh,a.camera.x,a.camera.y,a.camera.z].every(Number.isFinite)||
       a.camera.z<=0||!Array.isArray(a.camera.trail)||a.camera.trail.some(t=>!works.has(t.id)||!t.rel||!t.tile||!t.before||!t.focus)||
       !a.game.targets?.length&&a.game.mode!==11)throw Error()
     if(!Number.isInteger(a.game.mode)||!modes[a.game.mode]||!Array.isArray(a.game.targets)||a.game.targets.some(t=>!works.has(t.id)||t.i!=null&&!Number.isInteger(t.i))||!Number.isFinite(a.camera.z)||!works.has(a.camera.id)||!Array.isArray(a.track)||!Array.isArray(a.game.found))throw Error()
     g.question(a.game.mode,a.game.level,a.game.seed,a.game.targets,{})
    }
    if(!confirm('現在の記録をJSON保存してから、選択したバックアップで置き換えますか？'))return
    restoring=true
    try{
     download(snapshot(),'before-restore')
     await io('replace',a)
     leave();s=a;warn=a.game&&a.game.rev!==g.rev?'以前の版の問題です。元の世界で再開してください。':''
     menu()
    }catch{failure()}finally{restoring=false}
   }catch{alert9('同じ世界の有効な記録を指定してください')}
  }
  f.click()
 }
 function settings(){
  show('探索設定',`効果音（0でOFF）<input id="volume9" type="range" min="0" max="50" value="${+s.options.sound||0}">
   <label><input id="low9" type="checkbox" ${s.options.low?'checked':''}>低モーション</label>
   <p>通常鑑賞の実績通知は常にオフ。ゲーム時間は非表示中と一時停止中を除きます。</p>`+btn('options','保存',true))
 }
 async function act(command){
  if(restoring)return
  const [a,k]=command.split(':')
  switch(a){
   case 'menu':menu();break
   case 'settings':settings();break
   case 'options':s.options.sound=+$('#volume9').value;s.options.low=$('#low9').checked;save();menu();break
   case 'close':blank();break
   case 'pause':paused=!paused;timer=now();v.pause(paused);blank();hud();ring.hidden=true;break
   case 'gallery':case 'exit':leave();v.stop();break
   case 'auto':leave();v.stop();v.auto();break
   case 'enlarge':{
    const t=target()
    if(t?.p)show('探す写真',pic(t)+'<p>'+(t.exact?'指定配置のみ。対象作品　'+name(t.id):'同じ写真ならどの配置でも正解')+'</p>'+btn('close','探索に戻る',true))
    break
   }
   case 'game':setup();break
   case 'next':if(q.mode===5)setup();else begin(q.mode);break
   case 'custom':begin(0,cfg.questions[k]);break
   case 'mode':begin(+k);break
   case 'resume':launch(s.game,true);break
   case 'home':if(!paused){v.go({id:key});hud()}break
   case 'back':if(!paused)v.back();break
   case 'center':{
    const n=g.nodes.get(v.state().id),u=v.point(innerWidth/2,innerHeight/2)
    if(u.x>=0&&u.x<1&&u.y>=0&&u.y<1)inspect(n,Math.floor(u.y*n.rows)*n.cols+Math.floor(u.x*n.cols))
    else alert9('中央に写真を合わせてください')
    break
   }
   case 'collect':collect();break
   case 'hint':guidePath(true);break
   case 'book':page=0;book();break
   case 'more':page++;book();break
   case 'prev':page--;book();break
   case 'filter':page=0;filter=$('#filter9').value;kind=$('#kind9').value;color=$('#color9').value;book();break
   case 'photo':photo(k);break
   case 'tag':s.photos[k].tag=$('#tag9').value;save();photo(k);break
   case 'fav':s.photos[k].fav=!s.photos[k].fav;awards();save();photo(k);break
   case 'focus':if(!active){
    const {id,i}=g.photos.get(k)[0],n=g.nodes.get(id)
    blank();v.go({id,x:(i%n.cols+.5)/n.cols,y:(Math.floor(i/n.cols)+.5)/n.rows,z:Math.min(n.rows,n.cols)*.25})
   }break
   case 'worlds':page=0;worlds();break
   case 'wmore':page++;worlds();break
   case 'wprev':page--;worlds();break
   case 'star':s.visits[k].fav=!s.visits[k].fav;save();worlds();break
   case 'mask':s.options.hide=!s.options.hide;save();map();break
   case 'map':map();break
   case 'edge':case 'jump':if(active)alert9('ゲーム中はリンクを拡大して進みます');else{blank();v.go({id:k})}break
   case 'dash':await dash();break
   case 'debug':debug();break
   case 'test':test();break
   case 'backup':download(snapshot(),'discovery-'+key);break
   case 'prior':{
    const prior=db&&await io('backup')
    if(prior)download(prior,'before-restore');else alert9('この端末に復元前の記録はありません')
    break
   }
   case 'restore':restore();break
   case 'tour':case 'stars':tour(a);break
   case 'route':download(s.route,'discovery-route');break
   case 'replay':if(!active){blank();v.play(s.route.keys)}break
  }
 }
 panel.onclick=tray.onclick=e=>{
  const a=e.target.closest('button')?.dataset.act
  if(a){
   if(s.options.sound&&!audio&&window.AudioContext)audio=new AudioContext()
   act(a).catch(err=>alert9(esc(err.message)))
  }
 }
 portal.onclick=async()=>{
  portal.disabled=true
  try{await prepare();menu()}catch(e){alert9(esc(e.message))}finally{portal.disabled=false}
 }
 document.addEventListener('visibilitychange',()=>{timer=now();if(active)v.pause(document.hidden||paused);save()})
 window.addEventListener('pagehide',save)
 setInterval(tick,100);init()
 return {visit,pick,blocked:()=>paused||!panel.hidden}
}
