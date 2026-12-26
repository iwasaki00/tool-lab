using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

public class Level {
    public int px;
    public string src;
}
public class Hybrid {
    public Dictionary<string,List<Level>> levels=new Dictionary<string,List<Level>>();
    public static string Key(Photo p,Settings o){return p.Id+"-"+(o.Background&0xffffff).ToString("X6")+"-"+(o.Fit?1:0);}
    public void Add(Photo p,Settings o,string dir,CancellationToken ct,Publication pub=null){
        var key=Key(p,o);
        if(levels.ContainsKey(key))return;
        var data=levels[key]=new List<Level>();
        int native=o.Fit?Math.Max(p.Width,p.Height):Math.Min(p.Width,p.Height);
        foreach(int size in new[]{48,128,256,512,1024,2048,Math.Min(2048,native)}.Distinct().OrderBy(x=>x)){
            if(size>native)continue;
            ct.ThrowIfCancellationRequested();
            string file=key+"-"+size+".jpg";
            if(pub!=null&&pub.Reuse(dir,file)){
                data.Add(new Level{px=size,src=file});continue;
            }
            using(var input=File.OpenRead(p.Path))
            {
                if(Images.Digest(input,ct)!=p.Id)throw new IOException("出力中に素材が変更されました。");
                using(var im=Images.Decode(input,new Photo()))
                using(var tile=Images.Scale(im,size,size,o,false))
                    Disk.Write(Path.Combine(dir,file),s=>tile.Save(s,ImageFormat.Jpeg),ct);
            }
            data.Add(new Level{px=size,src=file});
        }
    }
    public static void Fixture(string root,string template,string dir){
        if(Directory.Exists(dir))throw new Exception("Choose a new sample directory");
        Directory.CreateDirectory(dir);
        foreach(var f in Directory.GetFiles(Path.Combine(root,"web10")))File.Copy(f,Path.Combine(dir,Path.GetFileName(f)));
        foreach(var file in Directory.GetFiles(template))File.Copy(file,Path.Combine(dir,Path.GetFileName(file)),true);
        var data=new Hybrid();var ct=CancellationToken.None;
        var o=new Settings();Images.Cache=Path.Combine(root,"cache");
        for(int i=0;i<10;i++){
            bool hit;var p=Images.Analyze(Path.Combine(root,i+".png"),o,ct,out hit);data.Add(p,o,dir,ct);
        }
        Disk.Save(Path.Combine(dir,"detail.json"),data.levels,ct);
        string meta=Path.Combine(dir,"manifest.json");
        var doc=Disk.Read<Dictionary<string,object>>(meta);doc["detail"]="detail.json";doc["version"]="3.0";
        File.WriteAllText(meta,Disk.Json().Serialize(doc));
    }
}
