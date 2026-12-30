using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;

static partial class BankTrial {
    public static string Csv(params object[] values){return string.Join(",",values.Select(x=>Convert.ToString(x,CultureInfo.InvariantCulture)));}
    public static string Benchmark(Photo target,List<Photo> bank,CancellationToken token,Action<string,int> progress,bool searchOnly=false){
        var lines=new List<string>{"available,tiles,theoryPct,policy,k,tint,meanTint,used,usedPct,unused,maxUses,countSD,similarRepeats,near,rmse,ssim,texture,searchMs,totalMs,peakMiB"};
        var o=new Settings{Columns=32,Rows=24,Pixels=24,Tint=35,Strict=true};
        int n=o.Columns*o.Rows;
        var cases=new List<Settings>();
        foreach(int k in new[]{0,16,64,256})cases.Add(new Settings{Candidates=k,Tint=35});
        if(!searchOnly){
            foreach(var mode in PhotoSearch.Policies.Skip(1))cases.Add(new Settings{Policy=mode,Candidates=64,Tint=35});
            foreach(int v in new[]{0,25,50,-2,-1})cases.Add(new Settings{Candidates=64,Tint=Math.Max(0,v),AutoTint=v<0,Reselect=v!=-2});
        }
        using(var reference=Images.Load(target,o.Columns*4,o.Rows*4,o,true,token)){
            foreach(var c in cases){
                token.ThrowIfCancellationRequested();
                o.Policy=c.Policy;o.Candidates=c.Candidates;o.Tint=c.Tint;o.AutoTint=c.AutoTint;o.Reselect=c.Reselect;
                string warning=Engine.Warning(o,bank.Count);
                if(warning!=null){lines.Add(Csv(bank.Count,n,"",o.Policy,warning));continue;}
                using(var r=Engine.Make(target,bank,o,"comparison",token,v=>{}))
                using(var actual=Images.Scale(r.Canvas,o.Columns*4,o.Rows*4,o,true)){
                    var freq=r.Map.Cells.GroupBy(x=>x.MaterialId).ToDictionary(g=>g.Key,g=>g.Count());
                    var used=bank.Where(p=>freq.ContainsKey(p.Id)).ToArray();
                    int repeats=used.Length-used.Select(p=>p.Family??p.Id).Distinct().Count();
                    double std=Math.Sqrt(freq.Values.Sum(v=>(double)v*v)/bank.Count-Math.Pow(n/(double)bank.Count,2));
                    lines.Add(Csv(bank.Count,n,Math.Min(100,n*100d/bank.Count),o.Policy,o.Candidates,o.AutoTint?(o.Reselect?"auto":"autoSame"):o.Tint.ToString(),r.Map.Cells.Average(x=>x.TintPercent),r.Used,100d*r.Used/bank.Count,bank.Count-r.Used,freq.Values.Max(),std,repeats,FlowerTrial.Near(r.Map),r.Error,FlowerTrial.Similarity(reference,actual),FlowerTrial.Texture(r.Canvas),r.SearchMs,r.Milliseconds,Process.GetCurrentProcess().PeakWorkingSet64/1048576d));
                }
                progress("配置比較 "+o.Policy,lines.Count*100/(cases.Count+1));
            }
        }
        return string.Join("\r\n",lines)+"\r\n";
    }
    static void AnalyseWorld(PhotoBank b,int count,string mode,bool export,string file){
        var world=new BankWorld{Name="PRISM "+count,Count=count,Strategy=1,Options=new Settings{Candidates=64,Columns=16,Rows=12,Pixels=32,Tint=35,Policy=mode,Strict=true,AutoTint=export}};
        world.Init(b,new string[0]);var watch=Stopwatch.StartNew();
        world.Generate(b,ct,quiet);
        var elapsed=watch.ElapsedMilliseconds;
        if(export){
            bool denied=false;try{world.Scope(b);}catch{denied=true;}Require(denied,"permission gate");
            foreach(var id in world.Pool){b.Flags(id).Allowed=true;b.SaveInfo(id);}
            string dir=count==100?Path.GetFullPath("bank100"):Path.Combine(lab,file+"-web-"+world.Id);
            world.Export(b,dir,ct,quiet);
            Require(Publication.Verify(dir).EndsWith(" 0 件"),"checksums");
            foreach(var path in Directory.GetFiles(dir,"*.json")){
                string json=File.ReadAllText(path);
                Require(!json.Contains(":\\\\")&&!json.Contains("GPS")&&!json.Contains("EXIF")&&!json.Contains("Thumb"),"private metadata");
            }
            foreach(var id in world.Pool){b.Flags(id).Allowed=false;b.SaveInfo(id);}
        }
        Write(file,count,mode,world.Used,world.Reached,world.Connected,world.Rmse,elapsed,watch.ElapsedMilliseconds,world.LocalBytes,world.WebBytes,Process.GetCurrentProcess().PeakWorkingSet64/1048576d);
    }
    public static int Run(string mode){
        try{
            var mass=Path.Combine(lab,"mass");
            if(mode=="codecs")CodecCheck();else if(mode=="lifecycle")Lifecycle();else if(mode=="features")Synthetic();else if(mode=="flowers"||mode=="tint"){
                string src=Path.GetFullPath("lab/v4-photos/flower_photos");
                var list=File.ReadAllLines("evidence/v0.4/flowers/CREDITS.txt");
                using(var b=new PhotoBank(Path.Combine(lab,"flowers"))){
                    foreach(string line in list.Skip(7).Take(1000))b.Register(Path.Combine(src,line.Split(' ')[0]),false);
                    b.Scan(ct,quiet);var photos=b.Available().Select(r=>r.P).ToList();
                    Require(photos.Count==1000,"1000 photos");
                    bool hit;var target=Images.Analyze(Path.Combine(src,list[5].Split(' ')[0]),new Settings(),ct,out hit);
                    File.WriteAllText(Path.Combine(outdir,mode+".csv"),Benchmark(target,photos,ct,quiet));
                    if(mode=="tint")return 0;
                    Write("network","count","policy","used","reach","strong","rmse","ms","total","bytes","web","peakMiB");
                    foreach(string policy in PhotoSearch.Policies)AnalyseWorld(b,10,policy,false,"network");
                }
            }else if(mode=="search"){
                using(var b=new PhotoBank(mass)){
                    var all=b.Available().Select(r=>r.P).ToList();Require(all.Count==10000,"missing 10k");
                    var target=all[9999];
                    foreach(int n in new[]{1000,5000,10000})for(int i=1;i<=2;i++)
                        File.WriteAllText(Path.Combine(outdir,"search"+n+"-"+i+".csv"),Benchmark(target,all.Take(n).ToList(),ct,quiet,true));
                }
            }else if(mode=="worlds"){
                using(var b=new PhotoBank(Path.Combine(lab,"demoBank-final"))){
                    b.Register(Path.Combine(lab,"scale","1"),false);b.Scan(ct,quiet);
                    Write("auto","count","policy","used","reach","strong","rmse","ms","total","bytes","web","peakMiB");
                    foreach(int n in new[]{10,30,100})AnalyseWorld(b,n,"BALANCED",true,"auto");
                }
            }
            return 0;
        }catch(Exception e){File.WriteAllText(Path.Combine(outdir,mode+"-error.txt"),e.ToString());return 1;}
    }
}
