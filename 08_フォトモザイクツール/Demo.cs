using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Collections.Generic;

static class Demo {
    static readonly string[] titles={"夕凪","月の軌道","峰と湖","夜の街","庭の花","灯台","朝の森","猫の窓","海の帆","星降る丘"};
    static void Art(string path,int i){
        var random=new Random(151+i);int type=i%10;
        using(var im=new Bitmap(320,240))
        using(var g=Graphics.FromImage(im)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var colors=new[]{"164870","3B245D","08655F","1D2946","BF4865","196897","407545","8E4132","075667","654577"};
            Color dark=ColorTranslator.FromHtml("#"+colors[type]);
            var light=Color.FromArgb(random.Next(150,256),random.Next(100,241),random.Next(65,235));
            using(var brush=new LinearGradientBrush(new Rectangle(0,0,320,240),dark,light,90f))g.FillRectangle(brush,0,0,320,240);
            int x=110+random.Next(105);
            g.FillEllipse(Brushes.LemonChiffon,x-43,30,86,86);
            using(var shade=new SolidBrush(dark)){
                if(type==1||type==9){
                    for(int k=0;k<55;k++)g.FillEllipse(Brushes.Ivory,random.Next(320),random.Next(185),3,3);
                    if(type==1){g.FillEllipse(shade,94,70,132,132);using(var pen=new Pen(Color.PeachPuff,11))g.DrawEllipse(pen,32,109,256,52);}
                }
                if(type!=1){
                    g.FillPolygon(shade,new[]{new Point(0,148),new Point(84,64),new Point(166,151),new Point(240,98),new Point(320,158),new Point(320,240),new Point(0,240)});
                    g.FillRectangle(Brushes.MidnightBlue,0,183,320,57);
                    for(int j=0;j<14;j++)g.FillRectangle(Brushes.Coral,random.Next(320),random.Next(186,239),random.Next(8,42),2);
                }
                if(type==2)g.FillPolygon(Brushes.WhiteSmoke,new[]{new Point(48,100),new Point(84,64),new Point(126,110),new Point(89,94)});
                if(type==3)for(int j=0;j<10;j++){
                    int h=random.Next(49,160);g.FillRectangle(Brushes.MidnightBlue,j*32,h,30,184-h);
                    for(int y=h+6;y<178;y+=15)g.FillRectangle(Brushes.Gold,j*32+7,y,9,7);
                }
                if(type==4){
                    g.FillRectangle(Brushes.Green,155,117,10,123);
                    for(int j=0;j<8;j++)g.FillEllipse(Brushes.Pink,129+(int)(53*Math.Cos(j*Math.PI/4)),79+(int)(53*Math.Sin(j*Math.PI/4)),62,62);
                    g.FillEllipse(Brushes.Gold,126,76,68,68);
                }
                if(type==5){
                    g.FillRectangle(Brushes.White,139,64,42,127);g.FillRectangle(Brushes.Tomato,139,108,42,39);
                    g.FillPolygon(Brushes.Tomato,new[]{new Point(120,65),new Point(160,21),new Point(200,65)});
                }
                if(type==6)for(int j=0;j<6;j++){
                    int a=j*58,b=random.Next(40,143);g.FillPolygon(Brushes.DarkGreen,new[]{new Point(a,b),new Point(a-40,205),new Point(a+40,205)});
                }
                if(type==7){
                    g.FillEllipse(Brushes.Black,73,62,174,155);
                    g.FillPolygon(Brushes.Black,new[]{new Point(74,130),new Point(79,24),new Point(160,101),new Point(241,24),new Point(246,130)});
                    foreach(int a in new[]{120,201}){g.FillEllipse(Brushes.Gold,a-15,124,30,22);g.FillEllipse(Brushes.Black,a-4,122,8,27);}
                }
                if(type==0||type==8){
                    g.FillPolygon(Brushes.Ivory,new[]{new Point(78,172),new Point(158,49),new Point(158,172)});
                    g.FillPolygon(Brushes.OrangeRed,new[]{new Point(165,172),new Point(165,71),new Point(229,172)});
                    g.FillPolygon(Brushes.Sienna,new[]{new Point(56,178),new Point(256,178),new Point(219,210),new Point(97,210)});
                }
            }
            im.Save(path,ImageFormat.Png);
        }
    }
    public static Shelf SampleShelf(string root,int n,CancellationToken ct,Action<string,int> report){
        if(n!=10&&n!=30&&n!=100)throw new ArgumentOutOfRangeException("n");
        var shelf=Shelf.Open(root);
        if(shelf.Works.Count==0){
            string source=Path.Combine(root,"subjects-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(source);
            var files=new string[n];
            for(int i=0;i<n;i++){
                ct.ThrowIfCancellationRequested();
                files[i]=Path.Combine(source,i+".png");
                Art(files[i],i);
                report("人工素材 "+(i+1)+" / "+n,i*100/n);
            }
            var o=new Settings{Columns=16,Rows=12,Pixels=48,Tint=56};
            for(int i=0;i<n;i++){
                bool hit;var target=Images.Analyze(files[i],o,ct,out hit);
                var work=shelf.Add(new Project{Target=files[i],Files=files,Options=o},titles[i%10]+" "+(i+1),target.Id);
                work.Publish=true;
            }
            shelf.Save();
        }
        shelf.Batch(shelf.Works,false,ct,report);
        return shelf;
    }
    public static void Run(string root,string template){
        Directory.CreateDirectory(root);Images.Cache=Path.Combine(root,"cache");
        var files=new List<string>();var ct=CancellationToken.None;
        for(int i=0;i<100;i++){string f=Path.Combine(root,i+".png");Art(f,i);files.Add(f);}
        foreach(int n in new[]{10,30,100}){
            var s=Shelf.Open(Path.Combine(root,"private"+n));var o=new Settings{Columns=16,Rows=12,Pixels=48,Tint=56};
            for(int i=0;i<n;i++){
                bool hit;var target=Images.Analyze(files[i],o,ct,out hit);
                var w=s.Add(new Project{Target=files[i],Files=files.Take(n).ToArray(),Options=o},titles[i%10]+" "+(i+1),target.Id);w.Publish=true;
            }
            s.Batch(s.Works,false,ct,(t,v)=>{});
            if(s.Works.Any(w=>w.Failure!=null))throw new Exception(s.Works.First(w=>w.Failure!=null).Failure);
            s.Export(Path.Combine(root,"web"+n),template,n==10,ct,(t,v)=>{});
            File.AppendAllText(Path.Combine(root,"report.txt"),s.Stats()+"\r\n");
        }
    }
}
