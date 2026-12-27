using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;

public class Change {
    public Work Src,Dest;
    public int At;
    public Photo Material;
    public double Cost;
}
public class Placement {
    public Shelf Owner;
    public List<Work> Scope;
    public Topology Before,After;
    public List<Change> Changes=new List<Change>();
    public Dictionary<string,LayoutData> Original=new Dictionary<string,LayoutData>(),Maps=new Dictionary<string,LayoutData>();
    Dictionary<string,Dictionary<string,Photo>> banks=new Dictionary<string,Dictionary<string,Photo>>();
    Dictionary<string,int[]> goals=new Dictionary<string,int[]>();
    Dictionary<string,double> baseline=new Dictionary<string,double>();
    public string Mode,Reason="";
    public double Rmse,NewRmse;
    public long Time;
    public int Violations;
    public int LimitErrors,NearErrors,LockErrors,SourceErrors,ScopeErrors;
    public Placement(Shelf owner,bool selectedOnly){
        Owner=owner;Scope=owner.Works.Where(w=>w.Revision!=null&&(!selectedOnly||w.Publish)).ToList();
        if(!Scope.Any(w=>w.Id==Owner.Start))throw new Exception("生成済みの開始作品を対象に含めてください。");
        foreach(var w in Scope){
            int a,b;var m=owner.Linked(w,Scope,out a,out b);
            Original[w.Id]=m;
        }
        Before=new Topology(Scope,owner.Start,Original);After=Before;
    }
    Dictionary<string,Photo> Bank(Work w,CancellationToken ct){
        var o=w.Config.Options;
        if(Owner.BankPool!=null)return Owner.BankPool;
        string key=o.Fit+"|"+o.Background+"|"+string.Join("|",w.Config.Files);
        Dictionary<string,Photo> bank;
        if(banks.TryGetValue(key,out bank))return bank;
        bank=new Dictionary<string,Photo>();
        foreach(var f in w.Config.Files){
            ct.ThrowIfCancellationRequested();bool hit;
            try{var photo=Images.Analyze(f,o,ct,out hit);bank[photo.Id]=photo;}
            catch(OperationCanceledException){throw;}
            catch(Exception){continue;}
        }
        banks[key]=bank;return bank;
    }
    static bool Near(LayoutData m,int at,string hash,int radius){
        var c=m.Cells[at];
        for(int y=Math.Max(0,c.Row-radius);y<=Math.Min(m.Rows-1,c.Row+radius);y++)
            for(int x=Math.Max(0,c.Column-radius);x<=Math.Min(m.Columns-1,c.Column+radius);x++)
                if(y*m.Columns+x!=at&&m.Cells[y*m.Columns+x].MaterialId==hash)return true;
        return false;
    }
    static double Distance(int rgb,int other){
        double r=(rgb>>16)-(other>>16),g=(rgb>>8&255)-(other>>8&255),b=(rgb&255)-(other&255);
        return r*r+g*g+b*b;
    }
    static int Mix(int a,int b,int percent){
        int v=0;
        for(int j=0;j<24;j+=8)v|=(((a>>j&255)*(100-percent)+(b>>j&255)*percent+50)/100)<<j;
        return v;
    }
    double Cost(Work w,int at,Photo p){
        var m=Maps[w.Id];var c=m.Cells[at];var goal=goals[w.Id];double sum=0;
        for(int i=0;i<16;i++)sum+=Distance(goal[(c.Row*4+i/4)*m.Columns*4+c.Column*4+i%4],Mix(p.Detail[i],c.TintRGB,c.TintPercent));
        return sum/48;
    }
    int[] Reference(Work w,CancellationToken ct){
        bool hit;var o=w.Config.Options;
        var goal=Owner.BankPool!=null?Owner.BankPool[w.TargetId]:Images.Analyze(w.Config.Target,o,ct,out hit);
        if(goal.Id!=w.TargetId)throw new Exception("目標画像の内容が変化しています。再登録してください。");
        using(var im=Images.Load(goal,o.Columns*4,o.Rows*4,o,true,ct)){
            var pixels=new int[im.Width*im.Height];
            for(int y=0;y<im.Height;y++)for(int x=0;x<im.Width;x++)pixels[y*im.Width+x]=im.GetPixel(x,y).ToArgb()&0xffffff;
            return pixels;
        }
    }
    public Bitmap Render(Work w,LayoutData m,CancellationToken ct){
        var o=w.Config.Options;string warning=Engine.Warning(o,Owner.BankPool==null?w.Config.Files.Length:Owner.BankPool.Count);
        if(warning!=null)throw new Exception(warning);
        var photos=Bank(w,ct);int px=m.TilePixels;
        var b=new Bitmap(m.Columns*px,m.Rows*px,PixelFormat.Format24bppRgb);
        try{
            using(var g=Graphics.FromImage(b)){
                foreach(var group in m.Cells.GroupBy(c=>c.MaterialId)){
                    ct.ThrowIfCancellationRequested();
                    if(!photos.ContainsKey(group.Key))throw new Exception("再描画に必要な素材がありません。元ファイルを確認してください。");
                    using(var tile=Images.Load(photos[group.Key],px,px,o,false,ct))
                        foreach(var c in group){
                            int x=px*c.Column,y=px*c.Row;if(c.Effect>0||!c.Crop.SequenceEqual(photos[group.Key].Crop)){
                                using(var art=ArtColor.Get(photos[group.Key],tile,c,o,px,ct))g.DrawImageUnscaled(art,x,y);continue;}
                            g.DrawImageUnscaled(tile,x,y);
                            using(var fill=new SolidBrush(Color.FromArgb(c.TintPercent*255/100,Color.FromArgb(c.TintRGB))))g.FillRectangle(fill,x,y,px,px);
                        }
                }
            }
            return b;
        }catch{b.Dispose();throw;}
    }
    double Error(Work w,LayoutData m,CancellationToken ct){
        var goal=goals[w.Id];double error=0;
        using(var b=Render(w,m,ct))
        using(var small=Images.Scale(b,m.Columns*4,m.Rows*4,w.Config.Options,true)){
            for(int y=0;y<small.Height;y++)for(int x=0;x<small.Width;x++)error+=Distance(goal[y*small.Width+x],small.GetPixel(x,y).ToArgb()&0xffffff);
        }
        return error;
    }
    Change Candidate(bool reverse,CancellationToken ct){
        var graph=After;
        var connected=reverse?Topology.Reach(Owner.Start,graph.In):graph.Seen;
        var need=Scope.Where(w=>!connected.Contains(w.Id)).ToList();
        var edges=reverse?graph.Out:graph.In;
        var excluded=new HashSet<int>(need.Where(w=>edges[w.Id].Any(v=>graph.Component[v]!=graph.Component[w.Id]&&!connected.Contains(v))).Select(w=>graph.Component[w.Id]));
        need.RemoveAll(w=>excluded.Contains(graph.Component[w.Id]));
        var ready=Scope.Where(w=>connected.Contains(w.Id)).ToList();
        Change best=null;
        foreach(var w in reverse?need:ready){
            ct.ThrowIfCancellationRequested();var o=w.Config.Options;var m=Maps[w.Id];var bank=Bank(w,ct);
            var counts=m.Cells.GroupBy(c=>c.MaterialId).ToDictionary(g=>g.Key,g=>g.Count());
            var outgoing=m.Cells.Where(c=>c.NextWorkId!=null).GroupBy(c=>c.NextWorkId).ToDictionary(g=>g.Key,g=>g.Count());
            var allowed=new List<int>();
            for(int i=0;i<m.Cells.Count;i++){
                var c=m.Cells[i];
                if(c.Locked||w.Overrides.ContainsKey(i.ToString())||Changes.Any(ch=>ch.Src==w&&ch.At==i))continue;
                if(c.NextWorkId!=null&&c.NextWorkId!=w.Id&&outgoing[c.NextWorkId]<=1)continue;
                allowed.Add(i);
            }
            foreach(var dest in reverse?ready:need){
                Photo p;
                if(!bank.TryGetValue(dest.TargetId,out p))continue;
                int used;counts.TryGetValue(p.Id,out used);
                if(o.Policy=="UNIQUE"&&used>0||o.Limit>0&&used>=o.Limit)continue;
                foreach(var at in allowed){
                    var c=m.Cells[at];
                    if(c.MaterialId==p.Id||Near(m,at,p.Id,o.Distance))continue;
                    var old=bank[c.MaterialId];if(o.FamilyLimit>0&&old.Family!=p.Family&&m.Cells.Count(q=>bank[q.MaterialId].Family==p.Family)>=o.FamilyLimit)continue;
                    double delta=Cost(w,at,p)-Cost(w,at,old);
                    double shape=Math.Abs(Math.Log((double)p.Oriented().Width/p.Oriented().Height));
                    double score=delta+shape*4+used*.25;
                    if(Mode=="BALANCE"&&delta>64)continue;
                    if(best==null||score<best.Cost)best=new Change{Src=w,Dest=dest,At=at,Cost=score,Material=p};
                }
            }
        }
        return best;
    }
    public void Plan(string mode,CancellationToken ct,Action<string,int> progress){
        var timer=Stopwatch.StartNew();Mode=mode;Changes.Clear();Reason="";After=Before;Violations=0;
        LimitErrors=NearErrors=LockErrors=SourceErrors=ScopeErrors=0;
        double sum=0;int n=0;
        foreach(var w in Scope){
            ct.ThrowIfCancellationRequested();var orig=Original[w.Id];
            Maps[w.Id]=Disk.Json().Deserialize<LayoutData>(Disk.Json().Serialize(orig));
            if(!baseline.ContainsKey(w.Id)){
                goals[w.Id]=Reference(w,ct);baseline[w.Id]=Error(w,orig,ct);
            }
            sum+=baseline[w.Id];progress("画質の測定 "+(++n)+" / "+Scope.Count,n*50/Scope.Count);
        }
        Rmse=Math.Sqrt(sum/(48*Before.Total));
        for(int j=0;mode!="QUALITY"&&j<2*Scope.Count;j++){
            bool reverse=After.Seen.Count==Scope.Count;
            if(reverse&&(mode!="CIRCULATION"||After.Components==1))break;
            var best=Candidate(reverse,ct);
            if(best==null){Reason="変更可能な重複辺が不足、素材の不一致、使用・近接・画質制約のいずれかです。該当目標を素材バンクに追加し、手動固定と設定を確認してください。";break;}
            var c=Maps[best.Src.Id].Cells[best.At];c.MaterialId=best.Material.Id;c.Crop=best.Material.Crop;c.NextWorkId=best.Dest.Id;
            Changes.Add(best);After=new Topology(Scope,Owner.Start,Maps);
            progress("配置改善 "+Changes.Count+" 件",50+Math.Min(45,j*45/Scope.Count));
        }
        var changed=Changes.Select(x=>x.Src).Distinct().ToList();double proposed=sum;
        foreach(var w in changed){
            proposed+=Error(w,Maps[w.Id],ct)-baseline[w.Id];
            var m=Maps[w.Id];var o=w.Config.Options;
            foreach(var ch in Changes.Where(ch=>ch.Src==w)){
                var c=m.Cells[ch.At];
                if((o.Limit>0||o.Policy=="UNIQUE")&&m.Cells.Count(v=>v.MaterialId==c.MaterialId)>(o.Policy=="UNIQUE"?1:o.Limit))LimitErrors++;
                if(Near(m,ch.At,c.MaterialId,o.Distance))NearErrors++;
                if(w.Overrides.ContainsKey(ch.At.ToString()))LockErrors++;
                if(c.MaterialId!=ch.Dest.TargetId||!c.Crop.SequenceEqual(ch.Material.Crop))SourceErrors++;
                if(!Scope.Contains(ch.Dest))ScopeErrors++;
            }
        }
        Violations=LimitErrors+NearErrors+LockErrors+SourceErrors+ScopeErrors;
        NewRmse=Math.Sqrt(Math.Max(0,proposed)/(48*Before.Total));
        if(NewRmse>Rmse*1.05+1e-7||Violations>0){
            Reason="制約超過のため変更を破棄。分割数や素材を増やしてください。";Changes.Clear();After=Before;NewRmse=Rmse;
        }
        Time=timer.ElapsedMilliseconds;progress("比較完了",100);
    }
    public string Report(){
        return string.Format("{0}   {1} 作品   {2} ms\r\n{3}\r\n交換 {4}/{5} ({6:P3})　RMSE {7:F3} → {8:F3} ({9:+0.000;-0.000;0}%)　違反 {10}\r\n{11}",
        Mode,Scope.Count,Time,After.Summary(),Changes.Count,After.Total,Changes.Count/(double)After.Total,Rmse,NewRmse,100*(NewRmse-Rmse)/Math.Max(.000001,Rmse),Violations,Reason)
        +string.Format("\r\n違反内訳　使用上限 {0}　近接 {1}　手動固定 {2}　画像・切り抜き {3}　対象範囲 {4}",LimitErrors,NearErrors,LockErrors,SourceErrors,ScopeErrors);
    }
    public void Apply(CancellationToken ct){
        var saved=Changes.Select(c=>c.Src).Distinct().ToDictionary(w=>w,w=>new{w.Revision,Overrides=new Dictionary<string,string>(w.Overrides)});
        try{
            foreach(var w in saved.Keys){
                ct.ThrowIfCancellationRequested();var map=Maps[w.Id];
                foreach(var ch in Changes.Where(c=>c.Src==w))
                    if(Scope.First(a=>a.TargetId==ch.Dest.TargetId)!=ch.Dest)w.Overrides[ch.At.ToString()]=ch.Dest.Id;
                using(var r=new Result{Map=map,Canvas=Render(w,map,ct)})Owner.Commit(w,r,ct);
            }
            ct.ThrowIfCancellationRequested();Owner.Save();
        }catch{foreach(var item in saved){item.Key.Revision=item.Value.Revision;item.Key.Overrides=item.Value.Overrides;}throw;}
    }
}
