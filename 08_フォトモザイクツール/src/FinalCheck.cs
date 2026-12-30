#if LAB8
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Windows.Forms;

static class FinalCheck {
    static readonly CancellationToken ct=CancellationToken.None;
    static readonly Action<string,int> progress=(s,i)=>{};
    static string root;
    static string FileAt(string f){return Path.Combine(root,f);}
    static void Check(bool ok,string msg){
        if(!ok)throw new Exception(msg);
        File.AppendAllText(FileAt("checks.txt"),msg+" OK\r\n");
    }
    static void Reject(Action a,string expected){
        try{a();}catch(Exception e){if(!e.Message.Contains(expected))throw;Check(true,"Rejected "+expected);return;}
        throw new Exception("Accepted "+expected);
    }
    static void Storage(){
        var original=FileAt("prior.json");Disk.Save(original,new {name="original"},ct);
        var hash=Pyramid7.Hash(original);
        Reject(()=>Disk.Write(original,s=>{s.WriteByte(1);throw new IOException("disk full");},ct),"disk full");
        var cancelled=new CancellationTokenSource();
        try{Disk.Write(original,s=>{s.WriteByte(2);cancelled.Cancel();},cancelled.Token);throw new Exception("cancel failed");}catch(OperationCanceledException){}
        Reject(()=>Mega.Space(root,1L<<60),"空き容量");
        Check(Pyramid7.Hash(original)==hash&&!Directory.EnumerateFiles(root,"*.part").Any(),"Interrupted writes keep existing file");
        var old=Disk.Read<Project>(@"lab\legacy4\test.pml");
        bool hit;var img=Images.Analyze(old.Target,old.Options,ct,out hit);
        Check(old.Version=="0.1.0"&&old.Files.Length>0&&img.Width>0,"v0.1 project and target");
        var copy=FileAt("old");Directory.CreateDirectory(copy);
        File.Copy(@"lab\desktop02\private-568c00308fca4f439e762d2c56564412\catalog.json",Path.Combine(copy,"catalog.json"));
        var shelf=Shelf.Open(copy);shelf.Works.First().Name="保存試験";shelf.Save();
        Check(Shelf.Open(copy).Works.First().Name=="保存試験","v0.2 catalog rename and reopen");
        var bankRoot=FileAt("oldbank");Directory.CreateDirectory(bankRoot);
        File.Copy(@"lab\v5\formats-3-db\bank.sqlite",Path.Combine(bankRoot,"bank.sqlite"));
        using(var oldBank=new PhotoBank(bankRoot))Check(oldBank.Rows.Count>0,"v0.5 SQLite copy");
        foreach(string f in new[]{"sample.png","sample.jpg","sample.gif","sample.tiff","sample.ico","sample.webp","sample.avif","sample.heic","wrong.img"}){
            var p=Images.Analyze(Path.Combine(@"lab\v5\formats",f),new Settings(),ct,out hit);Check(p.Width>0,"decode "+f);
        }
    }
    static void Bank(){
        var sources=Lab.Create(root,24,ct,i=>{});
        var files=Directory.GetFiles(Path.GetDirectoryName(sources.Target)).ToDictionary(f=>f,f=>Pyramid7.Hash(f));
        string data=FileAt("bank");
        using(var b=new PhotoBank(data)){
            b.Register(Path.GetDirectoryName(sources.Target),false);b.Scan(ct,progress);b.Scan(ct,progress);
            Check(b.Available().Count()==25,"Bank 25 and rescan");
            var w=new BankWorld{Name="試験",Count=4,Strategy=1};w.Init(b,new string[0]);w.Generate(b,ct,progress);
            var output=FileAt("web");
            Reject(()=>w.Export(b,output,ct,progress),"未許可");
            Check(!Directory.Exists(output),"No unapproved export");
            foreach(var id in w.Pool){b.Flags(id).Allowed=true;b.SaveInfo(id);}
            w.Export(b,output,ct,progress);
            var fw=new FilmWorld(w.Folder,b,w);var movie=new Movie{Public=true};movie.Bind(fw);movie.Auto(fw,fw.Data.start);fw.Rights(movie);
            var denied=fw.Works[fw.Data.start].target;
            b.Flags(denied).Allowed=false;
            Reject(()=>fw.Rights(movie),"未許可");Reject(()=>w.Scope(b),"未許可");
            using(var form=new MainWindow.DiscoveryManager()){
                var load=form.Load9(output);while(!load.IsCompleted){Application.DoEvents();Thread.Sleep(10);}load.GetAwaiter().GetResult();
                Reject(()=>form.Rights9(b.Info,true),"公開許可");
            }
            b.Flags(denied).Allowed=true;
            for(int mode=0;mode<3;mode++){
                string vault=Vault7.Save(b,mode,mode==2,ct);
                int n=Directory.GetDirectories(Vault7.Home(b)).Length;
                string dest=Vault7.Restore(b,vault,root,ct);
                using(var restored=new PhotoBank(dest)){
                    var rw=BankWorld.List(restored).Single();
                    Check(Directory.GetDirectories(Vault7.Home(b)).Length==n+1&&restored.Available().Count()==25&&Shelf.Open(rw.Folder).Works.Count==4,"Vault and pre-restore copy "+mode);
                }
                if(mode==1){
                    File.AppendAllText(Path.Combine(vault,"bank.sqlite"),"damaged");
                    Reject(()=>Vault7.Restore(b,vault,root,ct),"破損");
                }
            }
            var legacy=Directory.GetDirectories(@"lab\v7","recovery-*").SelectMany(f=>Directory.GetDirectories(Path.Combine(f,"backups7"),"*-1f639e2afd")).First();
            var oldDir=Vault7.Restore(b,legacy,root,ct);
            using(var restored=new PhotoBank(oldDir))Check(restored.Rows.Count>0,"v0.7 transfer restored to new folder");
        }
        Check(files.All(k=>File.Exists(k.Key)&&Pyramid7.Hash(k.Key)==k.Value),"25 original SHA256");
    }
    static void Cinema(){
        MainWindow.Cinema.Home=root;
        var ff=FilmJob.Find();
        Reject(()=>MainWindow.Cinema.Diagnose9(""),"未検出");
        var desc=MainWindow.Cinema.Diagnose9(Path.GetFullPath(ff));
        File.AppendAllText(FileAt("checks.txt"),desc+"\r\n");
        var prev=Disk.Read<Movie>(Directory.GetFiles(@"lab\v9","test.movie.json",SearchOption.AllDirectories).First());
        var source=new FilmWorld(prev.Source);source.Check(prev);prev.Validate();
        Check(prev.Track.Count>1,"v0.9 movie reopen");
        var w=new FilmWorld("photo13");var route=Disk.Read<RouteFile>(@"evidence/v0.8\route.json");
        Check(route.start==w.Data.start&&route.keys.Select(k=>k.id).Distinct().Count()>1,"v0.8 route import");
        foreach(var k in route.keys)k.r=.25*Math.Sin(k.t*1.2);
        var p=new Movie{Mode="FREE CAMERA",Style="REPLAY MOVIE",Width=960,Height=540,Seconds=5,Hardware=true,Track=route.keys,Audio=Path.GetFullPath(@"lab\v8\light.wav"),AudioOK=true};
        p.Bind(w);p.Validate();w.Check(p);FilmJob.Atomic(FileAt("project.json"),p);
        p=Disk.Read<Movie>(FileAt("project.json"));
        var frames=new List<object>();
        using(var renderer=new FilmRenderer(w,p,p.Width,p.Height)){
            for(int i=0;i<=200;i++){
                var a=renderer.At(i/200d).A;var m=w.Map(a.Id);double aspect=(double)m.Columns/m.Rows;
                double c=Math.Abs(Math.Cos(a.R)),s=Math.Abs(Math.Sin(a.R));
                var width=Math.Max(p.Width*c+p.Height*s,(p.Width*s+p.Height*c)*aspect);
                frames.Add(new{t=p.Track.Last().t*(i/200d),id=a.Id,x=.5-a.X/a.W,y=.5-a.Y/a.H,z=a.W/width,r=a.R});
            }
        }
        Disk.Save(FileAt("camera.json"),frames,ct);
        var job=new FilmJob(FileAt("cinema"),ff);
        job.Run(w,p,ct,(s,n)=>{if(s.Contains("NVENC"))File.AppendAllText(FileAt("checks.txt"),s+"\r\n");});
        Check(job.Stats.Completed==150,"MP4 H.264 + BGM 150 frames");
    }
    public static int Run(string path){
        root=Path.GetFullPath(path);if(Directory.Exists(root))return 2;Directory.CreateDirectory(root);
        Images.Cache=FileAt("cache");
        try{Storage();Bank();Cinema();return 0;}
        catch(Exception e){File.AppendAllText(FileAt("checks.txt"),e.ToString());return 1;}
    }
}
#endif
