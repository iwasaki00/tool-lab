using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Drawing;

// Balanced 3-D RGB tree. Only candidate generation is approximate relative to 4x4 matching.
sealed class PhotoSearch {
    public static readonly string[] Policies={"QUALITY","DIVERSITY","UNIQUE","BALANCED","ADAPTIVE"};
    readonly IList<Photo> photos;
    readonly int[] ids,heap,dist;
    readonly int[][] features;
    readonly Settings opt;
    readonly int capacity;
    int n;
    readonly Dictionary<string,int> families=new Dictionary<string,int>();
    static int Channel(int color,int shift){return color>>shift&255;}
    public PhotoSearch(IList<Photo> pool,Settings settings){
        photos=pool;opt=settings;features=pool.Select(p=>p.Features(opt.Mode)).ToArray();
        ids=Enumerable.Range(0,pool.Count).ToArray();
        capacity=Math.Min(pool.Count,Math.Max(0,opt.Candidates));
        heap=new int[capacity];dist=new int[capacity];
        if(capacity>0)Build(0,ids.Length,0);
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
    public int Pick(int[] goal,int mean,int[] counts,int[] grid,int x,int y,int start,bool relaxed){
        n=0;if(capacity>0)Query(0,ids.Length,0,mean);
        int best=-1;double min=double.MaxValue;
        bool adaptive=opt.Policy=="ADAPTIVE",diverse=opt.Policy=="DIVERSITY",balanced=opt.Policy=="BALANCED";
        int outline=adaptive?Outline(goal):0;
        for(int pass=capacity==0?1:0;pass<2;pass++){
            int len=pass==0?n:ids.Length;
            for(int z=0;z<len;z++){
                int i=pass==0?heap[(start+z)%len]:(start+z)%len;
                if(opt.Limit>0&&counts[i]>=opt.Limit||opt.Policy=="UNIQUE"&&counts[i]!=0)continue;
                var p=photos[i];var f=features[i];
                int used=0;
                if(p.Family!=null)families.TryGetValue(p.Family,out used);
                double penalty=diverse?counts[i]*220000d+used*4000:
                    balanced?counts[i]*800d+used*160:adaptive?Math.Sqrt(counts[i])*1400+used*110+Math.Min(500,p.Past*2):0;
                if(p.Priority)penalty-=180;
                if(opt.AutoTint&&opt.Reselect)penalty+=.13*Engine.Difference(p.Average,mean);
                double sum=penalty*f.Length;
                if(sum>=min)continue;
                for(int j=0;j<f.Length&&sum<min;j++)sum+=Engine.Difference(f[j],goal[j]);
                if(adaptive)sum+=.10*Math.Abs(outline-Outline(f))*f.Length;
                if(sum>=min)continue;
                if(!relaxed&&opt.Distance>0&&Engine.Near(grid,x,y,opt.Columns,opt.Distance,i))continue;
                best=i;min=sum;
            }
            if(best>=0&&(!diverse||counts[best]==0))break;
        }
        if(best>=0&&photos[best].Family!=null){
            string id=photos[best].Family;int hits;families.TryGetValue(id,out hits);families[id]=hits+1;
        }
        return best;
    }
    public int Tint(Photo p,int mean){
        if(!opt.AutoTint)return opt.Tint;
        double error=Math.Sqrt(Engine.Difference(p.Average,mean)/3d);
        return Math.Max(0,Math.Min(opt.MaxTint,(int)Math.Round((error-3)*1.25/(1+p.Contrast/160+p.Edge/95))));
    }
}
