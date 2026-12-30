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
    static void Assert(bool ok,string text){if(!ok)throw new Exception(text);File.AppendAllText("evidence/v0.6/tests.txt",text+" OK\r\n");}
    public static int Run(string mode){
        Directory.CreateDirectory("evidence/v0.6");
        try{
            if(mode=="bench"){
                File.WriteAllText("evidence/v0.6/blocks.csv","set,round,restored,ms,bytes,reused,built\r\n");
                foreach(var name in new[]{"flowers","mass"}){
                    using(var b=new PhotoBank("lab/v5/"+name)){
                        var photos=b.Available().Select(r=>r.P).ToList();
                        string root=Path.GetFullPath("lab/v6/"+name+Guid.NewGuid().ToString("N"));foreach(var p in photos)p.IndexRoot=root;
                        var o=new Settings{Candidates=64};
                        for(int i=0;i<6;i++){
                            var sw=Stopwatch.StartNew();var index=new PhotoSearch(i==4?photos.Skip(1).ToList():photos,o);
                            double ms=sw.Elapsed.TotalMilliseconds;
                            var f=Directory.GetFiles(photos[0].IndexRoot+"/index6","*.kd").First();
                            File.AppendAllText("evidence/v0.6/blocks.csv",BankTrial.Csv(name,i,index.Restored,ms,index.IndexBytes,index.Reused,index.Rebuilt)+"\r\n");
                            if(i==1)File.WriteAllBytes(f,new byte[7]);
                            if(i==4)Assert(index.Rebuilt==1&&index.Reused>0,"delta");else if(i>=1)Assert(index.Restored==(i!=2),name+" index "+i);
                        }
                        bool hit;var t=name=="mass"?photos.Last():Images.Analyze(Path.Combine("lab/v4-photos/flower_photos",File.ReadAllLines("evidence/v0.5/CREDITS.txt")[5].Split(' ')[0]),new Settings(),ct,out hit,"lab/v6/target");
                        Compare(photos,t,"evidence/v0.6/"+name,ct);
                    }
                }
            }else TestWorld(mode);
            return 0;
        }catch(Exception ex){File.WriteAllText("evidence/v0.6/error.txt",ex.ToString());return 1;}
    }
    public static void Compare(List<Photo> photos,Photo target,string prefix,CancellationToken token){
        var rows=new List<string>{"mode,searchMs,totalMs,rmse,ssim,texture,edge,used,max,meanTint,peakMiB,distribution"};
        double texture=1,edge=1;
        foreach(string mode in "0 25 35 50 75 100 auto HSL Lab texture adaptive K256 dynamic full BALANCED ADAPTIVE STUDIO STUDIO80".Split(' ')){
            int tint;bool fixedTint=int.TryParse(mode,out tint);
            int effect=Array.IndexOf(new[]{"HSL","Lab","texture","adaptive"},mode)+1;
            var o=new Settings{Columns=32,Rows=24,Pixels=24,Strict=true,Tint=fixedTint?tint:35,Correction=effect,AutoTint=effect==4||mode=="auto",
                Dynamic=mode=="dynamic",Candidates=mode=="full"?0:mode=="K256"?256:64,Diversity=mode=="STUDIO80"?80:50,Policy=mode=="STUDIO80"?"STUDIO":PhotoSearch.Policies.Contains(mode)?mode:"QUALITY"};
            using(var r=Engine.Make(target,photos,o,"comparison",token,v=>{}))
            using(var a=Images.Scale(r.Canvas,128,96,o,true))
            using(var goal=Images.Load(target,128,96,o,true,token)){
                double t=FlowerTrial.Texture(r.Canvas),e=0;
                for(int y=1;y<r.Canvas.Height;y+=2)for(int x=1;x<r.Canvas.Width;x+=2){
                    var p=r.Canvas.GetPixel(x,y);e+=Math.Abs(p.GetBrightness()-r.Canvas.GetPixel(x-1,y).GetBrightness())+Math.Abs(p.GetBrightness()-r.Canvas.GetPixel(x,y-1).GetBrightness());
                }
                if(mode=="0"){texture=t;edge=e;}
                rows.Add(BankTrial.Csv(mode,r.SearchMs,r.Milliseconds,r.Error,FlowerTrial.Similarity(goal,a),t/texture,e/edge,r.Used,r.Map.Cells.GroupBy(c=>c.MaterialId).Max(g=>g.Count()),r.Map.Cells.Average(c=>c.TintPercent),Process.GetCurrentProcess().PeakWorkingSet64/1048576d,string.Join(" ",r.Distribution.Select(k=>k.Key+":"+k.Value))));
                if(prefix.StartsWith("evidence/v0.6/"))r.Canvas.Save(prefix+"-"+mode+".png",ImageFormat.Png);
            }
        }
        File.WriteAllLines(prefix+".csv",rows);
    }
    static void Checks(PhotoBank b){
        var w=BankWorld.List(b).First(x=>x.Output!=null);
        var doc=new Studio(b,w,0);
        var ids=doc.Pool.Keys.Take(2).ToArray();
        BankAdmin.Group(b,ids,1);Assert(doc.Pool[ids[0]].Family==doc.Pool[ids[1]].Family,"manual group");
        BankAdmin.Group(b,ids,0);Assert(doc.Pool[ids[0]].Family!=doc.Pool[ids[1]].Family,"manual split");
        BankAdmin.Group(b,ids,2);
        Assert(BankAdmin.Storage(b,4096).Contains("MiB"),"capacity");
        Assert(BankAdmin.History(b,new[]{w.Start}).Contains(w.Output),"export history");
        var log=Disk.Read<WorldReview.Journey>("evidence/v0.6/visits.json");
        Assert(log.start==doc.Shelf.Start&&log.visits.Count>0,"journey log");
        var before=Disk.Json().Serialize(doc.M);
        bool denied=false;
        try{doc.Apply(new Dictionary<int,Cell>{{0,doc.Assign(0,doc.Pool.Values.Last())}});}catch{denied=true;}
        Assert(denied&&before==Disk.Json().Serialize(doc.M),"fixed protected");
        var pair=Enumerable.Range(1,doc.M.Cells.Count-1).Where(i=>!doc.Fixed(i)).ToList();
        bool swap=false;
        foreach(int j in pair.Skip(1)){
            int i=pair.First();
            if(doc.M.Cells[i].MaterialId==doc.M.Cells[j].MaterialId)continue;
            try{doc.Apply(new Dictionary<int,Cell>{{i,doc.Assign(i,doc.Pool[doc.M.Cells[j].MaterialId])},{j,doc.Assign(j,doc.Pool[doc.M.Cells[i].MaterialId])}});swap=true;break;}catch{}
        }
        Assert(swap&&doc.Valid(),"swap");
        doc.Back(false);Assert(before==Disk.Json().Serialize(doc.M),"swap undo");
        var lines=new List<string>{"algorithm,tried,accepted,ms,initial,final,rmse,ssim,used,max,tint,important"};
        foreach(int method in new[]{0,1}){
            var opt=new Studio.Run{Method=method,Trials=300,Stale=300,Seconds=20};
            doc.Improve(pair.ToArray(),opt,x=>{});doc.Apply(opt.Delta);
            using(var im=doc.Render())lines.Add(BankTrial.Csv(method,opt.Tried,opt.Accepted,opt.Time,opt.Initial,opt.Best)+","+BankTrial.Csv(doc.Metrics(im).Cast<object>().ToArray()));
            if(opt.Delta.Count>0)doc.Back(false);
        }
        File.WriteAllLines("evidence/v0.6/methods.csv",lines);
        var part=pair.Take(10).ToArray();var r=new Studio.Run();doc.Improve(part,r,q=>{},true);
        Assert(r.Delta.Keys.All(part.Contains)&&r.Delta.Count>0,"region regeneration");
        Assert(before==Disk.Json().Serialize(doc.M),"unapplied edits isolated");
        using(var previous=new PhotoBank("lab/v5/demoBank-final")){
            var old=BankWorld.List(previous).First(x=>x.Count==10);
            var legacy=new Studio(previous,old,0);
            using(var im=legacy.Render())Assert(im.Width>0&&legacy.Valid(),"v5 bank world read");
        }
        foreach(string name in new[]{"mass","flowers"}){
            using(var source=new PhotoBank("lab/v5/"+name)){
                var pool=source.Available().Select(a=>a.P).ToList();var o=new Settings{Candidates=64};
                string root=Directory.GetDirectories("lab/v6",name+"*").Where(dir=>Path.GetFileName(dir).Length==name.Length+32).OrderByDescending(Directory.GetCreationTimeUtc).First();
                foreach(var p in pool)p.IndexRoot=root;
                var clock=Stopwatch.StartNew();var search=new PhotoSearch(pool,o);
                var elapsed=clock.Elapsed.TotalMilliseconds;
                Assert(search.Restored,"restart "+name+" "+elapsed.ToString("F2")+" ms");
            }
        }
        Chart("color",new[]{"35","auto","adaptive","texture"},new[]{"固定 35%","従来自動","適応補正","模様保持"});
        Chart("placement",new[]{"35","BALANCED","ADAPTIVE","STUDIO80"},new[]{"QUALITY","BALANCED","ADAPTIVE","STUDIO 80"});
        MainWindow.ShowTrial(b,w);
    }
    static void Chart(string file,string[] names,string[] titles){
        using(var image=new Bitmap(1600,1320))
        using(var g=Graphics.FromImage(image))
        using(var font=new Font("Yu Gothic UI",16,FontStyle.Bold)){
            g.Clear(Color.FromArgb(26,41,56));
            for(int i=0;i<names.Length;i++){
                int x=i%2*792+20,y=i/2*644+10;
                using(var im=new Bitmap("evidence/v0.6/flowers-"+names[i]+".png"))g.DrawImageUnscaled(im,x,y+46);
                g.DrawString(titles[i],font,Brushes.White,x,y+5);
            }
            using(var small=new Font("Segoe UI",10))g.DrawString("TensorFlow Flowers   /   CC BY 2.0   /   Target by Samantha Forsberg   /   Photographers and modifications in CREDITS.txt",small,Brushes.White,20,1290);
            image.Save("evidence/v0.6/"+file+".png",ImageFormat.Png);
        }
    }
    static void TestWorld(string mode){
        using(var b=new PhotoBank("lab/v6/demo")){
            if(mode=="checks"){Checks(b);return;}
            if(mode=="screens"){ScreenTest(b);return;}
            if(mode=="review"){
                var w=BankWorld.List(b).First(x=>x.Output!=null);
                using(var f=new MainWindow.Quality6(b,w)){
                    f.Shown+=async(s,e)=>{await Task.Delay(400);while(!f.Done)await Task.Delay(200);MainWindow.Shot6(f,"report");f.Close();};
                    Application.Run(f);
                }
                var r=new WorldReview(b,w,ct);r.Propose(3,ct);
                File.WriteAllText("evidence/v0.6/review.json",Disk.Json().Serialize(r));
                Assert(r.Drafts.Count>0,"world suggestions");
                var trial=w.Copy(b);trial.Name="WORLD TEST";
                trial.Ready=trial.Count;trial.Summary="test";Directory.CreateDirectory(trial.Folder);
                foreach(string file in Directory.GetFiles(w.Folder))File.Copy(file,Path.Combine(trial.Folder,Path.GetFileName(file)));
                var shelf=Shelf.Open(trial.Folder);
                var freshIds=shelf.Works.ToDictionary(k=>k.Id,k=>Guid.NewGuid().ToString("N"));
                shelf.Start=freshIds[shelf.Start];foreach(var work in shelf.Works)work.Config.WorkId=freshIds[work.Id];shelf.Save();
                var rr=new WorldReview(b,trial,ct);rr.Propose(3,ct);rr.Commit();
                var result=new WorldReview(b,trial,ct);
                File.WriteAllText("evidence/v0.6/review-after.json",Disk.Json().Serialize(result));
                Assert(result.Items.Average(k=>k.Error)<r.Items.Average(k=>k.Error)&&trial.Connected,"world improvement");
                return;
            }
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
                    pic.Save("evidence/v0.6/world-"+trials+".png",ImageFormat.Png);
                    rows.Add(BankTrial.Csv(run.Tried,run.Accepted,run.Time,run.Initial,run.Best)+","+BankTrial.Csv(d.Metrics(pic).Cast<object>().ToArray())+","+BankTrial.Csv(g.Seen.Count,g.Components,Process.GetCurrentProcess().PeakWorkingSet64/1048576d));
                }
                if(trials!=1000&&run.Delta.Count>0)d.Back(false);
            }
            File.WriteAllLines("evidence/v0.6/optimizer.csv",rows);d.Save();
            var check=new Studio(b,world,0);Assert(check.M.Cells[0].Locked,"reload lock");
            foreach(var id in world.Pool){b.Flags(id).Allowed=true;b.SaveInfo(id);}
            var dest=Path.GetFullPath("lab/v6/web-"+world.Id);
            world.Export(b,dest,ct,(s,n)=>{});File.WriteAllText("evidence/v0.6/demo.txt","lab/v6/web-"+world.Id);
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
