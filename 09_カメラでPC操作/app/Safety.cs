using System;
using System.Drawing;
using System.Runtime.InteropServices;

public record Packet(int V,string Session,long Seq,long Time,string Type,string? Action=null,
 double X=0,double Y=0,long Frame=0,double Score=0,int Monitor=0,string? Settings=null);

public interface IMouse {
 Point Position();
 bool Move(int x,int y);
 bool Button(uint flags,int data=0);
}
public class WindowsMouse : IMouse {
 [StructLayout(LayoutKind.Sequential)]
 struct Input { public uint type; public int x,y,data; public uint flags,time; public nuint extra; }
 [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint n,Input[] inputs,int size);
 [DllImport("user32.dll",SetLastError=true)] static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
 public Point Position()=>GetCursorPos(out var p)?p:throw new InvalidOperationException("カーソル取得失敗");
 public bool Move(int x,int y)=>SetCursorPos(x,y);
 public bool Button(uint flags,int data=0)=>SendInput(1,[new(){flags=flags,data=data}],Marshal.SizeOf<Input>())==1;
}

// All calls serialized by the host. No replay queue, including across re-arming.
public class Safety(IMouse mouse, Func<Rectangle[]> screens,Action<string> log) {
 public bool Active {get;private set;}
 public bool Lab {get;private set;}
 public double InputMs {get;private set;}
 public long Executions {get;private set;}
 public string? Executed {get;private set;}
 public bool Held {get;private set;}
 public string State {get;private set;}="停止中";
 long beat,frame,lastCapture,armed,move,click,wheel;
 int monitor;
 Rectangle bounds;
 public void Stop(string why){
  if(Active || State!=why) log(why);
  Active=false; State=why; frame=0;
  Release();
 }
 void Release(){
  if(!Held)return;
  if(mouse.Button(upFlag)) Held=false;
  else { State="解放失敗・再試行中"; log(State+" "+Marshal.GetLastWin32Error()); }
 }
 uint upFlag=4;
 public void Check(long now){
  if(!Active && Held)Release();
  if(Active && (now-beat>650 || now-frame>300 || now<frame || now<beat)) Stop("通信・認識タイムアウト");
 }
 public bool Ready(long now)=>!Lab && !Held && !Active && frame>0 && now-frame is >=0 and <200 && now-beat is >=0 and <500;
 public void Arm(long now,bool hotkey){
  if(hotkey && Ready(now)){Active=true; armed=now; State="Windows 操作中"; log(State);}
 }
 public void Accept(Packet p,long now){
  Check(now);
  if(p.Type=="beat"){beat=now;return;}
  if(p.Type is "labEnter" or "labExit"){Lab=p.Type=="labEnter";Stop(Lab?"LAB 入力禁止":"停止中");return;}
  if(Lab){if(p.Type=="stop")Stop("LAB 入力禁止");else if(Held)Release();return;}
  if(p.Type=="stop"){Stop("停止中");return;}
  var displays=screens();
  if(p.Type!="frame" || now-p.Frame is <0 or >220 || p.Frame<=lastCapture ||
    !double.IsFinite(p.Score)|| p.Score is <.65 or >1 || !double.IsFinite(p.X)||!double.IsFinite(p.Y)||
    Math.Abs(p.X)>1 || Math.Abs(p.Y)>1 || p.Monitor<0 || p.Monitor>=displays.Length ||
    p.Action is not ("idle" or "abs" or "rel" or "left" or "right" or "down" or "up" or "vertical" or "horizontal")){
   Stop("認識データ無効");return;
  }
  lastCapture=p.Frame;
  if(Active && (p.Monitor!=monitor || displays[monitor]!=bounds)){Stop("画面変更");return;}
  monitor=p.Monitor; bounds=displays[monitor]; frame=p.Frame;
  if(!Active || p.Frame<=armed)return;
  bool ok=true;
  var start=System.Diagnostics.Stopwatch.GetTimestamp();
  switch(p.Action){
   case "rel":case "abs":
    if(now-move<17)return;
    move=now;
    var pos=mouse.Position();
    bool abs=p.Action=="abs";
    if(abs && (p.X<0||p.Y<0)){Stop("座標異常");return;}
    double dx=abs?bounds.Left+p.X*(bounds.Width-1)-pos.X:p.X*bounds.Width;
    double dy=abs?bounds.Top+p.Y*(bounds.Height-1)-pos.Y:p.Y*bounds.Height;
    double scale=Math.Max(1,Math.Sqrt(dx*dx+dy*dy)/85);
    ok=mouse.Move(pos.X+(int)Math.Round(dx/scale),pos.Y+(int)Math.Round(dy/scale));
    break;
   case "left":case "right":case "down":
    if(Held || now-click<140){Stop("押下頻度超過");return;}
    click=now;
    upFlag=p.Action=="right"?16u:4u;
    Held=ok=mouse.Button(upFlag/2);
    if(ok && p.Action!="down"){Release();ok=!Held;}
    break;
   case "up":Release();ok=!Held;break;
   case "vertical":case "horizontal":
    if(now-wheel<65 || Held)return;
    wheel=now;
    ok=mouse.Button(p.Action=="vertical"?2048u:4096u,120*Math.Sign(p.Y));break;
   default:return;
  }
  InputMs=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
  if(!ok) Stop("Windows 入力失敗 "+Marshal.GetLastWin32Error());
  else {Executions++;Executed=p.Action;log("Windows "+p.Action);}
 }
}
