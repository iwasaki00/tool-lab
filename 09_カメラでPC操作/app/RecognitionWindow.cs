using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

public sealed class RecognitionWindow : Window {
 readonly WebView2 view=new();
 readonly Host host;
 bool small;
 public CoreWebView2 Browser=>view.CoreWebView2;
 void Halt(string reason){ lock(host.Gate)host.Gate.Stop(reason); }
 public RecognitionWindow(Host source,bool hotkey=false){
  host=source;
  Title="Motion Control Lab   /   Tracking";
  Width=Math.Min(1360,SystemParameters.WorkArea.Width*.9);
  Height=Math.Min(960,SystemParameters.WorkArea.Height*.9);
  MinWidth=380;MinHeight=350;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;
  Background=new SolidColorBrush(Color.FromRgb(16,28,42));
  var dock=new DockPanel();
  var tools=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(5)};
  DockPanel.SetDock(tools,Dock.Top);dock.Children.Add(tools);
  Button Add(string title,Action run){
   var b=new Button{Content=title,Padding=new Thickness(10,5,10,5),Margin=new Thickness(3)};
   b.Click+=(_,_)=>run();tools.Children.Add(b);return b;
  }
  var pin=new CheckBox{Content="最前面",Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8)};
  pin.Click+=(_,_)=>Topmost=pin.IsChecked==true;tools.Children.Add(pin);
  var toggle=Add("小型 / 通常",async ()=>{
   if(Browser==null)return;
   small=!small;WindowState=WindowState.Normal;
   Width=small?440:Math.Min(1360,SystemParameters.WorkArea.Width*.9);
   Height=small?510:Math.Min(960,SystemParameters.WorkArea.Height*.9);
   try{await Browser.ExecuteScriptAsync("document.body.classList.toggle('mini',"+(small?"true":"false")+")");}
   catch{Halt("表示変更失敗");}
  });
  var permit=Add("実操作を許可",()=>{lock(host.Gate)host.Gate.Arm(Host.Now,hotkey);});
  permit.IsEnabled=false;
  var ui=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
  ui.Tick+=(_,_)=>{
   lock(host.Gate){
    permit.IsEnabled=hotkey&&WindowState!=WindowState.Minimized&&host.Gate.Ready(Host.Now);
    Title="Motion Control Lab   /   "+host.Gate.State;
   }
  };
  ui.Start();
  Add("緊急停止",()=>Halt("緊急停止")).Background=Brushes.LightSalmon;
  dock.Children.Add(view);Content=dock;
  StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized)Halt("最小化");};
  Closed+=(_,_)=>{ui.Stop();Halt("認識画面終了");view.Dispose();};
 }
 public async Task Open(){
  Show();
  var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MotionLab","WebView2");
  var env=await CoreWebView2Environment.CreateAsync(null,path);
  await view.EnsureCoreWebView2Async(env);
  var uri=new Uri(host.Url);
  Browser.Settings.AreDevToolsEnabled=false;
  Browser.Settings.IsWebMessageEnabled=false;
  Browser.Settings.AreDefaultContextMenusEnabled=false;
  Browser.NewWindowRequested+=(_,e)=>e.Handled=true;
  Browser.NavigationStarting+=(_,e)=>{
   Halt("画面遷移");
   if(!Uri.TryCreate(e.Uri,UriKind.Absolute,out var dest)||dest.GetLeftPart(UriPartial.Authority)!=uri.GetLeftPart(UriPartial.Authority))e.Cancel=true;
  };
  Browser.PermissionRequested+=(_,e)=>{
   e.SavesInProfile=false;
   if(e.PermissionKind!=CoreWebView2PermissionKind.Camera||new Uri(e.Uri).GetLeftPart(UriPartial.Authority)!=uri.GetLeftPart(UriPartial.Authority))
    e.State=CoreWebView2PermissionState.Deny;
   else e.State=CoreWebView2PermissionState.Default;
  };
  Browser.ProcessFailed+=(_,e)=>{
   Halt("WebView2 異常停止 "+e.ProcessFailedKind);
   Dispatcher.BeginInvoke(new Action(()=>{if(IsVisible)Close();}));
  };
  Browser.Navigate(host.Url);
 }
}
