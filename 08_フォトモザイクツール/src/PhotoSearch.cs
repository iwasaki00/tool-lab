using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Drawing;

// Balanced 3-D RGB tree. Only candidate generation is approximate relative to 4x4 matching.
sealed class PhotoSearch {
    public static readonly string[] Policies={"QUALITY","DIVERSITY","UNIQUE","BALANCED","ADAPTIVE","STUDIO","STUDIO PRO"};
    readonly IList<Photo> photos;
    readonly int[] ids,heap,dist;
    readonly int[][] features;
    readonly Settings opt;
    int capacity;
    public readonly Dictionary<int,int> Distribution=new Dictionary<int,int>();
    public bool Restored;
    public int Rebuilt,Reused;
    public long IndexBytes;
    readonly List<int[]> blocks=new List<int[]>();
    static int Bucket(int rgb){return (rgb>>21&4)|(rgb>>14&2)|(rgb>>7&1);}
    static int Bound(int rgb,int key){
        int sum=0;for(int j=0;j<3;j++){int q=Channel(rgb,j*8);int dx=(key&(1<<j))==0?Math.Max(0,q-127):Math.Max(0,128-q);sum+=dx*dx;}return sum;
    }
    int n;
    readonly Dictionary<string,int> families=new Dictionary<string,int>();
    static int Channel(int color,int shift){return color>>shift&255;}
    public PhotoSearch(IList<Photo> pool,Settings settings){
        photos=pool;opt=settings;features=pool.Select(p=>p.Features(opt.Mode)).ToArray();
        ids=Enumerable.Range(0,pool.Count).ToArray();
        capacity=Math.Min(pool.Count,opt.Dynamic?512:Math.Max(0,opt.Candidates));
        heap=new int[capacity];dist=new int[capacity];
        if(capacity>0){
            if(pool[0].IndexRoot==null){
                Build(0,ids.Length,0);blocks.Add(new[]{0,ids.Length,-1});
            }else{
                int pos=0;
                foreach(var g in Enumerable.Range(0,pool.Count).GroupBy(i=>Bucket(pool[i].Average)).OrderBy(g=>g.Key)){
                    var source=g.ToArray();var local=Enumerable.Range(0,source.Length).ToArray();
                    var subset=source.Select(i=>photos[i]).ToList();
                    if(ArtIndex.Prepare(subset,local,()=>{
                        Array.Copy(source,0,ids,pos,source.Length);
                        Build(pos,pos+source.Length,0);
                        var positions=source.Select((id,k)=>new{id,k}).ToDictionary(a=>a.id,a=>a.k);
                        for(int j=0;j<source.Length;j++)local[j]=positions[ids[pos+j]];
                    }))Reused++;else Rebuilt++;
                    for(int j=0;j<source.Length;j++)ids[pos+j]=source[local[j]];
                    blocks.Add(new[]{pos,pos+source.Length,g.Key});
                    pos+=source.Length;IndexBytes+=source.Length*4+32;
                }
                Restored=Rebuilt==0;
            }
        }
    }
    void Build(int l,int r,int d){
        if(r-l<=1)return;
        int shift=d%3*8;
        Array.Sort(ids,l,r-l,Comparer<int>.Create((a,b)=>{
            int delta=Channel(photos[a].Average,shift)-Channel(photos[b].Average,shift);
            return delta==0?a.CompareTo(b):delta;
        }));
        int mid=(l+r)/2;Build(l,mid,d+1);Build(mid+1,r,d+1);
    }
    void Push(int id,int v){
        int k;
        if(n<capacity){
            k=n++;
            while(k>0&&dist[(k-1)/2]<v){int up=(k-1)/2;dist[k]=dist[up];heap[k]=heap[up];k=up;}
        }else{
            if(v>=dist[0])return;
            k=0;
            while(2*k+1<n){
                int child=k*2+1;if(child+1<n&&dist[child+1]>dist[child])child++;
                if(dist[child]<=v)break;
                dist[k]=dist[child];heap[k]=heap[child];k=child;
            }
        }
        dist[k]=v;heap[k]=id;
    }
    void Query(int l,int r,int d,int mean){
        if(r<=l)return;
        int m=(l+r)/2,id=ids[m],rgb=photos[id].Average,shift=d%3*8;
        int diff=Channel(mean,shift)-Channel(rgb,shift);
        Push(id,Engine.Difference(mean,rgb));
        if(diff<=0)Query(l,m,d+1,mean);else Query(m+1,r,d+1,mean);
        if(n<capacity||diff*diff<dist[0]){
            if(diff<=0)Query(m+1,r,d+1,mean);else Query(l,m,d+1,mean);
        }
    }
    static int Outline(int[] a){
        int v=0;for(int j=1;j<a.Length;j++)v+=Engine.Difference(a[j-1],a[j]);return v/a.Length;
    }
    Random variation;
    int[] history;
    public void BeginLive(Random rng,int[] past){
        variation=rng;history=past;families.Clear();Distribution.Clear();
    }
    public int Pick(int[] goal,int mean,int[] counts,int[] grid,int x,int y,int start,bool relaxed){
        
        int best=-1;double min=double.MaxValue;
        bool adaptive=opt.Policy=="ADAPTIVE",diverse=opt.Policy=="DIVERSITY",balanced=opt.Policy=="BALANCED";
        int outline=adaptive?Outline(goal):0;
        int visited=0;
        foreach(int step in opt.Dynamic?new[]{16,64,128,256,512,0}:new[]{heap.Length,0}){
            capacity=Math.Min(step,photos.Count);
            int pass=capacity==0||capacity==photos.Count?1:0;
            n=0;if(pass==0){
                int home=Bucket(mean);
                foreach(var b in blocks)if(b[2]==home||b[2]<0)Query(b[0],b[1],0,mean);
                foreach(var b in blocks)if(b[2]>=0&&b[2]!=home&&(n<capacity||Bound(mean,b[2])<=dist[0]))Query(b[0],b[1],0,mean);
            }
            visited=pass==1?0:capacity;
            int len=pass==0?n:ids.Length;
            for(int z=0;z<len;z++){
                int i=pass==0?heap[(start+z)%len]:(start+z)%len;
                if(opt.Limit>0&&counts[i]>=opt.Limit||opt.Policy=="UNIQUE"&&counts[i]!=0)continue;
                var p=photos[i];var f=features[i];
                int used=0;
                if(p.Family!=null)families.TryGetValue(p.Family,out used);
                if(opt.FamilyLimit>0&&used>=opt.FamilyLimit)continue;
                double penalty=diverse?counts[i]*220000d+used*4000:
                    balanced?counts[i]*800d+used*160:adaptive?Math.Sqrt(counts[i])*1400+used*110+Math.Min(500,p.Past*2):0;
                if(opt.Policy=="STUDIO PRO"){
                    double weight=opt.Diversity/100d;
                    penalty+=weight*((counts[i]>0?2800:0)+Math.Sqrt(counts[i])*480+used*55+Math.Max(0,counts[i]-24)*240);
                    penalty+=Math.Abs(Outline(goal)-Outline(f))*.04+Engine.Difference(p.Average,mean)*.045;
                }
                if(opt.Policy=="STUDIO"){
                    double d=opt.Diversity/100d;
                    penalty+=d*(Math.Sqrt(counts[i])*1100+used*70+(counts[i]>0?1350:0)+Math.Min(150,p.Past));
                    penalty+=Math.Abs(Outline(goal)-Outline(f))*.045+Engine.Difference(p.Average,mean)*.05+
                        (1-p.Crop[2]*p.Crop[3])*80+Math.Max(0,opt.Pixels-Math.Min(p.Width,p.Height));
                }
                if(variation!=null)penalty+=variation.NextDouble()*450;
                if(history!=null)penalty+=Math.Min(6000,history[i]*240);
                if(p.Priority)penalty-=180;
                if((opt.Correction>=4||opt.Correction==0&&opt.AutoTint)&&opt.Reselect)penalty+=.13*Engine.Difference(p.Average,mean);
                double sum=penalty*f.Length;
                if(sum>=min)continue;
                for(int j=0;j<f.Length&&sum<min;j++)sum+=Engine.Difference(f[j],goal[j]);
                if(adaptive)sum+=.10*Math.Abs(outline-Outline(f))*f.Length;
                if(sum>=min)continue;
                if(!relaxed&&opt.Distance>0&&Engine.Near(grid,x,y,opt.Columns,opt.Distance,i))continue;
                best=i;min=sum;
            }
            if(pass==1||best>=0&&(!diverse||counts[best]==0)&&(!opt.Dynamic||
                min/goal.Length<(step==16?300:step==64?650:step==128?1200:step==256?3800:9500)))break;
        }
        if(!Distribution.ContainsKey(visited))Distribution[visited]=0;Distribution[visited]++;
        if(best>=0&&photos[best].Family!=null){
            string id=photos[best].Family;int hits;families.TryGetValue(id,out hits);families[id]=hits+1;
        }
        return best;
    }
    public int Tint(Photo p,int mean){
        if(opt.Correction>0)return Math.Min(opt.MaxTint,(int)Math.Round(opt.Fidelity*.01*Math.Min(85,18+Math.Sqrt(Engine.Difference(p.Average,mean)/3d)*1.5)));
        if(!opt.AutoTint)return opt.Tint;
        double error=Math.Sqrt(Engine.Difference(p.Average,mean)/3d);
        return Math.Max(0,Math.Min(opt.MaxTint,(int)Math.Round((error-3)*1.25/(1+p.Contrast/160+p.Edge/95))));
    }
}