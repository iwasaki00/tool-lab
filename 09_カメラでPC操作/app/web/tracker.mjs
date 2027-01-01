import {FilesetResolver,HandLandmarker} from './vendor/vision_bundle.mjs'
let model
onmessage=async({data})=>{
 try{
  if(data.delegate){
   const files=await FilesetResolver.forVisionTasks('/vendor',true)
   if(data.delegate==='GPU'&&!new OffscreenCanvas(1,1).getContext('webgl2'))throw Error('Worker で WebGL2 を利用できません')
   model=await HandLandmarker.createFromOptions(files,{baseOptions:{modelAssetPath:'/vendor/hand.task',delegate:data.delegate},runningMode:'VIDEO',numHands:data.count})
   postMessage({ready:true})
  }else{
   const start=performance.now()
   const {landmarks,handedness}=model.detectForVideo(data.image,data.time)
   postMessage({landmarks,handedness,ms:performance.now()-start,frame:data.frame})
  }
 }catch(e){postMessage({error:String(e)})}
 finally{data.image?.close()}
}
