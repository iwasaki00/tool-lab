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
static partial class LiveTest {
    public static int Run(string root){
        Directory.CreateDirectory(root);
        try{
            if(root.EndsWith("ux111")){StudioHome.CheckFix(root);return 0;}
            if(root.EndsWith("screens")){StudioHome.Screens(root);return 0;}
            var ct=CancellationToken.None;
            string[] errors;
            var roots=LiveEngine.Animals();
            var pool=LiveEngine.Scan(roots,ct,(s,n)=>File.WriteAllText(root+"/scan.txt",s),out errors);
            File.WriteAllLines(root+"/errors.txt",errors);
            if(root.EndsWith("dense")){Dense(root,pool,roots);return 0;}
            if(root.EndsWith("extra")){Extra(root,pool,roots);return 0;}
            var p=new LiveProject{Roots=roots,Goal=roots[0],Sample=true};
            if(root.EndsWith("all")){
                p.Options.Columns=4;
                using(var engine=new LiveEngine(p,pool,ct)){
                    for(int i=0;i<pool.Count;i++){
                        using(var f=engine.Prepare(i,42,null,ct)){
                            if(f.Map.Target!=i||f.Map.Tiles.Length==0)throw new Exception("target "+i);
                            File.AppendAllText(root+"/all.csv",i+","+pool[i].Id+","+f.Map.X+","+f.Map.Y+"\n");
                        }
                    }
                }
                return 0;
            }
            using(var engine=new LiveEngine(p,pool,ct))
            using(var frame=engine.Prepare(-1,42,null,ct)){
                frame.Preview.Save(root+"/lion.png");
                File.WriteAllText(root+"/ready.txt",pool.Count+" "+engine.TotalMs);
                if(root.EndsWith("compare")){DrawBench(root,frame,pool);return 0;}
                if(root.EndsWith("bench")){Bench(root,engine,frame);return 0;}
                p.Visits.Add(new Visit{Map=frame.Map});
                using(var view=new LiveView(engine,frame,true)){
                    bool stress=root.EndsWith("stress"),late=root.EndsWith("late");
                    if(stress||late)view.Accelerate(!late);
                    view.Record=root.EndsWith("clip");var time=Stopwatch.StartNew();int seconds=-1,shot=0;
                    view.Trial=v=>{
                        try{
                            double now=time.Elapsed.TotalSeconds;
                            if(now>=seconds+1){
                                seconds=(int)now;
                                File.AppendAllText(root+"/perf.txt",seconds+" suspect="+v.Suspect+" "+v.Stats()+"\n");
                            }
                            if(stress&&v.Depth>=102){
                                Disk.Save(root+"/history.pmlive",p,ct);
                                var restored=Disk.Read<LiveProject>(root+"/history.pmlive");
                                if(!restored.Visits[0].Map.Tiles.SequenceEqual(frame.Map.Tiles))throw new Exception("archive");
                                File.WriteAllText(root+"/complete.txt",v.Stats());v.Close();return;
                            }
                            if(late&&v.Depth>=16){File.WriteAllText(root+"/complete.txt",v.Stats());v.Close();return;}
                            if(now>=(root.EndsWith("fast")?75:600)){v.Close();return;}
                            if(root.EndsWith("clip")&&now>=shot/12.0){
                                File.AppendAllText(root+"/timestamps.txt",now+"\n");
                                v.surface.Save(root+"/f"+shot.ToString("0000")+".jpg",ImageFormat.Jpeg);
                                if(++shot>=150)v.Close();
                            }
                        }catch(Exception ex){File.WriteAllText(root+"/fail.txt",ex.ToString());v.Close();}
                    };
                    Application.Run(view);
                }
            }
            return 0;
        }catch(Exception e){File.WriteAllText(root+"/error.txt",e.ToString());return 1;}
    }
}
#endif