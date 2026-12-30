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
    Action<LiveView> Exercise;
    static void AssertFix(bool ok,string detail){if(!ok)throw new Exception(detail);}
    void CheckHeader(string path){
        PerformLayout();
        var menu=homeButton.RectangleToScreen(homeButton.ClientRectangle);
        var label=titleLabel.RectangleToScreen(titleLabel.ClientRectangle);
        var canvas=body.RectangleToScreen(body.ClientRectangle);
        var text=TextRenderer.MeasureText(homeButton.Text,homeButton.Font);
        AssertFix(homeButton.Visible&&RectangleToScreen(ClientRectangle).Contains(menu)&&
            !menu.IntersectsWith(label)&&!menu.IntersectsWith(canvas)&&menu.Width>=text.Width+6&&menu.Height>=text.Height+4,
            "header "+path+" "+menu+" "+label+" "+canvas);
        if(path!=null)Snap(this,path);
    }
    static async Task ScreenScale(string root,int pct){
        using(var home=new StudioHome(pct/100f)){
            home.Testing=true;home.Show();home.CreatePage(false);home.path.Text="";
            await Task.Delay(80);
            home.CheckHeader(root+"/create"+pct);
            home.WindowState=FormWindowState.Maximized;await Task.Delay(80);home.CheckHeader(null);
            home.WindowState=FormWindowState.Normal;home.Size=new Size(650,460);await Task.Delay(80);
            home.CheckHeader(root+"/small"+pct);
            home.body.AutoScrollPosition=new Point(2000,2000);
            home.CheckHeader(null);
            if(pct!=100)return;
            home.Home();home.Sample();
            for(int i=0;i<600&&(home.busy!=null||home.first==null);i++)await Task.Delay(50);
            await Task.Delay(1200);
            AssertFix(home.first!=null&&home.pool.Count==home.roots.Length,"sample");
            home.CheckHeader(root+"/done-small"+pct);
            home.ClientSize=new Size(home.Px(900),home.Px(650));
            await Task.Delay(80);home.CheckHeader(root+"/done"+pct);
            home.WindowState=FormWindowState.Maximized;await Task.Delay(80);home.CheckHeader(null);
            home.WindowState=FormWindowState.Normal;await Task.Delay(80);home.CheckHeader(null);
            File.AppendAllText(root+"/check.txt","DPI equivalent "+pct+" OK\n");
            home.CreatePage(false);home.quality.SelectedIndex=6;home.columns.Value=300;
            Snap(home,root+"/custom");
            home.quality.SelectedIndex=5;AssertFix(home.columns.Value==300,"preset");home.body.Controls.OfType<Button>().Single(b=>b.Text=="モザイクを作成する").PerformClick();
            while(home.busy!=null)await Task.Delay(100);
            await Task.Delay(1200);
            AssertFix(home.first.Map.X==300,"300");await home.CloseTests(root);
            home.Close();
        }
    }
    async Task CloseTests(string root){
        string[] cases={"still","manual","auto","generating","prefetch","hidden","full","deep","menu","restore","reopen","auto-menu"};
        foreach(string test in cases){
            Exception failed=null;bool called=false;
            Exercise=async v=>{
                called=true;
                try{await v.Case(test,root);}
                catch(Exception ex){failed=ex;}
                finally{v.Close();}
            };
            View(test=="auto"||test=="auto-menu");
            if(failed!=null)throw failed;
            AssertFix(called&&first.Preview.Width>0&&preview.Image==first.Preview&&first.Map==engine.P.Visits[engine.P.Current].Map,"ownership "+test);
            await Task.Delay(80);
            CheckHeader(test=="deep"?root+"/returned":null);
            File.AppendAllText(root+"/check.txt",test+" OK visits="+engine.P.Visits.Count+" current="+engine.P.Current+"\n");
        }
        var current=first.Map;
        await Task.Run(()=>engine.Export(current,8,root+"/after.png",false,false,CancellationToken.None,n=>{}));
        using(var img=Image.FromFile(root+"/after.png"))AssertFix(img.Width==current.X*8&&img.Height==current.Y*8,"saved");
        File.AppendAllText(root+"/check.txt","after close PNG OK\n");
    }
    public static void CheckFix(string root){
        using(var host=new Form{ShowInTaskbar=false,Opacity=0}){
            host.Shown+=async delegate{
                try{
                    foreach(int pct in new[]{100,125,150})await ScreenScale(root,pct);
                    File.AppendAllText(root+"/check.txt","PASS\n");
                }catch(Exception ex){File.WriteAllText(root+"/fail.txt",ex.ToString());}
                finally{host.Close();}
            };
            Application.Run(host);
        }
    }
}
partial class LiveView {
    void TestKey(Control focus,Keys key){
        focus.Focus();
        Message m=Message.Create(focus.Handle,0x100,(IntPtr)(int)key,IntPtr.Zero);
        if(!focus.PreProcessMessage(ref m))throw new Exception("shortcut "+key+" "+focus);
    }
    internal async Task Case(string test,string root){
        await Task.Delay(60);
        var center=new Point(Width/2,Height/2);
        if(test=="menu"){
            Size=new Size(740,480);
            await Task.Delay(60);
            if(panel.Controls.Cast<Control>().Any(c=>!panel.ClientRectangle.Contains(c.Bounds)))throw new Exception("wrapped toolbar");
            ClientSize=new Size(1152,720);
        }
        if(test=="manual")WheelAt(center,120);
        if(test=="generating"||test=="prefetch"){
            SelectTile(11,test=="generating");
            if(pending==null)throw new Exception("no request");
        }
        if(test=="full")Full();
        var hide=panel.Controls.OfType<Button>().Single(b=>b.Text.Contains("隠す"));
        if(test=="hidden")hide.PerformClick();
        if(test=="restore"){Jump(0);return;}
        if(test=="deep"){
            speed.Value=5;
            for(int j=0;j<2;j++){
                int old=project.Current;SelectTile(3+j,true);
                for(int i=0;i<1200&&project.Current==old;i++)await Task.Delay(35);
                if(project.Current==old)throw new Exception("depth "+notice);
            }
        }
        if(test=="menu"||test=="auto-menu"){
            if(!automatic)WheelAt(center,120);
            int current=project.Current,count=project.Visits.Count;
            float zoom=Here.Zoom;bool playing=automatic;
            foreach(bool full in new[]{false,true}){
                if(full)Full();
                await Task.Delay(65);
                if(panel.Controls.Cast<Control>().Any(c=>!panel.ClientRectangle.Contains(c.Bounds)))throw new Exception("toolbar");
                hide.PerformClick();
                if(panel.Visible||!restore.Visible)throw new Exception("hide");
                if(!full&&!automatic)Shot(root+"/hidden");
                if(full&&!automatic)Shot(root+"/full-hidden");
                TestKey(this,Keys.H);
                if(!panel.Visible)throw new Exception("H");
                TestKey(mode,Keys.H);
                if(!restore.Visible)throw new Exception("combo H");
                TestKey(restore,Keys.Escape);
                if(!panel.Visible||full!=(FormBorderStyle==FormBorderStyle.None))throw new Exception("Esc");
                for(int j=0;j<4;j++){hide.PerformClick();restore.PerformClick();}
                if(!panel.Visible||restore.Visible||project.Current!=current||project.Visits.Count!=count||
                    Here.Zoom!=zoom||automatic!=playing||paused)throw new Exception("state");
                if(!full&&!automatic)Shot(root+"/restored");
            }
        }
    }
    void Shot(string file){
        using(var b=new Bitmap(Width,Height)){
            DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save(file+".png",ImageFormat.Png);
        }
    }
}
#endif