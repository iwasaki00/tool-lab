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

class Studio {
    public PhotoBank Bank; public BankWorld World; public Work W;public Shelf Shelf; public Placement Plan;
    public LayoutData M; public Settings O;public Dictionary<string,Photo> Pool;public int[][] Goals;
    public int History=80,Budget=16;
    public List<Dictionary<int,Cell>> Undo=new List<Dictionary<int,Cell>>(),Redo=new List<Dictionary<int,Cell>>();
    class Edits7 {
        public List<Dictionary<string,Cell>> Undo,Redo;
    }
    string HistoryPath(){return Path.Combine(Bank.Root,"history7",W.Id+"-"+W.Revision+".json");}
    void Store7(){
        Directory.CreateDirectory(Path.GetDirectoryName(HistoryPath()));
        Func<List<Dictionary<int,Cell>>,List<Dictionary<string,Cell>>> pack=list=>list.Select(d=>d.ToDictionary(x=>x.Key.ToString(),x=>x.Value)).ToList();
        Disk.Save(HistoryPath(),new Edits7{Undo=pack(Undo),Redo=pack(Redo)},CancellationToken.None);
    }
    public Studio(PhotoBank bank,BankWorld world,int i,Placement plan=null){
        Bank=bank;World=world;Shelf=plan==null?Shelf.Open(world.Folder):plan.Owner;
        if(Shelf.BankPool==null)Shelf.BankPool=world.Available(bank);
        Pool=Shelf.BankPool;W=Shelf.Works[i];O=W.Config.Options;
        Plan=plan??new Placement(Shelf,true);
        M=Disk.Json().Deserialize<LayoutData>(Disk.Json().Serialize(Plan.Original[W.Id]));
        if(!Pool.ContainsKey(W.TargetId)||M.Cells.Any(c=>!Pool.ContainsKey(c.MaterialId)))throw new Exception("素材の使用可否と参照先を確認してください。");
        if(plan==null&&File.Exists(HistoryPath())){
            var edits=Disk.Read<Edits7>(HistoryPath());
            Func<List<Dictionary<string,Cell>>,List<Dictionary<int,Cell>>> unpack=list=>list.Select(d=>d.ToDictionary(x=>int.Parse(x.Key),x=>x.Value)).ToList();
            Undo=unpack(edits.Undo);Redo=unpack(edits.Redo);
        }
        using(var b=Reference())Goals=M.Cells.Select(c=>Images.Sample(b,c.Column*4,c.Row*4,4)).ToArray();
    }
    public Bitmap Reference(){return Images.Load(Pool[W.TargetId],4*M.Columns,4*M.Rows,O,true,CancellationToken.None);}
    public Bitmap Render(){return Plan.Render(W,M,CancellationToken.None);}
    public double[] Metrics(Bitmap b){
        using(var r=Reference())using(var a=Images.Scale(b,r.Width,r.Height,O,true)){
            double sum=0,region=0,n=0;
            for(int i=0;i<M.Cells.Count;i++){
                var c=M.Cells[i];var x=Images.Sample(a,c.Column*4,c.Row*4,4);double e=Diff(i,x)/48;
                sum+=e;if(c.Weight>1){region+=e;n++;}
            }
            var groups=M.Cells.GroupBy(c=>c.MaterialId).ToArray();
            return new[]{Math.Sqrt(sum/M.Cells.Count),FlowerTrial.Similarity(r,a),groups.Length,groups.Max(g=>g.Count()),M.Cells.Average(c=>c.TintPercent),n>0?Math.Sqrt(region/n):0};
        }
    }
    public double Diff(int i,int[] rgb){double d=0;for(int k=0;k<16;k++)d+=Engine.Difference(Goals[i][k],rgb[k]);return d;}
    public IEnumerable<Photo> Candidates(int i){return Pool.Values.OrderBy(p=>Diff(i,p.Detail));}
    public Cell Assign(int i,Photo p){
        var c=M.Cells[i].Copy();c.MaterialId=p.Id;c.Crop=p.Crop;
        var next=Shelf.Works.FirstOrDefault(w=>w.TargetId==p.Id);c.NextWorkId=next==null?null:next.Id;return c;
    }
    public bool Fixed(int i){return M.Cells[i].Locked||W.Overrides.ContainsKey(i.ToString());}
    public Cell Crop(int i,int x,int y,int zoom){
        var c=M.Cells[i].Copy();var d=Pool[c.MaterialId].Crop;
        double w=d[2]*100/zoom,h=d[3]*100/zoom;
        c.Crop=new[]{(1-w)*x/100,(1-h)*y/100,w,h};return c;
    }
    public bool Valid(){
        var used=new Dictionary<string,int>();var fam=new Dictionary<string,int>();
        for(int i=0;i<M.Cells.Count;i++){
            var c=M.Cells[i];int u;used.TryGetValue(c.MaterialId,out u);used[c.MaterialId]=++u;
            if(O.Limit>0&&u>O.Limit||O.Policy=="UNIQUE"&&u>1)return false;
            if(O.FamilyLimit>0){var f=Pool[c.MaterialId].Family;fam.TryGetValue(f,out u);fam[f]=++u;if(u>O.FamilyLimit)return false;}
            for(int y=Math.Max(0,c.Row-O.Distance);y<=c.Row;y++)
            for(int x=Math.Max(0,c.Column-O.Distance);x<=Math.Min(y==c.Row?c.Column-1:M.Columns-1,c.Column+O.Distance);x++)
                if(M.Cells[y*M.Columns+x].MaterialId==c.MaterialId)return false;
        }
        return true;
    }
    public Topology Check(){
        var maps=new Dictionary<string,LayoutData>(Plan.Original);maps[W.Id]=M;
        var graph=new Topology(Plan.Scope,Shelf.Start,maps);
        if(!Plan.Before.Seen.IsSubsetOf(graph.Seen)||graph.Components>Plan.Before.Components||graph.Valid<graph.Set)
            throw new Exception("リンク切れ、到達数の低下、または強連結成分の分断が発生します。別の素材を選択してください。");
        return graph;
    }
    Dictionary<int,Cell> Replace(Dictionary<int,Cell> edits){
        var old=edits.ToDictionary(e=>e.Key,e=>M.Cells[e.Key]);
        foreach(var e in edits)M.Cells[e.Key]=e.Value;return old;
    }
    public void Apply(Dictionary<int,Cell> edits,bool locking=false){
        if(edits.Count==0)return;
        if(!locking&&edits.Keys.Any(Fixed))throw new Exception("固定または手動リンクのあるタイルは変更できません。");
        var old=Replace(edits);
        try{if(!Valid())throw new Exception("近接・使用上限・グループ制限に違反します。");Check();}
        catch{Replace(old);throw;}
        Undo.Add(old);Redo.Clear();
        while(Undo.Count>History||Undo.Sum(x=>x.Count)*512L>Budget*1048576L)Undo.RemoveAt(0);
    }
    public void Back(bool redo){
        var a=redo?Redo:Undo;var b=redo?Undo:Redo;if(a.Count==0)return;
        b.Add(Replace(a.Last()));a.RemoveAt(a.Count-1);
    }
    public void Save(){
        var graph=Check();if(!Valid())throw new Exception("配置制限違反");
        Version7.Capture(World,"編集前");
        using(var r=new Result{Map=M,Canvas=Render()}){
            W.Error7=Metrics(r.Canvas)[0];Shelf.Commit(W,r,CancellationToken.None);
        }
        Store7();World.Generation++;
        if(Shelf.Works.All(w=>w.Error7>0))World.Rmse=Shelf.Works.Average(w=>w.Error7);
        Shelf.Save();World.Output=null;World.WebBytes=0;World.Connected=graph.Components==1;World.Used=graph.Frequency.Count;World.Reached=graph.Seen.Count;
        World.Summary="到達 "+World.Reached+"/"+World.Count+"　強連結成分 "+graph.Components+"　編集済み";
        World.LocalBytes=Directory.GetFiles(Shelf.Root).Sum(f=>new FileInfo(f).Length);
        var counts=M.Cells.GroupBy(c=>c.MaterialId).ToDictionary(g=>g.Key,g=>g.Count());
        Bank.Db.Run("BEGIN IMMEDIATE");
        try{
        foreach(var id in Bank.Info.Where(e=>e.Value.Works.ContainsKey(W.Id)).Select(e=>e.Key).Union(counts.Keys).ToList()){
            var f=Bank.Flags(id);f.Works.Remove(W.Id);
            if(counts.ContainsKey(id)){f.Works[W.Id]=counts[id];f.Last=DateTime.UtcNow.ToString("o");}Bank.SaveInfo(id);
        }
        World.Save(Bank);Bank.Db.Run("COMMIT");
        }catch{Bank.Db.Run("ROLLBACK");throw;}
        Bank.Groups();Version7.Capture(World,"編集後",0,0,1);
    }
    public class Run {
        public int Frequency;
        public int Quality=70,Trials=300,Seconds=20,Stale=150,Seed=42,Diversity=30,Limit=50,Interval=500,Method;
        public int Tried,Accepted,Changed;public double Initial,Best,Last;
        public volatile bool Pause,Stop;
        public long Time;
        public Dictionary<int,Cell> Delta=new Dictionary<int,Cell>();
    }
    public void Improve(int[] selection,Run run,Action<Run> update,bool regenerate=false){
        var all=M.Cells.ToArray();var ids=selection.Where(i=>!Fixed(i)).Distinct().ToArray();
        if(ids.Length==0)throw new Exception("変更可能なタイルがありません。");
        var rand=new Random(run.Seed);var sw=Stopwatch.StartNew();long shown=0;
        var counts=all.GroupBy(c=>c.MaterialId).ToDictionary(g=>g.Key,g=>g.Count());
        Func<int,double> loss=i=>{
            var c=M.Cells[i];var p=Pool[c.MaterialId];
            using(var b=Images.Load(p,24,24,O,false,CancellationToken.None))
            using(var t=ArtColor.Get(p,b,c,O,24,CancellationToken.None))
            using(var sample=Images.Scale(t,4,4,O,true))
                return (run.Quality/70d)*c.Weight*Diff(i,Images.Sample(sample,0,0,4))/48+.025*c.TintPercent*c.TintPercent;
        };
        var errors=ids.ToDictionary(i=>i,i=>loss(i));
        double reward=run.Diversity*3;
        Func<Dictionary<string,int>,double> skew=f=>run.Frequency==0?0:run.Frequency*f.Values.Sum(n=>(double)n*n);
        run.Initial=run.Best=errors.Values.Sum()+reward*(all.Length-counts.Count)+skew(counts);
        int stale=0;
        var candidates=new Dictionary<int,Photo[]>();
        try{
            for(int j=0;j<(regenerate?ids.Length:run.Trials);j++){
                if(run.Pause){sw.Stop();while(run.Pause&&!run.Stop)Thread.Sleep(40);sw.Start();}
                if(run.Stop||!regenerate&&(sw.Elapsed.TotalSeconds>=run.Seconds||stale>=run.Stale))break;
                int a=regenerate?ids[j]:ids[rand.Next(ids.Length)];
                if(!regenerate&&run.Method==0&&j%3==0)a=errors.OrderByDescending(e=>e.Value).First().Key;
                int b=ids[rand.Next(ids.Length)],kind=regenerate?0:rand.Next(5);
                var c=M.Cells[a].Copy();var change=new Dictionary<int,Cell>();
                if(kind==0||kind==4){
                    if(!candidates.ContainsKey(a))candidates[a]=Candidates(a).Take(40).ToArray();
                    var set=candidates[a].Where(p=>p.Id!=c.MaterialId&&(kind!=4||!counts.ContainsKey(p.Id))).ToArray();
                    if(set.Length==0)continue;
                    if(regenerate){
                        var original=M.Cells[a];double bestLoss=double.MaxValue;Cell chosen=null;
                        try{
                            foreach(var candidate in set.Take(original.Weight>1?16:4)){
                                if(run.Stop)break;
                                M.Cells[a]=Assign(a,candidate);
                                if(!Valid())continue;
                                if(M.Cells[a].NextWorkId!=original.NextWorkId){
                                    try{Check();}catch(Exception ex){if(ex.Message.StartsWith("リンク切れ"))continue;throw;}
                                }
                                double lossValue=loss(a);
                                if(lossValue<bestLoss){bestLoss=lossValue;chosen=M.Cells[a];}
                            }
                        }finally{M.Cells[a]=original;}
                        if(chosen==null)continue;
                        c=chosen;
                    }else c=Assign(a,set[rand.Next(Math.Min(12,set.Length))]);
                }else if(kind==1&&a!=b){
                    c=Assign(a,Pool[M.Cells[b].MaterialId]);change[b]=Assign(b,Pool[M.Cells[a].MaterialId]);
                }else if(kind==2)c=Crop(a,rand.Next(101),rand.Next(101),rand.Next(100,135));
                else c.TintPercent=Math.Min(run.Limit,Math.Max(0,c.TintPercent+rand.Next(-8,12)));
                change[a]=c;var old=Replace(change);bool ok=false;
                run.Tried++;stale++;
                try{
                    if(Valid()&&!change.Any(e=>old[e.Key].NextWorkId!=null&&e.Value.NextWorkId!=old[e.Key].NextWorkId)){
                        if(change.Any(e=>e.Value.NextWorkId!=old[e.Key].NextWorkId))Check();
                        var values=change.Keys.ToDictionary(i=>i,i=>loss(i));
                        var next=M.Cells.GroupBy(t=>t.MaterialId).ToDictionary(g=>g.Key,g=>g.Count());
                        run.Last=run.Best+values.Sum(e=>e.Value-errors[e.Key])+reward*(counts.Count-next.Count)+skew(next)-skew(counts);
                        if(regenerate||run.Last<run.Best-.001){
                            ok=true;counts=next;run.Best=run.Last;run.Accepted++;stale=0;
                            foreach(var e in values){errors[e.Key]=e.Value;run.Delta[e.Key]=M.Cells[e.Key];}
                            run.Changed=a;
                        }
                    }
                }catch(InvalidOperationException){throw;}catch(Exception ex){if(!ex.Message.StartsWith("リンク切れ"))throw;}
                finally{if(!ok)Replace(old);}
                run.Time=sw.ElapsedMilliseconds;
                if(run.Time-shown>=run.Interval){update(run);shown=sw.ElapsedMilliseconds;}
            }
            run.Time=sw.ElapsedMilliseconds;update(run);
        }finally{M.Cells=all.ToList();}
    }
}
