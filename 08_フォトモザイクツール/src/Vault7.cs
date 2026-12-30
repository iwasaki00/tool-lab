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


class Vault7 {
    public string Version="7",Time=DateTime.UtcNow.ToString("o"),Mode;
    public Dictionary<string,string> Hashes=new Dictionary<string,string>();
    public long Bytes;
    public static string Home(PhotoBank b){return Path.Combine(b.Root,"backups7");}
    static string Safe(string root,string file){
        var path=Path.GetFullPath(Path.Combine(root,file));
        if(Path.IsPathRooted(file)||file.Contains(":")||!path.StartsWith(Path.GetFullPath(root)+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("バックアップ内の不正なパス");
        return path;
    }
    static IEnumerable<string> Walk(string root){
        if(!Directory.Exists(root)||(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)yield break;
        foreach(var path in Directory.GetFileSystemEntries(root)){
            var attr=File.GetAttributes(path);if((attr&FileAttributes.ReparsePoint)!=0)continue;
            if((attr&FileAttributes.Directory)==0)yield return path;
            else foreach(var file in Walk(path))yield return file;
        }
    }
    public static string Save(PhotoBank b,int mode,bool originals,CancellationToken ct){
        var vault=new Vault7{Mode=new[]{"軽量","完全","移行"}[mode]+(originals?"＋原本":"")};
        string id=DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,10);
        var dir=Path.Combine(Home(b),id);
        for(var p=new DirectoryInfo(b.Root);p!=null;p=p.Parent)if(File.Exists(Path.Combine(p.FullName,"manifest.json")))throw new IOException("Web フォルダには保存できません。");
        var temp=dir+".partial";
        var paths=new List<string>();
        foreach(var sub in new[]{"worlds","thumbs","index6","versions7","history7"}){
            foreach(var f in Walk(Path.Combine(b.Root,sub))){
                var ext=Path.GetExtension(f).ToLowerInvariant();
                if(ext==".json"||mode!=0&&(ext==".jpg"||ext==".png"||ext==".kd"))paths.Add(f);
            }
        }
        var photos=b.Rows.Values.Where(r=>r.P!=null&&!r.Missing&&!b.Excluded(r.Path)).GroupBy(r=>r.P.Id).Select(g=>g.First()).ToArray();
        Mega.Space(b.Root,paths.Sum(f=>new FileInfo(f).Length)+new FileInfo(Path.Combine(b.Root,"bank.sqlite")).Length+(originals?photos.Sum(p=>p.Bytes):0));
        Directory.CreateDirectory(temp);
        ct.ThrowIfCancellationRequested();
        b.Db.Run("VACUUM INTO ?",null,Path.Combine(temp,"bank.sqlite"));
        foreach(var path in paths){
            ct.ThrowIfCancellationRequested();var dest=Safe(temp,path.Substring(b.Root.Length+1));Directory.CreateDirectory(Path.GetDirectoryName(dest));File.Copy(path,dest);
        }
        if(mode==2&&originals){
            Directory.CreateDirectory(Path.Combine(temp,"sources"));
            foreach(var row in photos){
                ct.ThrowIfCancellationRequested();var to=Safe(temp,"sources/"+row.P.Id);
                File.Copy(row.Path,to);if(Pyramid7.Hash(to)!=row.P.Id)throw new IOException("元画像の内容が変更されました。");
            }
        }
        foreach(var path in Walk(temp)){
            ct.ThrowIfCancellationRequested();vault.Hashes.Add(path.Substring(temp.Length+1),Pyramid7.Hash(path));vault.Bytes+=new FileInfo(path).Length;
        }
        Disk.Save(Path.Combine(temp,"vault.json"),vault,ct);ct.ThrowIfCancellationRequested();Directory.Move(temp,dir);return dir;
    }
    public static Vault7 Verify(string folder,CancellationToken ct){
        var data=Disk.Read<Vault7>(Path.Combine(folder,"vault.json"));
        if(data.Version!="7"||!data.Hashes.ContainsKey("bank.sqlite"))throw new IOException("バックアップ形式が異なります。");
        foreach(var item in data.Hashes){
            ct.ThrowIfCancellationRequested();string path=Safe(folder,item.Key);
            if(!File.Exists(path)||Pyramid7.Hash(path)!=item.Value)throw new IOException("欠落または破損 "+item.Key);
        }
        return data;
    }
    public static string Restore(PhotoBank b,string folder,string parent,CancellationToken ct){
        var data=Verify(folder,ct);
        for(var p=new DirectoryInfo(parent);p!=null;p=p.Parent)if(File.Exists(Path.Combine(p.FullName,"manifest.json")))throw new IOException("Web フォルダには復元できません。");
        Save(b,1,false,ct);Mega.Space(parent,data.Bytes);
        string final=Path.Combine(parent,"Restored-"+Guid.NewGuid().ToString("N")),temp=final+".partial";
        Directory.CreateDirectory(temp);
        foreach(var e in data.Hashes){
            ct.ThrowIfCancellationRequested();var dest=Safe(temp,e.Key);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));File.Copy(Safe(folder,e.Key),dest);
            if(Pyramid7.Hash(dest)!=e.Value)throw new IOException("復元データ不一致");
        }
        using(var bank=new PhotoBank(temp)){
            bank.Db.Run("BEGIN IMMEDIATE");
            try{
                foreach(var item in bank.Rows.Values.Where(r=>r.P!=null).ToArray()){
                    ct.ThrowIfCancellationRequested();var p=item.P;
                    p.Thumb=Path.Combine(final,"thumbs",Path.GetFileName(p.Thumb));
                    if(!bank.Excluded(item.Path)&&File.Exists(Safe(temp,"sources/"+p.Id))){
                        bank.Db.Remove("file",item.Path);item.Path=p.Path=Safe(final,"sources/"+p.Id);bank.Register(item.Path,false);
                    }
                    bank.Db.Put("file",item.Path,item);
                }
                foreach(var w in BankWorld.List(bank)){w.BankPath=final;w.Save(bank);}
                bank.Db.Run("COMMIT");
            }catch{bank.Db.Run("ROLLBACK");throw;}
        }
        ct.ThrowIfCancellationRequested();Directory.Move(temp,final);
        if(data.Mode=="軽量"){
            using(var bank=new PhotoBank(final)){
                bank.Scan(ct,(s,n)=>{},true);
                if(bank.Available().Count()==0&&bank.Issues.Count>0)
                    throw new IOException("軽量復元で素材を再分析できません。元の場所と復元先のパス長を確認してください。 "+bank.Issues[0]);
                foreach(var w in BankWorld.List(bank).Where(w=>w.Ready==w.Count)){
                    Version7.MissingRenders(bank,w,Shelf.Open(w.Folder),ct);
                }
            }
        }
        File.WriteAllText(Path.Combine(final,"restored.ok"),data.Time);return final;
    }
}
class Version7 {
    public string Date=DateTime.UtcNow.ToString("o"),Note;
    public BankWorld World;public Shelf Catalog;
    public int Materials,Works,Updates,Links;
    public static string Folder(BankWorld w){return Path.Combine(w.BankPath,"versions7",w.Id);}
    public static void Capture(BankWorld w,string note,int photos=0,int added=0,int updated=0,int links=0){
        var dir=Folder(w);Directory.CreateDirectory(dir);
        var v=new Version7{World=w,Catalog=Shelf.Open(w.Folder),Note=note,Materials=photos,Works=added,Updates=updated,Links=links};
        Disk.Save(Path.Combine(dir,DateTime.UtcNow.ToString("yyyyMMddHHmmssffff")+"-"+Guid.NewGuid().ToString("N")+".json"),v,CancellationToken.None);
    }
    public override string ToString(){return Date+"   v"+World.Generation+"  "+Note+"   到達 "+World.Reached+"/"+World.Count+"   RMSE "+World.Rmse.ToString("F2")+"  素材 +"+Materials+"  作品 +"+Works+"   更新 "+Updates+"   リンク差 "+Links+"  "+World.Output;}

