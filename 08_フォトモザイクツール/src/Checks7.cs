using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Diagnostics;
using System.Text;


static partial class Trial7 {

    static void Validate7(PhotoBank b){
        foreach(var w in BankWorld.List(b).Where(a=>a.Count>=300)){
            var s=Shelf.Open(w.Folder);var plan=new Placement(s,true);int errors=0;
            foreach(var work in s.Works){
                var map=plan.Original[work.Id];var o=work.Config.Options;
                for(int i=0;i<map.Cells.Count;i++){
                    var c=map.Cells[i];for(int j=Math.Max(0,c.Row-o.Distance);j<=c.Row;j++)
                    for(int k=Math.Max(0,c.Column-o.Distance);k<=Math.Min(o.Columns-1,c.Column+o.Distance);k++)
                        if(j*o.Columns+k<i&&map.Cells[j*o.Columns+k].MaterialId==c.MaterialId)errors++;
                }
            }
            Check(errors==0&&plan.Before.Valid==plan.Before.Set&&w.Scope(b).All(id=>b.Flags(id).Allowed),"scope links spacing "+w.Count);
        }
        var folder=File.ReadAllText("lab/v7/current.txt");
        using(var sample=new PhotoBank(folder)){
            var world=BankWorld.List(sample).First(a=>a.Count==13);var doc=new Studio(sample,world,0);
            var choices=new List<Option7>();var selection=Enumerable.Range(0,doc.M.Cells.Count).ToArray();
            for(int i=0;i<=4;i++){
                var a=new Option7{Run=new Studio.Run{Trials=35,Frequency=i*3,Quality=100-i*15,Diversity=i*25}};
                if(i!=0)doc.Improve(selection,a.Run,q=>{});
                using(a.Render(doc,true)){}choices.Add(a);
                Check(!a.Run.Delta.ContainsKey(0)&&a.Run.Delta.All(k=>doc.M.Cells[k.Key].NextWorkId==null||doc.M.Cells[k.Key].NextWorkId==k.Value.NextWorkId),"optimizer lock and links "+i);
            }
            File.WriteAllLines("evidence/v0.7/optimizer.txt",Option7.Rank(choices,5,1).Select(a=>a.ToString()));
            foreach(int mode in new[]{0,2}){
                var backup=Vault7.Save(sample,mode,mode==2,ct);var path=Vault7.Restore(sample,backup,folder,ct);
                using(var copy=new PhotoBank(path)){
                    var w=BankWorld.List(copy).First(a=>a.Count==13);var target=new Studio(copy,w,0);
                    Check(target.M.Cells[0].Locked&&File.Exists(target.Shelf.FileOf(target.W,".jpg")),"vault "+mode);
                    if(mode==2)Check(copy.Available().Count()==100&&copy.Available().All(x=>x.Path.StartsWith(path)&&File.Exists(x.Path)),"migration files");
                    var previous=target.M.Cells[1].Copy();previous.Weight=3;target.Apply(new Dictionary<int,Cell>{{1,previous}});target.Save();
                    var reopen=new Studio(copy,w,0);reopen.Back(false);Check(reopen.M.Cells[1].Weight!=3,"history reload "+mode);
                    var clone=Version7.Clone(copy,w,ct,Quiet);var cloned=new Studio(copy,clone,0);
                    Check(cloned.W.Id!=target.W.Id&&cloned.M.Cells[0].Locked&&cloned.M.Cells[1].Weight==3,"clone "+mode);
                    var old=new Growth7(copy,w,1,false,ct,Quiet);var g=new Placement(old.Draft,true);
                    Check(g.Original[target.W.Id].Cells.Select(c=>c.NextWorkId).SequenceEqual(target.M.Cells.Select(c=>c.NextWorkId)),"protected links "+mode);
                }
            }
        }
    }
    static void Pro(){
        using(var b=new PhotoBank("lab/v5/flowers")){
            var pool=b.Available().Select(q=>q.P).ToList();
            foreach(var p in pool)p.IndexRoot=Path.GetFullPath("lab/v7/pro");
            bool hit;var target=Images.Analyze(Path.Combine("lab/v4-photos/flower_photos",File.ReadAllLines("evidence/v0.5/CREDITS.txt")[5].Split(' ')[0]),new Settings(),ct,out hit,"lab/v7/target");
            var rows=new List<string>{"mode,used,max,top1,top5,top10,rmse,ssim,texture,ms,peakMiB"};
            foreach(string name in new[]{"none","baseline","pro50","pro65","pro70","pro72","pro75","pro78","pro80","pro90","pro100","auto","adaptive","soft"}){
                bool pro=name.StartsWith("pro");
                var o=new Settings{Columns=32,Rows=24,Pixels=24,Policy=pro?"STUDIO PRO":"STUDIO",Diversity=pro?int.Parse(name.Substring(3)):80,Strict=true,Tint=name=="none"?0:35,Candidates=64,AutoTint=name=="auto"||name=="adaptive"||name=="soft",Correction=name=="soft"?5:name=="adaptive"?4:0};
                using(var r=Engine.Make(target,pool,o,"sample",ct,v=>{}))
                using(var a=Images.Scale(r.Canvas,128,96,o,true))
                using(var reference=Images.Load(target,128,96,o,true,ct)){
                    var freq=r.Map.Cells.GroupBy(c=>c.MaterialId).Select(g=>g.Count()).OrderByDescending(x=>x).ToList();
                    rows.Add(BankTrial.Csv(name,r.Used,freq[0],freq.Take(10).Sum()/768d,freq.Take(50).Sum()/768d,freq.Take(100).Sum()/768d,r.Error,FlowerTrial.Similarity(reference,a),FlowerTrial.Texture(r.Canvas),r.Milliseconds,Peak()));
                    r.Canvas.Save("evidence/v0.7/"+name+".png",ImageFormat.Png);
                }
            }
            File.WriteAllLines("evidence/v0.7/pro.csv",rows);
        }
    }
    static void Recovery(string mode){
        string root=Path.GetFullPath("lab/v7/recovery");
        if(mode=="crash")root+="-"+Guid.NewGuid().ToString("N");
        if(mode=="crash")File.WriteAllText("lab/v7/current.txt",root);
        else root=File.ReadAllText("lab/v7/current.txt");
        using(var b=new PhotoBank(root)){
            if(mode=="crash"){
                foreach(var src in Directory.GetFiles("lab/v5/scale/1").OrderBy(s=>s).Take(80))b.Register(src,false);
                b.Scan(ct,Quiet);var job=Create(b,10,1);
                job.Generate(b,ct,(s,n)=>{if(n>=30)Environment.Exit(71);});return;
            }
            var w=BankWorld.List(b).First();
            var before=Directory.GetFiles(Path.Combine(w.Folder,"jobs7")).Select(f=>Disk.Read<Work>(f)).ToList();
            w.Generate(b,ct,Quiet);
            var original=Shelf.Open(w.Folder);
            Check(before.Count>0&&before.Count<10&&before.All(x=>original.Works.Any(y=>y.Revision==x.Revision))&&w.Ready==10,"killed job resume");
            var studio=new Studio(b,w,0);var locked=studio.M.Cells[0].Copy();locked.Locked=true;
            studio.Apply(new Dictionary<int,Cell>{{0,locked}},true);studio.Save();
            foreach(var src in Directory.GetFiles("lab/v5/scale/1").OrderBy(s=>s).Skip(80).Take(20))b.Register(src,false);
            b.Scan(ct,Quiet);Check(b.Skipped==80,"delta scan");
            foreach(var row in b.Available().ToArray()){b.Flags(row.P.Id).Allowed=true;b.SaveInfo(row.P.Id);}
            using(var abort=new CancellationTokenSource()){
                string tmp=Path.Combine(root,"aborted");
                try{w.Export(b,tmp,abort.Token,(s,n)=>abort.Cancel());}catch(OperationCanceledException){}
                Check(!Directory.Exists(tmp),"web cancellation isolation");
                var path=Path.Combine(root,"aborted.json");
                try{Disk.Save(path,w,abort.Token);}catch(OperationCanceledException){}
                Check(!File.Exists(path),"cancelled save");
            }
            w.Export(b,Path.Combine(root,"web-before"),ct,Quiet);
            string digest=Pyramid7.Hash(Path.Combine(w.Folder,"catalog.json"));
            var preview=new Growth7(b,w,3,true,ct,Quiet);
            Check(Pyramid7.Hash(Path.Combine(w.Folder,"catalog.json"))==digest,"preview leaves committed catalog");
            preview.Apply(b);var next=preview.After;
            var edit=new Studio(b,next,0);Check(edit.M.Cells[0].Locked&&edit.M.Cells[0].MaterialId==locked.MaterialId,"preserve locked tile");
            Check(next.Connected&&next.Reached==13,"growing reach");
            next.Export(b,Path.Combine(root,"web-after"),ct,Quiet);
            File.WriteAllText("evidence/v0.7/growth.txt",preview.Summary+"\r\nReused "+next.Reused7+" bytes "+next.WebBytes);
            b.Flags(w.Start).Allowed=false;b.SaveInfo(w.Start);
            bool denied=false;try{next.Scope(b);}catch{denied=true;}Check(denied,"revoke");
            var timer=Stopwatch.StartNew();var backup=Vault7.Save(b,1,false,ct);
            var content=Vault7.Verify(backup,ct);long save=timer.ElapsedMilliseconds;
            timer.Restart();var dest=Vault7.Restore(b,backup,root,ct);
            Log("backup",content.Hashes.Count,content.Bytes,save,timer.ElapsedMilliseconds);
            using(var restored=new PhotoBank(dest)){
                var job=BankWorld.List(restored).Single();
                Check(!restored.Flags(w.Start).Allowed&&new Studio(restored,job,0).M.Cells[0].Locked,"restore flags and locks");
                var snapshot=Directory.GetFiles(Version7.Folder(job)).Select(f=>Disk.Read<Version7>(f)).First(v=>v.World.Count==10);
                Version7.Install(restored,job,snapshot.World,snapshot.Catalog);Check(BankWorld.List(restored).Single().Count==10,"rollback version");
                string thumb=restored.Rows.Values.First().P.Thumb;
                if(!Path.GetFullPath(thumb).StartsWith(dest+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException();
                File.WriteAllBytes(thumb,new byte[3]);
                restored.Scan(ct,Quiet,true);
                using(var image=new Bitmap(restored.Rows.Values.First().P.Thumb))Check(image.Width==128,"cache rebuild");
            }
            string copy=Path.Combine(root,"corrupt");Directory.CreateDirectory(copy);
            File.Copy(Path.Combine(backup,"vault.json"),Path.Combine(copy,"vault.json"));
            File.WriteAllBytes(Path.Combine(copy,"bank.sqlite"),new byte[]{0});
            bool bad=false;try{Vault7.Verify(copy,ct);}catch(IOException){bad=true;}Check(bad,"backup corruption detection");
            var testPath=Path.Combine(root,"old");Directory.CreateDirectory(testPath);
            string moved=Path.Combine(root,"new");string src0=b.Rows.Values.First().Path;
            File.Copy(src0,Path.Combine(testPath,"sample.jpg"));
            using(var sample=new PhotoBank(Path.Combine(root,"sample"))){
                sample.Register(testPath,false);sample.Scan(ct,Quiet);
                string id=sample.Available().First().P.Id;
                Directory.Move(testPath,moved);sample.Register(moved,false);sample.Scan(ct,Quiet);
                Check(sample.Available().First().P.Id==id&&sample.Rows.Values.Any(a=>a.Missing),"relocate test copy");
            }
        }
    }
}
