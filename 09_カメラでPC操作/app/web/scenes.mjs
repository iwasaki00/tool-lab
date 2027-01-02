export const scenes={
 BUTTON:'大きなボタンから試してください。右は中指、ダブルは短いピンチを2回。',
 DRAG:'カードや写真をつかみ、点線に沿って右の枠へ。途中で止めてから再び動かせます。',
 SCROLL:'記事の上で2本指を上下に。写真の列では左右にも動かせます。',
 MENU:'タブ、表示順、チェック、詳細を操作。リスト上で右クリックも試せます。',
 SLIDER:'つまんで左右に動かします。短いピンチでも値を指定できます。',
 PHOTO:'写真を選択。左右の矢印で切替、＋と－で拡大縮小。画像はつかんで移動。',
 FILE:'架空のファイルです。複数選んでフォルダーへ移動できます。',
 GAME:'光る的に合わせます。回収では星を右の枠へ運びます。',
 SAFETY:'カードを保持し、手を外す・別の手を映す・範囲から出る操作を試してください。'
}
const photos=[0,1,2],pic=i=>'<img src="photos/'+i+'.jpg" draggable="false" alt="風景 '+(i+1)+'">'
const btn=(id,title,style='')=>'<button data-hit="'+id+'" class="'+style+'">'+title+'</button>'
const drop='<div class="dropzone" data-hit="drop">ここで離す</div>'
const article=['湖畔で過ごす朝','稜線から見た空','木漏れ日の散歩道']
export class Surface{
 constructor(el){
  this.el=el
  this.files=['旅行メモ.txt','山の写真.jpg','旅程.pdf','地図.png'].map((name,id)=>({name,id,folder:0}))
  this.photo=0;this.zoom=1;this.folder=0;this.selected=new Set();this.score=0
  this.game='静止';this.menu='概要';this.sort='新しい順';this.checked=false
 }
 load(scene){
  this.scene=scene;this.count=0;this.dialog='';this.render()
 }
 render(){
  this.hover=null
  this.el.scrollTop=0
  const pictures=photos.map(i=>btn('pic'+i,pic(i))).join('')
  const drag='<div class="movable" data-hit="card">✥　カード</div>'+drop
  let html=''
  switch(this.scene){
   case 'BUTTON':
    html='<div class="button-grid">'+btn('left','左クリック','xl')+btn('right','右クリック')+btn('double','ダブルクリック')+btn('repeat','連続　<span>0</span>')+'</div><p>隣り合うボタンから「2」を選びます</p><div class="neighbors">'+[1,2,3,4].map(i=>btn('near'+i,i)).join('')+'</div>';break
   case 'DRAG':case 'SAFETY':
    html='<svg viewBox="0 0 600 300" preserveAspectRatio="none"><path d="M90 95 C230 390 370 -95 500 150" fill="none" stroke="#6c96ac" stroke-width="3" stroke-dasharray="8 8"/></svg>'+drag+'<div class="movable image" data-hit="image">'+pic(0)+'</div>';break
   case 'SCROLL':
    html='<section class="news"><h2>TRAIL　／　週末の旅</h2><div class="reel">'+[...photos,...photos].map(pic).join('')+'</div>'+article.map((s,i)=>'<h2>'+s+'</h2>'+('<p>日の出前に宿を出て、風の音を聞きながら静かな道をたどりました。遠くの山が明るくなるころ、見晴らしのいい場所でお茶をいれます。帰りは少し遠回りをして、夕方の景色も楽しみました。</p>').repeat(4)+pic(i)).join('')+'</section>';break
   case 'MENU':
    html='<div class="tools">'+['概要','お気に入り','履歴'].map(s=>btn(s,s,this.menu===s?'chosen':'')).join('')+'</div><h2>'+this.menu+'</h2>'+btn('sort',this.sort+' ▾')+btn('check',(this.checked?'☑':'☐')+' 写真を表示')+btn('detail','詳細を開く')+'<div class="entry" data-hit="context">フォトアルバム　／　右クリック'+(this.checked?pic(0):'')+'</div>'
    if(this.dialog)html+='<div class="popup">'+this.dialog+btn('close','閉じる')+'</div>';break
   case 'SLIDER':
    html=['音量','明るさ','細かい調整'].map((s,i)=>'<label>'+s+'　<output>50</output><input data-hit="range'+i+'" type="range" value="50" step="'+(i===2?.1:1)+'"></label>').join('');break
   case 'PHOTO':
    html='<div class="album">'+pictures+'</div><div class="photoBox"><div class="movable photo" data-hit="image" style="transform:translate(-50%,-50%) scale('+this.zoom+')">'+pic(this.photo)+'</div></div><div class="tools">'+btn('prev','←')+btn('minus','−')+btn('plus','＋')+btn('next','→')+'</div>';break
   case 'FILE':
    html='<div class="tools">'+['受信箱','旅行','保管庫'].map((s,i)=>btn('dir'+i,'▰ '+s,this.folder===i?'chosen':'')).join('')+'</div><p>仮想ファイル　／　選択 '+this.selected.size+' 件</p>'+this.files.filter(f=>f.folder===this.folder).map(f=>btn('file'+f.id,(this.selected.has(f.id)?'☑ ':'☐ ')+f.name,'file')).join('');break
   case 'GAME':
    html='<div class="tools">'+['静止','移動','連続','追従','回収'].map(s=>btn(s,s,this.game===s?'chosen':'')).join('')+'　'+this.score+'</div>'
    html+=this.game==='回収'?'<div class="movable star" data-hit="star">★</div>'+drop:btn('target','◎','orb '+(['移動','追従'].includes(this.game)?'moving':''));break
  }
  this.el.innerHTML=html
  this.afterRender?.()
 }
 hit(){
  const r=this.el.getBoundingClientRect()
  const node=document.elementFromPoint(r.left+this.x*r.width,r.top+this.y*r.height)
  return node&&this.el.contains(node)?node:null
 }
 point(x,y){
  this.x=x;this.y=y
  const node=this.hit()?.closest('[data-hit]')
  if(this.hover!==node){
   this.hover?.classList.remove('over');this.hover=node;node?.classList.add('over')
   this.follow=performance.now()
  }
  const r=this.el.getBoundingClientRect()
  if(this.drag){
   if(this.drag.tagName==='INPUT')this.slide(this.drag)
   else{
    const dx=(x-this.start[0])*r.width,dy=(y-this.start[1])*r.height
    this.drag.style.translate=dx+'px '+dy+'px'
   }
  }
  return node?.dataset.hit
 }
 slide(el){
  const r=this.el.getBoundingClientRect(),s=el.getBoundingClientRect()
  el.value=100*(r.left+r.width*this.x-s.left)/s.width
  el.previousElementSibling.value=el.value
  el.dispatchEvent(new Event('input',{bubbles:true}))
 }
 execute(action,amount=0){
  const node=this.hit(),el=node?.closest('[data-hit]'),id=el?.dataset.hit||''
  if(action==='cancel'||action==='up'){
   const item=this.drag;this.drag=null;item?.classList.remove("carried")
   if(!item)return false
   const what=item.dataset.hit
   item.style.pointerEvents='';item.style.translate=''
   if(action==='cancel')return false
   if(what.startsWith('range'))return true
   if(what.startsWith('file')&&id.startsWith('dir')&&+id[3]!==this.folder){
    this.selected.add(+what[4]);for(const f of this.files)if(this.selected.has(f.id))f.folder=+id[3]
    this.selected.clear();this.render();return true
   }
   if(what==='image'&&this.scene==='PHOTO'){
    const r=item.parentElement.getBoundingClientRect(),s=this.el.getBoundingClientRect()
    item.style.left=Math.max(10,Math.min(r.width-10,s.left+this.x*s.width-r.left))+'px';item.style.top=Math.max(10,Math.min(r.height-10,s.top+this.y*s.height-r.top))+'px'
    return true
   }
   if(id==='drop'){this.score++;this.render();return true}
   return false
  }
  if(action==='down'){
   if(!el||!el.matches('.movable,.file,input'))return false
   this.drag=el;el.classList.add("carried");this.start=[this.x,this.y];el.style.pointerEvents='none';return true
  }
  if(action==='horizontal'||action==='vertical'){
   const h=action==='horizontal',area=node?.closest(h?'.reel':'.news')
   if(!area)return false
   const k=h?'scrollLeft':'scrollTop',old=area[k]
   area[k]+=amount
   return area[k]!==old
  }
  if(!el)return false
  if(action==='right'){
   if(id==='context'){this.dialog='アルバムの操作　'+btn('detail','詳細を見る');this.render();return true}
   return id==='right'
  }
  if(action==='double')return id==='double'
  if(id==='double')return null
  if(id==='left'||id==='near2')return true
  if(id==='repeat'){el.querySelector('span').textContent=++this.count;return true}
  if(id.startsWith('range')){this.slide(el);return true}
  if(this.scene==='MENU'){
   if(id==='sort')this.dialog=btn('新しい順','新しい順')+btn('名前順','名前順')
   else if(id==='check')this.checked=!this.checked
   else if(id==='detail')this.dialog='<h2>アルバム情報</h2>写真 3 枚　'
   else if(id==='close')this.dialog=''
   else if(id.endsWith('順')){this.sort=id;this.dialog=''}
   else if(id!=='context')this.menu=id
   else return false
  }else if(this.scene==='PHOTO'){
   if(id.startsWith('pic'))this.photo=+id[3]
   else if(['prev','next'].includes(id))this.photo=(this.photo+(id==='prev'?2:1))%3
   else if(['plus','minus'].includes(id))this.zoom=Math.min(2,Math.max(.5,this.zoom+(id==='plus'?.25:-.25)))
   else return false
  }else if(this.scene==='FILE'){
   if(id.startsWith('dir')){this.folder=+id[3];this.selected.clear()}
   else{const i=+id[4];if(this.selected.has(i))this.selected.delete(i);else this.selected.add(i)}
  }else if(this.scene==='GAME'){
   if(id==='target'){
    this.score++
    if(this.game==='連続'){el.style.left=(10+Math.random()*70)+'%';el.style.top=(26+Math.random()*45)+'%'}
    return true
   }
   this.game=id
  }else return false
  this.render();return true
 }
}
