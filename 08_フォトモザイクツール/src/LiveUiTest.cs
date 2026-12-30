using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

#if LAB8
partial class StudioHome {
    static void Snap(Form f,string path){
        using(var b=new Bitmap(f.Width,f.Height)){
            f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save(path+".png",ImageFormat.Png);
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr GetLastActivePopup(IntPtr hwnd);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr hwnd,out Rectangle rect);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
    void PickerTest(string root,string dir){
        using(var capture=new System.Windows.Forms.Timer{Interval=1750})
        using(var picker=new StudioFolder{Description="素材写真のフォルダを追加",SelectedPath=dir}){
            int calls=0;
            capture.Tick+=delegate{
                var h=GetLastActivePopup(Handle);
                if(h==Handle||h==IntPtr.Zero)return;
                Rectangle bounds;
                if(GetWindowRect(h,out bounds)&&calls==0){
                    using(var shot=new Bitmap(bounds.Width-bounds.X,bounds.Height-bounds.Y))
                    using(var g=Graphics.FromImage(shot)){
                        var dc=g.GetHdc();PrintWindow(h,dc,2);g.ReleaseHdc(dc);
                        shot.Save(root+"/folder.png",ImageFormat.Png);
                    }
                }
                if(calls++==0)PostMessage(h,273,new IntPtr(1),IntPtr.Zero);else PostMessage(h,16,IntPtr.Zero,IntPtr.Zero);
            };
            capture.Start();var answer=picker.ShowDialog(this);
            File.WriteAllText(root+"/picker.txt",answer+" "+(dir==picker.SelectedPath));
        }
    }
    public static void Screens(string root){
        using(var home=new StudioHome()){
            home.Testing=true;home.Shown+=async delegate{
                try{
                    Snap(home,root+"/menu");
                    var old=Disk.Read<Project>("lab/legacy4/test.pml");
                    string dir=Path.GetDirectoryName(old.Files[0]);
                    home.CreatePage(false);home.PickerTest(root,dir);
                    home.path.Text=dir;home.AddFolders(new[]{dir});
                    while(home.busy!=null)await Task.Delay(100);
                    home.SetGoal(old.Target);Snap(home,root+"/create");
                    home.quality.SelectedIndex=3;Snap(home,root+"/advanced");
                    home.Home();home.Sample();
                    for(int i=0;i<600&&home.first==null;i++)await Task.Delay(100);
                    await Task.Delay(1200);Snap(home,root+"/done");
                    using(var d=new StudioExport(home.engine,home.first.Map)){
                        d.Show(home);Snap(d,root+"/save");d.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<ComboBox>().Last().SelectedIndex=1;Snap(d,root+"/jpeg");d.Close();
                    }
                    using(var w=new MainWindow()){w.Show(home);Snap(w,root+"/legacy");w.Close();}
                    using(var v=new LiveView(home.engine,home.first,false)){
                        v.Show(home);Snap(v,root+"/view");
                        await v.NavigationTest(root);
                        v.Close();
                    }
                    File.WriteAllText(root+"/screens-ok.txt","OK");
                }catch(Exception ex){File.WriteAllText(root+"/ui-error.txt",ex.ToString());}
                finally{home.Close();}
            };
            Application.Run(home);
        }
    }
}
partial class LiveView {
    public async Task NavigationTest(string root){
        var m=Here.Map;
        WheelAt(new Point(500,300),360);float zoom=Here.Zoom,u=Here.U;
        if(zoom<=1)throw new Exception("zoom");
        SelectTile(3,true);await Task.Delay(25);Stop();SelectTile(5,true);
        for(int i=0;i<200&&project.Current==0;i++)await Task.Delay(100);
        if(Here.Map.Target!=m.Tiles[5])throw new Exception("selection "+notice);
        Full();await Task.Delay(150);Full();
        Back();while(loading)await Task.Delay(50);
        if(Here.Map!=m||Here.Zoom!=zoom||Here.U!=u)throw new Exception("reverse");
        File.WriteAllText(root+"/reverse.txt",Stats());
    }
}
#endif