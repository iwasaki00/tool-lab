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
    static void Log(string line){File.AppendAllText("evidence8/log.txt",DateTime.UtcNow.ToString("s")+" "+line+"\r\n");}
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
        Directory.CreateDirectory("evidence8");Directory.CreateDirectory("lab/v8");
        try{
            var w=new FilmWorld("photo13");
            var ff=FilmJob.Find();
            if(mode=="check"){Check8(w,ff);return 0;}
            foreach(var id in mode.Split(',')){
                var p=new Movie{Id=id,Name=id,Segment=5,Preset="veryfast",Crf=20};p.Bind(w);
                switch(id){
                    case "flight":p.Mode="INFINITE FLIGHT";break;
                    case "dream":p.Mode="DREAM";p.Fps=60;p.Seed=76;break;
                    case "cinema":p.Width=3840;p.Height=2160;p.Seconds=10;p.Mode="CINEMA PRO";p.Seed=19;break;
                    case "boom":p.Width=3840;p.Height=2160;p.Fps=60;p.Seconds=10;p.Mode="BOOMERANG";p.Loop="往復";p.Seed=65;break;
                    case "short":p.Width=1080;p.Height=1920;p.Style="SHORT MOVIE";p.Mode="SPIRAL";p.Seed=89;break;
                    case "director":p.Style="DIRECTOR";p.Seconds=60;p.Route="COMPLETE TOUR";p.Audio=Music();p.AudioOK=true;p.In=.1;p.Out=11.9;p.FadeOut=3;break;
                    case "replay":p.Seconds=10;p.Style="REPLAY MOVIE";break;
                    case "smoke":p.Width=640;p.Height=360;p.Segment=1;p.Seconds=3;p.Audio=Music();p.AudioOK=true;p.Mode="STANDARD";p.Kbps=1600;p.Hardware=true;break;
                    default:throw new Exception(id);
                }
                p.Auto(w,w.Data.start);
                if(id=="director"){p.Shots[0].Hold=.7;p.Shots[1].Angle=12;p.Shots[2].Speed=1.3;}
                if(id=="replay"){p.Track=Disk.Read<RouteFile>("evidence8/route.json").keys;p.Shots.Clear();}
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
                File.Copy(job.Final,"evidence8/"+id+".mp4",false);
                FilmJob.Atomic("evidence8/"+id+".json",job.Stats);
                Log("OK "+id+" "+job.Stats.Elapsed+"s "+job.Stats.RenderFPS+" fps");
            }
            return 0;
        }catch(Exception e){File.WriteAllText("evidence8/"+mode+"-error.txt",e.ToString());return 1;}
    }
    static void Check8(FilmWorld w,string ff){}
}
