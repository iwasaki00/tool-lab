using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

class Program {
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint vk);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
 [STAThread]static void Main(string[] args){
  var app=new Application();
  var host=new Host(new WindowsMouse());
  var gate=host.Gate;
  var server=host.Start().GetAwaiter().GetResult();
  var panel=new StackPanel{Margin=new Thickness(22)};
  var w=new Window{Title="Motion Control Lab   /   0.2.1",Width=420,SizeToContent=SizeToContent.Height,
   ResizeMode=ResizeMode.CanMinimize,Background=new SolidColorBrush(Color.FromRgb(16,28,42)),Content=panel,WindowStartupLocation=WindowStartupLocation.CenterScreen};
  TextBlock Label(string text,int size){
   var t=new TextBlock{Text=text,FontSize=size,Foreground=Brushes.White,Margin=new Thickness(0,5,0,9),TextWrapping=TextWrapping.Wrap};
   panel.Children.Add(t);return t;
  }
  Button Add(string text,Brush bg,Action action){
   var btn=new Button{Content=text,Background=bg,Foreground=Brushes.Black,BorderThickness=new Thickness(0),Height=44,FontSize=15,Margin=new Thickness(0,5,0,5)};
   btn.Click+=(_,_)=>action();panel.Children.Add(btn);return btn;
  }
  void Stop(string reason){lock(gate)gate.Stop(reason);}
  var hwnd=new WindowInteropHelper(w).EnsureHandle();
  HwndSource.FromHwnd(hwnd).AddHook((IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled)=>{
   if(msg==0x312 && wp==1){Stop("緊急停止");handled=true;}
   if(msg is 0x11 or 0x218 or 0x7e)Stop("環境変更");
   return IntPtr.Zero;
  });
  bool key=RegisterHotKey(hwnd,1,0x4003,0x7a);
  SystemEvents.SessionSwitch+=(_,_)=>Stop("セッション変更");
  SystemEvents.PowerModeChanged+=(_,_)=>Stop("電源状態変更");
  Label("MOTION   /   CONTROL LAB",20).Foreground=Brushes.Aquamarine;
  var status=Label("未接続   /   停止中",17);
  RecognitionWindow? panelWindow=null;
  async void OpenPanel(){
   if(panelWindow!=null){panelWindow.WindowState=WindowState.Normal;panelWindow.Activate();return;}
   if(host.Connected){MessageBox.Show(w,"先にブラウザー側の認識画面を閉じてください。");return;}
   var window=new RecognitionWindow(host,key){Owner=w};
   panelWindow=window;
   window.Closed+=(_,_)=>panelWindow=null;
   try{await window.Open();}
   catch(Exception ex){
    Stop("WebView2 初期化失敗");
    if(window.IsVisible)window.Close();
    MessageBox.Show(w,ex.Message+"\n外部ブラウザーをご利用ください。");
   }
  }
  Add("01     アプリ内で認識画面を開く",Brushes.WhiteSmoke,OpenPanel);
  Add("外部ブラウザーで開く",Brushes.LightSteelBlue,()=>{
   if(host.Connected||panelWindow!=null){MessageBox.Show(w,"先に認識画面を閉じてください。");return;}
   Stop("認識画面を開きました");
   Process.Start(new ProcessStartInfo(host.Url){UseShellExecute=true});
  });
  Label("初めての方は認識画面で「はじめて使う」を選択。練習に Windows 操作の許可は不要です。",13);
  var arm=Add("02     Windows 操作を許可",Brushes.Aquamarine,()=>{lock(gate)gate.Arm(Host.Now,key);});
  Add("緊急停止     Ctrl + Alt + F11",Brushes.LightSalmon,()=>Stop("緊急停止"));
  arm.IsEnabled=false;
  var info=Label(key?"実操作は無効です":"緊急キー登録失敗 ・ 実操作禁止",13);
  using var timer=new System.Threading.Timer(_=>{lock(gate)gate.Check(Host.Now);},null,0,40);
  var ui=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
  ui.Tick+=(_,_)=>{
   lock(gate){
    arm.IsEnabled=key && gate.Ready(Host.Now);
    status.Text=(host.Connected?"接続中   /   ":"未接続   /   ")+gate.State;
    status.Foreground=gate.Active||gate.Held?Brushes.LightSalmon:Brushes.White;
    info.Text=key?host.Last:"緊急キー登録失敗 ・ 実操作禁止";
   }
  };
  ui.Start();
  w.Closing+=(_,e)=>{lock(gate){gate.Stop("終了");e.Cancel=gate.Held;}};
  if(Array.IndexOf(args,"--smoke")>=0){
   w.ShowActivated=false;
   w.ContentRendered+=(_,_)=>{
    var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)w.ActualWidth,(int)w.ActualHeight,96,96,PixelFormats.Pbgra32);
    bmp.Render(w);
    var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
    png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
    using(var output=System.IO.File.Create("docs/windows.png"))png.Save(output);
    w.Close();
   };
  }
  else w.Loaded+=(_,_)=>OpenPanel();
  app.Run(w);
  UnregisterHotKey(hwnd,1);
  server.Lifetime.StopApplication();
 }
}
