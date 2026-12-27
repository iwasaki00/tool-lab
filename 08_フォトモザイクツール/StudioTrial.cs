using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Diagnostics;
using System.Text;

static class StudioTrial {
    static CancellationToken ct=CancellationToken.None;
    static void Assert(bool ok,string text){if(!ok)throw new Exception(text);File.AppendAllText("evidence6/tests.txt",text+" OK\r\n");}
    public static int Run(string mode){
        Directory.CreateDirectory("evidence6");
        try{
            if(mode=="bench"){
                foreach(var name in new[]{"flowers","mass"}){
                    using(var b=new PhotoBank("lab/v5/"+name)){
                        var photos=b.Available().Select(r=>r.P).ToList();
                        foreach(var p in photos)p.IndexRoot=Path.GetFullPath("lab/v6/"+name);
                        var o=new Settings{Candidates=64};
                        for(int i=0;i<4;i++){
                            var sw=Stopwatch.StartNew();var index=new PhotoSearch(photos,o);
                            double ms=sw.Elapsed.TotalMilliseconds;
                            var f=Directory.GetFiles(photos[0].IndexRoot+"/index6","*.kd").First();
                            File.AppendAllText("evidence6/index.csv",BankTrial.Csv(name,i,index.Restored,ms,new FileInfo(f).Length)+"\r\n");
                            if(i==1)File.WriteAllBytes(f,new byte[7]);
                            if(i>=1)Assert(index.Restored==(i!=2),name+" index "+i);
                        }
                        bool hit;var t=name=="mass"?photos.Last():Images.Analyze(Path.Combine("lab/v4-photos/flower_photos",File.ReadAllLines("evidence5/CREDITS.txt")[5].Split(' ')[0]),new Settings(),ct,out hit,"lab/v6/target");
                        Compare(photos,t,"evidence6/"+name,ct);
                    }
                }
            }else TestWorld(mode);
            return 0;
        }catch(Exception ex){File.WriteAllText("evidence6/error.txt",ex.ToString());return 1;}
    }
    public static void Compare(List<Photo> photos,Photo target,string prefix,CancellationToken token){
        var rows=new List<string>{"mode,searchMs,totalMs,rmse,ssim,texture,edge,used,max,meanTint,peakMiB,distribution"};
        double texture=1,edge=1;
        foreach(string mode in "0 25 35 50 75 100 auto HSL Lab texture adaptive K256 dynamic full BALANCED ADAPTIVE STUDIO".Split(' ')){
            int tint;bool fixedTint=int.TryParse(mode,out tint);
            int effect=Array.IndexOf(new[]{"HSL","Lab","texture","adaptive"},mode)+1;
            var o=new Settings{Columns=32,Rows=24,Pixels=24,Strict=true,Tint=fixedTint?tint:35,Correction=effect,AutoTint=effect==4||mode=="auto",
                Dynamic=mode=="dynamic",Candidates=mode=="full"?0:mode=="K256"?256:64,Policy=PhotoSearch.Policies.Contains(mode)?mode:"QUALITY"};
            using(var r=Engine.Make(target,photos,o,"comparison",token,v=>{}))
            using(var a=Images.Scale(r.Canvas,128,96,o,true))
            using(var goal=Images.Load(target,128,96,o,true,token)){
                double t=FlowerTrial.Texture(r.Canvas),e=0;
                for(int y=1;y<r.Canvas.Height;y+=2)for(int x=1;x<r.Canvas.Width;x+=2){
                    var p=r.Canvas.GetPixel(x,y);e+=Math.Abs(p.GetBrightness()-r.Canvas.GetPixel(x-1,y).GetBrightness())+Math.Abs(p.GetBrightness()-r.Canvas.GetPixel(x,y-1).GetBrightness());
                }
                if(mode=="0"){texture=t;edge=e;}
                rows.Add(BankTrial.Csv(mode,r.SearchMs,r.Milliseconds,r.Error,FlowerTrial.Similarity(goal,a),t/texture,e/edge,r.Used,r.Map.Cells.GroupBy(c=>c.MaterialId).Max(g=>g.Count()),r.Map.Cells.Average(c=>c.TintPercent),Process.GetCurrentProcess().PeakWorkingSet64/1048576d,string.Join(" ",r.Distribution.Select(k=>k.Key+":"+k.Value))));
                if(prefix.StartsWith("evidence6/"))r.Canvas.Save(prefix+"-"+mode+".png",ImageFormat.Png);
            }
        }
        File.WriteAllLines(prefix+".csv",rows);
    }
    static void TestWorld(string mode){
        using(var b=new PhotoBank("lab/v6/demo")){
            if(mode=="screens"){ScreenTest(b);return;}
            b.Register(Path.GetFullPath("lab/v5/scale/1"),false);b.Scan(ct,(s,n)=>{});
            var world=new BankWorld{Name="STUDIO • 10",Count=10,Strategy=1};
            world.Options.Pixels=32;world.Options.Correction=4;world.Options.Dynamic=true;world.Options.Policy="STUDIO";
            world.Init(b,new string[0]);world.Generate(b,ct,(s,n)=>{});
            var d=new Studio(b,world,0);
            Assert(d.Valid(),"valid");var anchor=d.M.Cells[0].Copy();anchor.Locked=true;
            d.Apply(new Dictionary<int,Cell>{{0,anchor}},true);
            for(int i=1;i<20;i++){var c=d.M.Cells[i].Copy();c.Weight=4;d.Apply(new Dictionary<int,Cell>{{i,c}});}
            var adjusted=d.Crop(1,0,75,120);adjusted.TintPercent=17;
            d.Apply(new Dictionary<int,Cell>{{1,adjusted}});d.Back(false);Assert(d.M.Cells[1]!=adjusted,"undo");d.Back(true);Assert(d.M.Cells[1]==adjusted,"redo");
            var ids=Enumerable.Range(0,d.M.Cells.Count).ToArray();
            var paused=new Studio.Run{Pause=true};
            var task=Task.Run(()=>d.Improve(ids,paused,x=>{}));Thread.Sleep(200);Assert(paused.Tried==0,"pause");paused.Pause=false;
            SpinWait.SpinUntil(()=>paused.Tried>0,5000);paused.Stop=true;task.Wait();Assert(paused.Tried>0,"resume and stop");
            var rows=new List<string>{"tries,accepted,ms,initial,best,rmse,ssim,used,max,tint,important,reach,components,peakMiB"};
            foreach(int trials in new[]{0,80,300,1000}){
                var run=new Studio.Run{Trials=trials,Stale=trials,Seconds=60};
                d.Improve(ids,run,x=>{});Assert(run.Best<=run.Initial,"objective "+trials);
                d.Apply(run.Delta);var g=d.Check();
                Assert(d.M.Cells[0]==anchor&&d.Valid()&&g.Valid==g.Set,"lock and constraints "+trials);
                using(var pic=d.Render()){
                    pic.Save("evidence6/world-"+trials+".png",ImageFormat.Png);
                    rows.Add(BankTrial.Csv(run.Tried,run.Accepted,run.Time,run.Initial,run.Best)+","+BankTrial.Csv(d.Metrics(pic).Cast<object>().ToArray())+","+BankTrial.Csv(g.Seen.Count,g.Components,Process.GetCurrentProcess().PeakWorkingSet64/1048576d));
                }
                if(trials!=1000&&run.Delta.Count>0)d.Back(false);
            }
            File.WriteAllLines("evidence6/optimizer.csv",rows);d.Save();
            var check=new Studio(b,world,0);Assert(check.M.Cells[0].Locked,"reload lock");
            foreach(var id in world.Pool){b.Flags(id).Allowed=true;b.SaveInfo(id);}
            var dest=Path.GetFullPath("lab/v6/web-"+world.Id);
            world.Export(b,dest,ct,(s,n)=>{});File.WriteAllText("evidence6/demo.txt","lab/v6/web-"+world.Id);
            Assert(Publication.Verify(dest).EndsWith(" 0 件"),"verify");
            b.Flags(world.Start).Allowed=false;bool denied=false;try{world.Scope(b);}catch{denied=true;}
            Assert(denied,"revocation");
        }
    }
    static void ScreenTest(PhotoBank b){
        var world=BankWorld.List(b).First(w=>w.Output!=null);
        Exception failure=null;
        using(var form=new MainWindow.Editor6(new Studio(b,world,0))){
            form.Shown+=async (s,e)=>{try{await Task.Delay(400);await form.Demo();}catch(Exception ex){failure=ex;}finally{form.Close();}};
            Application.Run(form);
        }
        if(failure!=null)throw failure;
    }
}
