using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;

public class Work {
    public double Error7;
    public Project Config;
    public string Name,TargetId,Revision,Failure;
    public bool Publish;
    public Dictionary<string,string> Suppressed7=new Dictionary<string,string>();
    public Dictionary<string,string> Overrides=new Dictionary<string,string>();
    public string Id {get{return Config.WorkId;}}
}
public class Shelf {
    [System.Web.Script.Serialization.ScriptIgnore] public Dictionary<string,Photo> BankPool;
    public string Version="2",Start;
    public List<Work> Works=new List<Work>();
    public int Fresh7;
    public double Seconds;
    public int Completed;
    public long ExportBytes;
    [System.Web.Script.Serialization.ScriptIgnore] public string Root;
    static object gate=new object();
    public static Shelf Open(string root){
        Directory.CreateDirectory(root);
        string f=Path.Combine(root,"catalog.json");
        var s=File.Exists(f)?Disk.Read<Shelf>(f):new Shelf();
        s.Root=root;return s;
    }
    public void Save(){
        lock(gate){
            var f=Path.Combine(Root,"catalog.json");var tmp=f+Guid.NewGuid().ToString("N");
            Disk.Save(tmp,this,CancellationToken.None);
            for(int retry=0;;retry++){
                try{
                    if(File.Exists(f))File.Replace(tmp,f,null);else File.Move(tmp,f);
                    break;
                }catch(IOException){if(retry>=8)throw;Thread.Sleep(30*(retry+1));}
            }
        }
    }
    public string FileOf(Work w,string suffix){return Path.Combine(Root,w.Revision+suffix);}
    public Work Add(Project p,string name,string target){
        var copy=Disk.Json().Deserialize<Project>(Disk.Json().Serialize(p));
        if(Works.Any(a=>a.Id==copy.WorkId))copy.WorkId=Guid.NewGuid().ToString("N");
        var w=new Work{Config=copy,Name=name,TargetId=target};
        Works.Add(w);if(Start==null)Start=w.Id;return w;
    }
    public void Commit(Work w,Result r,CancellationToken ct){
        string rev=Guid.NewGuid().ToString("N"),path=Path.Combine(Root,rev);
        r.Map.WorkId=w.Id;
        Disk.Write(path+".jpg",s=>r.Canvas.Save(s,ImageFormat.Jpeg),ct);
        using(var b=Images.Scale(r.Canvas,160,Math.Max(1,Math.Min(320,160*r.Canvas.Height/r.Canvas.Width)),w.Config.Options,true))
            Disk.Write(path+".thumb.jpg",s=>b.Save(s,ImageFormat.Jpeg),ct);
        Disk.Save(path+".json",r.Map,ct);
        if(w.TargetId!=r.Map.TargetId)w.Overrides.Clear();
        w.TargetId=r.Map.TargetId;w.Revision=rev;w.Failure=null;
    }
    public void Batch(IEnumerable<Work> input,bool force,CancellationToken ct,Action<string,int> report){
        var jobs=input.Where(w=>force||w.Revision==null||w.Failure!=null).ToArray();
        int done=0,bad=0;
        var sw=Stopwatch.StartNew();var bank=new List<Photo>();string last=null;
        foreach(var w in jobs){
            ct.ThrowIfCancellationRequested();
            try{
                var p=w.Config;var o=p.Options;bool hit;
                string key=o.Fit+"|"+o.Background+"|"+string.Join("|",p.Files);
                if(key!=last){
                    last=null;bank.Clear();var ids=new HashSet<string>();
                    foreach(string f in p.Files){
                        ct.ThrowIfCancellationRequested();
                        try{var photo=Images.Analyze(f,o,ct,out hit);if(ids.Add(photo.Id))bank.Add(photo);}
                        catch(OperationCanceledException){throw;}catch(Exception){continue;}
                    }
                    last=key;
                }
                var goal=Images.Analyze(p.Target,o,ct,out hit);
                if(goal.Id!=w.TargetId)throw new Exception("目標画像の内容が変更されています");
                using(var res=Engine.Make(goal,bank,o,w.Id,ct,v=>{
                    double elapsed=sw.Elapsed.TotalSeconds,frac=done+v/100d;
                    if(v%10==0)report(string.Format("{0}/{1}  成功 {2}  失敗 {3}  経過 {4:F1} 秒  残り約 {5:F1} 秒",done,jobs.Length,done-bad,bad,elapsed,elapsed*(jobs.Length-frac)/Math.Max(.01,frac)),(done*100+v)/jobs.Length);
                }))Commit(w,res,ct);
            }catch(OperationCanceledException){throw;}catch(Exception ex){w.Failure=ex.Message;bad++;}
            done++;Seconds=sw.Elapsed.TotalSeconds;Completed=done;Save();
            report(string.Format("成功 {0}  失敗 {1}  経過 {2:F1} 秒  残り約 {3:F1} 秒",done-bad,bad,Seconds,Seconds*(jobs.Length-done)/done),done*100/jobs.Length);
        }
        if(done==0)report("未生成・失敗作品なし",100);
    }
    public LayoutData Linked(Work w,List<Work> scope,out int auto,out int broken){
        var map=Disk.Read<LayoutData>(FileOf(w,".json"));
        map.WorkId=w.Id;auto=broken=0;
        var ids=new HashSet<string>(scope.Select(a=>a.Id));
        var targets=scope.Where(a=>a.Revision!=null).GroupBy(a=>a.TargetId).ToDictionary(g=>g.Key,g=>g.First().Id);
        for(int i=0;i<map.Cells.Count;i++){
            var c=map.Cells[i];string dest;
            if(w.Overrides.TryGetValue(i.ToString(),out dest)){
                if(dest!=""&&!ids.Contains(dest))broken++;
                c.NextWorkId=ids.Contains(dest)?dest:null;
            }else if(w.Suppressed7.TryGetValue(i.ToString(),out dest)&&dest==c.MaterialId)c.NextWorkId=null;
            else if(targets.TryGetValue(c.MaterialId,out dest)){c.NextWorkId=dest;auto++;}
            else c.NextWorkId=null;
        }
        return map;
    }
    public string Stats(){
        var graph=new Dictionary<string,HashSet<string>>();int total=0,linked=0,automatic=0,broken=0;
        foreach(var w in Works){
            var set=graph[w.Id]=new HashSet<string>();if(w.Revision==null)continue;
            int a,b;var m=Linked(w,Works.Where(v=>v.Revision!=null).ToList(),out a,out b);
            automatic+=a;broken+=b;total+=m.Cells.Count;
            foreach(var c in m.Cells)if(c.NextWorkId!=null){set.Add(c.NextWorkId);linked++;}
        }
        Func<string,HashSet<string>> reach=id=>{
            var found=new HashSet<string>();var pending=new Stack<string>();
            if(id!=null&&graph.ContainsKey(id))foreach(var dest in graph[id])pending.Push(dest);
            while(pending.Count>0){var x=pending.Pop();if(found.Add(x))foreach(var d in graph[x])pending.Push(d);}
            return found;
        };
        var seen=reach(Start);seen.Add(Start);
        var cycles=Works.Where(w=>reach(w.Id).Contains(w.Id)).ToList();
        return string.Format("生成 {0}/{1}　リンク {2} 組　関連 {3}　未関連 {4}　切れ {5}　自動 {6:P1}\r\n直近 {7} 件 {8:F2} 秒　平均 {9:F3} 秒　Web {10:N0} bytes　{11}\r\n到達不能 {12}　循環 {13} 作品 {14}",
            Works.Count(w=>w.Revision!=null),Works.Count,graph.Values.Sum(v=>v.Count),linked,total-linked,broken,automatic/(double)Math.Max(total,1),
            Completed,Seconds,Seconds/Math.Max(1,Completed),ExportBytes,Lab.Memory(),string.Join(" ",Works.Where(w=>!seen.Contains(w.Id)).Select(w=>w.Name)),cycles.Count,string.Join(" ",cycles.Select(w=>w.Name)));
    }
    public long Estimate(){return Works.Where(w=>w.Publish&&w.Revision!=null).Sum(w=>new FileInfo(FileOf(w,".jpg")).Length+new FileInfo(FileOf(w,".json")).Length+30000L)+60000;}
    public void Export(string dir,string template,bool experiments,CancellationToken ct,Action<string,int> progress,Publication publication=null){
        var scope=Works.Where(w=>w.Publish&&w.Revision!=null).ToList();
        if(scope.Count==0||!scope.Any(w=>w.Id==Start))throw new Exception("生成済みの開始作品を出力対象に含めてください。");
        if(Directory.Exists(dir))throw new Exception("新規フォルダを指定してください。");
        var temp=dir+".partial-"+Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(temp);
        foreach(string f in new[]{"index.html","viewer.js","style.css","gpu.js","camera.js","lab.js","discovery.js","hunt.js","game.json"})File.Copy(Path.Combine(template,f),Path.Combine(temp,f));
        var items=new List<object>();var textures=new HashSet<string>();
        var edges=new Dictionary<string,string[]>();var details=new Hybrid();
        var photos=new Dictionary<string,Photo>();
        if(publication==null)publication=new Publication();
        foreach(var w in scope){
            ct.ThrowIfCancellationRequested();int a,b;var m=Linked(w,scope,out a,out b);
            string path=Path.Combine(temp,w.Id);
            int width=m.Columns*m.TilePixels,height=m.Rows*m.TilePixels;
            double scale=Math.Min(1,2048.0/Math.Max(width,height));
            if(scale==1)File.Copy(FileOf(w,".jpg"),path+".jpg");
            else{
                width=Math.Max(1,(int)Math.Round(width*scale));height=Math.Max(1,(int)Math.Round(height*scale));
                using(var original=new Bitmap(FileOf(w,".jpg")))
                using(var scaled=Images.Scale(original,width,height,w.Config.Options,true))scaled.Save(path+".jpg",ImageFormat.Jpeg);
            }
            File.Copy(FileOf(w,".thumb.jpg"),path+".small.jpg");
            var o=w.Config.Options;
            if(w.Name.Contains("\\")||w.Name.Contains("/")||w.Name.Contains(":"))throw new Exception("公開用作品名からパス記号を除いてください。");
            items.Add(new {fresh=Fresh7>0&&items.Count>=scope.Count-Fresh7,id=w.Id,name=w.Name,target=w.TargetId,width,height,image=w.Id+".jpg",preview=w.Id+".small.jpg",map=w.Id+".json"});
            var shapes=new Dictionary<string,double>();var direct=new Dictionary<string,string>();
            edges[w.Id]=m.Cells.Where(c=>c.NextWorkId!=null).Select(c=>c.NextWorkId).Distinct().ToArray();
            if(o.Fit||experiments||publication.Allowed.Count>0){
                var needed=new HashSet<string>(m.Cells.Select(c=>c.MaterialId));
                if(BankPool!=null){
                    foreach(var id in needed.ToArray()){
                        ct.ThrowIfCancellationRequested();
                        Photo p;if(!BankPool.TryGetValue(id,out p)||!publication.Allowed.Contains(id))throw new Exception("未許可または参照不能の素材です");
                        var size=p.Oriented();shapes[id]=size.Width/(double)size.Height;
                        details.Add(p,o,temp,ct,publication);needed.Remove(id);
                    }
                }
                foreach(string file in w.Config.Files){
                    ct.ThrowIfCancellationRequested();bool hit;Photo p;
                    string key=o.Fit+"|"+o.Background+"|"+file;
                    if(!photos.TryGetValue(key,out p)){
                        try{p=Images.Analyze(file,o,ct,out hit);photos.Add(key,p);}
                        catch(OperationCanceledException){throw;}catch(Exception){continue;}
                    }
                    if(!needed.Remove(p.Id))continue;
                    Size size=p.Oriented();shapes[p.Id]=size.Width/(double)size.Height;
                    if(publication.Allowed.Contains(p.Id))details.Add(p,o,temp,ct,publication);
                    if(experiments){
                        string tile=p.Id+"-"+(o.Background&0xffffff).ToString("X6")+"-"+(o.Fit?1:0)+".jpg";direct[p.Id]=tile;
                        if(textures.Add(tile))File.Copy(p.Thumb,Path.Combine(temp,tile+".png"));
                    }
                    if(needed.Count==0)break;
                }
                if(needed.Count>0&&(experiments||o.Fit||needed.Overlaps(publication.Allowed)))throw new Exception("必要な素材が見つかりません。元画像を再確認してください。");
            }
            if(experiments){
                using(var im=new Bitmap(path+".jpg"))
                for(int y=0;y<height;y+=256)for(int x=0;x<width;x+=256)
                    using(var part=im.Clone(new Rectangle(x,y,Math.Min(256,width-x),Math.Min(256,height-y)),PixelFormat.Format24bppRgb))
                        part.Save(path+"-"+x/256+"-"+y/256+".jpg",ImageFormat.Jpeg);
            }
            if(BankPool!=null)foreach(var tile in m.Cells)ArtColor.Bake(details,BankPool[tile.MaterialId],tile,o,temp,ct);
            var levels=BankPool==null?null:m.Cells.Select(c=>(c.DetailId??c.MaterialId)+"-"+m.BackgroundRGB.ToString("X6")+"-"+(o.Fit?1:0)).Distinct().Where(k=>details.levels.ContainsKey(k)).ToDictionary(k=>k,k=>details.levels[k]);
            Disk.Save(path+".json",new{layout=m,shapes,direct,levels},ct);
            progress("Web "+items.Count+" / "+scope.Count,items.Count*100/scope.Count);
        }
        string detail=details.levels.Count>0?"detail.json":null;
        if(detail!=null)Disk.Save(Path.Combine(temp,detail),details.levels,ct);
        Disk.Save(Path.Combine(temp,"manifest.json"),new{version="9.0",movieStamp=Guid.NewGuid().ToString("N"),lazy=BankPool!=null,start=Start,works=items,experiments,edges,detail},ct);
        publication.Finish(temp,scope,details,ct);
        ct.ThrowIfCancellationRequested();
        Directory.Move(temp,dir);
        ExportBytes=Directory.GetFiles(dir).Sum(f=>new FileInfo(f).Length);Save();
    }
}
