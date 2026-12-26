using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;

public class Topology {
    public List<Work> Nodes;
    public string Root;
    public Dictionary<string,HashSet<string>> Out=new Dictionary<string,HashSet<string>>(),In=new Dictionary<string,HashSet<string>>();
    public Dictionary<string,int> Component=new Dictionary<string,int>();
    public HashSet<string> Seen;
    public int Total,Valid,Eligible,Matched,Set,Self,Components,Isolated,DeadEnds,Loops;
    public int PeakUse;
    public Dictionary<string,int> Frequency=new Dictionary<string,int>();
    public Topology(List<Work> works,string start,Dictionary<string,LayoutData> maps){
        Nodes=works;Root=start;
        var targets=new HashSet<string>(works.Select(w=>w.TargetId));
        foreach(var w in works){Out[w.Id]=new HashSet<string>();In[w.Id]=new HashSet<string>();}
        foreach(var w in works){
            var cells=maps[w.Id].Cells;
            for(int i=0;i<cells.Count;i++){
                Total++;var c=cells[i];string to=c.NextWorkId,forced;
                int old;Frequency.TryGetValue(c.MaterialId,out old);Frequency[c.MaterialId]=old+1;
                var possible=targets.Contains(c.MaterialId);
                if(possible)Eligible++;
                if(to!=null||(w.Overrides.TryGetValue(i.ToString(),out forced)&&!string.IsNullOrEmpty(forced)))Set++;
                if(to==null||!In.ContainsKey(to))continue;
                Valid++;if(possible)Matched++;
                if(to==w.Id)Self++;
                Out[w.Id].Add(to);In[to].Add(w.Id);
            }
        }
        PeakUse=Frequency.Values.DefaultIfEmpty().Max();
        Seen=Reach(start,Out);
        foreach(string key in Out.Keys){
            if(Out[key].Count==0)DeadEnds++;
            if(!In[key].Union(Out[key]).Any(k=>k!=key))Isolated++;
            if(Component.ContainsKey(key))continue;
            var group=Reach(key,Out);group.IntersectWith(Reach(key,In));
            Components++;
            foreach(string id in group)Component.Add(id,Components);
            if(group.Count>1||Out[key].Contains(key))Loops+=group.Count;
        }
    }
    public static HashSet<string> Reach(string start,Dictionary<string,HashSet<string>> edges){
        var seen=new HashSet<string>();
        if(start==null||!edges.ContainsKey(start))return seen;
        var q=new Queue<string>();q.Enqueue(start);seen.Add(start);
        while(q.Count>0)foreach(var n in edges[q.Dequeue()])if(seen.Add(n))q.Enqueue(n);
        return seen;
    }
    public List<string> PathTo(string dest){
        var result=new List<string>();if(dest==null||!Seen.Contains(dest))return result;
        var prev=new Dictionary<string,string>();var q=new Queue<string>();q.Enqueue(Root);prev[Root]=null;
        while(q.Count>0){
            string current=q.Dequeue();if(current==dest)break;
            foreach(var k in Out[current])if(!prev.ContainsKey(k)){prev[k]=current;q.Enqueue(k);}
        }
        for(string at=dest;at!=null;at=prev[at])result.Add(at);
        result.Reverse();return result;
    }
    public string Summary(){
        return string.Format("到達 {0}/{1} ({2:P1})　強連結成分 {3}　相互到達 {4}　孤立 {5}　行き止まり {6}\r\n設定率 {7:P1}　候補内設定 {8:P1}　有効 {9:P1}　自己参照 {10}　循環内 {11}　最大入次数 {12}　最多素材 {13:P2}",
          Seen.Count,Nodes.Count,Seen.Count/(double)Math.Max(1,Nodes.Count),Components,Components==1?"可":"不可",Isolated,DeadEnds,
          Set/(double)Math.Max(1,Total),Matched/(double)Math.Max(1,Eligible),Valid/(double)Math.Max(1,Set),Self,Loops,
          In.Values.Select(a=>a.Count).DefaultIfEmpty().Max(),PeakUse/(double)Math.Max(1,Total));
    }
}
