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


static partial class Trial7 {
    static CancellationToken ct=CancellationToken.None;
    static void Log(string file,params object[] row){File.AppendAllText("evidence/v0.7/"+file+".csv",BankTrial.Csv(row)+"\r\n");}
    static double Peak(){return Process.GetCurrentProcess().PeakWorkingSet64/1048576d;}
    static void Check(bool ok,string test){if(!ok)throw new Exception(test);File.AppendAllText("evidence/v0.7/tests.txt",test+" OK\r\n");}
    static void Quiet(string s,int n){}
    static BankWorld Create(PhotoBank b,int n,int threads){
        var w=new BankWorld{Name="MEGA "+n,Count=n,Threads=threads,Strategy=0,MegaMode=true,Options=new Settings{Columns=8,Rows=6,Pixels=24,Candidates=64,Strict=true,Tint=35,Policy="STUDIO PRO",Diversity=80}};
        w.Init(b,new string[0]);return w;
    }
    public static int Run(string mode){
        Directory.CreateDirectory("evidence/v0.7");
        try{
            if(mode=="pro"){Pro();return 0;}if(mode=="crash"||mode=="recover"){Recovery(mode);return 0;}
            if(mode=="scenes"){
                using(var sample=new PhotoBank("lab/v7/shots-"+Guid.NewGuid().ToString("N"))){
                    foreach(var src in Directory.GetFiles("lab/v5/scale/1").OrderBy(x=>x).Take(310))sample.Register(src,false);
                    sample.Scan(ct,Quiet);MainWindow.ShowMegaTrial(sample,true);return Environment.ExitCode;
                }
            }
            if(mode=="load"){Load();return 0;}
            using(var b=new PhotoBank("lab/v7/demo")){
                if(mode=="300"||mode=="1000"){
                    if(b.Rows.Count==0){b.Register(Path.GetFullPath("lab/v5/scale/1"),false);b.Scan(ct,Quiet);}
                    var count=int.Parse(mode);var world=Create(b,count,2);
                    world.Generate(b,ct,Quiet);
                    var shelf=Shelf.Open(world.Folder);var t=new Placement(shelf,true);
                    Log("world",world.Count,world.Ready,world.Elapsed,world.Used,world.Rmse,world.Reached,world.Connected,t.Before.Set-t.Before.Valid,world.LocalBytes,Peak());
                    Check(world.Ready==count&&world.Connected&&t.Before.Set==t.Before.Valid,"world "+count);
                }else if(mode=="parallel"){
                    string baseline=null;
                    foreach(int threads in new[]{1,2,4,0}){
                        var w=Create(b,12,threads);w.Generate(b,ct,Quiet);
                        var shelf=Shelf.Open(w.Folder);
                        var fingerprint=string.Join(",",shelf.Works.SelectMany(a=>Disk.Read<LayoutData>(shelf.FileOf(a,".json")).Cells.Select(c=>c.MaterialId)));
                        if(baseline==null)baseline=fingerprint;
                        Log("parallel",threads,Mega.Workers(w),w.Elapsed,Peak(),baseline==fingerprint);
                        Check(baseline==fingerprint,"deterministic "+threads);
                    }
                }else Other(b,mode);
            }
            return 0;
        }catch(Exception e){File.WriteAllText("evidence/v0.7/"+mode+"-error.txt",e.ToString());return 1;}
    }
    static void Load(){Features("lab/v7",ct,line=>File.AppendAllText("evidence/v0.7/features.csv",line+"\r\n"));}
    public static void Features(string directory,CancellationToken token,Action<string> write){
        foreach(int n in new[]{10000,50000,100000}){
            token.ThrowIfCancellationRequested();
            var rand=new Random(42);var o=new Settings{Candidates=64,Distance=0};string root=Path.GetFullPath(Path.Combine(directory,"load"+Guid.NewGuid().ToString("N")));
            var photos=Enumerable.Range(0,n).Select(i=>new Photo{Id=i.ToString("X64"),IndexRoot=root,Average=rand.Next(1<<24),Detail=Enumerable.Range(0,16).Select(j=>rand.Next(1<<24)).ToArray()}).ToList();
            for(int j=0;j<3;j++){
                token.ThrowIfCancellationRequested();
                if(j==2)photos.RemoveAt(1);
                var timer=Stopwatch.StartNew();var index=new PhotoSearch(photos,o);double ms=timer.Elapsed.TotalMilliseconds;
                var counts=new int[n];int[] grid=new int[768];timer.Restart();rand=new Random(123);
                for(int k=0;k<768;k++)grid[k]=index.Pick(Enumerable.Range(0,16).Select(z=>rand.Next(1<<24)).ToArray(),rand.Next(1<<24),counts,grid,k%32,k/32,0,false);
                write(BankTrial.Csv(n,j,ms,index.Reused,index.IndexBytes,timer.Elapsed.TotalMilliseconds,Peak()));
            }
        }
    }
    static void Other(PhotoBank b,string mode){
        if(mode=="pyramid"){
            var w=BankWorld.List(b).First(x=>x.Count==300);var shelf=Shelf.Open(w.Folder);shelf.BankPool=w.Available(b);
            var work=shelf.Works.First();string root=Path.GetFullPath("lab/v7/pyramid");
            foreach(int size in new[]{4096,8192,16384,32000}){
                int h=size==32000?size:size*3/4;
                if(size==4096){
                    using(var cancel=new CancellationTokenSource()){
                        try{Pyramid7.Write(shelf,work,size,h,512,root,cancel.Token,(s,n)=>cancel.Cancel());throw new Exception("unexpected completion");}
                        catch(OperationCanceledException){Check(true,"tile cancel");}
                    }
                }
                var sw=Stopwatch.StartNew();
                var p=Pyramid7.Write(shelf,work,size,h,512,root,ct,Quiet);
                var folder=Directory.GetDirectories(root,"*-"+size+"x"+h+"-512").Single();
                Log("pyramid",size,h,p.levels.Count,p.levels.Sum(l=>l.blocks.Count),sw.ElapsedMilliseconds,Peak(),Directory.GetFiles(folder).Sum(f=>new FileInfo(f).Length));
            }
        }else More(b,mode);
    }
    static void More(PhotoBank b,string mode){
        if(mode=="export"){
            foreach(var p in b.Available().ToList()){b.Flags(p.P.Id).Allowed=true;b.SaveInfo(p.P.Id);}
            foreach(int count in new[]{100,300,1000}){
                var w=BankWorld.List(b).FirstOrDefault(a=>a.Count==count&&a.Ready==count);
                if(w==null){if(count!=100)throw new Exception("missing "+count);w=Create(b,100,2);w.Generate(b,ct,Quiet);}
                var dest=Path.GetFullPath("lab/v7/web"+count);
                if(!Directory.Exists(dest)){
                    var timer=Stopwatch.StartNew();w.Export(b,dest,ct,Quiet);
                    Log("export",count,timer.ElapsedMilliseconds,w.WebBytes,Peak());
                }
                using(var server=new LocalViewer(dest))Check(server.Count>count,"whitelist "+count);
            }
        }else Extra(b,mode);
    }
    static void Extra(PhotoBank b,string mode){if(mode=="validate"){Validate7(b);return;}if(mode=="ui"){MainWindow.ShowMegaTrial(b);return;}throw new Exception(mode);}
}
