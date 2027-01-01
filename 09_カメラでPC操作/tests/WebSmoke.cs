using System.IO;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;

static class WebSmoke {
 public static Task Run(Host host){
  var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
  var thread=new Thread(()=>{
   var dispatcher=Dispatcher.CurrentDispatcher;
   SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
   dispatcher.BeginInvoke(new Action(async ()=>{
    var w=new RecognitionWindow(host){ShowActivated=false,Width=1150,Height=850};
    try{
     await w.Open();
     for(int i=0;i<100&&!host.Connected;i++)await Task.Delay(100);
     if(!host.Connected)throw new Exception("WebSocket failed");
     var b=w.Browser;
     for(int n=0;n<100;n++){
      if(await b.ExecuteScriptAsync("document.getElementById('link')?.textContent==='● ローカル接続'")=="true")break;
      await Task.Delay(100);
     }
     Console.WriteLine(b.Environment.BrowserVersionString);
     Console.WriteLine(await b.ExecuteScriptAsync("""
      (()=>{
       const c=document.createElement('canvas');c.width=640;c.height=480
       const ctx=c.getContext('2d')
       setInterval(()=>{ctx.fillStyle='#153046';ctx.fillRect(0,0,640,480);ctx.fillStyle='#70dec9';ctx.fillRect(100,220,performance.now()/20%400,6)},33)
       navigator.mediaDevices.getUserMedia=async()=>c.captureStream(30)
       document.querySelector('#welcome [data-easy=free]').click()
       document.getElementById('power').click()
       return navigator.permissions!==undefined
      })()
      """));
     await Task.Delay(5500);
     async Task<string> Metrics()=>await b.ExecuteScriptAsync("['banner','rec','ms','link','status','reason','power'].map(k=>document.getElementById(k).textContent)");
     Console.WriteLine("WebView CPU "+await Metrics());
     Console.WriteLine("Has focus "+await b.ExecuteScriptAsync("document.hasFocus()"));
     if(await b.ExecuteScriptAsync("Number(document.getElementById('rec').textContent)>0")!="true")throw new Exception("No CPU frames");
     await b.ExecuteScriptAsync("""
       document.getElementById('power').click()
       window.testX=.5
       window.Worker=class {
        terminate(){}
        postMessage(data){
         if(data.delegate)return this.onmessage({data:{ready:true}})
         data.image.close()
         const p=(dx,dy)=>({x:window.testX+dx,y:.44+dy,z:0})
         const a=[p(-.075,.36),p(-.02,.31),p(.03,.24),p(.08,.17),p(.13,.10)]
         for(let i=0;i<4;i++)a.push(p(-i*.06,.21),p(-i*.06,.12),p(-i*.06,.06),p(-i*.06,0))
         this.onmessage({data:{frame:data.frame,ms:0,landmarks:[a],handedness:[[{categoryName:'Left',score:.98}]]}})
        }
       }
       document.getElementById('power').click()
     """);
     await Task.Delay(1400);
     const string cursor="document.getElementById('field').dataset.cursor";
     var first=await b.ExecuteScriptAsync(cursor);
     await b.ExecuteScriptAsync("window.testX=.62");
     await Task.Delay(700);
     var last=await b.ExecuteScriptAsync(cursor);
     Console.WriteLine("WebView cursor "+first+" -> "+last);
     if(first==last||first.Length<6||last.Length<6)throw new Exception("Cursor unchanged");
     using(var image=File.Create("docs/webview-021.png"))await b.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
     if(host.Gate.Active)throw new Exception("unexpected active");
     w.WindowState=System.Windows.WindowState.Minimized;
     await Task.Delay(300);
     Console.WriteLine("minimized "+host.Gate.State);
     done.SetResult();
    }catch(Exception e){done.TrySetException(e);}
    finally{w.Close();dispatcher.InvokeShutdown();}
   }));
   Dispatcher.Run();
  });
  thread.SetApartmentState(ApartmentState.STA);thread.Start();
  return done.Task.WaitAsync(TimeSpan.FromSeconds(60));
 }
}
