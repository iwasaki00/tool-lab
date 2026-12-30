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
    static void Bench(string root,LiveEngine initial,LiveFrame first){
        var pool=initial.Pool;var ct=CancellationToken.None;
        string csv=root+"/bench.csv";
        File.WriteAllText(csv,"cols,rows,policy,candidates,loadMs,placeMs,previewMs,totalMs,unique,max,rmse,ssim,peakMiB\n");
        foreach(int cols in new[]{20,40,48,80})foreach(string policy in new[]{"QUALITY","STUDIO PRO","FAST"}){
            if(cols!=40&&policy=="FAST")continue;
            var p=new LiveProject{Goal=initial.Goal.Path,Roots=initial.P.Roots};
            p.Options.Columns=cols;
            if(policy=="STUDIO PRO")p.Options.Policy=policy;
            if(policy=="FAST")p.Options.Candidates=16;
            using(var e=new LiveEngine(p,pool,ct))
            using(var f=e.Prepare(-1,42,null,ct))
            using(var a=Images.Scale(f.Original,128,88,p.Options,true))
            using(var b=Images.Scale(f.Preview,128,88,p.Options,true)){
                double err=0;
                for(int y=0;y<88;y++)for(int x=0;x<128;x++){
                    var l=a.GetPixel(x,y);var rgb=b.GetPixel(x,y);
                    err+=Math.Pow(l.R-rgb.R,2)+Math.Pow(l.G-rgb.G,2)+Math.Pow(l.B-rgb.B,2);
                }
                var groups=f.Map.Tiles.GroupBy(i=>i);
                File.AppendAllText(csv,string.Join(",",cols,f.Map.Y,policy,p.Options.Candidates,e.LoadMs,e.PlaceMs,e.PaintMs,e.TotalMs,groups.Count(),groups.Max(g=>g.Count()),
                    Math.Sqrt(err/(3*88*128)).ToString("F2"),FlowerTrial.Similarity(a,b).ToString("F4"),Process.GetCurrentProcess().PeakWorkingSet64>>20)+"\n");
                f.Preview.Save(root+"/"+cols+policy+".jpg",ImageFormat.Jpeg);
                if(cols==40&&policy=="QUALITY"&&!first.Map.Tiles.SequenceEqual(f.Map.Tiles))throw new Exception("fixed");
            }
        }
        var m=first.Map;
        var project=initial.P;
        project.Visits.Add(new Visit{Map=m,Star=true,U=.39f,Zoom=2});
        using(var f=initial.Prepare(-1,42,null,ct))if(initial.Hits!=1)throw new Exception("cache");
        for(int i=0;i<6;i++)using(var f=initial.Prepare(i,42,null,ct)){}
        using(var f=initial.Prepare(-1,42,null,ct,null,m))
            if(!f.Map.Tiles.SequenceEqual(m.Tiles))throw new Exception("eviction");
        var r=new LiveProject{Goal=project.Goal,Mode="ランダム",Roots=project.Roots};
        using(var e=new LiveEngine(r,pool,ct))
        using(var a=e.Prepare(-1,99,null,ct))
        using(var b=e.Prepare(-1,777,null,ct)){
            int diff=a.Map.Tiles.Where((v,i)=>b.Map.Tiles[i]!=v).Count();
            if(diff==0)throw new Exception("random");
            File.WriteAllText(root+"/random.txt",diff+"/"+m.Tiles.Length);
            r.Visits.Add(new Visit{Map=a.Map,Zoom=3,U=.35f,Star=true});
            Disk.Save(root+"/resume.pmlive",r,ct);
            var re=Disk.Read<LiveProject>(root+"/resume.pmlive");
            using(var reopened=new LiveEngine(re,pool,ct))
            using(var f=reopened.Prepare(-1,99,null,ct,null,re.Visits[0].Map))
                if(!f.Map.Tiles.SequenceEqual(a.Map.Tiles)||!re.Visits[0].Star||re.Visits[0].Zoom!=3)throw new Exception("resume");
        }
        var old=Disk.Read<Project>("lab/legacy4/test.pml");string[] issues;
        var small=LiveEngine.Scan(old.Files,ct,(s,n)=>{},out issues);
        using(var e=new LiveEngine(new LiveProject{Goal=old.Target,Roots=old.Files},small,ct))
        using(var f=e.Prepare(-1,42,null,ct))File.WriteAllText(root+"/legacy.txt",small.Count+" "+f.Map.Tiles.Length);
        foreach(int px in new[]{48,128,256}){
            string file=root+"/export"+px+(px==48?".jpg":".png");
            initial.Export(m,px,file,false,px==48,ct,n=>{});
            using(var img=Image.FromFile(file)){
                if(img.Width!=px*m.X||img.Height!=px*m.Y)throw new Exception("export");
                File.AppendAllText(root+"/export.txt",img.Size+" "+new FileInfo(file).Length+" bytes "+initial.ExportMs+"ms\n");
            }
        }
        initial.Export(m,128,root+"/blocks",true,false,ct,n=>{});
        using(var stop=new CancellationTokenSource()){
            stop.Cancel();
            try{initial.Export(m,48,root+"/cancel.png",false,false,stop.Token,n=>{});throw new Exception("cancel");}
            catch(OperationCanceledException){}
        }
        DrawBench(root,first,pool);
        File.WriteAllText(root+"/passed.txt","fixed cache eviction random resume legacy export split cancel");
    }
    static void DrawBench(string root,LiveFrame f,List<Photo> pool){
        var m=f.Map;var opt=new Settings();var imgs=new Dictionary<int,Bitmap>();
        foreach(int id in m.Tiles.Distinct())imgs[id]=Images.Load(pool[id],128,128,opt,false,CancellationToken.None);
        using(var target=new Bitmap(960,600))
        using(var g=Graphics.FromImage(target))
        using(var raster=new LiveRaster())
        using(var proc=Process.GetCurrentProcess()){
            g.InterpolationMode=InterpolationMode.Bilinear;
            foreach(char c in "ABCDad"){
                var cpu=proc.TotalProcessorTime;var time=Stopwatch.StartNew();
                for(int i=0;i<30;i++){
                    int d=150+i;
                    if(c=='a'||c=='d'){
                        raster.Start(target.Size,Color.Black);
                        var clip=new RectangleF(0,0,target.Width,target.Height);
                        raster.Paint(f.Preview,new RectangleF(0,0,d*m.X,d*m.Y),1,clip);
                        if(c=='d')raster.Paint(imgs[m.Tiles[0]],new RectangleF(0,0,d,d),1,clip);
                        raster.End();g.DrawImageUnscaled(raster.Canvas,0,0);
                    }
                    if(c=='A'||c=='D')g.DrawImage(f.Preview,new Rectangle(0,0,960,600),0,0,960*40f/d,600*40f/d,GraphicsUnit.Pixel);
                    if(c=='D')g.DrawImage(imgs[m.Tiles[0]],0,0,d,d);
                    if(c=='B'||c=='C')for(int k=0;k<m.Tiles.Length;k++){
                        int x=k%m.X*d,y=k/m.X*d;
                        if(c=='C'&&(x>=960||y>=600))continue;
                        g.DrawImage(imgs[m.Tiles[k]],x,y,d,d);
                    }
                }
                double ms=time.Elapsed.TotalMilliseconds;
                proc.Refresh();
                File.AppendAllText(root+"/draw.txt",string.Format("{0} {1:F1}fps {2:F2}ms {3:F1}%CPU {4}MiB {5}GDI\n",c,30000/ms,ms/30,(proc.TotalProcessorTime-cpu).TotalMilliseconds*100/ms/Environment.ProcessorCount,proc.WorkingSet64>>20,LiveView.Gdi()));
                target.Save(root+"/draw"+(int)c+".jpg",ImageFormat.Jpeg);
            }
        }
        foreach(var b in imgs.Values)b.Dispose();
    }
}
#endif