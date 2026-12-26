using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Windows.Forms;

public static class WorldTrial {
    static CancellationToken ct=CancellationToken.None;
    static void Progress(string s,int v){}
    static Shelf Clone(string root,int n){
        if(!File.Exists(Path.Combine("lab","zoom02","private"+n,"catalog.json")))
            return Demo.SampleShelf(Path.Combine(root,"catalog"+n),n,ct,Progress);
        var origin=Shelf.Open(Path.Combine("lab","zoom02","private"+n));
        var copy=Shelf.Open(Path.Combine(root,"catalog"+n));
        copy.Start=origin.Start;copy.Works=origin.Works;
        foreach(var w in origin.Works)
            foreach(var tail in new[]{".json",".jpg",".thumb.jpg"})File.Copy(origin.FileOf(w,tail),copy.FileOf(w,tail));
        copy.Save();return copy;
    }
    static Shelf Photos(string root){
        var shelf=Shelf.Open(Path.Combine(root,"photos"));
        var files=new List<string>{Path.GetFullPath("testing3/bird.png")};
        string[] names={"翡翠","湖畔","狐","花弁","白壁","雨の路地","果実","星雲","鯨","孔雀","縞模様","月光","雪原"};
        using(var sheet=new Bitmap("testing3/subjects.png")){
            int w=sheet.Width/4,h=sheet.Height/3;
            for(int i=0;i<12;i++){
                int dw=w-6-(i%3==1?85:0),dh=h-6-(i%3==0?94:0);
                string f=Path.GetFullPath(Path.Combine(root,"subject"+i+".png"));
                using(var tile=sheet.Clone(new Rectangle(i%4*w+(w-dw)/2,i/4*h+(h-dh)/2,dw,dh),PixelFormat.Format24bppRgb)){
                    if(i==7||i==11){
                        using(var small=Images.Scale(tile,dw/4,dh/4,new Settings(),true))small.Save(f,ImageFormat.Png);
                    }else tile.Save(f,ImageFormat.Png);
                }
                files.Add(f);
            }
        }
        for(int i=0;i<files.Count;i++){
            var o=new Settings{Columns=18,Rows=14,Pixels=48,Tint=42,Fit=i==5||i==9};
            bool hit;var p=Images.Analyze(files[i],o,ct,out hit);
            shelf.Add(new Project{Target=files[i],Files=files.ToArray(),Options=o},names[i],p.Id).Publish=true;
        }
        shelf.Batch(shelf.Works,false,ct,Progress);return shelf;
    }
    static void Evaluate(Shelf shelf,string root,string label){
        string report=Path.Combine(root,"report.txt");
        var p=new Placement(shelf,true);
        foreach(var m in new[]{"QUALITY","BALANCE","CONNECT","CIRCULATION"}){
            p.Plan(m,ct,Progress);
            File.AppendAllText(report,label+"   "+p.Report()+"\r\n");
        }
        p.Apply(ct);
        var restored=new Placement(Shelf.Open(shelf.Root),true);
        if(restored.Before.Components!=p.After.Components||restored.Before.Seen.Count!=p.After.Seen.Count)throw new Exception("persisted topology mismatch");
        var pub=new Publication{Allowed=new HashSet<string>(shelf.Works.Select(w=>w.TargetId))};
        string path=Path.Combine(root,label);
        shelf.Export(path,"viewer",label=="photo13",ct,Progress,pub);
        File.AppendAllText(report,pub.Summary+"\r\n"+Publication.Verify(path)+"\r\n");
        if(label=="photo13"){
            var next=new Publication{Previous=path,Allowed=new HashSet<string>(pub.Allowed.Take(3))};
            var diff=Path.Combine(root,"diff");
            shelf.Export(diff,"viewer",false,ct,Progress,next);
            File.AppendAllText(report,"差分 "+next.Summary+"\r\n"+Publication.Verify(diff)+"\r\n");
            if(next.Reused==0||next.Unneeded==0)throw new Exception("delta");
        }
    }
    public static int Test(string root){
        if(Directory.Exists(root))return 2;
        Directory.CreateDirectory(root);
        try{
            Images.Cache=Path.GetFullPath(Path.Combine(root,"cache"));
            foreach(int count in new[]{10,30,100})Evaluate(Clone(root,count),root,"world"+count);
            Evaluate(Photos(root),root,"photo13");return 0;
        }catch(Exception e){File.WriteAllText(Path.Combine(root,"error.txt"),e.ToString());return 1;}
    }
}
