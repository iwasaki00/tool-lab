using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;

// Windows SQLite, UTF-16 prepared statements. Each analysis batch commits independently.
sealed class BankDb:IDisposable {
    const string Lib="winsqlite3.dll";
    [DllImport(Lib,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_open16(string path,out IntPtr db);
    [DllImport(Lib)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int length,out IntPtr stmt,IntPtr tail);
    [DllImport(Lib,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_bind_text16(IntPtr stmt,int i,string value,int length,IntPtr destructor);
    [DllImport(Lib)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Lib)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int col);
    [DllImport(Lib)] static extern IntPtr sqlite3_errmsg16(IntPtr db);
    IntPtr db;
    void Check(int rc){if(rc!=0)throw new IOException("SQLite "+rc+" "+Marshal.PtrToStringUni(sqlite3_errmsg16(db)));}
    public BankDb(string path){
        Check(sqlite3_open16(path,out db));
        Run("PRAGMA busy_timeout=4000");
        Run("CREATE TABLE IF NOT EXISTS data (kind TEXT, k TEXT, val TEXT NOT NULL, PRIMARY KEY(kind,k))");
    }
    public void Run(string sql,Action<string,string> read=null,params string[] args){
        IntPtr stmt;
        Check(sqlite3_prepare16_v2(db,sql,-1,out stmt,IntPtr.Zero));
        try{
            for(int i=0;i<args.Length;i++)Check(sqlite3_bind_text16(stmt,i+1,args[i],-1,new IntPtr(-1)));
            int rc;
            while((rc=sqlite3_step(stmt))==100)if(read!=null)read(Marshal.PtrToStringUni(sqlite3_column_text16(stmt,0)),Marshal.PtrToStringUni(sqlite3_column_text16(stmt,1)));
            if(rc!=101)Check(rc);
        }finally{sqlite3_finalize(stmt);}
    }
    public void Put(string kind,string key,object obj){Run("INSERT OR REPLACE INTO data VALUES(?,?,?)",null,kind,key,Disk.Json().Serialize(obj));}
    public void Remove(string kind,string key){Run("DELETE FROM data WHERE kind=? AND k=?",null,kind,key);}
    public void Load<T>(string kind,IDictionary<string,T> dict){
        var json=Disk.Json();
        Run("SELECT k,val FROM data WHERE kind=?", (k,v)=>dict[k]=json.Deserialize<T>(v),kind);
    }
    public void Dispose(){if(db!=IntPtr.Zero)sqlite3_close(db);db=IntPtr.Zero;}
}
class BankFlags {
    public string GroupOverride,Source,License,Author;
    public bool Credit;
    public string Tags="",Last="";
    public bool Allowed=false,Enabled=true,Preferred=false;
    public Dictionary<string,int> Works=new Dictionary<string,int>();
    public int Uses{get{return Works.Values.Sum();}}
}
class BankRow {
    public string Path,Created,Modified,Error,Version="5.1";
    public long Bytes;
    public Photo P;
    public bool Missing;
    public double Millis;
    [System.Web.Script.Serialization.ScriptIgnore] public int Copies,Similar;
    [System.Web.Script.Serialization.ScriptIgnore] public string Group;
}
class PhotoBank:IDisposable {
    public readonly string Root;
    public readonly BankDb Db;
    public readonly Dictionary<string,BankRow> Rows=new Dictionary<string,BankRow>(StringComparer.OrdinalIgnoreCase);
    public readonly Dictionary<string,BankFlags> Info=new Dictionary<string,BankFlags>();
    public readonly Dictionary<string,bool> Roots=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
    public List<string> Issues=new List<string>();
    public int Added,Updated,Skipped,Failed;
    public static string DefaultRoot{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PhotoMosaicLab","bank5");}}
    public PhotoBank(string dir){
        Root=Path.GetFullPath(dir);Directory.CreateDirectory(Root);
        Db=new BankDb(Path.Combine(Root,"bank.sqlite"));
        var options=new Dictionary<string,int>();Db.Load("options6",options);if(options.ContainsKey("threshold"))Threshold=options["threshold"];Db.Load("root",Roots);Db.Load("file",Rows);Db.Load("info",Info);foreach(var r in Rows.Values)if(r.P!=null&&r.P.ThumbBytes==0&&File.Exists(r.P.Thumb))r.P.ThumbBytes=new FileInfo(r.P.Thumb).Length;Groups();
    }
    public void Dispose(){Db.Dispose();}
    public BankFlags Flags(string id){
        BankFlags f;if(!Info.TryGetValue(id,out f))Info[id]=f=new BankFlags();return f;
    }
    public void SaveInfo(string id){Db.Put("info",id,Flags(id));}
    public void Register(string path,bool exclude){
        path=Path.GetFullPath(path);Roots[path]=exclude;Db.Put("root",path,exclude);
    }
    public void Forget(string path){
        Db.Remove("file",path);Rows.Remove(path);Register(path,true);
    }
    public bool Excluded(string path){
        for(string name=path;!string.IsNullOrEmpty(name);name=Path.GetDirectoryName(name)){
            bool excluded;if(Roots.TryGetValue(name,out excluded)&&excluded)return true;
        }
        return false;
    }
    public IEnumerable<BankRow> Available(){
        return Rows.Values.Where(r=>r.P!=null&&!r.Missing&&!Excluded(r.Path)&&Flags(r.P.Id).Enabled)
            .GroupBy(r=>r.P.Id).Select(g=>g.First()).OrderBy(r=>r.P.Id,StringComparer.Ordinal);
    }
    IEnumerable<string> Walk(string root,CancellationToken ct){
        var todo=new Stack<string>();todo.Push(root);
        while(todo.Count>0){
            ct.ThrowIfCancellationRequested();
            string f=todo.Pop();if(Excluded(f)||f.Equals(Root,StringComparison.OrdinalIgnoreCase)||f.StartsWith(Root+"\\",StringComparison.OrdinalIgnoreCase))continue;
            bool file=false;
            try{
                var attr=File.GetAttributes(f);
                if((attr&FileAttributes.ReparsePoint)!=0)continue;
                if((attr&FileAttributes.Directory)==0)file=true;
                else foreach(var p in Directory.GetFileSystemEntries(f))todo.Push(p);
            }catch(Exception e){Issues.Add(f+" "+e.Message);}
            if(file)yield return f;
        }
    }
    public void Scan(CancellationToken ct,Action<string,int> progress,bool rebuild=false,string only=null){
        Added=Updated=Skipped=Failed=0;Issues.Clear();
        progress("ファイルを検索しています",0);
        var paths=only==null?Roots.Where(p=>!p.Value).SelectMany(p=>Walk(p.Key,ct)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray():new[]{only};
        foreach(var r in Rows.Values){
            ct.ThrowIfCancellationRequested();
            bool missing=!File.Exists(r.Path);
            if(missing!=r.Missing){r.Missing=missing;Db.Put("file",r.Path,r);}
        }
        Db.Run("BEGIN IMMEDIATE");
        try{
            for(int i=0;i<paths.Length;i++){
                ct.ThrowIfCancellationRequested();
                if(i%32==0)progress("素材 "+i+" / "+paths.Length+"　新規 "+Added+"　更新 "+Updated+"　再利用 "+Skipped,i*100/paths.Length);
                if(i>0&&i%128==0){Db.Run("COMMIT");Db.Run("BEGIN IMMEDIATE");}
                var path=paths[i];var item=new BankRow{Path=path};BankRow prev;Rows.TryGetValue(path,out prev);
                var sw=Stopwatch.StartNew();
                try{
                    var f=new FileInfo(path);item.Bytes=f.Length;item.Created=f.CreationTimeUtc.ToString("o");item.Modified=f.LastWriteTimeUtc.ToString("o");
                    if(!rebuild&&prev!=null&&prev.Bytes==item.Bytes&&prev.Modified==item.Modified&&prev.Version==item.Version&&prev.P!=null&&((prev.P.Format!="GIF"&&prev.P.Format!="TIFF")||prev.P.Thumb.Contains("_first51"))&&File.Exists(prev.P.Thumb)){Skipped++;continue;}
                    bool hit;
                    item.P=Images.Analyze(path,new Settings(),ct,out hit,Path.Combine(Root,"thumbs"),rebuild);
                    if(prev==null)Added++;else Updated++;
                }catch(OperationCanceledException){throw;}
                catch(Exception e){Failed++;item.Error=e.Message;Issues.Add(path+" "+item.Error);}
                item.Millis=sw.Elapsed.TotalMilliseconds;
                Db.Put("file",path,item);Rows[path]=item;
            }
        }finally{Db.Run("COMMIT");Groups();}
        progress("新規 "+Added+"　更新 "+Updated+"　再利用 "+Skipped+"　失敗 "+Failed+"　参照不能 "+Rows.Values.Count(r=>r.Missing),100);
    }
    public static int Bits(ulong n){int count=0;while(n!=0){n&=n-1;count++;}return count;}
    public int Threshold=10;
    public bool Close(Photo a,Photo b){
        return a.PixelHash==b.PixelHash||(Bits(a.DHash^b.DHash)<Threshold||Bits(a.PHash^b.PHash)<=Threshold)
            &&Math.Abs(a.Contrast-b.Contrast)<35&&Math.Abs(a.Edge-b.Edge)<36&&Math.Abs(a.Brightness-b.Brightness)<65;
    }
    public void Groups(){
        var buckets=new Dictionary<int,List<BankRow>>();var counts=new Dictionary<string,int>();
        var exact=Rows.Values.Where(r=>r.P!=null).GroupBy(r=>r.P.Id)
            .OrderByDescending(g=>Flags(g.Key).Preferred).ThenBy(g=>g.Key,StringComparer.Ordinal).ToList();
        foreach(var group in exact){
            var r=group.First();var p=r.P;string key=p.Id;
            // Hash bands bound the cost of lookup. Groups are suggestions, not equality.
            for(int j=0;j<16;j++){
                int k=(j<<16)|(int)(((j<8?p.PHash:p.DHash)>>(8*(j%8)))&255);
                List<BankRow> b;
                if(!buckets.TryGetValue(k,out b))buckets[k]=b=new List<BankRow>();
                var match=key==p.Id?b.FirstOrDefault(a=>Close(a.P,p)):null;
                if(match!=null)key=match.Group;
                if(b.Count<48)b.Add(r);
            }
            if(Flags(p.Id).GroupOverride!=null)key=Flags(p.Id).GroupOverride;
            if(!counts.ContainsKey(key))counts[key]=0;counts[key]++;
            foreach(var row in group){row.Copies=group.Count();row.Group=key;row.P.IndexRoot=Root;row.P.Family=key;row.P.Priority=Flags(row.P.Id).Preferred;row.P.Past=Flags(row.P.Id).Uses;}
        }
        foreach(var r in Rows.Values)if(r.P!=null)r.Similar=counts[r.Group];
    }
    public static void Describe(Photo p,Image im,int[] rgb,CancellationToken ct){
        using(var b=new Bitmap(im.Width,im.Height,PixelFormat.Format32bppArgb)){
            using(var g=Graphics.FromImage(b)){g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;g.DrawImageUnscaled(im,0,0);}
            var data=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,b.PixelFormat);
            try{
                using(var sha=SHA256.Create()){
                    var line=new byte[4*b.Width];
                    for(int y=0;y<b.Height;y++){
                        ct.ThrowIfCancellationRequested();Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),line,0,line.Length);sha.TransformBlock(line,0,line.Length,line,0);
                    }
                    sha.TransformFinalBlock(line,0,0);p.PixelHash=b.Width+"x"+b.Height+"-"+BitConverter.ToString(sha.Hash).Replace("-","");
                }
            }finally{b.UnlockBits(data);}
        }
        p.Histogram=new int[64];double sum=0,edge=0;var values=new double[1024];
        for(int i=0;i<1024;i++){
            int c=rgb[i];p.Histogram[((c>>18)&0x30)|((c>>12)&12)|((c>>6)&3)]++;
            double l=values[i]=.2126*(c>>16)+.7152*(c>>8&255)+.0722*(c&255);
            sum+=(l-p.Brightness)*(l-p.Brightness);
            if(i%32!=0)edge+=Math.Abs(l-values[i-1]);
            if(i>=32)edge+=Math.Abs(l-values[i-32]);
        }
        p.Contrast=Math.Sqrt(sum/1024);p.Edge=edge/1984;
        var a=Images.Reduce(rgb,32,8).Select(c=>(double)((c>>16)+(c>>8&255)+(c&255))).ToArray();
        var dct=new double[64];
        for(int k=0;k<64;k++){
            if(a[k]>a[k%8==7?k-1:k+1])p.DHash|=1UL<<k;
            for(int i=0;i<64;i++)dct[k]+=a[i]*Cos[(i%8)*8+k%8]*Cos[(i/8)*8+k/8];
        }
        double median=dct.Skip(1).OrderBy(v=>v).ElementAt(31);
        for(int k=1;k<64;k++)if(dct[k]>median)p.PHash|=1UL<<k;
    }
    static readonly double[] Cos=Enumerable.Range(0,64).Select(k=>Math.Cos((2*(k/8)+1)*(k%8)*Math.PI/16)).ToArray();
}
