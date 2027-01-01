import {clamp} from './engine.mjs'
export function practice(canvas,task,result){
 const ctx=canvas.getContext('2d')
 const steps=['水色の円に合わせる','短いピンチで左クリック','中指ピンチで右クリック','短いピンチを2回','長押しして右の円へドラッグ＆ドロップ','2本指で縦スクロール','2本指で横スクロール','完了！']
 let x,y,step,start,miss,last,held
 function reset(){
  x=400;y=195;step=miss=last=0;held=false;start=null;draw()
 }
 function draw(){
  ctx.clearRect(0,0,800,390)
  function circle(a,b,r,color){
   ctx.beginPath();ctx.arc(a,b,r,0,7);ctx.fillStyle=color;ctx.fill()
  }
  if(step<5){
   circle(260,190,65,'#194648');circle(260,190,46,'#58e5ce')
   if(step===4)circle(570,190,65,'#e7b85c')
  }else{
   ctx.fillStyle='#58e5ce';ctx.font='60px sans-serif'
   ctx.fillText(['↕','↔','✓'][step-5],370,210)
  }
  circle(x,y,held?25:12,'#8099fc');circle(x,y,6,'white')
  task.textContent=Math.min(step+1,7)+' / 7　'+steps[step]
  result.textContent='誤操作 '+miss+' 回　成功率 '+(step?Math.round(step/(step+miss)*100):0)+'%　'+(start?((performance.now()-start)/1000).toFixed(1):0)+' 秒'
 }
 function input(e){
  if(step===7)return
  start??=performance.now()
  const a=e.action
  if(a==='abs'){x=e.x*800;y=e.y*390}
  if(a==='rel'){x=clamp(x+e.x*800,0,800);y=clamp(y+e.y*390,0,390)}
  const hit=Math.hypot(x-260,y-190)<65
  if(!step&&hit)step++
  else if(!['abs','rel','idle'].includes(a)){
   if(step===3&&hit&&a==='left'){
    const now=performance.now()
    if(last&&now-last<500)step++
    last=now
   }else if(step===4&&hit&&a==='down')held=true
   else if((hit&&((step===1&&a==='left')||(step===2&&a==='right')))||
    (step===4&&held&&a==='up'&&Math.hypot(x-570,y-190)<65)||
    (step===5&&a==='vertical')||(step===6&&a==='horizontal'))step++
   else miss++
   if(a==='up')held=false
  }
  draw()
 }
 reset()
 return {reset,input,position:()=>Math.round(x)+' / '+Math.round(y),release(){held=false;draw()}}
}
