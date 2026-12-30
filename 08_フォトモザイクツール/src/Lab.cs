using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using System.Linq;

static class Lab {
    static Color Shade(Random r){return Color.FromArgb(r.Next(256),r.Next(256),r.Next(256));}
    public static Project Create(string root,int count,CancellationToken ct,Action<int> progress){
        string dir=Path.Combine(root,"Lab-"+Guid.NewGuid().ToString("N").Substring(0,10));
        Directory.CreateDirectory(dir);
        var p=new Project{Files=new string[count],Target=Path.Combine(dir,"target.png")};
        Random r=new Random(231);
        using(var b=new Bitmap(960,720))
        using(var g=Graphics.FromImage(b)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var sky=new LinearGradientBrush(new Rectangle(0,0,960,480),Color.FromArgb(39,70,145),Color.FromArgb(255,148,102),90f))
                g.FillRectangle(sky,0,0,960,480);
            g.FillEllipse(Brushes.LemonChiffon,570,110,226,226);
            g.FillPolygon(Brushes.SlateBlue,new[]{new Point(0,330),new Point(200,148),new Point(480,404),new Point(870,214),new Point(960,300),new Point(960,490),new Point(0,490)});
            using(var mountain=new SolidBrush(Color.FromArgb(32,49,89)))
                g.FillPolygon(mountain,new[]{new Point(0,240),new Point(400,440),new Point(750,350),new Point(960,280),new Point(960,500),new Point(0,500)});
            using(var sea=new LinearGradientBrush(new Rectangle(0,480,960,240),Color.Coral,Color.MidnightBlue,90f))
                g.FillRectangle(sea,0,480,960,240);
            for(int i=0;i<28;i++)g.FillRectangle(Brushes.PeachPuff,r.Next(510,710),r.Next(484,697),r.Next(20,130),4);
            g.FillPolygon(Brushes.WhiteSmoke,new[]{new Point(162,520),new Point(315,325),new Point(315,520)});
            g.FillPolygon(Brushes.OrangeRed,new[]{new Point(328,520),new Point(328,355),new Point(430,520)});
            g.FillPolygon(Brushes.MidnightBlue,new[]{new Point(130,536),new Point(466,536),new Point(420,580),new Point(186,580)});
            Disk.Write(p.Target,s=>b.Save(s,ImageFormat.Png),ct);
        }
        for(int i=0;i<count;i++){
            ct.ThrowIfCancellationRequested();
            p.Files[i]=Path.Combine(dir,i.ToString("D4")+".png");
            using(var b=new Bitmap(144,120))
            using(var g=Graphics.FromImage(b)){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                var c=Shade(r);g.Clear(c);
                using(var brush=new SolidBrush(Color.FromArgb(r.Next(40,240),Shade(r)))){
                    int x=r.Next(-52,80),y=r.Next(-45,75);
                    if(i%3==0)g.FillEllipse(brush,x,y,111,111);
                    else if(i%3==1)g.FillRectangle(brush,x,y,123,96);
                    else g.FillPolygon(brush,new[]{new Point(0,y),new Point(144,120-y),new Point(144,120),new Point(0,120)});
                }
                using(var pen=new Pen(Color.FromArgb(75,Shade(r)),6))g.DrawEllipse(pen,22,10,100,100);
                Disk.Write(p.Files[i],s=>b.Save(s,ImageFormat.Png),ct);
            }
            if(i%10==0)progress(i*100/count);
        }
        return p;
    }
    public static string Memory(){
        using(var proc=Process.GetCurrentProcess())return string.Format("ワーキングセット  現在 {0:N1} MiB   最大 {1:N1} MiB",proc.WorkingSet64/1048576d,proc.PeakWorkingSet64/1048576d);
    }
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    public static void Run(MainWindow window,string dir){
        Directory.CreateDirectory(dir);
        Images.Cache=Path.Combine(dir,"cache");
        CancellationToken ct=CancellationToken.None;
        Action<int> progress=i=>{};
        var p=Create(dir,1000,ct,progress);
        string project=Path.Combine(dir,"test.pml");
        Disk.Save(project,p,ct);p=Disk.Read<Project>(project);
        var o=p.Options;bool hit;
        var target=Images.Analyze(p.Target,o,ct,out hit);
        var list=new List<Photo>();
        using(var log=new StreamWriter(Path.Combine(dir,"results.txt"),false,System.Text.Encoding.UTF8)){
            log.AutoFlush=true;
            foreach(int count in new[]{100,500,1000}){
                var sw=Stopwatch.StartNew();int hits=0;list.Clear();
                foreach(string f in p.Files.Take(count)){list.Add(Images.Analyze(f,o,ct,out hit));if(hit)hits++;}
                Check(list.Select(a=>a.Id).Distinct().Count()==count,"unique");
                log.WriteLine("{0} images, analysis {1} ms, cache {2}",count,sw.ElapsedMilliseconds,hits);
                foreach(int m in new[]{1,2,4}){
                    o.Mode=m;
                    var res=Engine.Make(target,list,o,p.WorkId,ct,progress);
                    log.WriteLine(res.Report()+"    "+Memory());
                    if(count==1000){
                        string path=Path.Combine(dir,"mode"+m+".png");
                        Disk.Write(path,s=>res.Canvas.Save(s,ImageFormat.Png),ct);
                        using(var check=new Bitmap(path))Check(check.Width==1920&&check.Height==1440,"png");
                        if(m==4){
                            string jpg=Path.Combine(dir,"sample.jpg"),json=Path.Combine(dir,"layout.json");
                            Disk.Write(jpg,s=>res.Canvas.Save(s,ImageFormat.Jpeg),ct);
                            using(var check=new Bitmap(jpg))Check(check.Height==1440,"jpeg");
                            Disk.Save(json,res.Map,ct);
                            Check(Disk.Read<LayoutData>(json).Cells.Count==1200&&!File.ReadAllText(json).Contains("Path"),"json");
                            window.CaptureTest(p,target,list,res,dir);
                            log.WriteLine("PNG {0} bytes JPEG {1} bytes",new FileInfo(path).Length,new FileInfo(jpg).Length);
                            continue;
                        }
                    }
                    res.Dispose();
                }
            }
            File.Copy(p.Target,Path.Combine(dir,"target.png"));
            string img=Path.Combine(dir,"unknown.img");File.Copy(p.Files[0],img);
            Check(Images.Analyze(img,o,ct,out hit).Id==list[0].Id&&hit,"IMG");
            foreach(var fmt in new[]{ImageFormat.Bmp,ImageFormat.Gif,ImageFormat.Tiff,ImageFormat.Jpeg}){
                string f=Path.Combine(dir,fmt.ToString()+".img");
                using(var b=new Bitmap(p.Files[0]))b.Save(f,fmt);
                Check(Images.Analyze(f,o,ct,out hit).Width==144,"decode");
            }
            bool failed=false;
            try{Images.Analyze(project,o,ct,out hit);}catch{failed=true;}Check(failed,"invalid");
            try{Disk.Save(project,new object(),ct);throw new Exception("overwrite");}catch(IOException){}
            Check(Disk.Read<Project>(project).Files.Length==1000,"project");
            o.Limit=1;Check(Engine.Warning(o,1000)!=null,"limit");
            o.Limit=0;
            try{using(var a=Engine.Make(target,list,o,p.WorkId,new CancellationToken(true),progress))throw new Exception("cancel");}catch(OperationCanceledException){}
            using(var source=new CancellationTokenSource()){
                try{using(var a=Engine.Make(target,list,o,p.WorkId,source.Token,v=>{if(v>=10)source.Cancel();}))throw new Exception("mid cancel");}
                catch(OperationCanceledException){}
                string partial=Path.Combine(dir,"cancel.json");
                try{Disk.Save(partial,p,source.Token);throw new Exception("cancel save");}catch(OperationCanceledException){}
                Check(!File.Exists(partial)&&Directory.GetFiles(dir,"*.part").Length==0,"partial");
            }
            o.Columns=o.Rows=400;o.Pixels=512;Check(Engine.Warning(o,1000)!=null,"memory safety");
            o.Columns=3;o.Rows=2;o.Pixels=160;o.Limit=3;o.Fit=true;
            var pair=p.Files.Take(2).Select(f=>{bool cache;return Images.Analyze(f,o,ct,out cache);}).ToList();
            using(var a=Engine.Make(target,pair,o,p.WorkId,ct,progress)){
                Check(a.Map.Cells.GroupBy(c=>c.MaterialId).All(g=>g.Count()==3)&&a.Relaxed>0,"hard limit");
            }
            log.WriteLine("PASS");
        }
    }
}
