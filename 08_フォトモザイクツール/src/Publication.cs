using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

public class Publication {
    public HashSet<string> Allowed=new HashSet<string>();
    public int Reused,Unneeded;
    public string Summary,Previous;
    public List<string> Obsolete=new List<string>();
    Dictionary<string,string> hashes;
    public static List<Work> Selected(Shelf s){return s.Works.Where(w=>w.Publish&&w.Revision!=null).ToList();}
    public static Dictionary<string,string> Candidates(Shelf s,CancellationToken ct){
        var scope=Selected(s);var needed=new HashSet<string>();
        foreach(var w in scope){
            ct.ThrowIfCancellationRequested();
            var m=Disk.Read<LayoutData>(s.FileOf(w,".json"));
            needed.UnionWith(m.Cells.Select(c=>c.MaterialId));
        }
        needed.ExceptWith(s.Works.Where(w=>!w.Publish&&!scope.Any(t=>t.TargetId==w.TargetId)).Select(w=>w.TargetId));
        var found=new Dictionary<string,string>();
        foreach(string file in scope.SelectMany(w=>w.Config.Files).Distinct(StringComparer.OrdinalIgnoreCase)){
            ct.ThrowIfCancellationRequested();
            try{
                using(var stream=File.OpenRead(file)){
                    string hash=Images.Digest(stream,ct);
                    if(needed.Remove(hash))found.Add(hash,file);
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
            if(needed.Count==0)break;
        }
        return found;
    }
    public bool Reuse(string dir,string file){
        if(string.IsNullOrEmpty(Previous))return false;
        if(hashes==null){
            string index=Path.Combine(Previous,"checksums.json");
            hashes=File.Exists(index)?Disk.Read<Dictionary<string,string>>(index):new Dictionary<string,string>();
        }
        string old=Path.Combine(Previous,file),hash;
        if(!hashes.TryGetValue(file,out hash)||!File.Exists(old)||(File.GetAttributes(old)&FileAttributes.ReparsePoint)!=0)return false;
        using(var stream=File.OpenRead(old)){
            if(Images.Digest(stream,CancellationToken.None)!=hash)return false;
            using(var image=Image.FromStream(stream)){
                if(image.PropertyIdList.Contains(274)||image.PropertyIdList.Contains(34853))return false;
                int px=int.Parse(Path.GetFileNameWithoutExtension(file).Split('-').Last());
                if(image.Width!=px||image.Height!=px)return false;
            }
        }
        File.Copy(old,Path.Combine(dir,file));Reused++;return true;
    }
    public void Finish(string dir,List<Work> scope,Hybrid data,CancellationToken ct){
        var ids=new HashSet<string>(scope.Select(w=>w.Id));
        var used=new HashSet<string>();var derivatives=new Dictionary<string,string>();
        foreach(var w in scope){
            ct.ThrowIfCancellationRequested();
            var json=Path.Combine(dir,w.Id+".json");
            var doc=Disk.Read<WebMap>(json);var m=doc.layout;
            if(m.WorkId!=w.Id||m.TargetId!=w.TargetId||m.Cells.Count!=m.Columns*m.Rows||m.Cells.Any(c=>c.NextWorkId!=null&&!ids.Contains(c.NextWorkId)))throw new Exception("配置と作品一覧が一致しません。");
            foreach(var c in m.Cells){
                var suffix="-"+m.BackgroundRGB.ToString("X6")+"-"+(m.CropMode=="contain"?1:0);
                used.Add(c.MaterialId+suffix);
                if(c.DetailId!=null){
                    used.Add(c.DetailId+suffix);derivatives.Add(c.DetailId,c.MaterialId);
                }
            }
            if(!File.Exists(Path.Combine(dir,w.Id+".jpg"))||!File.Exists(Path.Combine(dir,w.Id+".small.jpg")))throw new Exception("画像が不足しています。");
        }
        var sizes=new SortedDictionary<int,long>();
        foreach(var pair in data.levels){
            string id=pair.Key.Split('-')[0];
            if(!used.Contains(pair.Key)||!Allowed.Contains(derivatives.ContainsKey(id)?derivatives[id]:id))throw new Exception("未許可素材を検出しました。");
            foreach(var l in pair.Value){
                if(!sizes.ContainsKey(l.px))sizes[l.px]=0;
                sizes[l.px]+=new FileInfo(Path.Combine(dir,l.src)).Length;
            }
        }
        var current=new Dictionary<string,string>();
        foreach(var f in Directory.GetFiles(dir)){
            ct.ThrowIfCancellationRequested();
            using(var stream=File.OpenRead(f))current.Add(Path.GetFileName(f),Images.Digest(stream,ct));
        }
        Disk.Save(Path.Combine(dir,"checksums.json"),current,ct);
        if(!string.IsNullOrEmpty(Previous)){
            Obsolete=Directory.GetFiles(Previous).Select(Path.GetFileName).Where(f=>f!="checksums.json"&&!current.ContainsKey(f)).ToList();
            Unneeded=Obsolete.Count;
        }
        Summary=string.Format("高精細素材 {0} 種　再利用 {1} 枚　旧出力のみ {2} 件\r\n",data.levels.Count,Reused,Unneeded)+
            string.Join("\r\n",sizes.Select(p=>p.Key+" px   "+p.Value.ToString("N0")+" bytes"));
    }
    public class WebMap {public LayoutData layout {get;set;}}
    public static string Verify(string dir){
        var sums=Disk.Read<Dictionary<string,string>>(Path.Combine(dir,"checksums.json"));
        int failures=0;
        foreach(var pair in sums){
            if(Path.GetFileName(pair.Key)!=pair.Key)throw new Exception("対象外のパスです。");
            string f=Path.Combine(dir,pair.Key);
            if(!File.Exists(f)){failures++;continue;}
            using(var stream=File.OpenRead(f))if(Images.Digest(stream,CancellationToken.None)!=pair.Value)failures++;
        }
        return "照合 "+sums.Count+" 件　不一致・欠落 "+failures+" 件";
    }
}
