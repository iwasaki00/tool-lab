using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text.Json;
static void Test(bool ok,string name){
 if(!ok)throw new Exception(name);
 Console.WriteLine("PASS "+name);
}
var m=new Mock();
var g=new Safety(m,()=>[new Rectangle(-1920,0,1920,1080)],Console.WriteLine);
long t=10000;
void Msg(string a,long age=0,double x=.5){
 t+=40;
 g.Accept(new(1,"",1,t,"frame",a,x,.5,t-age,.9),t);
}
void Enable(){
 t+=700;g.Accept(new(1,"",1,t,"beat"),t);
 Msg("idle");g.Arm(t,true);
}
g.Arm(t,true);Test(!g.Active,"cold");
Enable();Msg("abs");Test(m.p.X<0,"negative monitor");
Msg("down");Test(g.Held,"down");g.Check(t+350);Test(!g.Active&&!g.Held&&m.flags.Last()==4,"stale release");
Msg("abs");Test(!g.Active,"no resume");
Enable();Msg("down");g.Stop("panic");Test(!g.Held&&!g.Active,"panic");
Enable();Msg("abs",400);Test(!g.Active,"old");
Enable();Msg("abs",0,double.NaN);Test(!g.Active,"nan");
Enable();for(int i=0;i<18;i++)Msg("idle");Test(!g.Active,"beat");
Enable();Msg("down");m.fail=true;g.Stop("disconnect");Test(g.Held,"failed release");m.fail=false;g.Check(t);Test(!g.Held,"retry");
g.Arm(t,false);Test(!g.Active,"no hotkey");

var host=new Host(m,Path.Combine(AppContext.BaseDirectory,args.Contains("bc")?"bc-settings.json":"test-settings.json"));
await using var app=await host.Start();
var uri=new Uri(host.Url);
var origin=uri.GetLeftPart(UriPartial.Authority);
if(args.Contains("easy")||args.Contains("bc")){
 if(args.Contains("bc")){
  Enable();Msg("down");g.Accept(new(1,"",1,t,"labEnter"),t);
  Test(g.Lab&&!g.Held&&!g.Active,"lab entry release");
  Enable();Msg("left");Test(!g.Active&&!g.Held,"lab lock");
 }
 var before=m.flags.Count;
 var pi=new ProcessStartInfo("node"){UseShellExecute=false};
 pi.ArgumentList.Add("tests/easy.cjs");pi.Environment["LAB_URL"]=host.Url;
 if(args.Contains("bc"))pi.Environment["BROWSER_TEST"]="1";
 using var p=Process.Start(pi);await p.WaitForExitAsync();Test(!host.Gate.Active&&m.flags.Count==before&&host.Gate.Executions==0,"no Windows events");Test(p.ExitCode==0,"browser scenario");
 await app.StopAsync();return;
}
if(args.Contains("demo")){
 var pi=new ProcessStartInfo("node"){UseShellExecute=false};
 pi.ArgumentList.Add("tests/browser.cjs");pi.Environment["LAB_URL"]=host.Url;pi.Environment["DEMO"]="1";
 using var p=Process.Start(pi);await p.WaitForExitAsync();Test(p.ExitCode==0,"demo");
 await app.StopAsync();return;
}
if(args.Contains("webview")){
 await WebSmoke.Run(host);
 await app.StopAsync();
 return;
}
var target=new Uri(origin.Replace("http:","ws:")+"/ws");
async Task<ClientWebSocket> Connect(string token,string site){
 var client=new ClientWebSocket();
 client.Options.AddSubProtocol(token);
 client.Options.SetRequestHeader("Origin",site);
 await client.ConnectAsync(target,default);
 return client;
}
foreach(var (key,site) in new[]{("bad",origin),(uri.Fragment[1..],"https://example.org")}){
 try{using var unauthorized=await Connect(key,site);throw new Exception();}
 catch(WebSocketException){Test(true,"reject auth/origin");}
}
using(var client=await Connect(uri.Fragment[1..],origin)){
 var buff=new byte[8192];
 var hello=await client.ReceiveAsync(buff,default);
 var session=JsonDocument.Parse(buff.AsMemory(0,hello.Count)).RootElement.GetProperty("session").GetString();
 async Task Emit(int seq,string type,string action){
  var t=Host.Now;
  await client.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new Packet(1,session,seq,t,type,action,.5,.5,t,.95)),WebSocketMessageType.Text,true,default);
  await client.ReceiveAsync(buff,default);
 }
 await Emit(1,"beat","idle");await Emit(2,"frame","idle");
 lock(host.Gate)host.Gate.Arm(Host.Now,true);
 await Task.Delay(25);
 await Emit(3,"frame","down");
 Test(host.Gate.Held,"authenticated mock drag");
 client.Abort();
 await Task.Delay(180);
 Test(!host.Gate.Active&&!host.Gate.Held,"socket disconnect release");
}
using(var client=await Connect(uri.Fragment[1..],origin)){
 byte[] data=new byte[8192];
 var hello=await client.ReceiveAsync(data,default);
 var session=JsonDocument.Parse(data.AsMemory(0,hello.Count)).RootElement.GetProperty("session").GetString();
 for(int i=1;i<=90;i++){
  try{
   await client.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new Packet(1,session,i,Host.Now,"beat")),WebSocketMessageType.Text,true,default);
   var ack=await client.ReceiveAsync(data,default);
   if(ack.MessageType==WebSocketMessageType.Close)break;
  }catch(WebSocketException){break;}
 }
 Test(client.State!=WebSocketState.Open,"load cutoff");
}
await Task.Delay(150);
if(args.Contains("browser")){
 var pi=new ProcessStartInfo("node"){UseShellExecute=false};
 pi.ArgumentList.Add("tests/browser.cjs");pi.Environment["LAB_URL"]=host.Url;
 using var p=Process.Start(pi);await p.WaitForExitAsync();Test(p.ExitCode==0,"Edge");
}
await app.StopAsync();

class Mock:IMouse{
 public Point p=new(0,540);
 public bool fail;
 public List<uint> flags=new();
 public Point Position()=>p;
 public bool Move(int x,int y){p=new(x,y);return true;}
 public bool Button(uint f,int data=0){flags.Add(f);return !fail;}
}
