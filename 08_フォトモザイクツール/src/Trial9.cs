#if LAB8
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
static class Trial9 {
 public static int Run(){
  int result=1;string report="evidence/v0.9/windows.txt";
  string dir=Path.GetFullPath("lab/v9/"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(dir);
  using(var f=new MainWindow.DiscoveryManager()){
   f.Shown+=async (sender,e)=>{
    try{
     await f.Load9(Path.GetFullPath("photo13"));f.Auto9();f.Check9();await Task.Delay(250);
     using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save("evidence/v0.9/windows.png");}
     var denied=new Dictionary<string,BankFlags>();
     var testWorld=new FilmWorld("photo13");
     denied[testWorld.Map(testWorld.Data.start).Cells[0].MaterialId]=new BankFlags{Allowed=false};
     try{f.Rights9(denied,false);throw new Exception("revoked export not blocked");}catch(IOException ex){if(!ex.Message.Contains("公開許可"))throw;}
     string dest=await Task.Run(()=>f.Write9(dir));File.WriteAllText(report,"Revoked material rejected / Web export OK "+Path.GetFileName(dest)+"\r\n");
     MainWindow.Cinema.Home=dir;string exe=FilmJob.Find();
     try{MainWindow.Cinema.Diagnose9("");throw new Exception("absence");}catch(IOException){}
     File.AppendAllText(report,MainWindow.Cinema.Diagnose9(exe)+"\r\n");
     var w=new FilmWorld(dest);var route=Disk.Read<RouteFile>("evidence/v0.9/route.json");
     if(route.start!=w.Data.start)throw new IOException("start");
     var p=new Movie{Style="REPLAY MOVIE",Seconds=5,Width=1280,Height=720,Track=route.keys,Audio=Path.GetFullPath("lab/v8/light.wav"),AudioOK=true};
     p.Bind(w);w.Check(p);p.Validate();
     FilmJob.Atomic(Path.Combine(dir,"test.movie.json"),p);p=Disk.Read<Movie>(Path.Combine(dir,"test.movie.json"));
     var samples=new List<object>();
     using(var r=new FilmRenderer(w,p,1280,720)){
      for(int i=0;i<=100;i++){
       var view=r.At(i/100d).A;var m=w.Map(view.Id);
       samples.Add(new{t=i*p.Track.Last().t/100,id=view.Id,x=.5-view.X/view.W,y=.5-view.Y/view.H,z=view.W/Math.Max(1280,720.0*m.Columns/m.Rows),r=view.R});
      }
     }
     FilmJob.Atomic("evidence/v0.9/camera.json",samples);
     var job=new FilmJob(Path.Combine(dir,"movie"),exe);
     await Task.Run(()=>job.Run(w,p,CancellationToken.None,(s,n)=>{}));
     File.Copy(job.Final,"evidence/v0.9/discovery.mp4",true);
     File.AppendAllText(report,"Route / restore / BGM / 150 frames OK\r\n");
     result=0;
    }catch(Exception ex){File.AppendAllText(report,ex.ToString());}
    finally{f.Close();}
   };
   Application.Run(f);
  }
  return result;
 }
}
#endif
