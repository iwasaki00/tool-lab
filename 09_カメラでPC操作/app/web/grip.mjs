export const presets={pointer:'A',grip:'pinch',delay:150,loss:100,enter:.32,exit:.48,confirm:65,hold:390,gain:1,filter:'One Euro'}
export const methods={pinch:'ピンチ保持',fist:'グー・パー',toggle:'ピンチ切替',dual:'両手分担'}
export const delays=[0,50,100,150,200,300]
export class Grip{
 constructor(cfg){this.c=cfg;this.clear()}
 clear(){
  this.phase='未操作';this.down=false;this.press=null;this.release=null;this.missing=null
  this.confirmed=false;this.latched=false;this.progress=0;this.since=null;this.blocked=false
 }
 finish(reason,forced=true){
  const drop=this.down
  this.clear()
  this.phase=forced?'強制解除':'正常解除'
  this.blocked=forced
  return {action:drop?(forced?'cancel':'up'):'idle',reason}
 }
 gap(t){
  if(this.missing==null)this.missing=t
  if(!this.down||t-this.missing>=this.c.loss)return this.finish('認識消失')
  this.phase='一時認識消失'
  return {action:'freeze'}
 }
 tick(t,signal){
  const c=this.c,toggle=c.grip==='toggle'
  if(this.missing!=null){
   if(t-this.missing>=c.loss)return this.finish('認識消失')
   this.missing=null;this.release=null
  }
  if(this.blocked){
   if(signal==='open')this.clear()
   return {action:'idle'}
  }
  if(signal==='close'){
   this.release=null
   if(this.down&&(!toggle||this.latched)){this.phase='ドラッグ中';return {action:'move'}}
   this.press??=t
   const elapsed=t-this.press
   this.progress=Math.min(1,elapsed/(toggle?c.confirm:c.confirm+c.hold))
   if(elapsed<c.confirm){this.phase='ピンチ候補';return {action:'freeze'}}
   if(toggle&&this.down){const event=this.finish('再ピンチ',false);this.blocked=true;return event}
   this.phase=this.confirmed?'ドラッグ開始待ち':'ピンチ確定';this.confirmed=true
   if(toggle||elapsed>=c.confirm+c.hold){
    this.since=t;this.down=true;this.latched=true;this.phase='ドラッグ中';this.progress=1
    return {action:'down'}
   }
   return {action:'freeze'}
  }
  if(this.down||this.press!=null){
   if(signal==='neutral'&&this.down&&c.grip==='fist'){this.phase='ドラッグ中';this.release=null;return {action:'move'}}
   if(!this.down&&signal==='conflict')return this.finish('ピンチ競合')
   if(this.releaseSignal!==signal){this.releaseSignal=signal;this.release=t}
   this.release??=t
   const conflict=signal==='conflict'
   if(toggle&&this.down&&!conflict){
    if(t-this.release>=c.delay){this.latched=false;this.press=null}
    this.phase='ドラッグ中';return {action:'move'}
   }
   this.phase='解除候補'
   if(t-this.release<c.delay)return {action:'freeze'}
   if(conflict)return this.finish('ピンチ競合')
   if(this.down)return this.finish(c.grip==='fist'?'開いた手を確定':'解除距離超過',false)
   const click=this.confirmed&&c.grip==='pinch'
   this.clear();return {action:click?'left':'idle'}
  }
  this.phase='未操作'
  return {action:'idle'}
 }
}
export function signal(g,c,grip){
 if(c.grip==='fist')return g.name==='FIST'?'close':g.name==='OPEN PALM'?'open':'neutral'
 if(['RIGHT PINCH','AMBIGUOUS'].includes(g.name))return 'conflict'
 const keep=grip.press!=null||grip.down&&c.grip!=='toggle'
 return g.ratios[0]<(keep?c.exit:c.enter)?'close':'open'
}
export function row(){
 return {attempts:0,success:0,failed:0,misclick:0,interrupted:0,losses:0,lostMs:0,heldMs:0,completionMs:0,travelPx:0,reasons:{},rating:0}
}
export function result(r,ok,action,ms){
 r.attempts++;r[ok?'success':'failed']++;r.completionMs+=ms
 if(!ok&&['left','right','double'].includes(action))r.misclick++
 if(!ok&&['up','cancel'].includes(action))r.interrupted++
}
export function rate(r){return r.attempts?Math.round(100*r.success/r.attempts)+'%':'—'}
