using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;

static partial class BankTrial {
    static CancellationToken ct=CancellationToken.None;
    static string lab=Path.GetFullPath("lab/v5"),outdir=Path.GetFullPath("evidence/v0.5");
    static Action<string,int> quiet=(x,y)=>{};
    static void Write(string file,params object[] values){
        File.AppendAllText(Path.Combine(outdir,file+".csv"),string.Join(",",values.Select(x=>Convert.ToString(x,System.Globalization.CultureInfo.InvariantCulture)))+"\r\n");
    }
    static long Size(string dir){return Directory.GetFiles(dir,"*",SearchOption.AllDirectories).Sum(f=>new FileInfo(f).Length);}
    static void Require(bool condition,string name){if(!condition)throw new Exception(name);}
    public static int Scale(string test){
        try{
            if(test.IndexOfAny(Path.GetInvalidFileNameChars())>=0||test.Contains(".."))throw new Exception("invalid test name");
            string dir=Path.Combine(lab,test);Directory.CreateDirectory(outdir);
            if(test=="restart-1"||test=="restart-5"||test=="restart-10"){
                int n=int.Parse(test.Substring(8));
                var timer=Stopwatch.StartNew();
                using(var b=new PhotoBank(Path.Combine(lab,"cold-"+n))){
                    double ms=timer.Elapsed.TotalMilliseconds;
                    Require(b.Rows.Count==1000*n,"restore rows");
                    Write("restart",b.Rows.Count,ms,Process.GetCurrentProcess().PeakWorkingSet64/1048576d);
                }
                return 0;
            }
            if(test.StartsWith("formats")||test.StartsWith("similar")){
                using(var bank=new PhotoBank(dir+"-db")){
                    bank.Register(Path.Combine(lab,test.Split('-')[0]),false);bank.Scan(ct,quiet);
                    var original=bank.Rows.Values.FirstOrDefault(r=>r.Path.EndsWith("original.png"));
                    Write(test,"file","format","size","ms","exact","pixels","dHash","pHash","group","error");
                    foreach(var r in bank.Rows.Values){
                        var p=r.P;var o=original==null?p:original.P;
                        Write(test,Path.GetFileName(r.Path),p==null?"":p.Format,p==null?"":p.Width+"x"+p.Height,Math.Round(r.Millis,2),p!=null&&p.Id==o.Id,p!=null&&p.PixelHash==o.PixelHash,p==null?-1:PhotoBank.Bits(p.DHash^o.DHash),p==null?-1:PhotoBank.Bits(p.PHash^o.PHash),original!=null&&original.Group==r.Group,(r.Error??"").Replace(","," "));
                    }
                }
                return 0;
            }
            Write(test,"count","added","analysisMs","deltaMs","reopenMs","peakMiB","dbBytes","cacheBytes","cpuPercent");
            foreach(var stage in new[]{"1","5","10"}){
                if(test=="cold")dir=Path.Combine(lab,"cold-"+stage);
                var proc=Process.GetCurrentProcess();var watch=Stopwatch.StartNew();var cpu=proc.TotalProcessorTime;
                double initial,delta,usage;int added;
                using(var bank=new PhotoBank(dir)){
                    foreach(var subset in new[]{"1","5","10"})if(stage==subset||(test=="cold"&&int.Parse(subset)<=int.Parse(stage)))bank.Register(Path.Combine(lab,"scale",subset),false);
                    bank.Scan(ct,quiet);
                    initial=watch.Elapsed.TotalMilliseconds;added=bank.Added;
                    usage=(proc.TotalProcessorTime-cpu).TotalMilliseconds*100/(initial*Environment.ProcessorCount);
                    watch.Restart();bank.Scan(ct,quiet);delta=watch.Elapsed.TotalMilliseconds;
                    Require(bank.Skipped==int.Parse(stage)*1000&&bank.Failed==0,"delta "+stage+" "+bank.Skipped+" "+string.Join(";",bank.Issues.Take(3)));
                }
                watch.Restart();
                using(var bank=new PhotoBank(dir)){
                    double restore=watch.Elapsed.TotalMilliseconds;
                    Write(test,bank.Rows.Count,added,initial,delta,restore,proc.PeakWorkingSet64/1048576d,new FileInfo(Path.Combine(dir,"bank.sqlite")).Length,Size(Path.Combine(dir,"thumbs")),usage);
                }
            }
            return 0;
        }catch(Exception e){File.WriteAllText(Path.Combine(outdir,test+"-error.txt"),e.ToString());return 1;}
    }
}
