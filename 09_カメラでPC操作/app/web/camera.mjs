export class Camera {
 constructor(video,onFrame,onFailure){
  Object.assign(this,{video,onFrame,onFailure})
 }
 close(){
  clearTimeout(this.timeout)
  if(this.callback)this.video.cancelVideoFrameCallback(this.callback)
  this.id=(this.id||0)+1
  this.worker?.terminate()
  this.stream?.getTracks().forEach(t=>t.stop())
  this.video.srcObject=this.stream=null
  this.ready=false
 }
 async open(c,reuse=false){
  if(!reuse||!this.stream)this.close()
  else{
   clearTimeout(this.timeout)
   this.worker?.terminate()
   this.video.cancelVideoFrameCallback(this.callback)
   this.ready=false;this.id++
  }
  const id=this.id, video=this.video
  const fail=e=>{if(id===this.id)this.onFailure(e)}
  try{
   const [width,height]=c.resolution.split('x').map(Number)
   const stream=this.stream||await navigator.mediaDevices.getUserMedia({audio:false,video:{
    width:{ideal:width},height:{ideal:height},frameRate:{ideal:c.fps},deviceId:c.camera?{exact:c.camera}:undefined}})
   if(id!==this.id){stream.getTracks().forEach(t=>t.stop());return}
   if(!this.stream)this.stream=video.srcObject=stream
   const track=stream.getVideoTracks()[0]
   track.onended=()=>fail('カメラが切断されました')
   track.onmute=()=>fail('カメラ信号が途絶えました')
   await video.play()
   if(id!==this.id)return
   const worker=this.worker=new Worker('./tracker.mjs',{type:'module'})
   worker.onerror=e=>fail(e.message||'Worker エラー')
   const watchdog=ms=>{
    clearTimeout(this.timeout)
    this.timeout=setTimeout(()=>fail('推論・映像更新が停止しました'),ms)
   }
   watchdog(12000)
   let last=-Infinity,busy=false,prev=0,pending=null
   this.frames=this.dropped=this.total=0
   worker.onmessage=({data})=>{
    if(id!==this.id)return
    watchdog(data.ready?12000:3500)
    if(data.error)return fail(data.error)
    if(data.ready){this.ready=true;this.onReady?.();return}
    busy=false
    this.onFrame(data)
    if(pending&&id===this.id)submit()
   }
   worker.postMessage({delegate:c.delegate,count:c.count})
   const tick=(t,meta)=>{
    if(id!==this.id)return
    this.callback=video.requestVideoFrameCallback(tick)
    this.frames++;this.total++
    if(prev)this.dropped+=Math.max(0,meta.presentedFrames-prev-1)
    prev=meta.presentedFrames
    if(!this.ready)return
    if(pending)this.dropped++
    pending={time:t,frame:Date.now()}
    if(!busy)submit()
   }
   const submit=async()=>{
    const {time,frame}=pending
    pending=null
    const interval=1000/c.hz
    if(time<last-3){this.dropped++;return}
    busy=true;last=(time-last>interval?time:last)+interval
    try{
     const start=performance.now()
     const w=Math.min(video.videoWidth,c.infer)
     const image=await createImageBitmap(video,w===video.videoWidth?{}:{resizeWidth:w,resizeHeight:Math.round(w*video.videoHeight/video.videoWidth),resizeQuality:'low'})
     this.transfer=performance.now()-start
     if(id!==this.id){image.close();return}
     worker.postMessage({image,time,frame},[image])
    }catch(e){fail(e.message)}
   }
   this.callback=video.requestVideoFrameCallback(tick)
  }catch(e){
   fail(({NotAllowedError:'カメラ権限を許可してください',NotReadableError:'カメラ使用中または起動失敗',NotFoundError:'カメラがありません',OverconstrainedError:'選択したカメラを確認してください'})[e.name]||e.message)
  }
 }
}
