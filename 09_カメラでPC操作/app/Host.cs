using System;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.StaticFiles;
using Screen=System.Windows.Forms.Screen;

public class Host {
 public static long Now=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
 public readonly Safety Gate;
 readonly string token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
 readonly string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MotionLab","config.json");
 public string Url=>origin+"/#"+token;
 string origin="";
 int busy;
 public bool Connected=>busy!=0;
 public string Last="";
 public Host(IMouse mouse,string? config=null){
  if(config!=null)file=config;
  Gate=new(mouse,()=>Screen.AllScreens.Select(s=>s.Bounds).ToArray(),s=>Last=s);
 }
 public async Task<WebApplication> Start(){
  var b=WebApplication.CreateBuilder(new WebApplicationOptions{ContentRootPath=AppContext.BaseDirectory,WebRootPath="web"});
  b.Logging.ClearProviders();
  b.WebHost.ConfigureKestrel(o=>o.Listen(System.Net.IPAddress.Loopback,0));
  var app=b.Build();
  app.Use(async(ctx,next)=>{
   if("http://"+ctx.Request.Host.Value!=origin){ctx.Response.StatusCode=403;return;}
   ctx.Response.Headers["Content-Security-Policy"]="default-src 'self'; frame-ancestors 'none'; script-src 'self' 'wasm-unsafe-eval'; connect-src 'self' "+origin.Replace("http:","ws:")+"; worker-src 'self' blob:; style-src 'self' 'unsafe-inline'";
   ctx.Response.Headers["Cache-Control"]="no-store";
   ctx.Response.Headers["Content-Security-Policy"]+="; img-src 'self' data:";
   if(ctx.Request.Path=="/")ctx.Request.Path="/index.html";
   await next();
  });
  var types=new FileExtensionContentTypeProvider();
  types.Mappings[".task"]="application/octet-stream";
  types.Mappings[".mjs"]="text/javascript";
  app.UseStaticFiles(new StaticFileOptions{ContentTypeProvider=types});
  app.UseWebSockets();
  app.MapGet("/ws",Socket);
  await app.StartAsync();
  origin=app.Urls.Single();
  return app;
 }
 static readonly JsonSerializerOptions json=new(JsonSerializerDefaults.Web);
 async Task Socket(HttpContext c){
  if(!c.WebSockets.IsWebSocketRequest || c.Request.Headers.Origin!=origin ||
    c.Request.Headers["Sec-WebSocket-Protocol"]!=token || Interlocked.CompareExchange(ref busy,1,0)!=0){
   c.Response.StatusCode=403;return;
  }
  try{
   using var ws=await c.WebSockets.AcceptWebSocketAsync(token);
   string session=Guid.NewGuid().ToString("N");
   long seq=0,window=Now, sent=0;int count=0;
   var proc=Process.GetCurrentProcess();
   var cpuStart=proc.TotalProcessorTime;long sample=Now; double cpu=0;
   async Task Send(object data){
    using var timeout=new CancellationTokenSource(500);
    await ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(data,json),WebSocketMessageType.Text,true,timeout.Token);
   }
   await Send(new{v=1,session,seq=sent,time=Now,monitors=Screen.AllScreens.Select(s=>s.DeviceName+" "+s.Bounds.Width+"×"+s.Bounds.Height),
    settings=File.Exists(file)?File.ReadAllText(file):""});
   byte[] buf=new byte[65536];
   while(true){
    using var timeout=new CancellationTokenSource(3000);
    var r=await ws.ReceiveAsync(buf,timeout.Token);
    if(r.MessageType!=WebSocketMessageType.Text || !r.EndOfMessage)break;
    var p=JsonSerializer.Deserialize<Packet>(buf.AsSpan(0,r.Count),json)!;
    long now=Now;
    if(now-window>=1000){window=now;count=0;}
    if(++count>85 || p.V!=1 || p.Session!=session || p.Seq!=++seq || p.Time<now-300 || p.Time>now+50)break;
    if(p.Type=="settings"){
     lock(Gate)Gate.Stop("設定変更");
     using var doc=JsonDocument.Parse(p.Settings!);
     if(doc.RootElement.ValueKind!=JsonValueKind.Object)break;
     Directory.CreateDirectory(Path.GetDirectoryName(file)!);
     File.WriteAllText(file+".tmp",p.Settings);
     File.Move(file+".tmp",file,true);
    }
    if(now-sample>=1000){
     proc.Refresh();var t=proc.TotalProcessorTime;
     cpu=(t-cpuStart).TotalMilliseconds*100/(now-sample)/Environment.ProcessorCount;
     cpuStart=t;sample=now;
    }
    object ack;
    lock(Gate){
     var start=Stopwatch.GetTimestamp();
     if(p.Type!="settings") Gate.Accept(p,Now);
     ack=new{v=1,session,seq=++sent,time=Now,echo=p.Time,active=Gate.Active,state=Gate.State,last=Last,
      executions=Gate.Executions,executed=Gate.Executed,ms=Stopwatch.GetElapsedTime(start).TotalMilliseconds,inputMs=Gate.InputMs,cpu,mb=proc.WorkingSet64/1048576};
    }
    await Send(ack);
   }
  }catch(Exception ex){Last=ex.Message;}
  finally{lock(Gate){Gate.Accept(new Packet(1,"",0,Now,"labExit"),Now);Gate.Stop("通信切断");}Interlocked.Exchange(ref busy,0);}
 }
}
