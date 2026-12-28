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


static class Mega {
    public static int Workers(BankWorld w){
        int auto=Math.Min(4,Math.Max(1,Environment.ProcessorCount/2));
        var per=Math.Max(192L,w.Options.Memory/1048576+64);
        int budget=Math.Min(8192,Math.Max(512,w.MemoryMiB));
        if(per>budget-256)throw new IOException("メモリ予算を増やすか分割数を下げてください。");
        return Math.Min((int)((budget-256)/per),w.Threads==0?auto:Math.Max(1,Math.Min(4,w.Threads)));
    }
    public static void Space(string path,long bytes){
        var root=Path.GetPathRoot(Path.GetFullPath(path));
        if(root.Length<=3&&new DriveInfo(root).AvailableFreeSpace<bytes+128L*1048576)throw new IOException("ディスク空き容量が不足しています。必要目安 "+(bytes/1048576)+" MiB ＋ 128 MiB");
    }
    public static bool Attach(LayoutData map,Work work,Photo p,Settings o,Dictionary<string,Photo> pool,bool preserve){
        if(map.Cells.Any(c=>c.MaterialId==p.Id))return true;
        if(o.FamilyLimit>0&&map.Cells.Count(c=>pool[c.MaterialId].Family==p.Family)>=o.FamilyLimit)return false;
        var candidates=map.Cells.Where((c,i)=>!c.Locked&&!work.Overrides.ContainsKey(i.ToString())&&(!preserve||c.NextWorkId==null));
        var best=candidates.OrderBy(c=>Engine.Difference(p.Average,c.TintRGB)*c.Weight).FirstOrDefault();
        if(best==null)return false;
        best.MaterialId=p.Id;best.Crop=p.Crop;
        return true;
    }
    public static void Build(BankWorld w,PhotoBank bank,Shelf shelf,List<Photo> pool,int redo,CancellationToken ct,Action<string,int> report,bool preview=false){
        int count=w.Count,threads=Workers(w),startCount=shelf.Works.Count;
        Space(shelf.Root,(long)(count-w.Ready+1)*w.Options.Columns*w.Options.Rows*(w.Options.Pixels*w.Options.Pixels*3L+600));
        var timer=Stopwatch.StartNew();var all=shelf.BankPool;
        var checkpoint=Path.Combine(shelf.Root,"jobs7");Directory.CreateDirectory(checkpoint);
        for(int i=startCount;i<count;i++){
            var target=all[w.Targets[i]];
            shelf.Add(new Project{Files=new string[0],Options=w.Options,Target=target.Path},"作品 "+(i+1),target.Id).Publish=true;
        }
        shelf.Start=shelf.Works.First(x=>x.TargetId==w.Start).Id;
        if(!preview)shelf.Save();
        var jobs=Enumerable.Range(0,count).Where(i=>shelf.Works[i].Revision==null||i==redo).ToArray();
        int done=count-jobs.Length;int finished=0;
        // Build the index once before sharing immutable photo data with workers.
        if(jobs.Length>0)new PhotoSearch(pool,w.Options);
        object gate=new object();var failures=new List<string>();
        var options=new ParallelOptions{MaxDegreeOfParallelism=threads,CancellationToken=ct};
        try{
            Parallel.ForEach(jobs,options,i=>{
                var work=shelf.Works[i];var o=w.Options;var target=all[w.Targets[i]];
                string record=Path.Combine(checkpoint,work.Id+".json");
                try{
                    if(!preview&&i!=redo&&File.Exists(record)){
                        var old=Disk.Read<Work>(record);
                        if(old.Id==work.Id&&old.TargetId==target.Id&&old.Revision!=null&&new[]{".json",".jpg",".thumb.jpg"}.All(s=>File.Exists(shelf.FileOf(old,s)))){
                            lock(gate)shelf.Works[i]=old;return;
                        }
                    }
                    using(var r=Engine.Make(target,pool,o,work.Id,ct,v=>{})){
                        if(count>1&&(w.LinkMode=="CIRCULATION"||w.LinkMode=="CONNECT")&&(i<count-1||w.LinkMode=="CIRCULATION")){
                            var next=all[w.Targets[(i+1)%count]];
                            if(!r.Map.Cells.Any(c=>c.MaterialId==next.Id)&&Attach(r.Map,work,next,o,all,false)){
                                var c=r.Map.Cells.First(x=>x.MaterialId==next.Id);
                                using(var src=Images.Load(next,o.Pixels,o.Pixels,o,false,ct))
                                using(var tile=ArtColor.Get(next,src,c,o,o.Pixels,ct))
                                using(var g=Graphics.FromImage(r.Canvas))g.DrawImageUnscaled(tile,c.Column*o.Pixels,c.Row*o.Pixels);
                            }
                        }
                        work.Error7=Error(target,r.Canvas,o,ct);
                        shelf.Commit(work,r,ct);
                        if(!preview&&i!=redo&&!File.Exists(record))Disk.Save(record,work,ct);
                    }
                }catch(OperationCanceledException){throw;}catch(Exception e){
                    lock(gate){work.Failure=e.Message;failures.Add(work.Name+" "+e.Message);}
                }finally{
                    lock(gate){
                        finished++;if(work.Revision!=null)done++;
                        double sec=timer.Elapsed.TotalSeconds;
                        report(string.Format("{0} / {1}　並列 {2}　経過 {3:F1} 秒　残り約 {4:F1} 秒　失敗 {5}",done,count,threads,sec,sec*(jobs.Length-finished)/finished,failures.Count),done*95/count);
                    }
                }
            });
        }finally{
            if(!preview){shelf.Save();w.Ready=shelf.Works.Count(x=>x.Revision!=null);w.Save(bank);}
        }
        if(failures.Count>0)throw new Exception("再開で失敗分を再試行します。"+string.Join("\n",failures.Take(5)));
    }
    public static double Error(Photo target,Bitmap canvas,Settings o,CancellationToken ct){
        double sum=0;
        using(var a=Images.Load(target,o.Columns*4,o.Rows*4,o,true,ct))
        using(var b=Images.Scale(canvas,a.Width,a.Height,o,true)){
            for(int y=0;y<a.Height;y++)for(int x=0;x<a.Width;x++)sum+=Engine.Difference(a.GetPixel(x,y).ToArgb()&0xffffff,b.GetPixel(x,y).ToArgb()&0xffffff);
            return Math.Sqrt(sum/(3*a.Width*a.Height));
        }
    }
}
