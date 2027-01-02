import {limits,clamp} from './engine.mjs'
export const jp={'OPEN PALM':'手を開く',POINTING:'人差し指だけ',PINCH:'親指と人差し指でつまむ','RIGHT PINCH':'親指と中指でつまむ','TWO FINGERS':'人差し指と中指',FIST:'握る','THUMB UP':'親指を上に','THUMB DOWN':'親指を下に',NONE:'未確定',AMBIGUOUS:'つまむ指が不明'}
export const sideName=s=>s==='Right'?'右手':s==='Left'?'左手':'自動'
export function sidesOf(data,swap=false){
 // The model reads the source pixels. Display transforms never change physical labels.
 return data.handedness.map(([s])=>({raw:s.categoryName,side:swap?(s.categoryName==='Left'?'Right':'Left'):s.categoryName,score:s.score}))
}
export class HandLock {
 reset(){this.lock=this.pending=null;this.frames=0}
 select(sides,c,t){
  const selected=this.lock||(c.hand==='Auto'?null:c.hand)
  const fail=why=>{this.pending=null;return {id:-1,why}}
  if(!sides.length)return fail('手がカメラに映っていません。片手を画面の中央に映してください。')
  const possible=sides.map((s,id)=>({...s,id})).filter(s=>!selected||s.side===selected)
  if(!possible.length)return fail(c.hand==='Auto'?sideName(this.lock)+'を待っています。切り替えるには「手を選び直す」を押してください。':'設定した手と異なります。'+sideName(c.hand)+'を映すか「自動」に変更してください。')
  const valid=possible.filter(s=>s.score>=c.score)
  if(!valid.length)return fail('左右の判定が不安定です。手全体を明るい場所に映してください。')
  const found=valid.find(s=>s.side===this.pending)||valid[0]
  if(valid.filter(s=>s.side===found.side).length!==1)return fail('手を区別できません。片手だけを映してください。')
  if(!this.lock){
   if(this.pending!==found.side||t-this.last>250){this.pending=found.side;this.since=t;this.frames=0}
   this.last=t
   if(++this.frames<3||t-this.since<120)return {id:-1,why:'操作する手を確認中です。少し静止してください。'}
   this.lock=found.side
  }
  return found
 }
}
export function controlPoint(hand,method){
 if(method!=='B')return hand[8]
 const palm=[0,5,9,13,17]
 return Object.fromEntries(['x','y'].map(k=>[k,palm.reduce((s,i)=>s+hand[i][k],0)/5]))
}
export const viewPoint=(p,c)=>[c.mirror?1-p.x:p.x,c.flip?1-p.y:p.y]
export const inBounds=(p,c)=>viewPoint(p,c).every((v,i)=>{const [lo,len]=limits(c)[i];return v>=lo&&v<=lo+len})
export function hint(g,goal,c){
 if(!g)return '手全体が映る位置に移動してください。'
 if(g.name===goal)return 'そのまま少し静止してください。'
 if(g.name==='AMBIGUOUS')return '人差し指と中指がどちらも親指に近い状態です。片方を離してください。'
 if(goal.includes('PINCH')){
  const i=goal==='PINCH'?0:1
  if(g.ratios[i]>=c.enter)return '親指と'+(i?'中指':'人差し指')+'の先を近づけてください。'
  if(g.name==='FIST')return '握りと判定されています。ほかの指を少し伸ばしてください。'
 }
 if(g.name.includes('PINCH'))return 'つまみを検出しました。親指をほかの指から離してください。'
 const fingers=['親指','人差し指','中指','薬指','小指']
 const target={'OPEN PALM':[1,1,1,1,1],POINTING:[null,1,0,0,0],'TWO FINGERS':[null,1,1,0,0],FIST:[null,0,0,0,0],'THUMB UP':[1,0,0,0,0],'THUMB DOWN':[1,0,0,0,0]}[goal]
 if(target){
  const i=target.findIndex((v,j)=>v!=null&&!!v!==g.open[j])
  if(i!==-1)return fingers[i]+(target[i]?'を伸ばしてください。':'が伸びています。曲げてください。')
 }
 return '原因を特定できません。手の向きや距離を少し変えてください。'
}
export function proposal(points){
 const [[x,y],[l,t],[r,b],[a,d],[e,f]]=points
 const left=(l+a)/2,right=(r+e)/2,top=(t+b)/2,bottom=(d+f)/2
 if(Math.min(x-left,right-x,y-top,bottom-y)<.08||l>=r||a>=e||t>=d||b>=f)return null
 return {cx:Math.round(x*100),cy:Math.round(y*100),width:Math.round(200*Math.min(x-left,right-x)),height:Math.round(200*Math.min(y-top,bottom-y))}
}
export function overlay(canvas,p,xy,c,side,text){
 const ctx=canvas.getContext('2d'),w=canvas.width,h=canvas.height
 const [x,y]=viewPoint(p,c),[[l,a],[t,b]]=limits(c)
 const radius=Math.max(9,w*.021)
 ctx.save()
 ctx.lineWidth=3;ctx.strokeStyle='#ffb75b'
 ctx.beginPath();ctx.arc(w*x,h*y,radius,0,Math.PI*2);ctx.stroke()
 if(xy){
  ctx.beginPath();ctx.arc(w*(l+a*xy[0]),h*(t+b*xy[1]),radius*.58,0,Math.PI*2)
  ctx.fillStyle='#57f2ca';ctx.fill();ctx.strokeStyle='#102436';ctx.stroke()
 }
 ctx.fillStyle='#071626df';ctx.fillRect(0,0,w,h*.088)
 ctx.fillStyle='white';ctx.font='bold '+Math.max(12,w*.032)+'px sans-serif'
 ctx.fillText(sideName(side)+'　'+text,10,h*.06,w-15)
 ctx.restore()
}
export function handArt(el,name){
 const thumb=name.startsWith('THUMB'),pin=name.includes('PINCH'),right=name==='RIGHT PINCH'
 const open=name==='OPEN PALM',point=name==='POINTING',two=name==='TWO FINGERS'
 const digits=[0,1,2,3].map(i=>{
  const x=42+i*15,up=open||point&&!i||two&&i<2||pin&&(i!==(right?1:0))
  const dx=[-9,-3,4,10][i],end=[20,10,16,32][i]
  const shape=up?'M'+x+' 59 L'+(x+dx)+' '+end:pin?'M'+x+' 57 Q'+x+' 24 28 42':'M'+x+' 55 l-1 15'
  return '<path d="'+shape+'" stroke="#704730" stroke-width="16"/><path d="'+shape+'" stroke="'+(up?'#ffdbb2':'#edb58d')+'" stroke-width="13"/>'
 }).join('')
 const path=pin?'M45 86 Q19 76 24 47':thumb?'M44 86 Q23 68 27 22':open?'M46 89 L13 57':'M43 86 Q21 72 66 72'
 el.innerHTML='<svg viewBox="0 0 115 118" role="img" aria-label="'+jp[name]+'"><g fill="none" stroke-linecap="round" transform="'+(name==='THUMB DOWN'?'rotate(180 57 59)':'translate(0)')+'"><path fill="#f3bd94" stroke="#815436" stroke-width="2" d="M46 112 L46 100 Q28 86 34 53 Q61 44 94 54 Q97 85 82 99 L82 112"/>'+digits+'<path d="'+path+'" stroke="#895538" stroke-width="18"/><path d="'+path+'" stroke="#ffdbb2" stroke-width="14"/>'+(pin?'<circle cx="26" cy="44" r="14" stroke="#64f8d2" stroke-width="3"/>':'')+'</g></svg>'
}
