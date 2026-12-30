using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

public class LiveMap {
    public int Target,Seed,X,Y;
    public int[] Tiles,Colors;
}
public class Visit {
    LiveMap active;
    Stream file;
    long offset;
    internal int Id,Columns,Rows;
    public LiveMap Map {
        get{
            if(active!=null)return active;
            lock(file){
                file.Position=offset;
                var reader=new BinaryReader(file);
                var m=new LiveMap{X=Columns,Y=Rows,Target=Id,Seed=reader.ReadInt32(),Tiles=new int[Columns*Rows],Colors=new int[Columns*Rows]};
                for(int i=0;i<m.Tiles.Length;i++){m.Tiles[i]=reader.ReadInt32();m.Colors[i]=reader.ReadInt32();}
                return m;
            }
        }
        set{active=value;Id=value.Target;Columns=value.X;Rows=value.Y;}
    }
    internal void Spill(Stream archive){
        if(active==null)return;
        lock(archive){
            offset=archive.Seek(0,SeekOrigin.End);
            var writer=new BinaryWriter(archive);
            writer.Write(active.Seed);
            for(int i=0;i<active.Tiles.Length;i++){writer.Write(active.Tiles[i]);writer.Write(active.Colors[i]);}
            writer.Flush();file=archive;active=null;
        }
    }
    public float U=.5f,V=.5f,Zoom=1;
    public bool Star;
    public int Parent=-1;
}
public class LiveProject {
    public string Version="live-1.1",Mode="固定",Goal,GoalId;
    public string[] Roots,Ids;
    public bool Sample;
    public int ManualRows;
    public Settings Options=new Settings{Candidates=64,Tint=35,Diversity=70};
    public List<Visit> Visits=new List<Visit>();
    public int Current;
}
sealed class LiveFrame:IDisposable {
    public LiveMap Map;
    public Bitmap Preview,Original;
    public LiveFrame Copy(){return new LiveFrame{Map=Map,Preview=(Bitmap)Preview.Clone(),Original=(Bitmap)Original.Clone()};}
    public void Dispose(){if(Preview!=null)Preview.Dispose();if(Original!=null)Original.Dispose();}
}
sealed class LiveEngine:IDisposable {
    public static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PhotoMosaicLab","rt11");
    public class Entry {public string id {get;set;} public string sha256 {get;set;}}
    public static string[] Animals(){
        foreach(string start in new[]{Application.StartupPath,Environment.CurrentDirectory,Home})
        for(var d=new DirectoryInfo(start);d!=null;d=d.Parent){
            string root=Path.Combine(d.FullName,"lab","animal-world"),manifest=Path.Combine(root,"metadata","manifest.json");
            if(!File.Exists(manifest))continue;
            return Disk.Read<Entry[]>(manifest).Select(e=>Path.Combine(root,"photos",e.id+".jpg")).ToArray();
        }
        throw new IOException("動物写真がありません。docs/animal-world.md を参照し、lab/animal-world を本体の隣に用意してください。");
    }
    public static void VerifySample(string[] roots,List<Photo> pool){
        string root=Path.GetDirectoryName(Path.GetDirectoryName(roots[0]));
        var entries=Disk.Read<Entry[]>(Path.Combine(root,"metadata","manifest.json")).ToDictionary(a=>a.id);
        if(pool.Any(q=>q.Id!=entries[Path.GetFileNameWithoutExtension(q.Path)].sha256))
            throw new IOException("写真が目録と一致しません。元の動物写真を確認してください。");
    }
    public static string[] LegacyPaths(LiveProject p){
        if(p.Ids==null||p.Ids.Length!=1000||p.Roots.Length!=1000)return null;
        var folder=Path.GetDirectoryName(Animals()[0]);
        var root=Path.GetDirectoryName(folder);
        var entries=Disk.Read<Entry[]>(Path.Combine(root,"metadata","manifest-1000.json")).ToDictionary(e=>e.sha256);
        if(!p.Ids.All(entries.ContainsKey))return null;
        return p.Ids.Select(id=>{
            string file=entries[id].id+".jpg";
            if(Path.GetFileName(file)!=file)throw new InvalidDataException();
            string original=Path.Combine(folder,file);
            return File.Exists(original)?original:Path.Combine(root,"previews","thumb",file);
        }).ToArray();
    }
    public static void Remap(LiveProject p,string[] paths,List<Photo> photos){
        var index=photos.Select((q,i)=>new{q.Path,i}).ToDictionary(x=>x.Path,x=>x.i,StringComparer.OrdinalIgnoreCase);
        int[] ids=paths.Select(f=>index[f]).ToArray();
        foreach(var v in p.Visits){
            var m=v.Map;
            for(int i=0;i<m.Tiles.Length;i++)m.Tiles[i]=ids[m.Tiles[i]];
            if(m.Target>=0)m.Target=ids[m.Target];
            v.Map=m;
        }
        p.Ids=null;p.Sample=false;p.Roots=paths;
    }
    public static List<Photo> Scan(string[] roots,CancellationToken ct,Action<string,int> report,out string[] errors){
        string key;
        using(var s=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(string.Join("\n",roots.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)))))
            key=Images.Digest(s,ct);
        using(var mutex=new Mutex(false,"PhotoMosaicLab-"+key)){
            try{
                while(!mutex.WaitOne(200)){ct.ThrowIfCancellationRequested();report("同じ素材バンクを使用中です。待機しています",0);}
            }catch(AbandonedMutexException){}
            try{return ScanLocked(key,roots,ct,report,out errors);}
            finally{mutex.ReleaseMutex();}
        }
    }
    static List<Photo> ScanLocked(string key,string[] roots,CancellationToken ct,Action<string,int> report,out string[] errors){
        using(var bank=new PhotoBank(Path.Combine(Home,key))){
            foreach(string path in roots)bank.Roots[path]=false;
            bank.Scan(ct,report);
            errors=bank.Issues.ToArray();
            var pool=bank.Available().Select(r=>r.P).ToList();
            if(pool.Count==0)throw new IOException("使用できる写真がありません。"+errors.FirstOrDefault());
            return pool;
        }
    }
    public readonly List<Photo> Pool;
    public readonly LiveProject P;
    public Photo Goal;
    readonly Settings opt;
    readonly PhotoSearch search;
    readonly object gate=new object();
    readonly Dictionary<int,Bitmap> thumbs=new Dictionary<int,Bitmap>();
    readonly Queue<int> fifo=new Queue<int>();
    readonly LinkedList<LiveFrame> recent=new LinkedList<LiveFrame>();
    volatile bool closed;
    FileStream historyFile;
    int spilled;
    public void TrimHistory(){
        while(spilled<P.Visits.Count-32){
            if(historyFile==null)historyFile=new FileStream(Path.Combine(Path.GetTempPath(),Path.GetRandomFileName()),
                FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,32768,FileOptions.DeleteOnClose);
            P.Visits[spilled].Spill(historyFile);spilled++;
        }
    }
    public int Hits,Requests,Generated;
    public long PlaceMs,PaintMs,LoadMs,TotalMs,ExportMs;
    public LiveEngine(LiveProject p,List<Photo> photos,CancellationToken ct){
        Pool=photos;P=p;opt=p.Options;opt.Validate();
        var ids=photos.Select(q=>q.Id).ToArray();
        bool hit;
        Goal=Images.Analyze(p.Goal,opt,ct,out hit);
        if(p.Ids!=null&&(!ids.SequenceEqual(p.Ids)||p.GoalId!=Goal.Id))throw new IOException("素材または目標が変わりました。元のファイルを戻すか、新規作成してください。");
        p.Ids=ids;p.GoalId=Goal.Id;
        for(int i=0;i<p.Visits.Count;i++){
            var v=p.Visits[i];var m=v.Map;
            if(v.Parent>=i||v.Parent< -1||m.X!=opt.Columns||m.Y<1||m.Y>600||m.X>300||m.X*m.Y>160000||m.Target< -1||m.Target>=photos.Count||
               m.Tiles.Length!=m.X*m.Y||m.Colors.Length!=m.Tiles.Length||m.Tiles.Any(k=>k<0||k>=photos.Count)||
               !(v.Zoom>=1&&v.Zoom<=600&&v.U>=0&&v.U<=1&&v.V>=0&&v.V<=1))throw new InvalidDataException("履歴の内容が不正です。");
        }
        search=new PhotoSearch(photos,opt);
    }
    public Photo Source(int id){return id<0?Goal:Pool[id];}
    static void Check(Photo p){
        var f=new FileInfo(p.Path);
        if(!f.Exists||f.Length!=p.Bytes||f.LastWriteTimeUtc.ToString("o")!=p.Modified)
            throw new IOException("素材変更を検出しました。再登録してください。"+f.Name);
    }
    public LiveFrame Prepare(int id,int seed,int[] history,CancellationToken ct,Action<Bitmap> ready=null,LiveMap restore=null,Action<int> progress=null){
        lock(gate){
            ct.ThrowIfCancellationRequested();
            if(closed)throw new OperationCanceledException();
            var sw=Stopwatch.StartNew();
            var photo=Source(id);
            Check(photo);
            foreach(var item in Pool){ct.ThrowIfCancellationRequested();Check(item);}
            Requests++;
            // The bank snapshot, algorithm and settings are immutable within this session.
            foreach(var f in recent){
                if(restore!=null?restore==f.Map:f.Map.Target==id&&seed==f.Map.Seed&&history==null){
                    Hits++;recent.Remove(f);recent.AddFirst(f);return f.Copy();
                }
            }
            var frame=new LiveFrame();
            try{
                Size s=photo.Oriented();
                double scale=Math.Min(1,1440d/Math.Max(s.Width,s.Height));
                frame.Original=Images.Load(photo,Math.Max(1,(int)(s.Width*scale)),Math.Max(1,(int)(s.Height*scale)),opt,true,ct);
                LoadMs=sw.ElapsedMilliseconds;
                if(ready!=null)ready((Bitmap)frame.Original.Clone());
                int cols=opt.Columns,rows=Density.Rows(cols,s,P.ManualRows);
                if(restore!=null)rows=restore.Y;
                Density.Check(cols,rows,Pool.Count,opt);
                int n=cols*rows;
                if(restore==null){
                    var map=new LiveMap{X=cols,Y=rows,Target=id,Seed=seed,Tiles=new int[n],Colors=new int[n]};
                    var counts=new int[Pool.Count];var r=new Random(seed);
                    search.BeginLive(P.Mode=="ランダム"?r:null,history);
                    using(var sample=Images.Scale(frame.Original,cols*4,rows*4,opt,true)){
                        for(int k=0;k<n;k++){
                            ct.ThrowIfCancellationRequested();
                            int x=k%cols,y=k/cols;
                            var goal=Images.Sample(sample,x*4,y*4,4);
                            int mean=Images.Reduce(goal,4,1)[0],start=r.Next(Pool.Count);
                            int best=search.Pick(goal,mean,counts,map.Tiles,x,y,start,false);
                            if(best<0)best=search.Pick(goal,mean,counts,map.Tiles,x,y,start,true);
                            if(best<0)throw new IOException("配置できません。");
                            map.Colors[k]=mean;map.Tiles[k]=best;counts[best]++;
                            if(progress!=null&&x==0)progress(70*y/rows);
                        }
                    }
                    restore=map;
                }
                if(restore.X!=cols||restore.Y!=rows||restore.Tiles.Length!=n||restore.Colors.Length!=n)throw new InvalidDataException("配置サイズ不一致");
                frame.Map=restore;
                PlaceMs=sw.ElapsedMilliseconds-LoadMs;
                int size=Math.Min(40,Math.Max(4,2400/Math.Max(cols,rows)));
                frame.Preview=new Bitmap(cols*size,rows*size,PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(frame.Preview)){
                    g.InterpolationMode=InterpolationMode.Bilinear;g.PixelOffsetMode=PixelOffsetMode.Half;
                    for(int k=0;k<n;k++){
                        ct.ThrowIfCancellationRequested();
                        int i=restore.Tiles[k],key=i*41+size;Bitmap tile;
                        if(!thumbs.TryGetValue(key,out tile)){
                            tile=Images.Load(Pool[i],size,size,opt,false,ct);
                            thumbs.Add(key,tile);fifo.Enqueue(key);
                            if(fifo.Count>2048){int old=fifo.Dequeue();thumbs[old].Dispose();thumbs.Remove(old);}
                        }
                        var rect=new Rectangle(k%cols*size,k/cols*size,size,size);
                        g.DrawImageUnscaled(tile,rect.Location);
                        using(var b=new SolidBrush(Color.FromArgb(opt.Tint*255/100,Color.FromArgb(restore.Colors[k]))))g.FillRectangle(b,rect);
                        if(progress!=null&&k%cols==0)progress(70+30*k/n);
                    }
                }
                PaintMs=sw.ElapsedMilliseconds-PlaceMs-LoadMs;
                recent.AddFirst(frame.Copy());
                if(recent.Count>(cols>=100?3:5)){recent.Last.Value.Dispose();recent.RemoveLast();}
                TotalMs+=sw.ElapsedMilliseconds;Generated++;
                return frame;
            }catch{frame.Dispose();throw;}
        }
    }
    public void Export(LiveMap m,int px,string file,bool split,bool jpg,CancellationToken ct,Action<int> report){
        var sw=Stopwatch.StartNew();
        if(px<8||px>2048||(!split&&!Density.Single(m.X*px,m.Y*px)))throw new IOException("出力範囲外です。分割 PNG を選んでください。");
        var pool=Pool.ToDictionary(x=>x.Id);
        var layout=new LayoutData{Columns=m.X,Rows=m.Y,TilePixels=px};
        for(int i=0;i<m.Tiles.Length;i++){
            var p=Pool[m.Tiles[i]];
            layout.Cells.Add(new Cell{Column=i%m.X,Row=i/m.X,MaterialId=p.Id,Crop=p.Crop,TintRGB=m.Colors[i],TintPercent=opt.Tint});
        }
        foreach(int k in m.Tiles.Distinct())Check(Pool[k]);
        var level=new Pyramid7.Level{width=m.X*px,height=m.Y*px};
        string temp=file+"."+Guid.NewGuid().ToString("N")+".partial";
        if(split)Directory.CreateDirectory(temp);
        int side=split?Math.Max(1,2048/px)*px:Math.Max(level.width,level.height);
        for(int y=0;y<level.height;y+=side)for(int x=0;x<level.width;x+=side){
            ct.ThrowIfCancellationRequested();
            using(var b=new Bitmap(Math.Min(side,level.width-x),Math.Min(side,level.height-y))){
                if(px<=128)Density.Paint(b,x,y,m,Pool,opt,px,ct);
                else Pyramid7.Paint(b,x,y,level,layout,opt,pool,ct);
                Disk.Write(split?Path.Combine(temp,y+"_"+x+".png"):file,s=>b.Save(s,jpg?ImageFormat.Jpeg:ImageFormat.Png),ct);
            }
            report((int)(100d*(y*1L*level.width+Math.Min(side,level.height-y)*(x+Math.Min(side,level.width-x)))/level.height/level.width));
        }
        if(split){ct.ThrowIfCancellationRequested();Directory.Move(temp,file);}
        ExportMs=sw.ElapsedMilliseconds;
    }
    public void Dispose(){
        closed=true;
        // A decoder may still be unwinding after cancellation. Never wait for it on the UI thread.
        if(!Monitor.TryEnter(gate)){Task.Run(()=>{lock(gate)FreeCache();});return;}
        try{FreeCache();}finally{Monitor.Exit(gate);}
    }
    void FreeCache(){
        if(historyFile!=null){lock(historyFile)historyFile.Dispose();historyFile=null;}
        foreach(var f in recent)f.Dispose();
        foreach(var b in thumbs.Values)b.Dispose();
        recent.Clear();thumbs.Clear();
    }
}