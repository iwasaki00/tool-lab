using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;

class BankWorld {
    public static readonly string[] Themes={"ALL PHOTO","NATURE","ANIMAL","CITY","MEMORY","COLOR","RANDOM","CUSTOM"};
    public static readonly string[] Strategies={"ランダム","色の多様性","特徴の多様性","タグ均等","未使用優先","高解像度","選択画像"};
    public string Id=Guid.NewGuid().ToString("N"),Name,Created=DateTime.UtcNow.ToString("o"),Theme="ALL PHOTO",Tag="",BankPath,Start,Output,Summary,LinkMode="CIRCULATION";
    public string LastOutput7;
    public int Reused7;
    public int Threads=2,MemoryMiB=2048,Generation=1,Added7;
    public bool OnlyApproved7=false,MegaMode=false;
    public int Strategy,Count=10,Reached,Used,Ready;
    public bool Connected;
    public long LocalBytes,WebBytes,Elapsed;
    public double Rmse;
    public Settings Options=new Settings{Columns=16,Rows=12,Pixels=48,Candidates=64,Policy="BALANCED",AutoTint=true,Strict=true};
    public List<string> Targets=new List<string>(),Pool=new List<string>();
    public string Folder{get{return Path.Combine(BankPath,"worlds",Id);}}
    public override string ToString(){return Name+"   "+Ready+"/"+Count+"   到達 "+Reached+"   "+(Connected?"相互可":"未接続")+"   "+((LocalBytes+WebBytes)/1048576d).ToString("F1")+" MiB";}
    public static List<BankWorld> List(PhotoBank bank){
        var data=new Dictionary<string,BankWorld>();bank.Db.Load("world",data);
        return data.Values.OrderByDescending(w=>w.Created).ToList();
    }
    public void Save(PhotoBank b){b.Db.Put("world",Id,this);}
    static bool Has(string s,string key){return s.IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0;}
    public static bool Match(PhotoBank bank,Photo p,string theme,string tag){
        string labels=bank.Flags(p.Id).Tags;
        switch(theme){
            case "NATURE":return new[]{"nature","自然","風景","花","海","山","森"}.Any(t=>Has(labels,t));
            case "ANIMAL":return new[]{"animal","動物","猫","犬","鳥"}.Any(t=>Has(labels,t));
            case "CITY":return new[]{"city","街","都市","建物"}.Any(t=>Has(labels,t));
            case "MEMORY":return Has(labels,"memory")||Has(labels,"思い出");
            case "COLOR":return Color.FromArgb(p.Average).GetSaturation()>.4;
            case "CUSTOM":return tag.Trim()!=""&&Has(labels,tag.Trim());
            default:return true;
        }
    }
    public static List<Photo> SelectTargets(PhotoBank bank,IList<Photo> pool,int count,int strategy,int seed,IList<string> fixedIds){
        var random=new Random(seed);
        var remaining=pool.OrderBy(p=>p.Id,StringComparer.Ordinal).ToDictionary(p=>p.Id);
        var result=new List<Photo>();var families=new HashSet<string>();
        var tags=new Dictionary<string,int>();
        Func<Photo,string> tag=p=>bank.Flags(p.Id).Tags.Split(',', '、',' ').First().ToLowerInvariant();
        Action<Photo> take=p=>{
            result.Add(p);remaining.Remove(p.Id);families.Add(p.Family??p.Id);
            var t=tag(p);int n;tags.TryGetValue(t,out n);tags[t]=n+1;
        };
        foreach(string id in fixedIds.Distinct().Take(count)){
            if(!remaining.ContainsKey(id))throw new Exception("選択した目標がテーマまたは使用対象外です。");
            take(remaining[id]);
        }
        if(strategy==6&&result.Count<count)throw new Exception("必要な枚数の目標を素材一覧で選択してください。");
        if(count>pool.Count)throw new Exception("テーマ内の使用可能な素材が "+pool.Count+" 枚です。目標が不足しています。");
        var scores=new Dictionary<string,double>();foreach(var p in remaining.Values)scores[p.Id]=double.MaxValue;
        int processed=0;
        while(result.Count<count){
            if(strategy==1||strategy==2)while(processed<result.Count){
                var v=result[processed++];
                foreach(var p in remaining.Values){
                    double d=Engine.Difference(v.Average,p.Average);
                    if(strategy==2)d+=PhotoBank.Bits(v.PHash^p.PHash)*900+Math.Abs(v.Edge-p.Edge)*500+Math.Abs(v.Contrast-p.Contrast)*100;
                    scores[p.Id]=Math.Min(scores[p.Id],d);
                }
            }
            Photo best=null;double max=double.NegativeInfinity;
            foreach(var p in remaining.Values){
                double score=random.NextDouble();
                if(families.Contains(p.Family??p.Id))score-=1e12;
                if((strategy==1||strategy==2)&&result.Count>0)score+=scores[p.Id];
                if(strategy==3){int uses;tags.TryGetValue(tag(p),out uses);score-=uses*2;}
                if(strategy==4)score-=p.Past*2;
                if(strategy==5)score+=(long)p.Width*p.Height;
                if(p.Priority)score+=.3;
                if(score>max){best=p;max=score;}
            }
            take(best);
        }
        return result;
    }
    public void Init(PhotoBank b,IList<string> chosen,bool onlyApproved=false){
        OnlyApproved7=onlyApproved;BankPath=b.Root;
        var list=b.Available().Select(r=>r.P).Where(p=>Match(b,p,Theme,Tag)&&(!onlyApproved||b.Flags(p.Id).Allowed)).ToList();
        if(Theme=="RANDOM")Strategy=0;
        if(Theme=="COLOR"&&Strategy==0)Strategy=1;
        Pool=list.Select(p=>p.Id).ToList();
        Targets=SelectTargets(b,list,Count,Strategy,Options.Seed,chosen).Select(p=>p.Id).ToList();
        Start=Targets[0];Save(b);
    }
    public BankWorld Copy(PhotoBank b){
        var w=Disk.Json().Deserialize<BankWorld>(Disk.Json().Serialize(this));w.Id=Guid.NewGuid().ToString("N");
        w.Name+=" コピー";w.Created=DateTime.UtcNow.ToString("o");w.Ready=w.Reached=w.Used=0;w.WebBytes=w.LocalBytes=w.Elapsed=0;
        w.LastOutput7=null;w.Summary=w.Output=null;w.Connected=false;w.Save(b);return w;
    }
    public Dictionary<string,Photo> Available(PhotoBank bank){
        var ids=new HashSet<string>(Pool);
        return bank.Available().Where(r=>ids.Contains(r.P.Id)&&File.Exists(r.Path)).ToDictionary(r=>r.P.Id,r=>r.P);
    }
    public void Append(PhotoBank b,int n){
        var pool=Available(b).Values.ToArray();
        Targets=SelectTargets(b,pool,Count+n,Strategy==6?0:Strategy,Options.Seed,Targets).Select(p=>p.Id).ToList();
        Count=Targets.Count;Connected=false;Output=null;Save(b);
    }
    public void Generate(PhotoBank bank,CancellationToken ct,Action<string,int> update,int redo=-1){
        var watch=Stopwatch.StartNew();var shelf=Shelf.Open(Folder);
        var all=shelf.BankPool=Available(bank);
        var pool=Pool.Where(all.ContainsKey).Select(k=>all[k]).ToList();
        if(Targets.Any(id=>!all.ContainsKey(id)))throw new Exception("使用不可・参照不能の目標があります。移動先の再スキャンや素材設定を確認してください。");
        string warning=Engine.Warning(Options,pool.Count);if(warning!=null)throw new Exception(warning);
        if(redo>=0&&redo<shelf.Works.Count&&shelf.Works[redo].Revision!=null&&Disk.Read<LayoutData>(shelf.FileOf(shelf.Works[redo],".json")).Cells.Any(c=>c.Locked))
            throw new Exception("固定タイルを含むため、エディターで範囲再生成してください。");
        Output=null;Summary=null;Connected=false;Save(bank);
        var large=MegaMode||Count>=300||redo>=0||Generation>1;
        if(large){
            Mega.Build(this,bank,shelf,pool,redo,ct,update);
            foreach(var work in shelf.Works.Where(x=>x.Error7<=0)){
                ct.ThrowIfCancellationRequested();
                using(var image=new Bitmap(shelf.FileOf(work,".jpg")))work.Error7=Mega.Error(all[work.TargetId],image,work.Config.Options,ct);
            }
        }
        else for(int i=0;i<Targets.Count;i++){
            ct.ThrowIfCancellationRequested();
            var p=all[Targets[i]];
            var w=i<shelf.Works.Count?shelf.Works[i]:shelf.Add(new Project{Files=new string[0],Options=Options,Target=p.Path},"作品 "+(i+1),p.Id);
            w.Publish=true;w.Config.Target=p.Path;
            if(w.Revision!=null&&i!=redo)continue;
            using(var result=Engine.Make(p,pool,Options,w.Id,ct,v=>{if(v%25==0)update("作品 "+(i+1)+" / "+Count,(100*i+v)*75/(100*Count));})){
                shelf.Commit(w,result,ct);
            }
            shelf.Save();Ready=shelf.Works.Count(w0=>w0.Revision!=null);Save(bank);
        }
        shelf.Start=shelf.Works.First(w=>w.TargetId==Start).Id;shelf.Save();
        Placement plan=null;
        if(!large){plan=new Placement(shelf,true);plan.Plan(LinkMode,ct,(t,n)=>update(t,75+n/4));plan.Apply(ct);}
        var final=new Placement(shelf,true);var graph=final.Before;
        Reached=graph.Seen.Count;Connected=graph.Components==1;Rmse=large?shelf.Works.Average(w=>w.Error7):plan.NewRmse;
        Summary=large?graph.Summary()+"　平均 RMSE "+Rmse.ToString("F2"):plan.Report();Used=graph.Frequency.Count;
        var now=DateTime.UtcNow.ToString("o");
        var workIds=new HashSet<string>(shelf.Works.Select(w=>w.Id));var affected=new HashSet<string>();
        foreach(var pair in bank.Info)foreach(string id in pair.Value.Works.Keys.Where(workIds.Contains).ToArray()){
            pair.Value.Works.Remove(id);affected.Add(pair.Key);
        }
        foreach(var w in shelf.Works)foreach(var g in final.Original[w.Id].Cells.GroupBy(c=>c.MaterialId)){
            var f=bank.Flags(g.Key);f.Works[w.Id]=g.Count();f.Last=now;affected.Add(g.Key);
        }
        bank.Db.Run("BEGIN IMMEDIATE");
        try{
            foreach(var id in affected)bank.SaveInfo(id);
            LocalBytes=Directory.GetFiles(Folder).Sum(f=>new FileInfo(f).Length);
            Elapsed=watch.ElapsedMilliseconds;Save(bank);bank.Db.Run("COMMIT");
        }catch{bank.Db.Run("ROLLBACK");throw;}
        bank.Groups();update(ToString(),100);
    }
    public HashSet<string> Scope(PhotoBank bank){
        if(Ready!=Count||Summary==null)throw new Exception("先に生成を完了してください。");
        var shelf=Shelf.Open(Folder);
        var ids=new HashSet<string>(Targets);
        foreach(var w in shelf.Works)ids.UnionWith(Disk.Read<LayoutData>(shelf.FileOf(w,".json")).Cells.Select(c=>c.MaterialId));
        var available=Available(bank);
        int blocked=ids.Count(k=>!bank.Flags(k).Allowed||!available.ContainsKey(k));
        if(blocked>0)throw new Exception("目標・配置素材に未許可または使用不能の画像が "+blocked+" 枚あります。素材バンクで確認してください。");
        return ids;
    }
    public void Export(PhotoBank bank,string dest,CancellationToken ct,Action<string,int> update){
        var selected=Scope(bank);
        var shelf=Shelf.Open(Folder);shelf.BankPool=Available(bank);
        var previous=LastOutput7??Output;
        var pub=new Publication{Allowed=selected,Previous=previous!=null&&Directory.Exists(previous)?previous:null};
        shelf.Fresh7=Added7;
        shelf.Export(dest,Path.Combine(Application.StartupPath,"viewer"),false,ct,update,pub);
        Reused7=pub.Reused;LastOutput7=dest;
        bank.Db.Put("exports6",dest,new ExportLog{World=Name,Files=shelf.Works.ToDictionary(w=>w.Id,w=>Disk.Read<LayoutData>(shelf.FileOf(w,".json")).Cells.Select(c=>c.MaterialId).Concat(new[]{w.TargetId}).Distinct().ToArray())});
        Output=dest;WebBytes=shelf.ExportBytes;Save(bank);
    }
}
