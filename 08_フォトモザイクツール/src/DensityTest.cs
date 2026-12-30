#if LAB8
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
static partial class LiveTest {
    class Animal112 {public string category {get;set;} public string id {get;set;}}
    static void Extra(string root,List<Photo> photos,string[] roots){
        var ct=CancellationToken.None;
        var p=new LiveProject{Goal=roots[0],Roots=roots,ManualRows=225};
        p.Options.Columns=300;p.Options.Policy="BALANCED";
        using(var e=new LiveEngine(p,photos,ct))
        using(var f=e.Prepare(-1,42,null,ct)){
            string output=root+"/max.jpg";
            e.Export(f.Map,32,output,false,true,ct,n=>{});
            using(var image=Image.FromFile(output)){
                if(image.Size!=new Size(9600,7200))throw new Exception("size");
                File.WriteAllText(root+"/max.txt",image.Size+" "+e.TotalMs+"ms gen "+e.ExportMs+"ms save "+(Process.GetCurrentProcess().PeakWorkingSet64>>20)+" MiB peak\n"+Density.Usage(f.Map,photos));
            }
            using(var part=new Bitmap(576,384)){
                Density.Paint(part,64*60,64*70,f.Map,photos,p.Options,64,ct);
                part.Save(root+"/detail.jpg",ImageFormat.Jpeg);
            }
        }
        var legacy=Disk.Read<LiveProject>("lab/rt11/stress/history.pmlive");
        var paths=LiveEngine.LegacyPaths(legacy);
        string[] errors;
        var pool=LiveEngine.Scan(paths,ct,(s,n)=>{},out errors);
        LiveEngine.Remap(legacy,paths,pool);
        using(var e=new LiveEngine(legacy,pool,ct)){
            var m=legacy.Visits[legacy.Current].Map;
            using(var f=e.Prepare(m.Target,m.Seed,null,ct,null,m))
                File.WriteAllText(root+"/legacy.txt",legacy.Visits.Count+" visits "+pool.Count+" sources "+errors.Length+" errors");
        }
    }
    static void Dense(string root,List<Photo> photos,string[] roots){
        var ct=CancellationToken.None;
        LiveEngine.VerifySample(roots,photos);
        var entries=Disk.Read<Animal112[]>("lab/animal-world/metadata/manifest.json");
        string csv=root+"/performance.csv";
        File.WriteAllText(csv,"target,x,y,n,placeMs,paintMs,totalMs,saveMs,used,utilPct,repeatPct,max,RMSE,SSIM,renderFPS,peakMiB,GDI\n");
        using(var sheet=new Bitmap(1440,740))
        using(var g=Graphics.FromImage(sheet))
        using(var font=new Font("Segoe UI",14)){
            g.Clear(Color.FromArgb(18,30,43));
            int pos=0;
            Action<Bitmap,string> draw=(img,title)=>{
                int x=pos%3*480,y=pos/3*370;pos++;
                g.DrawImage(img,x+5,y+4,470,310);g.DrawString(title,font,Brushes.White,x+10,y+322);
            };
            foreach(string category in new[]{"wild","birds","cats"}){
                int i=Array.FindIndex(entries,a=>a.category==category);
                foreach(int x in category=="wild"?new[]{40,80,100,200,300}:new[]{100}){
                    var p=new LiveProject{Goal=roots[i],Roots=roots};
                    p.Options.Columns=x;
                    using(var e=new LiveEngine(p,photos,ct))
                    using(var f=e.Prepare(-1,42,null,ct))
                    using(var a=Images.Scale(f.Original,128,88,p.Options,true))
                    using(var b=Images.Scale(f.Preview,128,88,p.Options,true))
                    using(var raster=new LiveRaster()){
                        var m=f.Map;
                        if(category=="wild"){
                            if(x==40)draw(f.Original,"Original");
                            if(x!=80)draw(f.Preview,x+" x "+m.Y+"   /   "+m.Tiles.Length);
                            if(x==300){
                                using(var part=f.Preview.Clone(new Rectangle(f.Preview.Width/2, f.Preview.Height/2, 152,100),f.Preview.PixelFormat))draw(part,"300 columns  /  detail");
                            }
                        }
                        double err=0;
                        for(int y=0;y<88;y++)for(int j=0;j<128;j++){
                            var l=a.GetPixel(j,y);var r=b.GetPixel(j,y);
                            err+=Math.Pow(l.R-r.R,2)+Math.Pow(l.G-r.G,2)+Math.Pow(l.B-r.B,2);
                        }
                        var groups=m.Tiles.GroupBy(id=>id).ToArray();
                        var sw=Stopwatch.StartNew();
                        for(int j=0;j<20;j++){
                            raster.Start(new Size(960,600),Color.Black);
                            raster.Paint(f.Preview,new RectangleF(0,0,960+10*j,600+6*j),1,new RectangleF(0,0,960,600));raster.End();
                        }
                        sw.Stop();
                        string temp=root+"/"+category+x+".jpg";
                        e.Export(m,16,temp,false,true,ct,n=>{});
                        using(var img=Image.FromFile(temp))if(img.Width!=16*x)throw new Exception("jpeg");
                        File.AppendAllText(csv,string.Join(",",category,x,m.Y,m.Tiles.Length,e.PlaceMs,e.PaintMs,e.TotalMs,e.ExportMs,groups.Length,(100d*groups.Length/photos.Count).ToString("F2"),(100-100d*groups.Length/m.Tiles.Length).ToString("F2"),groups.Max(q=>q.Count()),Math.Sqrt(err/33792).ToString("F2"),FlowerTrial.Similarity(a,b).ToString("F4"),(20000/sw.Elapsed.TotalMilliseconds).ToString("F1"),Process.GetCurrentProcess().PeakWorkingSet64>>20,LiveView.Gdi())+"\n");
                    }
                }
            }
            sheet.Save(root+"/comparison.jpg",ImageFormat.Jpeg);
        }
        foreach(int cap in new[]{1,4,250}){
            var p=new LiveProject{Roots=roots,Goal=roots[0],ManualRows=cap==250?225:cap==1?12:30};
            p.Options.Columns=cap==250?300:cap==1?20:36;p.Options.Limit=cap;
            if(cap==1)p.Options.Policy="UNIQUE";
            using(var e=new LiveEngine(p,photos,ct))
            using(var f=e.Prepare(-1,42,null,ct)){
                if(f.Map.Tiles.GroupBy(k=>k).Max(g=>g.Count())>cap)throw new Exception("limit");
                File.AppendAllText(root+"/limits.txt",cap+" "+f.Map.Tiles.Length+" OK\n");
                if(cap==250){
                    e.Export(f.Map,16,root+"/split",true,false,ct,n=>{});
                    using(var stop=new CancellationTokenSource()){
                        try{e.Export(f.Map,64,root+"/cancel",true,false,stop.Token,n=>stop.Cancel());throw new Exception("cancel");}catch(OperationCanceledException){}
                    }
                }
            }
        }
        try{Density.Check(40,30,270,new Settings{Policy="UNIQUE"});throw new Exception("unique");}catch(IOException){}
        if(Density.Single(19200,14400))throw new Exception("memory");
        File.AppendAllText(root+"/limits.txt","split cancel impossible size PASS");
    }
}
#endif