using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.ComponentModel;


class FilmWorld {
    public class Item {
        public string id, name, image, map, target;
        public bool fresh;
        public override string ToString(){return name+"   "+id.Substring(0,6);}
    }
    public class Catalog {public bool lazy;public string start,detail,movieStamp;public List<Item> works;}
    public Catalog Data;
    public PhotoBank Bank;
    public BankWorld World;
    public Shelf Shelf;
    public string Folder,Stamp,Id,Title;
    public Dictionary<string,Item> Works;
    public Dictionary<string,Level[]> Detail=new Dictionary<string,Level[]>();
    public Dictionary<string,string[]> Edges=new Dictionary<string,string[]>();
    public Dictionary<string,Work> Local;
    readonly Dictionary<string,LayoutData> maps=new Dictionary<string,LayoutData>();
    public static string Digest(string text){
        using(var m=new MemoryStream(Encoding.UTF8.GetBytes(text)))return Images.Digest(m,CancellationToken.None);
    }
    public string FileIn(string name){
        if(string.IsNullOrEmpty(name)||Path.GetFileName(name)!=name||name.Contains(":"))throw new IOException("不正な作品ファイル名");
        return Path.Combine(Folder,name);
    }
    public FilmWorld(string path,PhotoBank bank=null,BankWorld world=null){
        World=world;Bank=bank;Folder=Path.GetFullPath(path);
        if(world!=null){
            if(world.Ready!=world.Count||world.Summary==null)throw new IOException("世界の生成を完了してください。");
            Shelf=Shelf.Open(world.Folder);Shelf.BankPool=world.Available(bank);
            Id=world.Id;Title=world.Name;Local=Shelf.Works.ToDictionary(w=>w.Id);
            Data=new Catalog{start=Shelf.Start,works=Shelf.Works.Select((w,i)=>new Item{id=w.Id,name=w.Name,target=w.TargetId,map=w.Revision+".json",image=w.Revision+".jpg",fresh=i>=world.Count-world.Added7}).ToList()};
        }else{
            Data=Disk.Read<Catalog>(FileIn("manifest.json"));Id=Data.start;Title=new DirectoryInfo(Folder).Name;
            if(Data.detail!=null)Detail=Disk.Read<Dictionary<string,Level[]>>(FileIn(Data.detail));
        }
        Works=Data.works.ToDictionary(w=>w.id);
        if(!Works.ContainsKey(Data.start))throw new IOException("開始作品がありません。");
        var key=new StringBuilder(Id).Append(Data.movieStamp);
        if(Data.detail!=null)key.Append(Pyramid7.Hash(FileIn(Data.detail)));
        foreach(var item in Data.works){
            Guid test;if(!Guid.TryParseExact(item.id,"N",out test))throw new IOException("作品IDが不正です");
            key.Append(item.id).Append(item.name).Append(item.target).Append(Pyramid7.Hash(FileIn(item.map))).Append(Pyramid7.Hash(FileIn(item.image)));
            if(Local!=null)key.Append(Local[item.id].Revision).Append(Disk.Json().Serialize(Local[item.id].Config.Options)).Append(Disk.Json().Serialize(Local[item.id].Overrides)).Append(Disk.Json().Serialize(Local[item.id].Suppressed7));
            Edges[item.id]=Map(item.id).Cells.Select(c=>c.NextWorkId).Where(k=>k!=null&&Works.ContainsKey(k)).Distinct().ToArray();
        }
        Stamp=Digest(key.ToString());
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.Synchronized)]
    public LayoutData Map(string id){
        LayoutData m;
        if(!maps.TryGetValue(id,out m)){
            int a,b;
            m=Shelf==null?Disk.Read<Publication.WebMap>(FileIn(Works[id].map)).layout:Shelf.Linked(Local[id],Shelf.Works,out a,out b);
            if(m.WorkId!=id||m.Cells.Count!=m.Columns*m.Rows||m.Cells.Count==0)throw new IOException("配置情報が一致しません。");
            if(maps.Count>=24)maps.Clear();maps[id]=m;
        }
        return m;
    }
    public List<string> PathTo(string start,string end){
        if(!Works.ContainsKey(start)||!Works.ContainsKey(end))throw new IOException("作品が見つかりません。");
        var prev=new Dictionary<string,string>{{start,null}};var q=new Queue<string>();q.Enqueue(start);
        while(q.Count!=0&&!prev.ContainsKey(end)){
            var k=q.Dequeue();foreach(var to in Edges[k])if(!prev.ContainsKey(to)){prev.Add(to,k);q.Enqueue(to);}
        }
        if(!prev.ContainsKey(end))throw new IOException(Works[start].name+" から "+Works[end].name+" への経路がありません。");
        var route=new List<string>();for(string k=end;k!=start;k=prev[k])route.Add(k);route.Reverse();return route;
    }
    public Shot Link(string from,string to,bool reverse){
        var id=reverse?to:from;var dest=reverse?from:to;var m=Map(id);
        var c=m.Cells.Where(x=>x.NextWorkId==dest).OrderBy(x=>Math.Pow(x.X+x.Width/2-.5,2)+Math.Pow(x.Y+x.Height/2-.5,2)).FirstOrDefault();
        if(c==null)throw new IOException("直接リンクがありません。");
        return new Shot{From=from,To=to,Reverse=reverse,Tile=m.Cells.IndexOf(c),Material=c.MaterialId};
    }
    public void Check(Movie film){
        if(film.World!=Id||film.Stamp!=Stamp||film.Version!=(World==null?0:World.Generation))throw new IOException("世界の版または配置が変わりました。元の版を開くか、新規プロジェクトを作成してください。");
        string prev=null;
        foreach(var shot in film.Shots){
            if(!Works.ContainsKey(shot.From)||!Works.ContainsKey(shot.To)||prev!=null&&prev!=shot.From||shot.Length<=0||shot.Speed<=0||shot.Hold<0||shot.Zoom<1||shot.Zoom>32)throw new Exception("経路または時間設定を確認してください。");
            if(shot.Tile>=0){
                var c=Map(shot.Reverse?shot.To:shot.From).Cells[shot.Tile];
                if(c.MaterialId!=shot.Material||c.NextWorkId!=(shot.Reverse?shot.From:shot.To))throw new Exception("作品リンクが変わりました。");
            }else if(shot.From!=shot.To)throw new Exception("不連続な作品です。");
            prev=shot.To;
        }
        if(film.Track.Count>0&&film.Shots.Count>0)throw new IOException("記録と演出区間を混在できません。");
        foreach(var k in film.Track)if(!Works.ContainsKey(k.id)||k.z<=0||k.z>10000||double.IsNaN(k.z))throw new IOException("記録内のカメラ情報が不正です。");
        if(film.Shots.Count+film.Track.Count==0)throw new IOException("経路を作成してください。");
    }
    public string Rights(Movie p){
        Check(p);
        if(p.Audio!=""&&!p.AudioOK)throw new IOException("音源の利用権を確認してください。");
        if(!p.Public)return p.Credits;
        if(World==null||p.Pyramid!="")throw new IOException("公開用には素材バンクから世界を選び、外部ピラミッドを解除してください。");
        var ids=new HashSet<string>();var lines=new HashSet<string>();
        foreach(var k in p.Shots.SelectMany(s=>new[]{s.From,s.To}).Concat(p.Track.Select(t=>t.id)).Distinct()){
            ids.Add(Works[k].target);ids.UnionWith(Map(k).Cells.Select(c=>c.MaterialId));
        }
        foreach(var id in ids){
            var f=Bank.Flags(id);
            if(!f.Allowed||!f.Enabled||!Shelf.BankPool.ContainsKey(id))throw new IOException("未許可・使用不能の目標または素材があります。");
            if(f.Credit){
                if(string.IsNullOrWhiteSpace(f.Author)||string.IsNullOrWhiteSpace(f.License)||string.IsNullOrWhiteSpace(f.Source))throw new IOException("必須クレジットを素材バンクで入力してください。");
                lines.Add(f.Author+" / "+f.License+" / "+f.Source);
            }
        }
        lines.Add(p.Credits);
        string credits=string.Join("\r\n",lines);
        foreach(var t in new[]{credits,p.Title,p.End,p.Names?string.Join(" ",Works.Values.Select(v=>v.name)):""})
            if(t.Contains("\\")||System.Text.RegularExpressions.Regex.IsMatch(t,@"(?i)(?:\b[a-z]:/|file:|/Users/|/home/|/mnt/|/storage/)"))throw new IOException("公開テキスト内のローカルパスを確認してください。");
        return credits;
    }
}
class Shot {
    public string From,To,Material;
    public int Tile=-1;
    public bool Reverse;
    public double Length=4,Speed=1,Hold,Angle,X=.5,Y=.5,Zoom=1,Fade=.42;
    public double Span(){return Hold+Length/Speed;}
}
class CameraKey {
    public string id,action;public double t,x,y,z,r;public int tile;
}
class RouteFile {
    public string start,stamp,mode,route;
    public List<CameraKey> keys;
}
class Movie {
    public static readonly string[] Modes={"RELAX","STANDARD","SPEED","DISCOVERY","RANDOM","CINEMA","ENDLESS","INFINITE FLIGHT","DREAM","SPIRAL","FREE CAMERA","BOOMERANG","CINEMA PRO"};
    public static readonly string[] Styles={"AUTO MOVIE","DIRECTOR","REPLAY MOVIE","ENDLESS LOOP","MEMORY MOVIE","SHORT MOVIE","WALLPAPER MOVIE","DISCOVERY MOVIE"};
    public static readonly string[] Routes={"RANDOM","DISCOVERY","NO REPEAT","COMPLETE TOUR","DEEP EXPLORER","GROWING WORLD"};
    public string Id=Guid.NewGuid().ToString("N"),World,Stamp,Source,Name="新しい映像",Mode="CINEMA PRO",Style="AUTO MOVIE",Route="DISCOVERY",Curve="滑らか",Loop="通常";
    public int Width=1920,Height=1080,Fps=30,Seconds=30,Seed=42,Version,Crf=19,Kbps,Segment=5,Memory=2048;
    public bool Public,AudioOK,Repeat=true,Names,Hardware;
    public string Title="",End="",Credits="",Audio="",Pyramid="",Preset="veryfast";
    public double Volume=70,In,Out,FadeIn=1,FadeOut=2,TextSeconds=3,FontSize=5,Position=80;
    public List<Shot> Shots=new List<Shot>();
    public List<CameraKey> Track=new List<CameraKey>();
    public int Frames(){return checked(Fps*Seconds);}
    public void Bind(FilmWorld w){
        World=w.Id;Stamp=w.Stamp;Version=w.World==null?0:w.World.Generation;Source=w.World==null?w.Folder:"";
    }
    public void Auto(FilmWorld w,string first){
        var rng=new Random(Seed);var route=new List<Shot>();var visited=new HashSet<string>{first};
        var k=first;double span=new double[]{7,4,2,4,4,5,4,3,6,5,5,4,5}[Array.IndexOf(Modes,Mode)];
        int n=Math.Max(1,(int)Math.Round(Seconds/span/(Loop=="往復"||Mode=="BOOMERANG"?2:1)));
        for(int i=0;i<n;i++){
            var choices=w.Edges[k].Where(x=>x!=k).ToArray();if(choices.Length==0)choices=w.Edges[k];
            if(choices.Length==0)break;
            var recent=route.Skip(Math.Max(0,route.Count-6)).Select(x=>x.From).ToArray();
            if(Route=="COMPLETE TOUR"&&visited.Count<w.Works.Count&&choices.All(visited.Contains)){
                var seen=new HashSet<string>{k};var q=new Queue<string>();q.Enqueue(k);
                while(q.Count>0){var node=q.Dequeue();if(!visited.Contains(node)){choices=new[]{w.PathTo(k,node)[0]};break;}
                    foreach(var next in w.Edges[node])if(seen.Add(next))q.Enqueue(next);}
            }
            string to=choices.OrderByDescending(x=>rng.NextDouble()+(Route=="RANDOM"?0:(visited.Contains(x)?0:3)+(Route=="GROWING WORLD"&&w.Works[x].fresh?6:0)+(Route=="DEEP EXPLORER"?Math.Log(1+w.Edges[x].Length):0)-(Route=="NO REPEAT"&&recent.Contains(x)?5:0))).First();
            var shot=w.Link(k,to,false);shot.Length=span;
            if(Mode=="RANDOM"){shot.Angle=rng.Next(-20,21);shot.Speed=.7+.6*rng.NextDouble();}
            if(Mode=="SPIRAL")shot.Angle=65;
            if(Mode=="DREAM")shot.Angle=i%2==0?6:-6;
            if(Mode=="RELAX")shot.Hold=.8;
            if(Mode=="CINEMA")shot.Hold=.35;
            if(Mode=="CINEMA PRO")shot.Angle=i%2==0?3:-3;
            if(Mode=="SPEED")shot.Fade=.27;
            route.Add(shot);k=to;visited.Add(k);
        }
        if(Loop=="循環"&&k!=first)foreach(var to in w.PathTo(k,first)){route.Add(w.Link(k,to,false));k=to;}
        if(route.Count==0)route.Add(new Shot{From=k,To=k,Zoom=1.3});
        Shots=route;Track.Clear();
    }
    public Movie Copy(){return Disk.Json().Deserialize<Movie>(Disk.Json().Serialize(this));}
    public void Validate(){
        if(Width<128||Height<128||Width>3840||Height>3840||Width*Height>8294400||Width%2!=0||Height%2!=0||!new[]{24,30,60}.Contains(Fps)||Seconds<1||Seconds>3600||Segment<1||Segment>60||Crf<0||Crf>45||Kbps<0||!new[]{"veryfast","fast","medium","ultrafast"}.Contains(Preset))throw new Exception("解像度は偶数、各辺128～3840、最大4K相当、時間1～3600秒。設定を確認してください。");
        if(Loop=="循環"&&(Shots.Count==0||Shots.First().From!=Shots.Last().To))throw new IOException("循環経路を作り直してください。");
        if(Memory<EstimateMemory())throw new Exception("メモリ予算不足。解像度を下げてください。");
        if(In<0||Out<0||Out>0&&Out<=In||Volume<0||Volume>200||FadeIn<0||FadeOut<0)throw new Exception("BGM設定を確認してください。");
    }
    public long EstimateMemory(){return 720+Width*(long)Height*80/1048576;}
    public long EstimateBytes(){return (long)(Seconds*125d*(Kbps>0?Kbps:Math.Max(3000,Width*Height*Fps*.00024))+Seconds*24000L);}
    public override string ToString(){return Name+"  "+Width+"×"+Height+"  "+Seconds+" 秒";}
}
