using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.ComponentModel;


static class CinemaTest {
    static void Log(string line){File.AppendAllText("evidence/v0.8/log.txt",DateTime.UtcNow.ToString("s")+" "+line+"\r\n");}
    // Original ambient sound bed, generated only in the test workspace.
    static string Music(){
        var file=Path.GetFullPath("lab/v8/light.wav");if(File.Exists(file))return file;
        int n=48000*12;
        using(var writer=new BinaryWriter(new FileStream(file,FileMode.CreateNew))){
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+4*n);writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);writer.Write((short)1);writer.Write((short)2);writer.Write(48000);writer.Write(192000);writer.Write((short)4);writer.Write((short)16);writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(n*4);
            for(int i=0;i<n;i++){
                double t=i/48000d;
                for(int ch=0;ch<2;ch++){
                    double value=0;
                    foreach(double f in new[]{110,165,220,277,370,494}){
                        double a=t*2*Math.PI*f;
                        value+=Math.Sin(a+.28*Math.Sin(t*Math.PI/2+ch+f))*(.62+.38*Math.Cos(t*Math.PI/6*(f%4+1)+f+ch*.42))*Math.Sqrt(110/f);
                    }
                    writer.Write((short)(value*4550*Math.Min(1,Math.Min(t,12-t)*3)));
                }
            }
        }
        return file;
    }
    public static int Run(string mode){
        Directory.CreateDirectory("evidence/v0.8");Directory.CreateDirectory("lab/v8");
        try{
            var w=new FilmWorld("photo13");
            var ff=FilmJob.Find();
            if(mode=="ui"){MainWindow.TrialUI8();return 0;}
            if(mode=="check"){Check8(w,ff);return 0;}
            foreach(var id in mode.Split(',')){
                var p=new Movie{Id=id,Name=id,Segment=5,Preset="veryfast",Crf=20};p.Bind(w);
                switch(id){
                    case "flight":p.Mode="INFINITE FLIGHT";break;
                    case "dream":p.Mode="DREAM";p.Fps=60;p.Seed=76;break;
                    case "final4k":p.Title="INFINITE CINEMA";p.End="PHOTO MOSAIC LAB";p.TextSeconds=1.7;goto case "cinema";
                    case "cinema":p.Width=3840;p.Height=2160;p.Seconds=10;p.Mode="CINEMA PRO";p.Seed=19;break;
                    case "long":p.Width=3840;p.Height=2160;p.Fps=60;p.Seconds=60;p.Mode="INFINITE FLIGHT";p.Seed=31;p.Crf=23;break;
                    case "boom":p.Width=3840;p.Height=2160;p.Fps=60;p.Seconds=10;p.Mode="BOOMERANG";p.Loop="往復";p.Seed=65;break;
                    case "short":p.Width=1080;p.Height=1920;p.Style="SHORT MOVIE";p.Mode="SPIRAL";p.Seed=89;break;
                    case "director":p.Style="DIRECTOR";p.Seconds=60;p.Route="COMPLETE TOUR";p.Audio=Music();p.AudioOK=true;p.In=.1;p.Out=11.9;p.FadeOut=3;break;
                    case "recorded":case "replay":p.Seconds=10;p.Style="REPLAY MOVIE";break;
                    case "smoke":p.Width=640;p.Height=360;p.Segment=1;p.Seconds=3;p.Audio=Music();p.AudioOK=true;p.Mode="STANDARD";p.Kbps=1600;p.Hardware=true;break;
                    default:throw new Exception(id);
                }
                p.Auto(w,w.Data.start);
                if(id=="director"){p.Shots[0].Hold=.7;p.Shots[1].Angle=12;p.Shots[2].Speed=1.3;}
                if(id=="replay"||id=="recorded"){p.Track=Disk.Read<RouteFile>("evidence/v0.8/route.json").keys;p.Shots.Clear();}
                var dir=Path.GetFullPath("lab/v8/"+id);var job=new FilmJob(dir,ff);
                if(File.Exists(job.Final)){Log("retained "+id);continue;}
                Log("start "+id);
                if(id=="director"&&!File.Exists(Path.Combine(dir,"signature.json"))){
                    using(var stop=new CancellationTokenSource()){
                        try{job.Run(w,p,stop.Token,(s,n)=>{if(n>=11)stop.Cancel();});throw new Exception("cancel");}catch(OperationCanceledException){Log("stopped "+job.Stats.Completed);}
                    }
                    p=Disk.Read<Movie>(Path.Combine(dir,"project.json"));job=new FilmJob(dir,ff);
                }
                int prev=-1;
                job.Run(w,p,CancellationToken.None,(s,n)=>{if(n/20!=prev){prev=n/20;Log(id+" "+s);}});
                if(id=="director"&&job.Stats.Reused==0)throw new Exception("resume");
                File.Copy(job.Final,"evidence/v0.8/"+id+".mp4",false);
                FilmJob.Atomic("evidence/v0.8/"+id+".json",job.Stats);
                Log("OK "+id+" "+job.Stats.Elapsed+"s "+job.Stats.RenderFPS+" fps");
            }
            return 0;
        }catch(Exception e){File.WriteAllText("evidence/v0.8/"+mode+"-error.txt",e.ToString());return 1;}
    }

    static void Check8(FilmWorld w,string ff){
        var checks=new List<string>();
        Action<bool,string> test=(ok,s)=>{if(!ok)throw new Exception(s);checks.Add(s+" OK");File.WriteAllLines("evidence/v0.8/tests.txt",checks);};
        Action<Action,string> reject=(action,label)=>{bool refused=false;try{action();}catch{refused=true;}test(refused,label);};
        var none=CancellationToken.None;
        var dir=Path.GetFullPath("lab/v8/check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        var p=new Movie{Seconds=10,Width=1280,Height=720};p.Bind(w);p.Auto(w,w.Data.start);
        string file=Path.Combine(dir,"project.json");FilmJob.Atomic(file,p);
        var restored=Disk.Read<Movie>(file);w.Check(restored);
        Func<Movie,string> digest=m=>{
            using(var r=new FilmRenderer(w,m,640,360)){
                return string.Join(" ",new[]{0,51,102,143,179,260}.Select(i=>{using(var s=new MemoryStream(r.Draw(i)))return Images.Digest(s,none);}));
            }
        };
        string a=digest(p),b=digest(restored);test(a==b,"six frames equal after reopen");File.WriteAllText("evidence/v0.8/frames.sha256",a);
        restored.Shots[0].Material="bad";reject(()=>w.Check(restored),"invalid tile");
        restored=p.Copy();restored.Stamp="old";reject(()=>w.Check(restored),"world changed");
        restored=p.Copy();restored.Width=1279;reject(()=>restored.Validate(),"odd resolution");
        restored=p.Copy();restored.Memory=512;reject(()=>restored.Validate(),"memory");
        reject(()=>Mega.Space(dir,1L<<56),"disk space");
        reject(()=>FilmJob.Exec(ff,"-invalid-cinema8-test",none),"encoder error");
        restored=p.Copy();restored.Public=true;reject(()=>w.Rights(restored),"unmanaged source");
        restored=p.Copy();restored.Audio=Music();reject(()=>w.Rights(restored),"audio not authorized");
        foreach(var mode in Movie.Modes){
            p.Mode=mode;p.Auto(w,w.Data.start);var copy=p.Copy();copy.Auto(w,w.Data.start);test(Disk.Json().Serialize(p)==Disk.Json().Serialize(copy),"seed "+mode);
            using(var render=new FilmRenderer(w,p,384,216)){
                render.Draw(123);
                if(mode=="BOOMERANG"){var l=render.At(.18);var r=render.At(.82);test(l.A.Id==r.A.Id&&Math.Abs(l.A.W-r.A.W)<.001,"boomerang symmetry");}
            }
        }
        p.Mode="STANDARD";p.Loop="循環";p.Auto(w,w.Data.start);p.Validate();
        using(var r=new FilmRenderer(w,p,320,180)){
            var head=r.At(0);var tail=r.At(1);var end=tail.B??tail.A;
            test(head.A.Id==end.Id&&Math.Abs(head.A.W-end.W)<.001&&Math.Abs(end.X)+Math.Abs(end.Y)<.001,"cycle endpoint");
        }
        var src=w.Works[w.Data.start];var old=src.image;
        try{src.image="absent-8.jpg";reject(()=>new FilmWorld(Path.Combine(dir,"missing")),"missing world");}finally{src.image=old;}
        var copyDir=Path.Combine(dir,"missing");Directory.CreateDirectory(copyDir);
        File.Copy("photo13/manifest.json",Path.Combine(copyDir,"manifest.json"));File.Copy("photo13/detail.json",Path.Combine(copyDir,"detail.json"));
        File.Copy(w.FileIn(src.map),Path.Combine(copyDir,src.map));
        reject(()=>new FilmWorld(copyDir),"missing work image");
        using(var bank=new PhotoBank("lab/v7/demo")){
            var world=BankWorld.List(bank).First(t=>t.Count==300);
            var bankView=new FilmWorld(world.Folder,bank,world);
            var movie=new Movie{Width=3840,Height=2160,Seconds=2,Public=true};movie.Bind(bankView);movie.Auto(bankView,bankView.Data.start);
            bankView.Rights(movie);
            var flags=bank.Flags(bankView.Works[movie.Shots[0].From].target);bool allowed=flags.Allowed;
            try{flags.Allowed=false;reject(()=>bankView.Rights(movie),"revoked target");}finally{flags.Allowed=allowed;}
            var material=bankView.Map(movie.Shots[0].From).Cells[0].MaterialId;flags=bank.Flags(material);allowed=flags.Allowed;
            try{flags.Allowed=false;reject(()=>bankView.Rights(movie),"revoked material");}finally{flags.Allowed=allowed;}
            movie.Public=false;movie.Pyramid=Path.Combine(Directory.GetDirectories("lab/v7/pyramid","*-32000x32000-512").Single(),"pyramid.json");
            using(var render=new FilmRenderer(bankView,movie,3840,2160)){
                using(var frame=render.Still(32))frame.Save("evidence/v0.8/pyramid.jpg",ImageFormat.Jpeg);
                test(render.Reads>0&&render.Reads<500,"4K pyramid ROI "+render.Reads);
            }
            using(var render=new FilmRenderer(bankView,movie,640,360)){
                render.Draw(0);render.Draw(35);render.Draw(59);test(render.Reads>0,"pyramid zoom");
            }
        }
        p.Mode="CINEMA PRO";p.Loop="通常";p.Seconds=5;p.Fps=24;p.Auto(w,w.Data.start);
        var main=new FilmJob(Path.Combine(dir,"camera"),ff);p.Segment=2;
        main.Run(w,p,none,(s,n)=>{});
        File.Copy(main.Final,"evidence/v0.8/camera.mp4",true);FilmJob.Atomic("evidence/v0.8/camera.json",main.Stats);
        test(main.Stats.Completed==120,"24fps 3 segments");
        reject(()=>main.Run(w,p,none,(s,n)=>{}),"overwrite");
    }

}