    public static BankWorld Clone(PhotoBank bank,BankWorld source,CancellationToken ct,Action<string,int> progress){
        if(source.Count!=source.Ready||source.Summary==null)return source.Copy(bank);
        var world=Disk.Json().Deserialize<BankWorld>(Disk.Json().Serialize(source));
        world.Id=Guid.NewGuid().ToString("N");world.Name+=" コピー";world.Created=DateTime.UtcNow.ToString("o");world.Generation=0;
        world.Output=world.LastOutput7=null;world.WebBytes=0;world.Reused7=0;
        var shelf=Shelf.Open(source.Folder);
        var ids=shelf.Works.ToDictionary(w=>w.Id,w=>Guid.NewGuid().ToString("N"));
        shelf.Start=ids[shelf.Start];Mega.Space(bank.Root,source.LocalBytes);Directory.CreateDirectory(world.Folder);
        int i=0;
        foreach(var w in shelf.Works){
            ct.ThrowIfCancellationRequested();w.Config.WorkId=ids[w.Id];
            foreach(var k in w.Overrides.Keys.ToArray())if(!string.IsNullOrEmpty(w.Overrides[k]))w.Overrides[k]=ids[w.Overrides[k]];
            var map=Disk.Read<LayoutData>(shelf.FileOf(w,".json"));map.WorkId=w.Id;
            foreach(var c in map.Cells)if(c.NextWorkId!=null)c.NextWorkId=ids.ContainsKey(c.NextWorkId)?ids[c.NextWorkId]:null;
            foreach(string ext in new[]{".jpg",".thumb.jpg"})File.Copy(shelf.FileOf(w,ext),Path.Combine(world.Folder,w.Revision+ext));
            Disk.Save(Path.Combine(world.Folder,w.Revision+".json"),map,ct);
            progress("編集済み作品を複製 "+(++i)+" / "+world.Count,i*100/world.Count);
        }
        shelf.Root=world.Folder;shelf.Save();
        Version7.Install(bank,world,world,shelf);Version7.Capture(world,"複製");return world;
    }
    public static void MissingRenders(PhotoBank bank,BankWorld world,Shelf shelf,CancellationToken ct){
        Placement render=null;
        foreach(var w in shelf.Works.Where(x=>x.Revision!=null)){
            ct.ThrowIfCancellationRequested();
            var image=shelf.FileOf(w,".jpg");var thumb=shelf.FileOf(w,".thumb.jpg");
            if(File.Exists(image)&&File.Exists(thumb))continue;
            if(render==null){shelf.BankPool=world.Available(bank);render=new Placement(shelf,true);}
            using(var canvas=render.Render(w,render.Original[w.Id],ct)){
                if(!File.Exists(image))Disk.Write(image,s=>canvas.Save(s,ImageFormat.Jpeg),ct);
                if(!File.Exists(thumb))using(var preview=Images.Scale(canvas,160,Math.Max(1,Math.Min(320,160*canvas.Height/canvas.Width)),w.Config.Options,true))
                  Disk.Write(thumb,s=>preview.Save(s,ImageFormat.Jpeg),ct);
            }
        }
    }
    public static void Install(PhotoBank b,BankWorld prior,BankWorld next,Shelf shelf){
        shelf.Root=prior.Folder;next.BankPath=b.Root;
        MissingRenders(b,next,shelf,CancellationToken.None);
        var graph=new Placement(shelf,true);
        var now=DateTime.UtcNow.ToString("o");
        var old=Shelf.Open(prior.Folder);
        var affected=new HashSet<string>(old.Works.Select(w=>w.Id).Concat(shelf.Works.Select(w=>w.Id)));
        var dirty=new HashSet<string>();
        b.Db.Run("BEGIN IMMEDIATE");
        try{
            foreach(var item in b.Info)foreach(var id in item.Value.Works.Keys.Where(affected.Contains).ToArray()){item.Value.Works.Remove(id);dirty.Add(item.Key);}
            foreach(var work in shelf.Works)foreach(var group in graph.Original[work.Id].Cells.GroupBy(c=>c.MaterialId)){
                var f=b.Flags(group.Key);f.Works[work.Id]=group.Count();f.Last=now;dirty.Add(group.Key);
            }
            foreach(var key in dirty)b.SaveInfo(key);
            next.Generation=prior.Generation+1;next.Ready=next.Count;next.Connected=graph.Before.Components==1;
            next.Reached=graph.Before.Seen.Count;next.Used=graph.Before.Frequency.Count;next.Summary=graph.Before.Summary();
            next.LocalBytes=Directory.GetFiles(prior.Folder).Sum(p=>new FileInfo(p).Length);
            next.Save(b);shelf.Save();b.Db.Run("COMMIT");
        }catch{b.Db.Run("ROLLBACK");old.Save();throw;}
        b.Groups();
    }
}
class Growth7 {
    public BankWorld Before,After;public Shelf Draft;public string Summary;
    public int Changed,Links,Materials;
    public Growth7(PhotoBank b,BankWorld world,int n,bool bridge,CancellationToken ct,Action<string,int> report){
        if(world.Ready!=world.Count||world.Summary==null)throw new Exception("先に世界の生成を完了してください。");
        Before=world;After=Disk.Json().Deserialize<BankWorld>(Disk.Json().Serialize(world));
        var pool=b.Available().Select(r=>r.P).Where(p=>BankWorld.Match(b,p,world.Theme,world.Tag)&&(!world.OnlyApproved7||b.Flags(p.Id).Allowed)).ToList();
        if(pool.Count<world.Count+n)throw new Exception("使用可能な目標画像が足りません。");
        var newIds=pool.Select(p=>p.Id).Except(world.Pool).ToArray();Materials=newIds.Length;
        After.Pool.AddRange(newIds);
        var fixedIds=world.Targets.Concat(newIds.Take(n)).ToList();
        After.Targets=BankWorld.SelectTargets(b,pool,world.Count+n,world.Strategy==6?0:world.Strategy,world.Options.Seed,fixedIds).Select(p=>p.Id).ToList();
        After.Count+=n;After.Added7=n;After.Output=null;After.WebBytes=0;
        Draft=Shelf.Open(world.Folder);Draft.BankPool=After.Available(b);
        var orig=new Placement(Draft,true);
        Mega.Build(After,b,Draft,After.Pool.Where(Draft.BankPool.ContainsKey).Select(k=>Draft.BankPool[k]).ToList(),-1,ct,report,true);
        var targets=new HashSet<string>(After.Targets.Skip(world.Count));
        foreach(var w in orig.Scope){
            var cells=orig.Original[w.Id].Cells;
            for(int i=0;i<cells.Count;i++){
                var c=cells[i];
                if((c.Locked||!bridge)&&targets.Contains(c.MaterialId)&&!w.Overrides.ContainsKey(i.ToString()))
                    w.Suppressed7[i.ToString()]=c.MaterialId;
            }
        }
        var p1=new Placement(Draft,true);
        var first=Draft.BankPool[After.Targets[world.Count]];
        double error=0;string change="既存配置の変更なし";
        if(bridge&&!p1.Before.Seen.Contains(Draft.Works[world.Count].Id)){
            foreach(var w in orig.Scope.Where(w=>orig.Before.Seen.Contains(w.Id))){
                var map=p1.Original[w.Id];
                if(map.Cells.Any(c=>c.MaterialId==first.Id)||!Mega.Attach(map,w,first,w.Config.Options,Draft.BankPool,true))continue;
                var tile=map.Cells.First(c=>c.MaterialId==first.Id);
                using(var canvas=p1.Render(w,map,ct)){
                    var source=Draft.BankPool[w.TargetId];var o=w.Config.Options;
                    w.Error7=Mega.Error(source,canvas,o,ct);
                    using(var old=new Bitmap(Draft.FileOf(w,".jpg")))error=w.Error7-Mega.Error(source,old,o,ct);
                    using(var result=new Result{Map=map,Canvas=canvas})Draft.Commit(w,result,ct);
                }
                change=w.Name+"  行 "+(tile.Row+1)+" 列 "+(tile.Column+1)+" に新規作品へのリンクを追加。RMSE 差（旧 JPEG 比） "+error.ToString("F3");Changed=1;break;
            }
        }
        var after=new Placement(Draft,true);
        if(!orig.Before.Seen.IsSubsetOf(after.Before.Seen)||after.Before.Set!=after.Before.Valid)throw new Exception("リンク整合性を維持できません。");
        if(Draft.Works.All(w=>w.Error7>0))After.Rmse=Draft.Works.Average(w=>w.Error7);
        else After.Rmse=(Before.Rmse*Before.Count+error+Draft.Works.Skip(Before.Count).Sum(w=>w.Error7))/After.Count;
        var edits=orig.Scope.Select(w=>new{w.Name,N=after.Original[w.Id].Cells.Where((c,i)=>c.NextWorkId!=orig.Original[w.Id].Cells[i].NextWorkId).Count()}).Where(x=>x.N>0).ToList();
        Links=after.Before.Set-orig.Before.Set;After.Connected=after.Before.Components==1;After.Reached=after.Before.Seen.Count;
        Summary=change+"\r\n新規素材 "+Materials+"　作品 "+world.Count+" → "+After.Count+"　到達 "+world.Reached+" → "+After.Reached+"　相互到達 "+After.Connected+"　リンク差 "+Links;
        Summary+="\r\n既存作品の自動リンク変化 "+edits.Sum(x=>x.N)+" 件　"+string.Join("、",edits.Take(8).Select(x=>x.Name+" ("+x.N+")"))+"\r\n平均 RMSE 目安 "+Before.Rmse.ToString("F2")+" → "+After.Rmse.ToString("F2");
        if(After.Reached<After.Count)Summary+="\r\n未到達あり。既存配置保護・固定・素材制約により接続できない場合があります。";
    }
    public void Apply(PhotoBank b){
        Version7.Capture(Before,"拡張前");Version7.Install(b,Before,After,Draft);
        Version7.Capture(After,"拡張後",Materials,After.Added7,Changed,Links);
    }
}
