using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Drawing;

static partial class BankTrial {
    static void Lifecycle(){
        string path=Path.Combine(lab,"lifecycle-"+Guid.NewGuid().ToString("N"));
        var tests=new List<string>();
        Action<bool,string> check=(ok,k)=>{Require(ok,k);tests.Add(k+" OK");};
        string root=Path.Combine(lab,"scale","1");
        string id=null;
        using(var b=new PhotoBank(path)){
            b.Register(root,false);
            using(var abort=new CancellationTokenSource()){
                try{b.Scan(abort.Token,(s,i)=>{if(i>=3)abort.Cancel();});throw new Exception("not cancelled");}
                catch(OperationCanceledException){check(b.Rows.Count>=30&&b.Rows.Count<1000,"checkpoint");}
            }
            b.Register(root,true);
            var rows=b.Rows.Values.ToList();
            foreach(var row in rows)b.Register(row.Path,false);
            // Keep a small set independent of the benchmark content. Never modify source files.
            b.Roots.Remove(root);b.Db.Remove("root",root);
            id=rows.First().P.Id;b.Flags(id).Tags="花,自然";b.Flags(id).Preferred=true;b.SaveInfo(id);
        }
        using(var b=new PhotoBank(path)){
            b.Scan(ct,quiet);check(b.Skipped==b.Rows.Count&&b.Flags(id).Preferred&&b.Flags(id).Tags=="花,自然","restart and unchanged scan");
            var r=b.Rows.Values.First();
            r.Modified="simulated stale timestamp";
            b.Scan(ct,quiet);check(b.Updated==1,"single changed timestamp");
            string thumb=r.P.Thumb;b.Scan(ct,quiet,true,r.Path);
            check(b.Rows[r.Path].P.Thumb!=thumb,"individual rebuild");
            string missing=Path.Combine(path,"absent.jpg");
            var stale=new BankRow{Path=missing,P=r.P};b.Rows[missing]=stale;b.Scan(ct,quiet);
            check(stale.Missing&&b.Available().Any(v=>v.P.Id==r.P.Id),"missing and SHA relink");
            b.Forget(missing);b.Forget(r.Path);
            check(File.Exists(r.Path)&&!b.Available().Any(v=>v.Path==r.Path),"unregister leaves original");
            b.Register(r.Path,false);b.Scan(ct,quiet);
            var pool=b.Available().Select(v=>v.P).ToArray();
            for(int strategy=0;strategy<7;strategy++){
                var ids=pool.Take(strategy==6?5:1).Select(p=>p.Id).ToArray();
                var a=BankWorld.SelectTargets(b,pool,5,strategy,18,ids);
                var c=BankWorld.SelectTargets(b,pool,5,strategy,18,ids);
                check(a.SequenceEqual(c)&&a.Distinct().Count()==5&&a[0].Id==ids[0],"strategy "+strategy);
            }
            check(Engine.Warning(new Settings{Policy="UNIQUE"},pool.Length)!=null,"unique shortfall");
            var world=new BankWorld{Name="test",Count=3,Options=new Settings{AutoTint=true,MaxTint=19,Columns=6,Rows=4,Pixels=24,Policy="UNIQUE",Candidates=5,Strict=true}};
            world.Init(b,new string[0]);world.Generate(b,ct,quiet);
            var shelf=Shelf.Open(world.Folder);
            foreach(var w in shelf.Works){
                var m=Disk.Read<LayoutData>(shelf.FileOf(w,".json"));
                check(m.Cells.All(c=>c.TintPercent<=19)&&m.Cells.Select(c=>c.MaterialId).Distinct().Count()==24,"unique and tint after link");
            }
            var copy=world.Copy(b);copy.Append(b,1);copy.Generate(b,ct,quiet);
            check(copy.Ready==4&&world.Ready==3&&copy.Id!=world.Id,"independent copy and append");
            var prev=Shelf.Open(copy.Folder).Works[1].Revision;
            copy.Generate(b,ct,quiet,1);
            check(Shelf.Open(copy.Folder).Works[1].Revision!=prev&&BankWorld.List(b).Count==2,"partial regeneration");
            bool rejected=false;try{world.Scope(b);}catch{rejected=true;}check(rejected,"denied export");
            foreach(var p in pool)b.Flags(p.Id).Allowed=true;
            check(world.Scope(b).Count>0,"explicit scope");
            b.Flags(world.Start).Allowed=false;rejected=false;try{world.Scope(b);}catch{rejected=true;}check(rejected,"revoked target");
        }
        File.WriteAllLines(Path.Combine(outdir,"lifecycle.txt"),tests);
    }
    static void Synthetic(){
        var rnd=new Random(245);
        var photos=Enumerable.Range(0,50000).Select(i=>new Photo{Average=rnd.Next(16777216),Detail=Enumerable.Range(0,16).Select(j=>rnd.Next(16777216)).ToArray()}).ToList();
        for(int pass=0;pass<2;pass++)foreach(int k in new[]{0,16,64,256}){
            var options=new Settings{Candidates=k,Distance=0};var counts=new int[photos.Count];
            var watch=Stopwatch.StartNew();var tree=new PhotoSearch(photos,options);
            double built=watch.Elapsed.TotalMilliseconds;long sum=0;
            for(int q=0;q<256;q++)sum+=tree.Pick(photos[q].Detail,photos[q].Average,counts,null,0,0,0,false);
            Write("features",pass,k,built,watch.Elapsed.TotalMilliseconds,sum,Process.GetCurrentProcess().PeakWorkingSet64/1048576d);
        }
    }
}
