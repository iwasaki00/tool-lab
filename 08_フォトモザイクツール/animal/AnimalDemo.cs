using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Threading;

class AnimalDemo {
    public class Entry { public string id,sha256,term,category,license,title; }
    static CancellationToken ct=CancellationToken.None;
    static string home=Path.GetFullPath("lab/animal-world"), output=Path.GetFullPath("artifacts/animal-world");
    static void Progress(string s,int n){if(n%10==0)Console.WriteLine(s+" "+n);}
    static int Main(string[] args){try{Run(args);return 0;}catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}}
    static void Run(string[] args){
        var entries=Disk.Read<List<Entry>>(home+"/metadata/manifest.json");
        var ok=entries.ToDictionary(e=>e.sha256);
        var n=entries.Count;
        if(ok.Values.Any(e=>e.license!="CC0 1.0"))throw new Exception("License");
        var folder=output+"/mosaics/"+n;
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory(output+"/reports");
        Images.Cache=home+"/cache";
        using(var b=new PhotoBank(home+"/bank")){
            b.Register(home+"/photos",false);
            var ids=new HashSet<string>(entries.Select(e=>e.id));
            foreach(string file in Directory.GetFiles(home+"/photos","*.jpg"))
                if(!ids.Contains(Path.GetFileNameWithoutExtension(file)))b.Register(file,true);
                else if(b.Roots.ContainsKey(Path.GetFullPath(file)))b.Register(file,false);
            b.Scan(ct,Progress);
            var photos=b.Available().Select(r=>r.P).Where(p=>ok.ContainsKey(p.Id)).ToList();
            if(photos.Count!=n)throw new Exception("Bank mismatch "+photos.Count+"/"+n);
            string paletteFile=output+"/reports/colors"+n+".json";
            var palette=photos.Select(p=>new {id=ok[p.Id].id,rgb=p.Average}).ToArray();
            if(!File.Exists(paletteFile))Disk.Save(paletteFile,palette,ct);
            else if(File.ReadAllText(paletteFile)!=Disk.Json().Serialize(palette))throw new Exception("Palette differs; use a fresh output folder.");
            Console.WriteLine("Bank OK "+n);
            if(args[0]=="scan")return;
            var chosen=File.ReadAllLines(home+"/targets.txt").Where(x=>x.Length>0).Select(x=>entries.Single(e=>e.id==x).sha256).ToList();
            if(args[0]=="compare"){
                var results=new List<object>();
                foreach(var id in chosen.Take(n<1000?1:10)){
                    var target=photos.Single(p=>p.Id==id);
                    foreach(string test in (id==chosen[0]&&n>100?"20:35:QUALITY 40:0:QUALITY 40:25:QUALITY 40:35:QUALITY 40:50:QUALITY 40:-1:QUALITY 40:35:BALANCED 40:35:STUDIO 80:35:STUDIO 100:35:STUDIO":"40:35:QUALITY 80:35:STUDIO").Split(' ')){
                        var a=test.Split(':');int cols=int.Parse(a[0]),t=int.Parse(a[1]);
                        var o=new Settings{Columns=cols,Rows=cols*3/4,Pixels=32,Candidates=64,Policy=a[2],Diversity=70,Strict=true,Tint=t<0?35:t,AutoTint=t<0,Correction=t<0?4:0};
                        string file=ok[id].id+"-"+test.Replace(':','_');
                        using(var r=Engine.Make(target,photos,o,"demo",ct,v=>{}))
                        using(var actual=Images.Scale(r.Canvas,128,96,o,true))
                        using(var goal=Images.Load(target,128,96,o,true,ct)){
                            r.Canvas.Save(folder+"/"+file+".jpg",ImageFormat.Jpeg);
                            Disk.Save(folder+"/"+file+".json",r.Map,ct);
                            results.Add(new {file,id=ok[id].id,n,cols,t,policy=a[2],r.Used,r.Error,ssim=FlowerTrial.Similarity(goal,actual),r.Milliseconds});
                            Console.WriteLine(file+" "+r.Error+" "+r.Used);
                        }
                    }
                }
                Disk.Save(output+"/reports/comparison"+n+".json",results,ct);
                return;
            }
            if(args[0]!="world"||n!=1000||chosen.Count!=100)throw new Exception("100 targets and 1000 approved photos required");
            if(Directory.Exists(output+"/web"))throw new Exception("Web output exists");
            if(entries.Any(e=>e.sha256!=photos.Single(p=>p.Id==e.sha256).Id ||
               Path.GetFileNameWithoutExtension(photos.Single(p=>p.Id==e.sha256).Path)!=e.id))throw new Exception("Unexpected material");
            foreach(var p in photos){b.Flags(p.Id).Allowed=true;b.SaveInfo(p.Id);}
            var w=new BankWorld{Name="ANIMAL WORLD",Count=100,Strategy=6};
            w.Options=new Settings{Columns=48,Rows=36,Pixels=32,Candidates=64,Policy="STUDIO",Diversity=70,Strict=true,Tint=35};
            w.Init(b,chosen,true);
            w.Pool=photos.Select(p=>p.Id).ToList();
            w.Generate(b,ct,Progress);
            var shelf=Shelf.Open(w.Folder);
            long links=0,self=0,tiles=0;
            foreach(var item in shelf.Works){
                item.Name=ok[item.TargetId].title.Split('/')[0].Trim();
                int automatic,broken;
                var m=shelf.Linked(item,shelf.Works,out automatic,out broken);
                if(broken!=0)throw new Exception("Broken link");
                foreach(var c in m.Cells){
                    tiles++;
                    if(string.IsNullOrEmpty(c.NextWorkId))continue;
                    links++;
                    if(c.NextWorkId==item.Id)self++;
                    if(shelf.Works.Single(u=>u.Id==c.NextWorkId).TargetId!=c.MaterialId)throw new Exception("Invalid link");
                }
            }
            shelf.Save();
            w.Export(b,output+"/web",ct,Progress);
            Disk.Save(output+"/reports/world.json",new{w.Id,w.Count,w.Reached,w.Connected,w.Used,w.Rmse,w.Elapsed,w.WebBytes,links,self,tiles,w.Summary},ct);
            Console.WriteLine(w.Summary);
        }
    }
}
